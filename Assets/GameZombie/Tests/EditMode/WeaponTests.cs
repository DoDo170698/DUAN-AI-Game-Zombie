using System.Linq;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;

namespace GameZombie.Tests
{
    public class WeaponTests
    {
        private MatchFixture _m;
        [SetUp] public void SetUp() => _m = new MatchFixture();

        private void UseExactAim(WeaponId id)
        {
            WeaponConfig w = _m.Config.Weapons[(int)id];
            w.spreadStand = w.spreadMove = w.spreadAds = w.spreadAir = w.spreadBloomPerShot = 0f;
            w.recoilPitch = w.recoilYawRange = 0f;
        }

        private void AimAt(int id, Vector3 point)
        {
            Vector3 angles = Quaternion.LookRotation(point - SurvivorGeometry.EyePosition(_m.S(id), _m.Config.Survivor)).eulerAngles;
            _m.Brains[id].Command.Yaw = angles.y;
            _m.Brains[id].Command.Pitch = Mathf.DeltaAngle(0f, angles.x);
        }

        [Test]
        public void AC06_EmptyMagazineDoesNotFireAndReloads()
        {
            _m.Sim.Context.Survivors[0].Primary.Magazine = 0;
            _m.Hold(0, CommandButtons.Fire);
            _m.Seconds(1f);
            Assert.AreEqual(0, _m.Count(GameplayEventType.ShotFired));
            Assert.AreEqual(1, _m.Count(GameplayEventType.DryFire));
            Assert.AreEqual(1, _m.Rejections(RejectReason.NoAmmo));
            Assert.IsTrue(_m.S(0).Reloading);
            _m.Release(0);
            _m.Seconds(1.3f);
            Assert.AreEqual(30, _m.S(0).Primary.Magazine);
            Assert.AreEqual(150, _m.S(0).Primary.Reserve);
        }

        [Test]
        public void NoReserveMeansNoReload()
        {
            _m.Sim.Context.Survivors[0].Primary.Magazine = 0;
            _m.Sim.Context.Survivors[0].Primary.Reserve = 0;
            _m.Hold(0, CommandButtons.Fire);
            _m.Seconds(3f);
            Assert.IsFalse(_m.S(0).Reloading);
            Assert.AreEqual(1, _m.Count(GameplayEventType.DryFire));
        }

        [Test]
        public void SwitchingCancelsReloadWithoutLosingAmmo()
        {
            _m.Sim.Context.Survivors[0].Primary.Magazine = 10;
            _m.Hold(0, CommandButtons.Reload);
            _m.Seconds(1f);
            _m.Brains[0].Command.SelectWeapon = WeaponSlot.Pistol;
            _m.Seconds(3f);
            Assert.AreEqual(WeaponSlot.Pistol, _m.S(0).Active);
            Assert.AreEqual(10, _m.S(0).Primary.Magazine);
            Assert.AreEqual(180, _m.S(0).Primary.Reserve);
        }

        [Test]
        public void PistolReserveIsUnlimited()
        {
            _m.Brains[0].Command.SelectWeapon = WeaponSlot.Pistol;
            _m.Seconds(1f);
            _m.Sim.Context.Survivors[0].Pistol.Magazine = 0;
            _m.Hold(0, CommandButtons.Reload);
            _m.Seconds(1.6f);
            Assert.AreEqual(15, _m.S(0).Pistol.Magazine);
            Assert.AreEqual(-1, _m.S(0).Pistol.Reserve);
        }

        [Test]
        public void ShotgunLoadsShellByShellAndFiringInterrupts()
        {
            _m = new MatchFixture(new MatchSetup { HumanPrimary = WeaponId.Shotgun });
            _m.Sim.Context.Survivors[0].Primary.Magazine = 0;
            _m.Hold(0, CommandButtons.Reload);
            _m.Seconds(0.8f);
            Assert.AreEqual(0, _m.S(0).Primary.Magazine);
            _m.Seconds(0.1f);
            Assert.AreEqual(1, _m.S(0).Primary.Magazine);
            _m.Seconds(0.45f);
            Assert.AreEqual(2, _m.S(0).Primary.Magazine);
            _m.Hold(0, CommandButtons.Fire);
            _m.Ticks(1);
            Assert.AreEqual(1, _m.S(0).Primary.Magazine);
            Assert.IsFalse(_m.S(0).Reloading);
            Assert.AreEqual(9, _m.Count(GameplayEventType.BulletImpact));
            _m.Seconds(2f);
            Assert.AreEqual(1, _m.Count(GameplayEventType.ShotFired), "Semi-automatic: one shot per press.");
        }

        [Test]
        public void EarlyPressIsBuffered()
        {
            _m.Brains[0].Command.SelectWeapon = WeaponSlot.Pistol;
            _m.Seconds(1f);
            _m.Hold(0, CommandButtons.Fire);
            _m.Ticks(1);
            _m.Release(0);
            _m.Ticks(6);
            _m.Hold(0, CommandButtons.Fire);
            _m.Ticks(1);
            _m.Release(0);
            Assert.AreEqual(1, _m.Count(GameplayEventType.ShotFired));
            _m.Ticks(6);
            Assert.AreEqual(2, _m.Count(GameplayEventType.ShotFired));
        }

        [TestCase(WeaponId.Pistol, HitZone.Body, false, 4, 36)]
        [TestCase(WeaponId.Pistol, HitZone.Head, false, 1, 0)]
        [TestCase(WeaponId.Pistol, HitZone.Body, true, 7, 72)]
        [TestCase(WeaponId.Pistol, HitZone.Head, true, 2, 12)]
        [TestCase(WeaponId.Rifle, HitZone.Body, false, 3, 12)]
        [TestCase(WeaponId.Rifle, HitZone.Head, false, 1, 0)]
        [TestCase(WeaponId.Rifle, HitZone.Body, true, 5, 24)]
        [TestCase(WeaponId.Rifle, HitZone.Head, true, 2, 6)]
        [TestCase(WeaponId.Shotgun, HitZone.Body, false, 1, 0)]
        [TestCase(WeaponId.Shotgun, HitZone.Body, true, 3, 96)]
        public void TimeToKillMatchesDesign(WeaponId weapon, HitZone zone, bool far, int shots, int ticks)
        {
            _m = new MatchFixture(new MatchSetup { HumanPrimary = weapon }, realHorde: true);
            UseExactAim(weapon);
            if (weapon == WeaponId.Pistol) _m.Brains[0].Command.SelectWeapon = WeaponSlot.Pistol;
            _m.Seconds(1f);
            float distance = far ? _m.Config.Weapons[(int)weapon].falloffEnd + 1f : 5f;
            Vector3 feet = _m.S(0).Position + Vector3.back * distance;
            _m.Spawn(feet, chaseSpeed: 0f);
            AimAt(0, feet + Vector3.up * (zone == HitZone.Head ? 1.64f : 1f));

            // Alternating press and release fires a semi-automatic weapon as fast as it can.
            for (int i = 0; i < 300 && _m.Count(GameplayEventType.ZombieKilled) == 0; i++)
            {
                bool auto = weapon == WeaponId.Rifle;
                _m.Hold(0, auto || i % 2 == 0 ? CommandButtons.Fire : CommandButtons.None);
                _m.Ticks(1);
            }
            Assert.AreEqual(shots, _m.Count(GameplayEventType.ShotFired));
            uint first = _m.Log.First(e => e.Type == GameplayEventType.ShotFired).Tick;
            Assert.AreEqual(ticks, (int)(_m.Last(GameplayEventType.ZombieKilled).Tick - first));
            Assert.AreEqual((byte)zone, _m.Last(GameplayEventType.ZombieKilled).Param);
            Assert.AreEqual(1, _m.S(0).Stats.Kills);
            Assert.AreEqual(zone == HitZone.Head ? 1 : 0, _m.S(0).Stats.Headshots);
            Assert.AreEqual(1, _m.Sim.Match.ZombiesKilled);
        }

        [Test]
        public void RiflePiercesOneZombieAndStopsAtWalls()
        {
            UseExactAim(WeaponId.Rifle);
            Vector3 origin = _m.S(0).Position;
            int[] slots = { 5, 6, 7 };
            for (int i = 0; i < slots.Length; i++) slots[i] = _m.Horde.Add(origin + Vector3.back * (5f + i));
            _m.Brains[0].Command.Yaw = 180f;
            _m.Brains[0].Command.Pitch = 3f;
            _m.Hold(0, CommandButtons.Fire);
            _m.Ticks(1);
            Assert.AreEqual(66, _m.Horde.Get(slots[0]).Health);
            Assert.AreEqual(83, _m.Horde.Get(slots[1]).Health);
            Assert.AreEqual(100, _m.Horde.Get(slots[2]).Health);

            _m.World.Walls.Add(new Bounds(origin + new Vector3(0f, 2f, -3f), new Vector3(4f, 4f, 0.3f)));
            _m.Seconds(0.5f);
            Assert.AreEqual(66, _m.Horde.Get(slots[0]).Health);
        }

        [Test]
        public void BulletsPassThroughTeammatesUnharmed()
        {
            UseExactAim(WeaponId.Rifle);
            Vector3 origin = _m.S(0).Position;
            _m.Place(1, origin + Vector3.back * 2f);
            int slot = _m.Horde.Add(origin + Vector3.back * 6f);
            AimAt(0, origin + Vector3.back * 6f + Vector3.up);
            _m.Hold(0, CommandButtons.Fire);
            _m.Ticks(1);
            Assert.AreEqual(100, _m.S(1).Health);
            Assert.AreEqual(66, _m.Horde.Get(slot).Health);
            Assert.AreEqual(DamageResult.Ignored, _m.Sim.Damage.DamageSurvivor(1,
                new DamageInfo { Source = DamageSource.Survivor, SourceId = 0, Amount = 50 }));
        }

        [Test]
        public void SpreadIsSeededAndStaysInsideTheCone()
        {
            Vector3[] Shoot(ulong seed)
            {
                var match = new MatchFixture(new MatchSetup { Seed = seed, HumanPrimary = WeaponId.Shotgun });
                match.World.Walls.Add(new Bounds(new Vector3(0f, 0f, 12f), new Vector3(50f, 50f, 1f)));
                match.Hold(0, CommandButtons.Fire);
                match.Ticks(1);
                Vector3 eye = match.Last(GameplayEventType.ShotFired).Position;
                Vector3[] ends = match.Log.Where(e => e.Type == GameplayEventType.BulletImpact).Select(e => e.Position).ToArray();
                foreach (Vector3 end in ends) Assert.LessOrEqual(Vector3.Angle(Vector3.forward, end - eye), 3.25f);
                return ends;
            }
            CollectionAssert.AreEqual(Shoot(5), Shoot(5));
            CollectionAssert.AreNotEqual(Shoot(5), Shoot(6));
        }

        [TestCase(WeaponId.Pistol, 9, 5f, 6, 1.2f, 1.43f, 1f)]
        [TestCase(WeaponId.Rifle, 11, 6f, 9, 1.5f, 1.2f, 0.75f)]
        [TestCase(WeaponId.Shotgun, 4, 7f, 3, 1.2f, 1.56f, 1.5f)]
        public void SustainedFireBuildsUpAsDesigned(WeaponId weapon, int recoilShot, float recoilMax, int bloomShot, float bloomMax,
            float recoilRecovery, float bloomRecovery)
        {
            _m = new MatchFixture(new MatchSetup { HumanPrimary = weapon });
            _m.Config.Weapons[(int)weapon].recoilYawRange = 0f;
            if (weapon == WeaponId.Pistol) _m.Brains[0].Command.SelectWeapon = WeaponSlot.Pistol;
            _m.Seconds(1f);
            SurvivorRuntime rt = _m.Sim.Context.Runtime[0];
            int firstRecoilMax = 0, firstBloomMax = 0;
            for (int i = 0; i < 600 && (firstRecoilMax == 0 || firstBloomMax == 0); i++)
            {
                _m.Hold(0, weapon == WeaponId.Rifle || i % 2 == 0 ? CommandButtons.Fire : CommandButtons.None);
                _m.Ticks(1);
                int shots = _m.Count(GameplayEventType.ShotFired);
                if (firstRecoilMax == 0 && _m.S(0).RecoilPitch <= -recoilMax + 0.001f) firstRecoilMax = shots;
                if (firstBloomMax == 0 && rt.Bloom >= bloomMax - 0.001f) firstBloomMax = shots;
            }
            Assert.AreEqual(recoilShot, firstRecoilMax);
            Assert.AreEqual(bloomShot, firstBloomMax);

            _m.Sim.Context.Survivors[0].RecoilPitch = -recoilMax;
            rt.Bloom = bloomMax;
            _m.Hold(0, CommandButtons.None);
            _m.Seconds(Mathf.Min(recoilRecovery, bloomRecovery) - 0.1f);
            Assert.Less(_m.S(0).RecoilPitch, 0f);
            Assert.Greater(rt.Bloom, 0f);
            _m.Seconds(Mathf.Abs(recoilRecovery - bloomRecovery) + 0.2f);
            Assert.AreEqual(0f, _m.S(0).RecoilPitch, 0.001f);
            Assert.AreEqual(0f, rt.Bloom, 0.001f);
        }

        [Test]
        public void ShovePushesNearestInFrontWithoutDamageOrStoppingReload()
        {
            Vector3 origin = _m.S(0).Position;
            int behind = _m.Horde.Add(origin + Vector3.back);
            int farthest = _m.Horde.Add(origin + Vector3.forward * 1.7f);
            var near = new int[4];
            for (int i = 0; i < 4; i++) near[i] = _m.Horde.Add(origin + Vector3.forward * (0.8f + 0.1f * i));
            _m.Sim.Context.Survivors[0].Primary.Magazine = 5;
            _m.Hold(0, CommandButtons.Reload);
            _m.Ticks(2);
            _m.Hold(0, CommandButtons.Shove);
            _m.Ticks(1);
            foreach (int slot in near)
            {
                Assert.AreEqual(1, _m.Horde.ShoveCount[slot]);
                Assert.AreEqual(100, _m.Horde.Get(slot).Health);
            }
            Assert.AreEqual(0, _m.Horde.ShoveCount[behind]);
            Assert.AreEqual(0, _m.Horde.ShoveCount[farthest]);
            Assert.IsTrue(_m.S(0).Reloading);

            _m.Release(0);
            _m.Hold(0, CommandButtons.Shove);
            _m.Ticks(1);
            Assert.AreEqual(1, _m.Count(GameplayEventType.Shoved), "Still cooling down.");
            _m.Release(0);
            _m.Seconds(1f);
            _m.Hold(0, CommandButtons.Shove);
            _m.Ticks(1);
            Assert.AreEqual(2, _m.Count(GameplayEventType.Shoved));
        }

        [Test]
        public void ShoveCancelsHeldActionUntilButtonIsReleased()
        {
            _m.Hit(0, 50);
            _m.Hold(0, CommandButtons.UseMedkit);
            _m.Seconds(1f);
            _m.Hold(0, CommandButtons.UseMedkit | CommandButtons.Shove);
            _m.Seconds(4f);
            Assert.AreEqual(50, _m.S(0).Health);
            Assert.AreEqual(1, _m.S(0).Medkits);
            _m.Release(0);
            _m.Hold(0, CommandButtons.UseMedkit);
            _m.Seconds(3.1f);
            Assert.AreEqual(100, _m.S(0).Health);
        }

        [Test]
        public void RayFindsHeadBodyAndMisses()
        {
            bool Cast(Vector3 origin, Vector3 dir, out HitZone zone, out float dist) =>
                HitMath.RayZombie(origin, dir.normalized, 50f, Vector3.zero, 1.8f, 0.3f, 0.16f, out zone, out dist);

            Assert.IsTrue(Cast(new Vector3(0f, 1.64f, -5f), Vector3.forward, out HitZone zone, out float dist));
            Assert.AreEqual(HitZone.Head, zone);
            Assert.AreEqual(4.84f, dist, 0.001f);
            Assert.IsTrue(Cast(new Vector3(0f, 1f, -5f), Vector3.forward, out zone, out dist));
            Assert.AreEqual(HitZone.Body, zone);
            Assert.AreEqual(4.7f, dist, 0.001f);
            Assert.IsTrue(Cast(new Vector3(0f, 5f, 0f), Vector3.down, out zone, out _));
            Assert.AreEqual(HitZone.Head, zone);
            Assert.IsFalse(Cast(new Vector3(0.31f, 1f, -5f), Vector3.forward, out _, out _));
            Assert.IsFalse(Cast(new Vector3(0f, 1.85f, -5f), Vector3.forward, out _, out _));
            Assert.IsFalse(Cast(new Vector3(0f, 1f, -5f), Vector3.back, out _, out _));
        }
    }
}
