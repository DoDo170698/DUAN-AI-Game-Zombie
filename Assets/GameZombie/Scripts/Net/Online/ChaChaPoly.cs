using System;

namespace GameZombie.Net
{
    /// <summary>
    /// ChaCha20-Poly1305 (RFC 8439): nobody without the key reads a text or changes it unnoticed. Works in place and allocates
    /// nothing. A key and a nonce must never be used for two texts. Not for two threads at once.
    /// </summary>
    internal sealed class ChaChaPoly
    {
        public const int KeyBytes = 32, NonceBytes = 12, TagBytes = 16;
        private const uint Limb = 0x3FFFFFFu;

        private readonly uint[] _key = new uint[8];
        private readonly byte[] _stream = new byte[64], _tag = new byte[TagBytes], _last = new byte[TagBytes];
        private uint _n0, _n1, _n2;
        /// <summary>The key of the tag, which is made anew for every text, and the sum so far, in limbs of 26 bits.</summary>
        private uint _r0, _r1, _r2, _r3, _r4, _h0, _h1, _h2, _h3, _h4;

        public ChaChaPoly(byte[] key, int offset = 0)
        {
            for (int i = 0; i < _key.Length; i++) _key[i] = Word(new ReadOnlySpan<byte>(key, offset, KeyBytes), 4 * i);
        }

        /// <summary>Packets are counted, and the count is the nonce.</summary>
        public void Seal(ulong count, ReadOnlySpan<byte> known, Span<byte> text, Span<byte> tag) => Seal(0u, (uint)count, (uint)(count >> 32), known, text, tag);
        public bool Open(ulong count, ReadOnlySpan<byte> known, Span<byte> text, ReadOnlySpan<byte> tag) => Open(0u, (uint)count, (uint)(count >> 32), known, text, tag);

        public void Seal(ReadOnlySpan<byte> nonce, ReadOnlySpan<byte> known, Span<byte> text, Span<byte> tag) => Seal(Word(nonce, 0), Word(nonce, 4), Word(nonce, 8), known, text, tag);
        public bool Open(ReadOnlySpan<byte> nonce, ReadOnlySpan<byte> known, Span<byte> text, ReadOnlySpan<byte> tag) => Open(Word(nonce, 0), Word(nonce, 4), Word(nonce, 8), known, text, tag);

        /// <param name="known">Travels readable beside the text and cannot be changed either.</param>
        private void Seal(uint n0, uint n1, uint n2, ReadOnlySpan<byte> known, Span<byte> text, Span<byte> tag)
        {
            (_n0, _n1, _n2) = (n0, n1, n2);
            Crypt(text);
            WriteTag(known, text);
            new ReadOnlySpan<byte>(_tag).CopyTo(tag);
        }

        /// <returns>False leaves the text as it was.</returns>
        private bool Open(uint n0, uint n1, uint n2, ReadOnlySpan<byte> known, Span<byte> text, ReadOnlySpan<byte> tag)
        {
            (_n0, _n1, _n2) = (n0, n1, n2);
            WriteTag(known, text);
            int difference = 0;
            for (int i = 0; i < TagBytes; i++) difference |= _tag[i] ^ tag[i];
            if (difference != 0) return false;
            Crypt(text);
            return true;
        }

        private void Crypt(Span<byte> text)
        {
            uint block = 1u;
            for (int at = 0; at < text.Length; at += _stream.Length)
            {
                Block(block++);
                int length = Math.Min(_stream.Length, text.Length - at);
                for (int i = 0; i < length; i++) text[at + i] ^= _stream[i];
            }
        }

        private void WriteTag(ReadOnlySpan<byte> known, ReadOnlySpan<byte> text)
        {
            Block(0u);
            Begin(_stream);
            Sum(known);
            Sum(text);
            Write(_last, 0, (uint)known.Length);
            Write(_last, 4, 0u);
            Write(_last, 8, (uint)text.Length);
            Write(_last, 12, 0u);
            SumBlock(_last);
            End(new ReadOnlySpan<byte>(_stream, 16, 16), _tag);
        }

        private static uint Word(ReadOnlySpan<byte> data, int at) => (uint)(data[at] | data[at + 1] << 8 | data[at + 2] << 16 | data[at + 3] << 24);

        private static void Write(Span<byte> data, int at, uint word)
        {
            data[at] = (byte)word;
            data[at + 1] = (byte)(word >> 8);
            data[at + 2] = (byte)(word >> 16);
            data[at + 3] = (byte)(word >> 24);
        }

        // ChaCha20 --------------------------------------------------------------------------------

        private void Block(uint count)
        {
            uint k0 = _key[0], k1 = _key[1], k2 = _key[2], k3 = _key[3], k4 = _key[4], k5 = _key[5], k6 = _key[6], k7 = _key[7];
            uint x0 = 0x61707865u, x1 = 0x3320646Eu, x2 = 0x79622D32u, x3 = 0x6B206574u, x4 = k0, x5 = k1, x6 = k2, x7 = k3;
            uint x8 = k4, x9 = k5, xA = k6, xB = k7, xC = count, xD = _n0, xE = _n1, xF = _n2;
            for (int i = 0; i < 10; i++)
            {
                // Columns
                x0 += x4; xC ^= x0; xC = xC << 16 | xC >> 16; x8 += xC; x4 ^= x8; x4 = x4 << 12 | x4 >> 20; x0 += x4; xC ^= x0; xC = xC << 8 | xC >> 24; x8 += xC; x4 ^= x8; x4 = x4 << 7 | x4 >> 25;
                x1 += x5; xD ^= x1; xD = xD << 16 | xD >> 16; x9 += xD; x5 ^= x9; x5 = x5 << 12 | x5 >> 20; x1 += x5; xD ^= x1; xD = xD << 8 | xD >> 24; x9 += xD; x5 ^= x9; x5 = x5 << 7 | x5 >> 25;
                x2 += x6; xE ^= x2; xE = xE << 16 | xE >> 16; xA += xE; x6 ^= xA; x6 = x6 << 12 | x6 >> 20; x2 += x6; xE ^= x2; xE = xE << 8 | xE >> 24; xA += xE; x6 ^= xA; x6 = x6 << 7 | x6 >> 25;
                x3 += x7; xF ^= x3; xF = xF << 16 | xF >> 16; xB += xF; x7 ^= xB; x7 = x7 << 12 | x7 >> 20; x3 += x7; xF ^= x3; xF = xF << 8 | xF >> 24; xB += xF; x7 ^= xB; x7 = x7 << 7 | x7 >> 25;
                // Diagonals
                x0 += x5; xF ^= x0; xF = xF << 16 | xF >> 16; xA += xF; x5 ^= xA; x5 = x5 << 12 | x5 >> 20; x0 += x5; xF ^= x0; xF = xF << 8 | xF >> 24; xA += xF; x5 ^= xA; x5 = x5 << 7 | x5 >> 25;
                x1 += x6; xC ^= x1; xC = xC << 16 | xC >> 16; xB += xC; x6 ^= xB; x6 = x6 << 12 | x6 >> 20; x1 += x6; xC ^= x1; xC = xC << 8 | xC >> 24; xB += xC; x6 ^= xB; x6 = x6 << 7 | x6 >> 25;
                x2 += x7; xD ^= x2; xD = xD << 16 | xD >> 16; x8 += xD; x7 ^= x8; x7 = x7 << 12 | x7 >> 20; x2 += x7; xD ^= x2; xD = xD << 8 | xD >> 24; x8 += xD; x7 ^= x8; x7 = x7 << 7 | x7 >> 25;
                x3 += x4; xE ^= x3; xE = xE << 16 | xE >> 16; x9 += xE; x4 ^= x9; x4 = x4 << 12 | x4 >> 20; x3 += x4; xE ^= x3; xE = xE << 8 | xE >> 24; x9 += xE; x4 ^= x9; x4 = x4 << 7 | x4 >> 25;
            }
            Span<byte> stream = _stream;
            Write(stream, 0, x0 + 0x61707865u); Write(stream, 4, x1 + 0x3320646Eu); Write(stream, 8, x2 + 0x79622D32u); Write(stream, 12, x3 + 0x6B206574u);
            Write(stream, 16, x4 + k0); Write(stream, 20, x5 + k1); Write(stream, 24, x6 + k2); Write(stream, 28, x7 + k3);
            Write(stream, 32, x8 + k4); Write(stream, 36, x9 + k5); Write(stream, 40, xA + k6); Write(stream, 44, xB + k7);
            Write(stream, 48, xC + count); Write(stream, 52, xD + _n0); Write(stream, 56, xE + _n1); Write(stream, 60, xF + _n2);
        }

        // Poly1305 --------------------------------------------------------------------------------

        private void Begin(ReadOnlySpan<byte> key)
        {
            // Some bits of the key have to be zero.
            _r0 = Word(key, 0) & 0x3FFFFFFu;
            _r1 = Word(key, 3) >> 2 & 0x3FFFF03u;
            _r2 = Word(key, 6) >> 4 & 0x3FFC0FFu;
            _r3 = Word(key, 9) >> 6 & 0x3F03FFFu;
            _r4 = Word(key, 12) >> 8 & 0x00FFFFFu;
            _h0 = _h1 = _h2 = _h3 = _h4 = 0u;
        }

        /// <summary>Zeros fill the last block.</summary>
        private void Sum(ReadOnlySpan<byte> data)
        {
            while (data.Length >= TagBytes)
            {
                SumBlock(data);
                data = data.Slice(TagBytes);
            }
            if (data.Length == 0) return;
            Array.Clear(_last, 0, TagBytes);
            data.CopyTo(_last);
            SumBlock(_last);
        }

        private void SumBlock(ReadOnlySpan<byte> m)
        {
            ulong r0 = _r0, r1 = _r1, r2 = _r2, r3 = _r3, r4 = _r4, s1 = r1 * 5, s2 = r2 * 5, s3 = r3 * 5, s4 = r4 * 5;
            ulong h0 = _h0 + (Word(m, 0) & Limb), h1 = _h1 + (Word(m, 3) >> 2 & Limb), h2 = _h2 + (Word(m, 6) >> 4 & Limb), h3 = _h3 + (Word(m, 9) >> 6 & Limb), h4 = _h4 + (Word(m, 12) >> 8 | 1u << 24);
            ulong d0 = h0 * r0 + h1 * s4 + h2 * s3 + h3 * s2 + h4 * s1;
            ulong d1 = h0 * r1 + h1 * r0 + h2 * s4 + h3 * s3 + h4 * s2 + (d0 >> 26);
            ulong d2 = h0 * r2 + h1 * r1 + h2 * r0 + h3 * s4 + h4 * s3 + (d1 >> 26);
            ulong d3 = h0 * r3 + h1 * r2 + h2 * r1 + h3 * r0 + h4 * s4 + (d2 >> 26);
            ulong d4 = h0 * r4 + h1 * r3 + h2 * r2 + h3 * r1 + h4 * r0 + (d3 >> 26);
            ulong over = (d0 & Limb) + (d4 >> 26) * 5;
            _h0 = (uint)(over & Limb);
            _h1 = (uint)((d1 & Limb) + (over >> 26));
            _h2 = (uint)(d2 & Limb);
            _h3 = (uint)(d3 & Limb);
            _h4 = (uint)(d4 & Limb);
        }

        private void End(ReadOnlySpan<byte> pad, Span<byte> tag)
        {
            uint h0 = _h0, h1 = _h1, h2 = _h2, h3 = _h3, h4 = _h4;
            h2 += h1 >> 26; h1 &= Limb;
            h3 += h2 >> 26; h2 &= Limb;
            h4 += h3 >> 26; h3 &= Limb;
            h0 += (h4 >> 26) * 5; h4 &= Limb;
            h1 += h0 >> 26; h0 &= Limb;
            // The sum minus p, taken when it is not below zero.
            uint g0 = h0 + 5, g1 = h1 + (g0 >> 26), g2 = h2 + (g1 >> 26), g3 = h3 + (g2 >> 26), g4 = h4 + (g3 >> 26) - (1u << 26);
            uint less = (g4 >> 31) - 1u;
            h0 = h0 & ~less | g0 & Limb & less;
            h1 = h1 & ~less | g1 & Limb & less;
            h2 = h2 & ~less | g2 & Limb & less;
            h3 = h3 & ~less | g3 & Limb & less;
            h4 = h4 & ~less | g4 & less;
            ulong sum = (ulong)(h0 | h1 << 26) + Word(pad, 0);
            Write(tag, 0, (uint)sum);
            sum = (ulong)(h1 >> 6 | h2 << 20) + Word(pad, 4) + (sum >> 32);
            Write(tag, 4, (uint)sum);
            sum = (ulong)(h2 >> 12 | h3 << 14) + Word(pad, 8) + (sum >> 32);
            Write(tag, 8, (uint)sum);
            sum = (ulong)(h3 >> 18 | h4 << 8) + Word(pad, 12) + (sum >> 32);
            Write(tag, 12, (uint)sum);
        }

        /// <summary>For the vectors of the RFC: a message of whole blocks and a key of 32 bytes.</summary>
        internal static byte[] Poly1305(byte[] key, byte[] message)
        {
            var poly = new ChaChaPoly(new byte[KeyBytes]);
            poly.Begin(key);
            poly.Sum(message);
            var tag = new byte[TagBytes];
            poly.End(new ReadOnlySpan<byte>(key, 16, 16), tag);
            return tag;
        }
    }
}
