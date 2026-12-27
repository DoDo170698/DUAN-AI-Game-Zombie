using System.Linq;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace GameZombie.Tests
{
    /// <summary>What holds for all special zombies, and what cards do to the horde.</summary>
    public class SpecialRulesTests
    {
        [Test]
        public void ThereIsRoomForEightAndTheyCountLikeAllOthers()
        {
            MatchFixture m = SpecialKit.Match(null, 0);
            var slots = Enumerable.Range(0, HordeData.MaxSpecials).Select(i => m.Special(new[] { SpecialKind.Helmet, SpecialKind.Speaker, SpecialKind.Mannequin, SpecialKind.Cable, SpecialKind.Porter }[i % 5], new Vector3(i * 3f, 0f, 100f))).ToArray();
            Assert.AreEqual(8, m.RealHorde.AliveCount);
            Assert.IsFalse(m.RealHorde.TrySpawn(new SpawnRequest { Position = new Vector3(0f, 0f, 90f), Special = SpecialKind.Helmet }, out _));
            Assert.AreEqual(8, m.RealHorde.AliveCount);
            CollectionAssert.AreEquivalent(Enumerable.Range(0, 8), slots.Select(m.Sim.Specials.IndexOf));

            m.RealHorde.Despawn(m.Handle(slots[3]));
            Assert.AreEqual(-1, m.Sim.Specials.IndexOf(slots[3]));
            Assert.AreEqual(SpecialKind.None, m.Sim.Specials.Get(3).Kind);
            int ordinary = m.Spawn(new Vector3(0f, 0f, 90f));
            Assert.AreEqual(slots[3], ordinary);
            Assert.AreEqual(-1, m.Sim.Specials.IndexOf(ordinary));
            Assert.AreEqual(100, m.Z(ordinary).Health);
        }

        [Test]
        public void APushWithTheCardStaggersWhoeverStandsInTheWayOnceAndNoFurther()
        {
            MatchFixture m = SpecialKit.Match(null, 0);
            int pushed = m.Spawn(new Vector3(0f, 0f, 1.5f)), second = m.Spawn(new Vector3(0.3f, 0f, 2.8f)), third = m.Spawn(new Vector3(0.3f, 0f, 3.75f)),
                beside = m.Spawn(new Vector3(1.6f, 0f, 1.8f));
            m.RealHorde.ApplyShove(m.Handle(pushed), 0, Vector3.forward, 1.5f, 0.8f, true);
            Assert.AreEqual(ZombieMode.Stagger, m.Z(pushed).Mode);
            Assert.AreEqual(ZombieMode.Stagger, m.Z(second).Mode);
            Assert.AreNotEqual(ZombieMode.Stagger, m.Z(third).Mode);
            Assert.AreNotEqual(ZombieMode.Stagger, m.Z(beside).Mode);
            Assert.AreEqual(m.Config.Zombie.staggerSeconds, m.RealHorde.Mind(second).StunLeft);
            m.Seconds(0.5f);
            Assert.AreNotEqual(ZombieMode.Stagger, m.Z(second).Mode);

            m = SpecialKit.Match(null, 0);
            pushed = m.Spawn(new Vector3(0f, 0f, 1.5f));
            second = m.Spawn(new Vector3(0.3f, 0f, 2.8f));
            m.RealHorde.ApplyShove(m.Handle(pushed), 0, Vector3.forward, 1.5f, 0.8f, false);
            Assert.AreNotEqual(ZombieMode.Stagger, m.Z(second).Mode, "Not without the card.");
        }

        [Test]
        public void ALureDrawsOrdinaryZombiesOffTheirVictimAndNoSpecials()
        {
            MatchFixture m = SpecialKit.Match(null, 0, 1);
            m.Sim.Context.Debug.Invulnerable = true;
            m.Place(0, Vector3.zero);
            m.Place(1, new Vector3(12f, 0f, 0f));
            int biting = m.Spawn(new Vector3(0f, 0f, 1.2f)), far = m.Spawn(new Vector3(38f, 0f, 0f)), special = m.Special(SpecialKind.Helmet, new Vector3(-1.2f, 0f, 0f));
            m.Seconds(1.5f);
            Assert.AreEqual((0, 0), (m.Z(biting).TargetSurvivorId, m.Z(special).TargetSurvivorId));
            Assert.AreEqual(1, m.RealHorde.Lure(1, 25f, 4f));
            Assert.AreEqual(1, m.Z(biting).TargetSurvivorId);
            Assert.AreEqual(0, m.Z(special).TargetSurvivorId);
            for (int i = 0; i < 230; i++)
            {
                m.Ticks(1);
                Assert.AreEqual(1, m.Z(biting).TargetSurvivorId, "For four seconds nothing else counts.");
            }
            Assert.AreNotEqual(1, m.Z(far).TargetSurvivorId);
            Assert.AreEqual(0, m.RealHorde.Lure(4, 1f, 4f), "Nobody around, nobody drawn.");
        }

        [Test]
        public void AStaggeredZombieFinishesThatBeforeItFollowsTheLure()
        {
            MatchFixture m = SpecialKit.Match(null, 0, 1);
            m.Place(0, Vector3.zero);
            m.Place(1, new Vector3(12f, 0f, 0f));
            int slot = m.Spawn(new Vector3(0f, 0f, 5f));
            m.Ticks(1);
            m.RealHorde.ApplyShove(m.Handle(slot), Vector3.forward, 0f, 0.8f);
            Assert.AreEqual(1, m.RealHorde.Lure(1, 25f, 4f));
            Assert.AreEqual(ZombieMode.Stagger, m.Z(slot).Mode);
            m.Seconds(0.7f);
            Assert.AreEqual(ZombieMode.Stagger, m.Z(slot).Mode);
            m.Seconds(0.2f);
            Assert.AreEqual((ZombieMode.Chase, 1), (m.Z(slot).Mode, m.Z(slot).TargetSurvivorId));
        }

        /// <summary>Things wider than an arm is long keep nobody safe, neither from them nor from the others.</summary>
        [TestCase(SpecialKind.Helmet, 2.5f)]
        [TestCase(SpecialKind.Helmet, 4f)]
        [TestCase(SpecialKind.Speaker, 2.5f)]
        [TestCase(SpecialKind.Speaker, 4f)]
        [TestCase(SpecialKind.Mannequin, 2.5f)]
        [TestCase(SpecialKind.Mannequin, 4f)]
        [TestCase(SpecialKind.Cable, 4f)]
        [TestCase(SpecialKind.Porter, 2.5f)]
        [TestCase(SpecialKind.Porter, 4f)]
        public void NobodyIsSafeBetweenThings(SpecialKind kind, float width)
        {
            MatchFixture m = SpecialKit.Match(null, 0);
            m.World.Props.Add(new Bounds(new Vector3(0f, 0.4f, 0f), new Vector3(width, 0.8f, width)));
            Vector3 from = new Vector3(0f, 0f, kind == SpecialKind.Mannequin ? 6f : 8f);
            m.LookAwayFrom(0, from);
            int slot = m.Special(kind, from, 180f, Vector3.zero);
            if (kind == SpecialKind.Speaker) m.Shoot(0, slot, HitZone.Part, 120);
            m.Seconds(10f);
            int damage = m.Config.Specials.Of(kind).damage;
            Assert.AreEqual(damage > 0 ? damage : m.Config.Zombie.attackDamage, m.Log.First(e => e.Type == GameplayEventType.SurvivorDamaged).Amount);
        }

        /// <summary>One that passes for a real mannequin does not give itself away.</summary>
        [Test]
        public void ABurstingSpeakerDoesNotWakeAMannequin()
        {
            MatchFixture m = SpecialKit.Match(null, 0);
            int mannequin = m.Special(SpecialKind.Mannequin, new Vector3(0f, 0f, 50f)), speaker = m.Special(SpecialKind.Speaker, new Vector3(3f, 0f, 50f));
            m.Shoot(0, speaker, HitZone.Part, 120);
            m.Seconds(1f);
            Assert.AreEqual(SpecialPhase.Dormant, m.Sp(mannequin).Phase);
            Assert.AreEqual(new Vector3(0f, 0f, 50f), m.Z(mannequin).Position);
        }

        /// <summary>The scene the frame rate is measured in shows the worst moment of a match.</summary>
        [TestCase(true)]
        [TestCase(false)]
        public void ThePerformanceSceneHoldsEveryKindAtOnce(bool roguelite)
        {
            var m = new MatchFixture(new MatchSetup
            {
                Seed = 1, HumanPrimary = WeaponId.Rifle, Debug = new DebugOptions { HoldZombieCount = true, Invulnerable = true, InfiniteReserve = true }
            }, true, f =>
            {
                f.Config.Roguelite.enabled = roguelite;
                f.Level.ZombieSpawns = Enumerable.Range(0, 24).Select(i => new ZombieSpawnPoint
                {
                    Position = new Vector3(12f, 0f, -10f) + Quaternion.Euler(0f, i * 15f, 0f) * Vector3.forward * (i % 2 == 0 ? 25f : 60f)
                }).ToArray();
            });
            for (int id = 0; id < 6; id++)
            {
                m.Brains[id].Command.Yaw = id * 60f;
                m.Hold(id, CommandButtons.Fire);
            }
            int Alive(SpecialKind kind) => Enumerable.Range(0, m.Sim.Specials.Capacity).Count(i => m.Sim.Specials.Get(i).Kind == kind);
            for (int i = 0; i < 900; i++)
            {
                m.Ticks(1);
                Assert.AreEqual(150, m.RealHorde.AliveCount);
                Assert.AreEqual(roguelite ? 3 : 0, Alive(SpecialKind.Helmet));
                Assert.AreEqual(roguelite ? 1 : 0, Alive(SpecialKind.Speaker));
                Assert.AreEqual(roguelite ? 2 : 0, Alive(SpecialKind.Mannequin));
                Assert.AreEqual(roguelite ? 1 : 0, Alive(SpecialKind.Porter));
                Assert.AreEqual(roguelite ? 1 : 0, Alive(SpecialKind.Cable));
            }
            for (int i = 0; i < m.Sim.Specials.Capacity; i++) Assert.AreEqual(roguelite, m.Sim.Specials.Get(i).Revealed, "All of them are awake.");
            Assert.That(() => { for (int i = 0; i < 120; i++) m.Sim.Tick(); }, Is.Not.AllocatingGCMemory());
        }
    }
}
