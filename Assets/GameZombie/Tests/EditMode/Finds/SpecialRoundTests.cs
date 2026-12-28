using System;
using System.Linq;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;

namespace GameZombie.Tests
{
    /// <summary>Rounds from a tin and the silencer: what a shot does with them, and when they are used up.</summary>
    public class SpecialRoundTests
    {
        private MatchFixture _m;

        /// <summary>Somebody alone at the origin with a gun that hits where he looks.</summary>
        private void Arm(WeaponId gun, RoundKind rounds = RoundKind.Plain, int left = 0, Action<MatchFixture> change = null)
        {
            _m = FindKit.Match(change, 0);
            _m.Steady();
            _m.Place(0, Vector3.zero);
            ref WeaponState held = ref _m.Equip(0, gun);
            (held.Rounds, held.RoundsLeft) = (rounds, left);
        }

        private WeaponState Held => _m.S(0).Held;
        private int Health(int slot) => _m.Z(slot).Mode == ZombieMode.Inactive ? 0 : _m.Z(slot).Health;
        /// <summary>Stands there, whatever happens.</summary>
        private int Target(float x, float z) => _m.Spawn(new Vector3(x, 0f, z), 0f, 180f);

        // How long they last ----------------------------------------------------------------------------------------------

        [Test]
        public void EveryShotUsesOneAndAfterTheLastTheGunIsPlainAgain()
        {
            Arm(WeaponId.Rifle, RoundKind.Fire, 3);
            _m.AimAt(0, new Vector3(0f, 1.6f, 30f));
            for (int shot = 1; shot <= 5; shot++)
            {
                _m.PullTrigger(0);
                Assert.AreEqual((30 - shot, Mathf.Max(0, 3 - shot), shot < 3 ? RoundKind.Fire : RoundKind.Plain), (Held.Magazine, Held.RoundsLeft, Held.Rounds), "Shot " + shot);
            }
            CollectionAssert.AreEqual(new[] { RoundKind.Fire, RoundKind.Fire, RoundKind.Fire, RoundKind.Plain, RoundKind.Plain },
                _m.Log.Where(e => e.Type == GameplayEventType.ShotFired).Select(e => e.Rounds), "Everybody sees what was shot.");
        }

        [Test]
        public void AShotgunUsesOneForAllItsPellets()
        {
            Arm(WeaponId.Shotgun, RoundKind.Pierce, 2);
            _m.PullTrigger(0);
            Assert.AreEqual((1, 9), (Held.RoundsLeft, _m.Count(GameplayEventType.BulletImpact)));
        }

        [Test]
        public void ReloadingAndChangingGunsKeepsThem()
        {
            Arm(WeaponId.Rifle, RoundKind.Blast, 25);
            _m.Sim.Context.Survivors[0].Primary.Magazine = 4;
            _m.Hold(0, CommandButtons.Reload);
            _m.Seconds(3f);
            Assert.AreEqual((30, RoundKind.Blast, 25), (Held.Magazine, Held.Rounds, Held.RoundsLeft));
            _m.Brains[0].Command.SelectWeapon = WeaponSlot.Pistol;
            _m.Seconds(1f);
            Assert.AreEqual((WeaponId.Pistol, RoundKind.Plain), (Held.Id, Held.Rounds));
            _m.Brains[0].Command.SelectWeapon = WeaponSlot.Primary;
            _m.Seconds(1f);
            Assert.AreEqual((WeaponId.Rifle, RoundKind.Blast, 25), (Held.Id, Held.Rounds, Held.RoundsLeft));
        }

        // Fire ------------------------------------------------------------------------------------------------------------

        [Test]
        public void ABurningRoundSetsTheOneItHitsOnFireUntilHeFalls()
        {
            Arm(WeaponId.Rifle, RoundKind.Fire, 1);
            int hit = Target(0f, 6f), beside = Target(1.5f, 6f);
            _m.AimAt(0, new Vector3(0f, 1f, 6f));
            _m.PullTrigger(0);
            Assert.AreEqual(66, Health(hit));
            GameplayEvent told = _m.Last(GameplayEventType.ZombieBurning);
            Assert.AreEqual((0, hit, _m.Config.Gear.burnSeconds), (told.ActorId, told.TargetId, told.Value));
            _m.Seconds(1.1f);
            Assert.AreEqual(26, Health(hit), "Twenty in every half second.");
            _m.Seconds(1f);
            Assert.AreEqual((0, 100), (Health(hit), Health(beside)));
            Assert.AreEqual((1, 1), (_m.S(0).Stats.Kills, _m.Count(GameplayEventType.ZombieHit)), "His kill, and only the bullet itself was a hit.");
        }

        [Test]
        public void TheFireGoesOutByItself()
        {
            Arm(WeaponId.Rifle, RoundKind.Fire, 1, m => m.Config.Gear.burnDamagePerSecond = 10);
            int hit = Target(0f, 6f);
            _m.AimAt(0, new Vector3(0f, 1f, 6f));
            _m.PullTrigger(0);
            _m.Seconds(_m.Config.Gear.burnSeconds + 0.1f);
            int after = Health(hit);
            Assert.AreEqual(66 - 40, after, "Four seconds at ten.");
            _m.Seconds(3f);
            Assert.AreEqual(after, Health(hit));
        }

        // Charges ---------------------------------------------------------------------------------------------------------

        [Test]
        public void ARoundWithAChargeAlsoHurtsTheOnesBesideTheTarget()
        {
            Arm(WeaponId.Rifle, RoundKind.Blast, 1, m => m.Config.Gear.blastRoundDamage = 40);
            int hit = Target(0f, 6f), beside = Target(1f, 6f), away = Target(3f, 6f);
            _m.AimAt(0, new Vector3(0f, 1f, 6f));
            _m.PullTrigger(0);
            Assert.That(Health(hit), Is.InRange(100 - 34 - 40, 100 - 34 - 20), "Bullet and charge.");
            Assert.That(Health(beside), Is.InRange(100 - 40, 100 - 14), "The charge alone, and less of it.");
            Assert.AreEqual(100, Health(away));
            Assert.AreEqual(0, _m.Count(GameplayEventType.Exploded), "It is told by the impact.");
            _m.PullTrigger(0);
            Assert.AreEqual(100, Health(away));
        }

        [Test]
        public void ItBurstsOnAWallToo()
        {
            Arm(WeaponId.Rifle, RoundKind.Blast, 1, m => m.World.Walls.Add(new Bounds(new Vector3(0f, 2f, 8.5f), new Vector3(20f, 4f, 1f))));
            int beside = Target(1.2f, 7.4f), beyond = Target(0f, 10f);
            _m.AimAt(0, new Vector3(0f, 1f, 8f));
            _m.PullTrigger(0);
            Assert.Less(Health(beside), 100);
            Assert.AreEqual(100, Health(beyond));
        }

        [Test]
        public void AShotOfPelletsHasOneCharge()
        {
            int Lost(RoundKind rounds, int left)
            {
                Arm(WeaponId.Shotgun, rounds, left, m =>
                {
                    m.Config.Weapons[(int)WeaponId.Shotgun].damage = 1;
                    m.Config.Gear.blastRoundDamage = 30;
                });
                int hit = Target(0f, 5f);
                _m.AimAt(0, new Vector3(0f, 1f, 5f));
                _m.PullTrigger(0);
                return 100 - Health(hit);
            }
            int plain = Lost(RoundKind.Plain, 0);
            Assert.AreEqual(9, plain, "Nine pellets of one point.");
            Assert.That(Lost(RoundKind.Blast, 1) - plain, Is.InRange(1, 30));
        }

        // Steel -----------------------------------------------------------------------------------------------------------

        [TestCase(RoundKind.Plain, 0, new[] { 34, 17, 0, 0, 0, 0, 0 })]
        [TestCase(RoundKind.Pierce, 1, new[] { 43, 43, 43, 43, 43, 0, 0 })]
        public void APiercingRoundGoesThroughThreeMoreAndLosesNothingOnTheWay(RoundKind rounds, int left, int[] lost)
        {
            Arm(WeaponId.Rifle, rounds, left);
            int[] row = Enumerable.Range(0, lost.Length).Select(i => Target(0f, 5f + i)).ToArray();
            _m.AimAt(0, new Vector3(0f, 1.2f, 12f));
            _m.PullTrigger(0);
            CollectionAssert.AreEqual(lost, row.Select(slot => 100 - Health(slot)));
        }

        [Test]
        public void AHelmetDoesNotStopIt()
        {
            foreach ((RoundKind rounds, bool dies) in new[] { (RoundKind.Plain, false), (RoundKind.Pierce, true) })
            {
                Arm(WeaponId.Sniper, rounds, rounds == RoundKind.Plain ? 0 : 1);
                int helmet = _m.Special(SpecialKind.Helmet, new Vector3(0f, 0f, 8f));
                int before = Health(helmet);
                _m.AimAt(0, _m.Z(helmet).Position + Vector3.up * 1.64f);
                _m.PullTrigger(0);
                Assert.AreEqual((dies ? 0 : before, dies ? 0 : 1), (Health(helmet), _m.Count(GameplayEventType.SpecialPartHit)), rounds.ToString());
            }
        }

        // The silencer ----------------------------------------------------------------------------------------------------

        [Test]
        public void ASilencerTakesMostOfTheNoiseAndEverybodyIsToldOfIt()
        {
            foreach (WeaponConfig gun in new MatchConfig().Weapons.Where(g => !g.IsMelee && g.id != WeaponId.Crossbow && g.blastRadius <= 0f))
            {
                float Radius(bool silenced)
                {
                    Arm(gun.id);
                    (gun.id.IsSidearm() ? ref _m.Sim.Context.Survivors[0].Pistol : ref _m.Sim.Context.Survivors[0].Primary).Silenced = silenced;
                    _m.PullTrigger(0);
                    Assert.AreEqual((silenced, RoundKind.Plain), (_m.Last(GameplayEventType.ShotFired).Silenced, _m.Last(GameplayEventType.ShotFired).Rounds));
                    return _m.S(0).Stats.NoiseMade;
                }
                Assert.AreEqual(gun.noiseRadius, Radius(false), 1f, gun.id.ToString());
                Assert.AreEqual(gun.noiseRadius * 0.3f, Radius(true), 1f, gun.id.ToString());
            }
        }

        [Test]
        public void ASleeperTwentyMetresAwayHearsOnlyTheShotWithoutIt()
        {
            foreach (bool silenced in new[] { false, true })
            {
                Arm(WeaponId.Rifle);
                _m.Sim.Context.Survivors[0].Primary.Silenced = silenced;
                // Its back is turned to him.
                int sleeper = _m.Spawn(new Vector3(0f, 0f, -20f), 0f, 180f, SpawnKind.Initial);
                // Nobody hears anything in the tick he appears in.
                _m.Ticks(5);
                _m.PullTrigger(0);
                _m.Seconds(0.5f);
                Assert.AreEqual(!silenced, _m.RealHorde.Mind(sleeper).Alerted, silenced ? "with" : "without");
            }
        }

        [Test]
        public void SpecialRoundsAndTheSilencerAreToldTogether()
        {
            foreach (RoundKind rounds in new[] { RoundKind.Fire, RoundKind.Blast, RoundKind.Pierce })
            {
                Arm(WeaponId.Smg, rounds, 1);
                _m.Sim.Context.Survivors[0].Primary.Silenced = true;
                Target(0f, 6f);
                _m.AimAt(0, new Vector3(0f, 1f, 6f));
                _m.PullTrigger(0);
                foreach (GameplayEventType type in new[] { GameplayEventType.ShotFired, GameplayEventType.BulletImpact })
                    Assert.AreEqual((rounds, true), (_m.Last(type).Rounds, _m.Last(type).Silenced), type.ToString());
            }
        }
    }
}
