using System;
using System.IO;
using System.Linq;
using GameZombie.Client;
using GameZombie.Sim;
using NUnit.Framework;

namespace GameZombie.Tests
{
    /// <summary>RP-04 and RP-15: what a player keeps, whatever happens to the file (07-ly-do-quay-lai.md, section 4).</summary>
    public class ProfileTests
    {
        private string _folder, _path;

        [SetUp]
        public void SetUp()
        {
            _folder = Path.Combine(Directory.GetCurrentDirectory(), ".tmp", "profile-test-" + Guid.NewGuid().ToString("N"));
            _path = Path.Combine(_folder, "profile.json");
        }

        [TearDown]
        public void TearDown()
        {
            if (!Directory.Exists(_folder)) return;
            foreach (string file in Directory.GetFiles(_folder)) File.SetAttributes(file, FileAttributes.Normal);
            Directory.Delete(_folder, true);
        }

        private ProfileStore Store() => new ProfileStore(_path, RunVariantTests.NewPool);

        /// <summary>As large as a file may be, and made to keep the reader busy.</summary>
        [TestCase("{\"daily\": [", "{}", "]}")]
        [TestCase("{\"daily\": [", "{\"day\": 20261227, \"version\": 1}", "]}")]
        [TestCase("{\"a\": [", "\"daily\": [], \"wins\" ", "]}")]
        [TestCase("{\"wins\"", " ", "}")]
        [TestCase("{\"wins\": [", "\"", "]}")]
        [TestCase("", "[", "")]
        [Timeout(20000)]
        public void NoFileKeepsTheGameBusy(string start, string again, string end)
        {
            string text = start + new System.Text.StringBuilder().Insert(0, again, 250000 / again.Length) + end;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            PlayerProfile.Parse(text, 0u, out _);
            Assert.Less(watch.Elapsed.TotalSeconds, 10.0);
        }

        private static void Fill(PlayerProfile p)
        {
            p.lastDifficulty = 2;
            (p.wins[0], p.wins[1], p.wins[2]) = (3, 1, 0);
            p.progress = new ChallengeProgress { Helmets = 4, Speakers = 3, Headshots = 119, CloseKills = 12, Gates = 7, Specials = 11, Finds = 29, Stands = 5 };
            p.cardsSeen = RunVariantTests.NewPool | CardKit.Bit(CardId.C02);
            (p.progress.Revives, p.progress.HurtKills, p.progress.DownedKills, p.progress.WatchSeconds) = (9, 39, 8, 59);
            p.Add(new DailyRow { day = 20261226, version = 1, score = 850, stages = 1, downs = 3, seconds = 700, closed = true });
            p.Add(new DailyRow { day = 20261227, version = 1, score = 5318, stages = 4, escaped = 5, countered = 6, downs = 8, seconds = 1590, won = true, closed = true });
            p.Add(new DailyRow { day = 20261225, version = 1, score = 2050, stages = 2, countered = 1, seconds = 801, closed = true, left = true });
        }

        private static string Shown(PlayerProfile p) => p.ToJson();

        [Test]
        public void ANewPlayerHasSeenTheElevenCardsHeHas()
        {
            PlayerProfile p = Store().Current;
            Assert.AreEqual((1, 1, RunVariantTests.NewPool, 0), (p.lastDifficulty, p.NextDifficulty, p.cardsSeen, p.daily.Count));
            Assert.IsTrue(p.progress.IsNothing);
            Assert.IsFalse(File.Exists(_path), "Nothing has happened yet.");
        }

        [Test]
        public void EverythingComesBackAsItWas()
        {
            Assert.IsTrue(Store().Edit(Fill));
            ProfileStore again = Store();
            PlayerProfile p = again.Current;
            Assert.AreEqual((2, 3, 1, 0), (p.lastDifficulty, p.wins[0], p.wins[1], p.wins[2]));
            Assert.AreEqual((4, 3, 119, 12), (p.progress.Helmets, p.progress.Speakers, p.progress.Headshots, p.progress.CloseKills));
            Assert.AreEqual((9, 39, 8, 59), (p.progress.Revives, p.progress.HurtKills, p.progress.DownedKills, p.progress.WatchSeconds));
            Assert.AreEqual(RunVariantTests.NewPool | CardKit.Bit(CardId.C02), p.cardsSeen);
            CollectionAssert.AreEqual(new[] { 20261227, 20261226, 20261225 }, p.daily.Select(row => row.day));
            DailyRow row = p.daily[0];
            Assert.AreEqual((1, 5318, 4, 5, 6, 8, 1590), (row.version, row.score, row.stages, row.escaped, row.countered, row.downs, row.seconds));
            Assert.AreEqual((true, true, false), (row.won, row.closed, row.left));
            Assert.AreEqual((false, true, true), (p.daily[2].won, p.daily[2].closed, p.daily[2].left));
            var expected = new PlayerProfile();
            Fill(expected);
            Assert.AreEqual(Shown(expected), Shown(p));
            Assert.AreEqual(Shown(expected), File.ReadAllText(_path));
            Assert.IsFalse(again.FoundBroken || again.Failed);
            CollectionAssert.AreEqual(new[] { "profile.json" }, Directory.GetFiles(_folder).Select(Path.GetFileName));
        }

        [Test]
        public void RP15_ABadValueCostsOnlyItself()
        {
            var profile = new PlayerProfile();
            Fill(profile);
            string good = profile.ToJson();
            Assert.IsNotNull(PlayerProfile.Parse(good, 7u, out bool complete));
            Assert.IsTrue(complete);
            PlayerProfile Changed(string from, string to)
            {
                StringAssert.Contains(from, good);
                PlayerProfile p = PlayerProfile.Parse(good.Replace(from, to), 7u, out bool all);
                Assert.IsNotNull(p, to);
                Assert.IsFalse(all, to);
                return p;
            }
            Assert.AreEqual(1, Changed("\"lastDifficulty\": 2", "\"lastDifficulty\": 3").lastDifficulty);
            Assert.AreEqual(1, Changed("\"lastDifficulty\": 2,", "").lastDifficulty);
            Assert.AreEqual((0, 119), (Changed("\"helmetsKnocked\": 4", "\"helmetsKnocked\": \"many\"").progress.Helmets, Changed("\"helmetsKnocked\": 4", "\"helmetsKnocked\": -4").progress.Headshots));
            Assert.AreEqual(0, Changed("\"closeKills\": 12", "\"closeKills\": true").progress.CloseKills);
            Assert.AreEqual(7u, Changed("\"cardsSeen\"", "\"cards\"").cardsSeen);
            PlayerProfile wins = Changed("\"wins\": [3, 1, 0]", "\"wins\": [3, x]");
            CollectionAssert.AreEqual(new[] { 3, 0, 0 }, wins.wins);
            Assert.AreEqual(3, wins.daily.Count);
            CollectionAssert.AreEqual(new[] { 20261227, 20261225 }, Changed("20261226", "20261399").daily.Select(row => row.day));
            Assert.AreEqual((2, 119), (Changed("20261226", "20261227").daily.Count, Changed("20261226", "20261227").progress.Headshots), "One row per day.");
            Assert.AreEqual((0, 4), (Changed("\"score\": 5318", "\"score\": null").daily[0].score, Changed("\"score\": 5318", "\"score\": null").daily[0].stages));
            Assert.AreEqual((0, 119), (Changed("\"daily\"", "\"days\"").daily.Count, Changed("\"daily\"", "\"days\"").progress.Headshots));
            Assert.AreEqual(int.MaxValue, PlayerProfile.Parse(good.Replace("\"headshots\": 119", "\"headshots\": 99999999999"), 7u, out _).progress.Headshots);
            Assert.AreEqual((1, 0), (PlayerProfile.Parse("{}", 7u, out _).lastDifficulty, PlayerProfile.Parse("{}", 7u, out _).daily.Count));
            Assert.IsFalse(Changed("\"format\": 1", "\"format\": 9").progress.IsNothing, "From a later version of the game.");
        }

        [Test]
        public void WhatEverybodyHasIsNeverCalledNew()
        {
            // As an older version may have left it: only the cards that he had to earn.
            Store().Edit(p => p.cardsSeen = CardKit.Bit(CardId.C02));
            Assert.AreEqual(RunVariantTests.NewPool | CardKit.Bit(CardId.C02), Store().Current.cardsSeen);
        }

        [Test]
        public void RP15_AFileThatIsNoProfileIsKeptAndThePlayerBeginsAnew()
        {
            Store().Edit(Fill);
            string good = File.ReadAllText(_path);
            string bad = Path.Combine(_folder, "profile.bad.json");
            foreach (string text in new[] { "", "null", "[]", "not a profile", good.Substring(0, good.Length / 2), good.Substring(0, good.LastIndexOf('}')), good + "}", good.Replace("]", "}"), new string(' ', 300000) + good })
            {
                File.WriteAllText(_path, text);
                ProfileStore store = Store();
                Assert.IsTrue(store.FoundBroken, text);
                Assert.IsFalse(File.Exists(_path));
                Assert.AreEqual(text, File.ReadAllText(bad));
                Assert.AreEqual((0, RunVariantTests.NewPool), (store.Current.daily.Count, store.Current.cardsSeen));
                Assert.IsTrue(store.Edit(p => p.lastDifficulty = 0));
                Assert.IsFalse(Store().FoundBroken);
                Assert.AreEqual(0, Store().Current.lastDifficulty);
                store.ForgetBroken();
                Assert.IsFalse(store.FoundBroken, "The menu says so once.");
            }
        }

        [Test]
        public void RP15_WithoutTheRightToWriteTheGameGoesOn()
        {
            Store().Edit(p => p.progress.Headshots = 5);
            File.SetAttributes(_path, FileAttributes.ReadOnly);
            ProfileStore store = Store();
            Assert.IsFalse(store.Edit(p => p.progress.Headshots = 9));
            Assert.AreEqual((true, 9), (store.Failed, store.Current.progress.Headshots));
            Assert.AreEqual(5, Store().Current.progress.Headshots);
            File.SetAttributes(_path, FileAttributes.Normal);
            Assert.IsTrue(store.Edit(p => p.progress.Headshots++));
            Assert.AreEqual((false, 10), (store.Failed, Store().Current.progress.Headshots));
        }

        /// <summary>Another program holds it for a moment. An empty profile must not take its place.</summary>
        [Test]
        public void AFileNobodyCanReadIsNotWrittenOver()
        {
            Store().Edit(Fill);
            ProfileStore store;
            using (new FileStream(_path, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) store = Store();
            Assert.AreEqual((false, true, 0), (store.FoundBroken, store.Failed, store.Current.daily.Count));
            Assert.IsFalse(store.Edit(p => p.lastDifficulty = 0));
            Assert.AreEqual(3, Store().Current.daily.Count);
        }

        [Test]
        public void RP15_AutomatedRunsTouchNoFile()
        {
            var store = new ProfileStore(null, RunVariantTests.NewPool);
            Assert.IsTrue(store.Edit(Fill));
            Assert.AreEqual((3, false), (store.Current.daily.Count, store.Failed));
            Assert.IsFalse(Directory.Exists(_folder));
            Store().Edit(Fill);
            store = Store();
            store.KeepFile();
            Assert.IsTrue(store.Edit(p => p.daily.Clear()));
            Assert.AreEqual(3, Store().Current.daily.Count);
        }

        [Test]
        public void RP04_TheHardNightsOpenWithTheFirstUsualOneThatWasWon()
        {
            var p = new PlayerProfile { lastDifficulty = 2 };
            Assert.AreEqual((true, true, false, 1), (p.MayPlay(0), p.MayPlay(1), p.MayPlay(2), p.NextDifficulty));
            p.wins[0] = 5;
            Assert.IsFalse(p.MayPlay(2));
            p.wins[1] = 1;
            Assert.AreEqual((true, 2), (p.MayPlay(2), p.NextDifficulty));
        }

        /// <summary>Only the choice begins there. "Play again" and a room keep what was chosen.</summary>
        [Test]
        public void TheMildNightIsOfferedUntilARunIsWonAndThenTheOneOfLastTime()
        {
            var p = new PlayerProfile();
            Assert.AreEqual((0, 1), (p.OfferedDifficulty, p.NextDifficulty));
            foreach (int played in new[] { 0, 1, 2 })
            {
                p.lastDifficulty = played;
                Assert.AreEqual(0, p.OfferedDifficulty, "He has played, and won nothing.");
            }
            Assert.AreEqual(1, p.NextDifficulty);
            for (int won = 0; won < 3; won++)
                foreach (int played in new[] { 0, 1, 2 })
                {
                    p = new PlayerProfile { lastDifficulty = played };
                    p.wins[won] = 1;
                    Assert.AreEqual(p.MayPlay(played) ? played : 1, p.OfferedDifficulty, won + " won, " + played + " played");
                }
            (p.wins[0], p.wins[1], p.wins[2]) = (int.MaxValue, int.MaxValue, 1);
            Assert.AreEqual(2, p.OfferedDifficulty, "Whatever numbers a file holds.");
        }

        /// <summary>Match after match on the way through a run.</summary>
        [Test]
        public void RP04_OnlyAPlayerInABodyWinsAndOnlyARun([Values(0, 1, 2)] int difficulty)
        {
            var variant = new RunVariant((byte)difficulty, RunVariant.EveryCard);
            PlayerProfile After(bool run, MatchResult result, Action<MatchFixture> change = null)
            {
                RunCarry carry = run ? RunCarry.Begin(3, variant) : null;
                if (run) (carry.Stage, carry.Team) = (3, RunCarryTests.Fresh());
                var m = new MatchFixture(new MatchSetup { Seed = 3, Carry = carry });
                m.Sim.SetBrain(0, new ScriptedBrain { Human = true });
                var tally = new MatchTally(m.Sim, RunStage.Of(carry), 0, 0);
                m.Ticks(2);
                change?.Invoke(m);
                (m.Sim.Context.Match.Phase, m.Sim.Context.Match.Result) = (MatchPhase.Ended, result);
                var profile = new PlayerProfile();
                tally.AddTo(profile);
                tally.AddTo(profile);
                return profile;
            }
            Assert.AreEqual(1, After(true, MatchResult.Won).wins[difficulty], "Once, however often it is asked for.");
            Assert.AreEqual(1, After(true, MatchResult.Won).wins.Sum());
            Assert.AreEqual(difficulty == 1, After(true, MatchResult.Won).MayPlay(2));
            Assert.AreEqual(0, After(true, MatchResult.Lost).wins.Sum());
            Assert.AreEqual(0, After(true, MatchResult.StageCleared).wins.Sum());
            Assert.AreEqual(0, After(false, MatchResult.Won).wins.Sum(), "A quick match is no run.");
            Assert.AreEqual(0, After(true, MatchResult.Won, m => m.Sim.SetBrain(0, new ScriptedBrain { Human = false })).wins.Sum(), "A bot won it.");
        }

        [Test]
        public void TheTallyCountsWhatTheTeamCounters()
        {
            var m = new MatchFixture();
            var tally = new MatchTally(m.Sim, default, 0, 0);
            foreach (byte way in new byte[] { 1, 0, 1 }) tally.OnEvent(new GameplayEvent { Type = GameplayEventType.SpecialKilled, ActorId = 4, Param2 = way });
            tally.OnEvent(new GameplayEvent { Type = GameplayEventType.ZombieKilled, ActorId = 0, Tick = 9, Param2 = 1, Value = 3f });
            Assert.AreEqual(2, tally.Countered);
            var profile = new PlayerProfile { progress = new ChallengeProgress { CloseKills = 149 } };
            tally.AddTo(profile);
            Assert.AreEqual(150, profile.progress.CloseKills);
        }

        [Test]
        public void TheBestIsTheHighestScoreAndTheFirstOfEqualOnes()
        {
            var p = new PlayerProfile();
            Assert.IsNull(p.Best);
            p.Add(new DailyRow { day = 20261220, score = 0, closed = true });
            Assert.IsNull(p.Best, "Nothing to be proud of.");
            p.Add(new DailyRow { day = 20261222, score = 900, closed = true });
            p.Add(new DailyRow { day = 20261221, score = 900, closed = true });
            p.Add(new DailyRow { day = 20261223, score = 2000 });
            Assert.AreEqual(20261221, p.Best.day);
        }
    }
}
