using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace GameZombie.Net
{
    /// <summary>
    /// The name a player gives. It comes from a person or from another machine, so both ends clean it: no line breaks, no
    /// invisible or direction characters, no markup, and never longer than a table can show.
    /// </summary>
    public static class PlayerName
    {
        public const int MaxLength = 16;
        public const string Default = "Người chơi";
        private const int MostRead = 64, AccentsPerLetter = 2;
        private static readonly Regex Tag = new Regex("<[^<>]*>", RegexOptions.CultureInvariant);

        public static string Clean(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return Default;
            var kept = new StringBuilder(MostRead);
            foreach (char c in raw)
            {
                if (kept.Length >= MostRead) break;
                if (char.IsWhiteSpace(c)) kept.Append(' ');
                else if (IsText(c)) kept.Append(c);
            }
            string text = kept.ToString();
            for (string before = null; before != text;) text = Tag.Replace(before = text, "");
            text = text.Replace("<", "").Replace(">", "").Normalize(NormalizationForm.FormC);
            // Some keyboards type an accent as a character of its own. A letter keeps two; a pile of them would cover the next line.
            kept.Clear();
            int accents = AccentsPerLetter;
            foreach (char c in text)
            {
                accents = IsAccent(c) ? accents + 1 : c == ' ' ? AccentsPerLetter : 0;
                if (accents <= AccentsPerLetter && (c != ' ' || kept.Length > 0 && kept[kept.Length - 1] != ' ')) kept.Append(c);
            }
            text = kept.ToString().Trim();
            if (text.Length > MaxLength) text = text.Substring(0, MaxLength).Trim();
            return text.Length == 0 ? Default : text;
        }

        /// <summary>Adds " 2", " 3" and so on when somebody in the room already has the name.</summary>
        internal static string MakeUnique(string name, ICollection<string> taken)
        {
            string result = name;
            for (int number = 2; taken.Contains(result); number++)
            {
                string suffix = " " + number.ToString(CultureInfo.InvariantCulture);
                result = name.Substring(0, Math.Min(name.Length, MaxLength - suffix.Length)).TrimEnd() + suffix;
            }
            return result;
        }

        internal static void Write(BitWriter writer, string name)
        {
            writer.Write((uint)name.Length, 5);
            foreach (char c in name) writer.Write(c, 16);
        }

        internal static string Read(ref BitReader reader)
        {
            int length = (int)reader.Read(5);
            if (length > MaxLength) reader.Fail();
            if (reader.Failed) return Default;
            var text = new char[length];
            for (int i = 0; i < length; i++) text[i] = (char)reader.Read(16);
            return Clean(new string(text));
        }

        private static bool IsAccent(char c)
        {
            UnicodeCategory category = CharUnicodeInfo.GetUnicodeCategory(c);
            return category == UnicodeCategory.NonSpacingMark || category == UnicodeCategory.SpacingCombiningMark || category == UnicodeCategory.EnclosingMark;
        }

        private static bool IsText(char c)
        {
            switch (CharUnicodeInfo.GetUnicodeCategory(c))
            {
                case UnicodeCategory.Control:
                case UnicodeCategory.Format:
                case UnicodeCategory.Surrogate:
                case UnicodeCategory.PrivateUse:
                case UnicodeCategory.OtherNotAssigned:
                    return false;
                default:
                    return true;
            }
        }
    }
}
