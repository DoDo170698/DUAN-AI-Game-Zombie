using System;
using System.Linq;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;

namespace GameZombie.Tests
{
    /// <summary>When a gate on its way up counts as open, and who uses that. How bodies fit under its edge is tested in the level itself.</summary>
    public class GateRuleTests
    {
        private MatchFixture _m;

        private GateState Gate => _m.Sim.Gate(0);
        private bool LetsWalk => GateRules.LetsWalk(_m.Sim, 0);

        /// <summary>Survivor 0 throws the switch, and everybody steps back.</summary>
        private void StartGate()
        {
            _m.Place(0, new Vector3(2f, 0f, 18f));
            _m.HoldInteract(0, InteractKind.OpenGate, 0);
            _m.Seconds(1.6f);
            _m.Release(0);
            Assert.AreEqual(GateMode.Opening, Gate.Mode);
            for (int id = 0; id < 6; id++) _m.Place(id, new Vector3(id * 1.5f, 0f, 6f));
        }

        // The rule --------------------------------------------------------------------------------------------------------

        [TestCase(4f, 0.47f, false)]
        [TestCase(4f, 0.48f, true)]
        [TestCase(3f, 0.62f, false)]
        [TestCase(3f, 0.64f, true)]
        [TestCase(1.8f, 0.99f, false, TestName = "ALowDoorHasToBeAllTheWayUp")]
        public void OnItsWayUpItHasToBeHigherThanSomebodyWhoStands(float height, float progress, bool walks) =>
            Assert.AreEqual(walks, GateRules.LetsWalk(new GateDef { Size = new Vector3(4f, height, 0.2f) }, new GateState { Mode = GateMode.Opening, Progress = progress }));

        [Test]
        public void ShutItLetsNobodyThroughAndOpenEverybody()
        {
            foreach (float height in new[] { 1.8f, 3f, 5f })
            {
                var gate = new GateDef { Size = new Vector3(4f, height, 0.2f) };
                Assert.AreEqual((false, true), (GateRules.LetsWalk(gate, new GateState()), GateRules.LetsWalk(gate, new GateState { Mode = GateMode.Open, Progress = 1f })), height.ToString());
            }
        }

        [Test]
        public void ThereIsRoomForASurvivorOnHisFeetInEveryGateOfTheRule() =>
            Assert.Greater(GateRules.WalkHeight, new MatchConfig().Survivor.capsuleHeight);

        // Who uses it -----------------------------------------------------------------------------------------------------

        [Test]
        public void AZombieBehindItComesAsSoonAsThereIsRoomAndNotBefore()
        {
            _m = new MatchFixture(realHorde: true);
            StartGate();
            int slot = _m.Spawn(new Vector3(0f, 0f, 26f), 4.4f, 180f, SpawnKind.Initial);
            while (!LetsWalk)
            {
                _m.Ticks(1);
                Assert.Less(_m.Sim.Match.Tick, 60 * 25);
                Assert.IsTrue(LetsWalk || !_m.RealHorde.Mind(slot).Alerted, "What it cannot reach it does not care for.");
            }
            _m.Seconds(4f);
            Assert.AreEqual((GateMode.Opening, true), (Gate.Mode, _m.RealHorde.Mind(slot).Alerted));
            Assert.Less(_m.Z(slot).Position.z, 19f);
        }

        [Test]
        public void ATeamOfBotsGoesOnUnderneathItAndDoesNotWaitForTheRest()
        {
            _m = new MatchFixture(beforeStart: m =>
            {
                m.Level.Route = new[]
                {
                    new RouteNode { Position = new Vector3(2f, 0f, 8f) }, new RouteNode { Position = new Vector3(3f, 0f, 17f), Interact = InteractKind.OpenGate },
                    new RouteNode { Position = new Vector3(0f, 0f, 30f) }
                };
                // How long the first one waits for the last is another matter.
                m.Config.Bot.botLeaderMaxWaitSeconds = 1f;
            });
            for (int id = 0; id < 6; id++) _m.Sim.SetBrain(id, null);
            for (int tick = 0; !LetsWalk; tick++)
            {
                Assert.Less(tick, 60 * 60, "Nobody opens it.");
                Assert.AreEqual(0, Through());
                _m.Ticks(1);
            }
            for (int tick = 0; Through() == 0; tick++)
            {
                Assert.Less(tick, 60 * 5, "There is room, and nobody goes.");
                _m.Ticks(1);
            }
            Assert.AreEqual(GateMode.Opening, Gate.Mode);
        }

        private int Through() => Enumerable.Range(0, 6).Count(id => _m.S(id).Position.z > 20.5f);

        [Test]
        public void BotsFollowThePlayerWhoSlipsThroughEarly()
        {
            _m = new MatchFixture();
            for (int id = 1; id < 6; id++) _m.Sim.SetBrain(id, null);
            StartGate();
            while (!LetsWalk) _m.Ticks(1);
            Assert.AreEqual(0, Through());
            _m.Brains[0].Command.Move = Vector2.up;
            for (int tick = 0; Through() < 6; tick++)
            {
                Assert.Less(tick, 60 * 8, Through() + " are through.");
                _m.Ticks(1);
                if (_m.S(0).Position.z > 29f) _m.Brains[0].Command.Move = Vector2.zero;
            }
            Assert.AreEqual(GateMode.Opening, Gate.Mode);
        }

        [Test]
        public void TheDoorOfTheSafeRoomIsOpenOrShutAndNeverInBetween()
        {
            Vector3 inside = new Vector3(0f, 1f, 60f);
            _m = CardKit.Match(new MatchSetup { Seed = 1, Carry = RunCarry.Begin(7) }, change: m => m.Level.Exit = new StageExit
            {
                Breaker = new Vector3(20f, 1f, 59f), Door = inside, GateId = 1, Room = new Bounds(inside, new Vector3(12f, 4f, 12f))
            });
            _m.Ticks(1);
            _m.Place(0, new Vector3(20f, 0f, 59f));
            _m.HoldInteract(0, InteractKind.HoldBreaker, 0);
            _m.Seconds(2.1f);
            _m.Release(0);
            Assert.AreEqual(GateMode.Closed, _m.Sim.Gate(1).Mode);
            _m.Seconds(60f);
            Assert.AreEqual((GateMode.Open, 1f, true), (_m.Sim.Gate(1).Mode, _m.Sim.Gate(1).Progress, GateRules.LetsWalk(_m.Sim, 1)));
            for (int id = 0; id < 6; id++) _m.Place(id, new Vector3(id % 3, 0f, 60f + id / 3));
            _m.HoldInteract(0, InteractKind.CloseSafeDoor, 0);
            _m.Seconds(2.1f);
            Assert.AreEqual((GateMode.Closed, 0f, false), (_m.Sim.Gate(1).Mode, _m.Sim.Gate(1).Progress, GateRules.LetsWalk(_m.Sim, 1)));
            CollectionAssert.AreEqual(new[] { (GateMode.Closed, 0f), (GateMode.Open, 1f), (GateMode.Closed, 0f) },
                _m.World.AppliedGates.Where(g => g.Id == 1).Select(g => (g.Mode, g.Progress)), "All that the level is ever told.");
        }
    }
}
