using System;
using System.Net;

namespace GameZombie.Net
{
    /// <summary>The question "what is my address?" and its answer (RFC 5389), as far as it is needed here.</summary>
    internal static class Stun
    {
        public const int RequestBytes = 20, IdBytes = 12;
        private const int MappedAddress = 0x0001, XorMappedAddress = 0x0020;
        private static readonly byte[] Cookie = { 0x21, 0x12, 0xA4, 0x42 };

        /// <param name="id">Random, so that nobody can answer who has not seen the question.</param>
        public static int WriteRequest(byte[] packet, byte[] id)
        {
            Array.Clear(packet, 0, RequestBytes);
            packet[1] = 1;
            Cookie.CopyTo(packet, 4);
            Buffer.BlockCopy(id, 0, packet, 8, IdBytes);
            return RequestBytes;
        }

        /// <summary>False for anything that is no answer to this question.</summary>
        public static bool TryRead(byte[] packet, int length, byte[] id, out IPEndPoint address)
        {
            address = null;
            if (length < RequestBytes || length > packet.Length || packet[0] != 1 || packet[1] != 1 || RequestBytes + (packet[2] << 8 | packet[3]) > length) return false;
            for (int i = 0; i < Cookie.Length; i++) if (packet[4 + i] != Cookie[i]) return false;
            for (int i = 0; i < IdBytes; i++) if (packet[8 + i] != id[i]) return false;
            int end = RequestBytes + (packet[2] << 8 | packet[3]);
            for (int at = RequestBytes; at + 4 <= end;)
            {
                int kind = packet[at] << 8 | packet[at + 1], size = packet[at + 2] << 8 | packet[at + 3];
                at += 4;
                if (at + size > end) return false;
                bool mixed = kind == XorMappedAddress;
                // Routers that rewrite addresses in packets miss the mixed one, so it is the better one.
                if ((mixed || kind == MappedAddress && address == null) && size >= 8) address = Read(packet, at, size, mixed) ?? address;
                if (mixed && address != null) return true;
                at += size + 3 & ~3;
            }
            return address != null;
        }

        private static IPEndPoint Read(byte[] packet, int at, int size, bool mixed)
        {
            int bytes = packet[at + 1] == 1 ? 4 : packet[at + 1] == 2 ? 16 : 0;
            if (bytes == 0 || size < 4 + bytes) return null;
            var address = new byte[bytes];
            // Mixed with the cookie, and a long one with the number of the question as well, which follows it in the packet.
            for (int i = 0; i < bytes; i++) address[i] = (byte)(packet[at + 4 + i] ^ (mixed ? packet[4 + i] : 0));
            int port = (packet[at + 2] << 8 | packet[at + 3]) ^ (mixed ? Cookie[0] << 8 | Cookie[1] : 0);
            return port == 0 ? null : new IPEndPoint(new IPAddress(address), port);
        }
    }
}
