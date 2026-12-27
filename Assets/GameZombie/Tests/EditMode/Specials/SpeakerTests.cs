using System.Collections.Generic;
using System.Linq;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;

namespace GameZombie.Tests
{
    /// <summary>RT-06 for Kẹo Kéo.</summary>
    public class SpeakerTests
    {
        private static MatchFixture Team(System.Action<MatchFixture> change = null)
        {
            MatchFixture m = SpecialKit.Match(change, 0, 1, 2);
            for (int id = 0; id < 3; id++) m.Place(id, new Vector3(id * 2f - 2f, 0f, 0f));
            m.Sim.Context.Debug.Invulnerable = true;
            return m;
        }

        private static float Nearest(MatchFixture m, int slot) =>
            Enumerable.Range(0, 3).Min(id => Vector3.Distance(m.S(id).Position, m.Z(slot).Position));

        [Test]
        public void ItComesAndThenKeepsItsDistanceAndNeverHits()
        {
            MatchFixture m = Team();
            int slot = m.Special(SpecialKind.Speaker, new Vector3(5f, 0f, 38f));
            m.Seconds(10f);
            float least = float.MaxValue, most = 0f, walked = 0f;
            int shown = 0;
            Vector3 eye = m.S(1).Position + Vector3.up * 1.65f;
            for (int i = 0; i < 60 * 60; i++)
            {
                m.Ticks(1);
                float distance = Nearest(m, slot);
                least = Mathf.Min(least, distance);
                most = Mathf.Max(most, distance);
                walked += Vector3.Distance(m.Z(slot).Position, m.Z(slot).PrevPosition);
                if (SpeakerBox.IsOpenTo(eye, m.Z(slot).Position, m.Z(slot).Yaw, m.Config)) shown++;
            }
            Assert.GreaterOrEqual(least, 12f);
            Assert.LessOrEqual(most, 18f);
            Assert.Greater(walked, 60f, "It walks up and down.");
            Assert.Greater(shown / 3600f, 0.25f, "The team gets to see the box.");
            Assert.AreEqual(0, m.Count(GameplayEventType.SurvivorDamaged) + m.Count(GameplayEventType.ZombieAttack));
        }

        [Test]
        public void ItBacksOffFromATeamThatComesCloserAndFollowsOneThatLeaves()
        {
            MatchFixture m = Team();
            int slot = m.Special(SpecialKind.Speaker, new Vector3(0f, 0f, 16f));
            m.Seconds(2f);
            for (int id = 0; id < 3; id++) m.Place(id, m.Z(slot).Position + new Vector3(id - 1f, 0f, -7f));
            m.Seconds(4f);
            Assert.Greater(Nearest(m, slot), 11.5f);
            Vector3 left = m.Z(slot).Position;
            for (int id = 0; id < 3; id++) m.Place(id, left + new Vector3(id * 2f - 2f, 0f, -35f));
            m.Seconds(12f);
            Assert.That(Nearest(m, slot), Is.InRange(12f, 18.1f));
        }

        [Test]
        public void ItWalksAroundAWallToFindTheTeam()
        {
            MatchFixture m = Team();
            m.World.Walls.Add(new Bounds(new Vector3(0f, 2f, 9f), new Vector3(8f, 4f, 0.5f)));
            int slot = m.Special(SpecialKind.Speaker, new Vector3(0f, 0f, 15f));
            m.Seconds(12f);
            int seen = 0;
            for (int i = 0; i < 600; i++)
            {
                m.Ticks(1);
                if (m.World.HasLineOfSight(m.Z(slot).Position + Vector3.up * 1.6f, m.Sim.Context.Eye(m.Z(slot).TargetSurvivorId))) seen++;
            }
            Assert.Greater(seen, 480);
        }

        [Test]
        public void NobodyInItsAuraStaggersUntilTheSpeakerIsBroken()
        {
            MatchFixture m = Team(c => c.Config.Zombie.zombieHealth = 1000);
            int speaker = m.Special(SpecialKind.Speaker, new Vector3(0f, 0f, 15f));
            m.Ticks(12);
            Vector3 center = m.Z(speaker).Position;
            int inside = m.Spawn(center + new Vector3(11f, 0f, 3f)), outside = m.Spawn(center + new Vector3(13.5f, 0f, 0f));
            m.Ticks(7);
            foreach (int slot in new[] { inside, outside, speaker }) m.Shoot(0, slot, HitZone.Head, 60);
            Assert.AreNotEqual(ZombieMode.Stagger, m.Z(inside).Mode);
            Assert.AreNotEqual(ZombieMode.Stagger, m.Z(speaker).Mode);
            Assert.AreEqual(ZombieMode.Stagger, m.Z(outside).Mode);

            m.RealHorde.ApplyShove(m.Handle(inside), Vector3.forward, 1.5f, 0.8f);
            Assert.AreEqual(ZombieMode.Stagger, m.Z(inside).Mode, "A push still works.");
            m.Seconds(1.2f);
            m.Shoot(0, speaker, HitZone.Part, 120);
            m.Ticks(1);
            m.Shoot(0, inside, HitZone.Head, 60);
            Assert.AreEqual(ZombieMode.Stagger, m.Z(inside).Mode);
        }

        [Test]
        public void ABrokenSpeakerStunsEverythingWithinExactlySixMetresForThreeSeconds()
        {
            MatchFixture m = Team();
            int speaker = m.Special(SpecialKind.Speaker, new Vector3(0f, 0f, 15f));
            m.Ticks(2);
            Vector3 center = m.Z(speaker).Position;
            var near = new List<int>();
            var far = new List<int>();
            for (int i = 0; i < 12; i++)
            {
                Vector3 direction = SurvivorGeometry.Forward(i * 30f, 0f);
                near.Add(m.Spawn(center + direction * 5.99f));
                far.Add(m.Spawn(center + direction * 6.01f + Vector3.zero));
            }
            Assert.AreEqual(DamageResult.Ignored, m.Shoot(1, speaker, HitZone.Part, 119));
            Assert.AreEqual(1, m.Sp(speaker).PartHealth);
            Assert.AreEqual(SpecialPhase.Active, m.Sp(speaker).Phase);
            Assert.IsTrue(near.Concat(far).All(slot => m.Z(slot).Mode != ZombieMode.Stagger));

            m.Shoot(1, speaker, HitZone.Part, 34);
            Assert.IsTrue(near.All(slot => m.Z(slot).Mode == ZombieMode.Stagger));
            Assert.IsTrue(far.All(slot => m.Z(slot).Mode != ZombieMode.Stagger));
            Assert.AreEqual(ZombieMode.Stagger, m.Z(speaker).Mode, "The one who carried it too.");
            Assert.AreEqual(350, m.Z(speaker).Health);
            Assert.AreEqual(SpecialPhase.Broken, m.Sp(speaker).Phase);
            Assert.IsTrue(m.Sp(speaker).Countered);
            Assert.AreEqual(1, m.S(1).Stats.SpeakersBroken);
            m.Ticks(1);
            Assert.AreEqual(1, m.Count(GameplayEventType.SpecialPartBroken), "One event for the whole crowd.");
            Assert.AreEqual(2, m.Count(GameplayEventType.SpecialPartHit));

            m.Seconds(2.9f);
            Assert.IsTrue(near.All(slot => m.Z(slot).Mode == ZombieMode.Stagger));
            m.Seconds(0.2f);
            Assert.IsTrue(near.All(slot => m.Z(slot).Mode != ZombieMode.Stagger));
        }

        [Test]
        public void WithoutTheSpeakerItFightsLikeTheOthers()
        {
            MatchFixture m = Team();
            int slot = m.Special(SpecialKind.Speaker, new Vector3(0f, 0f, 15f));
            m.Seconds(1f);
            m.Shoot(0, slot, HitZone.Part, 200);
            m.Sim.Context.Debug.Invulnerable = false;
            m.Seconds(12f);
            Assert.AreEqual(10, m.Log.First(e => e.Type == GameplayEventType.SurvivorDamaged).Amount);
            Assert.AreEqual(DamageResult.Killed, m.Shoot(0, slot, HitZone.Body, 350));
            m.Ticks(1);
            Assert.AreEqual(1, m.Last(GameplayEventType.SpecialKilled).Param2);
        }

        [Test]
        public void KillingTheBodyOnlyKillsIt()
        {
            MatchFixture m = Team();
            int speaker = m.Special(SpecialKind.Speaker, new Vector3(0f, 0f, 15f)), beside = m.Spawn(new Vector3(2f, 0f, 15f));
            m.Ticks(10);
            Assert.AreEqual(DamageResult.Killed, m.Shoot(0, speaker, HitZone.Body, 350));
            m.Ticks(1);
            Assert.AreNotEqual(ZombieMode.Stagger, m.Z(beside).Mode);
            Assert.AreEqual(0, m.Count(GameplayEventType.SpecialPartBroken));
            Assert.AreEqual(0, m.Last(GameplayEventType.SpecialKilled).Param2);
            m.Ticks(7);
            m.Shoot(0, beside, HitZone.Head, 60);
            Assert.AreEqual(ZombieMode.Stagger, m.Z(beside).Mode, "The aura died with it.");
        }

        /// <summary>Yaw 0 faces +z, so the box is on the side of -z.</summary>
        [TestCase(0f, -10f, 1.2f, HitZone.Part)]
        [TestCase(-10f, -3f, 1.2f, HitZone.Part)]
        [TestCase(0f, 10f, 1.2f, HitZone.Body)]
        [TestCase(0f, 10f, 1.7f, HitZone.Head)]
        public void TheBoxIsHitFromBehindAndFromTheSideButNotFromTheFront(float x, float z, float height, HitZone expected)
        {
            MatchFixture m = Team();
            int slot = m.Special(SpecialKind.Speaker, new Vector3(50f, 0f, 50f), 0f);
            Vector3 origin = new Vector3(50f + x, height, 50f + z), aim = new Vector3(50f, height, 50f + (expected == HitZone.Part ? -0.315f : 0f));
            Assert.AreEqual(slot, m.RealHorde.RaycastNearest(origin, (aim - origin).normalized, 60f, out HitZone zone, out float distance));
            Assert.AreEqual(expected, zone);
            Assert.Less(distance, Vector3.Distance(origin, aim) + 0.01f);
            Assert.AreEqual(expected == HitZone.Part, SpeakerBox.IsOpenTo(origin, m.Z(slot).Position, 0f, m.Config));
        }

        [Test]
        public void ABrokenBoxIsNoTargetAnyMore()
        {
            MatchFixture m = Team();
            int slot = m.Special(SpecialKind.Speaker, new Vector3(50f, 0f, 50f), 0f);
            Vector3 origin = new Vector3(50f, 1.265f, 40f);
            m.RealHorde.RaycastNearest(origin, Vector3.forward, 60f, out HitZone before, out _);
            m.Shoot(0, slot, HitZone.Part, 120);
            m.RealHorde.RaycastNearest(origin, Vector3.forward, 60f, out HitZone after, out _);
            Assert.AreEqual((HitZone.Part, HitZone.Body), (before, after));
        }

        /// <summary>A player on another machine aims at the box as it stood a moment ago.</summary>
        [Test]
        public void AShotIntoThePastFindsTheBoxWhereItWas()
        {
            MatchFixture m = Team();
            int slot = m.Special(SpecialKind.Speaker, new Vector3(0f, 0f, 15f), 90f);
            m.Seconds(1f);
            const int back = 12;
            int found = 0, tried = 0;
            var poses = new Queue<(Vector3 position, float yaw)>();
            for (int i = 0; i < 1200; i++)
            {
                m.Ticks(1);
                poses.Enqueue((m.Z(slot).Position, m.Z(slot).Yaw));
                if (poses.Count <= back) continue;
                (Vector3 position, float yaw) = poses.Dequeue();
                Vector3 eye = m.Sim.Context.Eye(1), box = SpeakerBox.AimPoint(position, yaw, m.Config.Specials);
                if (!SpeakerBox.IsOpenTo(eye, position, yaw, m.Config)) continue;
                tried++;
                if (m.RealHorde.RaycastPast(back, eye, (box - eye).normalized, 60f, null, 0, out HitZone zone, out _) == slot && zone == HitZone.Part) found++;
            }
            Assert.Greater(tried, 200);
            Assert.AreEqual(tried, found);
        }
    }
}
