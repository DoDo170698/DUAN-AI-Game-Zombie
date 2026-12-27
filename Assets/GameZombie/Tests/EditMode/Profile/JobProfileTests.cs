using System.Linq;
using GameZombie.Client;
using GameZombie.Sim;
using NUnit.Framework;

namespace GameZombie.Tests
{
    /// <summary>What the profile keeps of the jobs, and when a second card opens.</summary>
    public class JobProfileTests
    {
        [Test]
        public void TheJobsComeBackAndAnOlderFileIsAsGoodAsAny()
        {
            var profile = new PlayerProfile { lastJob = 4, lastSecond = true, lastDifficulty = 2 };
            (profile.jobWins[4], profile.wins[1]) = (2, 2);
            string json = profile.ToJson();
            PlayerProfile read = PlayerProfile.Parse(json, 0u, out bool complete);
            Assert.IsTrue(complete);
            CollectionAssert.AreEqual(profile.jobWins, read.jobWins);
            Assert.AreEqual((4, true, true, false), (read.lastJob, read.lastSecond, read.HasSecondCard(4), read.HasSecondCard(0)));

            string old = string.Join("\n", json.Split('\n').Where(line => !line.Contains("job") && !line.Contains("Job") && !line.Contains("lastSecond")));
            read = PlayerProfile.Parse(old, 0u, out complete);
            Assert.IsTrue(complete, "From before the jobs.");
            Assert.AreEqual((0, false, 2, 2, 0), (read.lastJob, read.lastSecond, read.wins[1], read.lastDifficulty, read.jobWins.Sum()));
        }

        [TestCase("\"lastJob\": 4", "\"lastJob\": 6")]
        [TestCase("\"lastJob\": 4", "\"lastJob\": -1")]
        [TestCase("\"lastSecond\": true", "\"lastSecond\": 7")]
        [TestCase("\"jobWins\": [0, 0, 0, 0, 2, 0]", "\"jobWins\": [0, x, 0, 0, 2]")]
        public void ABadValueCostsOnlyItself(string from, string to)
        {
            var profile = new PlayerProfile { lastJob = 4, lastSecond = true };
            (profile.jobWins[4], profile.wins[1]) = (2, 2);
            string json = profile.ToJson();
            StringAssert.Contains(from, json);
            PlayerProfile read = PlayerProfile.Parse(json.Replace(from, to), 0u, out bool complete);
            Assert.IsFalse(complete);
            Assert.AreEqual((2, 2), (read.wins[1], read.jobWins[4]));
            Assert.IsTrue(JobCards.IsSurvivor(read.lastJob));
        }

        [TestCase(true, true)]
        [TestCase(true, false)]
        [TestCase(false, true)]
        public void ARunWonInAJobOpensItsSecondCard(bool jobs, bool won)
        {
            var carry = RunCarry.Begin(3, RunVariant.Usual, 2);
            MatchFixture m = CardKit.Match(new MatchSetup { Carry = carry, HumanSurvivorId = 2 }, change: f => f.Config.Roguelite.jobs = jobs);
            m.Humans(2);
            m.Ticks(1);
            var tally = new MatchTally(m.Sim, RunStage.Of(carry), 2, 2);
            m.Sim.Context.Match.Phase = MatchPhase.Ended;
            m.Sim.Context.Match.Result = won ? MatchResult.Won : MatchResult.Lost;
            var profile = new PlayerProfile();
            tally.AddTo(profile);
            tally.AddTo(profile);
            Assert.AreEqual((won ? 1 : 0, won && jobs ? 1 : 0), (profile.wins[RunVariant.Normal], profile.jobWins.Sum()));
            Assert.AreEqual(won && jobs, profile.HasSecondCard(2));
        }
    }
}
