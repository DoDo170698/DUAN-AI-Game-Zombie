using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace GameZombie.Net
{
    /// <summary>
    /// The signs that open a room from anywhere. They are made on the machine of the host and are the only secret: no server
    /// knows them, and whoever has them gets in.
    /// </summary>
    public static class RoomCode
    {
        public const int Length = 8;
        /// <summary>
        /// Without 0, O, 1, I and L, which look like each other. Also without vowels, D and W: a Vietnamese keyboard turns "DD", "W",
        /// or a vowel followed by S, F or a digit into one other letter while somebody types.
        /// </summary>
        public const string Signs = "23456789BCFGHJKMNPQRSTVXZ";
        private const int LongestCopy = 2000;

        public static string New()
        {
            var code = new StringBuilder(Length);
            var random = new byte[1];
            using (var source = RandomNumberGenerator.Create())
                while (code.Length < Length)
                {
                    source.GetBytes(random);
                    // The same chance for every sign: the last bytes, which are no whole round, are drawn again.
                    if (random[0] < 256 / Signs.Length * Signs.Length) code.Append(Signs[random[0] % Signs.Length]);
                }
            return code.ToString();
        }

        /// <summary>As people read and send it: K7XM-4QPT.</summary>
        public static string Show(string code) => code.Substring(0, Length / 2) + "-" + code.Substring(Length / 2);

        /// <summary>Takes small letters, spaces and dashes.</summary>
        public static bool TryRead(string text, out string code) => (code = Clean(text, out bool wrong)).Length == Length && !wrong;

        /// <summary>The code in something that was copied: "Mã phòng: K7XM-4QPT nha".</summary>
        public static bool TryFind(string text, out string code)
        {
            if (TryRead(text, out code)) return true;
            if (text == null) return false;
            // Somebody may have copied half a book.
            if (text.Length > LongestCopy) text = text.Substring(0, LongestCopy);
            // The two halves may share a word with the pair before them, as in "my code K7XM 4QPT".
            foreach (Match found in Regex.Matches(text, @"(?<![\p{L}\p{N}])(?=([\p{L}\p{N}]{4}[-–\s]{0,3}[\p{L}\p{N}]{4})(?![\p{L}\p{N}]))", RegexOptions.CultureInvariant))
                if (TryRead(found.Groups[1].Value, out code)) return true;
            return false;
        }

        /// <summary>Something in there cannot be in any code, so typing on does not help.</summary>
        public static bool IsWrong(string text) => Clean(text, out bool wrong).Length > Length || wrong;

        private static string Clean(string text, out bool wrong)
        {
            wrong = false;
            var code = new StringBuilder(Length);
            foreach (char typed in text ?? "")
            {
                if (char.IsWhiteSpace(typed) || char.IsPunctuation(typed)) continue;
                char sign = char.ToUpperInvariant(typed);
                if (Signs.IndexOf(sign) < 0) wrong = true;
                else if (code.Length <= Length) code.Append(sign);
            }
            return code.ToString();
        }
    }

    /// <summary>What both sides work out of a code. It takes about half a second, so that nobody can try all codes at home.</summary>
    internal sealed class RoomKeys
    {
        private const int Rounds = 300000;

        /// <summary>Where the invitations lie. Says nothing about the code, the game or the room.</summary>
        public readonly string Topic;
        /// <summary>For the invitations, for the packets that open a way, and for the line itself.</summary>
        public readonly byte[] Mail, Way, Line;

        internal RoomKeys(byte[] master)
        {
            var topic = new StringBuilder();
            foreach (byte part in Sha256.Expand(master, Encoding.ASCII.GetBytes("topic"), 16)) topic.Append(part.ToString("x2"));
            Topic = topic.ToString();
            Mail = Sha256.Expand(master, Encoding.ASCII.GetBytes("mail"), ChaChaPoly.KeyBytes);
            Way = Sha256.Expand(master, Encoding.ASCII.GetBytes("way"), Sha256.Bytes);
            Line = Sha256.Expand(master, Encoding.ASCII.GetBytes("line"), Sha256.Bytes);
        }

        public static RoomKeys From(string code) => new RoomKeys(Sha256.Slow(Encoding.ASCII.GetBytes(code), Encoding.ASCII.GetBytes("room code 1"), Rounds));

        /// <summary>Away from the main thread. The last code is kept: a room that changes its host has the same one.</summary>
        public static Task<RoomKeys> Derive(string code)
        {
            if (_last.Code != code) _last = (code, Task.Run(() => From(code)));
            return _last.Keys;
        }

        private static (string Code, Task<RoomKeys> Keys) _last;
    }
}
