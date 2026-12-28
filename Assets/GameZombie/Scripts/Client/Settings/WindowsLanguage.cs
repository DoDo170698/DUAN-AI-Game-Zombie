using System;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>The language of the first start, before the player has chosen one.</summary>
    internal static class WindowsLanguage
    {
        /// <summary>Numbers in the list of countries of Windows. "World" stands for no country.</summary>
        internal const int Vietnam = 251, UnitedStates = 244, World = 39070;
        /// <summary>The time zone of Hanoi. Bangkok and Jakarta have the same.</summary>
        internal const string Hanoi = "SE Asia Standard Time";
        /// <summary>The same place in the words of macOS. Bangkok and Jakarta have names of their own there.</summary>
        internal const string Saigon = "Asia/Ho_Chi_Minh", OldSaigon = "Asia/Saigon";

        /// <summary>Vietnamese for whoever has Windows in Vietnamese or lives in Vietnam, English for everybody else.</summary>
        /// <param name="format">The culture for dates and numbers, such as "vi-VN".</param>
        /// <param name="country">Below zero when Windows does not say.</param>
        /// <param name="zone">The name Windows itself uses for its time zone. Null when it does not say.</param>
        public static GameLanguage Suggested(SystemLanguage windows, string format, int country, string zone) =>
            windows == SystemLanguage.Vietnamese || country == Vietnam || Speaks(format, "vi") || LeftAsItCame(windows, format, country) && (zone is Hanoi or Saigon or OldSaigon) ? GameLanguage.Vi : GameLanguage.En;

        /// <summary>In English and in the United States, as on many computers in Vietnam. Their clock is right all the same. Whoever has chosen Thailand or Indonesia is there.</summary>
        private static bool LeftAsItCame(SystemLanguage windows, string format, int country) =>
            windows == SystemLanguage.English && (country < 0 || country == UnitedStates || country == World) && (string.IsNullOrEmpty(format) || Speaks(format, "en"));

        private static bool Speaks(string format, string language) =>
            format != null && (format.Equals(language, StringComparison.OrdinalIgnoreCase) || format.StartsWith(language + "-", StringComparison.OrdinalIgnoreCase));

        public static GameLanguage Suggested()
        {
            (int country, string zone) = Place();
            GameLanguage language = Suggested(Application.systemLanguage, CultureInfo.CurrentCulture.Name, country, zone);
            Debug.Log("First start: Windows in " + Application.systemLanguage + ", formats of \"" + CultureInfo.CurrentCulture.Name + "\", country " + country + ", time zone \"" + zone + "\", so the game is in " + language + ".");
            return language;
        }

        internal static (int Country, string Zone) Place()
        {
            int country = -1;
            string zone = null;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            try
            {
                country = GetUserGeoID(Nation);
                var told = new byte[ZoneBytes];
                if (GetDynamicTimeZoneInformation(told) != uint.MaxValue) zone = Encoding.Unicode.GetString(told, ZoneNameAt, ZoneNameBytes).Split('\0')[0];
            }
            catch (Exception error) when (error is DllNotFoundException || error is EntryPointNotFoundException)
            {
                Debug.LogWarning("Windows does not say where it is: " + error.Message);
            }
#elif UNITY_STANDALONE_OSX
            zone = TimeZoneInfo.Local.Id;
#endif
            return (country, zone);
        }

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        private const int Nation = 16;
        // DYNAMIC_TIME_ZONE_INFORMATION. The name in it is the same in every language of Windows; that of TimeZoneInfo depends on the runtime.
        private const int ZoneBytes = 432, ZoneNameAt = 172, ZoneNameBytes = 256;
        [DllImport("kernel32.dll")] private static extern int GetUserGeoID(int kind);
        [DllImport("kernel32.dll")] private static extern uint GetDynamicTimeZoneInformation([Out] byte[] zone);
#endif
    }
}
