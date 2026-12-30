using GameZombie.Sim;

namespace GameZombie.Net
{
    /// <summary>
    /// What a player wants from the room, sent again and again: it lets them in, keeps the line alive and carries their
    /// choices, so no single packet matters. The host answers each with the room.
    /// </summary>
    internal struct Enter
    {
        public ushort Version, Stamp; public ulong RulesHash, Ticket; public string Name; public bool Ready, SecondCard;
        /// <summary>The number of the newest will the player has, 0 for none. The host sends him the one he should have.</summary>
        public byte Will;
        /// <summary>The router of the player makes it hard for others to get in, so he is not the first choice for the next host.</summary>
        public bool IsHard;
        /// <summary>Another survivor the player would like to be, or NoWish. The host grants it in the lobby while a bot has that seat.</summary>
        public byte Wish;
        public const byte NoWish = 7;

        public int Write(byte[] packet)
        {
            var writer = new BitWriter(packet);
            writer.Write((uint)PacketKind.Enter, 8);
            writer.Write(NetProtocol.Magic, 32);
            writer.Write(Version, 16);
            writer.Write64(RulesHash);
            writer.Write64(Ticket);
            writer.Write(Stamp, 16);
            writer.Write(Ready);
            writer.Write(SecondCard);
            writer.Write(Wish, 3);
            writer.Write(Will, 8);
            writer.Write(IsHard);
            PlayerName.Write(writer, Name);
            return writer.Bytes;
        }

        public bool Read(ref BitReader reader)
        {
            if (reader.Read(32) != NetProtocol.Magic) return false;
            Version = (ushort)reader.Read(16);
            // Another version may go on differently; the refusal needs no more than this.
            if (Version != NetProtocol.Version) return !reader.Failed;
            RulesHash = reader.Read64();
            Ticket = reader.Read64();
            Stamp = (ushort)reader.Read(16);
            Ready = reader.ReadBool();
            SecondCard = reader.ReadBool();
            Wish = (byte)reader.Read(3);
            if (Wish >= RoomState.SeatCount && Wish != NoWish) reader.Fail();
            Will = (byte)reader.Read(8);
            IsHard = reader.ReadBool();
            Name = PlayerName.Read(ref reader);
            return !reader.Failed;
        }
    }

    internal static class RoomPacket
    {
        /// <param name="stamp">Of the packet this answers, or null when the room changed by itself.</param>
        public static int Write(byte[] packet, RoomState room, uint sequence, ulong ticket, int seat, ushort? stamp)
        {
            var writer = new BitWriter(packet);
            writer.Write((uint)PacketKind.Room, 8);
            writer.Write(sequence, 32);
            writer.Write64(ticket);
            writer.Write((uint)seat, 3);
            writer.Write(stamp.HasValue);
            if (stamp.HasValue) writer.Write(stamp.Value, 16);
            room.Write(writer);
            return writer.Bytes;
        }

        public static bool Read(ref BitReader reader, RoomState room, out uint sequence, out ulong ticket, out int seat, out ushort? stamp)
        {
            sequence = reader.Read(32);
            ticket = reader.Read64();
            seat = (int)reader.Read(3);
            stamp = reader.ReadBool() ? (ushort?)reader.Read(16) : null;
            return room.Read(ref reader) && seat < RoomState.SeatCount && room.Seats[seat].IsPresent;
        }
    }

    /// <summary>"Is there a room?" to everybody in the local network, and the answer.</summary>
    internal static class Discovery
    {
        /// <summary>The question is padded: nobody gets more bytes out of a host than they put in.</summary>
        public const int QueryBytes = 96;

        public static int WriteQuery(byte[] packet, uint nonce)
        {
            var writer = new BitWriter(packet);
            writer.Write((uint)PacketKind.Query, 8);
            writer.Write(NetProtocol.Magic, 32);
            writer.Write(nonce, 32);
            while (writer.Bytes < QueryBytes - NetProtocol.ChecksumBytes) writer.Write(0u, 8);
            return NetProtocol.Seal(packet, writer.Bytes);
        }

        public static bool ReadQuery(ref BitReader reader, out uint nonce)
        {
            bool known = reader.Read(32) == NetProtocol.Magic;
            nonce = reader.Read(32);
            return known && !reader.Failed;
        }
    }

    internal struct RoomInfo
    {
        public uint Nonce, RoomId; public ushort Version; public ulong RulesHash; public RoomPhase Phase; public int People; public bool Full; public string HostName;
        /// <summary>How many hosts the room had before this one.</summary>
        public byte Reign;

        public int Write(byte[] packet)
        {
            var writer = new BitWriter(packet);
            writer.Write((uint)PacketKind.RoomInfo, 8);
            writer.Write(Nonce, 32);
            writer.Write(Version, 16);
            writer.Write(RoomId, 32);
            writer.Write64(RulesHash);
            writer.Write((uint)Phase, 1);
            writer.Write((uint)People, 3);
            writer.Write(Full);
            PlayerName.Write(writer, HostName);
            writer.Write(Reign, 8);
            return NetProtocol.Seal(packet, writer.Bytes);
        }

        /// <summary>The order never changes, so that rooms of other versions can be named in the list.</summary>
        public bool Read(ref BitReader reader)
        {
            Nonce = reader.Read(32);
            Version = (ushort)reader.Read(16);
            RoomId = reader.Read(32);
            RulesHash = reader.Read64();
            Phase = (RoomPhase)reader.Read(1);
            People = (int)reader.Read(3);
            Full = reader.ReadBool();
            HostName = PlayerName.Read(ref reader);
            // What comes after the name is only for those who have the same version.
            if (Version == NetProtocol.Version) Reign = (byte)reader.Read(8);
            return !reader.Failed && People <= RoomState.SeatCount;
        }
    }
}
