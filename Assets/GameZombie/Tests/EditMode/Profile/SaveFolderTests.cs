using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GameZombie.Client;
using NUnit.Framework;

namespace GameZombie.Tests
{
    /// <summary>What belongs to the player lies beside the game, and somewhere else only when it cannot.</summary>
    public class SaveFolderTests
    {
        private static readonly string[] Files = { "settings.json", "run.json" };

        private string _root, _beside, _other;
        private List<string> _told;

        [SetUp]
        public void SetUp()
        {
            _root = Path.Combine(Directory.GetCurrentDirectory(), ".tmp", "save-folder-test-" + Guid.NewGuid().ToString("N"));
            (_beside, _other) = (Path.Combine(_root, "game"), Path.Combine(_root, "user"));
            _told = new List<string>();
            Directory.CreateDirectory(_beside);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (string file in Directory.GetFiles(_root, "*", SearchOption.AllDirectories)) File.SetAttributes(file, FileAttributes.Normal);
            Directory.Delete(_root, true);
        }

        private static string Never() => throw new AssertionException("The other folder is not to be asked for: Unity would make it.");

        [Test]
        public void ItIsTheFolderOfTheGame()
        {
            Assert.AreEqual(_beside, SaveFolder.Choose(_beside, Never, Files, _told.Add));
            CollectionAssert.IsEmpty(_told);
            CollectionAssert.IsEmpty(Directory.GetFileSystemEntries(_beside), "Trying leaves nothing behind.");
        }

        [Test]
        public void AFolderThatIsNotThereYetIsMade()
        {
            string deeper = Path.Combine(_beside, "a", "b");
            Assert.IsNull(SaveFolder.WhyNot(deeper));
            Assert.IsTrue(Directory.Exists(deeper));
        }

        [Test]
        public void WhereNothingCanBeWrittenIsFoundOutByTrying()
        {
            string file = Path.Combine(_beside, "taken");
            File.WriteAllText(file, "x");
            Assert.IsNotEmpty(SaveFolder.WhyNot(file));
            Assert.IsNotEmpty(SaveFolder.WhyNot(Path.Combine(file, "below")));
        }

        [Test]
        public void OtherwiseItIsTheOtherOneAndWhatWasThereComesAlong()
        {
            File.WriteAllText(Path.Combine(_beside, "settings.json"), "old settings");
            File.SetAttributes(Path.Combine(_beside, "settings.json"), FileAttributes.ReadOnly);
            File.WriteAllText(Path.Combine(_beside, "run.json"), "old run");
            File.WriteAllText(Path.Combine(_beside, "game.exe"), "not ours");
            Directory.CreateDirectory(_other);
            File.WriteAllText(Path.Combine(_other, "run.json"), "newer run");

            string WhyNot(string folder) => folder == _beside ? "Access denied." : SaveFolder.WhyNot(folder);
            Assert.AreEqual(_other, SaveFolder.Choose(_beside, () => _other, Files, _told.Add, WhyNot));
            CollectionAssert.AreEquivalent(Files, Directory.GetFiles(_other).Select(Path.GetFileName));
            Assert.AreEqual("old settings", File.ReadAllText(Path.Combine(_other, "settings.json")));
            Assert.AreEqual("newer run", File.ReadAllText(Path.Combine(_other, "run.json")), "What has been kept there since is not lost.");
            File.WriteAllText(Path.Combine(_other, "settings.json"), "new settings");
            Assert.AreEqual(1, _told.Count, "One line.");
            foreach (string part in new[] { _beside, _other, "Access denied." }) StringAssert.Contains(part, _told[0]);
            StringAssert.DoesNotContain("\n", _told[0]);

            // The next start.
            Assert.AreEqual(_other, SaveFolder.Choose(_beside, () => _other, Files, _told.Add, WhyNot));
            Assert.AreEqual("new settings", File.ReadAllText(Path.Combine(_other, "settings.json")));
        }

        [Test]
        public void WithNoFolderAtAllTheGameStillStarts()
        {
            Assert.AreEqual(_beside, SaveFolder.Choose(_beside, () => _other, Files, _told.Add, folder => "The disk is full."));
            Assert.AreEqual(1, _told.Count);
            StringAssert.Contains("The disk is full.", _told[0]);
        }

        // On a Mac the folder is called like the game, and that has a new name -------------------------------------------

        private (string From, string To) Names() => (Path.Combine(_root, "old name"), Path.Combine(_root, "new name"));

        private static void Keep(string folder, string file, string text)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(folder, file)));
            File.WriteAllText(Path.Combine(folder, file), text);
        }

        [Test]
        public void WhatWasKeptUnderTheOldNameGoesOnUnderTheNewOne()
        {
            (string from, string to) = Names();
            Keep(from, "profile.json", "a profile");
            Keep(from, "pictures/one.png", "a picture");
            SaveFolder.Rename(from, to);
            Assert.IsFalse(Directory.Exists(from));
            Assert.AreEqual(("a profile", "a picture"), (File.ReadAllText(Path.Combine(to, "profile.json")), File.ReadAllText(Path.Combine(to, "pictures/one.png"))));
        }

        [Test]
        public void WhoHasPlayedUnderBothNamesLosesNeither()
        {
            (string from, string to) = Names();
            Keep(from, "profile.json", "an old profile");
            Keep(from, "run.json", "an old run");
            Keep(to, "profile.json", "a new profile");
            SaveFolder.Rename(from, to);
            Assert.AreEqual(("an old profile", "an old run", "a new profile"),
                (File.ReadAllText(Path.Combine(from, "profile.json")), File.ReadAllText(Path.Combine(from, "run.json")), File.ReadAllText(Path.Combine(to, "profile.json"))));
            Assert.AreEqual(1, Directory.GetFileSystemEntries(to).Length, "Nothing is mixed.");
        }

        [Test]
        public void WhoNeverPlayedUnderTheOldNameGetsNoFolder()
        {
            (string from, string to) = Names();
            Assert.DoesNotThrow(() => SaveFolder.Rename(from, to));
            Assert.IsFalse(Directory.Exists(from) || Directory.Exists(to));
        }
    }
}
