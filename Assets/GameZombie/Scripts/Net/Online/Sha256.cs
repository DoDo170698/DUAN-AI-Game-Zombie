using System;

namespace GameZombie.Net
{
    /// <summary>
    /// SHA-256 (FIPS 180-4) and what is made of it: HMAC, HKDF (RFC 5869) and PBKDF2 (RFC 8018). Plain C#, so that every machine
    /// comes to the same keys, and because the one of Mono allocates in every one of the many rounds of PBKDF2. For keys, not for packets.
    /// </summary>
    internal static class Sha256
    {
        public const int Bytes = 32;
        private const int BlockBytes = 64, LengthAt = 56;

        private static readonly uint[] Start = { 0x6A09E667, 0xBB67AE85, 0x3C6EF372, 0xA54FF53A, 0x510E527F, 0x9B05688C, 0x1F83D9AB, 0x5BE0CD19 };
        private static readonly uint[] K =
        {
            0x428A2F98, 0x71374491, 0xB5C0FBCF, 0xE9B5DBA5, 0x3956C25B, 0x59F111F1, 0x923F82A4, 0xAB1C5ED5, 0xD807AA98, 0x12835B01, 0x243185BE, 0x550C7DC3, 0x72BE5D74, 0x80DEB1FE, 0x9BDC06A7, 0xC19BF174,
            0xE49B69C1, 0xEFBE4786, 0x0FC19DC6, 0x240CA1CC, 0x2DE92C6F, 0x4A7484AA, 0x5CB0A9DC, 0x76F988DA, 0x983E5152, 0xA831C66D, 0xB00327C8, 0xBF597FC7, 0xC6E00BF3, 0xD5A79147, 0x06CA6351, 0x14292967,
            0x27B70A85, 0x2E1B2138, 0x4D2C6DFC, 0x53380D13, 0x650A7354, 0x766A0ABB, 0x81C2C92E, 0x92722C85, 0xA2BFE8A1, 0xA81A664B, 0xC24B8B70, 0xC76C51A3, 0xD192E819, 0xD6990624, 0xF40E3585, 0x106AA070,
            0x19A4C116, 0x1E376C08, 0x2748774C, 0x34B0BCB5, 0x391C0CB3, 0x4ED8AA4A, 0x5B9CCA4F, 0x682E6FF3, 0x748F82EE, 0x78A5636F, 0x84C87814, 0x8CC70208, 0x90BEFFFA, 0xA4506CEB, 0xBEF9A3F7, 0xC67178F2
        };

        /// <summary>The hash of all parts in a row.</summary>
        public static byte[] Hash(params byte[][] parts) => Finish((uint[])Start.Clone(), 0L, parts);

        /// <summary>HMAC-SHA256 over all parts in a row.</summary>
        public static byte[] Mac(byte[] key, params byte[][] parts)
        {
            (uint[] inner, uint[] outer) = Pads(key);
            return Finish(outer, BlockBytes, Finish(inner, BlockBytes, parts));
        }

        /// <summary>First half of HKDF: any secret becomes an even key.</summary>
        public static byte[] Extract(byte[] salt, byte[] secret) => Mac(salt, secret);

        /// <summary>Second half of HKDF: many keys out of one. <paramref name="info"/> says what for.</summary>
        public static byte[] Expand(byte[] key, byte[] info, int length)
        {
            var result = new byte[length];
            var last = Array.Empty<byte>();
            for (int at = 0, block = 1; at < length; at += Bytes, block++)
            {
                last = Mac(key, last, info, new[] { (byte)block });
                Buffer.BlockCopy(last, 0, result, at, Math.Min(Bytes, length - at));
            }
            return result;
        }

        /// <summary>PBKDF2-HMAC-SHA256, one block. Slow on purpose: never on the main thread.</summary>
        public static byte[] Slow(byte[] secret, byte[] salt, int rounds)
        {
            (uint[] inner, uint[] outer) = Pads(secret);
            byte[] first = Mac(secret, salt, new byte[] { 0, 0, 0, 1 });
            var sum = new uint[8];
            uint[] w = new uint[64], state = new uint[8];
            // Both hashes of a round are one block: 32 bytes, the end mark and the length of 64 + 32 bytes.
            for (int i = 0; i < 8; i++) sum[i] = state[i] = Word(first, 4 * i);
            for (int round = 1; round < rounds; round++)
            {
                Next(state, inner, w);
                Next(state, outer, w);
                for (int i = 0; i < 8; i++) sum[i] ^= state[i];
            }
            return ToBytes(sum);
        }

        private static void Next(uint[] state, uint[] pad, uint[] w)
        {
            for (int i = 0; i < 8; i++)
            {
                w[i] = state[i];
                state[i] = pad[i];
            }
            w[8] = 0x80000000u;
            for (int i = 9; i < 15; i++) w[i] = 0u;
            w[15] = (BlockBytes + Bytes) * 8;
            Compress(state, w);
        }

        private static (uint[] Inner, uint[] Outer) Pads(byte[] key)
        {
            if (key.Length > BlockBytes) key = Hash(key);
            byte[] inner = new byte[BlockBytes], outer = new byte[BlockBytes];
            for (int i = 0; i < BlockBytes; i++)
            {
                byte part = i < key.Length ? key[i] : (byte)0;
                inner[i] = (byte)(part ^ 0x36);
                outer[i] = (byte)(part ^ 0x5C);
            }
            uint[] first = (uint[])Start.Clone(), second = (uint[])Start.Clone();
            var w = new uint[64];
            Compress(first, inner, w);
            Compress(second, outer, w);
            return (first, second);
        }

        /// <param name="before">Bytes that are in the state already.</param>
        private static byte[] Finish(uint[] state, long before, params byte[][] parts)
        {
            var block = new byte[BlockBytes];
            var w = new uint[64];
            int filled = 0;
            foreach (byte[] part in parts)
            {
                before += part.Length;
                for (int at = 0; at < part.Length;)
                {
                    int taken = Math.Min(BlockBytes - filled, part.Length - at);
                    Buffer.BlockCopy(part, at, block, filled, taken);
                    at += taken;
                    if ((filled += taken) < BlockBytes) break;
                    Compress(state, block, w);
                    filled = 0;
                }
            }
            block[filled++] = 0x80;
            Array.Clear(block, filled, BlockBytes - filled);
            if (filled > LengthAt)
            {
                Compress(state, block, w);
                Array.Clear(block, 0, BlockBytes);
            }
            for (int i = 0; i < 8; i++) block[BlockBytes - 1 - i] = (byte)(before * 8L >> (8 * i));
            Compress(state, block, w);
            return ToBytes(state);
        }

        private static uint Word(byte[] data, int at) => (uint)(data[at] << 24 | data[at + 1] << 16 | data[at + 2] << 8 | data[at + 3]);

        private static byte[] ToBytes(uint[] state)
        {
            var result = new byte[Bytes];
            for (int i = 0; i < Bytes; i++) result[i] = (byte)(state[i / 4] >> (24 - 8 * (i % 4)));
            return result;
        }

        private static void Compress(uint[] state, byte[] block, uint[] w)
        {
            for (int i = 0; i < 16; i++) w[i] = Word(block, 4 * i);
            Compress(state, w);
        }

        private static void Compress(uint[] state, uint[] w)
        {
            for (int i = 16; i < 64; i++)
            {
                uint x = w[i - 15], y = w[i - 2];
                w[i] = w[i - 16] + w[i - 7] + ((x >> 7 | x << 25) ^ (x >> 18 | x << 14) ^ x >> 3) + ((y >> 17 | y << 15) ^ (y >> 19 | y << 13) ^ y >> 10);
            }
            uint a = state[0], b = state[1], c = state[2], d = state[3], e = state[4], f = state[5], g = state[6], h = state[7];
            for (int i = 0; i < 64; i++)
            {
                uint one = h + ((e >> 6 | e << 26) ^ (e >> 11 | e << 21) ^ (e >> 25 | e << 7)) + (g ^ e & (f ^ g)) + K[i] + w[i];
                uint two = ((a >> 2 | a << 30) ^ (a >> 13 | a << 19) ^ (a >> 22 | a << 10)) + (a & b | c & (a | b));
                (h, g, f, e, d, c, b, a) = (g, f, e, d + one, c, b, a, one + two);
            }
            state[0] += a;
            state[1] += b;
            state[2] += c;
            state[3] += d;
            state[4] += e;
            state[5] += f;
            state[6] += g;
            state[7] += h;
        }
    }
}
