using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;

namespace GameZombie.Net
{
    /// <summary>Knock: a guest wants to come in. Answer: the host to that guest. Moved: somebody else is the host from now on, so knock again.</summary>
    internal enum LetterKind : byte { None, Knock, Answer, Moved }

    /// <summary>
    /// What host and guest tell each other over a server of somebody else: where they can be reached. It is sealed with a key out of
    /// the code and has always the same length, so the server learns nothing but that two machines know the same topic.
    /// </summary>
    internal struct Letter
    {
        /// <summary>Raise it with every change of the letters or of the way in, up to the first packet of the room. The room itself tells other versions apart.</summary>
        private const byte Format = 1;
        private const int ContentBytes = 192, MostAddresses = 10;

        public LetterKind Kind;
        /// <summary>Of the guest who knocks; the answer has the same one.</summary>
        public ulong Session;
        /// <summary>How often the room has got a new host.</summary>
        public byte Reign;
        public List<IPEndPoint> Addresses;

        public string Seal(byte[] key)
        {
            var content = new byte[ChaChaPoly.NonceBytes + ContentBytes + ChaChaPoly.TagBytes];
            var text = new byte[ContentBytes];
            var writer = new BitWriter(text);
            writer.Write(Format, 8);
            writer.Write((uint)Kind, 8);
            writer.Write64(Session);
            writer.Write(Reign, 8);
            int count = Math.Min(Addresses?.Count ?? 0, MostAddresses);
            writer.Write((uint)count, 8);
            for (int i = 0; i < count; i++)
            {
                byte[] address = Addresses[i].Address.GetAddressBytes();
                writer.Write(address.Length == 16);
                writer.Write((uint)Addresses[i].Port, 16);
                foreach (byte part in address) writer.Write(part, 8);
            }
            var nonce = new byte[ChaChaPoly.NonceBytes];
            using (var random = RandomNumberGenerator.Create()) random.GetBytes(nonce);
            nonce.CopyTo(content, 0);
            text.CopyTo(content, nonce.Length);
            new ChaChaPoly(key).Seal(nonce, default, new Span<byte>(content, nonce.Length, ContentBytes), new Span<byte>(content, nonce.Length + ContentBytes, ChaChaPoly.TagBytes));
            // Letters, digits, - and _ only: no server has to change anything to pass it on.
            return Convert.ToBase64String(content).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        }

        /// <summary>False for anything that was not sealed with this key.</summary>
        public static bool TryOpen(byte[] key, string text, out Letter letter)
        {
            letter = default;
            const int Bytes = ChaChaPoly.NonceBytes + ContentBytes + ChaChaPoly.TagBytes;
            if (text == null || text.Length != (Bytes * 4 + 2) / 3) return false;
            byte[] content;
            try
            {
                content = Convert.FromBase64String(text.Replace('-', '+').Replace('_', '/').PadRight((Bytes + 2) / 3 * 4, '='));
            }
            catch (FormatException)
            {
                return false;
            }
            var sealedText = new Span<byte>(content, ChaChaPoly.NonceBytes, ContentBytes);
            if (content.Length != Bytes || !new ChaChaPoly(key).Open(new ReadOnlySpan<byte>(content, 0, ChaChaPoly.NonceBytes), default, sealedText, new ReadOnlySpan<byte>(content, Bytes - ChaChaPoly.TagBytes, ChaChaPoly.TagBytes))) return false;
            var reader = new BitReader(sealedText.ToArray(), ContentBytes);
            if (reader.Read(8) != Format) return false;
            letter.Kind = (LetterKind)reader.Read(8);
            letter.Session = reader.Read64();
            letter.Reign = (byte)reader.Read(8);
            letter.Addresses = new List<IPEndPoint>();
            for (int left = Math.Min((int)reader.Read(8), MostAddresses); left > 0; left--)
            {
                var address = new byte[reader.ReadBool() ? 16 : 4];
                int port = (int)reader.Read(16);
                for (int i = 0; i < address.Length; i++) address[i] = (byte)reader.Read(8);
                if (!reader.Failed && port != 0 && IsPlace(new IPAddress(address))) letter.Addresses.Add(new IPEndPoint(new IPAddress(address), port));
            }
            return !reader.Failed && letter.Kind != LetterKind.None && letter.Kind <= LetterKind.Moved;
        }

        /// <summary>One machine and not this one: nobody gets the players to send packets to groups or to themselves.</summary>
        internal static bool IsPlace(IPAddress address)
        {
            if (IPAddress.IsLoopback(address)) return false;
            byte[] parts = address.GetAddressBytes();
            if (address.AddressFamily == AddressFamily.InterNetwork) return parts[0] != 0 && parts[0] < 224;
            return parts[0] != 0xFF && !address.Equals(IPAddress.IPv6Any) && !address.IsIPv4MappedToIPv6 && !address.IsIPv6LinkLocal;
        }
    }
}
