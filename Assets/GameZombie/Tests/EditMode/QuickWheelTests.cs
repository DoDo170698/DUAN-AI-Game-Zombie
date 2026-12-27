using GameZombie.Client;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;

namespace GameZombie.Tests
{
    /// <summary>The wheel of words under the hands of the player, without any drawing.</summary>
    public class QuickWheelTests
    {
        private const float Frame = 1f / 60f, Rest = 2f;
        private QuickWheelLogic _wheel;

        [SetUp] public void SetUp() => _wheel = new QuickWheelLogic();

        private QuickWord Step(bool held, Vector2 mouse = default, Vector2 stick = default, bool allowed = true, float dt = Frame) =>
            _wheel.Update(new PlayerInput { WordsHeld = held, Point = mouse, Stick = stick, Look = mouse + stick }, allowed, Rest, dt);

        private static Vector2 Way(float degrees) => new Vector2(Mathf.Sin(degrees * Mathf.Deg2Rad), Mathf.Cos(degrees * Mathf.Deg2Rad));

        [Test]
        public void TheMouseChoosesAndLettingGoSaysIt()
        {
            for (int place = 0; place < QuickWords.Count; place++)
            {
                SetUp();
                Assert.AreEqual(QuickWord.None, Step(true));
                Assert.IsTrue(_wheel.IsOpen);
                Step(true, Way(45f * place) * 4f);
                Assert.AreEqual(QuickWords.At(place), _wheel.Choice);
                Assert.AreEqual(QuickWords.At(place), Step(false));
                Assert.IsFalse(_wheel.IsOpen);
                Assert.AreEqual(QuickWord.None, Step(false), "Once.");
            }
        }

        [Test]
        public void InTheMiddleNothingIsSaid()
        {
            Step(true);
            Assert.AreEqual(QuickWord.None, Step(false), "A tap.");
            Step(true, Vector2.up * 6f);
            Assert.AreEqual(QuickWord.Go, _wheel.Choice);
            Step(true, -Vector2.up * 5f);
            Assert.AreEqual(QuickWord.None, _wheel.Choice, "Back again.");
            Assert.AreEqual(QuickWord.None, Step(false));
        }

        [Test]
        public void HoweverFarTheMouseWentItIsAFlickToTheOtherSide()
        {
            Step(true, Vector2.up * 500f);
            Step(true, -Vector2.up * QuickWheelLogic.Reach * 1.5f);
            Assert.AreEqual(QuickWord.Medkit, _wheel.Choice);
        }

        [Test]
        public void AtTheBorderOfTwoWordsItDoesNotFlicker()
        {
            Step(true, Way(10f) * 8f);
            Step(true, stick: Way(24f));
            Assert.AreEqual(QuickWord.Go, _wheel.Choice);
            Step(true, stick: Way(30f));
            Assert.AreEqual(QuickWord.Wait, _wheel.Choice);
            Step(true, stick: Way(21f));
            Assert.AreEqual(QuickWord.Wait, _wheel.Choice);
        }

        [Test]
        public void TheStickMaySpringBackFirstButNotForLong()
        {
            Step(true, stick: Vector2.right);
            Assert.AreEqual(QuickWord.Follow, _wheel.Choice);
            for (float t = 0f; t < 0.2f; t += Frame) Step(true);
            Assert.AreEqual(QuickWord.Follow, Step(false));
            SetUp();
            Step(true, stick: Vector2.right);
            for (float t = 0f; t < 0.5f; t += Frame) Step(true);
            Assert.AreEqual(QuickWord.None, Step(false), "The way out without a word.");
        }

        /// <summary>The view stands still while the wheel is open, and does not jump when the stick is still out afterwards.</summary>
        [Test]
        public void TheViewDoesNotTurnWithTheWheel()
        {
            Vector2 Left(Vector2 mouse, Vector2 stick) => _wheel.Look(new PlayerInput { Point = mouse, Stick = stick, Look = mouse + stick });
            Assert.AreEqual(new Vector2(3f, 1f), Left(new Vector2(3f, 0f), Vector2.up));
            Step(true, stick: Vector2.up);
            Assert.AreEqual(Vector2.zero, Left(new Vector2(3f, 0f), Vector2.up));
            Step(false, stick: Vector2.up);
            Assert.AreEqual(new Vector2(3f, 0f), Left(new Vector2(3f, 0f), Vector2.up), "Only the mouse.");
            Step(false);
            Step(false, stick: Vector2.up);
            Assert.AreEqual(Vector2.up, Left(Vector2.zero, Vector2.up));
        }

        [Test]
        public void TwoSecondsBetweenTwoWords()
        {
            Step(true, Vector2.up * 8f);
            Assert.AreEqual(QuickWord.Go, Step(false));
            Step(true, -Vector2.up * 8f);
            Assert.IsTrue(_wheel.IsOpen && _wheel.Rest > 0f);
            Assert.AreEqual(QuickWord.None, Step(false));
            Step(false, dt: 2.2f);
            Step(true, -Vector2.up * 8f);
            Assert.AreEqual(QuickWord.Medkit, Step(false));
        }

        /// <summary>Esc, a menu, the cards, a fall: no word, and the key that is still down does not open it again.</summary>
        [Test]
        public void WhateverClosesItSaysNothing()
        {
            Step(true, Vector2.up * 8f);
            Assert.AreEqual(QuickWord.None, Step(true, allowed: false));
            Assert.IsFalse(_wheel.IsOpen);
            Step(true, Vector2.up * 8f);
            Assert.IsFalse(_wheel.IsOpen, "The key has to be let go first.");
            Assert.AreEqual(QuickWord.None, Step(false));
            Step(true, Vector2.up * 8f);
            Assert.IsTrue(_wheel.IsOpen);
            _wheel.Cancel();
            Assert.AreEqual(QuickWord.None, Step(true, Vector2.up * 8f));
            Assert.IsFalse(_wheel.IsOpen);
            Assert.AreEqual(QuickWord.None, Step(false));
        }

        [Test]
        public void AWordWaitsForTheNextStepHoweverManyFramesThereAre()
        {
            MatchFixture m = CardKit.Calm();
            var brain = new HumanBrain(0f, 0f);
            m.Sim.SetBrain(0, brain);
            Step(true, Vector2.up * 8f);
            // At 240 frames a second there are three more of them before the match asks.
            for (int frame = 0; frame < 4; frame++) brain.Say(Step(false, dt: 1f / 240f));
            m.Ticks(1);
            Assert.AreEqual(QuickWord.Go, m.Sim.Context.Runtime[0].Command.Word);
            for (int frame = 0; frame < 8; frame++) brain.Say(Step(false, dt: 1f / 240f));
            m.Ticks(2);
            Assert.AreEqual(1, m.Count(GameplayEventType.QuickWordSaid));
        }

        [Test]
        public void TheBrainSaysAWordOnce()
        {
            MatchFixture m = CardKit.Calm();
            var brain = new HumanBrain(0f, 0f);
            m.Sim.SetBrain(0, brain);
            brain.Say(QuickWord.Thanks);
            m.Ticks(1);
            Assert.AreEqual(QuickWord.Thanks, m.Sim.Context.Runtime[0].Command.Word);
            m.Ticks(1);
            Assert.AreEqual(QuickWord.None, m.Sim.Context.Runtime[0].Command.Word);
            brain.Say(QuickWord.Thanks);
            brain.Blocked = true;
            m.Ticks(1);
            Assert.AreEqual(QuickWord.None, m.Sim.Context.Runtime[0].Command.Word, "A menu came first.");
            brain.Say(QuickWord.Thanks);
            m.Ticks(1);
            Assert.AreEqual(1, m.Count(GameplayEventType.QuickWordSaid));
        }
    }
}
