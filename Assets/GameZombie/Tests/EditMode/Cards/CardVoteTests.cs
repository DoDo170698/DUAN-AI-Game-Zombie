using System.Linq;
using GameZombie.Sim;
using NUnit.Framework;

namespace GameZombie.Tests
{
    public class CardVoteTests
    {
        private MatchFixture _m;

        /// <summary>The cabinet is open and nobody has voted.</summary>
        private CardOffer Open(ulong seed, int host, params int[] humans)
        {
            _m = CardKit.Match(new MatchSetup { Seed = seed, HumanSurvivorId = host });
            _m.Humans(humans);
            _m.OpenCabinet(0);
            _m.Ticks(1);
            Assert.AreEqual(3, _m.TeamCards().Offer.Cards().Count());
            return _m.TeamCards().Offer;
        }

        private CardId Taken => _m.Count(GameplayEventType.TeamCardTaken) == 0 ? CardId.None : (CardId)_m.Last(GameplayEventType.TeamCardTaken).Param;

        [Test]
        public void RT05_OnePlayerDecidesAtOnce()
        {
            CardOffer offer = Open(3, 0, 0);
            Assert.Less(_m.TeamCards().VoteLeft, 0f);
            _m.Press(0, CardAction.Vote2);
            Assert.AreEqual(offer.B, Taken);
            Assert.IsTrue(Enumerable.Range(0, 6).All(id => CardRules.Has(_m.Sim, id, offer.B)), "A card of the team is a card of everybody.");
            Assert.AreEqual((0, 0, 0), ((int)_m.TeamCards().Turns, (int)_m.TeamCards().Offer.Number, (int)_m.TeamCards().Votes));
            _m.Press(0, CardAction.Vote1, 1);
            Assert.AreEqual(1, _m.Rejections(RejectReason.CardGone));
        }

        [Test]
        public void RT05_WithoutPlayersTheTeamPicksForItself()
        {
            CardOffer offer = Open(3, 0);
            _m.Seconds(1.8f);
            Assert.AreEqual(CardId.None, Taken);
            _m.Seconds(0.3f);
            CollectionAssert.Contains(offer.Cards(), Taken);
        }

        [Test]
        public void RT05_TheFirstVoteStartsTheClockAndVotesCanBeChanged()
        {
            CardOffer offer = Open(3, 0, 0, 2, 4);
            _m.Seconds(60f);
            Assert.Less(_m.TeamCards().VoteLeft, 0f, "Nothing is counted before the first vote.");
            _m.Press(2, CardAction.Vote1);
            Assert.AreEqual(20f, _m.TeamCards().VoteLeft, 0.05f);
            Assert.AreEqual((0, 1, 0), (_m.TeamCards().VoteOf(0), _m.TeamCards().VoteOf(2), _m.TeamCards().VoteOf(4)));
            _m.Seconds(10f);
            _m.Press(2, CardAction.Vote3);
            Assert.AreEqual(3, _m.TeamCards().VoteOf(2));
            Assert.AreEqual(10f, _m.TeamCards().VoteLeft, 0.1f, "A change does not start it again.");
            _m.Seconds(9.8f);
            Assert.AreEqual(CardId.None, Taken);
            _m.Seconds(0.3f);
            Assert.AreEqual(offer.C, Taken);
        }

        [Test]
        public void RT05_EveryVoteInClosesEarlyAndTheMostWin()
        {
            CardOffer offer = Open(3, 0, 0, 2, 4);
            _m.Press(0, CardAction.Vote1);
            _m.Press(2, CardAction.Vote2);
            _m.Press(4, CardAction.Vote2);
            Assert.AreEqual(offer.B, Taken);
            Assert.Less(_m.Sim.Match.Elapsed, 1f);
        }

        [Test]
        public void RT05_ATieGoesToTheHost()
        {
            CardOffer offer = Open(3, 4, 0, 2, 4);
            _m.Press(0, CardAction.Vote1);
            _m.Press(2, CardAction.Vote2);
            _m.Press(4, CardAction.Vote3);
            Assert.AreEqual(offer.C, Taken);

            // The host may be outvoted.
            offer = Open(3, 4, 0, 1, 2, 3, 4);
            _m.Press(0, CardAction.Vote1);
            _m.Press(1, CardAction.Vote1);
            _m.Press(2, CardAction.Vote2);
            _m.Press(3, CardAction.Vote2);
            _m.Press(4, CardAction.Vote3);
            CollectionAssert.Contains(new[] { offer.A, offer.B }, Taken);
        }

        [Test]
        public void RT05_ATieWithoutTheHostIsThrownWithTheSeed()
        {
            CardId Play(ulong seed)
            {
                Open(seed, 4, 0, 2, 4);
                _m.Press(0, CardAction.Vote1);
                _m.Press(2, CardAction.Vote2);
                _m.Seconds(20.2f);
                return Taken;
            }
            int firsts = 0;
            for (ulong seed = 0; seed < 60; seed++)
            {
                CardId card = Play(seed);
                CardOffer offer = CardOffers.Team(seed, 0, 0u, _m.Config.Cards);
                CollectionAssert.Contains(new[] { offer.A, offer.B }, card);
                Assert.AreEqual(card, Play(seed));
                if (card == offer.A) firsts++;
            }
            Assert.That(firsts, Is.InRange(15, 45));
        }

        [Test]
        public void RT05_WhoeverLeavesTakesTheirVoteAlong()
        {
            CardOffer offer = Open(3, 0, 0, 2, 4);
            _m.Press(2, CardAction.Vote1);
            _m.Seconds(5f);
            _m.Sim.SetBrain(2, new ScriptedBrain());
            _m.Ticks(1);
            Assert.AreEqual((0, true), ((int)_m.TeamCards().Votes, _m.TeamCards().VoteLeft < 0f), "Nobody has voted any more: the clock stops.");

            _m.Press(0, CardAction.Vote2);
            Assert.AreEqual(20f, _m.TeamCards().VoteLeft, 0.05f);
            _m.Sim.SetBrain(4, new ScriptedBrain());
            _m.Ticks(1);
            Assert.AreEqual(offer.B, Taken, "The last one in the room has already voted.");
        }

        [Test]
        public void RT05_TheDeadAndBotsHaveNoSayAndTheDownedWait()
        {
            CardOffer offer = Open(3, 0, 0, 2, 4);
            _m.Press(5, CardAction.Vote1);
            Assert.AreEqual(1, _m.Rejections(RejectReason.WrongState));
            _m.Press(2, CardAction.Vote1);
            _m.Kill(2);
            _m.Down(4);
            _m.Press(4, CardAction.Vote1);
            Assert.AreEqual(2, _m.Rejections(RejectReason.WrongState));
            Assert.AreEqual(0, _m.TeamCards().Votes);
            _m.Press(0, CardAction.Vote3);
            Assert.AreEqual(CardId.None, Taken, "The downed one may still be helped up and vote.");
            _m.Kill(4);
            _m.Ticks(1);
            Assert.AreEqual(offer.C, Taken);
        }

        [Test]
        public void TwoCabinetsGiveTwoTeamCards()
        {
            CardOffer offer = Open(3, 0, 0);
            _m.OpenCabinet(1);
            _m.Ticks(1);
            Assert.AreEqual((2, 1), ((int)_m.TeamCards().Turns, (int)_m.TeamCards().Offer.Number));
            _m.Press(0, CardAction.Vote1);
            Assert.AreEqual((1, 2), ((int)_m.TeamCards().Turns, (int)_m.TeamCards().Offer.Number));
            CollectionAssert.DoesNotContain(_m.TeamCards().Offer.Cards(), offer.A);
            Assert.AreEqual(CardId.None, _m.TeamCards().Offer.C, "Only two are left in this build.");
            _m.Press(0, CardAction.Vote3);
            Assert.AreEqual(1, _m.Rejections(RejectReason.CardGone), "An empty place is no card.");
            _m.Press(0, CardAction.Vote2);
            Assert.AreEqual(2, _m.Count(GameplayEventType.TeamCardTaken));
        }
    }
}
