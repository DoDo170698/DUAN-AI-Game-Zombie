using System.Linq;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;

namespace GameZombie.Tests
{
    /// <summary>RT-06 for Ma-nơ-canh.</summary>
    public class MannequinTests
    {
        private static readonly Vector3 Spot = new Vector3(0f, 0f, 10f);

        private MatchFixture _m;
        private int _slot;

        [SetUp]
        public void SetUp() => Create(0);

        private void Create(params int[] present)
        {
            _m = SpecialKit.Match(null, present);
            for (int i = 0; i < present.Length; i++)
            {
                _m.Place(present[i], new Vector3(i * 2f, 0f, 0f));
                _m.LookAt(present[i], Spot);
            }
            _slot = _m.Special(SpecialKind.Mannequin, Spot, 200f);
        }

        /// <summary>Somebody walked past, and it is on its way.</summary>
        private void WakeIt()
        {
            for (int id = 0; id < 6; id++) _m.LookAwayFrom(id, _m.Z(_slot).Position);
            _m.Place(0, _m.Z(_slot).Position + Vector3.back * 7f);
            for (int i = 0; i < 120 && !_m.Sp(_slot).Revealed; i++) _m.Ticks(1);
            Assert.IsTrue(_m.Sp(_slot).Revealed);
        }

        [Test]
        public void ItStandsAmongTheRealOnesAndTellsNobody()
        {
            Assert.AreEqual(Spot, _m.Z(_slot).Position);
            Assert.AreEqual(200f, _m.Z(_slot).Yaw);
            _m.Place(0, Spot + Vector3.back * 3f);
            _m.Seconds(20f);
            Assert.AreEqual(SpecialPhase.Dormant, _m.Sp(_slot).Phase, "Watched all the time.");
            Assert.AreEqual(0, _m.Sp(_slot).Watchers, "Nobody can tell from the watchers which one is alive.");
            Assert.AreEqual(0, _m.S(0).Stats.WatchTicks);
            Assert.AreEqual(Spot, _m.Z(_slot).Position);
            Assert.AreEqual(200f, _m.Z(_slot).Yaw);
            Assert.AreEqual(ZombieMode.Idle, _m.Z(_slot).Mode);
            Assert.AreEqual(1, _m.RealHorde.UndisturbedCount);
        }

        [Test]
        public void WhoeverPassesCloseWithoutLookingWakesItUp([Values(true, false)] bool close)
        {
            _m.LookAwayFrom(0, Spot);
            _m.Place(0, Spot + Vector3.back * (close ? 7.9f : 8.1f));
            _m.Seconds(1f);
            Assert.AreEqual(close, _m.Sp(_slot).Revealed);
            Assert.AreEqual(close ? 1 : 0, _m.Count(GameplayEventType.SpecialRevealed));
            if (close) Assert.Greater(Vector3.Distance(Spot, _m.Z(_slot).Position), 0.5f);
        }

        [Test]
        public void ItWaitsUntilNobodyLooksAndComesAfterTheTeam()
        {
            Create(0, 1);
            _m.LookAwayFrom(1, Spot);
            _m.Place(1, Spot + Vector3.back * 5f);
            _m.Seconds(3f);
            Assert.AreEqual(SpecialPhase.Dormant, _m.Sp(_slot).Phase, "The player looks at it.");
            _m.Place(0, Spot + Vector3.back * 25f);
            _m.Place(1, Spot + Vector3.back * 25f);
            _m.LookAwayFrom(0, Spot);
            _m.Seconds(1f);
            Assert.IsTrue(_m.Sp(_slot).Revealed);
        }

        [Test]
        public void TheDirectorCanHoldIt()
        {
            _m.RealHorde.HoldMannequins(true);
            _m.LookAwayFrom(0, Spot);
            _m.Place(0, Spot + Vector3.back * 5f);
            _m.Seconds(3f);
            Assert.AreEqual(SpecialPhase.Dormant, _m.Sp(_slot).Phase);
            _m.RealHorde.HoldMannequins(false);
            _m.Seconds(0.2f);
            Assert.AreNotEqual(SpecialPhase.Dormant, _m.Sp(_slot).Phase);
        }

        [Test]
        public void ABulletOrAPushWakesItEvenWhenItIsHeldAndWatched([Values(true, false)] bool bullet)
        {
            _m.RealHorde.HoldMannequins(true);
            _m.Place(0, Spot + Vector3.back * 1.4f);
            _m.Ticks(10);
            if (bullet) _m.Shoot(0, _slot, HitZone.Body, 100);
            else _m.Push(0, _slot);
            _m.Ticks(1);
            Assert.AreEqual(bullet ? SpecialPhase.Active : SpecialPhase.Cracked, _m.Sp(_slot).Phase);
            Assert.IsTrue(_m.Sp(_slot).Revealed);
            Assert.AreEqual(bullet ? 245 : 260, _m.Z(_slot).Health, "Watched, so it was hard.");
        }

        /// <summary>A player, a player who lies on the ground, and a bot once no player is left.</summary>
        [TestCase(0, false)]
        [TestCase(0, true)]
        [TestCase(1, false)]
        public void ItNeverMovesWhileSomebodyHoldsIt(int watcher, bool downed)
        {
            Create(0, 1);
            WakeIt();
            _m.Place(1, new Vector3(-6f, 0f, 0f));
            if (watcher == 1) _m.Kill(0);
            _m.LookAwayFrom(1 - watcher, _m.Z(_slot).Position);
            if (downed) _m.Down(watcher);
            _m.LookAt(watcher, _m.Z(_slot).Position);
            _m.Ticks(1);
            Vector3 stands = _m.Z(_slot).Position;
            float yaw = _m.Z(_slot).Yaw;
            for (int i = 0; i < 600; i++)
            {
                _m.Ticks(1);
                Assert.AreEqual(stands, _m.Z(_slot).Position);
                Assert.AreEqual(yaw, _m.Z(_slot).Yaw);
                Assert.AreEqual(0f, _m.Z(_slot).Speed);
                Assert.AreEqual(1 << watcher, _m.Sp(_slot).Watchers);
            }
            Assert.AreEqual(601, _m.S(watcher).Stats.WatchTicks);
            Assert.AreEqual(0, _m.Count(GameplayEventType.SpecialWindup));
        }

        [Test]
        public void ABotDoesNotHoldItAsLongAsAPlayerLives()
        {
            Create(0, 1);
            WakeIt();
            _m.Place(0, _m.Z(_slot).Position + Vector3.back * 30f);
            _m.Place(1, _m.Z(_slot).Position + Vector3.back * 20f);
            _m.LookAt(1, _m.Z(_slot).Position);
            Vector3 stood = _m.Z(_slot).Position;
            _m.Seconds(1f);
            Assert.Greater(Vector3.Distance(stood, _m.Z(_slot).Position), 3f);
            Assert.AreEqual(0, _m.Sp(_slot).Watchers);
            Assert.AreEqual(0, _m.S(1).Stats.WatchTicks);
            _m.Kill(0);
            _m.LookAt(1, _m.Z(_slot).Position);
            _m.Ticks(1);
            stood = _m.Z(_slot).Position;
            _m.Seconds(1f);
            Assert.AreEqual(stood, _m.Z(_slot).Position);
            Assert.AreEqual(1 << 1, _m.Sp(_slot).Watchers);
        }

        [Test]
        public void ItWalksOnFourTenthsAfterTheLastLook()
        {
            Create(0);
            WakeIt();
            _m.Place(0, _m.Z(_slot).Position + Vector3.back * 15f);
            _m.LookAt(0, _m.Z(_slot).Position);
            _m.Seconds(1f);
            Vector3 stands = _m.Z(_slot).Position;
            _m.LookAwayFrom(0, stands);
            _m.Ticks(23);
            Assert.AreEqual(stands, _m.Z(_slot).Position);
            _m.Ticks(3);
            Assert.AreNotEqual(stands, _m.Z(_slot).Position);
        }

        /// <summary>8 degrees more than the widest picture, which is 54 degrees to each side for a player.</summary>
        [Test]
        public void TheEdgeOfThePictureHasAMargin()
        {
            Create(0);
            WakeIt();
            _m.Place(0, _m.Z(_slot).Position + Vector3.back * 15f);
            _m.Brains[0].Command.Yaw = 60f;
            _m.Ticks(2);
            Assert.AreEqual(1, _m.Sp(_slot).Watchers);
            _m.Brains[0].Command.Yaw = 66f;
            _m.Ticks(1);
            Assert.AreEqual(0, _m.Sp(_slot).Watchers);
        }

        [Test]
        public void AWallHidesIt()
        {
            Create(0);
            WakeIt();
            _m.World.Walls.Add(new Bounds(_m.Z(_slot).Position + new Vector3(0f, 2f, -3f), new Vector3(20f, 4f, 0.2f)));
            _m.Place(0, _m.Z(_slot).Position + Vector3.back * 10f);
            _m.LookAt(0, _m.Z(_slot).Position);
            _m.Ticks(7);
            Assert.AreEqual(0, _m.Sp(_slot).Watchers);
        }

        [Test]
        public void ItWarnsAndThenHitsHard()
        {
            Create(0);
            WakeIt();
            for (int i = 0; i < 600 && _m.Count(GameplayEventType.SurvivorDamaged) == 0; i++) _m.Ticks(1);
            GameplayEvent warning = _m.Log.First(e => e.Type == GameplayEventType.SpecialWindup), hit = _m.Last(GameplayEventType.SurvivorDamaged);
            Assert.AreEqual((0, _slot, (byte)SpecialKind.Mannequin, 0.5f), (warning.ActorId, warning.TargetId, warning.Param, warning.Value));
            Assert.AreEqual(25, hit.Amount);
            Assert.AreEqual(0.5f, SimTime.ToSeconds(hit.Tick - warning.Tick), 0.02f);
            _m.Seconds(4.2f);
            uint[] warnings = _m.Log.Where(e => e.Type == GameplayEventType.SpecialWindup).Select(e => e.Tick).ToArray();
            Assert.AreEqual(3, warnings.Length);
            Assert.AreEqual(2f, SimTime.ToSeconds(warnings[1] - warnings[0]), 0.05f);
        }

        [Test]
        public void ALookStopsTheBlow()
        {
            Create(0);
            WakeIt();
            for (int i = 0; i < 600 && _m.Sp(_slot).Phase != SpecialPhase.Windup; i++) _m.Ticks(1);
            _m.Ticks(20);
            _m.LookAt(0, _m.Z(_slot).Position);
            _m.Ticks(1);
            Assert.AreEqual(SpecialPhase.Active, _m.Sp(_slot).Phase);
            _m.Seconds(3f);
            Assert.AreEqual(0, _m.Count(GameplayEventType.SurvivorDamaged));
            _m.LookAwayFrom(0, _m.Z(_slot).Position);
            _m.Seconds(0.8f);
            Assert.AreEqual(0, _m.Count(GameplayEventType.SurvivorDamaged), "It has to warn again.");
            _m.Seconds(0.2f);
            Assert.AreEqual(1, _m.Count(GameplayEventType.SurvivorDamaged));
        }

        [Test]
        public void ALookMakesItHardAndAPushMakesItSoftForThreeSeconds()
        {
            Create(0);
            WakeIt();
            _m.Shoot(0, _slot, HitZone.Body, 20);
            Assert.AreEqual(240, _m.Z(_slot).Health, "Nobody looks.");
            _m.Place(0, _m.Z(_slot).Position + Vector3.back * 1.4f);
            _m.LookAt(0, _m.Z(_slot).Position);
            _m.Ticks(1);
            _m.Shoot(0, _slot, HitZone.Head, 100);
            Assert.AreEqual(225, _m.Z(_slot).Health);
            Assert.AreNotEqual(ZombieMode.Stagger, _m.Z(_slot).Mode);

            _m.Push(0, _slot);
            Assert.AreEqual(SpecialPhase.Cracked, _m.Sp(_slot).Phase);
            Assert.AreEqual(3f, _m.Sp(_slot).PhaseLeft, 0.05f);
            Assert.IsTrue(_m.Sp(_slot).Countered);
            Assert.AreEqual(1, _m.Count(GameplayEventType.SpecialPartBroken));
            _m.Shoot(0, _slot, HitZone.Body, 100);
            Assert.AreEqual(75, _m.Z(_slot).Health);
            _m.Seconds(2.8f);
            Assert.AreEqual(SpecialPhase.Cracked, _m.Sp(_slot).Phase);
            _m.Seconds(0.2f);
            Assert.AreEqual(SpecialPhase.Active, _m.Sp(_slot).Phase);
            _m.Shoot(0, _slot, HitZone.Body, 100);
            Assert.AreEqual(60, _m.Z(_slot).Health);
        }

        [Test]
        public void TheShotgunDoesNotMoveItButAPushDoes()
        {
            Create(0);
            WakeIt();
            _m.Place(0, _m.Z(_slot).Position + Vector3.back * 1.5f);
            _m.LookAt(0, _m.Z(_slot).Position);
            _m.Ticks(2);
            Vector3 stands = _m.Z(_slot).Position;
            _m.Sim.Damage.DamageZombie(_m.Handle(_slot), new DamageInfo
            {
                Source = DamageSource.Survivor, SourceId = 0, Weapon = WeaponId.Shotgun, Zone = HitZone.Body, Amount = 18, Point = stands, Direction = Vector3.forward
            });
            _m.Ticks(20);
            Assert.AreEqual(stands, _m.Z(_slot).Position);
            _m.Push(0, _slot);
            _m.Ticks(20);
            Assert.AreEqual(1.5f, Vector3.Distance(stands, _m.Z(_slot).Position), 0.05f);
        }

        [Test]
        public void ATeamThatIsGoneIsNotFollowedForever()
        {
            Create(0);
            WakeIt();
            _m.Place(0, new Vector3(0f, 0f, -200f));
            _m.Seconds(20f);
            Assert.AreEqual(0, _m.RealHorde.AliveCount, "Too far away and out of sight: it goes like any other.");
        }
    }
}
