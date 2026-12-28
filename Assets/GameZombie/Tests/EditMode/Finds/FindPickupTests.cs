using System;
using System.Collections.Generic;
using System.Linq;
using GameZombie.Sim;
using NUnit.Framework;

namespace GameZombie.Tests
{
    /// <summary>What happens to the one who takes a gun or a piece of gear, and what stays behind.</summary>
    public class FindPickupTests
    {
        private MatchFixture _m;

        [SetUp] public void SetUp() => _m = FindKit.Match(null, 0, 1);

        private ref SurvivorState Me => ref _m.Sim.Context.Survivors[0];
        private PickupState There(int pickup) => _m.Sim.Pickup(pickup);

        // Guns ------------------------------------------------------------------------------------------------------------

        [Test]
        public void ARevolverTakesThePlaceOfThePistolAndNotOfTheBigGun()
        {
            (Me.Primary.Magazine, Me.Pistol.Magazine) = (11, 4);
            WeaponState rifle = Me.Primary;
            int place = _m.Lay(0, WeaponId.Revolver);
            _m.Take(0, place);
            Assert.AreEqual((WeaponId.Revolver, 6, -1, WeaponSlot.Pistol), (Me.Pistol.Id, Me.Pistol.Magazine, Me.Pistol.Reserve, Me.Active));
            Assert.AreEqual(rifle, Me.Primary);
            Assert.AreEqual((true, WeaponId.Pistol, 4), (There(place).Available, There(place).Gun.Id, There(place).Gun.Magazine), "The pistol lies there now.");
            GameplayEvent e = _m.Last(GameplayEventType.PickupTaken);
            Assert.AreEqual((0, place, (byte)PickupKind.Gun, (int)WeaponId.Revolver), (e.ActorId, e.TargetId, e.Param, e.Amount));

            _m.Take(0, place);
            Assert.AreEqual((WeaponId.Pistol, 4, WeaponId.Revolver), (Me.Pistol.Id, Me.Pistol.Magazine, There(place).Gun.Id), "And back again.");
        }

        [Test]
        public void EveryBigGunGoesIntoTheOtherHandAndLeavesThePistol()
        {
            foreach (WeaponId gun in Enum.GetValues(typeof(WeaponId)).Cast<WeaponId>().Where(g => !g.IsSidearm()))
            {
                WeaponState left = Me.Primary, pistol = Me.Pistol;
                left.Cooldown = 0f;
                Me.Active = WeaponSlot.Pistol;
                int place = _m.Lay(0, gun);
                _m.Take(0, place);
                Assert.AreEqual((_m.Loaded(gun), pistol, WeaponSlot.Primary), (Me.Primary, Me.Pistol, Me.Active), gun.ToString());
                Assert.AreEqual((true, left), (There(place).Available, There(place).Gun), "What he had before the " + gun);
            }
        }

        /// <summary>Special rounds are in the magazine and the silencer is on the barrel.</summary>
        [Test]
        public void WhatIsOnAGunStaysWithIt()
        {
            int place = _m.Lay(0, WeaponId.Smg);
            ref WeaponState lies = ref _m.Sim.Context.Pickups[place].Gun;
            (lies.Rounds, lies.RoundsLeft) = (RoundKind.Blast, 7);
            (Me.Primary.Rounds, Me.Primary.RoundsLeft, Me.Primary.Silenced, Me.Primary.Cooldown) = (RoundKind.Fire, 12, true, 0.05f);
            _m.Take(0, place);
            Assert.AreEqual((WeaponId.Smg, RoundKind.Blast, 7, false), (Me.Primary.Id, Me.Primary.Rounds, Me.Primary.RoundsLeft, Me.Primary.Silenced));
            _m.Place(0, new UnityEngine.Vector3(-20f, 0f, 0f));
            _m.Take(1, place);
            WeaponState his = _m.S(1).Primary;
            Assert.AreEqual((WeaponId.Rifle, RoundKind.Fire, 12, true, 0f), (his.Id, his.Rounds, his.RoundsLeft, his.Silenced, his.Cooldown), "The next one finds it as it was.");
        }

        [Test]
        public void ANewGunIsNotReadyAtOnceAndNothingOfTheOldOneGoesOn()
        {
            Me.Primary.Magazine = 3;
            _m.Hold(0, CommandButtons.Reload);
            _m.Ticks(5);
            Assert.IsTrue(Me.Reloading);
            _m.Take(0, _m.Lay(0, WeaponId.Lmg));
            Assert.AreEqual((false, false, 0f), (Me.Reloading, Me.Aiming, Me.AdsProgress));
            _m.Hold(0, CommandButtons.Fire);
            _m.Seconds(0.5f);
            Assert.AreEqual(0, _m.Count(GameplayEventType.ShotFired), "It is still on its way up.");
            _m.Seconds(0.5f);
            Assert.AreEqual((byte)WeaponId.Lmg, _m.Last(GameplayEventType.ShotFired).Param);
        }

        [Test]
        public void ABoxHoldsRoundsForWhateverGunHeCarries()
        {
            foreach (WeaponConfig gun in _m.Config.Weapons.Where(g => g.reserveMax > 0))
            {
                _m.Equip(0, gun.id).Reserve = 0;
                _m.Sim.Context.Pickups[MatchFixture.AmmoBox].Available = true;
                _m.Take(0, MatchFixture.AmmoBox);
                Assert.AreEqual(gun.boxRounds, Me.Primary.Reserve, gun.id.ToString());
                Assert.That(gun.boxRounds, Is.InRange(1, gun.reserveMax), gun.id.ToString());
            }
        }

        // Things to throw -------------------------------------------------------------------------------------------------

        [TestCase(GearKind.Grenade)]
        [TestCase(GearKind.Molotov)]
        [TestCase(GearKind.Firecracker)]
        public void WhatIsThrownIsCarriedUpToTheMost(GearKind gear)
        {
            int most = _m.Config.Gear.throwMost;
            for (int n = 1; n <= most; n++)
            {
                int place = _m.Lay(0, gear);
                _m.Take(0, place);
                Assert.AreEqual((gear, n, false), (Me.Throwable, Me.Throwables, There(place).Available));
                GameplayEvent e = _m.Last(GameplayEventType.PickupTaken);
                Assert.AreEqual((0, (byte)PickupKind.Gear, (int)gear), (e.ActorId, e.Param, e.Amount));
            }
            int last = _m.Lay(0, gear);
            _m.Take(0, last);
            Assert.AreEqual((most, true, 1), (Me.Throwables, There(last).Available, _m.Rejections(RejectReason.GearFull)), "One more stays where it is.");
        }

        [Test]
        public void TwoInOnePlaceNeverMakeMoreThanTheMost()
        {
            _m.Arm(0, GearKind.Grenade);
            _m.Take(0, _m.Lay(0, GearKind.Grenade, _m.Config.Gear.throwMost));
            Assert.AreEqual(_m.Config.Gear.throwMost, Me.Throwables);
        }

        [Test]
        public void AnotherKindToThrowChangesPlacesWithTheOldOne()
        {
            _m.Arm(0, GearKind.Grenade, 2);
            int place = _m.Lay(0, GearKind.Molotov);
            _m.Take(0, place);
            Assert.AreEqual((GearKind.Molotov, 1), (Me.Throwable, Me.Throwables));
            Assert.AreEqual((true, GearKind.Grenade, 2), (There(place).Available, There(place).Gear, There(place).Count));
            Assert.AreEqual((int)GearKind.Molotov, _m.Last(GameplayEventType.PickupTaken).Amount);
            _m.Take(0, place);
            Assert.AreEqual((GearKind.Grenade, 2, GearKind.Molotov, 1), (Me.Throwable, Me.Throwables, There(place).Gear, There(place).Count));
        }

        // For the body ----------------------------------------------------------------------------------------------------

        [Test]
        public void AVestIsPutOnAndAWornOneIsReplaced()
        {
            foreach (int before in new[] { 0, 40, _m.Config.Gear.vestPoints - 1 })
            {
                Me.Armor = before;
                int place = _m.Lay(0, GearKind.Vest);
                _m.Take(0, place);
                Assert.AreEqual((_m.Config.Gear.vestPoints, false), (Me.Armor, There(place).Available));
            }
            int spare = _m.Lay(0, GearKind.Vest);
            _m.Take(0, spare);
            Assert.AreEqual((true, 1), (There(spare).Available, _m.Rejections(RejectReason.GearFull)), "A new one over a new one is a waste.");
        }

        [TestCase(50, 75)]
        [TestCase(90, 100)]
        [TestCase(100, 100)]
        public void ADrinkHealsALittleAndGivesStrength(int before, int after)
        {
            Me.Health = before;
            int place = _m.Lay(0, GearKind.Drink);
            _m.Take(0, place);
            Assert.AreEqual((after, false), (Me.Health, There(place).Available));
            Assert.AreEqual(_m.Config.Gear.drinkSeconds, Me.BoostLeft, 0.1f);
        }

        [Test]
        public void WhoIsWellAndStillStrongLeavesTheNextDrink()
        {
            Me.BoostLeft = _m.Config.Gear.drinkSeconds;
            int place = _m.Lay(0, GearKind.Drink);
            _m.Take(0, place);
            Assert.AreEqual((true, 1), (There(place).Available, _m.Rejections(RejectReason.GearFull)));
            Me.Health = 60;
            _m.Take(0, place);
            Assert.AreEqual((false, 85), (There(place).Available, Me.Health), "Hurt he has a use for it.");
        }

        // For the gun -----------------------------------------------------------------------------------------------------

        [TestCase(GearKind.FireRounds, RoundKind.Fire)]
        [TestCase(GearKind.BlastRounds, RoundKind.Blast)]
        [TestCase(GearKind.PierceRounds, RoundKind.Pierce)]
        public void ATinIsForTheBigGunThenForThePistolAndThenForNobody(GearKind tin, RoundKind rounds)
        {
            _m.Take(0, _m.Lay(0, tin));
            Assert.AreEqual((rounds, 60, RoundKind.Plain, 0), (Me.Primary.Rounds, Me.Primary.RoundsLeft, Me.Pistol.Rounds, Me.Pistol.RoundsLeft), "Two magazines of the rifle.");
            _m.Take(0, _m.Lay(0, tin));
            Assert.AreEqual((rounds, 60, rounds, 30), (Me.Primary.Rounds, Me.Primary.RoundsLeft, Me.Pistol.Rounds, Me.Pistol.RoundsLeft));
            int third = _m.Lay(0, tin);
            _m.Take(0, third);
            Assert.AreEqual((true, 1), (There(third).Available, _m.Rejections(RejectReason.GearFull)));
            Me.Primary.RoundsLeft = 59;
            _m.Take(0, third);
            Assert.AreEqual((false, 60), (There(third).Available, Me.Primary.RoundsLeft), "It fills up what is left.");
        }

        [Test]
        public void AnotherTinTakesThePlaceOfTheRoundsBefore()
        {
            _m.Take(0, _m.Lay(0, GearKind.FireRounds));
            _m.Take(0, _m.Lay(0, GearKind.PierceRounds));
            Assert.AreEqual((RoundKind.Pierce, 60, RoundKind.Plain), (Me.Primary.Rounds, Me.Primary.RoundsLeft, Me.Pistol.Rounds));
        }

        [TestCase(WeaponId.Sniper, 10)]
        [TestCase(WeaponId.Shotgun, 16)]
        [TestCase(WeaponId.Carbine, 60)]
        [TestCase(WeaponId.Lmg, 60)]
        [TestCase(WeaponId.Revolver, 12)]
        public void ATinHasEnoughForTwoMagazinesButNeitherAHandfulNorASack(WeaponId gun, int rounds) =>
            Assert.AreEqual(rounds, GearRules.RoundsInTin(_m.Config, gun));

        [Test]
        public void ASilencerIsForTheBigGunThenForThePistolAndThenForNobody()
        {
            _m.Take(0, _m.Lay(0, GearKind.Silencer));
            Assert.AreEqual((true, false), (Me.Primary.Silenced, Me.Pistol.Silenced));
            _m.Take(0, _m.Lay(0, GearKind.Silencer));
            Assert.AreEqual((true, true), (Me.Primary.Silenced, Me.Pistol.Silenced));
            int third = _m.Lay(0, GearKind.Silencer);
            _m.Take(0, third);
            Assert.AreEqual((true, 1), (There(third).Available, _m.Rejections(RejectReason.GearFull)));
        }

        /// <summary>The pistol gets it instead, and when that has it already the thing stays where it is.</summary>
        [Test]
        public void BladesShellsAndArrowsTakeNeitherTinNorSilencer(
            [Values(WeaponId.Machete, WeaponId.Axe, WeaponId.Launcher, WeaponId.Crossbow)] WeaponId gun, [Values(GearKind.FireRounds, GearKind.BlastRounds, GearKind.PierceRounds, GearKind.Silencer)] GearKind gear)
        {
            _m.Equip(0, gun);
            WeaponState before = Me.Primary;
            _m.Take(0, _m.Lay(0, gear));
            Assert.AreEqual(before, Me.Primary);
            Assert.IsTrue(gear == GearKind.Silencer ? Me.Pistol.Silenced : Me.Pistol.Rounds == GearRules.RoundsOf(gear) && Me.Pistol.RoundsLeft == 30);
            int next = _m.Lay(0, gear);
            _m.Take(0, next);
            Assert.AreEqual((before, true, 1), (Me.Primary, There(next).Available, _m.Rejections(RejectReason.GearFull)));
        }

        // Whoever may ------------------------------------------------------------------------------------------------------

        [Test]
        public void NobodyTakesWhatIsGoneOrOutOfReachOrWhileHeLiesOnTheGround()
        {
            int place = _m.Lay(0, GearKind.Vest);
            _m.Take(0, place);
            Me.Armor = 0;
            _m.Take(0, place);
            Assert.AreEqual((0, 1), (Me.Armor, _m.Rejections(RejectReason.WrongState)), "Somebody was faster.");

            _m.Lay(0, GearKind.Vest);
            _m.Place(0, There(place).Position + UnityEngine.Vector3.right * 6f);
            _m.Release(0);
            _m.HoldInteract(0, InteractKind.Pickup, place);
            _m.Ticks(1);
            Assert.AreEqual((0, 1), (Me.Armor, _m.Rejections(RejectReason.OutOfRange)));

            _m.Down(0);
            _m.Take(0, place);
            Assert.AreEqual((0, true), (Me.Armor, There(place).Available));
        }

        [Test]
        public void EveryKindOfGearHasAUseForSomebodyWhoHasNothing()
        {
            var useless = new List<GearKind>();
            foreach (GearKind gear in Enum.GetValues(typeof(GearKind))) if (!GearRules.Helps(_m.Sim, 0, gear)) useless.Add(gear);
            CollectionAssert.AreEqual(new[] { GearKind.None }, useless);
        }
    }
}
