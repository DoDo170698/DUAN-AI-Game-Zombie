using System;
using System.Collections.Generic;
using System.Net;
using System.Threading.Tasks;

namespace GameZombie.Net
{
    public enum SearchState : byte { Preparing, Asking, Connecting, Found, Failed }

    /// <summary>NoService: no Internet, or the servers that pass invitations on are away. NoRoom: nobody answers this code. NoWay: the room is there, but the two routers let nothing through.</summary>
    public enum SearchTrouble : byte { None, NoService, NoRoom, NoWay }

    /// <summary>Looks for the room with a code: knocks, learns where the host is and tries every way there until one works.</summary>
    public sealed class OnlineGuest : IDisposable
    {
        private const float PrepareSeconds = 12f, TroubleSeconds = 7f, KnockSeconds = 4f, WaySeconds = 7f, AskSeconds = 0.12f;
        private const int MostTargets = 16, WaysPerSecond = 300;

        private readonly IDatagrams _socket;
        private readonly UdpTransport _line;
        private readonly OnlineWorld _world;
        private readonly Task<RoomKeys> _deriving;
        private readonly OwnAddresses _own;
        private readonly List<IPEndPoint> _targets = new List<IPEndPoint>();
        private readonly byte[] _packet = new byte[Way.Bytes];
        private readonly ulong _session = NetHost.NewTicket();
        private readonly float _patience;
        private IMailbox _mail;
        private byte _reign;
        private float _seconds, _untilKnock, _untilAsk, _ways = WaysPerSecond;
        private bool _closed;

        /// <param name="patience">Seconds to wait for an answer. Somebody who takes a room over needs a moment before the door is open.</param>
        /// <param name="reign">Of the room that is looked for; an older host is not meant.</param>
        public OnlineGuest(UdpTransport socket, string code, float patience = 10f, byte reign = 0) : this(socket, code, patience, reign, new OnlineWorld()) => _line = socket;

        internal OnlineGuest(IDatagrams socket, string code, float patience, byte reign, OnlineWorld world)
        {
            _socket = socket;
            _world = world;
            _patience = patience;
            _reign = reign;
            Code = code;
            _deriving = world.Derive(code);
            _own = new OwnAddresses(socket, world);
            _own.Ask();
            socket.Strangers = Hear;
        }

        public string Code { get; }
        public SearchState State { get; private set; }
        public SearchTrouble Trouble { get; private set; }
        /// <summary>Where the host is, once it is found. The transport has a line there by then.</summary>
        internal IPEndPoint Host { get; private set; }
        public byte[] LineKey => _mail == null ? null : _deriving.Result.Line;
        public bool IsHard => _own.IsHard;
        /// <summary>For the log, see OwnAddresses.Report.</summary>
        public string Report => _own.Report(_mail);
        /// <summary>The servers in between are there, so the host would hear a knock.</summary>
        public bool IsAsking => State == SearchState.Asking && _mail.State == MailboxState.Open;

        public void Update(float dt)
        {
            if (_closed || State >= SearchState.Found) return;
            _seconds += dt;
            _ways = Math.Min(WaysPerSecond, _ways + dt * WaysPerSecond);
            _own.Update(dt);
            if (_mail == null && _deriving.IsCompleted) _mail = _world.OpenMail(_deriving.Result.Topic);
            while (_mail != null && _mail.TryTake(out string text))
                if (Letter.TryOpen(_deriving.Result.Mail, text, out Letter letter)) Read(letter);
            switch (State)
            {
                case SearchState.Preparing:
                    if (_mail != null && _mail.State == MailboxState.Open && _own.List.Count > 0) Go(SearchState.Asking);
                    else if (_seconds > PrepareSeconds || _seconds > TroubleSeconds && _mail != null && _mail.State == MailboxState.Failed) Fail(SearchTrouble.NoService);
                    break;
                case SearchState.Asking:
                    if (_seconds > _patience) Fail(SearchTrouble.NoRoom);
                    else if ((_untilKnock -= dt) <= 0f) Knock();
                    break;
                case SearchState.Connecting:
                    if (_seconds > WaySeconds) Fail(SearchTrouble.NoWay);
                    else if ((_untilAsk -= dt) <= 0f)
                    {
                        _untilAsk = AskSeconds;
                        foreach (IPEndPoint target in _targets) Ask(target);
                    }
                    break;
            }
        }

        private void Go(SearchState state)
        {
            State = state;
            _seconds = _untilKnock = _untilAsk = 0f;
        }

        private void Knock()
        {
            _untilKnock = KnockSeconds;
            _mail.Post(new Letter { Kind = LetterKind.Knock, Session = _session, Reign = _reign, Addresses = _own.List }.Seal(_deriving.Result.Mail));
        }

        private void Read(in Letter letter)
        {
            if (letter.Reign < _reign || State < SearchState.Asking) return;
            if (letter.Kind == LetterKind.Moved)
            {
                // The host who has answered already only asks whether somebody else has his room.
                if (letter.Reign == _reign && State == SearchState.Connecting) return;
                // The new host has not heard the last knock.
                _reign = letter.Reign;
                _targets.Clear();
                Go(SearchState.Asking);
                return;
            }
            if (letter.Kind != LetterKind.Answer || letter.Session != _session || letter.Addresses.Count == 0) return;
            if (letter.Reign > _reign) _targets.Clear();
            _reign = letter.Reign;
            foreach (IPEndPoint address in letter.Addresses) AddTarget(address);
            if (State == SearchState.Asking) Go(SearchState.Connecting);
        }

        private bool AddTarget(IPEndPoint address)
        {
            if (_targets.Count >= MostTargets || _targets.Contains(address)) return false;
            _targets.Add(address);
            return true;
        }

        private bool Hear(byte[] packet, int length, IPEndPoint from)
        {
            if (_own.Hear(packet, length, from)) return true;
            if (length != Way.Bytes || packet[0] != Way.Mark) return false;
            if (State != SearchState.Connecting || _ways < 1f) return true;
            _ways -= 1f;
            if (!Way.TryRead(packet, length, _deriving.Result.Way, out WayKind kind, out ulong session) || session != _session) return true;
            var address = new IPEndPoint(from.Address, from.Port);
            if (kind == WayKind.Hears)
            {
                // There and back again: this way works.
                Host = address;
                State = SearchState.Found;
                Close();
                _line?.SetHost(address);
            }
            else if (kind == WayKind.Opens)
            {
                // The router of the host has taken another port than the one the servers saw.
                AddTarget(address);
                Ask(address);
            }
            return true;
        }

        private void Ask(IPEndPoint address) => _socket.SendTo(address, _packet, Way.Write(_packet, _deriving.Result.Way, WayKind.Asks, _session));

        private void Fail(SearchTrouble trouble)
        {
            Trouble = trouble;
            State = SearchState.Failed;
            Close();
        }

        private void Close()
        {
            _mail?.Dispose();
            _socket.Strangers = null;
        }

        /// <summary>Stops looking. The transport stays with whoever gave it.</summary>
        public void Dispose()
        {
            if (_closed) return;
            _closed = true;
            Close();
        }
    }
}
