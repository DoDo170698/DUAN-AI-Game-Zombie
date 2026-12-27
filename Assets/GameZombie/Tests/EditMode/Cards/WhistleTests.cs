using System.Linq;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;

namespace GameZombie.Tests
{
    public class WhistleTests
    {
        private const byte Scream = 255;

        private static NoiseEvent[] Voices(MatchFixture m) => m.Horde.Heard.Where(n => n.Kind == NoiseKind.Voice).ToArray();

        [TestCase(false)]
        [TestCase(true)]
        public void RT08_TheWhistleIsAShoutForThoseWithoutAMicrophone(bool roguelite)
        {
            MatchFixture shout = CardKit.Match(change: f => f.Config.Roguelite.enabled = roguelite);
            shout.Brains[0].Command.Voice = Scream;
            shout.Seconds(0.3f);
            MatchFixture whistle = CardKit.Match(change: f => f.Config.Roguelite.enabled = roguelite);
            whistle.Hold(0, CommandButtons.Whistle);
            whistle.Seconds(0.3f);
            Assert.AreEqual(Voices(shout).Single(), Voices(whistle).Single());
            Assert.AreEqual((28f, 0), (Voices(whistle)[0].Radius, Voices(whistle)[0].SourceSurvivorId));
            Assert.AreEqual(1, whistle.Count(GameplayEventType.WhistleBlown));
            Assert.AreEqual(28f, whistle.Last(GameplayEventType.WhistleBlown).Value);
        }

        [Test]
        public void RT08_ZombiesComeForBothInTheSameWay()
        {
            uint HeardAt(bool whistle)
            {
                MatchFixture m = CardKit.Match(realHorde: true, change: f => f.Config.Roguelite.enabled = false);
                m.Ticks(1);
                int slot = m.Spawn(new Vector3(0f, 0f, -26f), yaw: 180f);
                m.Ticks(30);
                Assert.AreEqual(0, m.Count(GameplayEventType.ZombieAlerted));
                if (whistle) m.Hold(0, CommandButtons.Whistle);
                else m.Brains[0].Command.Voice = Scream;
                m.Seconds(1f);
                GameplayEvent heard = m.Log.First(e => e.Type == GameplayEventType.ZombieAlerted);
                Assert.AreEqual(((byte)NoiseKind.Voice, 0, slot), (heard.Param, heard.ActorId, heard.TargetId));
                Assert.GreaterOrEqual(m.S(0).Stats.ZombiesLured, 1);
                Assert.AreNotEqual(ZombieMode.Idle, m.Z(slot).Mode);
                return heard.Tick;
            }
            // A word needs a moment to be a shout; the whistle does not.
            Assert.LessOrEqual(HeardAt(true), HeardAt(false));
        }

        [Test]
        public void RT08_OnceEveryThreeSecondsAndOncePerPress()
        {
            MatchFixture m = CardKit.Match();
            m.Hold(0, CommandButtons.Whistle);
            m.Seconds(10f);
            Assert.AreEqual(1, m.Count(GameplayEventType.WhistleBlown), "Holding the key is one press.");
            m.Release(0);
            m.Hold(0, CommandButtons.Whistle);
            m.Ticks(1);
            Assert.AreEqual(2, m.Count(GameplayEventType.WhistleBlown));
            Assert.AreEqual(3f, m.Hand(0).WhistleCooldownLeft, 0.001f);
            m.Release(0);
            m.Seconds(1f);
            m.Hold(0, CommandButtons.Whistle);
            m.Ticks(2);
            m.Release(0);
            Assert.AreEqual(2, m.Count(GameplayEventType.WhistleBlown), "Too early.");
            m.Hold(0, CommandButtons.Whistle);
            m.Seconds(2f);
            Assert.AreEqual(3, m.Count(GameplayEventType.WhistleBlown), "Held until it was ready again.");
        }

        [Test]
        public void TheDownedCanCallForHelpAndTheDeadCannot()
        {
            MatchFixture m = CardKit.Match();
            m.Down(1);
            m.Kill(2);
            m.Hold(1, CommandButtons.Whistle);
            m.Hold(2, CommandButtons.Whistle);
            m.Ticks(2);
            Assert.AreEqual(1, m.Count(GameplayEventType.WhistleBlown));
            Assert.AreEqual(1, m.Last(GameplayEventType.WhistleBlown).ActorId);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void C01_TheNoiseDrawsZombiesOntoItsOwner(bool byVoice)
        {
            MatchFixture m = CardKit.Calm();
            m.Horde.Lured = 7;
            void Call(int id)
            {
                if (byVoice) m.Brains[id].Command.Voice = Scream;
                else m.Hold(id, CommandButtons.Whistle);
                m.Seconds(0.3f);
                m.Brains[id].Command.Voice = 0;
                m.Release(id);
            }
            m.Sim.SetBrain(1, m.Brains[1] = new ScriptedBrain { Human = true });
            Call(1);
            Assert.AreEqual(0, m.Horde.LureCalls, "Only noise without the card.");
            m.Give(0, CardId.C01);
            Call(0);
            Assert.AreEqual((1, 25f, 4f), (m.Horde.LureCalls, m.Horde.LureRadius, m.Horde.LureSeconds));
            GameplayEvent lure = m.Last(GameplayEventType.LureStarted);
            Assert.AreEqual((0, 7, 4f), (lure.ActorId, lure.Amount, lure.Value));
            Assert.AreEqual(7, m.S(0).Stats.ZombiesLured);
            Assert.IsTrue(CardRules.IsActiveNow(m.Sim, 0, CardId.C01));
            m.Seconds(4f);
            Assert.IsFalse(CardRules.IsActiveNow(m.Sim, 0, CardId.C01));
        }

        [Test]
        public void C01_Limit_OnceInTwentySecondsWhileTheWhistleGoesOn()
        {
            MatchFixture m = CardKit.Calm();
            m.Give(0, CardId.C01);
            m.Horde.Lured = 3;
            for (int press = 0; press < 6; press++)
            {
                m.Hold(0, CommandButtons.Whistle);
                m.Seconds(3.2f);
                m.Release(0);
            }
            Assert.AreEqual((6, 1), (m.Count(GameplayEventType.WhistleBlown), m.Count(GameplayEventType.LureStarted)));
            m.Seconds(1f);
            m.Hold(0, CommandButtons.Whistle);
            m.Ticks(1);
            Assert.AreEqual(2, m.Count(GameplayEventType.LureStarted));
        }

        [Test]
        public void C01_WithNobodyAroundTheCardStaysReady()
        {
            MatchFixture m = CardKit.Calm();
            m.Give(0, CardId.C01);
            m.Hold(0, CommandButtons.Whistle);
            m.Ticks(1);
            Assert.AreEqual((1, 0, 0f), (m.Horde.LureCalls, m.Count(GameplayEventType.LureStarted), m.Hand(0).LureCooldownLeft));
        }
    }
}
