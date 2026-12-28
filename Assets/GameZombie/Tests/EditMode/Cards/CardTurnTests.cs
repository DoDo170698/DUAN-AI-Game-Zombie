using System.Linq;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;

namespace GameZombie.Tests
{
    public class CardTurnTests
    {
        private MatchFixture _m;
        [SetUp] public void SetUp() => _m = CardKit.Match(new MatchSetup { Seed = 5 });

        [Test]
        public void EverybodyStartsWithOneTurn()
        {
            _m.Ticks(1);
            Assert.AreEqual(6, _m.Log.Count(e => e.Type == GameplayEventType.CardTurnGranted && e.Param == 1));
            for (int id = 0; id < 6; id++)
            {
                HandState hand = _m.Hand(id);
                Assert.AreEqual((1, 1, 1), ((int)hand.Turns, (int)hand.RerollsLeft, (int)hand.Offer.Number));
                CollectionAssert.AreEqual(CardOffers.Personal(5, id, 0, 0, 0u, _m.Config.Cards).Cards(), hand.Offer.Cards());
            }
            Assert.AreEqual(0, _m.TeamCards().Turns);
        }

        [Test]
        public void ACardFromTheMenuIsThereAtOnceAndUsesUpTheFirstTurn()
        {
            var start = new StartCard[6];
            start[0] = new StartCard { Card = CardId.C08, RerollUsed = true };
            start[1] = new StartCard { Card = CardId.D1 };
            start[2] = new StartCard { Card = (CardId)99 };
            _m = CardKit.Match(new MatchSetup { Seed = 5, StartCards = start });
            _m.Ticks(1);
            Assert.IsTrue(_m.Owns(0, CardId.C08));
            Assert.AreEqual((0, 0, 0), ((int)_m.Hand(0).Turns, (int)_m.Hand(0).RerollsLeft, (int)_m.Hand(0).Offer.Number));
            for (int id = 1; id < 6; id++) Assert.AreEqual((1, 0u), ((int)_m.Hand(id).Turns, _m.Hand(id).Owned), "A card that cannot be picked is no choice.");

            _m.OpenCabinet(0);
            _m.Ticks(1);
            CollectionAssert.AreEqual(CardOffers.Personal(5, 0, 1, 0, CardKit.Bit(CardId.C08), _m.Config.Cards).Cards(), _m.Hand(0).Offer.Cards());
        }

        [Test]
        public void TakingACardClosesTheTurn()
        {
            _m.Ticks(1);
            CardId wanted = _m.Hand(0).Offer.B;
            _m.Press(0, CardAction.Take2);
            Assert.AreEqual(CardKit.Bit(wanted), _m.Hand(0).Owned);
            Assert.AreEqual((0, 0), ((int)_m.Hand(0).Turns, (int)_m.Hand(0).Offer.Number));
            Assert.AreEqual((byte)wanted, _m.Last(GameplayEventType.CardTaken).Param);
            _m.Press(0, CardAction.Take1, 1);
            Assert.AreEqual(1, _m.Rejections(RejectReason.CardGone));
            Assert.AreEqual(CardKit.Bit(wanted), _m.Hand(0).Owned);
        }

        [Test]
        public void RT05_AHeldOrLateKeyNeverTakesACardOfTheNextOffer()
        {
            _m.OpenCabinet(0);
            _m.OpenCabinet(1);
            _m.Ticks(1);
            Assert.AreEqual(3, _m.Hand(0).Turns);
            CardOffer first = _m.Hand(0).Offer;
            // Packets repeat a command until the answer is known: that is one press.
            _m.Brains[0].Command.Card = CardAction.Take1;
            _m.Brains[0].Command.CardOffer = first.Number;
            _m.Seconds(1f);
            Assert.AreEqual(2, _m.Hand(0).Turns);
            Assert.AreEqual(CardKit.Bit(first.A), _m.Hand(0).Owned);
            Assert.AreEqual(0, _m.Rejections(RejectReason.CardGone));
            Assert.AreEqual(2, _m.Hand(0).Offer.Number);

            _m.Press(0, CardAction.None);
            _m.Press(0, CardAction.Take1, first.Number);
            _m.Press(0, CardAction.Take3, 9);
            _m.Press(0, CardAction.Reroll, 0);
            Assert.AreEqual(3, _m.Rejections(RejectReason.CardGone));
            Assert.AreEqual(CardKit.Bit(first.A), _m.Hand(0).Owned);
            Assert.AreEqual(2, _m.Hand(0).Offer.Number);
        }

        [Test]
        public void OfferNumbersGoRoundWithoutZero()
        {
            _m = CardKit.Match(new MatchSetup { Seed = 5 }, change: f => f.Config.Roguelite.rerollsPerMatch = 20);
            _m.Ticks(1);
            for (int n = 0; n < 16; n++)
            {
                Assert.AreEqual(n % 15 + 1, _m.Hand(0).Offer.Number);
                _m.Press(0, CardAction.Reroll);
            }
        }

        [Test]
        public void TheCardsCanBeChangedOncePerMatch()
        {
            _m.Seconds(1f);
            CardOffer before = _m.Hand(0).Offer;
            _m.Press(0, CardAction.Reroll);
            CollectionAssert.IsEmpty(before.Cards().Intersect(_m.Hand(0).Offer.Cards()));
            Assert.AreEqual((1, 0, 2), ((int)_m.Hand(0).Turns, (int)_m.Hand(0).RerollsLeft, (int)_m.Hand(0).Offer.Number));
            Assert.Greater(_m.Hand(0).TurnAge, 0.9f, "Bots do not wait longer because of it.");
            before = _m.Hand(0).Offer;
            _m.Press(0, CardAction.Reroll);
            Assert.AreEqual(before, _m.Hand(0).Offer);
            Assert.AreEqual(1, _m.Rejections(RejectReason.CardGone));
        }

        [Test]
        public void RT05_TheTurnWaitsWhileItsOwnerIsDown()
        {
            _m.Ticks(1);
            CardOffer offer = _m.Hand(0).Offer;
            _m.Down(0);
            _m.Press(0, CardAction.Take1);
            _m.Press(0, CardAction.Reroll);
            Assert.AreEqual(2, _m.Rejections(RejectReason.WrongState));
            Assert.AreEqual((offer, 1, 0u), (_m.Hand(0).Offer, (int)_m.Hand(0).Turns, _m.Hand(0).Owned));

            _m.Sim.Context.Survivors[0].Life = LifeState.Healthy;
            _m.Sim.Context.Survivors[0].Health = 35;
            _m.Press(0, CardAction.Take1);
            Assert.IsTrue(_m.Owns(0, offer.A));
        }

        [Test]
        public void TheCabinetWaitsForItsGateAndServesTheWholeTeamOnce()
        {
            _m.Kill(5);
            _m.Down(4);
            _m.Place(0, new Vector3(8f, 0f, 17f));
            _m.HoldInteract(0, InteractKind.OpenCabinet, 0);
            _m.Ticks(5);
            Assert.AreEqual(1, _m.Rejections(RejectReason.WrongState), "One answer per press.");
            Assert.IsTrue(InteractionQuery.FindFocus(_m.Sim, 0, out InteractKind kind, out int target) && kind == InteractKind.OpenCabinet && target == 0,
                "A locked one stays in focus, so the player can be told why.");
            Assert.AreEqual(0, _m.TeamCards().OpenedCabinets);

            _m.OpenGate(0);
            _m.Ticks(5);
            Assert.AreEqual(0, _m.TeamCards().OpenedCabinets, "Only a new press counts.");
            _m.Release(0);
            _m.HoldInteract(0, InteractKind.OpenCabinet, 0);
            _m.Ticks(1);
            Assert.AreEqual(1, _m.TeamCards().OpenedCabinets);
            Assert.AreEqual(0, _m.Last(GameplayEventType.CabinetOpened).TargetId);
            for (int id = 0; id < 5; id++) Assert.AreEqual(2, _m.Hand(id).Turns);
            Assert.AreEqual(1, _m.Hand(5).Turns, "The dead get nothing.");
            Assert.AreEqual(1, _m.TeamCards().Turns);

            _m.Release(0);
            _m.HoldInteract(0, InteractKind.OpenCabinet, 0);
            _m.Seconds(1f);
            Assert.AreEqual(1, _m.Count(GameplayEventType.CabinetOpened));
            Assert.AreEqual(1, _m.Rejections(RejectReason.Invalid));
            Assert.IsFalse(InteractionQuery.FindFocus(_m.Sim, 0, out _, out _), "An open one is finished.");
        }

        [Test]
        public void TheCabinetOpensAsSoonAsThereIsRoomToWalkUnderItsGate()
        {
            _m.Place(1, new Vector3(2f, 0f, 18f));
            _m.HoldInteract(1, InteractKind.OpenGate, 0);
            _m.Seconds(1.6f);
            _m.Release(1);
            _m.Place(0, new Vector3(8f, 0f, 17f));
            float room = 0f;
            int presses = 0;
            for (; _m.TeamCards().OpenedCabinets == 0; presses++)
            {
                Assert.Less(room, 1.9f, "Everybody can walk through, and it is still locked.");
                room = _m.Sim.Gate(0).Progress * _m.Level.Gates[0].Size.y;
                _m.HoldInteract(0, InteractKind.OpenCabinet, 0);
                _m.Ticks(1);
                _m.Release(0);
            }
            Assert.AreEqual(1.9f, room, 0.02f, "It was locked until then.");
            Assert.AreEqual((GateMode.Opening, presses - 1), (_m.Sim.Gate(0).Mode, _m.Rejections(RejectReason.WrongState)));
            for (int id = 0; id < 6; id++) Assert.AreEqual(2, _m.Hand(id).Turns);
        }

        [Test]
        public void RT05_BadRequestsAreRefused()
        {
            _m.OpenCabinet(0);
            _m.Ticks(1);
            _m.Place(0, new Vector3(8f, 0f, 37f));
            foreach (int target in new[] { -1, 2, int.MaxValue })
            {
                _m.HoldInteract(0, InteractKind.OpenCabinet, target);
                _m.Ticks(1);
                _m.Release(0);
            }
            Assert.AreEqual(3, _m.Rejections(RejectReason.Invalid));
            _m.Press(0, (CardAction)200);
            _m.Press(0, CardAction.Take1, 200);
            Assert.AreEqual(1, _m.Rejections(RejectReason.CardGone));
            Assert.AreEqual(0u, _m.Hand(0).Owned);
        }

        [Test]
        public void BotsLetThePlayersChooseFirst()
        {
            for (int id = 1; id < 6; id++) _m.Sim.SetBrain(id, new PickingBot());
            _m.Seconds(10f);
            Assert.AreEqual(0, _m.Count(GameplayEventType.CardTaken));
            _m.Press(0, CardAction.Take1);
            _m.Seconds(1.8f);
            Assert.AreEqual(1, _m.Count(GameplayEventType.CardTaken));
            _m.Seconds(0.3f);
            Assert.AreEqual(6, _m.Count(GameplayEventType.CardTaken));
            for (int id = 1; id < 6; id++) Assert.AreEqual((0, 1), ((int)_m.Hand(id).Turns, CountBits(_m.Hand(id).Owned)));

            // Somebody who never picks cannot hold them up for ever.
            _m.OpenCabinet(0);
            _m.Seconds(29.5f);
            Assert.AreEqual(6, _m.Count(GameplayEventType.CardTaken));
            _m.Seconds(1f);
            Assert.AreEqual(11, _m.Count(GameplayEventType.CardTaken));
        }

        [Test]
        public void BotsPickWhatSuitsThePlayersAndThemselves()
        {
            _m.Humans(0);
            _m.Ticks(1);
            CardId Choice(int id, params CardId[] cards)
            {
                ref HandState hand = ref _m.Sim.Context.Cards.HandOf(id);
                hand.Offer = new CardOffer { A = cards[0], B = cards[1], C = cards[2], Number = 3 };
                hand.Turns = 1;
                hand.TurnAge = 31f;
                CardAction action = BotCards.Decide(_m.Sim, id);
                return action == CardAction.None ? CardId.None : hand.Offer[action - CardAction.Take1];
            }
            _m.Give(1, CardId.C15);
            Assert.AreEqual(CardId.C13, Choice(1, CardId.C01, CardId.C08, CardId.C13), "Like its own card: +2.");
            _m.Give(0, CardId.C07);
            Assert.AreEqual(CardId.C08, Choice(1, CardId.C01, CardId.C08, CardId.C13), "Like a card of a player: +3.");

            for (int id = 2; id < 6; id++) Assert.AreNotEqual(CardId.C12, Choice(id, CardId.C12, CardId.C01, CardId.C13));
            _m.Give(0, CardId.C12);
            Assert.AreNotEqual(CardId.C12, Choice(2, CardId.C12, CardId.C01, CardId.C13), "Not even for a player's sake while the bots stand apart.");
            _m.Give(4, CardId.C07);
            _m.Give(5, CardId.C08);
            Assert.AreEqual(CardId.C12, Choice(2, CardId.C12, CardId.C01, CardId.C13), "Two bots stay close: now it is worth it.");

            _m.Down(3);
            Assert.AreEqual(CardId.None, Choice(3, CardId.C01, CardId.C08, CardId.C13));
        }

        /// <summary>Whoever holds his breath cannot whistle, and without a whistle nobody calls the boss.</summary>
        [Test]
        public void EnoughBotsKeepTheirWhistle()
        {
            _m.Config.Cards.Find(CardId.C06).enabled = true;
            _m.Config.Boss.enabled = true;
            _m.Ticks(1);
            void Offer(int id, byte number, CardId other)
            {
                ref HandState hand = ref _m.Sim.Context.Cards.HandOf(id);
                hand.Offer = new CardOffer { A = CardId.C06, B = other, C = CardId.C12, Number = number };
                hand.Turns = 1;
                hand.TurnAge = 31f;
            }
            for (int id = 0; id < 6; id++)
            {
                _m.Give(id, CardId.C05);
                Offer(id, 1, CardId.C01);
                _m.Sim.SetBrain(id, new PickingBot());
            }
            _m.Ticks(3);
            CollectionAssert.AreEqual(new[] { 0, 1, 2 }, Enumerable.Range(0, 6).Where(id => _m.Owns(id, CardId.C06)), "It suits all six, and three of them have to do without.");
            Offer(3, 2, CardId.C07);
            Assert.AreEqual(CardAction.Take2, BotCards.Decide(_m.Sim, 3));
            _m.Config.Boss.enabled = false;
            Assert.AreEqual(CardAction.Take1, BotCards.Decide(_m.Sim, 3), "Without him it is a card like any other.");
        }

        /// <summary>Bot 1 has a handy card, and nobody else has any. Bots may change their cards here.</summary>
        private void OfferToBot(byte changes, params CardId[] cards)
        {
            _m.Config.Roguelite.botRerolls = true;
            _m.Humans();
            _m.Give(1, CardId.C15);
            ref HandState hand = ref _m.Sim.Context.Cards.HandOf(1);
            hand.Offer = new CardOffer { A = cards[0], B = cards[1], C = cards[2], Number = 3 };
            (hand.Turns, hand.RerollsLeft, hand.Changed, hand.TurnAge) = (1, changes, 0, 31f);
        }

        [Test]
        public void ABotChangesCardsThatDoNotSuitItAndTakesOneOfTheNextThree()
        {
            _m.Ticks(1);
            OfferToBot(1, CardId.C01, CardId.C08, CardId.C12);
            _m.Sim.SetBrain(1, new PickingBot());
            _m.Ticks(1);
            CardOffer next = _m.Hand(1).Offer;
            Assert.AreEqual((1, 0, 1), ((int)_m.Hand(1).Turns, (int)_m.Hand(1).RerollsLeft, (int)_m.Hand(1).Changed));
            CollectionAssert.AreEqual(CardOffers.Personal(5, 1, 0, 1, CardKit.Bit(CardId.C15), _m.Config.Cards).Cards(), next.Cards(), "What a player would get for it.");
            _m.Ticks(1);
            Assert.AreEqual((0, 0), ((int)_m.Hand(1).Turns, (int)_m.Hand(1).Changed));
            CollectionAssert.Contains(next.Cards(), (CardId)_m.Last(GameplayEventType.CardTaken).Param);
        }

        [Test]
        public void ABotKeepsItsChangeWhenACardSuitsIt()
        {
            _m.Ticks(1);
            OfferToBot(1, CardId.C01, CardId.C08, CardId.C13);
            Assert.AreEqual(CardAction.Take3, BotCards.Decide(_m.Sim, 1));
            _m.Give(0, CardId.C07);
            OfferToBot(1, CardId.C01, CardId.C08, CardId.C12);
            Assert.AreEqual(CardAction.Reroll, BotCards.Decide(_m.Sim, 1), "What suits another bot is no reason.");
            _m.Humans(0);
            Assert.AreEqual(CardAction.Take2, BotCards.Decide(_m.Sim, 1), "What suits a player is one.");
        }

        [Test]
        public void ABotChangesItsCardsOnlyOnceInARoom()
        {
            _m.Ticks(1);
            OfferToBot(3, CardId.C01, CardId.C08, CardId.C12);
            _m.Sim.SetBrain(1, new PickingBot());
            _m.Ticks(1);
            _m.Sim.Context.Cards.HandOf(1).Offer = new CardOffer { A = CardId.C01, B = CardId.C08, C = CardId.C12, Number = 5 };
            _m.Ticks(1);
            Assert.AreEqual((0, 2, 0), ((int)_m.Hand(1).Turns, (int)_m.Hand(1).RerollsLeft, (int)_m.Hand(1).Changed), "The next room begins anew.");
        }

        [Test]
        public void ABotTakesWhatComesWithoutAChangeOrInThePlaceOfAPlayer()
        {
            _m.Ticks(1);
            OfferToBot(0, CardId.C12, CardId.C08, CardId.C12);
            Assert.AreEqual(CardAction.Take2, BotCards.Decide(_m.Sim, 1));
            OfferToBot(1, CardId.C12, CardId.C08, CardId.C12);
            Assert.AreEqual(CardAction.Take2, BotCards.Decide(_m.Sim, 1, mayChange: false));
            Assert.AreEqual(CardAction.Reroll, BotCards.Decide(_m.Sim, 1));
            _m.Config.Roguelite.botRerolls = false;
            Assert.AreEqual(CardAction.Take2, BotCards.Decide(_m.Sim, 1));
        }

        [Test]
        public void EquallyGoodCardsAreEquallyLikely()
        {
            var seen = new int[3];
            for (ulong seed = 0; seed < 600; seed++)
            {
                var m = CardKit.Match(new MatchSetup { Seed = seed });
                m.Seconds(0.1f);
                m.Sim.Context.Cards.HandOf(1).TurnAge = 31f;
                CardOffer offer = m.Hand(1).Offer;
                if (offer.Cards().Contains(CardId.C12)) continue;
                seen[BotCards.Decide(m.Sim, 1) - CardAction.Take1]++;
            }
            foreach (int count in seen) Assert.AreEqual(1.0 / 3.0, count / (double)seen.Sum(), 0.09);
        }

        private static int CountBits(uint bits)
        {
            int count = 0;
            for (; bits != 0u; bits &= bits - 1u) count++;
            return count;
        }
    }
}
