using System.Linq;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;

namespace GameZombie.Tests
{
    /// <summary>The wheel of words in the match: what is heard of it, and what bots do about it (04-game-design.md section 4.1).</summary>
    public class QuickWordTests
    {
        private MatchFixture _m;

        /// <summary>Survivor 0 is a player at the origin, the listed ones are bots at their places, and everybody else is parked far away.</summary>
        private void Field(params (int Id, Vector3 Place)[] bots)
        {
            _m = new MatchFixture(new MatchSetup { Seed = 1, HumanPrimary = WeaponId.Rifle });
            for (int id = 1; id < 6; id++)
            {
                int at = System.Array.FindIndex(bots, b => b.Id == id);
                if (at >= 0) _m.Sim.SetBrain(id, null);
                _m.Place(id, at >= 0 ? bots[at].Place : new Vector3(-150f - id * 5f, 0f, -150f));
            }
            _m.Place(0, Vector3.zero);
            _m.Ticks(1);
        }

        private void Say(QuickWord word, int id = 0)
        {
            _m.Brains[id].Command.Word = word;
            _m.Ticks(1);
            _m.Brains[id].Command.Word = QuickWord.None;
            _m.Ticks(1);
        }

        private QuickWord Order(int id) => _m.Sim.Bots.Orders.Of(id);
        private float Far(int id, Vector3 from) => HordeData.FlatDistance(_m.S(id).Position, from);

        // The word itself --------------------------------------------------------------------------------

        [Test]
        public void AWordIsSaidOnceHoweverLongItIsHeldAndIsAWhisperToTheZombies()
        {
            Field();
            _m.Horde.Heard.Clear();
            _m.Brains[0].Command.Word = QuickWord.Careful;
            _m.Seconds(5f);
            Assert.AreEqual(1, _m.Count(GameplayEventType.QuickWordSaid));
            GameplayEvent said = _m.Last(GameplayEventType.QuickWordSaid);
            Assert.AreEqual((0, (byte)QuickWord.Careful, 8f), (said.ActorId, said.Param, said.Value));
            NoiseEvent[] voices = _m.Horde.Heard.Where(n => n.Kind == NoiseKind.Voice).ToArray();
            Assert.AreEqual(1, voices.Length);
            Assert.AreEqual((0, 8f), (voices[0].SourceSurvivorId, voices[0].Radius));
        }

        [Test]
        public void WhoeverFloodsTheMatchIsHeardEveryTwoSeconds()
        {
            Field();
            for (int tick = 0; tick < 10 * SimTime.TicksPerSecond; tick++)
            {
                _m.Brains[0].Command.Word = (QuickWord)(tick % 9);
                _m.Ticks(1);
            }
            Assert.AreEqual(5, _m.Count(GameplayEventType.QuickWordSaid));
        }

        [Test]
        public void OnlyAPlayerOnHisFeetSaysOneOfTheEight()
        {
            Field((1, new Vector3(4f, 0f, 0f)));
            foreach (byte wrong in new byte[] { 9, 15, 255 })
            {
                Say((QuickWord)wrong);
                _m.Seconds(2.1f);
            }
            Assert.AreEqual(0, _m.Count(GameplayEventType.QuickWordSaid), "There are eight.");
            _m.Brains[2].Command.Word = QuickWord.Go;
            _m.Ticks(2);
            Assert.AreEqual(0, _m.Count(GameplayEventType.QuickWordSaid), "Not a person.");
            _m.Down(0);
            Say(QuickWord.Follow);
            Assert.AreEqual(0, _m.Count(GameplayEventType.QuickWordSaid), "On the ground there is the call for help.");
        }

        /// <summary>A word around the press of the mark is a word like any other (section 4.2).</summary>
        [Test]
        public void AWordTurnsAMarkIntoACall()
        {
            Field();
            int slot = _m.Horde.Add(new Vector3(0f, 0f, 20f));
            Assert.GreaterOrEqual(slot, 0);
            _m.Hold(0, CommandButtons.Mark);
            Say(QuickWord.Careful);
            Assert.IsTrue(_m.Sim.Marks.Of(0).Called);
        }

        // Follow me ---------------------------------------------------------------------------------------

        [Test]
        public void FollowMeGathersThemForTenSeconds()
        {
            Field((1, new Vector3(12f, 0f, 4f)), (2, new Vector3(-9f, 0f, -11f)), (3, new Vector3(3f, 0f, 14f)));
            Say(QuickWord.Follow);
            Assert.AreEqual((QuickWord.Follow, QuickWord.Follow, QuickWord.Follow), (Order(1), Order(2), Order(3)));
            _m.Seconds(5f);
            for (int id = 1; id <= 3; id++) Assert.Less(Far(id, _m.S(0).Position), 4.2f, "Bot " + id);
            _m.Seconds(4.8f);
            Assert.AreEqual(QuickWord.Follow, Order(1));
            _m.Seconds(0.4f);
            Assert.AreEqual(QuickWord.None, Order(1));
        }

        [Test]
        public void TheyGoWithHimWhileHeWalks()
        {
            Field((1, new Vector3(5f, 0f, 0f)), (2, new Vector3(0f, 0f, 6f)));
            Say(QuickWord.Follow);
            _m.Brains[0].Command.Move = Vector2.up;
            for (int i = 0; i < 6; i++)
            {
                _m.Seconds(1f);
                if (i > 1) for (int id = 1; id <= 2; id++) Assert.Less(Far(id, _m.S(0).Position), 7f, "Bot " + id + " after " + i);
            }
        }

        [Test]
        public void OnlyThoseWhoHearItCome()
        {
            Field((1, new Vector3(15.5f, 0f, 0f)), (2, new Vector3(16.5f, 0f, 0f)));
            Say(QuickWord.Follow);
            Assert.AreEqual((QuickWord.Follow, QuickWord.None), (Order(1), Order(2)));
        }

        // Wait --------------------------------------------------------------------------------------------

        [Test]
        public void WhoIsToldToWaitStaysWhileThePlayerGoesOn()
        {
            var place = new Vector3(4f, 0f, 1f);
            Field((1, place));
            Say(QuickWord.Wait);
            _m.Place(0, new Vector3(0f, 0f, 16f));
            for (int i = 0; i < 9; i++)
            {
                _m.Seconds(1f);
                Assert.Less(Far(1, place), 1.2f, "After " + i);
            }
            _m.Seconds(6f);
            Assert.AreEqual(QuickWord.None, Order(1));
            Assert.Less(Far(1, _m.S(0).Position), 9f, "Then it comes after him.");
        }

        [Test]
        public void LetsGoEndsTheWaiting()
        {
            Field((1, new Vector3(4f, 0f, 1f)));
            Say(QuickWord.Wait);
            _m.Seconds(2.1f);
            Assert.AreEqual(QuickWord.Wait, Order(1));
            Say(QuickWord.Go);
            Assert.AreEqual(QuickWord.None, Order(1));
        }

        [Test]
        public void HeMayNotLeaveThemBehind()
        {
            Field((1, new Vector3(4f, 0f, 1f)));
            Say(QuickWord.Wait);
            _m.Place(0, new Vector3(0f, 0f, 32f));
            _m.Ticks(2);
            Assert.AreEqual(QuickWord.None, Order(1), "Beyond the leash.");
        }

        [Test]
        public void WhoWaitsGoesOnShooting()
        {
            Field((1, new Vector3(4f, 0f, 1f)));
            Say(QuickWord.Wait);
            _m.Horde.Add(new Vector3(4f, 0f, 12f));
            _m.Seconds(4f);
            Assert.IsTrue(_m.Log.Any(e => e.Type == GameplayEventType.ShotFired && e.ActorId == 1));
        }

        [Test]
        public void ABadlyHurtBotDoesNotWaitToBeEaten()
        {
            Field((1, new Vector3(4f, 0f, 1f)));
            Say(QuickWord.Wait);
            _m.Hit(1, 70);
            _m.Seconds(1f);
            Assert.AreEqual(QuickWord.Wait, Order(1), "Nobody is near.");
            _m.Horde.Add(new Vector3(4f, 0f, 2.5f));
            _m.Seconds(0.6f);
            Assert.AreEqual(QuickWord.None, Order(1));
        }

        // A medkit ----------------------------------------------------------------------------------------

        [Test]
        public void TheNearestWithAMedkitComesToBandage()
        {
            Field((1, new Vector3(12f, 0f, 0f)), (2, new Vector3(4f, 0f, 0f)), (3, new Vector3(-9f, 0f, 0f)));
            _m.Sim.Context.Survivors[2].Medkits = 0;
            _m.Sim.Context.Survivors[0].Medkits = 0;
            _m.Hit(0, 50);
            Say(QuickWord.Medkit);
            Assert.AreEqual((QuickWord.None, QuickWord.None, QuickWord.Medkit), (Order(1), Order(2), Order(3)));
            _m.Seconds(8f);
            GameplayEvent healed = _m.Last(GameplayEventType.Healed);
            Assert.AreEqual((3, 0), (healed.ActorId, healed.TargetId));
            Assert.AreEqual((0, 1), (_m.S(3).Medkits, _m.S(1).Medkits));
            Assert.AreEqual(QuickWord.None, Order(3));
        }

        [Test]
        public void NobodyWastesAMedkit()
        {
            Field((1, new Vector3(5f, 0f, 0f)));
            _m.Hit(0, 35);
            Say(QuickWord.Medkit);
            Assert.AreEqual(QuickWord.None, Order(1), "65 is not below 60.");
            _m.Seconds(3f);
            _m.Hit(0, 10);
            Say(QuickWord.Medkit);
            Assert.AreEqual(QuickWord.Medkit, Order(1));
            _m.Sim.Context.Survivors[0].Health = 90;
            _m.Ticks(1);
            Assert.AreEqual(QuickWord.None, Order(1), "Somebody else was faster.");
        }

        // What is more important ----------------------------------------------------------------------------

        [TestCase(QuickWord.Follow)]
        [TestCase(QuickWord.Wait)]
        [TestCase(QuickWord.Medkit)]
        public void SomebodyOnTheGroundEndsEveryOrder(QuickWord word)
        {
            Field((1, new Vector3(4f, 0f, 1f)), (2, new Vector3(-4f, 0f, 1f)), (3, new Vector3(0f, 0f, 9f)));
            _m.Hit(0, 50);
            Say(word);
            Assert.IsTrue(Enumerable.Range(1, 3).Any(id => Order(id) == word));
            _m.Down(3);
            _m.Ticks(1);
            Assert.IsTrue(Enumerable.Range(1, 3).All(id => Order(id) == QuickWord.None));
            _m.Seconds(2.1f);
            Say(word);
            Assert.IsTrue(Enumerable.Range(1, 3).All(id => Order(id) == QuickWord.None), "Nor does a new one begin.");
            _m.Seconds(8f);
            Assert.AreEqual(LifeState.Healthy, _m.S(3).Life, "They have helped him instead.");
        }

        [Test]
        public void WhoLeavesTakesHisOrdersWithHim()
        {
            Field((1, new Vector3(4f, 0f, 1f)));
            Say(QuickWord.Wait);
            _m.Sim.SetBrain(0, null);
            _m.Ticks(1);
            Assert.AreEqual(QuickWord.None, Order(1));
        }

        /// <summary>The boss needs all of them.</summary>
        [Test]
        public void TheBossEndsEveryOrder()
        {
            BossStage stage = BossStage.WithHim(new Vector3(0f, 0f, 70f));
            _m = stage.M;
            _m.Sim.SetBrain(1, null);
            _m.Place(1, _m.S(0).Position + new Vector3(3f, 0f, 0f));
            _m.Seconds(1f);
            Assert.IsTrue(_m.Sim.Bots.Boss.Fights);
            Say(QuickWord.Wait);
            Assert.AreEqual(1, _m.Count(GameplayEventType.QuickWordSaid));
            Assert.AreEqual(QuickWord.None, Order(1));
        }

        /// <summary>Said once every few seconds by nobody in particular, it changes nobody's life for the worse.</summary>
        [Test]
        public void AWholeMatchOfOrdersThrowsNothing()
        {
            Field((1, new Vector3(4f, 0f, 1f)), (2, new Vector3(-4f, 0f, 1f)), (3, new Vector3(0f, 0f, 9f)), (4, new Vector3(2f, 0f, -6f)), (5, new Vector3(-6f, 0f, -6f)));
            var random = new SimRandom(3, RandomStream.Bot);
            for (int i = 0; i < 60; i++)
            {
                _m.Brains[0].Command.Move = new Vector2(random.Range(-1f, 1f), random.Range(-1f, 1f));
                if (i % 5 == 0) _m.Horde.Add(_m.S(0).Position + new Vector3(random.Range(-15f, 15f), 0f, 15f));
                if (i % 9 == 0) _m.Hit(random.Range(0, 6), random.Range(5, 40));
                Say(QuickWords.At(i % QuickWords.Count));
                _m.Seconds(2f);
            }
            Assert.Greater(_m.Count(GameplayEventType.QuickWordSaid), 40);
        }
    }
}
