using System;
using System.Collections.Generic;
using System.Net;
using GameZombie.Sim;

namespace GameZombie.Net
{
    /// <summary>
    /// A room lives longer than its host. Every guest has a will that says how the match began and who comes next, and whoever
    /// opens the room again starts from it: the others come back to their seats with the tickets they have.
    /// </summary>
    public sealed partial class RoomHost
    {
        /// <summary>From a change of hosts on: so long a match that begins waits for the others, and a lobby keeps their seats.</summary>
        internal const float ReturnSeconds = 25f;
        private const float WillSeconds = 0.8f;

        private readonly RoomWill _own = new RoomWill();
        /// <summary>The will as the guests have it, or are about to.</summary>
        private byte[] _will = new byte[RoomWill.MostBytes], _willBefore = new byte[RoomWill.MostBytes];
        private int _willLength;
        private byte _willId;
        private string _code;
        /// <summary>One bit for every seat whose player was there when the last host went.</summary>
        private int _returning;
        private float _returnLeft;
        private bool _isHard;

        /// <summary>Opens the room of a host who is gone. Everybody still has his seat; the match is for the caller to start again.</summary>
        /// <param name="last">The room as this player saw it last, with his seat in it.</param>
        /// <param name="hostLeft">The old host has said good-bye. Else his seat waits for him.</param>
        /// <param name="reign">Of this host, higher than that of any before.</param>
        public RoomHost(ITransport line, ulong rulesHash, RoomWill will, RoomState last, int seat, bool hostLeft, byte reign, NetSettings settings = null)
            : this(line, rulesHash, last.Seats[seat].Name, settings, seat, last.Seats[seat].SecondCard)
        {
            State.CopyFrom(last);
            State.HostSeat = seat;
            _roomId = will.RoomId;
            Reign = reign;
            _code = will.Code;
            _sentAway.AddRange(will.SentAway);
            _returnLeft = ReturnSeconds;
            for (int id = 0; id < RoomState.SeatCount; id++)
            {
                ref RoomSeat held = ref State.Seats[id];
                _persons = Math.Max(_persons, held.Person);
                if (id == seat)
                {
                    (held.Holder, held.Ready, held.Leaving) = (SeatHolder.Person, true, false);
                    continue;
                }
                ulong mark = held.Holder == SeatHolder.Bot ? 0ul : will.MarkOfPerson(held.Person);
                if (mark == 0ul)
                {
                    // A bot, or somebody so new that the old host did not get to write of him: he comes in like anybody else.
                    held = default;
                    continue;
                }
                _people.Add((mark, held.Person));
                _seatTickets[id] = mark;
                bool wasHost = id == last.HostSeat;
                if (held.IsPresent && !wasHost) _returning |= 1 << id;
                (held.Holder, held.Ready, held.Leaving) = (SeatHolder.Away, false, false);
                if (wasHost && hostLeft) Empty(id);
            }
        }

        /// <summary>How many hosts the room had before this one.</summary>
        public byte Reign { get; }
        /// <summary>The match the old host had called is over for everybody. Whoever comes now waits for the next one.</summary>
        public bool IsOver { get; set; }
        /// <summary>This machine sits behind a router that makes it hard for others to get in, and so does everybody in the same house.</summary>
        public bool IsHard
        {
            get => _isHard;
            set
            {
                if (value == _isHard) return;
                (_isHard, _changed) = (value, true);
            }
        }
        /// <summary>The host's own way back to his survivor when somebody else has taken the room over in the meantime.</summary>
        public ulong OwnTicket { get; } = NetHost.NewTicket();
        /// <summary>Where a guest is in the local network. Null when nobody knows, or he is not in it.</summary>
        public Func<int, IPAddress> NearAddressOf { get; set; }

        /// <summary>What opens the room from anywhere, for the next host to open it with as well. Null when nothing does.</summary>
        public string Code
        {
            get => _code;
            set => (_code, _changed) = (value, true);
        }

        /// <summary>Who has the room when this host goes. Null when nobody is left.</summary>
        public string Heir
        {
            get
            {
                foreach (Guest guest in InLine()) if (State.Seats[guest.Seat].IsPresent) return State.Seats[guest.Seat].Name;
                return null;
            }
        }

        /// <summary>Who is easy to reach for the others comes first, and among them who has had his line here for the longest time.</summary>
        private IEnumerable<Guest> InLine()
        {
            foreach (Guest guest in _guests) if (!IsHardToReach(guest)) yield return guest;
            foreach (Guest guest in _guests) if (IsHardToReach(guest)) yield return guest;
        }

        private bool IsHardToReach(Guest guest) => guest.IsHard || IsHard && NearAddressOf?.Invoke(guest.Peer) != null;

        /// <summary>After every change of the room. The guests ask for it as long as they have another one.</summary>
        private void RewriteWill()
        {
            if (_guests.Count == 0) return;
            (_own.RoomId, _own.Reign, _own.Code) = (_roomId, Reign, _code);
            _own.People.Clear();
            _own.People.Add(new RoomWill.Person { Number = State.Seats[State.HostSeat].Person, Mark = RoomWill.MarkOf(OwnTicket) });
            foreach (Guest guest in InLine())
                _own.People.Add(new RoomWill.Person { Number = State.Seats[guest.Seat].Person, Mark = _seatTickets[guest.Seat], IsHeir = State.Seats[guest.Seat].IsPresent, Near = NearAddressOf?.Invoke(guest.Peer) });
            for (int seat = 0; seat < RoomState.SeatCount; seat++)
                if (State.Seats[seat].Holder == SeatHolder.Away && !_guests.Exists(guest => guest.Seat == seat))
                    _own.People.Add(new RoomWill.Person { Number = State.Seats[seat].Person, Mark = _seatTickets[seat] });
            _own.SentAway.Clear();
            _own.SentAway.AddRange(_sentAway);
            int length = _own.Write(_willBefore);
            if (length == _willLength && new ReadOnlySpan<byte>(_will, 0, length).SequenceEqual(new ReadOnlySpan<byte>(_willBefore, 0, length))) return;
            (_will, _willBefore) = (_willBefore, _will);
            _willLength = length;
            _willId = (byte)(_willId == byte.MaxValue ? 1 : _willId + 1);
        }

        /// <param name="known">The will the guest has.</param>
        private void SendWill(Guest guest, byte known)
        {
            if (known == _willId || _willLength == 0 || guest.SinceWill < WillSeconds) return;
            guest.SinceWill = 0f;
            for (int part = 0; part < RoomWill.PartsOf(_willLength); part++) Send(guest.Peer, RoomWill.WritePart(_packet, _willId, _will, _willLength, part));
        }

        /// <summary>Somebody who was there when the last host went is not back yet, and there is still time.</summary>
        private bool MissesSomebody()
        {
            if (_returnLeft <= 0f) return false;
            for (int seat = 0; seat < RoomState.SeatCount; seat++) if ((_returning & 1 << seat) != 0 && State.Seats[seat].Holder == SeatHolder.Away) return true;
            return false;
        }

        /// <summary>In a lobby a seat waits for nobody, but for those who lost their host with this one.</summary>
        private void AwaitReturn(float dt)
        {
            if (_returnLeft <= 0f || (_returnLeft -= dt) > 0f || State.Phase != RoomPhase.Lobby) return;
            for (int seat = 0; seat < RoomState.SeatCount; seat++)
                if (State.Seats[seat].Holder == SeatHolder.Away && !_guests.Exists(guest => guest.Seat == seat)) Empty(seat);
        }
    }
}
