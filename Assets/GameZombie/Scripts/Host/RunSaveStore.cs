using System;
using System.Globalization;
using System.IO;
using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Host
{
    /// <summary>One run between two stages in a file. Whatever is wrong with the file, the answer is that there is no run.</summary>
    public sealed class RunSaveStore
    {
        /// <summary>2: with the kind of night and the cards of the run. 3: with the survivor of the player.</summary>
        private const int Format = 3;
        /// <summary>A real one has about 3 KB.</summary>
        private const long LargestFile = 64 * 1024;

        [Serializable]
        private sealed class SavedRun
        {
            public int format;
            public string contentHash;
            public RunCarry run;
        }

        private readonly string _path, _contentHash;
        private readonly MatchConfig _config;

        /// <param name="contentHash">Of the rules the run was played with. A run from another version does not go on.</param>
        public RunSaveStore(string path, ulong contentHash, MatchConfig config)
        {
            _path = path ?? throw new ArgumentNullException(nameof(path));
            _contentHash = contentHash.ToString("x16", CultureInfo.InvariantCulture);
            _config = config ?? throw new ArgumentNullException(nameof(config));
        }

        /// <summary>There was a file that could not be used. The menu says so once.</summary>
        public bool FoundBroken { get; private set; }
        /// <summary>There is a file, and nobody knows what is in it: another program holds it, for example. It may be fine the next time.</summary>
        public bool Unread { get; private set; }

        /// <returns>Null when there is nothing to continue.</returns>
        public RunCarry Peek()
        {
            FoundBroken = Unread = false;
            try
            {
                var file = new FileInfo(_path);
                if (!file.Exists) return null;
                FoundBroken = true;
                if (file.Length > LargestFile) return null;
                var saved = JsonUtility.FromJson<SavedRun>(File.ReadAllText(_path));
                if (saved == null || saved.format != Format || saved.contentHash != _contentHash || !RunRules.IsValid(saved.run, _config)) return null;
                FoundBroken = false;
                return saved.run;
            }
            // JsonUtility throws ArgumentException for anything that is not JSON.
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is ArgumentException)
            {
                if (!(error is ArgumentException)) (Unread, FoundBroken) = (true, false);
                Debug.LogWarning("Cannot read " + _path + ": " + error.Message);
                return null;
            }
        }

        /// <summary>Reads the run and deletes the file, so nobody plays the same stage again and again.</summary>
        public RunCarry Take()
        {
            RunCarry run = Peek();
            if (!Unread) Delete();
            return run;
        }

        /// <summary>False when the file could not be written; the run goes on without it.</summary>
        public bool Save(RunCarry run)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_path)));
                string fresh = _path + ".tmp";
                File.WriteAllText(fresh, JsonUtility.ToJson(new SavedRun { format = Format, contentHash = _contentHash, run = run }, true));
                if (File.Exists(_path)) File.Replace(fresh, _path, Unread ? BackupPath : null);
                else File.Move(fresh, _path);
                Unread = false;
                return true;
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                Debug.LogWarning("Cannot write " + _path + ": " + error.Message);
                return false;
            }
        }

        private string BackupPath => Path.ChangeExtension(_path, ".bak.json");

        /// <summary>A run that nobody could read is set aside instead: the player was never told of it.</summary>
        public void Delete()
        {
            try
            {
                if (!File.Exists(_path)) return;
                if (Unread)
                {
                    File.Delete(BackupPath);
                    File.Move(_path, BackupPath);
                    Unread = false;
                }
                else File.Delete(_path);
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                Debug.LogWarning("Cannot delete " + _path + ": " + error.Message);
            }
        }
    }
}
