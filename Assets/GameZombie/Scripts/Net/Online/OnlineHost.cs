using System;
using System.Collections.Generic;
using System.Net;
using System.Threading.Tasks;

namespace GameZombie.Net
{
    public enum DoorState : byte { Opening, Open, Unreachable }

    /// <summary>
    /// The door of a room with a code. It waits for guests who knock, tells each where this machine can be reached and opens a way
    /// through the routers. As soon as the line of a guest is there it has nothing more to do with them.
    /// </summary>
    public sealed class OnlineHost : IDisposable
    {
        private sealed class Visitor { public ulong Session; public List<IPEndPoint> Addresses; public float Left = VisitSeconds, UntilOpen, SinceAnswer = float.MaxValue; public bool Waits; }

        private const float VisitSeconds = 12f, HeardSeconds = 3f, OpenSeconds = 0.15f, FreshSeconds = 15f, AnswerAgainSeconds = 3f, MovedSeconds = 20f, MovedAgainSeconds = 5f, AskAgainSeconds = 40f;
        private const int MostVisitors = 8, WaysPerSecond = 300, MostAsks = 3;

        private readonly IDatagrams _socket;
        private readonly OnlineWorld _world;
        private readonly Task<RoomKeys> _deriving;
        private readonly OwnAddresses _own;
        private readonly List<Visitor> _visitors = new List<Visitor>();
        private readonly byte[] _packet = new byte[Way.Bytes];
        private IMailbox _mail;
        private float _ways = WaysPerSecond, _movedLeft, _sinceMoved = float.MaxValue, _untilAsk;
        private int _asksLeft;
        private bool _closed;

        /// <param name="reign">How many hosts the room had before. A new one calls everybody who waits at the door of the old one.</param>
        public OnlineHost(UdpTransport socket, string code, byte reign = 0) : this(socket, code, reign, new OnlineWorld()) { }

        internal OnlineHost(IDatagrams socket, string code, byte reign, OnlineWorld world)
        {
            _socket = socket;
            _world = world;
            Code = code;
            Reign = reign;
            // Later it would only disturb: whoever still waits asks by himself.
            _movedLeft = reign == 0 ? 0f : MovedSeconds;
            _deriving = world.Derive(code);
            _own = new OwnAddresses(socket, world);
            _own.Ask();
            socket.Strangers = Hear;
        }

        public string Code { get; }
        public byte Reign { get; }
        public DoorState State => _mail == null || _mail.State == MailboxState.Opening ? DoorState.Opening : _mail.State == MailboxState.Open ? DoorState.Open : DoorState.Unreachable;
        /// <summary>For the line of the room, or null as long as they are being worked out.</summary>
        public byte[] LineKey => _mail == null ? null : _deriving.Result.Line;
        /// <summary>Somebody else has taken the room over while this machine was away. Its door stays shut.</summary>
        public bool IsReplaced { get; private set; }
        /// <summary>This machine sits behind a router that makes it hard for others to get in.</summary>
        public bool IsHard => _own.IsHard;
        /// <summary>For the log.</summary>
        public int Knocks { get; private set; }
        /// <summary>For the log, too. See OwnAddresses.Report.</summary>
        public string Report => _own.Report(_mail);

        public void Update(float dt)
        {
            if (_closed) return;
            _ways = Math.Min(WaysPerSecond, _ways + dt * WaysPerSecond);
            _own.Update(dt);
            if (_mail == null)
            {
                if (!_deriving.IsCompleted) return;
                _mail = _world.OpenMail(_deriving.Result.Topic);
            }
            _sinceMoved += dt;
            if (_movedLeft > 0f && ((_movedLeft -= dt) <= 0f || _mail.State == MailboxState.Open)) SayMoved();
            if (_asksLeft > 0 && !IsReplaced && (_untilAsk -= dt) <= 0f && _mail.State == MailboxState.Open)
            {
                _asksLeft--;
                _untilAsk = AskAgainSeconds;
                SayMoved();
            }
            while (_mail.TryTake(out string text)) if (Letter.TryOpen(_deriving.Result.Mail, text, out Letter letter)) Read(letter);
            for (int i = _visitors.Count - 1; i >= 0; i--)
            {
                Visitor visitor = _visitors[i];
                visitor.SinceAnswer += dt;
                if ((visitor.Left -= dt) <= 0f) _visitors.RemoveAt(i);
                else
                {
                    if (visitor.Waits && _own.IsKnown && _own.Age < FreshSeconds) Answer(visitor);
                    if ((visitor.UntilOpen -= dt) > 0f) continue;
                    visitor.UntilOpen = OpenSeconds;
                    foreach (IPEndPoint address in visitor.Addresses) Send(address, WayKind.Opens, visitor.Session);
                }
            }
        }

        /// <summary>
        /// This machine was away, and everybody with whom it had a line is gone. Whoever has the room now answers, and then it is
        /// replaced. It asks more than once: a line that hangs looks like an open one for over a minute.
        /// </summary>
        public void AskWhoIsHost() => (_asksLeft, _untilAsk) = (MostAsks, 0f);

        private void SayMoved()
        {
            _movedLeft = 0f;
            if (_mail.State != MailboxState.Open || _sinceMoved < MovedAgainSeconds) return;
            _sinceMoved = 0f;
            _mail.Post(new Letter { Kind = LetterKind.Moved, Reign = Reign }.Seal(_deriving.Result.Mail));
        }

        private void Read(in Letter letter)
        {
            if (letter.Reign > Reign && letter.Kind != LetterKind.Knock) IsReplaced = true;
            // An old host who has been away hears that he is one.
            else if (letter.Reign < Reign && letter.Kind == LetterKind.Moved) SayMoved();
            // Who asks for a later host than this one does not mean it.
            if (IsReplaced || letter.Kind != LetterKind.Knock || letter.Reign > Reign || letter.Addresses.Count == 0) return;
            ulong session = letter.Session;
            Visitor visitor = _visitors.Find(known => known.Session == session);
            if (visitor == null)
            {
                if (_visitors.Count >= MostVisitors) return;
                Knocks++;
                _visitors.Add(visitor = new Visitor { Session = session });
            }
            visitor.Addresses = letter.Addresses;
            visitor.Left = VisitSeconds;
            // A guest who has heard nothing knocks again.
            if (visitor.SinceAnswer < AnswerAgainSeconds) return;
            visitor.Waits = true;
            if (_own.Age >= FreshSeconds) _own.Ask();
        }

        private void Answer(Visitor visitor)
        {
            visitor.Waits = false;
            visitor.SinceAnswer = 0f;
            _mail.Post(new Letter { Kind = LetterKind.Answer, Session = visitor.Session, Reign = Reign, Addresses = _own.List }.Seal(_deriving.Result.Mail));
        }

        private bool Hear(byte[] packet, int length, IPEndPoint from)
        {
            if (_own.Hear(packet, length, from)) return true;
            if (length != Way.Bytes || packet[0] != Way.Mark) return false;
            if (_mail == null || _ways < 1f) return true;
            _ways -= 1f;
            if (!Way.TryRead(packet, length, _deriving.Result.Way, out WayKind kind, out ulong session) || kind != WayKind.Asks) return true;
            Visitor visitor = _visitors.Find(known => known.Session == session);
            if (visitor == null) return true;
            visitor.Left = Math.Min(visitor.Left, HeardSeconds);
            Send(from, WayKind.Hears, session);
            return true;
        }

        private void Send(IPEndPoint address, WayKind kind, ulong session) => _socket.SendTo(address, _packet, Way.Write(_packet, _deriving.Result.Way, kind, session));

        public void Dispose()
        {
            if (_closed) return;
            _closed = true;
            _mail?.Dispose();
            _socket.Strangers = null;
        }
    }
}
