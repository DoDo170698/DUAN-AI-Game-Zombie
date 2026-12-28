using System;
using System.Linq;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;

namespace GameZombie.Tests
{
    /// <summary>Grenades, bottles of petrol and firecrackers, from the raised hand to the end of what they do.</summary>
    public class ThrowTests
    {
        private MatchFixture _m;

        /// <summary>Survivor 0 stands at the origin, looks along z and has things to throw.</summary>
        private void Begin(GearKind kind, int count = 1, Action<MatchFixture> change = null, params int[] others)
        {
            _m = FindKit.Match(change, new[] { 0 }.Concat(others).ToArray());
            _m.Place(0, Vector3.zero);
            _m.Arm(0, kind, count);
        }

        /// <summary>Throws straight ahead. Where it comes down is settled in the hand, so there is time to put somebody there.</summary>
        private Vector3 Thrown()
        {
            _m.Throw(0);
            GameplayEvent thrown = _m.Last(GameplayEventType.GearThrown);
            return thrown.Position + thrown.Direction;
        }

        private void Until(GameplayEventType type)
        {
            for (int i = 0; i < 300 && _m.Count(type) == 0; i++) _m.Ticks(1);
            Assert.AreEqual(1, _m.Count(type), type.ToString());
        }

        /// <summary>One that stands there with its back to everybody.</summary>
        private int Sleeper(Vector3 place, float speed = 0f) => _m.Spawn(place, speed, Mathf.Atan2(place.x, place.z) * Mathf.Rad2Deg, SpawnKind.Initial);

        private int Health(int slot) => _m.Z(slot).Mode == ZombieMode.Inactive ? 0 : _m.Z(slot).Health;
        private (int Thrown, int Left) Told => (_m.Count(GameplayEventType.GearThrown), _m.S(0).Throwables);

        // The hand --------------------------------------------------------------------------------------------------------

        [Test]
        public void ItFliesWhenTheButtonIsLetGoAndNotBefore()
        {
            Begin(GearKind.Grenade, 2);
            _m.Hold(0, CommandButtons.Throw);
            _m.Seconds(3f);
            Assert.AreEqual((0, 2), Told, "The hand is only up.");
            _m.Release(0);
            Assert.AreEqual((1, 1), Told);
            GameplayEvent thrown = _m.Last(GameplayEventType.GearThrown);
            Assert.AreEqual((0, (byte)GearKind.Grenade), (thrown.ActorId, thrown.Param));
            Assert.Less(Vector3.Distance(SurvivorGeometry.EyePosition(_m.S(0), _m.Config.Survivor), thrown.Position), 0.5f, "Out of his hand.");
            Assert.AreEqual(0f, thrown.Direction.x, 0.01f);
            Assert.That(thrown.Direction.z, Is.InRange(8f, 15f), "Straight ahead.");
            _m.Seconds(1f);
            Assert.AreEqual((1, 1), Told, "Once.");
        }

        [Test]
        public void AnyOtherUseOfTheHandsTakesItDownUntilTheNextPress([Values(CommandButtons.Aim, CommandButtons.Shove)] CommandButtons other)
        {
            Begin(GearKind.Grenade, 2);
            foreach (CommandButtons buttons in new[] { CommandButtons.Throw, CommandButtons.Throw | other, CommandButtons.Throw })
            {
                _m.Hold(0, buttons);
                _m.Ticks(5);
            }
            _m.Release(0);
            Assert.AreEqual((0, 2), Told);
            _m.Throw(0);
            Assert.AreEqual((1, 1), Told);
        }

        [Test]
        public void AfterTheLastOneTheHandIsEmptyAndThrowsNothing()
        {
            Begin(GearKind.Molotov, 2);
            _m.Throw(0);
            Assert.AreEqual((GearKind.Molotov, 1), (_m.S(0).Throwable, _m.S(0).Throwables));
            _m.Throw(0);
            Assert.AreEqual((GearKind.None, 0), (_m.S(0).Throwable, _m.S(0).Throwables));
            _m.Throw(0);
            Assert.AreEqual((2, 0), Told);
        }

        [Test]
        public void NoShotLeavesTheGunWhileTheHandIsUpNorRightAfterTheThrow()
        {
            Begin(GearKind.Grenade);
            _m.Hold(0, CommandButtons.Throw | CommandButtons.Fire);
            _m.Seconds(1f);
            _m.Release(0);
            Assert.AreEqual((1, 0), Told);
            _m.Hold(0, CommandButtons.Fire);
            _m.Seconds(_m.Config.Gear.throwHandsSeconds - 0.1f);
            Assert.AreEqual(0, _m.Count(GameplayEventType.ShotFired));
            _m.Seconds(0.3f);
            Assert.Greater(_m.Count(GameplayEventType.ShotFired), 0);
        }

        [Test]
        public void WhoeverGoesDownWithTheHandUpKeepsTheThing()
        {
            Begin(GearKind.Grenade, 1, null, 1);
            _m.Hold(0, CommandButtons.Throw);
            _m.Ticks(5);
            _m.Down(0);
            _m.Release(0);
            _m.Seconds(1f);
            Assert.AreEqual((0, 1), Told);
        }

        // The way ---------------------------------------------------------------------------------------------------------

        [Test]
        public void AHigherLookThrowsFarther()
        {
            float Far(float pitch)
            {
                Begin(GearKind.Grenade);
                _m.Brains[0].Command.Pitch = pitch;
                return Thrown().z;
            }
            float down = Far(20f), level = Far(0f), up = Far(-20f);
            Assert.That(down, Is.InRange(2f, level - 2f));
            Assert.Greater(up, level + 2f);
        }

        [TestCase(5f, TestName = "AWallSendsItBackToTheGroundBeforeIt")]
        [TestCase(0.2f, TestName = "NobodyThrowsThroughTheWallHeLeansOn")]
        public void ItStaysOnHisSideOfAWall(float wall)
        {
            Begin(GearKind.Grenade, 1, m => m.World.Walls.Add(new Bounds(new Vector3(0f, 5f, wall + 0.5f), new Vector3(20f, 10f, 1f))));
            Vector3 place = Thrown();
            Assert.That(place.z, Is.InRange(-5f, wall));
            Assert.AreEqual(0f, place.y, 0.01f);
        }

        [Test]
        public void TheLineOnTheScreenEndsWhereItComesDown()
        {
            Begin(GearKind.Grenade, 1, m => m.World.Walls.Add(new Bounds(new Vector3(0f, 5f, 8.5f), new Vector3(20f, 10f, 1f))));
            SurvivorState s = _m.S(0);
            var points = new Vector3[ThrowPath.MostPoints];
            int count = ThrowPath.Trace(_m.World, ThrowPath.Hand(s, s.Yaw, _m.Config.Survivor), ThrowPath.Velocity(s.Yaw, s.Pitch, _m.Config.Gear),
                _m.Config.Gear.throwGravity, points, out Vector3 landing, out float seconds);
            Assert.That(count, Is.InRange(3, ThrowPath.MostPoints));
            Assert.AreEqual(landing, points[count - 1]);
            Assert.Less(Vector3.Distance(landing, Thrown()), 0.01f);
            Assert.AreEqual(seconds, _m.Last(GameplayEventType.GearThrown).Value);
        }

        // Grenades --------------------------------------------------------------------------------------------------------

        [Test]
        public void AGrenadeLiesThereForAMomentAndThenGoesOff()
        {
            Begin(GearKind.Grenade);
            Vector3 place = Thrown();
            _m.Seconds(5f);
            Assert.AreEqual((1, 1), (_m.Count(GameplayEventType.GearLanded), _m.Count(GameplayEventType.Exploded)));
            GameplayEvent thrown = _m.Last(GameplayEventType.GearThrown), landed = _m.Last(GameplayEventType.GearLanded), bang = _m.Last(GameplayEventType.Exploded);
            Assert.Less(Vector3.Distance(place, landed.Position) + Vector3.Distance(place, bang.Position), 0.01f);
            Assert.That((int)(landed.Tick - thrown.Tick), Is.EqualTo((int)SimTime.ToTicks(thrown.Value)).Within(1));
            Assert.That((int)(bang.Tick - landed.Tick), Is.EqualTo((int)SimTime.ToTicks(landed.Value)).Within(1));
            Assert.AreEqual((_m.Config.Gear.grenadeFuse, 5.5f, (byte)GearKind.Grenade, 0), (landed.Value, bang.Value, bang.Param, bang.Amount));
        }

        [Test]
        public void ItKillsWhoeverStandsAroundItOnTheAccountOfTheThrower()
        {
            Begin(GearKind.Grenade);
            Vector3 place = Thrown();
            int[] near = { Sleeper(place + new Vector3(1f, 0f, 1f)), Sleeper(place + new Vector3(-2f, 0f, 0f)), Sleeper(place + new Vector3(0f, 0f, 3f)) };
            int away = Sleeper(place + new Vector3(0f, 0f, 7f));
            Until(GameplayEventType.Exploded);
            CollectionAssert.AreEqual(new[] { 0, 0, 0 }, near.Select(Health));
            Assert.AreEqual((100, 3, 3), (Health(away), _m.S(0).Stats.Kills, _m.Last(GameplayEventType.Exploded).Amount));
        }

        [Test]
        public void LessOfItArrivesFartherAway()
        {
            Begin(GearKind.Grenade, 1, m => m.Config.Gear.grenadeDamage = 90);
            Vector3 place = Thrown();
            int close = Sleeper(place + Vector3.right * 0.5f), edge = Sleeper(place + Vector3.left * 5f);
            Until(GameplayEventType.Exploded);
            Assert.That(100 - Health(close), Is.EqualTo(85).Within(1));
            Assert.That(100 - Health(edge), Is.EqualTo(37).Within(1), "A little more than a third.");
        }

        [Test]
        public void WhoeverLivesThroughItIsThrownBackAndHasToGetUpAgain()
        {
            Begin(GearKind.Grenade, 1, m => m.Config.Gear.grenadeDamage = 50);
            Vector3 place = Thrown();
            int hit = Sleeper(place + Vector3.right * 2f);
            Until(GameplayEventType.Exploded);
            Assert.AreEqual(ZombieMode.Stagger, _m.Z(hit).Mode);
            _m.Seconds(1f);
            Assert.AreEqual(ZombieMode.Stagger, _m.Z(hit).Mode);
            Assert.That(Vector3.Distance(place, _m.Z(hit).Position), Is.InRange(3.4f, 4.2f), "Almost two metres farther.");
            _m.Seconds(0.4f);
            Assert.AreNotEqual(ZombieMode.Stagger, _m.Z(hit).Mode);
        }

        [Test]
        public void AWallKeepsItOff()
        {
            Begin(GearKind.Grenade);
            Vector3 place = Thrown();
            _m.World.Walls.Add(new Bounds(place + new Vector3(0f, 2f, 1.5f), new Vector3(20f, 4f, 0.2f)));
            int behind = Sleeper(place + new Vector3(0f, 0f, 3f)), before = Sleeper(place + new Vector3(3f, 0f, 0f));
            Until(GameplayEventType.Exploded);
            Assert.AreEqual((100, 0, 1), (Health(behind), Health(before), _m.Last(GameplayEventType.Exploded).Amount));
        }

        [Test]
        public void TheBangIsHeardFromFarAway()
        {
            Begin(GearKind.Grenade, 1, m => m.Config.Gear.grenadeFuse = 1f);
            Vector3 place = Thrown();
            int far = Sleeper(place + Vector3.right * 50f), farther = Sleeper(place + Vector3.right * 60f);
            Until(GameplayEventType.GearLanded);
            _m.Seconds(0.5f);
            Assert.IsFalse(_m.RealHorde.Mind(far).Alerted, "Not yet.");
            Until(GameplayEventType.Exploded);
            Assert.AreEqual((true, false), (_m.RealHorde.Mind(far).Alerted, _m.RealHorde.Mind(farther).Alerted));
        }

        [Test]
        public void NobodyOfTheTeamIsHurtByIt([Values(GearKind.Grenade, GearKind.Molotov)] GearKind kind)
        {
            Begin(kind, 1, null, 1);
            Vector3 place = Thrown();
            _m.Place(1, place + Vector3.right * 0.5f);
            _m.Seconds(5f);
            Assert.AreEqual((1, 0), (_m.Count(GameplayEventType.GearLanded), _m.Count(GameplayEventType.SurvivorDamaged)));
            Assert.AreEqual((100, 100), (_m.S(0).Health, _m.S(1).Health));
        }

        // Petrol ----------------------------------------------------------------------------------------------------------

        [Test]
        public void ABottleBurnsWhoeverComesIntoItsFireAsLongAsThatLasts()
        {
            Begin(GearKind.Molotov);
            Vector3 place = Thrown();
            int there = Sleeper(place + Vector3.right), beside = Sleeper(place + Vector3.right * 5f);
            Until(GameplayEventType.GearLanded);
            float lasts = _m.Config.Gear.fireSeconds;
            Assert.AreEqual((lasts, 0), (_m.Last(GameplayEventType.GearLanded).Value, _m.Count(GameplayEventType.Exploded)));
            _m.Seconds(3f);
            Assert.AreEqual((0, 100, 1), (Health(there), Health(beside), _m.S(0).Stats.Kills));
            _m.Seconds(lasts - 3.5f);
            int late = Sleeper(place);
            _m.Seconds(1f);
            Assert.Less(Health(late), 100, "Half a second before it went out.");
            int tooLate = Sleeper(place + Vector3.left);
            _m.Seconds(1f);
            Assert.AreEqual(100, Health(tooLate));
        }

        // Firecrackers ----------------------------------------------------------------------------------------------------

        [Test]
        public void FirecrackersDrawTheCrowdAndNobodyListensToAnythingElse()
        {
            Begin(GearKind.Firecracker);
            Vector3 place = Thrown();
            int near = Sleeper(place + Vector3.right * 20f, 1f), away = Sleeper(place + Vector3.right * 30f, 1f);
            Until(GameplayEventType.GearLanded);
            _m.Seconds(1f);
            Assert.AreEqual((true, false), (_m.Z(near).Mode == ZombieMode.Investigate, _m.Z(away).Mode == ZombieMode.Investigate));
            Assert.Less(Vector3.Distance(place, _m.Z(near).LastKnownPosition), 0.01f);
            _m.PullTrigger(0);
            Assert.Less(Vector3.Distance(place, _m.Z(near).LastKnownPosition), 0.01f, "He may shoot now.");
            _m.Seconds(_m.Config.Gear.crackerSeconds);
            _m.PullTrigger(0);
            Assert.Less(Vector3.Distance(_m.S(0).Position, _m.Z(near).LastKnownPosition), 0.01f, "It is over.");
        }

        [Test]
        public void WhoeverHasSomebodyRightInFrontOfHimDoesNotCareForThem()
        {
            Begin(GearKind.Firecracker, 1, null, 1);
            Vector3 place = Thrown();
            _m.Place(1, place + Vector3.right * 8f);
            int close = _m.Spawn(place + Vector3.right * 10.2f, 0f, 270f), hunter = _m.Spawn(place + Vector3.right * 14f, 0f, 270f);
            _m.Seconds(0.6f);
            Assert.AreEqual((1, 1), (_m.Z(close).TargetSurvivorId, _m.Z(hunter).TargetSurvivorId), "Both are after him.");
            Until(GameplayEventType.GearLanded);
            _m.Seconds(0.5f);
            Assert.AreEqual((1, -1), (_m.Z(close).TargetSurvivorId, _m.Z(hunter).TargetSurvivorId));
        }
    }
}
