using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;

namespace GameZombie.Tests
{
    /// <summary>What is worn or drunk: how much a vest takes and how long a drink makes strong.</summary>
    public class VestAndDrinkTests
    {
        private MatchFixture _m;

        [SetUp]
        public void SetUp()
        {
            _m = FindKit.Match(null, 0, 1);
            _m.Place(0, Vector3.zero);
        }

        private ref SurvivorState Body => ref _m.Sim.Context.Survivors[0];

        // The vest --------------------------------------------------------------------------------------------------------

        [TestCase(100, 20, 90, 90)]
        [TestCase(100, 5, 97, 98, TestName = "AnOddPointGoesThrough")]
        [TestCase(3, 20, 83, 0, TestName = "TheLastPointsOfAVestAreAllItCanTake")]
        [TestCase(0, 20, 80, 0, TestName = "WithoutOneTheWholeBlowArrives")]
        public void AVestTakesHalfOfABlow(int armor, int blow, int health, int left)
        {
            Body.Armor = armor;
            _m.Hit(0, blow);
            Assert.AreEqual((health, left), (_m.S(0).Health, _m.S(0).Armor));
            _m.Ticks(1);
            Assert.AreEqual(100 - health, _m.Last(GameplayEventType.SurvivorDamaged).Amount, "What he really lost is told.");
        }

        [Test]
        public void ANewVestTakesAHundredPointsInAllAndThenNoMore()
        {
            Body.Armor = _m.Config.Gear.vestPoints;
            int blows = 0;
            for (; Body.Armor > 0 && blows < 50; blows++)
            {
                Body.Health = 100;
                _m.Hit(0, 20);
                Assert.AreEqual(90, _m.S(0).Health);
            }
            Assert.AreEqual(10, blows);
            _m.Hit(0, 20);
            Assert.AreEqual(70, _m.S(0).Health);
        }

        [Test]
        public void WithAVestSomebodyTakesTwiceAsManyBlowsBeforeHeFalls([Values(false, true)] bool vest)
        {
            Body.Armor = vest ? _m.Config.Gear.vestPoints : 0;
            int blows = 0;
            for (; _m.S(0).Life == LifeState.Healthy && blows < 50; blows++) _m.Hit(0, 20);
            Assert.AreEqual(vest ? 10 : 5, blows);
        }

        // The drink -------------------------------------------------------------------------------------------------------

        [Test]
        public void ADrinkMakesHimFasterForAWhile([Values(CommandButtons.None, CommandButtons.Sprint, CommandButtons.Crouch)] CommandButtons how)
        {
            _m.Config.Gear.drinkSeconds = 3f;
            _m.Brains[0].Command.Move = Vector2.up;
            _m.Hold(0, how);
            float Walked()
            {
                float before = _m.S(0).Position.z;
                _m.Seconds(1f);
                return _m.S(0).Position.z - before;
            }
            Walked();
            float usual = Walked();
            Body.BoostLeft = _m.Config.Gear.drinkSeconds;
            Walked();
            Assert.AreEqual(1.18f, Walked() / usual, 0.01f);
            _m.Seconds(1.5f);
            Assert.AreEqual((0f, 1f), (_m.S(0).BoostLeft, Mathf.Round(Walked() / usual * 100f) / 100f));
        }
    }
}
