using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using GameZombie.Sim;

namespace GameZombie.Net
{
    /// <summary>First packet of a client, repeated until the host answers.</summary>
    internal struct Hello
    {
        public ushort Version; public ulong ConfigHash;
        /// <summary>Zero on the first visit, later the number the host gave out: it leads back to the same survivor.</summary>
        public ulong Ticket;
        /// <summary>Tells two clients on the same address apart: a new one starts from nothing.</summary>
        public uint Session;
        /// <summary>Which match of the room; zero without a room.</summary>
        public byte Round;

        public int Write(byte[] packet)
        {
            var writer = new BitWriter(packet);
            writer.Write((uint)PacketKind.Hello, 8);
            writer.Write(NetProtocol.Magic, 32);
            writer.Write(Version, 16);
            writer.Write64(ConfigHash);
            writer.Write64(Ticket);
            writer.Write(Session, 32);
            writer.Write(Round, 8);
            return writer.Bytes;
        }

        public bool Read(ref BitReader reader)
        {
            if (reader.Read(32) != NetProtocol.Magic) return false;
            Version = (ushort)reader.Read(16);
            ConfigHash = reader.Read64();
            Ticket = reader.Read64();
            Session = reader.Read(32);
            Round = (byte)reader.Read(8);
            return !reader.Failed;
        }
    }

    internal struct Accept
    {
        public ulong Ticket, Seed; public int SurvivorId; public uint Tick, Session;
        /// <summary>Changes when the host starts its snapshots for this client from the beginning.</summary>
        public uint Line;

        public int Write(byte[] packet)
        {
            var writer = new BitWriter(packet);
            writer.Write((uint)PacketKind.Accept, 8);
            writer.Write64(Ticket);
            writer.Write64(Seed);
            writer.Write((uint)SurvivorId, 3);
            writer.Write(Tick, 32);
            writer.Write(Session, 32);
            writer.Write(Line, 32);
            return writer.Bytes;
        }

        public bool Read(ref BitReader reader, int survivors)
        {
            Ticket = reader.Read64();
            Seed = reader.Read64();
            SurvivorId = (int)reader.Read(3);
            Tick = reader.Read(32);
            Session = reader.Read(32);
            Line = reader.Read(32);
            return !reader.Failed && SurvivorId < survivors;
        }
    }

    /// <summary>
    /// One number for all rules and level data. Both ends load them from their own files, so a different number means a
    /// different build and the client may not join.
    /// </summary>
    public static class ConfigHash
    {
        public static ulong Of(MatchConfig config, LevelData level)
        {
            ulong hash = 14695981039346656037ul;
            Add(ref hash, config);
            Add(ref hash, level);
            return hash;
        }

        private static void Add(ref ulong hash, object value)
        {
            switch (value)
            {
                case null: Mix(ref hash, 0x9E37u); return;
                case float number: Mix(ref hash, (uint)BitConverter.SingleToInt32Bits(number)); return;
                case bool flag: Mix(ref hash, flag ? 1u : 2u); return;
                case string text:
                    foreach (char c in text) Mix(ref hash, c);
                    return;
                case Enum _: Mix(ref hash, Convert.ToUInt32(value)); return;
                case IConvertible number:
                    ulong bits = unchecked((ulong)Convert.ToInt64(number));
                    Mix(ref hash, (uint)bits);
                    Mix(ref hash, (uint)(bits >> 32));
                    return;
                case IEnumerable list:
                    uint count = 0u;
                    foreach (object item in list)
                    {
                        Add(ref hash, item);
                        count++;
                    }
                    Mix(ref hash, count);
                    return;
            }
            // Reflection gives no promise about the order.
            var fields = new List<FieldInfo>(value.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic));
            fields.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
            foreach (FieldInfo field in fields)
            {
                foreach (char c in field.Name) Mix(ref hash, c);
                Add(ref hash, field.GetValue(value));
            }
        }

        private static void Mix(ref ulong hash, uint value) => hash = unchecked((hash ^ value) * 1099511628211ul);
    }
}
