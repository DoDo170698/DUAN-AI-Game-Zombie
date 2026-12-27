using System.Collections.Generic;
using System.Linq;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;

namespace GameZombie.Tests
{
    /// <summary>Which kinds a stage of a run shows (section 6.4 of the design), and the match that shows only one.</summary>
    public class StageKindTests
    {
        private static readonly SpecialKind[] Many = { SpecialKind.Speaker, SpecialKind.Mannequin, SpecialKind.Guard, SpecialKind.Cable, SpecialKind.Porter };

        /// <summary>Every kind is switched on, as in the game.</summary>
        private static MatchConfig Everybody()
        {
            var config = new MatchConfig();
            config.Specials.Guard.maxAlive = 1;
            return config;
        }

        private static StagePlan Stage(ulong runSeed, byte stage, MatchConfig config, RouteMark? road = null)
        {
            RunCarry carry = RunCarry.Begin(runSeed, RunVariant.Usual);
            carry.Stage = stage;
            StagePlan plan = RunStage.Of(carry).Plan(config.Run);
            if (road.HasValue) plan.Mark = road.Value;
            return plan;
        }

        private static int Points(in SpecialPlan plan) =>
            plan.Helmets + 3 * (plan.Speakers + plan.Mannequins + plan.Cables) + 4 * plan.Porters + new MatchConfig().Specials.Guard.cost * plan.Guards;

        [Test]
        public void ARunShowsOneMoreKindThenTwoMoreThenAll()
        {
            MatchConfig config = Everybody();
            var first = new HashSet<SpecialKind>();
            for (ulong run = 1; run <= 200; run++)
            {
                List<SpecialKind>[] kinds = Enumerable.Range(0, 4).Select(s => SpecialPlan.KindsOf(Stage(run, (byte)s, config), config)).ToArray();
                CollectionAssert.AreEqual(new[] { 1, 3, 5, 2 }, kinds.Select(k => k.Count));
                CollectionAssert.IsSubsetOf(kinds[0], kinds[1]);
                Assert.AreNotEqual(kinds[0][0], kinds[1][0], "What is new comes first.");
                CollectionAssert.AreEquivalent(Many, kinds[2]);
                CollectionAssert.AreEquivalent(kinds[2].Take(2), kinds[2].Except(kinds[1]));
                CollectionAssert.AreEquivalent(new[] { SpecialKind.Speaker, SpecialKind.Cable }, kinds[3]);
                first.Add(kinds[0][0]);
                for (byte s = 0; s < 4; s++)
                {
                    SpecialPlan plan = SpecialPlan.Choose(1, config, Stage(run, s, config));
                    Assert.AreEqual(plan, SpecialPlan.Choose(99, config, Stage(run, s, config)), "The seed of the run decides, not that of the stage.");
                    Assert.LessOrEqual(Points(plan), config.Run.stages[s].specialBudget);
                    bool promised = Stage(run, s, config).Mark == RouteMark.Quiet;
                    foreach (SpecialKind kind in Many)
                        if (!kinds[s].Contains(kind) && !(promised && kind == SpecialKind.Guard)) Assert.AreEqual(0, plan.Count(kind), kind + " in stage " + s);
                    Assert.LessOrEqual(plan.Cables, s < 2 ? 1 : 2);
                    Assert.LessOrEqual(plan.Porters, 1);
                    if (s == 3) Assert.AreEqual(0, plan.Helmets, "Nothing but a speaker and a cable before the boss.");
                    // A guard that the road has promised takes the last points.
                    else if (!promised) Assert.Greater(plan.Helmets, 0);
                }
            }
            Assert.AreEqual(5, first.Count, "Every kind may be the first.");
        }

        [Test]
        public void AQuietRoadHasItsGuardWhateverTheRunShows()
        {
            MatchConfig config = Everybody();
            for (ulong run = 1; run <= 50; run++)
                for (byte s = 1; s < 4; s++)
                    Assert.AreEqual(Mathf.Min(config.Run.quietGuards, config.Specials.Guard.maxAlive), SpecialPlan.Choose(1, config, Stage(run, s, config, RouteMark.Quiet)).Guards);
        }

        [Test]
        public void AQuickMatchHasOneOfTheTwoAtMostAndItsGuardAsOftenAsBefore()
        {
            MatchConfig config = Everybody();
            SpecialPlan[] nights = Enumerable.Range(0, 5).Select(seed => SpecialPlan.Choose((ulong)seed, config)).ToArray();
            Assert.IsTrue(nights.All(n => n.Cables * n.Porters == 0), "There is not room for both in every street.");
            Assert.AreEqual((2, 2, 3), (nights.Count(n => n.Cables == 1), nights.Count(n => n.Porters == 1), nights.Count(n => n.Guards == 1)));
            Assert.IsTrue(nights.All(n => n.Helmets + 3 * (n.Speakers + n.Mannequins + n.Guards + n.Cables) + 4 * n.Porters == config.Specials.budget), "Every point is spent.");
        }

        [Test]
        public void SwitchedOffTheNightsAreWhatTheyWere()
        {
            MatchConfig config = Everybody();
            config.Specials.Cable.maxAlive = config.Specials.Porter.maxAlive = 0;
            MatchConfig old = Everybody();
            old.Specials.nights = old.Specials.nights.Select(n => new SpecialNight { helmets = n.helmets, speakers = n.speakers, mannequins = n.mannequins, guards = n.guards }).ToArray();
            old.Specials.Cable.maxAlive = old.Specials.Porter.maxAlive = 0;
            for (ulong seed = 1; seed <= 20; seed++)
            {
                SpecialPlan plan = SpecialPlan.Choose(seed, config);
                Assert.AreEqual((0, 0), ((int)plan.Cables, (int)plan.Porters));
                Assert.AreEqual(SpecialPlan.Choose(seed, old), plan);
                for (byte s = 0; s < 4; s++) Assert.AreEqual(SpecialPlan.Choose(seed, old, Stage(seed, s, old)), SpecialPlan.Choose(seed, config, Stage(seed, s, config)));
            }
        }

        // -gz-special ---------------------------------------------------------------------------------------------------

        private static MatchFixture Only(SpecialKind kind) => DirectorTests.Arena(before: f =>
        {
            f.Config.Director.initialWanderers = 0;
            f.Config.Director.openingGraceSeconds = 100000f;
            // Some of these alcoves have no way out.
            f.Config.Zombie.stuckRemoveSeconds = 100000f;
            f.Level.GuardPaths = new[] { new GuardPath { A = new Vector3(12f, 0f, 60f), B = new Vector3(20f, 0f, 60f), C = new Vector3(20f, 0f, 70f) } };
            f.Level.MannequinSpots = Enumerable.Range(0, 6).Select(i => new MannequinSpot { Position = new Vector3(i * 5f, 0f, -24f) }).ToArray();
        }, setup: new MatchSetup { Seed = 1, HumanPrimary = WeaponId.Rifle, Debug = new DebugOptions { Invulnerable = true, OnlySpecial = kind } });

        [Test]
        public void OnlyTheKindThatWasAskedForComesAgainAndAgain(
            [Values(SpecialKind.Helmet, SpecialKind.Speaker, SpecialKind.Mannequin, SpecialKind.Guard, SpecialKind.Cable, SpecialKind.Porter)] SpecialKind kind)
        {
            MatchFixture m = Only(kind);
            uint gone = 0;
            for (int i = 0; i < 3; i++)
            {
                m.Log.Clear();
                for (int t = 0; t < 60 * 40 && m.Count(GameplayEventType.SpecialSpawned) == 0; t++) m.Ticks(1);
                GameplayEvent came = m.Last(GameplayEventType.SpecialSpawned);
                Assert.AreEqual((byte)kind, came.Param);
                Assert.AreEqual(i == 0 ? 10f : 25f, SimTime.ToSeconds(came.Tick - gone), 1f);
                m.Seconds(30f);
                Assert.AreEqual(1, m.Count(GameplayEventType.SpecialSpawned), "Not before it is dead.");
                Assert.IsTrue(m.Sp(came.TargetId).Revealed);
                m.RealHorde.Despawn(m.Handle(came.TargetId));
                gone = m.Sim.Match.Tick;
            }
        }

        [Test]
        public void TheShowmanComesWithoutBeingCalled()
        {
            var stage = new BossStage(new Vector3(0f, 0f, 160f), change: m => m.Config.Specials.nights = new[] { new SpecialNight { helmets = 3 } }, only: SpecialKind.Showman);
            stage.M.Seconds(10f + stage.M.Config.Boss.arrivalDelaySeconds + 1f);
            Assert.IsTrue(stage.M.Sim.Context.Boss.IsAlive);
            Assert.AreEqual(1, stage.M.Count(GameplayEventType.SpecialSpawned));
            Assert.AreEqual(MatchPhase.Advancing, stage.M.Sim.Match.Phase);
        }
    }
}
