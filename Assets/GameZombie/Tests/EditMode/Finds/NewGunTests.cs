using System;
using System.Linq;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;

namespace GameZombie.Tests
{
    /// <summary>What sets the found guns apart from the four that were there before.</summary>
    public class NewGunTests
    {
        private MatchFixture _m;

        private void Arm(WeaponId gun, Action<MatchFixture> change = null)
        {
            _m = FindKit.Match(change, 0);
            _m.Steady();
            _m.Place(0, Vector3.zero);
            _m.Equip(0, gun);
        }

        private int Target(float x, float z, float speed = 0f) => _m.Spawn(new Vector3(x, 0f, z), speed, 180f);
        private int Lost(int slot) => _m.Z(slot).Mode == ZombieMode.Inactive ? 100 : 100 - _m.Z(slot).Health;

        // The launcher ----------------------------------------------------------------------------------------------------

        [Test]
        public void AShellBurstsAtTheFirstOneInItsWayAndTakesHisNeighboursAlong()
        {
            Arm(WeaponId.Launcher);
            int first = Target(0f, 15f), beside = Target(3f, 15f), behind = Target(0f, 17f), away = Target(0f, 21f);
            _m.AimAt(0, new Vector3(0f, 1.2f, 15f));
            _m.Hold(0, CommandButtons.Fire);
            _m.Ticks(1);
            Assert.AreEqual((0, 0), (Lost(first), _m.Count(GameplayEventType.Exploded)), "It needs a moment to get there.");
            _m.Release(0);
            _m.Seconds(0.5f);
            CollectionAssert.AreEqual(new[] { 100, 100, 100, 0 }, new[] { first, beside, behind, away }.Select(Lost));
            GameplayEvent bang = _m.Last(GameplayEventType.Exploded), shot = _m.Last(GameplayEventType.ShotFired);
            Assert.AreEqual((0, (byte)GearKind.None, 4.6f, 3), (bang.ActorId, bang.Param, bang.Value, bang.Amount));
            Assert.AreEqual(15f, bang.Position.z, 1f);
            Assert.That((bang.Tick - shot.Tick) * SimTime.TickSeconds, Is.EqualTo(bang.Position.z / _m.Config.Gear.shellSpeed).Within(2f * SimTime.TickSeconds));
            Assert.AreEqual((1, 1, 3), (_m.S(0).Stats.ShotsFired, _m.S(0).Stats.ShotsHit, _m.S(0).Stats.Kills), "One shot, whatever it does.");
        }

        [Test]
        public void AShellBurstsBeforeAWallAndNotBehindIt()
        {
            Arm(WeaponId.Launcher, m => m.World.Walls.Add(new Bounds(new Vector3(0f, 2f, 12.5f), new Vector3(20f, 4f, 1f))));
            int before = Target(2f, 11f), behind = Target(0f, 14f);
            _m.AimAt(0, new Vector3(0f, 1f, 12f));
            _m.PullTrigger(0);
            Assert.AreEqual((100, 0), (Lost(before), Lost(behind)));
        }

        [Test]
        public void NobodyIsHurtByHisOwnShell()
        {
            Arm(WeaponId.Launcher);
            _m.AimAt(0, new Vector3(0f, 0f, 1f));
            _m.PullTrigger(0);
            Assert.AreEqual((1, 100), (_m.Count(GameplayEventType.Exploded), _m.S(0).Health));
        }

        // Long and short --------------------------------------------------------------------------------------------------

        [Test]
        public void TheRifleWithTheScopeKillsAWholeRow()
        {
            Arm(WeaponId.Sniper);
            int[] row = Enumerable.Range(0, 6).Select(i => Target(0f, 20f + i)).ToArray();
            _m.AimAt(0, new Vector3(0f, 1.2f, 30f));
            _m.PullTrigger(0);
            int[] lost = row.Select(Lost).ToArray();
            CollectionAssert.AreEqual(new[] { 100, 100, 100, 100 }, lost.Take(4));
            Assert.AreEqual(0, lost[5], "Five bodies are enough for it.");
        }

        [Test]
        public void OnlyOneGunHasAScope() =>
            CollectionAssert.AreEqual(new[] { WeaponId.Sniper }, new MatchConfig().Weapons.Where(w => w.scopeFieldOfView > 0f).Select(w => w.id));

        [TestCase(WeaponId.Sawed, 3f, 12)]
        [TestCase(WeaponId.Shotgun, 3f, 9)]
        public void OneTriggerSendsAllItsPellets(WeaponId gun, float distance, int pellets)
        {
            Arm(gun);
            int close = Target(0f, distance);
            _m.AimAt(0, new Vector3(0f, 1f, distance));
            _m.PullTrigger(0);
            Assert.AreEqual((100, pellets), (Lost(close), _m.Count(GameplayEventType.BulletImpact)));
        }

        [Test]
        public void TheSawnOffBeatsTheLongOneOnlyAtArmsLength()
        {
            var config = new MatchConfig();
            int Damage(WeaponId gun, float distance) =>
                WeaponSystem.PelletDamage(config.Weapons[(int)gun], HitZone.Body, distance, 1f) * config.Weapons[(int)gun].pelletsPerShot;
            Assert.Greater(Damage(WeaponId.Sawed, 3f), Damage(WeaponId.Shotgun, 3f));
            Assert.Less(Damage(WeaponId.Sawed, 10f), Damage(WeaponId.Shotgun, 10f));
        }

        // Quiet ones ------------------------------------------------------------------------------------------------------

        [Test]
        public void ASleeperTenMetresAwayDoesNotHearAnArrow([Values(WeaponId.Crossbow, WeaponId.Pistol)] WeaponId gun)
        {
            Arm(gun);
            int sleeper = _m.Spawn(new Vector3(0f, 0f, -10f), 0f, 180f, SpawnKind.Initial);
            _m.Ticks(5);
            _m.PullTrigger(0);
            Assert.AreEqual(gun != WeaponId.Crossbow, _m.RealHorde.Mind(sleeper).Alerted);
        }

        [Test]
        public void AnAxeKillsWithOneBlowButNeverMoreThanTwo()
        {
            Arm(WeaponId.Axe);
            int[] close = { Target(-0.5f, 1.3f), Target(0f, 1.3f), Target(0.5f, 1.3f) };
            _m.PullTrigger(0);
            Assert.AreEqual((2, 1), (close.Count(slot => Lost(slot) == 100), close.Count(slot => Lost(slot) == 0)));
        }

        // On his feet -----------------------------------------------------------------------------------------------------

        [TestCase(WeaponId.Rifle, 1f)]
        [TestCase(WeaponId.Lmg, 0.88f)]
        [TestCase(WeaponId.Sniper, 0.95f)]
        [TestCase(WeaponId.Launcher, 0.95f)]
        [TestCase(WeaponId.Sawed, 1.04f)]
        public void AHeavyGunIsFeltWhileItIsInTheHands(WeaponId gun, float share)
        {
            Arm(gun);
            float Walked(WeaponSlot slot)
            {
                _m.Brains[0].Command.SelectWeapon = slot;
                _m.Brains[0].Command.Move = Vector2.up;
                _m.Seconds(1.5f);
                float before = _m.S(0).Position.z;
                _m.Seconds(1f);
                return _m.S(0).Position.z - before;
            }
            float usual = Walked(WeaponSlot.Pistol);
            Assert.AreEqual(share, Walked(WeaponSlot.Primary) / usual, 0.01f);
        }
    }
}
