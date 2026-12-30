using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace GameZombie.Net
{
    /// <summary>
    /// Seals everything that goes over another line, so that nobody on the way reads it, changes it or sends it again. Both ends
    /// make a new key for every line (X25519) and throw it away afterwards. Who came with the code of the room has it in the key as
    /// well: each knows then that the other one has it too. Without a code the line is as secret, but nobody proves who they are.
    ///
    /// Hello, client to host:  mark, version, mode, public key (32), tag (16)
    /// Answer, host to client: mark, public key (32), tag (16)
    /// Data, both ways:        mark, count (4), sealed packet, tag (16)
    /// </summary>
    public sealed class SealedLine : ITransport
    {
        /// <summary>What a packet grows by on this line.</summary>
        public const int ExtraBytes = DataHead + TagBytes;
        private const byte HelloMark = 0xD1, AnswerMark = 0xD2, DataMark = 0xD3, CodeMark = 0xD4, Version = 1;
        private const int KeyBytes = X25519.Bytes, TagBytes = 16, HelloHead = 3, HelloBytes = HelloHead + KeyBytes + TagBytes, AnswerBytes = 1 + KeyBytes + TagBytes, DataHead = 5;
        private const int LongestPacket = 2048, Window = 64;
        private const float FirstHelloSeconds = 0.1f, HelloSeconds = 0.25f, SilentSeconds = 2f, HellosPerSecond = 2f, MostHellos = 4f;

        /// <summary>Keys for one pair of public keys. The count of a packet is never used twice under one key.</summary>
        private sealed class Session
        {
            public ChaChaPoly Out, In;
            public uint Sent, Newest;
            /// <summary>One bit for each of the last packets that arrived.</summary>
            public ulong Seen;
            /// <summary>Public key of the client, and what the host said to it.</summary>
            public byte[] Hello, Answer;

            public bool IsNew(uint count) => count > Newest || Newest - count < Window && (Seen >> (int)(Newest - count) & 1ul) == 0ul;

            public void Mark(uint count)
            {
                if (count > Newest)
                {
                    Seen = count - Newest >= Window ? 0ul : Seen << (int)(count - Newest);
                    Newest = count;
                }
                Seen |= 1ul << (int)(Newest - count);
            }
        }

        /// <summary>The other end. Next takes over with its first packet: until then the client may not have heard the answer.</summary>
        private sealed class End { public Session Now, Next; public float Allowance = MostHellos; }

        private readonly ITransport _inner;
        private readonly bool _isHost;
        private readonly Dictionary<int, End> _ends = new Dictionary<int, End>();
        private readonly byte[] _out = new byte[LongestPacket], _in = new byte[LongestPacket], _short = new byte[HelloBytes];
        private readonly byte[] _noCode = new byte[Sha256.Bytes];
        private byte[] _code;
        /// <summary>Client: the key of the hello that waits for an answer.</summary>
        private byte[] _private, _public;
        /// <summary>The next key, made in advance: that takes milliseconds, and a match may be running.</summary>
        private Task<(byte[] Private, byte[] Public)> _spare = NewPair();
        private float _untilHello, _silence;
        private int _hellos;

        /// <param name="isHost">The host answers; a client begins.</param>
        /// <param name="code">RoomKeys.Line of the code the client came with. The host may learn it later.</param>
        public SealedLine(ITransport inner, bool isHost, byte[] code = null)
        {
            _inner = inner ?? throw new ArgumentNullException(nameof(inner));
            _isHost = isHost;
            _code = code;
            _inner.Received += Receive;
            _inner.Disconnected += Lose;
        }

        public event ReceivePacket Received;
        public event Action<int> Disconnected;

        /// <summary>Host: the key of the code of this room.</summary>
        public byte[] Code { set => _code = value; }
        /// <summary>Host: who may come in without a code. Everybody when null.</summary>
        public Predicate<int> IsWelcome { get; set; }
        /// <summary>Client: the host lets nobody in from there without the code.</summary>
        public bool NeedsCode { get; private set; }
        /// <summary>Host: a word for somebody whose game is so old that it does not seal its lines. An answer longer than the question is not sent.</summary>
        public AnswerStranger AnswerPlain { get; set; }

        public void Send(int peer, byte[] packet, int length)
        {
            if (!_ends.TryGetValue(peer, out End end) || end.Now == null || length + ExtraBytes > LongestPacket || end.Now.Sent == uint.MaxValue) return;
            uint count = ++end.Now.Sent;
            _out[0] = DataMark;
            for (int i = 0; i < 4; i++) _out[1 + i] = (byte)(count >> (8 * i));
            Buffer.BlockCopy(packet, 0, _out, DataHead, length);
            end.Now.Out.Seal(count, new ReadOnlySpan<byte>(_out, 0, DataHead), new Span<byte>(_out, DataHead, length), new Span<byte>(_out, DataHead + length, TagBytes));
            _inner.Send(peer, _out, length + ExtraBytes);
        }

        public void Poll(float dt)
        {
            if (_isHost) foreach (End end in _ends.Values) end.Allowance = Math.Min(MostHellos, end.Allowance + dt * HellosPerSecond);
            _inner.Poll(dt);
            if (!_isHost) Greet(dt);
        }

        /// <summary>The client says hello until it is answered, and again after a silence: the host may have forgotten the line, or sees it at another address.</summary>
        private void Greet(float dt)
        {
            bool open = _ends.TryGetValue(0, out End host) && host.Now != null;
            _silence += dt;
            if (open && _silence < SilentSeconds) return;
            if ((_untilHello -= dt) > 0f) return;
            _untilHello = _hellos++ == 0 ? FirstHelloSeconds : HelloSeconds;
            if (_private == null) (_private, _public) = TakePair();
            WriteHello(_short, _public);
            _inner.Send(0, _short, HelloBytes);
        }

        private static Task<(byte[] Private, byte[] Public)> NewPair() => Task.Run(() =>
        {
            byte[] key = X25519.NewPrivateKey();
            return (key, X25519.PublicKey(key));
        });

        private (byte[] Private, byte[] Public) TakePair()
        {
            (byte[], byte[]) pair = _spare.Result;
            _spare = NewPair();
            return pair;
        }

        private void WriteHello(byte[] packet, byte[] key)
        {
            (packet[0], packet[1], packet[2]) = (HelloMark, Version, (byte)(_code == null ? 0 : 1));
            Buffer.BlockCopy(key, 0, packet, HelloHead, KeyBytes);
            WriteTag(packet, HelloHead + KeyBytes, _code ?? _noCode);
        }

        private static void WriteTag(byte[] packet, int length, byte[] key)
        {
            var text = new byte[length];
            Buffer.BlockCopy(packet, 0, text, 0, length);
            Buffer.BlockCopy(Sha256.Mac(key, text), 0, packet, length, TagBytes);
        }

        private bool HasTag(byte[] packet, int length, byte[] key)
        {
            var text = new byte[length];
            Buffer.BlockCopy(packet, 0, text, 0, length);
            byte[] right = Sha256.Mac(key, text);
            int difference = 0;
            for (int i = 0; i < TagBytes; i++) difference |= right[i] ^ packet[length + i];
            return difference == 0;
        }

        private void Receive(int peer, byte[] packet, int length)
        {
            if (length < 1) return;
            switch (packet[0])
            {
                case DataMark when length >= ExtraBytes && length <= LongestPacket: OnData(peer, packet, length); break;
                case HelloMark when _isHost && length == HelloBytes: OnHello(peer, packet); break;
                case AnswerMark when !_isHost && length == AnswerBytes: OnAnswer(peer, packet); break;
                case CodeMark when !_isHost && _code == null && !_ends.ContainsKey(peer): NeedsCode = true; break;
                default:
                    int answer = _isHost && AnswerPlain != null && !_ends.ContainsKey(peer) ? AnswerPlain(packet, length, _out) : 0;
                    if (answer > 0 && answer <= length) _inner.Send(peer, _out, answer);
                    break;
            }
        }

        private void OnHello(int peer, byte[] packet)
        {
            if (!_ends.TryGetValue(peer, out End end)) _ends[peer] = end = new End();
            Session known = IsFrom(end.Next, packet) ? end.Next : IsFrom(end.Now, packet) ? end.Now : null;
            if (known != null)
            {
                // The answer got lost.
                _inner.Send(peer, known.Answer, AnswerBytes);
                return;
            }
            bool withCode = packet[2] == 1;
            if (packet[1] != Version || packet[2] > 1 || withCode && _code == null || end.Allowance < 1f) return;
            end.Allowance -= 1f;
            if (!HasTag(packet, HelloHead + KeyBytes, withCode ? _code : _noCode)) return;
            if (!withCode && IsWelcome != null && !IsWelcome(peer))
            {
                _short[0] = CodeMark;
                _inner.Send(peer, _short, 1);
                return;
            }
            (byte[] own, byte[] ownPublic) = TakePair();
            byte[] theirs = Cut(packet, HelloHead), secret = X25519.Agree(own, theirs);
            if (secret == null) return;
            Session next = Open(secret, theirs, ownPublic, withCode ? _code : _noCode, out byte[] proof);
            next.Hello = theirs;
            next.Answer = new byte[AnswerBytes];
            next.Answer[0] = AnswerMark;
            ownPublic.CopyTo(next.Answer, 1);
            WriteTag(next.Answer, 1 + KeyBytes, proof);
            end.Next = next;
            _inner.Send(peer, next.Answer, AnswerBytes);
        }

        private static bool IsFrom(Session session, byte[] hello)
        {
            if (session == null) return false;
            for (int i = 0; i < KeyBytes; i++) if (session.Hello[i] != hello[HelloHead + i]) return false;
            return true;
        }

        private void OnAnswer(int peer, byte[] packet)
        {
            if (_private == null) return;
            byte[] theirs = Cut(packet, 1), secret = X25519.Agree(_private, theirs);
            if (secret == null) return;
            Session session = Open(secret, _public, theirs, _code ?? _noCode, out byte[] proof);
            // Somebody else has answered, or the host does not know the code.
            if (!HasTag(packet, 1 + KeyBytes, proof)) return;
            (_private, _public) = (null, null);
            if (!_ends.TryGetValue(peer, out End end)) _ends[peer] = end = new End();
            // What the host has sent with the old key is still on its way.
            (end.Next, end.Now) = (end.Now, session);
            (_silence, _hellos, _untilHello) = (0f, 0, 0f);
            // The host uses the new key as soon as it hears it.
            Send(peer, _short, 0);
        }

        private Session Open(byte[] secret, byte[] client, byte[] host, byte[] code, out byte[] proof)
        {
            var info = new byte[2 * KeyBytes];
            client.CopyTo(info, 0);
            host.CopyTo(info, KeyBytes);
            byte[] keys = Sha256.Expand(Sha256.Extract(code, secret), info, 3 * KeyBytes);
            proof = Cut(keys, 2 * KeyBytes);
            var up = new ChaChaPoly(keys);
            var down = new ChaChaPoly(keys, KeyBytes);
            return new Session { Out = _isHost ? down : up, In = _isHost ? up : down };
        }

        private static byte[] Cut(byte[] data, int at)
        {
            var part = new byte[KeyBytes];
            Buffer.BlockCopy(data, at, part, 0, KeyBytes);
            return part;
        }

        private void OnData(int peer, byte[] packet, int length)
        {
            if (!_ends.TryGetValue(peer, out End end)) return;
            if (TryOpen(end.Now, packet, length)) Pass(peer, length);
            else if (TryOpen(end.Next, packet, length))
            {
                if (_isHost) (end.Now, end.Next) = (end.Next, null);
                Pass(peer, length);
            }
        }

        private bool TryOpen(Session session, byte[] packet, int length)
        {
            uint count = (uint)(packet[1] | packet[2] << 8 | packet[3] << 16 | packet[4] << 24);
            if (session == null || !session.IsNew(count)) return false;
            int text = length - ExtraBytes;
            Buffer.BlockCopy(packet, DataHead, _in, 0, text);
            if (!session.In.Open(count, new ReadOnlySpan<byte>(packet, 0, DataHead), new Span<byte>(_in, 0, text), new ReadOnlySpan<byte>(packet, DataHead + text, TagBytes))) return false;
            session.Mark(count);
            return true;
        }

        private void Pass(int peer, int length)
        {
            _silence = 0f;
            // An empty one only says that the key works.
            if (length > ExtraBytes) Received?.Invoke(peer, _in, length - ExtraBytes);
        }

        private void Lose(int peer)
        {
            _ends.Remove(peer);
            Disconnected?.Invoke(peer);
        }

        public void Drop(int peer)
        {
            _ends.Remove(peer);
            _inner.Drop(peer);
        }

        public void Dispose()
        {
            _inner.Received -= Receive;
            _inner.Disconnected -= Lose;
            _ends.Clear();
            _inner.Dispose();
        }
    }
}
