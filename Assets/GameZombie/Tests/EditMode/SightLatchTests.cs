using GameZombie.Client;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;

namespace GameZombie.Tests
{
    /// <summary>Aiming with the mouse: one click brings the gun to the eye, the next one takes it down. With the real rules behind it.</summary>
    public class SightLatchTests
    {
        private static readonly PlayerInput Click = new PlayerInput { Pressed = CommandButtons.Aim, SightsClicked = true, AnyKey = true };
        private static readonly PlayerInput Run = new PlayerInput { Held = CommandButtons.Sprint, Move = Vector2.up };

        private MatchFixture _match;
        private HumanBrain _brain;
        private SightLatch _sights;
        private bool _fades;

        private ref SurvivorState Me => ref _match.Sim.Context.Survivors[0];

        [SetUp]
        public void Begin() => Begin(WeaponId.Rifle);

        private void Begin(WeaponId primary)
        {
            _match = new MatchFixture(new MatchSetup { Seed = 1, HumanPrimary = primary });
            _brain = new HumanBrain(0f, 0f);
            _match.Sim.SetBrain(0, _brain);
            _sights = new SightLatch();
            _fades = false;
            Play(default, 1f);
        }

        /// <summary>One frame, as the session plays it, with one step of the match.</summary>
        private PlayerInput Frame(PlayerInput input, bool blocked = false)
        {
            if (_brain.Blocked != blocked) _brain.Blocked = blocked;
            _sights.Update(ref input, Me, _match.Config.Weapons[(int)Me.Held.Id], _brain.RaisesThrow, blocked, _fades, SimTime.TickSeconds);
            _brain.Sample(input);
            _match.Ticks(1);
            return input;
        }

        private void Play(PlayerInput input, float seconds)
        {
            for (float t = 0f; t < seconds; t += SimTime.TickSeconds) Frame(input);
        }

        private void Aim()
        {
            Frame(Click);
            Play(default, 0.5f);
            Assert.IsTrue(_sights.Up && Me.Aiming, "It stays at the eye without a finger on the button.");
            Assert.AreEqual(1f, Me.AdsProgress);
        }

        [Test]
        public void OneClickAimsAndTheNextOneEndsIt()
        {
            Aim();
            Assert.AreEqual(CommandButtons.None, Frame(Click).Pressed & CommandButtons.Aim, "No last step with the gun at the eye.");
            Assert.IsFalse(_sights.Up || Me.Aiming);
            Play(default, 0.5f);
            Assert.AreEqual(0f, Me.AdsProgress);
            Aim();
        }

        [Test]
        public void AReloadOnlyInterruptsIt()
        {
            Me.Primary.Magazine = 1;
            Aim();
            Frame(new PlayerInput { Pressed = CommandButtons.Reload });
            Frame(default);
            Assert.IsTrue(Me.Reloading && !Me.Aiming);
            Frame(Click);
            Assert.IsTrue(_sights.Up, "Whoever clicks while the gun is down wants it up.");
            Play(default, _match.Config.Weapons[(int)WeaponId.Rifle].reloadSeconds + 0.5f);
            Assert.IsTrue(!Me.Reloading && Me.Aiming);
        }

        [Test]
        public void WhoBeginsToRunDoesNotAimAnyMore()
        {
            Aim();
            Play(new PlayerInput { Move = Vector2.up }, 0.5f);
            Assert.IsTrue(Me.Aiming, "Walking is no reason.");
            Play(Run, 1f);
            Assert.IsFalse(_sights.Up || Me.Aiming);
            Assert.Greater(Me.Velocity.magnitude, _match.Config.Survivor.walkSpeed + 0.1f);
            PlayerInput click = Click;
            (click.Held, click.Move) = (Run.Held, Run.Move);
            Frame(click);
            Play(Run, 0.5f);
            Play(new PlayerInput { Held = Run.Held }, 0.2f);
            Play(Run, 0.5f);
            Assert.IsTrue(_sights.Up && Me.Aiming, "The later wish counts, though the key to run is still down.");
            Play(new PlayerInput { Move = Vector2.up }, 0.1f);
            Play(Run, 0.5f);
            Assert.IsFalse(_sights.Up || Me.Aiming, "Pressed again it means running.");
        }

        [Test]
        public void AnotherWeaponBeginsAtTheHip()
        {
            Aim();
            Frame(new PlayerInput { SelectWeapon = WeaponSlot.Pistol });
            Play(default, 1f);
            Assert.AreEqual(WeaponSlot.Pistol, Me.Active);
            Assert.IsFalse(_sights.Up || Me.Aiming);
            Aim();
            Begin(WeaponId.Machete);
            Frame(Click);
            Play(default, 0.5f);
            Assert.IsFalse(_sights.Up || Me.Aiming, "A blade has no sights.");
        }

        [Test]
        public void WithARaisedHandAClickOnlyTakesTheHandDown()
        {
            var hold = new PlayerInput { Held = CommandButtons.Throw };
            (Me.Throwable, Me.Throwables) = (GearKind.Grenade, 1);
            Aim();
            Frame(new PlayerInput { Held = CommandButtons.Throw, Pressed = CommandButtons.Throw });
            Play(hold, 0.3f);
            Assert.IsTrue(_brain.RaisesThrow && !_sights.Up);
            PlayerInput click = Click;
            click.Held = CommandButtons.Throw;
            Frame(click);
            Play(hold, 0.2f);
            Assert.IsFalse(_brain.RaisesThrow || _sights.Up);
            Play(default, 0.2f);
            Assert.AreEqual(1, Me.Throwables, "Nothing was thrown.");
            Aim();
        }

        [Test]
        public void AMenuAndTheGroundEndIt()
        {
            Aim();
            Assert.AreEqual(CommandButtons.Aim, Frame(Click, blocked: true).Pressed, "The dead change the teammate they watch with it.");
            Play(default, 0.2f);
            Assert.IsFalse(_sights.Up || Me.Aiming);
            Aim();
            _match.Down(0);
            Play(default, 1f);
            Assert.AreEqual(LifeState.Downed, Me.Life);
            Assert.IsFalse(_sights.Up || Me.Aiming);
        }

        [Test]
        public void InARoomItLooksLikeNobodyOnceNothingIsTouched()
        {
            Aim();
            Play(default, PadRules.LatchSeconds + 1f);
            Assert.IsTrue(Me.Aiming, "Alone there is nobody to be replaced by.");
            _fades = true;
            Frame(new PlayerInput { Look = Vector2.right });
            Play(default, PadRules.LatchSeconds - 1f);
            Assert.IsTrue(Me.Aiming);
            Frame(new PlayerInput { Look = Vector2.right });
            Play(default, PadRules.LatchSeconds - 1f);
            Assert.IsTrue(Me.Aiming, "A look around is enough.");
            Play(default, 2f);
            Assert.IsFalse(_sights.Up || Me.Aiming);
        }

        [Test]
        public void TheTriggerOfAGamepadIsHeld()
        {
            Aim();
            var trigger = new PlayerInput { Held = CommandButtons.Aim };
            Play(trigger, 0.5f);
            Assert.IsTrue(Me.Aiming && !_sights.Up);
            Play(default, 0.2f);
            Assert.IsFalse(Me.Aiming);
        }
    }
}
