using System;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;

namespace GameZombie.Tests
{
    /// <summary>What the wave of the boss does to the feet of those it hits (BT-05).</summary>
    public class PushTests
    {
        private const float Size = 24f;

        private MatchFixture _m;
        private PushSystem _push;

        /// <summary>Only survivor 0 is alive.</summary>
        private void Start(Action<MatchFixture> change = null)
        {
            _m = SpecialKit.Match(change, 0);
            _push = new PushSystem(_m.Sim.Context);
        }

        private Vector3 Feet => _m.S(0).Position;

        private static Vector3 Level(Vector3 v) => new Vector3(v.x, 0f, v.z);

        [Test]
        public void HeFliesAsFarAsTheRuleSaysAndStops()
        {
            Start();
            BossConfig config = _m.Config.Boss;
            Assert.IsTrue(_push.Apply(0, Vector3.right * (config.wavePushDistance / config.wavePushSeconds), config.wavePushSeconds));
            Vector3 from = Feet;
            _m.Seconds(config.wavePushSeconds + 0.02f);
            Assert.AreEqual(config.wavePushDistance, Feet.x - from.x, 0.2f);
            Vector3 landed = Feet;
            _m.Seconds(1f);
            Assert.AreEqual(landed, Feet);
        }

        /// <summary>A rest of a rest of a step kept the card C06 from ever working again.</summary>
        [Test]
        public void NothingIsLeftOfAThrow()
        {
            Start();
            for (int i = 1; i <= 40; i++)
            {
                Assert.IsTrue(_push.Apply(0, (i % 2 == 0 ? Vector3.right : Vector3.left) * 9f, 0.05f + 0.013f * i));
                _m.Seconds(0.7f);
                Assert.AreEqual((0f, Vector3.zero), (_m.S(0).PushLeft, _m.S(0).Push), i.ToString());
            }
        }

        [Test]
        public void WhoeverGoesDownInTheAirDoesNotFlyOnWhenHeIsHelpedUp()
        {
            _m = SpecialKit.Match(null, 0, 1);
            _push = new PushSystem(_m.Sim.Context);
            _m.Place(1, Feet + new Vector3(0f, 0f, 1f));
            Assert.IsTrue(_push.Apply(0, Vector3.right * 10f, 0.4f));
            _m.Ticks(3);
            _m.Down(0);
            _m.Place(1, Feet + new Vector3(0f, 0f, 1f));
            _m.HoldInteract(1, InteractKind.Revive, 0);
            Vector3 fell = Feet;
            for (int i = 0; i < 600 && _m.S(0).Life != LifeState.Healthy; i++) _m.Ticks(1);
            Assert.AreEqual(LifeState.Healthy, _m.S(0).Life);
            _m.Seconds(0.5f);
            Assert.Less(HordeData.FlatDistance(fell, Feet), 0.5f);
        }

        [Test]
        public void HeLetsGoOfWhatHeWasHolding()
        {
            Start();
            _m.Hit(0, 60);
            _m.Sim.Context.Survivors[0].Medkits = 1;
            _m.Hold(0, CommandButtons.UseMedkit);
            _m.Seconds(0.5f);
            Assert.AreEqual(HoldAction.HealSelf, _m.S(0).Action);
            // Even where there is no room to fly.
            _m.World.Props.Add(new Bounds(Feet + new Vector3(1f, 0f, 0f), new Vector3(1.2f, 1f, 4f)));
            Assert.IsFalse(_push.Apply(0, Vector3.right * 10f, 0.4f));
            Assert.AreEqual(HoldAction.None, _m.S(0).Action);
        }

        [Test]
        public void NobodyIsThrownWhoLiesOnTheGroundOrIsProtected()
        {
            Start();
            _m.Sim.Context.Survivors[0].InvulnerableLeft = 1f;
            Assert.IsFalse(_push.Apply(0, Vector3.right * 10f, 0.4f));
            _m.Sim.Context.Survivors[0].InvulnerableLeft = 0f;
            _m.Place(1, Feet);
            Assert.IsFalse(_push.Apply(1, Vector3.right * 10f, 0.4f), "Dead.");
        }

        /// <summary>
        /// A yard full of low and high things. The motor of this test walks through the low ones, so it is the push itself that has
        /// to stop in front of them.
        /// </summary>
        [Test]
        public void TenThousandThrowsStayOnTheGroundAndOnThisSideOfTheWalls()
        {
            var random = new System.Random(7);
            float Next(float from, float to) => from + (float)random.NextDouble() * (to - from);
            Start(m =>
            {
                for (int i = 0; i < 14; i++)
                {
                    m.World.Props.Add(new Bounds(new Vector3(Next(-Size, Size), 0.4f, Next(-Size, Size)), new Vector3(Next(0.3f, 4f), 0.8f, Next(0.3f, 4f))));
                    m.World.Walls.Add(new Bounds(new Vector3(Next(-Size, Size), 1.5f, Next(-Size, Size)), new Vector3(Next(0.1f, 9f), 3f, Next(0.1f, 1f))));
                }
            });
            void AssertOnGround(Vector3 point, float beside)
            {
                if (!_m.World.TrySample(point, beside, out _)) Assert.Fail(point + " is off the ground.");
            }
            int flown = 0, cut = 0;
            for (int i = 0; i < 10000; i++)
            {
                Vector3 from = new Vector3(Next(-Size, Size), 0f, Next(-Size, Size));
                if (!_m.World.TrySample(from, 2f, out from)) continue;
                _m.Place(0, from);
                float angle = Next(0f, 2f * Mathf.PI);
                bool flies = _push.Apply(0, new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * 40f, 0.1f);
                if (flies) flown++;
                _m.Ticks(7);
                Vector3 to = Level(Feet);
                float length = HordeData.FlatDistance(from, to);
                if (length < 3.9f) cut++;
                Assert.LessOrEqual(length, 4.1f);
                Assert.AreEqual(0f, _m.S(0).PushLeft);
                // The ground ends 35 cm before a thing: on the way he may cut a corner of that, but never reach the thing itself.
                for (float way = 0f; way < length; way += 0.1f) AssertOnGround(Vector3.Lerp(from, to, way / length), 0.24f);
                AssertOnGround(to, 0.11f);
            }
            Assert.Greater(flown, 8000);
            Assert.Greater(cut, 1500, "Enough of them ended at something.");
        }
    }
}
