using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GameZombie.Client;
using GameZombie.Editor;
using NUnit.Framework;

namespace GameZombie.Tests
{
    /// <summary>tools/audio/voice/lines.json and the clips of the project as the game reads them.</summary>
    public class VoiceBankTests
    {
        private static VoiceBank.Line[] Script()
        {
            var wrong = new List<string>();
            string[] clips = Directory.GetFiles(VoiceBankBuilder.Clips, "*.wav", SearchOption.AllDirectories).Select(Path.GetFileNameWithoutExtension).ToArray();
            VoiceBank.Line[] lines = VoiceBankBuilder.Read(File.ReadAllText(VoiceBankBuilder.Script), clips, wrong);
            Assert.IsEmpty(wrong, string.Join("\n", wrong));
            return lines;
        }

        private static int Count(VoiceBank.Line[] lines, Speaker speaker, Bark bark) => lines.Count(l => l.Speaker == speaker && l.Bark == bark);

        [Test]
        public void ThereIsSomebodyForEveryOccasion()
        {
            VoiceBank.Line[] lines = Script();
            foreach (Bark bark in Enum.GetValues(typeof(Bark)))
            {
                if (bark == Bark.None) continue;
                int speakers = lines.Where(l => l.Bark == bark).Select(l => l.Speaker).Distinct().Count();
                // Two or three of the team may be dead or have just spoken.
                Assert.GreaterOrEqual(speakers, Barks.IsOfTheTeam(bark) ? 3 : 1, bark.ToString());
            }
            // Nobody can say these for somebody else.
            foreach (Bark bark in new[] { Bark.Reload, Bark.HelpMe, Bark.Thanks, Bark.LastAlive })
                Assert.AreEqual(6, lines.Where(l => l.Bark == bark).Select(l => l.Speaker).Distinct().Count(), bark.ToString());
        }

        /// <summary>BarkDirector asks for these by their number.</summary>
        [Test]
        public void TheStoryHasAllItsParts()
        {
            VoiceBank.Line[] lines = Script();
            Assert.AreEqual(12, Count(lines, Speaker.Ward, Bark.Announce));
            Assert.GreaterOrEqual(Count(lines, Speaker.Radio, Bark.RadioAnswer), 2);
            Assert.GreaterOrEqual(Count(lines, Speaker.Radio, Bark.RadioWait), 2);
            Assert.GreaterOrEqual(Count(lines, Speaker.Showman, Bark.Taunt), 3);
            Assert.GreaterOrEqual(Count(lines, Speaker.Showman, Bark.LureVoice), 3);
        }

        [Test]
        public void WhatIsHeardOnceInARunIsEnoughForEveryStage()
        {
            VoiceBank.Line[] lines = Script();
            foreach (BarkRule rule in new BarkConfig().rules.Where(r => r.oncePerRun)) Assert.GreaterOrEqual(lines.Count(l => l.Bark == rule.bark), 8, rule.bark.ToString());
        }

        /// <summary>Whoever is called may be dead or lie on the ground.</summary>
        [Test]
        public void NobodyHasOnlyLinesForSomebodyElse()
        {
            foreach (IGrouping<(Speaker, Bark), VoiceBank.Line> lines in Script().GroupBy(l => (l.Speaker, l.Bark)))
            {
                Assert.IsTrue(lines.Any(l => l.To == 0), lines.Key.ToString());
                Assert.IsFalse(lines.Any(l => l.To == (int)l.Speaker + 1), lines.Key + " calls himself.");
            }
        }

        /// <summary>A subtitle is rich text.</summary>
        [Test]
        public void EveryLineCanBeRead()
        {
            foreach (VoiceBank.Line line in Script())
                foreach (string words in new[] { line.Text, line.English })
                {
                    Assert.That(words.Length, Is.InRange(1, 84), line.Id + ". Without words a clip can only be heard. The English ones are in english.txt.");
                    Assert.Less(words.IndexOfAny(new[] { '<', '>', '\n', '\\' }), 0, line.Id);
                    Assert.Less(words.Length / line.Seconds, 34f, line.Id + " is too short to be read.");
                }
        }

        [Test]
        public void TheWordsFollowTheLanguageAndTheVoiceStaysTheSame()
        {
            const string json = "[{\"id\":\"A\",\"speaker\":\"S1\",\"bark\":\"Joke\",\"text\":\"Hì.\",\"en\":\"Heh.\",\"maxSeconds\":1}," +
                                "{\"id\":\"B\",\"speaker\":\"S1\",\"bark\":\"Joke\",\"text\":\"Ha.\",\"maxSeconds\":1}]";
            var wrong = new List<string>();
            VoiceBank.Line[] lines = VoiceBankBuilder.Read(json, new string[0], wrong);
            Assert.IsEmpty(wrong, "A line without English is still a line.");
            try
            {
                UiText.English = false;
                Assert.AreEqual(("Hì.", "Ha."), (lines[0].Words, lines[1].Words));
                UiText.English = true;
                Assert.AreEqual(("Heh.", "Ha."), (lines[0].Words, lines[1].Words));
            }
            finally
            {
                UiText.English = false;
            }
        }

        [Test]
        public void WrongLinesAreLeftOutAndNamed()
        {
            const string json = "[{\"id\":\"VO_S2_Reload_01_To3\",\"speaker\":\"S2\",\"bark\":\"Reload\",\"text\":\"Khoa! Che!\",\"maxSeconds\":1.5}," +
                                "{\"id\":\"B\",\"speaker\":\"S7\",\"bark\":\"Reload\",\"text\":\"x\",\"maxSeconds\":1}," +
                                "{\"id\":\"C\",\"speaker\":\"S1\",\"bark\":\"Dance\",\"text\":\"x\",\"maxSeconds\":1}," +
                                "{\"id\":\"D\",\"speaker\":\"Radio\",\"bark\":\"Reload\",\"text\":\"x\",\"maxSeconds\":1}," +
                                "{\"id\":\"E\",\"speaker\":\"S1\",\"bark\":\"Reload\",\"text\":\" \",\"maxSeconds\":1}," +
                                "{\"id\":\"F\",\"speaker\":\"S1\",\"bark\":\"Reload\",\"text\":\"x\"}," +
                                "{\"id\":\"VO_S2_Reload_01_To3\",\"speaker\":\"S2\",\"bark\":\"Reload\",\"text\":\"x\",\"maxSeconds\":1}," +
                                "{\"id\":\"A\",\"speaker\":\"S1\",\"bark\":\"Joke\",\"text\":\"Hì.\",\"maxSeconds\":1}]";
            var wrong = new List<string>();
            VoiceBank.Line[] lines = VoiceBankBuilder.Read(json, new string[0], wrong);
            Assert.AreEqual(new[] { "A", "VO_S2_Reload_01_To3" }, lines.Select(l => l.Id).ToArray());
            Assert.AreEqual(3, lines[1].To);
            Assert.AreEqual(6, wrong.Count, string.Join("\n", wrong));
        }

        /// <summary>So a new voice needs no code: the clip goes into the folder and the bank is built again.</summary>
        [Test]
        public void AClipIsALineByItsNameAlone()
        {
            const string json = "[{\"id\":\"VO_S1_Joke_01\",\"speaker\":\"S1\",\"bark\":\"Joke\",\"text\":\"Hì.\",\"maxSeconds\":1}]";
            string[] clips = { "VO_Showman_Taunt_09", "VO_S1_Joke_02_To5", "VO_S1_Joke_01", "VO_S9_Joke_01", "VO_S1_Dance_01", "VO_S1_RadioHalf_01", "VO_S1_Joke_3", "Hello" };
            var wrong = new List<string>();
            VoiceBank.Line[] lines = VoiceBankBuilder.Read(json, clips, wrong);
            Assert.AreEqual(new[] { ("VO_S1_Joke_01", Speaker.S1, Bark.Joke, 0, "Hì."), ("VO_S1_Joke_02_To5", Speaker.S1, Bark.Joke, 5, ""), ("VO_Showman_Taunt_09", Speaker.Showman, Bark.Taunt, 0, "") },
                lines.Select(l => (l.Id, l.Speaker, l.Bark, l.To, l.Text)).ToArray());
            Assert.AreEqual(5, wrong.Count, string.Join("\n", wrong));
        }

        // Subtitles ---------------------------------------------------------------------------------------

        [Test]
        public void EveryLineIsReadInRowsThatFit([Values(24, 40, 60)] int letters, [Values(false, true)] bool english)
        {
            var pages = new SubtitlePages();
            foreach (VoiceBank.Line line in Script())
            {
                string said = english ? line.English : line.Text;
                pages.Set(said, words => words.Length <= letters);
                string[] all = Enumerable.Range(0, pages.Count).Select(i => pages[i]).ToArray();
                Assert.AreEqual(said, string.Join(" ", all));
                Assert.IsTrue(all.All(page => page.Length <= letters && page.Length > 0), line.Id + ": " + string.Join(" / ", all));
                int last = 0;
                for (int step = 0; step <= 100; step++)
                {
                    int page = pages.At(step / 100f);
                    Assert.That(page - last, Is.InRange(0, 1), line.Id);
                    last = page;
                }
                Assert.AreEqual(pages.Count - 1, last, line.Id);
            }
        }

        [TestCase("Giữ chợ hai chục năm, mất có cái nón. Đêm nay mất nguyên cái chợ.", 60, "Giữ chợ hai chục năm, mất có cái nón.")]
        [TestCase("Bà con cài then lại. Ngoài hẻm đông lắm, mà chẳng ai nói câu nào.", 60, "Bà con cài then lại. Ngoài hẻm đông lắm,")]
        [TestCase("Bà con cài then lại. Ngoài hẻm đông lắm, mà chẳng ai nói câu nào.", 30, "Bà con cài then lại.")]
        [TestCase("Tâm, còn đứng được không?", 22, "Tâm, còn đứng được")]
        [TestCase("Đường nào cũng có biến chứng cả.", 40, "Đường nào cũng có biến chứng cả.")]
        [TestCase("Khoannnnnnnnnnnnnnnnnnnnnnn đã!", 10, "Khoannnnnnnnnnnnnnnnnnnnnnn đã!")]
        public void ARowEndsWhereTheVoicePauses(string line, int letters, string first)
        {
            var pages = new SubtitlePages();
            pages.Set(line, words => words.Length <= letters);
            Assert.AreEqual(first, pages[0]);
        }
    }
}
