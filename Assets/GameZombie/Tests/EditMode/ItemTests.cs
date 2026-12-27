using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;

namespace GameZombie.Tests
{
    public class ItemTests
    {
        private MatchFixture _m;
        [SetUp] public void SetUp() => _m = new MatchFixture();

        [Test]
        public void AC34_HealSelfUsesOneMedkitAndRespectsMaximum()
        {
            _m.Hit(0, 80);
            _m.Hold(0, CommandButtons.UseMedkit);
            _m.Seconds(2.9f);
            Assert.AreEqual(20, _m.S(0).Health);
            _m.Hit(0, 5);
            _m.Seconds(0.2f);
            Assert.AreEqual(75, _m.S(0).Health);
            Assert.AreEqual(0, _m.S(0).Medkits);

            _m.Hit(1, 20);
            _m.Hold(1, CommandButtons.UseMedkit);
            _m.Seconds(3.1f);
            Assert.AreEqual(100, _m.S(1).Health);
            Assert.AreEqual(20, _m.Last(GameplayEventType.Healed).Amount);
        }

        [Test]
        public void AC34_HealOtherUsesTheHealersMedkit()
        {
            HurtTeammateNearby();
            _m.HoldInteract(0, InteractKind.HealOther, 1);
            _m.Seconds(3.1f);
            Assert.AreEqual(80, _m.S(1).Health);
            Assert.AreEqual(0, _m.S(0).Medkits);
            Assert.AreEqual(1, _m.S(1).Medkits);
        }

        [Test]
        public void AC34_StoppingEarlyCostsNothing()
        {
            _m.Hit(0, 50);
            _m.Hold(0, CommandButtons.UseMedkit);
            _m.Seconds(2.5f);
            _m.Release(0);
            AssertUntouched(0, 50);
            Assert.AreEqual(1, _m.Count(GameplayEventType.HealCancelled));

            HurtTeammateNearby();
            _m.HoldInteract(0, InteractKind.HealOther, 1);
            _m.Seconds(1f);
            _m.Place(1, _m.S(0).Position + Vector3.right * 4f);
            _m.Seconds(3f);
            AssertUntouched(0, 50);
            Assert.AreEqual(20, _m.S(1).Health);
        }

        [Test]
        public void AC34_InvalidHealsAreRejectedOncePerPress()
        {
            _m.Hit(0, 9);
            _m.Hold(0, CommandButtons.UseMedkit);
            _m.Seconds(4f);
            AssertUntouched(0, 91);
            Assert.AreEqual(1, _m.Rejections(RejectReason.HealthFull));

            _m.Release(0);
            _m.Sim.Context.Survivors[0].Medkits = 0;
            _m.Hit(0, 40);
            _m.Hold(0, CommandButtons.UseMedkit);
            _m.Seconds(4f);
            Assert.AreEqual(51, _m.S(0).Health);
            Assert.AreEqual(1, _m.Rejections(RejectReason.NoMedkit));

            _m.Down(1);
            _m.Place(2, _m.S(1).Position + Vector3.forward);
            _m.HoldInteract(2, InteractKind.HealOther, 1);
            _m.Seconds(4f);
            Assert.AreEqual(LifeState.Downed, _m.S(1).Life);
            Assert.AreEqual(1, _m.S(2).Medkits);
        }

        [Test]
        public void HealingBlocksFireAndSlowsMovement()
        {
            _m.Hit(0, 50);
            _m.Brains[0].Command.Move = Vector2.up;
            _m.Hold(0, CommandButtons.UseMedkit | CommandButtons.Fire);
            _m.Seconds(1f);
            int magazine = _m.S(0).Primary.Magazine;
            Vector3 before = _m.S(0).Position;
            _m.Seconds(1f);
            Assert.AreEqual(magazine, _m.S(0).Primary.Magazine);
            Assert.AreEqual(2f, Vector3.Distance(before, _m.S(0).Position), 0.02f);
        }

        [Test]
        public void AC21_TwoSurvivorsOnePickup()
        {
            Vector3 item = _m.Level.Pickups[MatchFixture.Medkit].Position;
            foreach (int id in new[] { 1, 2 })
            {
                _m.Sim.Context.Survivors[id].Medkits = 0;
                _m.Place(id, item + Vector3.right * (id == 1 ? 1f : -1f));
                _m.HoldInteract(id, InteractKind.Pickup, MatchFixture.Medkit);
            }
            _m.Ticks(1);
            Assert.AreEqual(1, _m.S(1).Medkits);
            Assert.AreEqual(0, _m.S(2).Medkits);
            Assert.IsFalse(_m.Sim.Pickup(MatchFixture.Medkit).Available);
            Assert.AreEqual(1, _m.Count(GameplayEventType.PickupTaken));
            Assert.AreEqual(1, _m.Rejections(RejectReason.WrongState));
            Assert.IsTrue(_m.Level.Pickups[MatchFixture.Medkit].Available, "Level data must stay as designed for the next match.");
        }

        [Test]
        public void AmmoBoxFillsPrimaryUpToItsLimit()
        {
            _m.Place(0, _m.Level.Pickups[MatchFixture.AmmoBox].Position + Vector3.right);
            _m.HoldInteract(0, InteractKind.Pickup, MatchFixture.AmmoBox);
            _m.Ticks(1);
            Assert.AreEqual(1, _m.Rejections(RejectReason.AmmoFull));
            Assert.IsTrue(_m.Sim.Pickup(MatchFixture.AmmoBox).Available);

            _m.Sim.Context.Survivors[0].Primary.Reserve = 120;
            _m.Release(0);
            _m.HoldInteract(0, InteractKind.Pickup, MatchFixture.AmmoBox);
            _m.Ticks(1);
            Assert.AreEqual(180, _m.S(0).Primary.Reserve);
            Assert.AreEqual(60, _m.Last(GameplayEventType.PickupTaken).Amount);
        }

        [Test]
        public void AC06_InvalidRequestsChangeNothing()
        {
            _m.Ticks(1);
            SurvivorState self = _m.S(0), mate = _m.S(1);
            void Expect(InteractKind kind, int target, RejectReason reason)
            {
                int before = _m.Rejections(reason);
                _m.HoldInteract(0, kind, target);
                _m.Ticks(30);
                Assert.AreEqual(before + 1, _m.Rejections(reason), kind + " " + target);
                _m.Release(0);
                Assert.AreEqual(self, _m.S(0), kind + " " + target);
                Assert.AreEqual(mate, _m.S(1));
            }
            Expect(InteractKind.Pickup, MatchFixture.AmmoBox, RejectReason.OutOfRange);
            Expect(InteractKind.Pickup, 99, RejectReason.Invalid);
            Expect(InteractKind.Revive, 1, RejectReason.WrongState);
            Expect(InteractKind.Revive, 0, RejectReason.Invalid);
            Expect(InteractKind.Revive, -1, RejectReason.Invalid);
            Expect(InteractKind.HealOther, 1, RejectReason.HealthFull);
            Expect(InteractKind.OpenGate, 0, RejectReason.OutOfRange);
            Expect(InteractKind.OpenGate, 7, RejectReason.Invalid);
            Expect(InteractKind.CallRescue, 0, RejectReason.OutOfRange);
            Assert.IsTrue(_m.Sim.Pickup(MatchFixture.AmmoBox).Available);
            Assert.AreEqual(GateMode.Closed, _m.Sim.Gate(0).Mode);
            Assert.AreEqual(MatchPhase.Advancing, _m.Sim.Match.Phase);
        }

        [Test]
        public void FocusPrefersDownedThenCentreOfView()
        {
            Vector3 item = _m.Level.Pickups[MatchFixture.Medkit].Position;
            _m.Place(0, item + Vector3.back);
            _m.Brains[0].Command.Pitch = 50f;
            _m.Ticks(1);
            Assert.IsTrue(InteractionQuery.FindFocus(_m.Sim, 0, out InteractKind kind, out int target));
            Assert.AreEqual(InteractKind.Pickup, kind);
            Assert.AreEqual(MatchFixture.Medkit, target);

            _m.Place(1, item + Vector3.back + Vector3.right);
            _m.Down(1);
            Assert.IsTrue(InteractionQuery.FindFocus(_m.Sim, 0, out kind, out target));
            Assert.AreEqual(InteractKind.Revive, kind);
            Assert.AreEqual(1, target);

            _m.Place(0, new Vector3(100f, 0f, 0f));
            Assert.IsFalse(InteractionQuery.FindFocus(_m.Sim, 0, out _, out _));
        }

        // Players lost their only medkit to a wounded bot that stood between them and the switch, and the gate stayed shut.
        [TestCase(InteractKind.OpenGate)]
        [TestCase(InteractKind.CallRescue)]
        [TestCase(InteractKind.Pickup)]
        [TestCase(InteractKind.OpenCabinet)]
        public void WoundedTeammateInTheWayDoesNotTakeThePress(InteractKind wanted)
        {
            if (wanted == InteractKind.OpenCabinet)
            {
                _m = CardKit.Match();
                _m.OpenGate(_m.Level.Cabinets[0].GateId);
            }
            int item = wanted == InteractKind.Pickup ? MatchFixture.Medkit : 0;
            Vector3 thing = wanted == InteractKind.OpenGate ? _m.Level.Gates[0].SwitchPosition
                : wanted == InteractKind.OpenCabinet ? _m.Level.Cabinets[0].Position
                : wanted == InteractKind.CallRescue ? _m.Level.RadioPosition : _m.Level.Pickups[item].Position;
            Vector3 floor = new Vector3(thing.x, 0f, thing.z);
            _m.Hit(1, 40);
            _m.Place(0, floor + Vector3.back * 1.5f);
            _m.Place(1, floor + Vector3.back * 0.6f);
            foreach (float yaw in new[] { -15f, 0f, 15f })
            {
                LookAt(0, thing, yaw);
                Assert.IsTrue(InteractionQuery.FindFocus(_m.Sim, 0, out InteractKind kind, out int target));
                Assert.AreEqual((wanted, item), (kind, target), $"{yaw} degrees beside it");
            }
            // Beside the thing the teammate can still be healed: look at them.
            _m.Place(1, _m.S(0).Position + Vector3.right * 1.2f);
            LookAt(0, _m.S(1).Position + Vector3.up * 1.2f, 0f);
            Assert.IsTrue(InteractionQuery.FindFocus(_m.Sim, 0, out InteractKind near, out int mate));
            Assert.AreEqual((InteractKind.HealOther, 1), (near, mate));
        }

        private void LookAt(int id, Vector3 point, float beside)
        {
            Vector3 way = point - SurvivorGeometry.EyePosition(_m.S(id), _m.Sim.Config.Survivor);
            _m.Brains[id].Command.Yaw = Mathf.Repeat(Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg + beside, 360f);
            _m.Brains[id].Command.Pitch = -Mathf.Atan2(way.y, new Vector2(way.x, way.z).magnitude) * Mathf.Rad2Deg;
            _m.Ticks(1);
        }

        private void HurtTeammateNearby()
        {
            _m.Hit(1, 80);
            _m.Place(1, _m.S(0).Position + Vector3.right);
        }

        private void AssertUntouched(int id, int health)
        {
            Assert.AreEqual(health, _m.S(id).Health);
            Assert.AreEqual(1, _m.S(id).Medkits);
        }
    }
}
