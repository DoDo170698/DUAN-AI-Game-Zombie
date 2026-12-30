using System;
using System.Collections.Generic;
using System.Linq;
using GameZombie.Sim;
using NUnit.Framework;

namespace GameZombie.Tests
{
    /// <summary>CT-01.</summary>
    public class RunPlannerTests
    {
        private const int Seeds = 10000;

        /// <summary>The runs of version 2: one way through the first two stages, and nothing in it.</summary>
        internal static RunConfig AsBefore() => new RunConfig { morePairs = false, jamChance = 0f };

        private static int[] Doors(StagePlan plan) => new[] { plan.Doors & 3, plan.Doors >> 2 & 3, plan.Doors >> 4 & 3 };

        [Test]
        public void WithoutTheListEveryRunIsAsItWas()
        {
            RunConfig config = AsBefore(), client = AsBefore();
            var firsts = new HashSet<(byte, RouteMark, RouteMark)>();
            for (ulong seed = 0; seed < Seeds; seed++)
            for (int roads = 0; roads < 8; roads++)
            {
                var choices = (byte)roads;
                StagePlan[] run = Enumerable.Range(0, 4).Select(i => RunPlanner.Stage(seed, i, choices, config)).ToArray();
                // A client that joins later asks in any order and with a config of its own.
                for (int i = 3; i >= 0; i--) Assert.AreEqual(run[i], RunPlanner.Stage(seed, i, choices, client));

                CollectionAssert.AreEqual(new[] { (RoutePiece.P01, RoutePiece.P02), (RoutePiece.P02, RoutePiece.P01), (roads & 2) == 0 ? (RoutePiece.P04, RoutePiece.P02) : (RoutePiece.P01, RoutePiece.P05), (RoutePiece.P03, RoutePiece.None) },
                    run.Select(p => (p.First, p.Second)));
                CollectionAssert.AreEqual(new byte[] { 0, 1, 2, 3 }, run.Select(p => p.Index));
                Assert.AreEqual(RouteMark.Familiar, run[0].Mark);
                Assert.AreEqual(0, run[3].Doors);
                foreach (StagePlan plan in run) Assert.IsTrue(Doors(plan).All(d => d <= 2) && plan.Doors < 64);
                Assert.AreEqual(4, run.Select(p => p.Seed).Append(seed).Distinct().Count() - 1, "Two stages with one seed.");

                for (int i = 1; i < 4; i++)
                {
                    (StagePlan a, StagePlan b) = RunPlanner.Offer(seed, i, choices, config);
                    Assert.AreNotEqual(a.Mark, b.Mark);
                    Assert.IsTrue(a.Mark <= RouteMark.Rain && b.Mark <= RouteMark.Rain);
                    Assert.AreEqual((roads >> (i - 1) & 1) != 0 ? b : a, run[i]);
                    // The road changes what waits there, and in the third stage the place, but never the seed or the doors.
                    Assert.AreEqual(i == 2, a.First != b.First && a.Second != b.Second);
                    (a.Mark, a.First, a.Second) = (b.Mark, b.First, b.Second);
                    Assert.AreEqual(a, b);
                    if (i == 1) firsts.Add((run[1].Doors, a.Mark, b.Mark));
                }
            }
            Assert.AreEqual(27 * 4, firsts.Count, "Every set of doors and every mark comes up.");
        }

        /// <summary>Section 2.3 of 04-game-design.md, and what makes a run worth a second one.</summary>
        [Test]
        public void EveryRunLeadsThroughATownOfItsOwn()
        {
            RunConfig config = new RunConfig(), client = new RunConfig();
            var used = new Dictionary<RoutePair, int>[] { new Dictionary<RoutePair, int>(), new Dictionary<RoutePair, int>(), new Dictionary<RoutePair, int>() };
            int again = 0, runs = 0;
            for (ulong seed = 0; seed < 3000; seed++)
            for (int roads = 0; roads < 8; roads++, runs++)
            {
                var choices = (byte)roads;
                StagePlan[] run = Enumerable.Range(0, 4).Select(i => RunPlanner.Stage(seed, i, choices, config)).ToArray();
                RoutePair[] pairs = run.Select(p => new RoutePair(p.First, p.Second)).ToArray();
                for (int i = 3; i >= 0; i--) Assert.AreEqual(run[i], RunPlanner.Stage(seed, i, choices, client));
                Assert.AreEqual((RouteMark.Familiar, RoutePair.Boss, (byte)0), (run[0].Mark, pairs[3], run[3].Doors));
                Assert.IsTrue(RunPairs.All.First(pair => pair.Equals(pairs[0])).Opens);
                Assert.IsTrue(pairs[2].Has(RoutePiece.P02), "The market comes before the boss.");
                for (int i = 0; i < 3; i++)
                {
                    used[i][pairs[i]] = used[i].TryGetValue(pairs[i], out int count) ? count + 1 : 1;
                    Assert.IsTrue(Doors(run[i]).All(d => d <= 2) && run[i].Doors < 64);
                    if (i == 0) continue;
                    Assert.AreNotEqual(pairs[i - 1].Second, pairs[i].First, "Out of one door and into the same place.");
                    Assert.IsFalse(pairs.Take(i).Any(old => old.IsLike(pairs[i])), "The same two places twice.");
                    (StagePlan a, StagePlan b) = RunPlanner.Offer(seed, i, choices, config);
                    Assert.AreNotEqual(a.Mark, b.Mark);
                    Assert.IsFalse(new RoutePair(a.First, a.Second).IsLike(new RoutePair(b.First, b.Second)), "Two boards, one way.");
                    Assert.AreEqual((roads >> (i - 1) & 1) != 0 ? b : a, run[i]);
                    Assert.AreEqual(a.Seed, b.Seed);
                }
                int twice = 6 - pairs.Take(3).SelectMany(p => new[] { p.First, p.Second }).Distinct().Count();
                Assert.LessOrEqual(twice, 2);
                again += twice;
            }
            Assert.Less(again / (float)runs, 1.45f, "Six pieces a run, out of six.");
            Assert.AreEqual(RunPairs.All.Count(pair => pair.Opens), used[0].Count);
            foreach (int count in used[0].Values) Assert.AreEqual(runs / (float)used[0].Count, count, runs * 0.03f);
            Assert.IsTrue(used.All(stage => stage.Count >= 2));
            CollectionAssert.AreEquivalent(RunPairs.All, used.SelectMany(stage => stage.Keys).Distinct(), "A stage nobody ever plays.");
        }

        [Test]
        public void TheListKeepsNarrowFromNarrowAndWideFromWide()
        {
            RoutePiece[] wide = { RoutePiece.P02, RoutePiece.P05 }, narrow = { RoutePiece.P01, RoutePiece.P07 };
            CollectionAssert.AllItemsAreUnique(RunPairs.All);
            foreach (RoutePair pair in RunPairs.All)
            {
                Assert.IsFalse(wide.Contains(pair.First) && wide.Contains(pair.Second), pair.ToString());
                Assert.IsFalse(narrow.Contains(pair.First) && narrow.Contains(pair.Second), pair.ToString());
                Assert.IsTrue(!pair.Has(RoutePiece.P07) || wide.Contains(pair.First), "Into the house only out of a wide place: " + pair);
                Assert.IsFalse(pair.Has(RoutePiece.P03) || pair.Has(RoutePiece.None) || pair.First == pair.Second, pair.ToString());
            }
        }

        [Test]
        public void AJamTakesThePlaceOfOneCardAndNeverOfTheRain()
        {
            RunConfig none = new RunConfig { jamChance = 0f }, always = new RunConfig { jamChance = 1f }, usual = new RunConfig();
            int jams = 0, rained = 0;
            for (ulong seed = 0; seed < 4000; seed++)
            for (int index = 1; index < 4; index++)
            {
                var choices = (byte)(seed % 4);
                (StagePlan a, StagePlan b) = RunPlanner.Offer(seed, index, choices, none);
                Assert.IsTrue(a.Mark != RouteMark.Jam && b.Mark != RouteMark.Jam);
                (StagePlan nowA, StagePlan nowB) = RunPlanner.Offer(seed, index, choices, usual);
                if (nowA.Mark == RouteMark.Jam || nowB.Mark == RouteMark.Jam) jams++;
                (StagePlan jamA, StagePlan jamB) = RunPlanner.Offer(seed, index, choices, always);
                Assert.AreEqual(index < 3 ? 1 : 0, (jamA.Mark == RouteMark.Jam ? 1 : 0) + (jamB.Mark == RouteMark.Jam ? 1 : 0), "never into the first and the last stage");
                if (a.Mark == RouteMark.Rain || b.Mark == RouteMark.Rain)
                {
                    rained++;
                    Assert.IsTrue(jamA.Mark == RouteMark.Rain || jamB.Mark == RouteMark.Rain, "One board each.");
                }
                if (jamA.Mark == RouteMark.Jam) jamA.Mark = a.Mark;
                if (jamB.Mark == RouteMark.Jam) jamB.Mark = b.Mark;
                Assert.AreEqual((a, b), (jamA, jamB), "the place, the doors and the seed stay");
            }
            Assert.Greater(rained, 1000);
            Assert.AreEqual(8000 * usual.jamChance, jams, 250f);
        }

        [Test]
        public void LaterChoicesDoNotReachBack()
        {
            var config = new RunConfig();
            for (ulong seed = 0; seed < 200; seed++)
            for (int index = 0; index < 4; index++)
            for (int roads = 0; roads < 8; roads++)
            {
                Assert.AreEqual(RunPlanner.Stage(seed, index, (byte)(roads & (1 << index) - 1), config), RunPlanner.Stage(seed, index, (byte)roads, config));
                if (index > 0)
                    Assert.AreEqual(RunPlanner.Offer(seed, index, (byte)(roads & (1 << index - 1) - 1), config), RunPlanner.Offer(seed, index, (byte)roads, config));
            }
        }

        [Test]
        public void MarksAndDoorsAreFair()
        {
            // The rain and the jam come on top.
            var config = new RunConfig { rainChance = 0f, jamChance = 0f };
            var marks = new int[3];
            var doors = new int[3, 3];
            for (ulong seed = 0; seed < Seeds; seed++)
            {
                marks[(int)RunPlanner.Offer(seed, 1, 0, config).A.Mark]++;
                int[] open = Doors(RunPlanner.Stage(seed, 2, 0, config));
                for (int i = 0; i < 3; i++) doors[i, open[i]]++;
            }
            foreach (int count in marks) Assert.AreEqual(Seeds / 3f, count, Seeds * 0.02f);
            foreach (int count in doors) Assert.AreEqual(Seeds / 3f, count, Seeds * 0.02f);
        }

        /// <summary>Nothing in the planner counts on four stages.</summary>
        [Test]
        public void ARunOfEightStagesStillWorks()
        {
            var config = new RunConfig { morePairs = false, jamChance = 0f, stages = Enumerable.Range(0, 8).Select(_ => new StageNumbers()).ToArray(), holds = Enumerable.Range(0, 7).Select(_ => new StageHold()).ToArray() };
            for (ulong seed = 0; seed < 300; seed++)
            {
                var choices = (byte)(seed * 37);
                StagePlan[] run = Enumerable.Range(0, 8).Select(i => RunPlanner.Stage(seed, i, choices, config)).ToArray();
                for (int i = 3; i < 7; i++)
                {
                    // The third is the fork: its pieces come only once.
                    Assert.AreNotEqual((run[2].First, run[2].Second), (run[i].First, run[i].Second));
                    if (i == 4)
                    {
                        Assert.AreEqual((run[0].First, run[0].Second), (run[4].First, run[4].Second));
                        Assert.AreNotEqual(run[0].Doors, run[4].Doors);
                        Assert.AreNotEqual(run[0].Mark, run[4].Mark);
                        continue;
                    }
                    Assert.AreEqual((run[i - 2].First, run[i - 2].Second), (run[i].First, run[i].Second));
                    Assert.AreNotEqual(run[i - 2].Doors, run[i].Doors);
                    Assert.AreNotEqual(run[i - 2].Mark, run[i].Mark);
                }
                Assert.AreEqual(RoutePiece.P03, run[7].First);
            }
        }

        [Test]
        public void StagesThatDoNotExistAreRefused()
        {
            var config = new RunConfig();
            Assert.Throws<ArgumentOutOfRangeException>(() => RunPlanner.Stage(1, 4, 0, config));
            Assert.Throws<ArgumentOutOfRangeException>(() => RunPlanner.Stage(1, -1, 0, config));
            Assert.Throws<ArgumentOutOfRangeException>(() => RunPlanner.Offer(1, 0, 0, config));
        }

        [Test]
        public void BrokenConfigsAreReported()
        {
            var cases = new Dictionary<string, Action<MatchConfig>>
            {
                ["Run.holds must hold"] = c => c.Run.holds = c.Run.holds.Take(2).ToArray(),
                ["Run.stages must hold"] = c => c.Run.stages = c.Run.stages.Take(1).ToArray(),
                ["Run.holds[1].waves[1]"] = c => c.Run.holds[1].waves[1].at = 80f,
                ["Run.stages[2].maxAlive"] = c => c.Run.stages[2].maxAlive = 0,
                ["Run.safeAmmoShare"] = c => c.Run.safeAmmoShare = 1.1f,
                ["Boss.speakerHealth must hold"] = c => c.Boss.speakerHealth = new[] { 1500 },
                ["Boss.chorusSize[1]"] = c => c.Boss.chorusSize = new[] { 16, 0, 24 },
                ["Boss.chorusHelmets[0]"] = c => c.Boss.chorusHelmets = new[] { -1, 0, 1 },
                ["Boss.waveInterval[2]"] = c => c.Boss.waveInterval = new[] { 7f, 6f, 0.5f }
            };
            foreach (KeyValuePair<string, Action<MatchConfig>> item in cases)
            {
                var config = new MatchConfig();
                item.Value(config);
                var errors = new List<string>();
                ConfigValidator.Validate(config, errors);
                Assert.IsTrue(errors.Any(e => e.Contains(item.Key)), item.Key + " / " + string.Join("; ", errors));
            }
        }
    }
}
