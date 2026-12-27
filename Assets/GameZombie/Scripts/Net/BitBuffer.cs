using System;

namespace GameZombie.Net
{
    /// <summary>Writes values of 1 to 32 bits. Writing past the end sets <see cref="Overflow"/> and changes nothing else.</summary>
    internal sealed class BitWriter
    {
        private readonly byte[] _data;
        public BitWriter(byte[] data) => _data = data;

        public int Bits { get; private set; }
        public int Bytes => (Bits + 7) >> 3;
        public bool Overflow { get; private set; }

        public void Reset()
        {
            Bits = 0;
            Overflow = false;
        }

        public void Write(uint value, int bits)
        {
            if (Bits + bits > _data.Length * 8)
            {
                Overflow = true;
                return;
            }
            while (bits > 0)
            {
                int index = Bits >> 3, used = Bits & 7, take = Math.Min(8 - used, bits);
                if (used == 0) _data[index] = 0;
                _data[index] |= (byte)((value & ((1u << take) - 1u)) << used);
                value >>= take;
                Bits += take;
                bits -= take;
            }
        }

        public void Write(bool value) => Write(value ? 1u : 0u, 1);

        public void Write64(ulong value)
        {
            Write((uint)value, 32);
            Write((uint)(value >> 32), 32);
        }

        /// <summary>Four bits at a time, each group followed by a "more" bit.</summary>
        public void WriteVar(uint value)
        {
            while (value > 15u)
            {
                Write((value & 15u) | 16u, 5);
                value >>= 4;
            }
            Write(value, 5);
        }
    }

    /// <summary>Never throws on bad data: reading past the end returns zeros and sets <see cref="Failed"/>.</summary>
    internal struct BitReader
    {
        private readonly byte[] _data;
        private readonly int _end;
        private int _position;

        public BitReader(byte[] data, int bytes)
        {
            _data = data;
            _end = bytes * 8;
            _position = 0;
            Failed = false;
        }

        public bool Failed { get; private set; }
        public void Fail() => Failed = true;

        public uint Read(int bits)
        {
            if (Failed || _position + bits > _end)
            {
                Failed = true;
                return 0u;
            }
            uint value = 0u;
            for (int done = 0; done < bits;)
            {
                int used = _position & 7, take = Math.Min(8 - used, bits - done);
                value |= (uint)((_data[_position >> 3] >> used) & ((1 << take) - 1)) << done;
                _position += take;
                done += take;
            }
            return value;
        }

        public bool ReadBool() => Read(1) != 0u;
        public ulong Read64() => Read(32) | ((ulong)Read(32) << 32);

        public uint ReadVar()
        {
            uint value = 0u;
            for (int shift = 0; shift < 32; shift += 4)
            {
                uint group = Read(5);
                value |= (group & 15u) << shift;
                if ((group & 16u) == 0u) return value;
            }
            Failed = true;
            return 0u;
        }
    }
}
