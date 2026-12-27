using System.Linq;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;

namespace GameZombie.Tests
{
    /// <summary>RT-06 for Nón Bảo Hiểm.</summary>
    public class HelmetTests
    {
        private MatchFixture _m;
        private int _slot;

        [SetUp]
        public void SetUp()
        {
            _m = SpecialKit.Match(null, 0);
            _m.LookAt(0, Vector3.forward * 10f);
            _slot = _m.Special(SpecialKind.Helmet, new Vector3(0f, 0f, 10f));
            _m.Ticks(1);
        }

        [Test]
        public void ItIsAnOrdinarySlotWithItsOwnHealthAndSpeed()
        {
            Assert.AreEqual(1, _m.RealHorde.AliveCount);
            Assert.AreEqual(200, _m.Z(_slot).Health);
            Assert.AreEqual(4.4f, _m.RealHorde.Mind(_slot).ChaseSpeed);
            Assert.AreEqual(SpecialKind.Helmet, _m.Sp(_slot).Kind);
            Assert.AreEqual(SpecialPhase.Active, _m.Sp(_slot).Phase);
            Assert.AreEqual((byte)SpecialKind.Helmet, _m.Last(GameplayEventType.SpecialSpawned).Param);
        }

        [Test]
        public void HitsOnTheHelmetDoNothingButGiveTheShooterAway()
        {
            Assert.AreEqual(DamageResult.Ignored, _m.Shoot(0, _slot, HitZone.Head, 1000));
            Assert.AreEqual(200, _m.Z(_slot).Health);
            Assert.AreEqual(ZombieMode.Investigate, _m.Z(_slot).Mode);
            _m.Ticks(1);
            Assert.AreEqual(1, _m.Count(GameplayEventType.SpecialPartHit));
            Assert.AreEqual(0, _m.Count(GameplayEventType.ZombieHit));
            Assert.IsFalse(_m.Sp(_slot).Countered);
        }

        [Test]
        public void APushKnocksItOffAndThenOneShotInTheHeadIsEnough([Values(WeaponId.Rifle, WeaponId.Pistol)] WeaponId gun)
        {
            _m.Place(0, new Vector3(0f, 0f, 8.6f));
            _m.Push(0, _slot);
            Assert.AreEqual(SpecialPhase.Broken, _m.Sp(_slot).Phase);
            Assert.IsTrue(_m.Sp(_slot).Countered);
            Assert.AreEqual(1, _m.S(0).Stats.HelmetsKnocked);
            GameplayEvent fallen = _m.Last(GameplayEventType.SpecialPartBroken);
            Assert.AreEqual(0, fallen.ActorId);
            Assert.AreEqual(_slot, fallen.TargetId);
            Assert.Greater(fallen.Direction.z, 0.5f, "It flies the way it was pushed.");
            Assert.Greater(fallen.Direction.y, 0.3f);

            int damage = WeaponSystem.PelletDamage(_m.Config.Weapons[(int)gun], HitZone.Head, 10f, 1f);
            Assert.AreEqual(DamageResult.Killed, _m.Shoot(0, _slot, HitZone.Head, damage));
            _m.Ticks(1);
            Assert.AreEqual(1, _m.Last(GameplayEventType.SpecialKilled).Param2);
            Assert.AreEqual(1, _m.Count(GameplayEventType.ZombieKilled));
            Assert.AreEqual(-1, _m.Sim.Specials.IndexOf(_slot));
        }

        [Test]
        public void ASecondPushChangesNothing()
        {
            _m.Place(0, new Vector3(0f, 0f, 8.6f));
            _m.Push(0, _slot);
            _m.Seconds(1.1f);
            _m.Place(0, _m.Z(_slot).Position + Vector3.back * 1.4f);
            _m.Push(0, _slot);
            Assert.AreEqual(1, _m.S(0).Stats.HelmetsKnocked);
            Assert.AreEqual(1, _m.Count(GameplayEventType.SpecialPartBroken));
            Assert.AreEqual(2, _m.Count(GameplayEventType.Shoved));
        }

        [Test]
        public void PatienceKillsItToo()
        {
            for (int i = 0; i < 5; i++) Assert.AreEqual(DamageResult.Applied, _m.Shoot(0, _slot, HitZone.Body, 34));
            Assert.AreEqual(DamageResult.Killed, _m.Shoot(0, _slot, HitZone.Body, 34));
            _m.Ticks(1);
            Assert.AreEqual(0, _m.Last(GameplayEventType.SpecialKilled).Param2, "Not the way it is meant.");
        }

        [Test]
        public void RealBulletsHitTheHelmetAndTheBody()
        {
            Vector3 eye = new Vector3(0f, 1.65f, 0f);
            Assert.AreEqual(_slot, _m.RealHorde.RaycastNearest(eye, (new Vector3(0f, 1.64f, 10f) - eye).normalized, 80f, out HitZone zone, out _));
            Assert.AreEqual(HitZone.Head, zone);
            Assert.AreEqual(_slot, _m.RealHorde.RaycastNearest(eye, (new Vector3(0f, 1f, 10f) - eye).normalized, 80f, out zone, out _));
            Assert.AreEqual(HitZone.Body, zone);
        }

        [Test]
        public void ItHitsLikeAnyOther()
        {
            _m.Seconds(6f);
            GameplayEvent attack = _m.Log.First(e => e.Type == GameplayEventType.ZombieAttack);
            GameplayEvent hit = _m.Log.First(e => e.Type == GameplayEventType.SurvivorDamaged);
            Assert.AreEqual(10, hit.Amount);
            Assert.AreEqual(0.45f, SimTime.ToSeconds(hit.Tick - attack.Tick), 0.02f);
        }

        [Test]
        public void SpecialsGoForTheOneWithTheCard()
        {
            MatchFixture m = SpecialKit.Match(null, 0, 1);
            m.Place(0, new Vector3(0f, 0f, 0f));
            m.Place(1, new Vector3(12f, 0f, 0f));
            int slot = m.Special(SpecialKind.Helmet, new Vector3(0f, 0f, 8f));
            m.Seconds(1f);
            Assert.AreEqual(0, m.Z(slot).TargetSurvivorId, "The nearest one without a card.");
            m.Give(1, CardId.C12);
            m.Seconds(0.5f);
            Assert.AreEqual(1, m.Z(slot).TargetSurvivorId);
            m.Seconds(2f);
            Assert.AreEqual(1, m.Z(slot).TargetSurvivorId, "It stays with that one.");
        }
    }
}
