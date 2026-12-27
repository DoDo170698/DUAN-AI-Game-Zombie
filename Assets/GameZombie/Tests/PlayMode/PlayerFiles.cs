using System.Collections.Generic;
using System.IO;
using GameZombie.Client;

namespace GameZombie.Tests
{
    /// <summary>
    /// What the game keeps about whoever works on this machine. A test that opens the game puts it aside first and back
    /// afterwards, and begins with a player who has nothing but his settings.
    /// </summary>
    internal sealed class PlayerFiles
    {
        private readonly Dictionary<string, byte[]> _kept = new Dictionary<string, byte[]>();

        public PlayerFiles()
        {
            foreach (string name in new[] { "settings.json", "run.json", "run-daily.json", "profile.json", "profile.bad.json" })
            {
                string path = PathOf(name);
                _kept[path] = File.Exists(path) ? File.ReadAllBytes(path) : null;
                if (path != Path.GetFullPath(SettingsStore.DefaultPath)) File.Delete(path);
            }
            // The tests look for Vietnamese words, whatever he plays in.
            string settings = PathOf("settings.json");
            if (_kept[settings] == null) return;
            GameSettings his = GameSettings.Parse(File.ReadAllText(settings), out _);
            his.language = GameLanguage.Vi;
            File.WriteAllText(settings, his.ToJson());
        }

        public static string PathOf(string name) => Path.Combine(Path.GetDirectoryName(Path.GetFullPath(SettingsStore.DefaultPath)), name);

        /// <summary>When the shell is gone: it writes until then.</summary>
        public void Restore()
        {
            foreach (KeyValuePair<string, byte[]> file in _kept)
                if (file.Value != null) File.WriteAllBytes(file.Key, file.Value);
                else File.Delete(file.Key);
        }
    }
}
