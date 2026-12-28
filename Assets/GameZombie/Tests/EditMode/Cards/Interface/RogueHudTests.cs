using System.Linq;
using GameZombie.Client;
using GameZombie.Sim;
using NUnit.Framework;

namespace GameZombie.Tests
{
    /// <summary>What the HUD and the results say about cards and special zombies, as far as it needs no picture.</summary>
    public class RogueHudTests
    {
        // Who watches the mannequin ------------------------------------------------------------------

        private static SpecialState Watched(int watchers, SpecialPhase phase = SpecialPhase.Active) =>
            new SpecialState { Kind = SpecialKind.Mannequin, Phase = phase, Revealed = true, Watchers = (byte)watchers };

        /// <summary>What stands there after so long, seen by survivor 0.</summary>
        private static string After(ref WatchSign sign, int watchers, float seconds, SpecialPhase phase = SpecialPhase.Active, int playerId = 0)
        {
            const float Frame = 1f / 60f;
            for (float t = 0f; t < seconds; t += Frame) sign.Next(Watched(watchers, phase), playerId, Frame);
            return sign.Text();
        }

        [Test]
        public void TheSignNamesWhoeverWatches()
        {
            foreach ((int watchers, string text) in new[]
                     {
                         (0b000001, "Chỉ có bạn canh. Đừng rời mắt!"), (0b000101, "Bạn đang canh"), (0b001000, UiText.Name(3) + " đang canh"),
                         (0b011100, "3 người canh"), (0, "Không ai canh!")
                     })
            {
                var sign = new WatchSign();
                Assert.AreEqual(text, After(ref sign, watchers, 0.01f), "The first one shows at once.");
            }
            var cracked = new WatchSign();
            Assert.AreEqual("Nứt vỏ! Bắn!", After(ref cracked, 0b000001, 0.01f, SpecialPhase.Cracked));
            var spectator = new WatchSign();
            Assert.AreEqual(UiText.Name(0) + " đang canh", After(ref spectator, 0b000001, 0.01f, playerId: -1), "Whoever is dead watches nothing.");
        }

        [Test]
        public void TheSignDoesNotFlickerButWarnsAtOnce()
        {
            var sign = new WatchSign();
            After(ref sign, 0b000001, 1f);
            for (int i = 0; i < 20; i++)
            {
                Assert.AreEqual(UiText.OnlyYouWatch, After(ref sign, 0b000011, 0.1f), "Somebody else glances at it.");
                Assert.AreEqual(UiText.OnlyYouWatch, After(ref sign, 0b000001, 0.1f));
            }
            Assert.AreEqual(UiText.YouWatch, After(ref sign, 0b000011, 0.25f));
            Assert.AreEqual(UiText.NobodyWatches, After(ref sign, 0, 0.01f));
            Assert.AreEqual(UiText.NobodyWatches, After(ref sign, 0b000001, 0.1f));
            Assert.AreEqual(UiText.OnlyYouWatch, After(ref sign, 0b000001, 0.2f));
            Assert.AreEqual(UiText.ShellCracked, After(ref sign, 0b000001, 0.01f, SpecialPhase.Cracked));
        }

        // The reminder --------------------------------------------------------------------------------

        [Test]
        public void TheReminderCountsWhatThePlayerCanStillPick()
        {
            var stage = new HudStage(CardKit.Calm().Sim);
            Assert.AreEqual(0, CardRowPanel.OpenPicks(stage, 0));
            stage.Offer(0, CardId.C01, CardId.C07, CardId.C08, turns: 2);
            Assert.AreEqual(2, CardRowPanel.OpenPicks(stage, 0));
            stage.OfferTeam(CardId.D1, CardId.D2, CardId.D5, turns: 2);
            Assert.AreEqual(4, CardRowPanel.OpenPicks(stage, 0));
            stage.Vote(1, 0);
            Assert.AreEqual(4, CardRowPanel.OpenPicks(stage, 0), "Somebody else has voted.");
            stage.Vote(0, 2);
            Assert.AreEqual(3, CardRowPanel.OpenPicks(stage, 0), "The vote is cast; one more of the team is to come.");
        }

        // Titles --------------------------------------------------------------------------------------

        [Test]
        public void TheOneWhoStandsOutMostGetsTheTitle()
        {
            var stats = new SurvivorStats[6];
            for (int id = 0; id < 6; id++) stats[id] = new SurvivorStats { Kills = 10, NoiseMade = 1000, ShotsFired = 40, ShotsHit = 30, Headshots = 4 };
            stats[0].ZombiesLured = 12;
            stats[1].NoiseMade = 300;
            stats[2].KillsWhileDowned = 2;
            stats[3].RevivesDone = 3;
            stats[4].Headshots = 16;
            stats[5].Kills = 25;
            CollectionAssert.AreEqual(new[] { RunTitle.Voice, RunTitle.Whisperer, RunTitle.NotDoneYet, RunTitle.Doctor, RunTitle.Marksman, RunTitle.Sweeper }, RunTitles.Choose(stats));
        }

        [Test]
        public void NobodyGetsATitleForNothingAndNoTitleComesTwice()
        {
            Assert.IsTrue(RunTitles.Choose(new SurvivorStats[6]).All(t => t == RunTitle.ToTheEnd));

            var stats = new SurvivorStats[6];
            stats[2] = new SurvivorStats { Kills = 30, RevivesDone = 4, HelmetsKnocked = 3, SpeakersBroken = 2, WatchTicks = 600, ZombiesLured = 9, KillsWhileDowned = 1 };
            stats[4] = new SurvivorStats { Kills = 5, RevivesDone = 1 };
            RunTitle[] titles = RunTitles.Choose(stats);
            Assert.AreEqual(5, titles.Count(t => t == RunTitle.ToTheEnd), "One was best at everything, and second best is no title.");
            Assert.AreNotEqual(RunTitle.ToTheEnd, titles[2]);

            for (ulong seed = 1; seed <= 200; seed++)
            {
                var dice = new SimRandom(seed, RandomStream.Layout, 0);
                for (int id = 0; id < 6; id++)
                    stats[id] = new SurvivorStats
                    {
                        Kills = dice.Range(0, 40), Headshots = dice.Range(0, 20), ShotsFired = dice.Range(0, 90), ShotsHit = dice.Range(0, 60), RevivesDone = dice.Range(0, 3),
                        ZombiesLured = dice.Range(0, 5), NoiseMade = dice.Range(0, 3000), KillsWhileDowned = dice.Range(0, 2), HelmetsKnocked = dice.Range(0, 3),
                        WatchTicks = dice.Range(0, 500), SpeakersBroken = dice.Range(0, 2), LastZoneEntryTick = dice.Range(0, 9000),
                        Outcome = dice.Range(0, 2) == 0 ? SurvivorOutcome.Escaped : SurvivorOutcome.Dead
                    };
                RunTitle[] given = RunTitles.Choose(stats).Where(t => t != RunTitle.ToTheEnd).ToArray();
                Assert.AreEqual(given.Length, given.Distinct().Count(), "seed " + seed);
            }
        }

        [Test]
        public void ThirtyShotsMakeAMarksmanAndOnlyWhoEscapedKeepsTheDoor()
        {
            var stats = new SurvivorStats[6];
            stats[0] = new SurvivorStats { ShotsFired = 29, ShotsHit = 29, Headshots = 29 };
            for (int id = 1; id < 6; id++) stats[id] = new SurvivorStats { ShotsFired = 100, ShotsHit = 50, Headshots = id };
            Assert.AreEqual(RunTitle.Marksman, RunTitles.Choose(stats)[5]);

            stats = new SurvivorStats[6];
            for (int id = 0; id < 6; id++) stats[id] = new SurvivorStats { Outcome = id < 3 ? SurvivorOutcome.Escaped : SurvivorOutcome.LeftBehind, LastZoneEntryTick = 1000 + id };
            RunTitle[] titles = RunTitles.Choose(stats);
            Assert.AreEqual(RunTitle.Gatekeeper, titles[2], "The last one in who got away, not the last one near the bus.");
            Assert.AreEqual(5, titles.Count(t => t == RunTitle.ToTheEnd));
        }

        // Settings ------------------------------------------------------------------------------------

        [Test]
        public void WhatTheTeamHasLearnedIsKept()
        {
            var settings = new GameSettings();
            Assert.AreEqual(0, settings.specialsLearned);
            settings.specialsLearned = 1 << (int)SpecialKind.Helmet | 1 << (int)SpecialKind.Mannequin;
            GameSettings read = GameSettings.Parse(settings.ToJson(), out bool complete);
            Assert.IsTrue(complete);
            Assert.AreEqual(settings.specialsLearned, read.specialsLearned);
            StringAssert.Contains("\"specialsLearned\": 0", new GameSettings().ToJson());
        }

        // Cabinets ------------------------------------------------------------------------------------

        [Test]
        public void ACabinetIsMarkedWhenItsGateIsUpAndUntilItWasOpened()
        {
            MatchFixture match = CardKit.Calm();
            Assert.IsFalse(MarkerLayer.CanBeOpened(match.Sim, 0) || MarkerLayer.CanBeOpened(match.Sim, 1));
            match.OpenGate(0);
            Assert.IsTrue(MarkerLayer.CanBeOpened(match.Sim, 0));
            Assert.IsFalse(MarkerLayer.CanBeOpened(match.Sim, 1), "Its gate is still shut.");
            match.OpenCabinet(0);
            Assert.IsFalse(MarkerLayer.CanBeOpened(match.Sim, 0));
            MatchFixture off = CardKit.Match(change: f => f.Config.Roguelite.enabled = false);
            off.OpenGate(0);
            Assert.IsFalse(MarkerLayer.CanBeOpened(off.Sim, 0));
        }

        [TestCase(0.47f, false)]
        [TestCase(0.48f, true)]
        public void ACabinetIsMarkedAsSoonAsThereIsRoomToWalkUnderItsGate(float progress, bool marked)
        {
            MatchFixture match = CardKit.Calm();
            match.Sim.Context.Gates[0].Mode = GateMode.Opening;
            match.Sim.Context.Gates[0].Progress = progress;
            Assert.AreEqual(marked, MarkerLayer.CanBeOpened(match.Sim, 0));
        }
    }
}
