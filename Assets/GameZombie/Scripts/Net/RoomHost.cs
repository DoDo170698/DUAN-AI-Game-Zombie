using System;
using System.Collections.Generic;
using GameZombie.Sim;

namespace GameZombie.Net
{
    /// <summary>
    /// The host's end of a room: lets players in, gives them seats and keeps them together from one match to the next. The
    /// lobby and every match use the same line. Whatever comes in is checked here before it reaches a match.
    /// </summary>
    public sealed partial class RoomHost : IDisposable
    {
        private sealed class Guest { public int Peer, Seat; public byte Wish = Enter.NoWish; public ulong Ticket; public float Silence, Allowance = EntersPerSecond, SinceWill = WillSeconds; public bool Busy, IsHard; }

        private const int EntersPerSecond = 20, MostTickets = 32;
        private const float LostSeconds = 3f, GoneSeconds = 10f, LoadingSeconds = 30f, StrangerSeconds = 5f, LongestFrame = 0.25f;

        private readonly ITransport _line;
        private readonly NetSettings _settings;
        private readonly ulong _rulesHash;
        private readonly uint _roomId = (uint)NetHost.NewTicket();
        private readonly List<Guest> _guests = new List<Guest>(RoomState.SeatCount);
        /// <summary>Peers that have not entered, with the time of their first packet.</summary>
        private readonly Dictionary<int, double> _strangers = new Dictionary<int, double>();
        private readonly List<int> _expired = new List<int>();
        /// <summary>Only the marks of tickets are kept, here and below: every guest has them in the will, and none can come in with them.</summary>
        private readonly ulong[] _seatTickets = new ulong[RoomState.SeatCount];
        /// <summary>The last seat of players who left, oldest first.</summary>
        private readonly List<(ulong Ticket, int Seat)> _formerSeats = new List<(ulong, int)>();
        /// <summary>Who had which ticket, oldest first, so that somebody who comes back is still the same for the others.</summary>
        private readonly List<(ulong Ticket, ushort Person)> _people = new List<(ulong, ushort)>();
        private ushort _persons = 1;
        /// <summary>Tickets of guests the host sent away, until this game is over. Nothing else is kept of anybody.</summary>
        private readonly List<ulong> _sentAway = new List<ulong>();
        private readonly byte[] _packet = new byte[NetProtocol.MaxPacketBytes];
        private IMatchView _view;
        private NetHost _match;
        private uint _sequence;
        private double _seconds;
        private float _gathered;
        private bool _gathers;
        private bool _changed, _closed;

        /// <param name="rulesHash">ConfigHash of the rules. The level is compared when a match starts.</param>
        public RoomHost(ITransport line, ulong rulesHash, string name, NetSettings settings = null, int seat = 0, bool secondCard = false)
        {
            _line = line ?? throw new ArgumentNullException(nameof(line));
            _settings = settings ?? new NetSettings();
            _relay = new VoiceRelay(_settings);
            _rulesHash = rulesHash;
            State.HostSeat = seat;
            State.Seats[seat] = new RoomSeat { SecondCard = secondCard, Holder = SeatHolder.Person, Name = PlayerName.Clean(name), Person = _persons, Ready = true };
            _line.Received += Receive;
            _line.Disconnected += OnDisconnected;
        }

        public RoomState State { get; } = new RoomState();
        public NetHost Match => _match;
        /// <summary>After a player came, went or chose something else.</summary>
        public event Action Changed;
        public int GuestsInMatch => _match?.PeerCount ?? 0;

        /// <summary>For UdpTransport.AnswerStranger.</summary>
        public int AnswerQuery(byte[] packet, int length, byte[] answer)
        {
            if (_closed || !NetProtocol.TryOpen(packet, length, out PacketKind kind, out BitReader reader) || kind != PacketKind.Query || !Discovery.ReadQuery(ref reader, out uint nonce)) return 0;
            return new RoomInfo
            {
                Nonce = nonce, Version = NetProtocol.Version, RoomId = _roomId, RulesHash = _rulesHash, Phase = State.Phase, People = State.People,
                Full = FreeSeat(0ul) < 0, HostName = State.HostName, Reign = Reign
            }.Write(answer);
        }

        /// <summary>For SealedLine.AnswerPlain: who has another version does not wait in vain.</summary>
        public int AnswerOldVersion(byte[] packet, int length, byte[] answer)
        {
            var enter = new Enter();
            if (_closed || !NetProtocol.TryOpen(packet, length, out PacketKind kind, out BitReader reader) || kind != PacketKind.Enter || !enter.Read(ref reader) || enter.Version == NetProtocol.Version) return 0;
            return NetProtocol.Seal(answer, WriteRefusal(answer, RejectCode.Version));
        }

        /// <summary>The host wants to be this survivor and start with this card of his job.</summary>
        /// <returns>False when a player has that seat, or the match is on.</returns>
        public bool Choose(int seat, bool secondCard)
        {
            if (seat != State.HostSeat)
            {
                if (!IsFree(seat)) return false;
                Move(State.HostSeat, seat);
                State.HostSeat = seat;
            }
            State.Seats[seat].SecondCard = secondCard;
            _changed = true;
            return true;
        }

        private bool IsFree(int seat) =>
            State.Phase == RoomPhase.Lobby && seat >= 0 && seat < RoomState.SeatCount && State.Seats[seat].Holder == SeatHolder.Bot && !_guests.Exists(guest => guest.Seat == seat);

        private void Move(int from, int to)
        {
            State.Seats[to] = State.Seats[from];
            _seatTickets[to] = _seatTickets[from];
            State.Seats[from] = default;
            _seatTickets[from] = 0ul;
            // Whoever sat there before comes back to any other seat.
            _formerSeats.RemoveAll(former => former.Seat == to);
            _relay.Forget(from);
            _relay.Forget(to);
            _changed = true;
        }

        /// <summary>A wish counts once, however often it is said: nobody is moved later, when the seat happens to become free.</summary>
        private void Grant(Guest guest, byte wish)
        {
            if (wish == guest.Wish) return;
            guest.Wish = wish;
            if (wish == Enter.NoWish || wish == guest.Seat || !IsFree(wish)) return;
            Move(guest.Seat, wish);
            guest.Seat = wish;
        }

        /// <summary>What the next match will be. Whoever is ready stays ready.</summary>
        public void SetNext(bool run, RunVariant variant)
        {
            if (State.NextIsRun == run && State.Next.Equals(variant)) return;
            (State.NextIsRun, State.Next) = (run, variant);
            _changed = true;
        }

        // Matches ---------------------------------------------------------------------------------

        /// <summary>Calls everybody into the next match. It may run already or not: whoever is ready first waits for the other.</summary>
        /// <param name="run">What the match is a stage of. Every stage is a match of the room.</param>
        /// <param name="seed">Of a match on its own, and <paramref name="saved"/> the run as it is now: for the will, see RoomWill.</param>
        public void StartMatch(RunStage run = default, ulong seed = 0ul, byte[] saved = null)
        {
            CloseMatch();
            (_own.Seed, _own.Run) = (seed, saved != null && saved.Length <= RoomWill.MostRunBytes ? saved : null);
            // Another game right after the last one. A later stage is still the same game.
            if (State.Phase == RoomPhase.Match && run.Stage == 0) _sentAway.Clear();
            State.Run = run;
            IsOver = false;
            State.Phase = RoomPhase.Match;
            State.Round = (byte)(State.Round == byte.MaxValue ? 1 : State.Round + 1);
            // The new match counts from the start. Who has left the survivor to a bot stays away until the next key.
            for (int seat = 0; seat < RoomState.SeatCount; seat++) State.Seats[seat].Leaving = false;
            Tell();
        }

        /// <summary>The match of this round runs now. Its players may take their survivors.</summary>
        /// <param name="own">The brain of the host's own player; null when nobody plays here.</param>
        public void OpenMatch(IMatchView view, Action<int, ISurvivorBrain> setBrain, ISurvivorBrain own = null)
        {
            _view = view;
            _match = new NetHost(view, setBrain, _line.Send, State.HostSeat, _settings, SeatOf, State.Round, own, seat => State.Seats[seat].Holder == SeatHolder.Idle);
            _gathers = true;
            _gathered = 0f;
        }

        /// <summary>
        /// The match has not begun, because somebody is still loading. It must stand still, and AfterTick is due all the same.
        /// Who takes too long finds a bot at work and joins later.
        /// </summary>
        public bool Holds => _gathers && _match != null;

        private void Gather(float dt)
        {
            _gathered += dt;
            bool all = !MissesSomebody();
            foreach (Guest guest in _guests) all &= State.Seats[guest.Seat].Holder != SeatHolder.Person || _match.IsReady(guest.Peer);
            _gathers = !all && _gathered < _settings.GatherSeconds;
        }

        /// <summary>The match is gone, for example because its scene was unloaded. The room stays.</summary>
        public void CloseMatch()
        {
            _match = null;
            _view = null;
        }

        public void ReturnToLobby()
        {
            CloseMatch();
            State.Phase = RoomPhase.Lobby;
            IsOver = false;
            State.Run = default;
            (_own.Seed, _own.Run) = (0ul, null);
            _sentAway.Clear();
            for (int seat = 0; seat < RoomState.SeatCount; seat++)
            {
                if (State.Seats[seat].IsPresent) SetHolder(seat, SeatHolder.Person);
                if (seat == State.HostSeat) continue;
                State.Seats[seat].Ready = false;
                if (State.Seats[seat].Holder == SeatHolder.Away && !_guests.Exists(guest => guest.Seat == seat)) Empty(seat);
            }
            Tell();
        }

        public void OnGameplayEvent(in GameplayEvent e) => _match?.OnGameplayEvent(e);
        public void AfterTick() => _match?.AfterTick();

        // Players ---------------------------------------------------------------------------------

        public void Update(float dt)
        {
            if (_closed) return;
            // While this machine loads a level nobody is heard; that is not their fault.
            _line.Poll(dt = Math.Min(dt, LongestFrame));
            if (_closed) return;
            _seconds += dt;
            for (int i = _guests.Count - 1; i >= 0; i--)
            {
                Guest guest = _guests[i];
                guest.Allowance = Math.Min(EntersPerSecond, guest.Allowance + dt * EntersPerSecond);
                guest.Silence += dt;
                guest.SinceWill += dt;
                bool loading = State.Phase == RoomPhase.Match && (_match == null || !_match.IsIn(guest.Peer));
                if (guest.Silence > (loading ? LoadingSeconds : GoneSeconds)) Remove(guest, forGood: State.Phase == RoomPhase.Lobby);
                else if (State.Phase == RoomPhase.Match && guest.Silence > (loading ? GoneSeconds : LostSeconds)) SetHolder(guest.Seat, SeatHolder.Away);
                else if (State.Seats[guest.Seat].Holder != SeatHolder.Away) Show(guest.Seat, AttentionOf(guest));
            }
            if (_match != null)
            {
                _match.MindsIdle = State.People > 1;
                Show(State.HostSeat, _match.OwnAttention);
            }
            if (Holds) Gather(dt);
            AwaitReturn(dt);
            if (_strangers.Count > 0) ForgetStrangers();
            if (_changed) Tell();
        }

        private void ForgetStrangers()
        {
            _expired.Clear();
            foreach (KeyValuePair<int, double> stranger in _strangers) if (_seconds - stranger.Value > StrangerSeconds) _expired.Add(stranger.Key);
            foreach (int peer in _expired) Forget(peer);
        }

        private void Receive(int peer, byte[] packet, int length)
        {
            if (_closed || length > (VoicePacket.IsVoice(packet, length) ? VoicePacket.MostBytes : NetProtocol.MaxClientPacketBytes) || !NetProtocol.TryOpen(packet, length, out PacketKind kind, out BitReader reader)) return;
            Guest guest = Find(peer);
            if (guest != null) guest.Silence = 0f;
            else if (!_strangers.ContainsKey(peer)) _strangers[peer] = _seconds;
            switch (kind)
            {
                case PacketKind.Enter:
                    var enter = new Enter();
                    if (guest != null && (guest.Allowance -= 1f) < 0f) guest.Allowance = 0f;
                    else if (enter.Read(ref reader)) OnEnter(peer, guest, enter);
                    break;
                case PacketKind.Bye:
                    if (guest != null) Remove(guest, forGood: true);
                    else Forget(peer);
                    break;
                case PacketKind.Voice:
                    if (guest != null) OnVoice(guest, packet, length);
                    break;
                default:
                    if (guest != null) _match?.Receive(peer, packet, length);
                    break;
            }
        }

        private void OnEnter(int peer, Guest guest, in Enter enter)
        {
            if (guest == null)
            {
                if (enter.Version != NetProtocol.Version) { Refuse(peer, RejectCode.Version); return; }
                if (enter.RulesHash != _rulesHash) { Refuse(peer, RejectCode.Config); return; }
                ulong mark = RoomWill.MarkOf(enter.Ticket);
                if (mark != 0ul && _sentAway.Contains(mark)) { Refuse(peer, RejectCode.SentAway); return; }
                int seat = mark == 0ul ? -1 : Array.IndexOf(_seatTickets, mark);
                if (seat < 0 && (IsOver || _view != null && _view.Match.Phase == MatchPhase.Ended && _view.Match.Result != MatchResult.StageCleared)) { Refuse(peer, RejectCode.MatchOver); return; }
                // Who shows the ticket of a taken seat is the same player on a new line.
                Guest before = seat < 0 ? null : _guests.Find(other => other.Seat == seat);
                if (before != null) Drop(before);
                if (seat < 0) seat = FreeSeat(mark);
                if (seat < 0) { Refuse(peer, RejectCode.Full); return; }
                _strangers.Remove(peer);
                _guests.Add(guest = new Guest { Peer = peer, Seat = seat, Ticket = mark != 0ul && _seatTickets[seat] == mark ? enter.Ticket : NetHost.NewTicket() });
                ulong own = RoomWill.MarkOf(guest.Ticket);
                _formerSeats.RemoveAll(former => former.Seat == seat || former.Ticket == own);
                // Somebody has just come, so nobody is idle here.
                if (State.Seats[seat].Holder == SeatHolder.Idle) SetHolder(seat, SeatHolder.Person);
                if (_seatTickets[seat] != own)
                {
                    // An empty seat, or one of a player who has been away: the newcomer needs it more.
                    _seatTickets[seat] = 0ul;
                    State.Seats[seat] = default;
                    State.Seats[seat].Name = PlayerName.MakeUnique(enter.Name, TakenNames());
                    State.Seats[seat].Person = PersonOf(mark, own);
                    _seatTickets[seat] = own;
                }
                _changed = true;
            }
            Show(guest.Seat, AttentionOf(guest));
            Grant(guest, enter.Wish);
            ref RoomSeat mine = ref State.Seats[guest.Seat];
            _changed |= mine.Ready != enter.Ready || mine.SecondCard != enter.SecondCard || guest.IsHard != enter.IsHard;
            guest.IsHard = enter.IsHard;
            mine.SecondCard = enter.SecondCard;
            mine.Ready = enter.Ready;
            Send(guest, enter.Stamp);
            SendWill(guest, enter.Will);
        }

        /// <param name="old">What the player brings along, 0 for nothing.</param>
        private ushort PersonOf(ulong old, ulong ticket)
        {
            int known = old == 0ul ? -1 : _people.FindIndex(person => person.Ticket == old);
            ushort number = known >= 0 ? _people[known].Person : (ushort)0;
            if (known >= 0) _people.RemoveAt(known);
            // Two with the same number would be one for everybody else.
            while (number == 0 || Array.Exists(State.Seats, seat => seat.Person == number)) number = ++_persons;
            if (_people.Count >= MostTickets) _people.RemoveAt(0);
            _people.Add((ticket, number));
            return number;
        }

        private int SeatOf(int peer) => Find(peer)?.Seat ?? -1;

        private Guest Find(int peer)
        {
            foreach (Guest guest in _guests) if (guest.Peer == peer) return guest;
            return null;
        }

        /// <summary>The player's former seat, else one of a bot, the fittest during a match, else one of somebody whose line broke.</summary>
        private int FreeSeat(ulong ticket)
        {
            foreach ((ulong Ticket, int Seat) former in _formerSeats)
                if (ticket != 0ul && former.Ticket == ticket && State.Seats[former.Seat].Holder == SeatHolder.Bot) return former.Seat;
            int best = -1;
            for (int seat = 0; seat < RoomState.SeatCount; seat++)
            {
                if (seat == State.HostSeat || _guests.Exists(guest => guest.Seat == seat)) continue;
                if (best < 0 || Cost(seat) < Cost(best)) best = seat;
            }
            return best;
        }

        private int Cost(int seat) => (State.Seats[seat].Holder == SeatHolder.Away ? 100 : 0) + (_view == null ? 0 : (int)_view.Survivor(seat).Life);

        private List<string> TakenNames()
        {
            var names = new List<string>();
            foreach (RoomSeat seat in State.Seats) if (seat.Name != null) names.Add(seat.Name);
            return names;
        }

        private void SetHolder(int seat, SeatHolder holder, bool leaving = false)
        {
            ref RoomSeat now = ref State.Seats[seat];
            if (now.Holder == holder && now.Leaving == leaving) return;
            (now.Holder, now.Leaving) = (holder, leaving);
            _changed = true;
        }

        private void Show(int seat, Attention attention) =>
            SetHolder(seat, attention == Attention.Gone ? SeatHolder.Idle : SeatHolder.Person, attention == Attention.Leaving);

        /// <summary>While a guest loads a match nothing is heard of the player, who stays whatever they were.</summary>
        private Attention AttentionOf(Guest guest) =>
            _match != null && _match.IsIn(guest.Peer) ? _match.AttentionOf(guest.Peer) : State.Seats[guest.Seat].Holder == SeatHolder.Idle ? Attention.Gone : Attention.Here;

        /// <summary>
        /// The host asks a guest to leave. A bot has the survivor at once, and the ticket opens no seat until this game is over;
        /// in the lobby that is the next one.
        /// </summary>
        /// <param name="name">Of a guest, as in State: names are unique in a room, and a seat may have changed hands by now.</param>
        /// <returns>False when nobody of that name is there any more.</returns>
        public bool SendAway(string name)
        {
            int seat = Array.FindIndex(State.Seats, held => held.Holder != SeatHolder.Bot && held.Name == name);
            if (_closed || seat < 0 || seat == State.HostSeat) return false;
            if (_sentAway.Count >= MostTickets) _sentAway.RemoveAt(0);
            _sentAway.Add(_seatTickets[seat]);
            Guest guest = _guests.Find(other => other.Seat == seat);
            if (guest != null)
            {
                // Should all of them get lost, the next word of the guest is answered in the same way.
                for (int copies = 0; copies < 3; copies++) SendRefusal(guest.Peer, RejectCode.SentAway);
                Drop(guest);
            }
            _seatTickets[seat] = 0ul;
            Empty(seat);
            return true;
        }

        /// <param name="forGood">Else the seat waits for its player, unless somebody else needs it.</param>
        private void Remove(Guest guest, bool forGood)
        {
            Drop(guest);
            if (forGood) Empty(guest.Seat);
            else SetHolder(guest.Seat, SeatHolder.Away);
        }

        private void Drop(Guest guest)
        {
            _guests.Remove(guest);
            _relay.Forget(guest.Seat);
            _match?.Disconnect(guest.Peer);
            _line.Drop(guest.Peer);
        }

        private void Empty(int seat)
        {
            if (_formerSeats.Count >= MostTickets) _formerSeats.RemoveAt(0);
            if (_seatTickets[seat] != 0ul) _formerSeats.Add((_seatTickets[seat], seat));
            _seatTickets[seat] = 0ul;
            State.Seats[seat] = default;
            _changed = true;
        }

        private void OnDisconnected(int peer)
        {
            _strangers.Remove(peer);
            Guest guest = Find(peer);
            if (guest != null) Remove(guest, forGood: State.Phase == RoomPhase.Lobby);
        }

        private void Forget(int peer)
        {
            _strangers.Remove(peer);
            _line.Drop(peer);
        }

        // Packets ---------------------------------------------------------------------------------

        private void Tell()
        {
            _changed = false;
            RewriteWill();
            foreach (Guest guest in _guests) Send(guest, null);
            Changed?.Invoke();
        }

        private void Send(Guest guest, ushort? stamp) => Send(guest.Peer, RoomPacket.Write(_packet, State, ++_sequence, guest.Ticket, guest.Seat, stamp));
        private void Send(int peer, int length) => _line.Send(peer, _packet, NetProtocol.Seal(_packet, length));

        private void Refuse(int peer, RejectCode code)
        {
            SendRefusal(peer, code);
            Forget(peer);
        }

        private void SendRefusal(int peer, RejectCode code) => Send(peer, WriteRefusal(_packet, code));

        private static int WriteRefusal(byte[] packet, RejectCode code)
        {
            var writer = new BitWriter(packet);
            writer.Write((uint)PacketKind.Reject, 8);
            writer.Write((uint)code, 8);
            return writer.Bytes;
        }

        /// <summary>Tells everybody that the room is closed, and closes the line.</summary>
        public void Dispose()
        {
            if (_closed) return;
            _closed = true;
            CloseMatch();
            foreach (Guest guest in _guests)
                for (int copies = 0; copies < 3; copies++)
                {
                    var writer = new BitWriter(_packet);
                    writer.Write((uint)PacketKind.Bye, 8);
                    Send(guest.Peer, writer.Bytes);
                }
            // A line that delays packets gets the time to send the last ones.
            _line.Poll(10f);
            _line.Dispose();
        }
    }
}
