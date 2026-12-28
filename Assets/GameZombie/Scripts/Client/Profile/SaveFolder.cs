using System;
using System.IO;

namespace GameZombie.Client
{
    /// <summary>
    /// Where the game keeps what belongs to the player: settings, profile, runs and pictures. That is beside the game, so nothing
    /// appears in a place nobody looks at, and it moves and goes with the game. Only a game in a folder it may not write into keeps
    /// them where Windows lets every program write.
    /// </summary>
    internal static class SaveFolder
    {
        /// <param name="beside">The folder of the game.</param>
        /// <param name="otherwise">Only asked when it is needed: Unity makes that folder for whoever asks.</param>
        /// <param name="files">What may lie beside the game from before. What the other folder does not have yet is taken along.</param>
        /// <param name="tell">Gets one line when it is not the folder of the game.</param>
        /// <param name="whyNot">For tests: what is wrong with a folder, or null.</param>
        public static string Choose(string beside, Func<string> otherwise, string[] files, Action<string> tell, Func<string, string> whyNot = null)
        {
            whyNot ??= WhyNot;
            string reason = whyNot(beside);
            if (reason == null) return beside;
            string other = otherwise();
            if (whyNot(other) != null)
            {
                // At least what is there can be read.
                tell("Cannot write into " + beside + " (" + reason + "), nor into " + other + ". Nothing will be kept.");
                return beside;
            }
            foreach (string file in files) TakeAlong(Path.Combine(beside, file), Path.Combine(other, file));
            tell("Cannot write into " + beside + " (" + reason + "). Settings, profile, runs and pictures are kept in " + other + ".");
            return other;
        }

        /// <summary>By trying it: rights, a locked disk and a guard against strange programs all look alike from here.</summary>
        /// <returns>Null when a file can be written into it.</returns>
        internal static string WhyNot(string folder)
        {
            try
            {
                Directory.CreateDirectory(folder);
                string probe = Path.Combine(folder, "write-test-" + Guid.NewGuid().ToString("N") + ".tmp");
                File.WriteAllBytes(probe, new byte[] { 0 });
                File.Delete(probe);
                return null;
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is ArgumentException || error is NotSupportedException)
            {
                return error.Message;
            }
        }

        /// <summary>For a game that has a new name. Does nothing when there is a folder of the new name already.</summary>
        internal static void Rename(string from, string to)
        {
            try
            {
                if (Directory.Exists(from) && !Directory.Exists(to)) Directory.Move(from, to);
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException) { }
        }

        private static void TakeAlong(string from, string to)
        {
            try
            {
                if (!File.Exists(from) || File.Exists(to)) return;
                File.Copy(from, to);
                // The reason for the move may have been that the file is locked against writing.
                File.SetAttributes(to, FileAttributes.Normal);
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException) { }
        }
    }
}
