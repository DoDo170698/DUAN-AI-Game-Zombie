using System;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using GameZombie.Net;
using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>When the microphone counts. In the order of the settings row.</summary>
    public enum MicMode { Off, Hold, Open }

    /// <summary>What the player reads. The file has the names in small letters.</summary>
    public enum GameLanguage { Vi, En }

    /// <summary>What the player can change (03-architecture.md section 4.1). Rows appear in the settings screen slice by slice.</summary>
    public sealed class GameSettings
    {
        public const float MinSensitivity = 0.2f, MaxSensitivity = 3f;
        private const int AllSpecials = 1 << (int)SpecialKind.Helmet | 1 << (int)SpecialKind.Speaker | 1 << (int)SpecialKind.Mannequin |
            1 << (int)SpecialKind.Guard | 1 << (int)SpecialKind.Showman | 1 << (int)SpecialKind.Cable | 1 << (int)SpecialKind.Porter;

        /// <summary>Vietnamese also for a file from before there was a choice: nobody finds his game in another language after an update.</summary>
        public GameLanguage language = GameLanguage.Vi;
        public float mouseSensitivity = 1f;
        /// <summary>The keys the player has changed, as KeyMap writes them. Empty is all of them where they were.</summary>
        public string keys = "";
        /// <summary>How fast the right stick of a gamepad turns the view.</summary>
        public float padSensitivity = 1f;
        public bool padInvertY;
        /// <summary>The view turns slower while the crosshair of a gamepad passes over a zombie.</summary>
        public bool aimAssist = true;
        public bool rumble = true;
        public int masterVolume = 80;
        /// <summary>What the characters and the loudspeakers say. Not the microphone.</summary>
        public int speechVolume = 100;
        /// <summary>The other people in a room.</summary>
        public int voiceVolume = 100;
        public bool subtitles = true;
        /// <summary>The sounds of special zombies and the boss in words, with an arrow to where they come from.</summary>
        public bool soundCaptions;
        public TeamTalk teamTalk = TeamTalk.Full;
        /// <summary>The player's own character speaks by himself.</summary>
        public bool ownTalk = true;
        public MicMode micMode = MicMode.Off;
        /// <summary>Name of the recording device; empty is the default one of Windows.</summary>
        public string micDevice = "";
        /// <summary>Quieter sound counts as silence. LoudnessMeter has the scale.</summary>
        public int micThreshold = 30;
        /// <summary>The others in a room hear the player. Switching the microphone off takes it back, so nobody is heard who has forgotten it.</summary>
        public bool voiceToTeam;
        /// <summary>The player was told once what the microphone does in a match.</summary>
        public bool micHintShown;
        public bool reduceFlashes, reduceCameraShake;
        /// <summary>For the matches this machine leads: alone, and as the host of a room for everybody in it.</summary>
        public bool longWarnings;
        public WeaponId primaryWeapon = WeaponId.Rifle;
        public bool flashlight = true;
        public GraphicsTier qualityTier = GraphicsTier.High;
        /// <summary>Seen from the tier High on, and never together with reduceCameraShake.</summary>
        public bool motionBlur = false;
        public int brightness = 50;
        public bool reduceGore;
        /// <summary>What the player typed, never the name of the Windows account or of the machine.</summary>
        public string playerName = PlayerName.Default;
        /// <summary>Address of the last room that was joined by hand.</summary>
        public string lastAddress = "";
        /// <summary>One bit per SpecialKind the player's team has countered once. Those get no hint any more.</summary>
        public int specialsLearned;

        public void Clamp()
        {
            mouseSensitivity = Mathf.Clamp(mouseSensitivity, MinSensitivity, MaxSensitivity);
            padSensitivity = Mathf.Clamp(padSensitivity, MinSensitivity, MaxSensitivity);
            // Whatever cannot be is left out, so what is kept is what is used.
            keys = KeyMap.Parse(keys).ToText();
            masterVolume = Mathf.Clamp(masterVolume, 0, 100);
            speechVolume = Mathf.Clamp(speechVolume, 0, 100);
            voiceVolume = Mathf.Clamp(voiceVolume, 0, 100);
            voiceToTeam &= micMode != MicMode.Off;
            micThreshold = Mathf.Clamp(micThreshold, 0, 100);
            micDevice ??= "";
            brightness = Mathf.Clamp(brightness, 0, 100);
            if (primaryWeapon != WeaponId.Shotgun) primaryWeapon = WeaponId.Rifle;
            playerName = PlayerName.Clean(playerName);
            if (!UdpTransport.IsAddress(lastAddress)) lastAddress = "";
            specialsLearned &= AllSpecials;
        }

        public string ToJson()
        {
            var json = new StringBuilder("{\n");
            void Line(string key, string value, bool last = false) =>
                json.Append("  \"").Append(key).Append("\": ").Append(value).Append(last ? "\n}\n" : ",\n");
            Line(nameof(language), "\"" + language.ToString().ToLowerInvariant() + "\"");
            Line(nameof(mouseSensitivity), mouseSensitivity.ToString("0.0#", CultureInfo.InvariantCulture));
            Line(nameof(keys), Quoted(keys));
            Line(nameof(padSensitivity), padSensitivity.ToString("0.0#", CultureInfo.InvariantCulture));
            Line(nameof(padInvertY), padInvertY ? "true" : "false");
            Line(nameof(aimAssist), aimAssist ? "true" : "false");
            Line(nameof(rumble), rumble ? "true" : "false");
            Line(nameof(masterVolume), masterVolume.ToString(CultureInfo.InvariantCulture));
            Line(nameof(speechVolume), speechVolume.ToString(CultureInfo.InvariantCulture));
            Line(nameof(voiceVolume), voiceVolume.ToString(CultureInfo.InvariantCulture));
            Line(nameof(subtitles), subtitles ? "true" : "false");
            Line(nameof(soundCaptions), soundCaptions ? "true" : "false");
            Line(nameof(teamTalk), "\"" + teamTalk.ToString().ToLowerInvariant() + "\"");
            Line(nameof(ownTalk), ownTalk ? "true" : "false");
            Line(nameof(micMode), "\"" + micMode.ToString().ToLowerInvariant() + "\"");
            Line(nameof(micDevice), Quoted(micDevice));
            Line(nameof(micThreshold), micThreshold.ToString(CultureInfo.InvariantCulture));
            Line(nameof(voiceToTeam), voiceToTeam ? "true" : "false");
            Line(nameof(micHintShown), micHintShown ? "true" : "false");
            Line(nameof(reduceFlashes), reduceFlashes ? "true" : "false");
            Line(nameof(reduceCameraShake), reduceCameraShake ? "true" : "false");
            Line(nameof(longWarnings), longWarnings ? "true" : "false");
            Line(nameof(primaryWeapon), primaryWeapon == WeaponId.Shotgun ? "\"shotgun\"" : "\"rifle\"");
            Line(nameof(flashlight), flashlight ? "true" : "false");
            Line(nameof(qualityTier), "\"" + qualityTier.ToString().ToLowerInvariant() + "\"");
            Line(nameof(motionBlur), motionBlur ? "true" : "false");
            Line(nameof(brightness), brightness.ToString(CultureInfo.InvariantCulture));
            Line(nameof(reduceGore), reduceGore ? "true" : "false");
            Line(nameof(playerName), "\"" + playerName.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"");
            Line(nameof(lastAddress), "\"" + lastAddress + "\"");
            Line(nameof(specialsLearned), specialsLearned.ToString(CultureInfo.InvariantCulture), last: true);
            return json.ToString();
        }

        /// <summary>Text from outside, such as the name of a device. Control characters are dropped.</summary>
        private static string Quoted(string text) =>
            "\"" + Regex.Replace(text, @"[\x00-\x1F]", "").Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";

        /// <summary>
        /// Every key is read on its own, so one bad value costs only itself. JsonUtility cannot tell a missing key or a
        /// wrong type from a real value. <paramref name="complete"/> is false when anything had to be replaced.
        /// </summary>
        public static GameSettings Parse(string json, out bool complete)
        {
            var result = new GameSettings();
            bool all = true;
            string Raw(string key, string pattern)
            {
                Match match = Regex.Match(json ?? "", "\"" + key + "\"\\s*:\\s*(" + pattern + ")\\s*(?=[,}])");
                if (!match.Success) all = false;
                return match.Success ? match.Groups[1].Value : null;
            }
            float Number(string key, float fallback) =>
                float.TryParse(Raw(key, @"-?\d+(?:\.\d+)?"), NumberStyles.Float, CultureInfo.InvariantCulture, out float value) ? value : fallback;
            bool Flag(string key, bool fallback) => bool.TryParse(Raw(key, "true|false"), out bool value) ? value : fallback;

            string tongue = Raw(nameof(language), "\"vi\"|\"en\"");
            if (tongue != null) result.language = (GameLanguage)Enum.Parse(typeof(GameLanguage), tongue.Trim('"'), true);
            result.mouseSensitivity = Number(nameof(mouseSensitivity), result.mouseSensitivity);
            result.keys = Raw(nameof(keys), @"""[A-Za-z0-9=;<>/ ]*""")?.Trim('"') ?? result.keys;
            result.padSensitivity = Number(nameof(padSensitivity), result.padSensitivity);
            result.padInvertY = Flag(nameof(padInvertY), result.padInvertY);
            result.aimAssist = Flag(nameof(aimAssist), result.aimAssist);
            result.rumble = Flag(nameof(rumble), result.rumble);
            result.masterVolume = Mathf.RoundToInt(Mathf.Clamp(Number(nameof(masterVolume), result.masterVolume), -1f, 101f));
            result.speechVolume = Mathf.RoundToInt(Mathf.Clamp(Number(nameof(speechVolume), result.speechVolume), -1f, 101f));
            result.voiceVolume = Mathf.RoundToInt(Mathf.Clamp(Number(nameof(voiceVolume), result.voiceVolume), -1f, 101f));
            result.subtitles = Flag(nameof(subtitles), result.subtitles);
            result.soundCaptions = Flag(nameof(soundCaptions), result.soundCaptions);
            string talk = Raw(nameof(teamTalk), "\"full\"|\"important\"|\"off\"");
            if (talk != null) result.teamTalk = (TeamTalk)Enum.Parse(typeof(TeamTalk), talk.Trim('"'), true);
            result.ownTalk = Flag(nameof(ownTalk), result.ownTalk);
            string mic = Raw(nameof(micMode), "\"off\"|\"hold\"|\"open\"");
            if (mic != null) result.micMode = (MicMode)Enum.Parse(typeof(MicMode), mic.Trim('"'), true);
            string device = Raw(nameof(micDevice), @"""(?:[^""\\\x00-\x1F]|\\[""\\])*""");
            if (device != null) result.micDevice = Regex.Replace(device.Substring(1, device.Length - 2), @"\\(.)", "$1");
            result.micThreshold = Mathf.RoundToInt(Mathf.Clamp(Number(nameof(micThreshold), result.micThreshold), -1f, 101f));
            result.voiceToTeam = Flag(nameof(voiceToTeam), result.voiceToTeam);
            result.micHintShown = Flag(nameof(micHintShown), result.micHintShown);
            result.reduceFlashes = Flag(nameof(reduceFlashes), result.reduceFlashes);
            result.reduceCameraShake = Flag(nameof(reduceCameraShake), result.reduceCameraShake);
            result.longWarnings = Flag(nameof(longWarnings), result.longWarnings);
            if (Raw(nameof(primaryWeapon), "\"rifle\"|\"shotgun\"") == "\"shotgun\"") result.primaryWeapon = WeaponId.Shotgun;
            result.flashlight = Flag(nameof(flashlight), result.flashlight);
            string tier = Raw(nameof(qualityTier), "\"low\"|\"medium\"|\"high\"|\"ultra\"");
            if (tier != null) result.qualityTier = (GraphicsTier)Enum.Parse(typeof(GraphicsTier), tier.Trim('"'), true);
            result.motionBlur = Flag(nameof(motionBlur), result.motionBlur);
            result.brightness = Mathf.RoundToInt(Mathf.Clamp(Number(nameof(brightness), result.brightness), -1f, 101f));
            result.reduceGore = Flag(nameof(reduceGore), result.reduceGore);
            string name = Raw(nameof(playerName), @"""(?:[^""\\\n]|\\.)*""");
            if (name != null) result.playerName = Regex.Replace(name.Substring(1, name.Length - 2), @"\\(.)", "$1");
            result.lastAddress = Raw(nameof(lastAddress), @"""[0-9.:]*""")?.Trim('"') ?? result.lastAddress;
            result.specialsLearned = Mathf.RoundToInt(Mathf.Clamp(Number(nameof(specialsLearned), result.specialsLearned), 0f, 255f));
            result.Clamp();
            complete = all;
            return result;
        }
    }
}
