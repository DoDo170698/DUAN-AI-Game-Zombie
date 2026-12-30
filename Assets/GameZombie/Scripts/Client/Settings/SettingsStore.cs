using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>Reads and writes settings.json. Values live on in the session even when the file cannot be written.</summary>
    public sealed class SettingsStore
    {
        /// <summary>A full one has about 1 KB.</summary>
        private const long LargestFile = 64 * 1024;

        private readonly string _path;
        /// <summary>What the player has changed while nobody could read the file; null when that is not so. It goes on top of the file later.</summary>
        private List<Func<GameSettings, GameSettings>> _waiting;
        /// <summary>The file has something in it that this game cannot use. The first save leaves a copy.</summary>
        private bool _keepsOld;
        private bool _dirty;

        /// <param name="path">Null keeps everything in memory: automated runs neither read nor write the player's file.</param>
        public SettingsStore(string path)
        {
            _path = path;
            Current = new GameSettings();
            if (path == null) return;
            if (!File.Exists(path))
            {
                // The first start on this machine. Not in the Editor, where every test starts from the same defaults.
                if (Application.isEditor) return;
                Current.qualityTier = GraphicsTierApplier.Suggested(SystemInfo.graphicsDeviceName, SystemInfo.graphicsMemorySize);
                Current.language = WindowsLanguage.Suggested();
                return;
            }
            if (!Read()) _waiting = new List<Func<GameSettings, GameSettings>>();
        }

        /// <returns>False when the file is there and cannot be read, for example because another program holds it.</returns>
        private bool Read()
        {
            try
            {
                string text = new FileInfo(_path).Length <= LargestFile ? File.ReadAllText(_path) : "";
                Current = GameSettings.Parse(text, out bool complete);
                _keepsOld = !complete;
                if (!complete) Debug.LogWarning("Some settings in " + _path + " are missing or wrong; defaults are used for them.");
                return true;
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                Debug.LogWarning("Cannot read " + _path + ": " + error.Message);
                return false;
            }
        }

        /// <summary>Writing over a file that nobody has read would cost the player his keys. What he has changed since goes on top of it.</summary>
        private bool CatchUp()
        {
            if (_waiting == null) return true;
            if (File.Exists(_path))
            {
                if (!Read()) return false;
                foreach (Func<GameSettings, GameSettings> change in _waiting) Current = change(Current);
                Current.Clamp();
            }
            _waiting = null;
            Changed?.Invoke();
            return true;
        }

        private static readonly string[] Kept = { "settings.json", "profile.json", "run.json", "run-daily.json" };
        private static string _folder;

        /// <summary>
        /// For everything the game keeps: next to the executable, or .tmp while in the Editor. Only when the game may not write
        /// there it is another one, see <see cref="SaveFolder"/>. The same from the first question to the end of the game.
        /// </summary>
        public static string Folder => _folder ??= Application.isEditor ? Path.Combine(Path.GetDirectoryName(Application.dataPath), ".tmp")
            : SaveFolder.Choose(Beside, () => Application.persistentDataPath, Kept, Debug.LogWarning);

#if UNITY_STANDALONE_OSX
        // Beside the executable is inside the app there. Writing into it breaks its signature, and the next version would replace the saves with the app.
        private static string Beside
        {
            get
            {
                if (Environment.GetEnvironmentVariable("HOME") is not { Length: > 0 } home) return Application.persistentDataPath;
                string support = Path.Combine(home, "Library/Application Support"), folder = Path.Combine(support, "Dead Way Out");
                // The name of the game up to 0.5.5.
                SaveFolder.Rename(Path.Combine(support, "Game-Zombie"), folder);
                return folder;
            }
        }
#else
        private static string Beside => Path.GetDirectoryName(Application.dataPath);
#endif

        public static string DefaultPath => Path.Combine(Folder, "settings.json");

        internal static string BackupPath(string path) => Path.ChangeExtension(path, ".bak.json");

        public GameSettings Current { get; private set; }
        /// <summary>Raised for every change, also while a slider is being dragged.</summary>
        public event Action Changed;

        public void Edit(Action<GameSettings> change)
        {
            change(Current);
            Current.Clamp();
            _waiting?.Add(settings =>
            {
                change(settings);
                return settings;
            });
            _dirty = true;
            Changed?.Invoke();
        }

        /// <summary>
        /// Defaults for everything the settings screen shows. The gun, the name, the address, the keys and the gamepad belong to other screens, and whoever
        /// asks for the defaults still wants to read what he gets.
        /// </summary>
        public void Reset()
        {
            Current = Defaults(Current);
            _waiting?.Add(Defaults);
            _dirty = true;
            Changed?.Invoke();
        }

        private static GameSettings Defaults(GameSettings old) => new GameSettings
        {
            language = old.language, playerName = old.playerName, lastAddress = old.lastAddress, roomsOnline = old.roomsOnline,
            keys = old.keys, padSensitivity = old.padSensitivity, padInvertY = old.padInvertY, aimAssist = old.aimAssist, rumble = old.rumble
        };

        /// <summary>Forgets that anything changed, so tests leave the settings file of the Editor alone.</summary>
        internal void KeepFile() => _dirty = false;

        /// <summary>False when the file could not be written.</summary>
        public bool Save()
        {
            if (!_dirty || _path == null) return true;
            if (!CatchUp()) return false;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_path)));
                string fresh = _path + ".tmp";
                File.WriteAllText(fresh, Current.ToJson());
                if (File.Exists(_path)) File.Replace(fresh, _path, _keepsOld ? BackupPath(_path) : null);
                else File.Move(fresh, _path);
                _dirty = _keepsOld = false;
                return true;
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                Debug.LogWarning("Cannot write " + _path + ": " + error.Message);
                return false;
            }
        }
    }
}
