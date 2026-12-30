using System;
using GameZombie.Sim;

namespace GameZombie.Net
{
    public enum RoomClientState : byte { Entering, Inside, Refused, Lost, Closed }

    /// <summary>A player's end of a room. It says the same thing again and again, so a break of a few seconds heals by itself.</summary>
    public sealed partial class RoomClient : IDisposable
    {
        public const float LostSeconds = 10f;
        private const float EnterSeconds = 0.25f, LobbySeconds = 0.5f, MatchSeconds = 1f, WishSeconds = 1.5f, LongestFrame = 0.25f;

        private readonly ITransport _line;
        private readonly ulong _rulesHash;
        private readonly string _name;
        private readonly byte[] _packet = new byte[NetProtocol.MaxPacketBytes];
        private RoomState _read = new RoomState();
        private uint _sequence;
        private double _seconds;
        private float _untilEnter;
        private bool _ready, _secondCard, _wishedCard, _disposed;
        private byte _wish = Enter.NoWish;
        private float _wishLeft;

        /// <param name="ticket">From an earlier visit; it leads back to the same seat.</param>
        public RoomClient(ITransport line, ulong rulesHash, string name, ulong ticket = 0ul)
        {
            _line = line ?? throw new ArgumentNullException(nameof(line));
            _rulesHash = rulesHash;
            _name = PlayerName.Clean(name);
            Ticket = ticket;
            _line.Received += Receive;
        }

        public RoomClientState State { get; private set; }
        public RejectCode RejectCode { get; private set; }
        public ulong Ticket { get; private set; }
        public int Seat { get; private set; } = -1;
        /// <summary>Empty until the host let the player in.</summary>
        public RoomState Room { get; private set; } = new RoomState();
        /// <summary>Seconds without any packet from the host.</summary>
        public float Silence { get; private set; }
        /// <summary>To the host and back, in seconds, smoothed.</summary>
        public float RoundTrip { get; private set; }
        public event Action Changed;
        /// <summary>Another player speaks whom this one can hear. What the packet points to is used again after the call.</summary>
        public event HandleVoice Heard;
        /// <summary>Gets every packet that belongs to a match.</summary>
        public NetClient Match { get; set; }

        public bool Ready { get => _ready; set => Choose(ref _ready, value); }

        /// <summary>
        /// The player wants to be this survivor and start with this card of his job. Somebody else may be quicker; then he stays who
        /// he is, with the card he had.
        /// </summary>
        public void Choose(int seat, bool secondCard)
        {
            if (seat == Seat)
            {
                _wish = Enter.NoWish;
                Choose(ref _secondCard, secondCard);
                return;
            }
            (_wish, _wishedCard, _wishLeft, _untilEnter) = ((byte)seat, secondCard, WishSeconds, 0f);
        }

        private void Choose<T>(ref T field, T value) where T : struct
        {
            if (field.Equals(value)) return;
            field = value;
            _untilEnter = 0f;
        }

        public void Update(float dt)
        {
            if (_disposed) return;
            dt = Math.Min(dt, LongestFrame);
            _seconds += dt;
            _line.Poll(dt);
            if (State > RoomClientState.Inside || _disposed) return;
            Silence += dt;
            if (Silence > LostSeconds)
            {
                State = RoomClientState.Lost;
                Changed?.Invoke();
                return;
            }
            // A new wish may be the same as the last one. In between there must have been none.
            if (_wish != Enter.NoWish && State == RoomClientState.Inside && (_wishLeft -= dt) <= 0f) _wish = Enter.NoWish;
            if ((_untilEnter -= dt) > 0f) return;
            _untilEnter = State == RoomClientState.Entering || Silence > MatchSeconds + 0.5f ? EnterSeconds : Room.Phase == RoomPhase.Lobby ? LobbySeconds : MatchSeconds;
            Send(new Enter
            {
                Version = NetProtocol.Version, RulesHash = _rulesHash, Ticket = Ticket, Stamp = Now, Name = _name, Ready = _ready, SecondCard = _secondCard, Wish = _wish, Will = _willId, IsHard = IsHard
            }.Write(_packet));
        }

        private ushort Now => (ushort)((long)(_seconds * 1000.0) & 0xFFFF);

        private void Receive(int peer, byte[] packet, int length)
        {
            if (_disposed || State > RoomClientState.Inside || !NetProtocol.TryOpen(packet, length, out PacketKind kind, out BitReader reader)) return;
            switch (kind)
            {
                case PacketKind.Reject:
                    var code = (RejectCode)reader.Read(8);
                    // A match that is being entered hears its own refusals. Anything else is about the room: it may be full, or
                    // after a break the seat is gone, or the host does not want this player.
                    if (State == RoomClientState.Inside && code != RejectCode.SentAway && Match != null && Match.State == ClientState.Connecting) break;
                    RejectCode = code;
                    State = RoomClientState.Refused;
                    Changed?.Invoke();
                    return;
                case PacketKind.Bye when State == RoomClientState.Inside:
                    State = RoomClientState.Closed;
                    Changed?.Invoke();
                    return;
                case PacketKind.Room:
                    if (!RoomPacket.Read(ref reader, _read, out uint sequence, out ulong ticket, out int seat, out ushort? stamp)) return;
                    Silence = 0f;
                    Match?.HostIsThere();
                    if (sequence <= _sequence) return;
                    OnRoom(sequence, ticket, seat, stamp);
                    return;
                case PacketKind.Will:
                    if (State == RoomClientState.Inside) ReadWill(packet, length - NetProtocol.ChecksumBytes);
                    return;
                case PacketKind.Voice:
                    if (State == RoomClientState.Inside && VoicePacket.TryRead(packet, length, out VoicePacket voice) && voice.Seat != Seat) Heard?.Invoke(voice);
                    return;
            }
            if (Match == null) return;
            Silence = 0f;
            Match.HostIsThere();
            Match.Receive(packet, length);
        }

        private void OnRoom(uint sequence, ulong ticket, int seat, ushort? stamp)
        {
            _sequence = sequence;
            if (stamp.HasValue)
            {
                float trip = (ushort)(Now - stamp.Value) / 1000f;
                if (trip < LostSeconds) RoundTrip = RoundTrip == 0f ? trip : RoundTrip + (trip - RoundTrip) * 0.25f;
            }
            bool returned = _read.Phase == RoomPhase.Lobby && Room.Phase == RoomPhase.Match;
            Ticket = ticket;
            Seat = seat;
            if (seat == _wish)
            {
                _wish = Enter.NoWish;
                Choose(ref _secondCard, _wishedCard);
            }
            State = RoomClientState.Inside;
            (Room, _read) = (_read, Room);
            if (returned) Ready = false;
            Changed?.Invoke();
        }

        /// <summary>The player speaks. The host decides who hears it.</summary>
        public void Say(in VoicePacket packet)
        {
            if (_disposed || State != RoomClientState.Inside) return;
            VoicePacket said = packet;
            said.Seat = said.Body = Seat;
            Send(said.Write(_packet));
        }

        /// <summary>Gives the seat back at once; without it the host notices after a while.</summary>
        public void Dispose()
        {
            if (_disposed) return;
            if (State == RoomClientState.Inside || State == RoomClientState.Entering)
                for (int copies = 0; copies < 3; copies++)
                {
                    var writer = new BitWriter(_packet);
                    writer.Write((uint)PacketKind.Bye, 8);
                    Send(writer.Bytes);
                }
            _disposed = true;
            _line.Poll(10f);
            _line.Dispose();
        }

        private void Send(int length) => _line.Send(0, _packet, NetProtocol.Seal(_packet, length));
    }
}
