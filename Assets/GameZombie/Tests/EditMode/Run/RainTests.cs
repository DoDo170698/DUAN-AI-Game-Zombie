using System;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;

namespace GameZombie.Tests
{
    /// <summary>The road "Mưa Lớn" (04-game-design.md of the roguelite run, section 1.5).</summary>
    public class RainTests
    {
        private static RunCarry Way(RouteMark road, int stage = 1) => RunShortcut.To(7, stage, WeaponId.Rifle, new MatchConfig(), RunVariant.Usual, road);

        [Test]
        public void RainTakesThePlaceOfOneCardAndChangesNothingElse()
        {
            RunConfig dry = new RunConfig { rainChance = 0f, jamChance = 0f }, usual = new RunConfig { jamChance = 0f }, wet = new RunConfig { rainChance = 1f, jamChance = 0f };
            int rainy = 0, onB = 0;
            for (ulong seed = 0; seed < 4000; seed++)
            for (int index = 1; index < 4; index++)
            {
                byte choices = (byte)(seed % 4);
                (StagePlan a, StagePlan b) = RunPlanner.Offer(seed, index, choices, dry);
                Assert.IsTrue(a.Mark != RouteMark.Rain && b.Mark != RouteMark.Rain);
                (StagePlan wetA, StagePlan wetB) = RunPlanner.Offer(seed, index, choices, wet);
                Assert.AreEqual(index < 3 ? 1 : 0, (wetA.Mark == RouteMark.Rain ? 1 : 0) + (wetB.Mark == RouteMark.Rain ? 1 : 0), "never into the first and the last stage");
                (StagePlan nowA, StagePlan nowB) = RunPlanner.Offer(seed, index, choices, usual);
                bool rains = nowA.Mark == RouteMark.Rain || nowB.Mark == RouteMark.Rain;
                Assert.AreEqual(rains ? (wetA, wetB) : (a, b), (nowA, nowB));
                if (rains) rainy++;
                if (wetB.Mark == RouteMark.Rain)
                {
                    onB++;
                    wetB.Mark = b.Mark;
                }
                else if (index < 3) wetA.Mark = a.Mark;
                Assert.AreEqual((a, b), (wetA, wetB), "the place, the doors and the seed stay");
            }
            Assert.AreEqual(8000 * usual.rainChance, rainy, 250f);
            Assert.AreEqual(4000f, onB, 250f);
        }

        [Test]
        public void EveryNoiseIsSmallerWhoeverMakesIt()
        {
            var config = new MatchConfig();
            foreach (RouteMark road in new[] { RouteMark.Familiar, RouteMark.Crowded, RouteMark.Quiet, RouteMark.Rain })
            {
                var rules = new StageRules(Way(road), config.Run);
                Assert.AreEqual(road, rules.Plan.Mark);
                Assert.AreEqual(road == RouteMark.Rain ? 0.6f : 1f, rules.RainNoiseScale);
                if (road == RouteMark.Rain) Assert.AreEqual((1f, 0, 1f), (rules.HordeScale, rules.ExtraRerolls, rules.NoiseScale), "nothing else");
            }
            var bus = new NoiseBus { RainScale = 0.6f };
            bus.Emit(new NoiseEvent { Radius = 10f, SourceSurvivorId = 2 });
            bus.Emit(new NoiseEvent { Radius = 10f, SourceSurvivorId = -1 });
            Assert.AreEqual(6f, bus[0].Radius, 1e-5f);
            Assert.AreEqual(6f, bus[1].Radius, 1e-5f);
        }

        [TestCase(RouteMark.Familiar, true)]
        [TestCase(RouteMark.Rain, false)]
        public void AShotIsNotHeardAsFar(RouteMark road, bool hears)
        {
            var m = new MatchFixture(new MatchSetup { Seed = 1, Carry = Way(road) }, realHorde: true);
            // Rifle shots carry 45 m, in the rain 27 m.
            int far = m.Spawn(new Vector3(0f, 0f, -36f), yaw: 180f), near = m.Spawn(new Vector3(0f, 0f, -24f), yaw: 180f);
            m.Sim.Noise.Emit(new NoiseEvent { Position = m.S(0).Position, Radius = m.Config.Weapons[(int)WeaponId.Rifle].noiseRadius, Kind = NoiseKind.Gunshot, SourceSurvivorId = 0 });
            m.Ticks(60);
            Assert.AreEqual(hears, m.Z(far).Mode != ZombieMode.Wander && m.Z(far).Mode != ZombieMode.Idle);
            Assert.IsTrue(m.Z(near).Mode != ZombieMode.Wander && m.Z(near).Mode != ZombieMode.Idle);
        }

        /// <summary>Whoever does not hear the team is not one it ran past.</summary>
        [TestCase(RouteMark.Familiar, 4)]
        [TestCase(RouteMark.Rain, 2)]
        public void TheWayAsksForFewer(RouteMark road, int waves)
        {
            var m = new MatchFixture(new MatchSetup { Seed = 1, Carry = Way(road) }, beforeStart: f =>
            {
                f.Config.Run.stages[1].wayZombies = 100;
                f.Config.Director.leftBehindWave = 24;
            });
            Assert.AreEqual(waves, LeftBehind.Waves(m.Sim));
        }

        [Test]
        public void TheRainComesUpSmoothlyAndStays()
        {
            var m = new MatchFixture(new MatchSetup { Seed = 1, Carry = Way(RouteMark.Rain, 2) });
            IMatchView view = m.Sim;
            Assert.AreEqual(0f, view.Rain);
            float before = 0f;
            for (int i = 0; i < 10 * SimTime.TicksPerSecond; i++)
            {
                m.Ticks(1);
                Assert.IsTrue(view.Rain >= before && view.Rain - before < 0.02f, "tick " + i);
                before = view.Rain;
            }
            Assert.AreEqual(1f, before);
            Assert.AreEqual(0.6f, RunRules.HearingScale(view));
            foreach (MatchSetup dry in new[] { new MatchSetup { Seed = 1 }, new MatchSetup { Seed = 1, Carry = Way(RouteMark.Quiet) } })
            {
                var other = new MatchFixture(dry);
                other.Seconds(10f);
                Assert.AreEqual((0f, 1f), (((IMatchView)other.Sim).Rain, RunRules.HearingScale(other.Sim)));
            }
        }

        [Test]
        public void ARoadCanBeAskedFor([Values(1, 2)] int stage)
        {
            var config = new MatchConfig();
            config.Run.darkPairs = RunBlackout.All;
            foreach (RouteMark road in Enum.GetValues(typeof(RouteMark)))
            for (ulong seed = 1; seed <= 40; seed++)
            {
                RunCarry carry = RunShortcut.To(seed, stage, WeaponId.Rifle, config, RunVariant.Usual, road);
                Assert.AreEqual(road, RunPlanner.Stage(carry.RunSeed, stage, carry.Choices, config.Run).Mark);
                Assert.IsTrue(RunRules.IsValid(carry, config));
                (StagePlan a, StagePlan b) = RunPlanner.Offer(seed, stage, (byte)(RunShortcut.To(seed, stage, WeaponId.Rifle, config, RunVariant.Usual).Choices & (1 << (stage - 1)) - 1), config.Run);
                if (a.Mark == road || b.Mark == road) Assert.AreEqual(seed, carry.RunSeed, "The seed has such a road already.");
                Assert.AreEqual(carry.Choices, RunShortcut.To(seed, stage, WeaponId.Rifle, config, RunVariant.Usual, road).Choices);
            }
        }

        [Test]
        public void ARoadThatIsNowhereIsRefused()
        {
            var config = new MatchConfig();
            Assert.Throws<ArgumentException>(() => RunShortcut.To(1, 0, WeaponId.Rifle, config, RunVariant.Usual, RouteMark.Quiet));
            Assert.Throws<ArgumentException>(() => RunShortcut.To(1, 3, WeaponId.Rifle, config, RunVariant.Usual, RouteMark.Rain));
            Assert.Throws<ArgumentException>(() => RunShortcut.To(1, 1, WeaponId.Rifle, config, RunVariant.Usual, RouteMark.Blackout), "No dark scene, no dark road.");
            Assert.AreEqual(1ul, RunShortcut.To(1, 0, WeaponId.Rifle, config, RunVariant.Usual, RouteMark.Familiar).RunSeed);
        }
    }
}
