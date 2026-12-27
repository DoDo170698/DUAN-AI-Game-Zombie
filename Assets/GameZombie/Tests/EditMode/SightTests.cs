using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;

namespace GameZombie.Tests
{
    /// <summary>AC-17 and AC-14: nothing appears or vanishes before the eyes of a player, however little of it there is to see.</summary>
    public class SightTests
    {
        private const float Away = 43f, Screen = 42f;
        private static readonly Vector3 Feet = new Vector3(0f, 0f, Away);

        /// <summary>Only the player is there, at the origin, and looks north.</summary>
        private static MatchFixture Create(System.Action<MatchFixture> change = null)
        {
            var f = new MatchFixture(beforeStart: change);
            for (int id = 1; id < 6; id++) f.Kill(id);
            f.Ticks(1);
            return f;
        }

        /// <summary>A wall right before the body, from one side of the picture to the other, with one hole in it.</summary>
        private static MatchFixture BehindAHole(float left, float right, float bottom, float top) => Create(f =>
        {
            void Wall(float x0, float x1, float y0, float y1) => f.World.Walls.Add(new Bounds(
                new Vector3((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, Screen), new Vector3(x1 - x0, y1 - y0, 0.2f)));
            Wall(-60f, left, 0f, 4f);
            Wall(right, 60f, 0f, 4f);
            Wall(left, right, top, 4f);
            if (bottom > 0f) Wall(left, right, 0f, bottom);
        });

        // A slit beside the middle, one at the edge of the body, a gap like the one under a car, and one above a counter.
        [TestCase(0.12f, 0.24f, 0f, 1.3f)]
        [TestCase(-0.24f, -0.12f, 0f, 1.3f)]
        [TestCase(-3f, 3f, 0.22f, 0.36f)]
        [TestCase(-3f, 3f, 0.8f, 0.95f)]
        public void AC17_ABodyBehindASmallHoleIsNoticed(float left, float right, float bottom, float top)
        {
            MatchFixture f = BehindAHole(left, right, bottom, top);
            Assert.IsFalse(VisibilityCheck.AnyoneSees(f.Sim, f.World, Feet), "The few points of the quick look miss it.");
            Assert.IsTrue(VisibilityCheck.AnyoneNotices(f.Sim.Context, Feet));
        }

        [Test]
        public void AC17_WhatIsCoveredCompletelyIsNotNoticed()
        {
            // The hole is beside the body, or as high as nobody is.
            foreach (MatchFixture f in new[] { BehindAHole(0.4f, 1f, 0f, 2f), BehindAHole(-3f, 3f, 1.9f, 2.5f) })
                Assert.IsFalse(VisibilityCheck.AnyoneNotices(f.Sim.Context, Feet));
        }

        /// <summary>His picture is 54 degrees wide to each side, and 10 more are kept free anyway.</summary>
        [TestCase(0f, 0, 62f, true)]
        [TestCase(0f, 0, 68f, false)]
        [TestCase(5f, 0, 72f, true)]
        [TestCase(5f, 0, 80f, false)]
        // On another machine he sees it later, and until then he turns on.
        [TestCase(2f, 12, 88f, true)]
        [TestCase(2f, 12, 100f, false)]
        [TestCase(0f, 12, 68f, false)]
        public void AC17_WhoeverTurnsAroundSeesMore(float turnPerTick, int pictureAge, float beside, bool noticed)
        {
            MatchFixture f = Create();
            f.Sim.Context.Runtime[0].TurnPerTick = turnPerTick;
            f.Sim.Context.Runtime[0].PictureAge = pictureAge;
            Assert.AreEqual(noticed, VisibilityCheck.AnyoneNotices(f.Sim.Context, Quaternion.Euler(0f, beside, 0f) * Feet));
        }

        [Test]
        public void AC17_TheTurnOfTheViewIsMeasuredAndForgotten()
        {
            MatchFixture f = Create();
            for (int i = 0; i < 10; i++)
            {
                f.Brains[0].Command.Yaw += 6f;
                f.Ticks(1);
            }
            Assert.AreEqual(6f, f.Sim.Context.Runtime[0].TurnPerTick, 0.01f);
            f.Seconds(1f);
            Assert.Less(f.Sim.Context.Runtime[0].TurnPerTick, 0.1f);
        }

        [Test]
        public void AC17_WhoeverWalksOnWhileHisPictureIsOldIsAskedThereToo()
        {
            // Behind the end of a wall: hidden from here, open two metres further on.
            MatchFixture f = Create(m => m.World.Walls.Add(new Bounds(new Vector3(-10f, 2f, 5f), new Vector3(21f, 4f, 0.2f))));
            Vector3 body = new Vector3(0f, 0f, 12f);
            Assert.IsFalse(VisibilityCheck.AnyoneNotices(f.Sim.Context, body));
            f.Sim.Context.Survivors[0].Velocity = new Vector3(5f, 0f, 0f);
            Assert.IsFalse(VisibilityCheck.AnyoneNotices(f.Sim.Context, body), "On his own machine the picture is not old.");
            f.Sim.Context.Runtime[0].PictureAge = 24;
            Assert.IsTrue(VisibilityCheck.AnyoneNotices(f.Sim.Context, body));
        }

        [Test]
        public void AC14_AnotherPlayerDoesNotSeeALostBotComeBackEither()
        {
            const int Bot = 5, Watcher = 1;
            var f = new MatchFixture();
            f.Sim.SetBrain(Bot, null);
            f.Brains[Watcher] = new ScriptedBrain { Human = true };
            f.Sim.SetBrain(Watcher, f.Brains[Watcher]);
            for (int id = 2; id < 5; id++) f.Kill(id);
            // He has the first player and everything around him in his picture.
            f.Place(Watcher, new Vector3(0f, 0f, -30f));
            f.Ticks(1);
            Vector3 cell = new Vector3(-80f, 0f, 0f);
            f.Place(Bot, cell);
            foreach (Vector3 side in new[] { Vector3.left, Vector3.right, Vector3.forward, Vector3.back })
                f.World.Walls.Add(new Bounds(cell + side * 2f + Vector3.up * 2f, new Vector3(side.x == 0f ? 5f : 0.5f, 4f, side.z == 0f ? 5f : 0.5f)));
            f.Seconds(20f);
            Assert.AreEqual(0, f.Count(GameplayEventType.BotWarped));
            f.Brains[Watcher].Command.Yaw = 180f;
            f.Seconds(2f);
            Vector3 place = f.Last(GameplayEventType.BotWarped).Position;
            Assert.IsFalse(VisibilityCheck.Sees(f.Sim, f.World, 0, place) || VisibilityCheck.Sees(f.Sim, f.World, Watcher, place));
        }
    }
}
