using System;
using System.Security.Cryptography;

namespace GameZombie.Net
{
    /// <summary>
    /// Agrees on a secret in front of everybody (RFC 7748): each side sends its public key and works out the same 32 bytes. The
    /// numbers are kept in ten limbs of 26 and 25 bits by turns, as in the public domain code "ref10", and no branch depends on a secret.
    /// </summary>
    internal static class X25519
    {
        public const int Bytes = 32;
        private static readonly byte[] BasePoint = { 9, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 };

        /// <summary>A number modulo 2^255 - 19. Fields instead of an array: Mono checks every index.</summary>
        private struct Number { public int A, B, C, D, E, F, G, H, I, J; }

        public static byte[] NewPrivateKey()
        {
            var key = new byte[Bytes];
            using (var random = RandomNumberGenerator.Create()) random.GetBytes(key);
            return key;
        }

        public static byte[] PublicKey(byte[] privateKey) => Multiply(privateKey, BasePoint);

        /// <returns>Null for a public key that would make the secret the same for everybody.</returns>
        public static byte[] Agree(byte[] privateKey, byte[] publicKey)
        {
            byte[] secret = Multiply(privateKey, publicKey);
            int any = 0;
            foreach (byte part in secret) any |= part;
            return any == 0 ? null : secret;
        }

        /// <summary>The function X25519 of the RFC: a Montgomery ladder over the bits of the scalar.</summary>
        internal static byte[] Multiply(byte[] scalar, byte[] point)
        {
            var k = (byte[])scalar.Clone();
            k[0] &= 248;
            k[31] = (byte)(k[31] & 127 | 64);
            Number x1 = Read(point), x2 = new Number { A = 1 }, z2 = default, x3 = x1, z3 = x2;
            int swap = 0;
            for (int t = 254; t >= 0; t--)
            {
                int bit = k[t / 8] >> (t % 8) & 1;
                Swap(ref x2, ref x3, swap ^ bit);
                Swap(ref z2, ref z3, swap ^ bit);
                swap = bit;
                Add(out Number a, x2, z2);
                Subtract(out Number b, x2, z2);
                Add(out Number c, x3, z3);
                Subtract(out Number d, x3, z3);
                Multiply(out d, d, a);
                Multiply(out c, c, b);
                Square(out a, a);
                Square(out b, b);
                Add(out x3, d, c);
                Subtract(out z3, d, c);
                Square(out x3, x3);
                Square(out z3, z3);
                Multiply(out z3, z3, x1);
                Subtract(out Number e, a, b);
                Multiply(out x2, a, b);
                // (A - 2) / 4 of the curve.
                Carry(out b, e.A * 121665L, e.B * 121665L, e.C * 121665L, e.D * 121665L, e.E * 121665L, e.F * 121665L, e.G * 121665L, e.H * 121665L, e.I * 121665L, e.J * 121665L);
                Add(out b, b, a);
                Multiply(out z2, e, b);
            }
            Swap(ref x2, ref x3, swap);
            Swap(ref z2, ref z3, swap);
            Invert(out z2, z2);
            Multiply(out x2, x2, z2);
            return Write(x2);
        }

        /// <summary>One divided by z is z to the power of p - 2.</summary>
        private static void Invert(out Number h, in Number z)
        {
            Square(out Number two, z);
            Squares(out Number nine, two, 2);
            Multiply(out nine, nine, z);
            Multiply(out Number eleven, nine, two);
            Square(out Number ones, eleven);
            // From here on ones is z to the power of 2^n - 1, with n = 5, 10, 20, 40, 50, 100, 200, 250.
            Multiply(out Number five, ones, nine);
            Squares(out ones, five, 5);
            Multiply(out Number ten, ones, five);
            Squares(out ones, ten, 10);
            Multiply(out Number twenty, ones, ten);
            Squares(out ones, twenty, 20);
            Multiply(out ones, ones, twenty);
            Squares(out ones, ones, 10);
            Multiply(out Number fifty, ones, ten);
            Squares(out ones, fifty, 50);
            Multiply(out Number hundred, ones, fifty);
            Squares(out ones, hundred, 100);
            Multiply(out ones, ones, hundred);
            Squares(out ones, ones, 50);
            Multiply(out ones, ones, fifty);
            Squares(out ones, ones, 5);
            Multiply(out h, ones, eleven);
        }

        private static void Squares(out Number h, in Number f, int times)
        {
            Square(out h, f);
            for (int i = 1; i < times; i++) Square(out h, h);
        }

        private static void Swap(ref Number f, ref Number g, int swap)
        {
            int mask = -swap, x;
            x = mask & (f.A ^ g.A); f.A ^= x; g.A ^= x;
            x = mask & (f.B ^ g.B); f.B ^= x; g.B ^= x;
            x = mask & (f.C ^ g.C); f.C ^= x; g.C ^= x;
            x = mask & (f.D ^ g.D); f.D ^= x; g.D ^= x;
            x = mask & (f.E ^ g.E); f.E ^= x; g.E ^= x;
            x = mask & (f.F ^ g.F); f.F ^= x; g.F ^= x;
            x = mask & (f.G ^ g.G); f.G ^= x; g.G ^= x;
            x = mask & (f.H ^ g.H); f.H ^= x; g.H ^= x;
            x = mask & (f.I ^ g.I); f.I ^= x; g.I ^= x;
            x = mask & (f.J ^ g.J); f.J ^= x; g.J ^= x;
        }

        private static void Add(out Number h, in Number f, in Number g) =>
            (h.A, h.B, h.C, h.D, h.E, h.F, h.G, h.H, h.I, h.J) = (f.A + g.A, f.B + g.B, f.C + g.C, f.D + g.D, f.E + g.E, f.F + g.F, f.G + g.G, f.H + g.H, f.I + g.I, f.J + g.J);

        private static void Subtract(out Number h, in Number f, in Number g) =>
            (h.A, h.B, h.C, h.D, h.E, h.F, h.G, h.H, h.I, h.J) = (f.A - g.A, f.B - g.B, f.C - g.C, f.D - g.D, f.E - g.E, f.F - g.F, f.G - g.G, f.H - g.H, f.I - g.I, f.J - g.J);

        private static void Multiply(out Number h, in Number f, in Number g)
        {
            long f0 = f.A, f1 = f.B, f2 = f.C, f3 = f.D, f4 = f.E, f5 = f.F, f6 = f.G, f7 = f.H, f8 = f.I, f9 = f.J;
            long g0 = g.A, g1 = g.B, g2 = g.C, g3 = g.D, g4 = g.E, g5 = g.F, g6 = g.G, g7 = g.H, g8 = g.I, g9 = g.J;
            // What goes beyond 255 bits comes back 19 times, and two odd limbs count double.
            long m1 = 19 * g1, m2 = 19 * g2, m3 = 19 * g3, m4 = 19 * g4, m5 = 19 * g5, m6 = 19 * g6, m7 = 19 * g7, m8 = 19 * g8, m9 = 19 * g9;
            long d1 = 2 * f1, d3 = 2 * f3, d5 = 2 * f5, d7 = 2 * f7, d9 = 2 * f9;
            Carry(out h,
                f0 * g0 + d1 * m9 + f2 * m8 + d3 * m7 + f4 * m6 + d5 * m5 + f6 * m4 + d7 * m3 + f8 * m2 + d9 * m1,
                f0 * g1 + f1 * g0 + f2 * m9 + f3 * m8 + f4 * m7 + f5 * m6 + f6 * m5 + f7 * m4 + f8 * m3 + f9 * m2,
                f0 * g2 + d1 * g1 + f2 * g0 + d3 * m9 + f4 * m8 + d5 * m7 + f6 * m6 + d7 * m5 + f8 * m4 + d9 * m3,
                f0 * g3 + f1 * g2 + f2 * g1 + f3 * g0 + f4 * m9 + f5 * m8 + f6 * m7 + f7 * m6 + f8 * m5 + f9 * m4,
                f0 * g4 + d1 * g3 + f2 * g2 + d3 * g1 + f4 * g0 + d5 * m9 + f6 * m8 + d7 * m7 + f8 * m6 + d9 * m5,
                f0 * g5 + f1 * g4 + f2 * g3 + f3 * g2 + f4 * g1 + f5 * g0 + f6 * m9 + f7 * m8 + f8 * m7 + f9 * m6,
                f0 * g6 + d1 * g5 + f2 * g4 + d3 * g3 + f4 * g2 + d5 * g1 + f6 * g0 + d7 * m9 + f8 * m8 + d9 * m7,
                f0 * g7 + f1 * g6 + f2 * g5 + f3 * g4 + f4 * g3 + f5 * g2 + f6 * g1 + f7 * g0 + f8 * m9 + f9 * m8,
                f0 * g8 + d1 * g7 + f2 * g6 + d3 * g5 + f4 * g4 + d5 * g3 + f6 * g2 + d7 * g1 + f8 * g0 + d9 * m9,
                f0 * g9 + f1 * g8 + f2 * g7 + f3 * g6 + f4 * g5 + f5 * g4 + f6 * g3 + f7 * g2 + f8 * g1 + f9 * g0);
        }

        /// <summary>The same as multiplying by itself, with half of the products.</summary>
        private static void Square(out Number h, in Number f)
        {
            long f0 = f.A, f1 = f.B, f2 = f.C, f3 = f.D, f4 = f.E, f5 = f.F, f6 = f.G, f7 = f.H, f8 = f.I, f9 = f.J;
            long d0 = 2 * f0, d1 = 2 * f1, d2 = 2 * f2, d3 = 2 * f3, d4 = 2 * f4, d5 = 2 * f5, d6 = 2 * f6, d7 = 2 * f7;
            long m5 = 38 * f5, m6 = 19 * f6, m7 = 38 * f7, m8 = 19 * f8, m9 = 38 * f9;
            Carry(out h,
                f0 * f0 + d1 * m9 + d2 * m8 + d3 * m7 + d4 * m6 + f5 * m5,
                d0 * f1 + f2 * m9 + d3 * m8 + f4 * m7 + d5 * m6,
                d0 * f2 + d1 * f1 + d3 * m9 + d4 * m8 + d5 * m7 + f6 * m6,
                d0 * f3 + d1 * f2 + f4 * m9 + d5 * m8 + f6 * m7,
                d0 * f4 + d1 * d3 + f2 * f2 + d5 * m9 + d6 * m8 + f7 * m7,
                d0 * f5 + d1 * f4 + d2 * f3 + f6 * m9 + d7 * m8,
                d0 * f6 + d1 * d5 + d2 * f4 + d3 * f3 + d7 * m9 + f8 * m8,
                d0 * f7 + d1 * f6 + d2 * f5 + d3 * f4 + f8 * m9,
                d0 * f8 + d1 * d7 + d2 * f6 + d3 * d5 + f4 * f4 + f9 * m9,
                d0 * f9 + d1 * f8 + d2 * f7 + d3 * f6 + d4 * f5);
        }

        /// <summary>Brings every limb back to its size.</summary>
        private static void Carry(out Number h, long h0, long h1, long h2, long h3, long h4, long h5, long h6, long h7, long h8, long h9)
        {
            const long Half26 = 1L << 25, Half25 = 1L << 24;
            long over;
            over = h0 + Half26 >> 26; h1 += over; h0 -= over << 26;
            over = h4 + Half26 >> 26; h5 += over; h4 -= over << 26;
            over = h1 + Half25 >> 25; h2 += over; h1 -= over << 25;
            over = h5 + Half25 >> 25; h6 += over; h5 -= over << 25;
            over = h2 + Half26 >> 26; h3 += over; h2 -= over << 26;
            over = h6 + Half26 >> 26; h7 += over; h6 -= over << 26;
            over = h3 + Half25 >> 25; h4 += over; h3 -= over << 25;
            over = h7 + Half25 >> 25; h8 += over; h7 -= over << 25;
            over = h4 + Half26 >> 26; h5 += over; h4 -= over << 26;
            over = h8 + Half26 >> 26; h9 += over; h8 -= over << 26;
            over = h9 + Half25 >> 25; h0 += over * 19; h9 -= over << 25;
            over = h0 + Half26 >> 26; h1 += over; h0 -= over << 26;
            (h.A, h.B, h.C, h.D, h.E, h.F, h.G, h.H, h.I, h.J) = ((int)h0, (int)h1, (int)h2, (int)h3, (int)h4, (int)h5, (int)h6, (int)h7, (int)h8, (int)h9);
        }

        private static Number Read(byte[] s)
        {
            long Three(int at) => s[at] | (long)s[at + 1] << 8 | (long)s[at + 2] << 16;
            long Four(int at) => Three(at) | (long)s[at + 3] << 24;
            Carry(out Number h, Four(0), Three(4) << 6, Three(7) << 5, Three(10) << 3, Three(13) << 2, Four(16), Three(20) << 7, Three(23) << 5, Three(26) << 4, (Three(29) & 0x7FFFFF) << 2);
            return h;
        }

        private static byte[] Write(in Number n)
        {
            int[] h = { n.A, n.B, n.C, n.D, n.E, n.F, n.G, n.H, n.I, n.J };
            // Below p first: the number may be p or more, or less than nothing.
            int over = 19 * h[9] + (1 << 24) >> 25;
            for (int i = 0; i < 10; i++) over = h[i] + over >> (26 - i % 2);
            h[0] += 19 * over;
            var result = new byte[Bytes];
            ulong bits = 0ul;
            int carry = 0, have = 0, at = 0;
            for (int i = 0; i < 10; i++)
            {
                int width = 26 - i % 2, limb = h[i] + carry;
                carry = limb >> width;
                bits |= (ulong)(uint)(limb - (carry << width)) << have;
                for (have += width; have >= 8; have -= 8, bits >>= 8) result[at++] = (byte)bits;
            }
            result[at] = (byte)bits;
            return result;
        }
    }
}
