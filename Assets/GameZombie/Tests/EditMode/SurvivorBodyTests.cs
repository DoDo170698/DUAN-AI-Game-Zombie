using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace GameZombie.Tests
{
    public class SurvivorBodyTests
    {
        private MatchFixture _m;
        [SetUp] public void SetUp() => _m = new MatchFixture();

        [Test]
        public void MatchStartsWithSixArmedSurvivors()
        {
            _m.Ticks(1);
            Assert.AreEqual(6, _m.Sim.SurvivorCount);
            Assert.AreEqual(MatchPhase.Advancing, _m.Sim.Match.Phase);
            int rifles = 0, shotguns = 0;
            for (int id = 1; id < 6; id++)
            {
                if (_m.S(id).Primary.Id == WeaponId.Rifle) rifles++;
                if (_m.S(id).Primary.Id == WeaponId.Shotgun) shotguns++;
            }
            Assert.AreEqual(3, rifles);
            Assert.AreEqual(2, shotguns);
            Assert.IsTrue(_m.S(0).IsHuman);
            Assert.IsFalse(_m.S(1).IsHuman);
        }

        [TestCase(WeaponId.Rifle, WeaponId.Rifle)]
        [TestCase(WeaponId.Shotgun, WeaponId.Shotgun)]
        [TestCase(WeaponId.Pistol, WeaponId.Rifle)]
        public void HumanGetsTheChosenPrimary(WeaponId chosen, WeaponId expected) =>
            Assert.AreEqual(expected, new MatchFixture(new MatchSetup { HumanPrimary = chosen }).S(0).Primary.Id);

        [Test]
        public void AC04_BrainSwapKeepsHealthyBody()
        {
            _m.Hit(0, 30);
            _m.Brains[0].Command.Move = Vector2.up;
            _m.Ticks(20);
            AssertSwapKeepsState(0);
            var next = new ScriptedBrain { Command = new SurvivorCommand { Move = Vector2.right } };
            _m.Sim.SetBrain(0, next);
            float before = _m.S(0).Position.x;
            _m.Seconds(1f);
            Assert.Greater(_m.S(0).Position.x, before + 1f);
            Assert.IsFalse(_m.S(0).IsHuman);
        }

        [Test]
        public void AC04_BrainSwapKeepsReload()
        {
            _m.Hold(0, CommandButtons.Fire);
            _m.Ticks(20);
            _m.Release(0);
            _m.Hold(0, CommandButtons.Reload);
            _m.Ticks(10);
            Assert.IsTrue(_m.S(0).Reloading);
            AssertSwapKeepsState(0);
            _m.Seconds(2.2f);
            Assert.IsFalse(_m.S(0).Reloading);
            Assert.AreEqual(30, _m.S(0).Primary.Magazine);
        }

        [Test]
        public void AC04_BrainSwapKeepsDownedBodyAndNewBrainCanShoot()
        {
            _m.Down(0);
            _m.Seconds(1f);
            AssertSwapKeepsState(0);
            _m.Sim.SetBrain(0, new ScriptedBrain { Command = new SurvivorCommand { Buttons = CommandButtons.Fire } });
            int before = _m.S(0).Pistol.Magazine;
            _m.Seconds(1f);
            Assert.AreEqual(before - 1, _m.S(0).Pistol.Magazine);
        }

        private void AssertSwapKeepsState(int id)
        {
            SurvivorState before = _m.S(id);
            _m.Sim.SetBrain(id, null);
            Assert.IsFalse(_m.Brains[id].Attached);
            before.IsHuman = false;
            Assert.AreEqual(before, _m.S(id));
        }

        [Test]
        public void BusyTickDoesNotAllocate()
        {
            for (int id = 0; id < 6; id++)
            {
                _m.Horde.Add(_m.S(id).Position + Vector3.forward * 6f);
                _m.Brains[id].Command = new SurvivorCommand { Move = Vector2.up * 0.1f, Buttons = CommandButtons.Fire | CommandButtons.Shove };
            }
            _m.Ticks(120);
            Assert.That(() => { for (int i = 0; i < 60; i++) _m.Sim.Tick(); }, Is.Not.AllocatingGCMemory());
        }

        [Test]
        public void EveryBrainThinksOncePerTick()
        {
            _m.Kill(3);
            _m.Ticks(10);
            foreach (ScriptedBrain brain in _m.Brains) Assert.AreEqual(10, brain.ThinkCount);
        }

        [Test]
        public void HostileCommandCannotBreakTheBody()
        {
            _m.Brains[0].Command = new SurvivorCommand
            {
                Move = new Vector2(float.NaN, 1f), Yaw = float.PositiveInfinity, Pitch = float.NaN,
                Buttons = (CommandButtons)0xFFFF, SelectWeapon = (WeaponSlot)9, InteractKind = (InteractKind)77, InteractTargetId = -5
            };
            _m.Ticks(5);
            _m.Brains[0].Command = new SurvivorCommand { Move = new Vector2(1e30f, 1e30f), Yaw = 725f, Pitch = 500f };
            _m.Seconds(1f);
            SurvivorState s = _m.S(0);
            Assert.IsFalse(float.IsNaN(s.Position.x + s.Position.y + s.Position.z));
            Assert.AreEqual(5f, s.Yaw, 0.01f);
            Assert.AreEqual(89f, s.Pitch);
            Assert.LessOrEqual(new Vector2(s.Velocity.x, s.Velocity.z).magnitude, 4.01f);
        }

        [TestCase(CommandButtons.None, 1f, 4f)]
        [TestCase(CommandButtons.Sprint, 1f, 6f)]
        [TestCase(CommandButtons.Sprint, -1f, 3.2f)]
        [TestCase(CommandButtons.Aim, 1f, 2.4f)]
        [TestCase(CommandButtons.Aim | CommandButtons.Sprint, 1f, 2.4f)]
        [TestCase(CommandButtons.Crouch, 1f, 2f)]
        [TestCase(CommandButtons.Crouch | CommandButtons.Aim, 1f, 2f)]
        [TestCase(CommandButtons.Fire | CommandButtons.Sprint, 1f, 4f)]
        public void MoveSpeedFollowsStance(CommandButtons buttons, float forward, float expected)
        {
            _m.Brains[0].Command = new SurvivorCommand { Move = new Vector2(0f, forward), Buttons = buttons };
            _m.Seconds(1f);
            Vector3 before = _m.S(0).Position;
            _m.Seconds(1f);
            Assert.AreEqual(expected, Vector3.Distance(before, _m.S(0).Position), 0.02f);
        }

        [Test]
        public void JumpReachesDesignHeightAndDoesNotRepeatWhileHeld()
        {
            _m.Hold(0, CommandButtons.Jump);
            float highest = 0f;
            for (int i = 0; i < 120; i++)
            {
                _m.Ticks(1);
                highest = Mathf.Max(highest, _m.S(0).Position.y);
                if (i > 60) Assert.IsTrue(_m.S(0).Grounded);
            }
            Assert.AreEqual(0.8f, highest, 0.01f);
        }

        [Test]
        public void LowCeilingKeepsSurvivorCrouched()
        {
            _m.Hold(0, CommandButtons.Crouch);
            _m.Ticks(2);
            _m.Motors[0].LowCeiling = true;
            _m.Release(0);
            Assert.IsTrue(_m.S(0).Crouching);
            _m.Motors[0].LowCeiling = false;
            _m.Ticks(1);
            Assert.IsFalse(_m.S(0).Crouching);
        }

        [Test]
        public void OverlappingSurvivorsDriftApart()
        {
            _m.Place(1, _m.S(0).Position);
            _m.Seconds(2f);
            Assert.Greater(Vector3.Distance(_m.S(0).Position, _m.S(1).Position), 0.5f);
        }

        [Test]
        public void AC08_DownedThenDeadAndNeverBack()
        {
            Assert.AreEqual(DamageResult.Applied, _m.Hit(1, 99));
            Assert.AreEqual(DamageResult.Downed, _m.Hit(1, 50));
            Assert.AreEqual(LifeState.Downed, _m.S(1).Life);
            Assert.AreEqual(0, _m.S(1).Health);
            _m.Brains[1].Command.Move = Vector2.up;
            Vector3 position = _m.S(1).Position;
            _m.Seconds(39.9f);
            Assert.AreEqual(LifeState.Downed, _m.S(1).Life);
            Assert.AreEqual(position.z, _m.S(1).Position.z, 1e-4f);
            _m.Seconds(0.2f);
            Assert.AreEqual(LifeState.Dead, _m.S(1).Life);

            SurvivorState dead = _m.S(1);
            Assert.AreEqual(DamageResult.Ignored, _m.Hit(1, 50));
            Assert.AreEqual(dead, _m.S(1));
            _m.Place(0, position + Vector3.right);
            _m.HoldInteract(0, InteractKind.Revive, 1);
            _m.Seconds(5f);
            Assert.AreEqual(LifeState.Dead, _m.S(1).Life);
            Assert.AreEqual(1, _m.Rejections(RejectReason.WrongState));
            Assert.AreEqual(1, _m.Count(GameplayEventType.SurvivorDied));
        }

        [Test]
        public void HitsOnDownedCostTimeAndRepeatedDownsAreShorter()
        {
            _m.Down(1);
            Assert.AreEqual(40f, _m.S(1).BleedoutLeft, 0.001f);
            Assert.AreEqual(DamageResult.Applied, _m.Hit(1, 999));
            Assert.AreEqual(37f, _m.S(1).BleedoutLeft, 0.001f);
            foreach (float expected in new[] { 32f, 24f, 20f, 20f })
            {
                ReviveFully(1, 0);
                _m.Seconds(2f);
                _m.Down(1);
                Assert.AreEqual(expected, _m.S(1).BleedoutLeft, 0.001f);
            }
        }

        [Test]
        public void DownedSurvivorOnlyUsesPistolAndGetsPrimaryBack()
        {
            _m.Down(1);
            _m.Brains[1].Command.SelectWeapon = WeaponSlot.Primary;
            _m.Seconds(0.5f);
            Assert.AreEqual(WeaponSlot.Pistol, _m.S(1).Active);
            Assert.AreEqual(1, _m.Rejections(RejectReason.WrongState));
            _m.Brains[1].Command.SelectWeapon = WeaponSlot.None;
            ReviveFully(1, 0);
            Assert.AreEqual(WeaponSlot.Primary, _m.S(1).Active);
        }

        [Test]
        public void AC09_FullHoldRevives()
        {
            BeginRevive();
            _m.Seconds(3.9f);
            Assert.AreEqual(LifeState.Downed, _m.S(1).Life);
            _m.Seconds(0.15f);
            Assert.AreEqual(LifeState.Healthy, _m.S(1).Life);
            Assert.AreEqual(35, _m.S(1).Health);
            Assert.AreEqual(1, _m.S(0).Stats.RevivesDone);
            Assert.AreEqual(HoldAction.None, _m.S(0).Action);
            Assert.AreEqual(-1, _m.S(1).ReviverId);
            Assert.AreEqual(DamageResult.Ignored, _m.Hit(1, 10));
            _m.Seconds(1.6f);
            Assert.AreEqual(DamageResult.Applied, _m.Hit(1, 10));
        }

        [Test]
        public void AC09_ReleasingResetsProgress()
        {
            BeginRevive();
            _m.Seconds(3f);
            _m.Release(0);
            AssertReviveStopped();
            _m.HoldInteract(0, InteractKind.Revive, 1);
            _m.Seconds(3f);
            Assert.AreEqual(LifeState.Downed, _m.S(1).Life);
        }

        [Test]
        public void AC09_LeavingResetsProgress()
        {
            BeginRevive();
            _m.Seconds(2f);
            _m.Place(0, _m.S(1).Position + Vector3.left * 2.4f);
            _m.Ticks(1);
            Assert.AreEqual(HoldAction.Revive, _m.S(0).Action);
            _m.Place(0, _m.S(1).Position + Vector3.left * 2.6f);
            _m.Ticks(1);
            AssertReviveStopped();
        }

        [Test]
        public void AC09_DownedReviverResetsProgress()
        {
            BeginRevive();
            _m.Seconds(2f);
            _m.Down(0);
            AssertReviveStopped();
        }

        [Test]
        public void AC09_SecondReviverIsRejected()
        {
            BeginRevive();
            _m.Seconds(1f);
            _m.Place(2, _m.S(1).Position + Vector3.forward);
            _m.HoldInteract(2, InteractKind.Revive, 1);
            _m.Seconds(1f);
            Assert.AreEqual(0, _m.S(1).ReviverId);
            Assert.AreEqual(HoldAction.None, _m.S(2).Action);
            Assert.AreEqual(1, _m.Rejections(RejectReason.Busy));
            _m.Seconds(2.1f);
            Assert.AreEqual(1, _m.S(0).Stats.RevivesDone);
            Assert.AreEqual(0, _m.S(2).Stats.RevivesDone);
        }

        [Test]
        public void AC09_BleedoutStopsWhileBeingRevivedEvenWhenHit()
        {
            BeginRevive();
            _m.Ticks(1);
            float left = _m.S(1).BleedoutLeft;
            for (int i = 0; i < 10; i++)
            {
                _m.Seconds(0.2f);
                Assert.AreEqual(DamageResult.Ignored, _m.Hit(1, 10));
            }
            Assert.AreEqual(left, _m.S(1).BleedoutLeft);
        }

        private void BeginRevive()
        {
            _m.Down(1);
            _m.Place(0, _m.S(1).Position + Vector3.left);
            _m.HoldInteract(0, InteractKind.Revive, 1);
        }

        private void AssertReviveStopped()
        {
            Assert.AreEqual(HoldAction.None, _m.S(0).Action);
            Assert.AreEqual(0f, _m.S(0).ActionProgress);
            Assert.AreEqual(-1, _m.S(1).ReviverId);
            Assert.AreEqual(LifeState.Downed, _m.S(1).Life);
        }

        private void ReviveFully(int target, int reviver)
        {
            _m.Place(reviver, _m.S(target).Position + Vector3.left);
            _m.Release(reviver);
            _m.HoldInteract(reviver, InteractKind.Revive, target);
            _m.Seconds(4.1f);
            Assert.AreEqual(LifeState.Healthy, _m.S(target).Life);
            _m.Release(reviver);
        }
    }
}
