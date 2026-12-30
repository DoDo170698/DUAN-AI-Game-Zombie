using System.Collections.Generic;
using System.Linq;
using GameZombie.Sim;
using NUnit.Framework;

namespace GameZombie.Tests
{
    /// <summary>In the karaoke house nobody can step back, so fewer zombies come there.</summary>
    public class HouseCrowdTests
    {
        private static StageRules FirstStage(RoutePiece second)
        {
            var config = new RunConfig();
            for (ulong seed = 0; ; seed++)
            {
                Assert.Less(seed, 1000ul, "No run begins with " + second);
                if (RunPlanner.Stage(seed, 0, 0, config).Second == second) return new StageRules(new RunCarry { RunSeed = seed }, config);
            }
        }

        [Test]
        public void FewerComeInTheHouseAndTheUsualNumberOutsideIt()
        {
            float house = new RunConfig().houseCrowdScale;
            Assert.IsTrue(house > 0.4f && house < 1f, "fewer, and still a crowd: " + house);
            StageRules karaoke = FirstStage(RoutePiece.P07), street = FirstStage(RoutePiece.P04);
            Assert.AreEqual((1f, house, house), (karaoke.CrowdIn(0), karaoke.CrowdIn(1), karaoke.CrowdIn(2)), "the stand and the room belong to the second piece");
            Assert.AreEqual((1f, 1f, 1f), (street.CrowdIn(0), street.CrowdIn(1), street.CrowdIn(2)));
        }

        [Test]
        public void TheDirectorOrdersByThatNumber()
        {
            int Ordered(float crowd)
            {
                var director = new Director(new DirectorConfig(), new HoldoutConfig());
                var input = new DirectorInput { Dt = 0.5f, Match = MatchPhase.Advancing, HumanCount = 1, CrowdScale = crowd };
                var dice = new SimRandom(3, RandomStream.Director);
                var orders = new List<SpawnOrder>();
                for (int i = 0; i < 1200; i++, input.Elapsed += input.Dt) director.Tick(input, ref dice, orders);
                return orders.Sum(order => order.Count);
            }

            int usual = Ordered(1f), half = Ordered(0.5f);
            Assert.Greater(usual, 100);
            Assert.AreEqual(0.5f, half / (float)usual, 0.12f, half + " of " + usual);
        }
    }
}
