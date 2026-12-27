using System.Linq;
using GameZombie.Sim;
using NUnit.Framework;

namespace GameZombie.Tests
{
    public class TeamVoteTests
    {
        private static ushort Votes(params int[] places)
        {
            ushort votes = 0;
            for (int id = 0; id < places.Length; id++) votes = TeamVote.With(votes, id, places[id]);
            return votes;
        }

        [Test]
        public void TheHostBreaksATieHeIsPartOfAndTheDiceAnyOther()
        {
            Assert.AreEqual(1, TeamVote.Winner(Votes(0, 1, 1), 2, 0, RunPlanner.Dice(1, 1)));
            Assert.AreEqual(1, TeamVote.Winner(Votes(0, 1), 2, 1, RunPlanner.Dice(1, 1)));
            Assert.AreEqual(0, TeamVote.Winner(Votes(0, 1), 2, 0, RunPlanner.Dice(1, 1)));
            int[] won = new int[3];
            for (ulong seed = 0; seed < 3000; seed++) won[TeamVote.Winner(Votes(-1, 0, 1), 2, 0, RunPlanner.Dice(seed, 1))]++;
            Assert.AreEqual(0, won[2], "There are only two roads.");
            Assert.AreEqual(1500f, won[0], 120f);
        }

        [Test]
        public void TheClockRunsFromTheFirstVote()
        {
            var match = new MatchFixture();
            match.Humans(0, 1);
            ushort votes = 0;
            float left = -1f;
            VoteResult Tick(float dt = 1f) => TeamVote.Tick(match.Sim, ref votes, ref left, 20f, dt);
            Assert.AreEqual((VoteResult.Waiting, -1f), (Tick(), left));
            votes = Votes(1);
            Assert.AreEqual((VoteResult.Waiting, 20f), (Tick(), left));
            for (int i = 0; i < 19; i++) Assert.AreEqual(VoteResult.Waiting, Tick());
            Assert.AreEqual(VoteResult.Closed, Tick());
            votes = Votes(-1, -1, 1);
            Assert.AreEqual((VoteResult.Waiting, 0), (Tick(), (int)votes), "A bot has no vote.");
            votes = Votes(0, 1);
            Assert.AreEqual(VoteResult.Closed, Tick());
            votes = Votes(0);
            match.Kill(1);
            Assert.AreEqual(VoteResult.Closed, Tick(), "Nobody waits for the dead.");
            match.Humans();
            Assert.AreEqual(VoteResult.NoVoters, Tick());
        }

        /// <summary>The vote for a card of the team follows the same rules, so it can move over to this class.</summary>
        [Test]
        public void ItDecidesLikeTheVoteForACard()
        {
            int closed = 0;
            for (uint seed = 1; seed <= 60; seed++)
            {
                MatchFixture match = CardKit.Match(new MatchSetup { Seed = seed });
                match.Humans(0, 2, 3, 5);
                match.OpenCabinet(0);
                match.Ticks(1);
                var random = new SimRandom(seed, RandomStream.Bot);
                ushort votes = 0;
                float left = -1f;
                CardOffer offer = match.TeamCards().Offer;
                for (int step = 0; step < 60 * 45; step++)
                {
                    int id = random.Range(0, 6), place = random.Range(0, 3);
                    bool press = random.Range(0, 200) == 0;
                    match.Brains[id].Command.Card = press ? (CardAction)((int)CardAction.Vote1 + place) : CardAction.None;
                    match.Brains[id].Command.CardOffer = offer.Number;
                    if (press && match.S(id).IsHuman) votes = TeamVote.With(votes, id, place);
                    match.Ticks(1);
                    VoteResult result = TeamVote.Tick(match.Sim, ref votes, ref left, match.Config.Roguelite.voteSeconds, SimTime.TickSeconds);
                    match.Brains[id].Command.Card = CardAction.None;
                    bool taken = match.Sim.Events.Any(e => e.Type == GameplayEventType.TeamCardTaken);
                    Assert.AreEqual(taken, result == VoteResult.Closed);
                    if (!taken)
                    {
                        Assert.AreEqual((match.TeamCards().Votes, match.TeamCards().VoteLeft), (votes, left));
                        continue;
                    }
                    Assert.AreEqual((byte)offer[TeamVote.Winner(votes, 3, 0, CardOffers.Dice(seed, -1, offer.Number))], match.Last(GameplayEventType.TeamCardTaken).Param);
                    closed++;
                    break;
                }
            }
            Assert.Greater(closed, 50);
        }
    }
}
