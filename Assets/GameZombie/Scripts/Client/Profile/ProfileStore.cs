using System;
using System.IO;
using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>Reads and writes profile.json, next to settings.json. What is in it lives on in the session even when the file cannot be written.</summary>
    internal sealed class ProfileStore
    {
        /// <summary>A full one has about 8 KB.</summary>
        private const long LargestFile = 256 * 1024;

        private readonly string _path;
        /// <summary>The file stays as it is.</summary>
        private bool _handsOff;

        /// <param name="path">Null keeps everything in memory: automated runs neither read nor write the player's file.</param>
        /// <param name="startingCards">One bit per card everybody has from the start.</param>
        public ProfileStore(string path, uint startingCards)
        {
            _path = path;
            Current = new PlayerProfile { cardsSeen = startingCards };
            if (path == null || !File.Exists(path)) return;
            try
            {
                string text = new FileInfo(path).Length <= LargestFile ? File.ReadAllText(path) : "";
                PlayerProfile profile = PlayerProfile.Parse(text, startingCards, out bool complete);
                if (profile == null)
                {
                    FoundBroken = true;
                    SetAside();
                    return;
                }
                Current = profile;
                if (!complete) Debug.LogWarning("Some values in " + path + " are missing or wrong; defaults are used for them.");
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                // It is there and nobody knows what is in it. Writing over it could cost the player everything.
                _handsOff = Failed = true;
                Debug.LogWarning("Cannot read " + path + ": " + error.Message);
            }
        }

        public PlayerProfile Current { get; }
        /// <summary>The old file was unreadable. It is kept as profile.bad.json, and the player begins anew.</summary>
        public bool FoundBroken { get; private set; }
        /// <summary>What has changed is not in the file and goes with the session.</summary>
        public bool Failed { get; private set; }

        /// <summary>The menu has told the player about the broken file.</summary>
        public void ForgetBroken() => FoundBroken = false;

        /// <summary>Nothing is written any more, so tests leave the file of the Editor alone.</summary>
        internal void KeepFile() => _handsOff = true;

        private void SetAside()
        {
            string bad = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(_path)), Path.GetFileNameWithoutExtension(_path) + ".bad.json");
            File.Delete(bad);
            File.Move(_path, bad);
            Debug.LogWarning(_path + " is no profile. It is kept as " + bad + ".");
        }

        /// <summary>Changes the profile and writes it.</summary>
        /// <returns>False when it did not get into the file.</returns>
        public bool Edit(Action<PlayerProfile> change)
        {
            change(Current);
            if (_path == null) return true;
            if (_handsOff) return !Failed;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_path)));
                string fresh = _path + ".tmp";
                File.WriteAllText(fresh, Current.ToJson());
                if (File.Exists(_path)) File.Replace(fresh, _path, null);
                else File.Move(fresh, _path);
                Failed = false;
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                Failed = true;
                Debug.LogWarning("Cannot write " + _path + ": " + error.Message);
            }
            return !Failed;
        }
    }
}
