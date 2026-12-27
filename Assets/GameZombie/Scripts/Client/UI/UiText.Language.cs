using System;
using System.Globalization;
using GameZombie.Net;

namespace GameZombie.Client
{
    internal static partial class UiText
    {
        /// <summary>English instead of Vietnamese. Set at the start and when the setting changes; screens read their texts when they are built.</summary>
        public static bool English { get; set; }

        /// <summary>Both languages stand side by side, so that nobody adds a text in only one of them.</summary>
        internal static string T(string vietnamese, string english) => English ? english : vietnamese;

        /// <summary>Several texts in the order of an enum or of a setting, in both languages. Reading them allocates nothing.</summary>
        internal sealed class Words
        {
            public readonly string[] Vietnamese, English;

            public Words(params (string Vietnamese, string English)[] pairs)
            {
                Vietnamese = new string[pairs.Length];
                English = new string[pairs.Length];
                for (int i = 0; i < pairs.Length; i++) (Vietnamese[i], English[i]) = pairs[i];
            }

            public string[] Now => UiText.English ? English : Vietnamese;
        }

        // The setting itself. Whoever cannot read the language of the moment has to find it all the same, so these are the same in both.
        public const string Language = "Ngôn ngữ · Language";
        public static readonly string[] LanguageNames = { "Tiếng Việt", "English" };
        public static string LanguageNote => T("Giọng nói luôn là tiếng Việt. Phụ đề đi theo mục này.", "Voices are always Vietnamese. Subtitles follow this setting.");
        /// <summary>In the language it leads to.</summary>
        public static string SwitchLanguage => LanguageNames[English ? 0 : 1];

        // Numbers
        private static readonly CultureInfo Plain = CultureInfo.InvariantCulture;
        /// <summary>A comma in Vietnamese, a point in English.</summary>
        private static string Fraction(string number) => English ? number : number.Replace('.', ',');
        public static string Decimal(float value) => Fraction(value.ToString("0.0", Plain));
        private static string Number(float value) => Fraction(value.ToString("0.##", Plain));
        /// <summary>1.234 in Vietnamese, 1,234 in English.</summary>
        public static string Thousands(int number) => English ? number.ToString("#,0", Plain) : number.ToString("#,0", Plain).Replace(',', '.');
        /// <summary>English only: "1 round", "2 rounds". Vietnamese has no plural.</summary>
        private static string Many(int count, string one, string several) => count + Nb + (count == 1 ? one : several);

        /// <summary>What a room calls people who gave no name (PlayerName.MakeUnique), one for every seat.</summary>
        private static readonly Words Nameless = new Words((PlayerName.Default, "Player"), (PlayerName.Default + " 2", "Player 2"), (PlayerName.Default + " 3", "Player 3"),
            (PlayerName.Default + " 4", "Player 4"), (PlayerName.Default + " 5", "Player 5"), (PlayerName.Default + " 6", "Player 6"));
        /// <summary>For whoever gives no name.</summary>
        public static string NoName => Nameless.Now[0];
        /// <summary>The name as this player reads it. It is his own, only the one for people without a name has a language.</summary>
        public static string Called(string name)
        {
            int place = English ? Array.IndexOf(Nameless.Vietnamese, name) : -1;
            return place < 0 ? name : Nameless.English[place];
        }
    }
}
