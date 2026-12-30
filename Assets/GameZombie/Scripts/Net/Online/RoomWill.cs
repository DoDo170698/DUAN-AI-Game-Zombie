using System;
using System.Collections.Generic;
using System.Net;

namespace GameZombie.Net
{
    /// <summary>
    /// What a host leaves with every guest in case he goes: all that one of them needs to open the same room again and to begin the
    /// match that is on once more. They have it before it is needed, because a machine that breaks down says nothing any more.
    /// </summary>
    public sealed class RoomWill
    {
        internal struct Person
        {
            /// <summary>As in the seats of the room, so it is still the right one when somebody has changed his seat since.</summary>
            public ushort Number;
            /// <summary>Of his ticket, see MarkOf.</summary>
            public ulong Mark;
            /// <summary>He may be the next host, in the order of the list.</summary>
            public bool IsHeir;
            /// <summary>Where he is, for those in the same house or VPN. Nobody is told the address of somebody on the Internet.</summary>
            public IPAddress Near;
        }

        internal const int MostBytes = 8000, PartBytes = 1000, PartHead = 5;
        /// <summary>A real one has about 1 KB.</summary>
        public const int MostRunBytes = 7000;
        private const int MostSentAway = 32;

        internal uint RoomId;
        /// <summary>How many hosts the room had before the one who wrote this.</summary>
        internal byte Reign;
        /// <summary>What opens the room from anywhere. Null when nothing does.</summary>
        public string Code { get; internal set; }
        /// <summary>Of the match that is on. A run has its own.</summary>
        public ulong Seed { get; internal set; }
        /// <summary>The run as it was before the stage that is on, packed by whoever knows what a run is. Null without a run and before the first stage.</summary>
        public byte[] Run { get; internal set; }
        internal readonly List<Person> People = new List<Person>(RoomState.SeatCount);
        internal readonly List<ulong> SentAway = new List<ulong>();

        /// <summary>What is left of a ticket for others to see: enough to recognise it, and nothing to come in with.</summary>
        internal static ulong MarkOf(ulong ticket)
        {
            if (ticket == 0ul) return 0ul;
            byte[] hash = Sha256.Hash(BitConverter.GetBytes(ticket), new[] { (byte)'t', (byte)'i', (byte)'c', (byte)'k', (byte)'e', (byte)'t' });
            return Math.Max(1ul, BitConverter.ToUInt64(hash, 0));
        }

        internal ulong MarkOfPerson(ushort number) => People.Find(person => person.Number == number).Mark;

        internal int Write(byte[] text)
        {
            var writer = new BitWriter(text);
            writer.Write(RoomId, 32);
            writer.Write(Reign, 8);
            writer.Write(Code != null);
            if (Code != null) foreach (char sign in Code) writer.Write(sign, 8);
            writer.Write64(Seed);
            writer.Write((uint)People.Count, 3);
            foreach (Person person in People)
            {
                writer.Write(person.Number, 16);
                writer.Write64(person.Mark);
                writer.Write(person.IsHeir);
                writer.Write(person.Near != null);
                if (person.Near != null) foreach (byte part in person.Near.GetAddressBytes()) writer.Write(part, 8);
            }
            writer.Write((uint)SentAway.Count, 6);
            foreach (ulong mark in SentAway) writer.Write64(mark);
            writer.Write((uint)(Run?.Length ?? 0), 16);
            if (Run != null) foreach (byte part in Run) writer.Write(part, 8);
            return writer.Bytes;
        }

        /// <returns>Null when it makes no sense.</returns>
        internal static RoomWill Read(byte[] text, int length)
        {
            var reader = new BitReader(text, length);
            var will = new RoomWill { RoomId = reader.Read(32), Reign = (byte)reader.Read(8) };
            if (reader.ReadBool())
            {
                var signs = new char[RoomCode.Length];
                for (int i = 0; i < signs.Length; i++) signs[i] = (char)reader.Read(8);
                if (!RoomCode.TryRead(new string(signs), out string code)) return null;
                will.Code = code;
            }
            will.Seed = reader.Read64();
            int people = (int)reader.Read(3);
            for (int i = 0; i < people && !reader.Failed; i++)
            {
                var person = new Person { Number = (ushort)reader.Read(16), Mark = reader.Read64(), IsHeir = reader.ReadBool() };
                if (reader.ReadBool())
                {
                    var address = new byte[4];
                    for (int part = 0; part < address.Length; part++) address[part] = (byte)reader.Read(8);
                    person.Near = new IPAddress(address);
                    if (!Letter.IsPlace(person.Near) || !UdpTransport.IsNear(person.Near)) person.Near = null;
                }
                will.People.Add(person);
            }
            int away = (int)reader.Read(6);
            if (people > RoomState.SeatCount || away > MostSentAway) return null;
            for (int i = 0; i < away; i++) will.SentAway.Add(reader.Read64());
            int run = (int)reader.Read(16);
            if (reader.Failed || run > MostRunBytes) return null;
            if (run > 0) will.Run = new byte[run];
            for (int i = 0; i < run; i++) will.Run[i] = (byte)reader.Read(8);
            return reader.Failed ? null : will;
        }

        /// <summary>A will is longer than a packet. Every part says which will it belongs to and how long that one is.</summary>
        internal static int WritePart(byte[] packet, byte id, byte[] text, int length, int part)
        {
            int at = part * PartBytes, size = Math.Min(PartBytes, length - at);
            (packet[0], packet[1], packet[2], packet[3], packet[4]) = ((byte)PacketKind.Will, id, (byte)part, (byte)length, (byte)(length >> 8));
            Buffer.BlockCopy(text, at, packet, PartHead, size);
            return PartHead + size;
        }

        internal static int PartsOf(int length) => (length + PartBytes - 1) / PartBytes;
    }

    /// <summary>Puts a will together again, whatever comes first and whatever comes twice.</summary>
    internal sealed class WillParts
    {
        private readonly byte[] _text = new byte[RoomWill.MostBytes];
        private byte _id;
        private int _length;
        private uint _missing;

        /// <param name="length">Of the packet without its checksum.</param>
        /// <returns>The will with its last part, else null.</returns>
        public RoomWill Add(byte[] packet, int length, out byte id)
        {
            id = 0;
            if (length <= RoomWill.PartHead) return null;
            int part = packet[2], total = packet[3] | packet[4] << 8, parts = RoomWill.PartsOf(total);
            if (packet[1] == 0 || total > RoomWill.MostBytes || part >= parts) return null;
            int at = part * RoomWill.PartBytes, size = Math.Min(RoomWill.PartBytes, total - at);
            if (length != RoomWill.PartHead + size) return null;
            if (packet[1] != _id || total != _length) (_id, _length, _missing) = (packet[1], total, (1u << parts) - 1u);
            if ((_missing & 1u << part) == 0u) return null;
            Buffer.BlockCopy(packet, RoomWill.PartHead, _text, at, size);
            if ((_missing &= ~(1u << part)) != 0u) return null;
            id = _id;
            return RoomWill.Read(_text, _length);
        }
    }
}
