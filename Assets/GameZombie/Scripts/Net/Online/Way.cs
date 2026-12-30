using System;
using System.Net;

namespace GameZombie.Net
{
    /// <summary>Opens: the host sends it first, so that its router lets the guest in. Asks: the guest, to every address. Hears: the host has heard the guest from where this goes.</summary>
    internal enum WayKind : byte { None, Opens, Asks, Hears }

    /// <summary>
    /// The short packets with which two machines look for a way through their routers. A router lets a packet in when something was
    /// sent to that address before, so both sides send at the same time. Only who knows the code can write one.
    /// </summary>
    internal static class Way
    {
        public const byte Mark = 0xD5;
        private const int HeadBytes = 10, TagBytes = 16;
        public const int Bytes = HeadBytes + TagBytes;

        public static int Write(byte[] packet, byte[] key, WayKind kind, ulong session)
        {
            Buffer.BlockCopy(Sealed(key, kind, session), 0, packet, 0, Bytes);
            return Bytes;
        }

        public static bool TryRead(byte[] packet, int length, byte[] key, out WayKind kind, out ulong session)
        {
            (kind, session) = (WayKind.None, 0ul);
            if (length != Bytes || packet[0] != Mark || packet[1] < (byte)WayKind.Opens || packet[1] > (byte)WayKind.Hears) return false;
            for (int i = 0; i < 8; i++) session |= (ulong)packet[2 + i] << (8 * i);
            byte[] right = Sealed(key, (WayKind)packet[1], session);
            int difference = 0;
            for (int i = 0; i < Bytes; i++) difference |= right[i] ^ packet[i];
            if (difference == 0) kind = (WayKind)packet[1];
            return difference == 0;
        }

        private static byte[] Sealed(byte[] key, WayKind kind, ulong session)
        {
            var head = new byte[HeadBytes];
            head[0] = Mark;
            head[1] = (byte)kind;
            for (int i = 0; i < 8; i++) head[2 + i] = (byte)(session >> (8 * i));
            var packet = new byte[Bytes];
            head.CopyTo(packet, 0);
            Buffer.BlockCopy(Sha256.Mac(key, head), 0, packet, HeadBytes, TagBytes);
            return packet;
        }
    }
}
