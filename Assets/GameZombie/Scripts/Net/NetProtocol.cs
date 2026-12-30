using System;

namespace GameZombie.Net
{
    public enum RejectCode : byte { Version, Config, Full, MatchOver, SentAway }
    /// <summary>Enter, Room, Query, RoomInfo, Voice and Will belong to the room around the matches, the others to one match.</summary>
    internal enum PacketKind : byte { None, Hello, Accept, Reject, Snapshot, Input, Bye, Enter, Room, Query, RoomInfo, Voice, Will }

    /// <summary>Tuning that does not change the packet format. Ticks are simulation steps, 60 per second.</summary>
    public sealed class NetSettings
    {
        public int SnapshotEveryTicks { get; set; } = 3;
        /// <summary>Below the usual MTU, so no packet is split on the way.</summary>
        public int MaxPacketBytes { get; set; } = 1200;
        public int EventBytesPerPacket { get; set; } = 450;
        public int InputEveryTicks { get; set; } = 2;
        /// <summary>Commands in every input packet, so that many steps less one packet may be lost in a row.</summary>
        public int CommandsPerPacket { get; set; } = 8;
        /// <summary>Without input: keep the last command this long, then stand still, then give the body to a bot.</summary>
        public int HoldInputTicks { get; set; } = 15;
        public int BotTakeoverTicks { get; set; } = 180;
        /// <summary>
        /// With somebody else in the room: a player who touches nothing for so long is told, and the team sees it. After
        /// IdleTicks a bot has the survivor, until the next key.
        /// </summary>
        public int LeavingTicks { get; set; } = 900;
        public int IdleTicks { get; set; } = 1200;
        public int TimeoutTicks { get; set; } = 600;
        /// <summary>A match in a room stands still at its start until every player has a picture, but no longer than this.</summary>
        public float GatherSeconds { get; set; } = 30f;
        /// <summary>How far the client's picture is behind the newest state on a calm line. Jitter adds to it.</summary>
        public float InterpolationTicks { get; set; } = 6f;
        /// <summary>A client may send this many packets per second, twice what it needs. More are dropped unread.</summary>
        public int MaxClientPacketsPerSecond { get; set; } = 60;
        /// <summary>Nobody alive hears another player from farther away, however loud. Up to it, a voice reaches a little farther than the loudness says.</summary>
        public float VoiceRange { get; set; } = 32f;
        public float VoiceMargin { get; set; } = 4f;
        /// <summary>Voices have a limit of their own, so they never take the place of commands. An honest speaker sends 25 per second.</summary>
        public int VoicePacketsPerSecond { get; set; } = 30;
        public int VoiceBurst { get; set; } = 15;
        /// <summary>The share of the match state a line may lose before it gets no more voices.</summary>
        public float VoiceLossLimit { get; set; } = 0.25f;
    }

    /// <summary>A packet is one kind byte, the content and four bytes of checksum. The transport only has to carry bytes.</summary>
    public static class NetProtocol
    {
        /// <summary>Raise it with every change of the packet format, or of what every machine works out for itself from the seed (MatchLayout).</summary>
        public const ushort Version = 15;
        internal const uint Magic = 0x5A4D3247u;
        internal const int ChecksumBytes = 4;
        internal const int MaxPacketBytes = 4096;
        /// <summary>No honest client packet is longer, but for voices, which have VoicePacket.MostBytes.</summary>
        internal const int MaxClientPacketBytes = 256;

        /// <summary>Appends the checksum and returns the full length.</summary>
        internal static int Seal(byte[] packet, int length)
        {
            uint sum = Checksum(packet, length);
            for (int i = 0; i < ChecksumBytes; i++) packet[length + i] = (byte)(sum >> (8 * i));
            return length + ChecksumBytes;
        }

        /// <summary>False for anything that did not arrive as it was sent.</summary>
        internal static bool TryOpen(byte[] packet, int length, out PacketKind kind, out BitReader reader)
        {
            kind = PacketKind.None;
            reader = default;
            if (packet == null || length <= ChecksumBytes || length > packet.Length || length > MaxPacketBytes) return false;
            int content = length - ChecksumBytes;
            uint sum = Checksum(packet, content);
            for (int i = 0; i < ChecksumBytes; i++) if (packet[content + i] != (byte)(sum >> (8 * i))) return false;
            reader = new BitReader(packet, content);
            kind = (PacketKind)reader.Read(8);
            return kind != PacketKind.None && kind <= PacketKind.Will;
        }

        private static uint Checksum(byte[] data, int length)
        {
            uint hash = 2166136261u ^ Magic;
            for (int i = 0; i < length; i++) hash = unchecked((hash ^ data[i]) * 16777619u);
            // FNV alone barely mixes the last bytes.
            hash ^= hash >> 15;
            hash = unchecked(hash * 0x85EBCA6Bu);
            return hash ^ (hash >> 13);
        }
    }
}
