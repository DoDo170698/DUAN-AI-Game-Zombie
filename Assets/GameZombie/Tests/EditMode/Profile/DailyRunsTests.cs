using System;
using System.IO;
using System.Linq;
using GameZombie.Client;
using GameZombie.Host;
using GameZombie.Net;
using GameZombie.Sim;
using NUnit.Framework;

namespace GameZombie.Tests
{
    /// <summary>RP-09 and RP-11: one run a day counts, whatever happens to the game or the clock (07-ly-do-quay-lai.md, section 2).</summary>
    public class DailyRunsTests
    {
        private readonly MatchConfig _config = RunVariantTests.AllCards(new MatchConfig());
        private string _folder;
        private DateTime _now;
        private ProfileStore _profile;

        [SetUp]
        public void SetUp()
        {
            _folder = Path.Combine(Directory.GetCurrentDirectory(), ".tmp", "daily-test-" + Guid.NewGuid().ToString("N"));
            _now = new DateTime(2026, 12, 27, 5, 0, 0, DateTimeKind.Utc);
        }

        [TearDown] public void TearDown() { if (Directory.Exists(_folder)) Directory.Delete(_folder, true); }

        private string RunFile => Path.Combine(_folder, "run-daily.json");

        /// <summary>The game is started: everything comes from the files.</summary>
        private DailyRuns Open(ulong rules = 5)
        {
            _profile = new ProfileStore(Path.Combine(_folder, "profile.json"), RunVariantTests.NewPool);
            return new DailyRuns(_profile, new RunDirector(_config, new RunSaveStore(RunFile, rules, _config)), () => _now);
        }

        private DailyRow Row(int day) => _profile.Current.Row(day);

        /// <summary>The stage that is on ends the way a match does.</summary>
        private MatchFixture Stage(DailyRuns daily, MatchResult result, float seconds, int countered, int downs, int escaped = 0)
        {
            MatchFixture m = Middle(daily, seconds, downs);
            (m.Sim.Context.Match.Phase, m.Sim.Context.Match.Result, m.Sim.Context.Match.EscapedCount) = (MatchPhase.Ended, result, escaped);
            RunCarry before = daily.Run.Carry;
            daily.StageEnded(m.Sim, countered);
            RunCarry next = null;
            if (result == MatchResult.StageCleared)
            {
                next = new RunCarry
                {
                    RunSeed = before.RunSeed, Stage = (byte)(before.Stage + 1), Choices = before.Choices, Difficulty = before.Difficulty, CardPool = before.CardPool,
                    Elapsed = before.Elapsed + seconds, Team = RunCarryTests.Fresh()
                };
                next.Team[2].Stats.TimesDowned = downs;
            }
            Assert.AreEqual(next != null, daily.Run.StageEnded(result, next));
            return m;
        }

        /// <param name="downs">In the whole run so far.</param>
        private static MatchFixture Middle(DailyRuns daily, float seconds, int downs)
        {
            var m = new MatchFixture(new MatchSetup { Seed = 1, Carry = daily.Run.Carry });
            m.Sim.Context.Match.Elapsed = seconds;
            m.Sim.Context.Survivors[2].Stats.TimesDowned = downs;
            return m;
        }

        private static void Begin(DailyRuns daily)
        {
            daily.Choose();
            daily.Begin();
        }

        [Test]
        public void AWholeRunFillsItsRowStageByStage()
        {
            DailyRuns daily = Open();
            Assert.AreEqual((DailyState.Fresh, 20261227), (daily.State, daily.Today));
            Begin(daily);
            Assert.AreEqual((false, DailyRun.SeedOf(20261227, RunContent.Version)), (daily.Practice, daily.Run.Carry.RunSeed));
            Assert.AreEqual(RunVariant.Usual, daily.Run.Carry.Variant);
            Assert.AreEqual((0, false), (Row(20261227).score, Row(20261227).closed));

            Stage(daily, MatchResult.StageCleared, 380f, countered: 2, downs: 3);
            Assert.AreEqual((1000 + 100 - 150, 1, 2, 3, 380, false), (Row(20261227).score, Row(20261227).stages, Row(20261227).countered, Row(20261227).downs, Row(20261227).seconds, Row(20261227).closed));
            Stage(daily, MatchResult.StageCleared, 400f, countered: 1, downs: 3);
            Stage(daily, MatchResult.StageCleared, 410f, countered: 3, downs: 6);
            Assert.AreEqual(3000 + 300 - 300, Row(20261227).score);
            Assert.IsTrue(File.Exists(RunFile));
            Stage(daily, MatchResult.Won, 400.4f, countered: 0, downs: 8, escaped: 5);
            DailyRow row = Row(20261227);
            Assert.AreEqual((5318, 4, 5, 6, 8, 1590), (row.score, row.stages, row.escaped, row.countered, row.downs, row.seconds));
            Assert.AreEqual((true, true, false), (row.won, row.closed, row.left));
            Assert.AreEqual((5318, 418), (daily.Score.Total, daily.Score.Seconds));
            Assert.AreEqual(DailyState.Done, daily.State);
            Assert.IsFalse(File.Exists(RunFile));
            Assert.AreEqual(5318, Open().OfToday.score);
        }

        [Test]
        public void RP09_AProcessThatIsKilledHasUsedTheTurn()
        {
            Begin(Open());
            Assert.IsNotNull(Row(20261227));

            DailyRuns daily = Open();
            Assert.AreEqual((DailyState.Done, 0, true, true), (daily.State, daily.OfToday.score, daily.OfToday.closed, daily.OfToday.left));
            Assert.AreSame(daily.OfToday, daily.Lost, "The player hears what has become of it.");
            string list = File.ReadAllText(Path.Combine(_folder, "profile.json"));

            Begin(daily);
            Assert.IsTrue(daily.Practice);
            Assert.IsNull(daily.Lost);
            Assert.AreEqual(DailyRun.SeedOf(20261227, RunContent.Version), daily.Run.Carry.RunSeed, "The same run.");
            Stage(daily, MatchResult.StageCleared, 380f, countered: 2, downs: 0);
            Assert.IsFalse(File.Exists(RunFile), "Practice is not kept.");
            Assert.AreEqual(1100, daily.Score.Total);
            Stage(daily, MatchResult.Lost, 100f, countered: 1, downs: 1);
            Assert.AreEqual(1000 + 150 - 50, daily.Score.Total);
            Assert.AreEqual(list, File.ReadAllText(Path.Combine(_folder, "profile.json")));
        }

        [Test]
        public void ARunBetweenTwoStagesGoesOnAlsoOnAnotherDay()
        {
            DailyRuns daily = Open();
            Begin(daily);
            Stage(daily, MatchResult.StageCleared, 380f, countered: 2, downs: 3);

            _now = _now.AddDays(1);
            daily = Open();
            Assert.AreEqual((DailyState.Waiting, 20261227, 1), (daily.State, daily.Waiting.day, daily.WaitingStage));
            Assert.IsNull(daily.OfToday);
            Assert.IsTrue(daily.Continue());
            Assert.AreEqual((20261227, false, (byte)1), (daily.Day, daily.Practice, daily.Run.Carry.Stage));
            Assert.IsNull(daily.Waiting);
            Stage(daily, MatchResult.StageCleared, 400f, countered: 1, downs: 3);
            Assert.AreEqual((2000 + 150 - 150, 3), (Row(20261227).score, Row(20261227).countered), "Both stages count.");
            Stage(daily, MatchResult.Lost, 90f, countered: 0, downs: 6);
            Assert.AreEqual((2000 + 150 - 300, true, false), (Row(20261227).score, Row(20261227).closed, Row(20261227).left));
            Assert.AreEqual(DailyState.Fresh, daily.State, "The turn of the new day is still there.");
            Begin(daily);
            Assert.AreEqual((false, DailyRun.SeedOf(20261228, RunContent.Version)), (daily.Practice, daily.Run.Carry.RunSeed));
            CollectionAssert.AreEqual(new[] { 20261228, 20261227 }, _profile.Current.daily.Select(row => row.day));
        }

        [Test]
        public void AfterMidnightItStillCountsForTheDayItWasChosenOn()
        {
            DailyRuns daily = Open();
            _now = new DateTime(2026, 12, 27, 16, 59, 59, DateTimeKind.Utc);
            daily.Choose();
            _now = _now.AddSeconds(5);
            Assert.AreEqual((20261228, TimeSpan.FromSeconds(86396)), (daily.Today, daily.LeftToday));
            daily.Begin();
            Assert.AreEqual((20261227, false), (daily.Day, daily.Practice));
            Assert.IsNotNull(Row(20261227));
            Assert.IsNull(Row(20261228));
        }

        /// <summary>Another program holds the file just when the menu looks. The next time the run is there.</summary>
        [Test]
        public void ARunInAFileThatIsHeldWaitsForAnotherLook()
        {
            DailyRuns first = Open();
            Begin(first);
            Stage(first, MatchResult.StageCleared, 380f, countered: 2, downs: 3);
            DailyRuns daily;
            using (new FileStream(RunFile, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) daily = Open();
            Assert.IsNull(daily.Waiting);
            Assert.IsNull(daily.Lost);
            Assert.IsFalse(daily.OfToday.closed);
            daily.Check();
            Assert.AreEqual(DailyState.Waiting, daily.State);
        }

        [Test]
        public void AKeptRunThatCannotBeReadKeepsItsPoints()
        {
            void Prepare()
            {
                if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
                DailyRuns first = Open();
                Begin(first);
                Stage(first, MatchResult.StageCleared, 380f, countered: 2, downs: 3);
            }
            void Refused(DailyRuns daily)
            {
                Assert.AreEqual((DailyState.Done, 950, true, true), (daily.State, daily.OfToday.score, daily.OfToday.closed, daily.OfToday.left));
                Assert.AreSame(daily.OfToday, daily.Lost);
                Assert.IsFalse(File.Exists(RunFile));
                Assert.AreEqual(DailyState.Done, Open().State);
                Assert.IsNull(Open().Lost, "Once.");
            }
            Prepare();
            File.WriteAllText(RunFile, "{");
            Refused(Open());
            Prepare();
            Refused(Open(rules: 6));
            Prepare();
            File.Delete(RunFile);
            Refused(Open());
            // From a build with other pieces of the town.
            Prepare();
            _profile.Edit(p => p.daily[0].version = RunContent.Version + 1);
            Refused(Open());
            // It disappears while the game is running.
            Prepare();
            DailyRuns running = Open();
            File.Delete(RunFile);
            Assert.IsFalse(running.Continue());
            Refused(running);
        }

        [Test]
        public void ARunNobodyKnowsAnyMoreIsThrownAway()
        {
            DailyRuns daily = Open();
            Begin(daily);
            Stage(daily, MatchResult.StageCleared, 380f, countered: 2, downs: 3);
            File.Delete(Path.Combine(_folder, "profile.json"));
            daily = Open();
            Assert.AreEqual(DailyState.Fresh, daily.State);
            Assert.IsFalse(File.Exists(RunFile));
        }

        [Test]
        public void GivingUpTheOldRunKeepsItsPointsAndTheTurnOfToday()
        {
            DailyRuns daily = Open();
            Begin(daily);
            Stage(daily, MatchResult.StageCleared, 380f, countered: 2, downs: 3);
            _now = _now.AddDays(1);
            daily = Open();
            daily.GiveUp();
            Assert.AreEqual((950, true, true), (Row(20261227).score, Row(20261227).closed, Row(20261227).left));
            Assert.AreEqual((DailyState.Fresh, false), (daily.State, File.Exists(RunFile)));
            Assert.AreEqual(1, _profile.Current.daily.Count);
            Assert.AreEqual(DailyState.Fresh, Open().State);
        }

        [Test]
        public void WhoLeavesInTheMiddleOfAStageGetsThePointsOfALoss()
        {
            DailyRuns daily = Open();
            Begin(daily);
            Stage(daily, MatchResult.StageCleared, 380f, countered: 2, downs: 0);
            Assert.IsTrue(File.Exists(RunFile));
            daily.Leave(Middle(daily, 100f, downs: 2).Sim, countered: 1);
            DailyRow row = Row(20261227);
            Assert.AreEqual((1000 + 150 - 100, true, true, false), (row.score, row.closed, row.left, row.won));
            Assert.AreEqual((DailyState.Done, false), (daily.State, File.Exists(RunFile)));
            Assert.IsNull(daily.Run.Carry);

            // Practice leaves no trace.
            string list = File.ReadAllText(Path.Combine(_folder, "profile.json"));
            Begin(daily);
            daily.Leave(Middle(daily, 100f, downs: 0).Sim, countered: 4);
            Assert.AreEqual(list, File.ReadAllText(Path.Combine(_folder, "profile.json")));
        }

        [Test]
        public void RP11_TheClockMayGoWhereItWants()
        {
            var random = new Random(4);
            for (int turn = 0; turn < 120; turn++)
            {
                _now = new DateTime(2026, 12, 27, 5, 0, 0, DateTimeKind.Utc).AddDays(random.Next(-40, 40)).AddHours(random.Next(24));
                DailyRuns daily = Open();
                int today = daily.Today;
                bool played = Row(today) != null;
                Assert.AreEqual(played ? DailyState.Done : DailyState.Fresh, daily.State);
                Begin(daily);
                Assert.AreEqual(played, daily.Practice);
                Stage(daily, MatchResult.Lost, 100f, 0, 0);
                Assert.IsNotNull(Row(today), "The day that was just played stays in the list, however long ago it is.");
                int[] days = _profile.Current.daily.Select(row => row.day).ToArray();
                Assert.LessOrEqual(days.Length, 30);
                CollectionAssert.AreEqual(days.Distinct().OrderByDescending(day => day), days);
            }
            Assert.AreEqual(30, Open().Run == null ? 0 : _profile.Current.daily.Count);
        }

        /// <summary>The other kept run belongs to the usual runs.</summary>
        [Test]
        public void ItNeverTouchesTheRunOfTheMenu()
        {
            string own = Path.Combine(_folder, "run.json");
            DailyRuns daily = Open();
            var director = new RunDirector(_config, new RunSaveStore(own, 5, _config));
            director.Begin(9, new RunVariant(RunVariant.Hard, RunVariantTests.NewPool));
            RunCarry carry = director.Carry;
            (carry.Stage, carry.Team) = (2, RunCarryTests.Fresh());
            director.StageEnded(MatchResult.StageCleared, carry);
            string kept = File.ReadAllText(own);
            Begin(daily);
            Stage(daily, MatchResult.StageCleared, 380f, 0, 0);
            Stage(daily, MatchResult.Lost, 380f, 0, 0);
            Assert.AreEqual(kept, File.ReadAllText(own));
            Assert.AreEqual(new RunVariant(RunVariant.Hard, RunVariantTests.NewPool), new RunDirector(_config, new RunSaveStore(own, 5, _config)).Kept(out _).Variant);
        }
    }
}
