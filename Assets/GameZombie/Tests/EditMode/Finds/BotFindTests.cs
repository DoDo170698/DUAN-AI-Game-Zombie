using System;
using System.Linq;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;

namespace GameZombie.Tests
{
    /// <summary>What bots fetch for themselves, what they leave to the player, and when they throw something.</summary>
    public class BotFindTests
    {
        private MatchFixture _m;

        /// <summary>The player and the bots, everybody with a blade and a pistol, as a run begins.</summary>
        private void Begin(Action<MatchFixture> change, params int[] bots)
        {
            _m = FindKit.Match(change, new[] { 0 }.Concat(bots).ToArray());
            foreach (int id in bots) _m.Sim.SetBrain(id, null);
            for (int id = 0; id < 6; id++) _m.Sim.Context.Survivors[id].Primary = _m.Loaded(WeaponId.Machete);
        }

        private bool Lies(int pickup, WeaponId gun) => _m.Sim.Pickup(pickup).Available && _m.Sim.Pickup(pickup).Gun.Id == gun;
        private int Throws => _m.Count(GameplayEventType.GearThrown);

        // Fetching --------------------------------------------------------------------------------------------------------

        [Test]
        public void EveryBotTakesABigGunOfItsOwn()
        {
            Begin(null, 1, 2, 3);
            _m.Kill(0);
            WeaponId[] guns = { WeaponId.Smg, WeaponId.Lmg, WeaponId.Sniper };
            for (int i = 0; i < 3; i++)
            {
                _m.Lay(i, guns[i]);
                _m.Place(i + 1, new Vector3(i * 2f, 0f, -36f));
            }
            _m.Seconds(12f);
            CollectionAssert.AreEquivalent(guns, new[] { 1, 2, 3 }.Select(id => _m.S(id).Primary.Id));
            Assert.AreEqual(3, _m.Count(GameplayEventType.PickupTaken), "Nobody goes from one to the next.");
        }

        [TestCase(WeaponId.Machete, 10f, TestName = "APlayerWithoutABigGunHasTenSecondsToChoose")]
        [TestCase(WeaponId.Rifle, 4f, TestName = "APlayerWhoHasOneIsGivenFour")]
        public void ABotLeavesAGunToThePlayerForAWhile(WeaponId his, float seconds)
        {
            Begin(null, 1);
            _m.Equip(0, his);
            int gun = _m.Lay(2, WeaponId.Carbine);
            _m.Place(0, new Vector3(6f, 0f, -37f));
            _m.Place(1, new Vector3(9f, 0f, -36f));
            _m.LookAwayFrom(0, new Vector3(6f, 0f, -40f));
            _m.Seconds(seconds - 0.5f);
            Assert.IsTrue(Lies(gun, WeaponId.Carbine), "He may still want it.");
            _m.Seconds(5f);
            Assert.AreEqual(WeaponId.Carbine, _m.S(1).Primary.Id);
            Assert.IsTrue(Lies(gun, WeaponId.Machete), "The blade lies there instead.");
        }

        /// <summary>On the mat lies everybody's first gun, so the player sees all of it before a bot takes one.</summary>
        [Test]
        public void ThePlayerChoosesFromTheMatBeforeTheBots()
        {
            Begin(null, 1, 2);
            int[] guns = { _m.Lay(0, WeaponId.Carbine), _m.Lay(1, WeaponId.Smg) };
            BesideTheMat(1, 2);
            _m.Seconds(20f);
            Assert.AreEqual(0, _m.Count(GameplayEventType.PickupTaken), "He is still looking.");
            _m.Take(0, guns[0]);
            _m.LookAwayFrom(0, new Vector3(1.5f, 0f, -40f));
            _m.Seconds(8f);
            Assert.AreEqual(WeaponId.Carbine, _m.S(0).Primary.Id);
            Assert.IsTrue(Lies(guns[1], WeaponId.Machete), "Now it is their turn.");
        }

        [Test]
        public void ThePlayerDoesNotKeepTheBotsFromTheMatForEver()
        {
            Begin(null, 1);
            int gun = _m.Lay(0, WeaponId.Carbine);
            BesideTheMat(1);
            _m.Seconds(_m.Config.Bot.botMatDelay - 0.5f);
            Assert.IsTrue(Lies(gun, WeaponId.Carbine));
            _m.Seconds(6f);
            Assert.AreEqual(WeaponId.Carbine, _m.S(1).Primary.Id);
        }

        /// <summary>The player stands there and looks somewhere else.</summary>
        private void BesideTheMat(params int[] bots)
        {
            _m.Place(0, new Vector3(-2f, 0f, -37f));
            foreach (int id in bots) _m.Place(id, new Vector3(id * 2f, 0f, -36f));
            _m.LookAwayFrom(0, new Vector3(1.5f, 0f, -40f));
        }

        [Test]
        public void ABotDoesNotTakeWhatThePlayerIsLookingAt()
        {
            Begin(null, 1);
            int gun = _m.Lay(0, WeaponId.Carbine);
            _m.Place(0, new Vector3(0f, 0f, -37.5f));
            _m.Place(1, new Vector3(3f, 0f, -36f));
            _m.AimAt(0, new Vector3(0f, 0.1f, -40f));
            _m.Seconds(16f);
            Assert.IsTrue(Lies(gun, WeaponId.Carbine));
        }

        [Test]
        public void ABotPutsOnAVestAndDrinksWhenItIsHurt()
        {
            Begin(null, 1);
            _m.Kill(0);
            int vest = _m.Lay(0, GearKind.Vest), drink = _m.Lay(1, GearKind.Drink);
            _m.Place(1, new Vector3(1.5f, 0f, -37f));
            _m.Sim.Context.Survivors[1].Medkits = 0;
            _m.Sim.Context.Survivors[1].Health = 40;
            _m.Seconds(8f);
            Assert.AreEqual((false, false), (_m.Sim.Pickup(vest).Available, _m.Sim.Pickup(drink).Available));
            Assert.AreEqual((_m.Config.Gear.vestPoints, 40 + _m.Config.Gear.drinkHealth), (_m.S(1).Armor, _m.S(1).Health));
        }

        [TestCase(GearKind.Vest, 0, 100, true)]
        [TestCase(GearKind.Vest, 60, 100, false, TestName = "AVestThatIsStillGoodStaysOn")]
        [TestCase(GearKind.Drink, 0, 40, true)]
        [TestCase(GearKind.Drink, 0, 90, false, TestName = "AScratchIsNoReasonToDrink")]
        [TestCase(GearKind.Silencer, 0, 100, false, TestName = "ToBeQuietIsAnIdeaOfThePlayer")]
        [TestCase(GearKind.Grenade, 0, 100, true)]
        [TestCase(GearKind.FireRounds, 0, 100, true)]
        public void ABotTakesOnlyGearItHasAUseFor(GearKind gear, int armor, int health, bool wants)
        {
            Begin(null, 1);
            _m.Equip(1, WeaponId.Rifle);
            (_m.Sim.Context.Survivors[1].Armor, _m.Sim.Context.Survivors[1].Health) = (armor, health);
            int pickup = _m.Lay(0, gear);
            Assert.AreEqual(wants, BotFinds.Wants(_m.Sim, _m.S(1), _m.Sim.Pickup(pickup)));
        }

        [Test]
        public void ABotTakesNoSecondThingToThrowAndNoRoundsForItsPistol()
        {
            Begin(null, 1);
            int grenade = _m.Lay(0, GearKind.Grenade), bottle = _m.Lay(1, GearKind.Molotov), tin = _m.Lay(2, GearKind.PierceRounds);
            _m.Arm(1, GearKind.Grenade);
            bool Wants(int pickup) => BotFinds.Wants(_m.Sim, _m.S(1), _m.Sim.Pickup(pickup));
            Assert.AreEqual((false, false, false), (Wants(grenade), Wants(bottle), Wants(tin)), "It has nothing but a blade and the pistol.");
            ref WeaponState rifle = ref _m.Equip(1, WeaponId.Rifle);
            Assert.IsTrue(Wants(tin));
            (rifle.Rounds, rifle.RoundsLeft) = (RoundKind.Fire, 1);
            Assert.IsFalse(Wants(tin), "First it uses up what it has.");
        }

        // Throwing --------------------------------------------------------------------------------------------------------

        /// <summary>They come from in front, close together and hard to kill.</summary>
        private void Crowd(int count, float distance = 15f, float speed = 1.5f)
        {
            for (int i = 0; i < count; i++) _m.Spawn(new Vector3((i % 4 - 1.5f) * 0.8f, 0f, distance + i / 4 * 0.8f), speed, 180f, SpawnKind.Group, Vector3.zero);
        }

        private void Defend(GearKind thrown, params int[] bots)
        {
            Begin(m => m.Config.Zombie.zombieHealth = 3000, bots);
            _m.Place(0, new Vector3(0f, 0f, -2f));
            foreach (int id in bots)
            {
                _m.Place(id, new Vector3(id * 2f - 2f, 0f, 0f));
                _m.Arm(id, thrown);
            }
        }

        [Test]
        public void ABotThrowsIntoACrowdThatComes([Values(GearKind.Grenade, GearKind.Molotov)] GearKind thrown)
        {
            Defend(thrown, 1);
            Crowd(8);
            _m.Seconds(5f);
            Assert.AreEqual((1, 1, 0), (Throws, _m.Last(GameplayEventType.GearThrown).ActorId, _m.S(1).Throwables));
            int reached = thrown == GearKind.Grenade ? _m.Last(GameplayEventType.Exploded).Amount
                : _m.Log.Where(e => e.Type == GameplayEventType.ZombieBurning).Select(e => e.TargetId).Distinct().Count();
            Assert.GreaterOrEqual(reached, 5, "Most of them.");
        }

        [Test]
        public void ABotKeepsItForMoreThanAFew([Values(GearKind.Grenade, GearKind.Molotov, GearKind.Firecracker)] GearKind thrown)
        {
            Defend(thrown, 1);
            Crowd(_m.Config.Bot.botTossZombies - 2);
            _m.Seconds(5f);
            Assert.AreEqual((0, 1), (Throws, _m.S(1).Throwables));
        }

        [Test]
        public void WhatABotThrowsDoesNotComeDownAtTheFeetOfAMate()
        {
            Defend(GearKind.Grenade, 1);
            var place = new Vector3(0f, 0f, 14f);
            _m.Place(0, place);
            for (int i = 0; i < 10; i++) _m.Spawn(place + SurvivorGeometry.Forward(i * 36f, 0f) * 2.4f, 0f, i * 36f + 180f, SpawnKind.Group, place);
            _m.Seconds(5f);
            Assert.AreEqual(1, Throws, "They stand all around him.");
            Assert.GreaterOrEqual(Vector3.Distance(place, _m.Last(GameplayEventType.GearLanded).Position), _m.Config.Bot.botTossClearRange - 1f,
                "As well as a hand can aim.");
        }

        [Test]
        public void OneOfThemThrowsAndTheOthersWait()
        {
            Defend(GearKind.Grenade, 1, 2, 3);
            Crowd(12, 18f, 0.5f);
            _m.Seconds(_m.Config.Bot.botTossInterval - 1f);
            Assert.AreEqual(1, Throws);
            _m.Seconds(5f);
            Assert.AreEqual(2, Throws);
        }

        [Test]
        public void FirecrackersDrawThemAwayFromTheTeam()
        {
            Defend(GearKind.Firecracker, 1);
            Crowd(12);
            _m.Seconds(5f);
            Assert.AreEqual(1, Throws);
            Vector3 place = _m.Last(GameplayEventType.GearLanded).Position;
            for (int id = 0; id < 2; id++) Assert.Greater(Vector3.Distance(place, _m.S(id).Position), _m.Config.Bot.botLidClearRange - 1f, "Survivor " + id);
            Assert.GreaterOrEqual(Enumerable.Range(0, _m.RealHorde.Capacity).Count(slot => _m.Z(slot).Mode == ZombieMode.Investigate), 8);
        }
    }
}
