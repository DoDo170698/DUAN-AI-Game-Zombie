using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;

namespace GameZombie.Net
{
    /// <summary>Answers a packet of somebody without a line. Returns the length, or 0 when it was no question.</summary>
    public delegate int AnswerStranger(byte[] packet, int length, byte[] answer);

    /// <summary>
    /// Plain UDP. SealedLine does the encryption. A sender address can be forged, so the host first asks a stranger to repeat a
    /// number: only who really gets packets at an address becomes a peer. Until then the host remembers nothing and never sends
    /// more bytes than it got.
    /// </summary>
    public sealed partial class UdpTransport : ITransport
    {
        private sealed class Line { public int Number, Packets; public IPEndPoint Address; public float Silence, Allowance = PacketsPerSecond; }

        public const int DefaultPort = 27015;
        public const int MaxPeers = 32, PeersPerAddress = 8, PacketsPerSecond = 100, StrangerPacketsPerSecond = 20;
        private const int MaxPacketsPerPoll = 512, AnswersPerSecond = 200, MostStrangers = 256, ProofBytes = 12, SlotSeconds = 10;
        private const float ForgetSeconds = 30f, ForgetNewSeconds = 5f;
        private static readonly byte[] ProofMark = { 0x47, 0x5A, 0x63, 0x6B };

        private readonly Socket _socket;
        private readonly bool _isHost;
        private readonly byte[] _buffer = new byte[2048], _answer = new byte[512];
        private readonly Dictionary<EndPoint, Line> _byAddress = new Dictionary<EndPoint, Line>();
        private readonly Dictionary<int, Line> _byNumber = new Dictionary<int, Line>();
        private readonly List<Line> _expired = new List<Line>();
        /// <summary>Packets of unknown senders in this second.</summary>
        private readonly Dictionary<IPAddress, int> _strangers = new Dictionary<IPAddress, int>();
        private readonly HMACSHA256 _proof;
        private EndPoint _from = new IPEndPoint(IPAddress.Any, 0);
        private bool _closed;
        private int _nextPeer = 1, _answers;
        private double _seconds;
        private float _secondLeft = 1f;

        private UdpTransport(IPEndPoint local, bool isHost, IPEndPoint host = null)
        {
            _socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp) { Blocking = false, ReceiveBufferSize = 1 << 20, SendBufferSize = 1 << 20 };
            IgnoreClosedPorts(_socket);
            try
            {
                _socket.Bind(local);
            }
            catch
            {
                _socket.Dispose();
                throw;
            }
            _isHost = isHost;
            if (host != null) Add(host, 0);
            if (!isHost) return;
            var key = new byte[32];
            using (var random = RandomNumberGenerator.Create()) random.GetBytes(key);
            _proof = new HMACSHA256(key);
        }

        /// <summary>Windows reports "port closed" of one peer as an error of the next receive call; it says nothing about the others.</summary>
        internal static void IgnoreClosedPorts(Socket socket)
        {
            if (Environment.OSVersion.Platform == PlatformID.Win32NT) socket.IOControl(unchecked((int)0x9800000C), new byte[] { 0 }, null);
        }

        /// <param name="localNetwork">False: only programs on this machine can reach the host.</param>
        public static UdpTransport Host(int port = DefaultPort, bool localNetwork = false) =>
            new UdpTransport(new IPEndPoint(localNetwork ? IPAddress.Any : IPAddress.Loopback, port), true);

        /// <summary>Port 0 takes any free one.</summary>
        public static UdpTransport Host(int port, out int used)
        {
            UdpTransport transport = Host(port);
            used = transport.LocalPort;
            return transport;
        }

        /// <param name="address">IPv4 address, with ":port" when it is not the default one.</param>
        public static UdpTransport Join(string address)
        {
            if (!TryParse(address, out IPEndPoint host))
                throw new ArgumentException("\"" + address + "\" is not an address like 192.168.1.20 or 192.168.1.20:" + DefaultPort + ".");
            return new UdpTransport(new IPEndPoint(IPAddress.IsLoopback(host.Address) ? IPAddress.Loopback : IPAddress.Any, 0), false, host);
        }

        public static bool IsAddress(string text) => TryParse(text, out _);

        /// <summary>Two ways to write the address of the same host, with the default port or without it.</summary>
        public static bool IsSameAddress(string one, string other) =>
            TryParse(one, out IPEndPoint first) && TryParse(other, out IPEndPoint second) && first.Equals(second);

        /// <summary>Strict: four numbers. The system would also take "1" or "0x7f.1" for an address.</summary>
        internal static bool TryParse(string text, out IPEndPoint address)
        {
            address = null;
            string[] parts = (text ?? "").Trim().Split(':');
            int port = DefaultPort;
            if (parts.Length > 2 || parts.Length == 2 && (!int.TryParse(parts[1], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out port) || port < 1 || port > 65535)) return false;
            string[] numbers = parts[0].Split('.');
            if (numbers.Length != 4) return false;
            var bytes = new byte[4];
            for (int i = 0; i < 4; i++)
                if (numbers[i].Length > 3 || !byte.TryParse(numbers[i], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out bytes[i])) return false;
            // No host lives at 0.x, and 224 and above are groups and broadcasts.
            if (bytes[0] == 0 || bytes[0] >= 224) return false;
            address = new IPEndPoint(new IPAddress(bytes), port);
            return true;
        }

        /// <summary>The address of this machine on the way to other networks, or null without a network. Sends nothing.</summary>
        public static string LocalAddress()
        {
            try
            {
                using (var probe = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp))
                {
                    // An address reserved for documentation: the system only picks the network card for it.
                    probe.Connect(new IPAddress(new byte[] { 192, 0, 2, 1 }), 9);
                    IPAddress own = ((IPEndPoint)probe.LocalEndPoint).Address;
                    return IPAddress.IsLoopback(own) || own.Equals(IPAddress.Any) ? null : own.ToString();
                }
            }
            catch (SocketException)
            {
                return null;
            }
        }

        public int LocalPort => ((IPEndPoint)_socket.LocalEndPoint).Port;
        public int PeerCount => _byNumber.Count;
        /// <summary>Packets over a limit, left unread.</summary>
        public int DroppedPackets { get; private set; }
        /// <summary>Host: questions of machines that look for rooms. An answer longer than the question is not sent.</summary>
        public AnswerStranger AnswerStranger { get; set; }
        public event ReceivePacket Received;
        public event Action<int> Disconnected;

        public void Send(int peer, byte[] packet, int length)
        {
            if (_byNumber.TryGetValue(peer, out Line line)) SendTo(line.Address, packet, length);
        }

        private void SendTo(EndPoint address, byte[] packet, int length)
        {
            Socket socket = address.AddressFamily == AddressFamily.InterNetworkV6 ? _six : _socket;
            if (_closed || socket == null) return;
            try
            {
                socket.SendTo(packet, 0, length, SocketFlags.None, address);
            }
            catch (SocketException)
            {
                // A full buffer or a missing route is a lost packet; the layers above expect those.
            }
        }

        public void Poll(float dt)
        {
            if (_closed) return;
            _seconds += dt;
            foreach (Line line in _byNumber.Values) line.Allowance = Math.Min(PacketsPerSecond, line.Allowance + dt * PacketsPerSecond);
            if ((_secondLeft -= dt) <= 0f)
            {
                _secondLeft = 1f;
                _strangers.Clear();
                _answers = 0;
            }
            if (_isHost) ForgetSilent(dt);
            Read(_socket, ref _from);
            if (_six != null) Read(_six, ref _fromSix);
        }

        private void Read(Socket socket, ref EndPoint sender)
        {
            for (int i = 0; i < MaxPacketsPerPoll; i++)
            {
                int length;
                try
                {
                    // Whoever got the last packet may have closed the line.
                    if (_closed || socket.Available == 0) return;
                    length = socket.ReceiveFrom(_buffer, ref sender);
                }
                catch (SocketException error) when (error.SocketErrorCode == SocketError.WouldBlock)
                {
                    return;
                }
                catch (SocketException)
                {
                    // Too long for the buffer or a network error report: skip that one.
                    continue;
                }
                if (!_byAddress.TryGetValue(sender, out Line line))
                {
                    if (!IsForNobody(length, (IPEndPoint)sender) && _isHost) MeetStranger(length, (IPEndPoint)sender);
                    continue;
                }
                if (!_isHost && IsProof(length))
                {
                    SendTo(line.Address, _buffer, length);
                    continue;
                }
                // A client reads whatever its host sends; the host shares its time between all.
                if (_isHost && (line.Allowance -= 1f) < 0f)
                {
                    line.Allowance = 0f;
                    DroppedPackets++;
                    continue;
                }
                line.Silence = 0f;
                line.Packets++;
                Received?.Invoke(line.Number, _buffer, length);
            }
        }

        private void MeetStranger(int length, IPEndPoint from)
        {
            IPAddress place = PlaceOf(from.Address);
            _strangers.TryGetValue(place, out int seen);
            if (length < ProofBytes || seen >= StrangerPacketsPerSecond || seen == 0 && _strangers.Count >= MostStrangers || _answers >= AnswersPerSecond)
            {
                DroppedPackets++;
                return;
            }
            _strangers[place] = seen + 1;
            _answers++;
            if (IsProof(length))
            {
                if (IsProven(from) && HasRoomFor(from.Address)) Add(from, _nextPeer++);
                return;
            }
            int answer = AnswerStranger?.Invoke(_buffer, length, _answer) ?? 0;
            if (answer == 0)
            {
                WriteProof(from, (long)_seconds / SlotSeconds);
                answer = ProofBytes;
            }
            if (answer <= length) SendTo(from, _answer, answer);
        }

        private bool IsProof(int length)
        {
            if (length != ProofBytes) return false;
            for (int i = 0; i < ProofMark.Length; i++) if (_buffer[i] != ProofMark[i]) return false;
            return true;
        }

        private bool IsProven(IPEndPoint from)
        {
            long now = (long)_seconds / SlotSeconds;
            for (long slot = now; slot >= now - 1; slot--)
            {
                WriteProof(from, slot);
                int difference = 0;
                for (int i = 0; i < ProofBytes; i++) difference |= _answer[i] ^ _buffer[i];
                if (difference == 0) return true;
            }
            return false;
        }

        private void WriteProof(IPEndPoint from, long slot)
        {
            byte[] address = from.Address.GetAddressBytes(), text = new byte[address.Length + 10];
            BitConverter.GetBytes((ushort)from.Port).CopyTo(text, 0);
            BitConverter.GetBytes(slot).CopyTo(text, 2);
            address.CopyTo(text, 10);
            ProofMark.CopyTo(_answer, 0);
            Buffer.BlockCopy(_proof.ComputeHash(text), 0, _answer, ProofMark.Length, ProofBytes - ProofMark.Length);
        }

        private bool HasRoomFor(IPAddress address)
        {
            int same = 0;
            foreach (Line line in _byNumber.Values) if (PlaceOf(line.Address.Address).Equals(PlaceOf(address))) same++;
            return same < PeersPerAddress && _byNumber.Count < MaxPeers;
        }

        private void Add(IPEndPoint address, int peer)
        {
            // The receive call reuses its end point.
            var line = new Line { Number = peer, Address = new IPEndPoint(address.Address, address.Port) };
            _byAddress[line.Address] = line;
            _byNumber[peer] = line;
        }

        public void Drop(int peer)
        {
            if (!_isHost || !_byNumber.TryGetValue(peer, out Line line)) return;
            _byAddress.Remove(line.Address);
            _byNumber.Remove(peer);
        }

        private void ForgetSilent(float dt)
        {
            _expired.Clear();
            foreach (Line line in _byNumber.Values)
                if ((line.Silence += dt) > (line.Packets < 3 ? ForgetNewSeconds : ForgetSeconds)) _expired.Add(line);
            foreach (Line line in _expired)
            {
                Drop(line.Number);
                Disconnected?.Invoke(line.Number);
            }
        }

        public void Dispose()
        {
            _closed = true;
            _socket.Dispose();
            _six?.Dispose();
            _proof?.Dispose();
        }
    }
}
