using System.Linq;
using GameZombie.Sim;
using NUnit.Framework;

namespace GameZombie.Tests
{
    public class CardOfferTests
    {
        private const int Seeds = 10000;
        private readonly CardConfig _cards = new MatchConfig().Cards;

        [Test]
        public void RT03_ThreeDifferentCardsThatAreNotOwned()
        {
            for (ulong seed = 0; seed < Seeds; seed++)
            {
                var dice = new SimRandom(seed, RandomStream.Bot);
                uint owned = 0u;
                for (int n = dice.Range(0, 4); n > 0; n--) owned |= CardKit.Bit(CardKit.Personal[dice.Range(0, 7)]);
                CardId[] offer = CardOffers.Personal(seed, dice.Range(0, 6), dice.Range(0, 3), dice.Range(0, 2), owned, _cards).Cards().ToArray();
                Assert.AreEqual(3, offer.Distinct().Count(), "seed " + seed);
                Assert.IsTrue(offer.All(c => CardKit.Personal.Contains(c) && (owned & CardKit.Bit(c)) == 0u), "seed " + seed);
            }
        }

        [Test]
        public void RT03_RaritiesComeAsOftenAsTheirWeightsSay()
        {
            // Enough cards of each rarity that none runs out.
            var many = new CardConfig { cards = Enumerable.Range(1, 24).Select(n => new CardDef { id = (CardId)n, rarity = (CardRarity)(n % 3) }).ToArray() };
            var seen = new int[3];
            for (ulong seed = 0; seed < Seeds; seed++)
                foreach (CardId card in CardOffers.Personal(seed, 0, 0, 0, 0u, many).Cards()) seen[(int)card % 3]++;
            Assert.AreEqual(60.0, seen[0] * 100.0 / (3 * Seeds), 2.0);
            Assert.AreEqual(30.0, seen[1] * 100.0 / (3 * Seeds), 2.0);
            Assert.AreEqual(10.0, seen[2] * 100.0 / (3 * Seeds), 2.0);

            // The real cards have no unique one, so its share goes to the others: 60 to 30.
            int rare = 0;
            var first = new int[CardKit.Personal.Length];
            for (ulong seed = 0; seed < Seeds; seed++)
            {
                CardId card = CardOffers.Personal(seed, 0, 0, 0, 0u, _cards).A;
                if (_cards.Find(card).rarity == CardRarity.Rare) rare++;
                first[System.Array.IndexOf(CardKit.Personal, card)]++;
            }
            Assert.AreEqual(100.0 / 3.0, rare * 100.0 / Seeds, 2.0);
            // Cards of the same rarity are equal among themselves.
            foreach (CardId card in CardKit.Personal.Where(c => c != CardId.C14))
                Assert.AreEqual(100.0 / 9.0, first[System.Array.IndexOf(CardKit.Personal, card)] * 100.0 / Seeds, 2.0, card.ToString());
        }

        [Test]
        public void RT03_WhatOthersDoNeverChangesMyCards()
        {
            CardOffer[] Mine(bool othersFirst)
            {
                MatchFixture m = CardKit.Match(new MatchSetup { Seed = 77 });
                var offers = new CardOffer[3];
                for (int turn = 0; turn < 3; turn++)
                {
                    if (turn > 0) m.OpenCabinet(turn - 1);
                    m.Ticks(1);
                    if (othersFirst)
                    {
                        m.Press(3, CardAction.Reroll);
                        for (int id = 5; id > 0; id--) m.Press(id, CardAction.Take1 + (byte)(id % 3));
                    }
                    offers[turn] = m.Hand(0).Offer;
                    m.Press(0, CardAction.Take2);
                }
                return offers;
            }
            CollectionAssert.AreEqual(Mine(false), Mine(true));
        }

        [Test]
        public void ANewSetHasOtherCardsWhileThereAreEnough()
        {
            for (ulong seed = 0; seed < 500; seed++)
            {
                CardId[] first = CardOffers.Personal(seed, 2, 0, 0, 0u, _cards).Cards().ToArray();
                CardId[] second = CardOffers.Personal(seed, 2, 0, 1, 0u, _cards).Cards().ToArray();
                Assert.AreEqual(3, second.Length);
                CollectionAssert.IsEmpty(first.Intersect(second), "seed " + seed);

                // Four are left: one new, the others have to come back.
                uint owned = CardKit.Bit(CardId.C01) | CardKit.Bit(CardId.C07) | CardKit.Bit(CardId.C08);
                first = CardOffers.Personal(seed, 2, 2, 0, owned, _cards).Cards().ToArray();
                second = CardOffers.Personal(seed, 2, 2, 1, owned, _cards).Cards().ToArray();
                Assert.AreEqual(3, second.Distinct().Count());
                Assert.AreEqual(1, second.Except(first).Count(), "seed " + seed);
            }
        }

        [Test]
        public void MissingCardsLeaveEmptyPlaces()
        {
            uint all = CardKit.Personal.Aggregate(0u, (bits, card) => bits | CardKit.Bit(card));
            CardOffer one = CardOffers.Personal(5, 0, 0, 0, all & ~CardKit.Bit(CardId.C13), _cards);
            Assert.AreEqual((CardId.C13, CardId.None, CardId.None), (one.A, one.B, one.C));
            Assert.AreEqual(default(CardOffer), CardOffers.Personal(5, 0, 0, 0, all, _cards));
            Assert.AreEqual(3, CardOffers.Team(5, 0, 0u, _cards).Cards().Distinct().Count(c => CardKit.Team.Contains(c)));
            Assert.AreEqual(2, CardOffers.Team(5, 1, CardKit.Bit(CardId.D2), _cards).Cards().Distinct().Count(c => c != CardId.D2));

            // Cards of its own: NUnit runs all tests of a class on one object, so a change of _cards would reach the others.
            CardConfig without = new MatchConfig().Cards;
            without.Find(CardId.C01).enabled = false;
            for (ulong seed = 0; seed < 300; seed++) CollectionAssert.DoesNotContain(CardOffers.Personal(seed, 0, 0, 0, 0u, without).Cards(), CardId.C01);
        }
    }
}
