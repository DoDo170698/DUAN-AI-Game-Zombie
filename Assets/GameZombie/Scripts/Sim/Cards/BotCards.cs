namespace GameZombie.Sim
{
    /// <summary>
    /// How a bot picks. It takes what suits the cards the players and it already have, and lets the players choose first.
    /// </summary>
    public static class BotCards
    {
        /// <summary>More than everything that speaks for a card.</summary>
        private const int Never = 1000;

        /// <summary>Puts the answer into the command of a bot. Call it every tick.</summary>
        public static void Fill(ref SurvivorCommand command, IMatchView view, int selfId, bool mayChange = true)
        {
            command.Card = Decide(view, selfId, mayChange);
            command.CardOffer = command.Card == CardAction.None ? (byte)0 : view.Cards.Hand(selfId).Offer.Number;
        }

        /// <summary>None while there is nothing to pick or a player is still choosing. Bots do not vote for cards of the team.</summary>
        /// <param name="mayChange">False for a bot that keeps the place of a player: his only change of cards stays his.</param>
        public static CardAction Decide(IMatchView view, int selfId, bool mayChange = true)
        {
            ref readonly HandState hand = ref view.Cards.Hand(selfId);
            if (hand.Offer.Number == 0 || view.Survivor(selfId).Life != LifeState.Healthy) return CardAction.None;
            RogueliteConfig config = view.Config.Roguelite;
            if (hand.TurnAge < config.botPickDelay) return CardAction.None;
            if (hand.TurnAge < config.botPickMaxWait && !PlayersAreDone(view, config.botPickDelay)) return CardAction.None;
            int place = Best(view, selfId, hand.Offer, CardOffers.Dice(RunRules.CardSeed(view), selfId, hand.Offer.Number), out int score);
            if (place < 0) return CardAction.None;
            // Without a card of its own there is nothing the three could suit.
            bool change = mayChange && config.botRerolls && hand.Owned != 0u && score < config.botRerollBelow && hand.RerollsLeft > 0 && hand.Changed == 0;
            return change ? CardAction.Reroll : (CardAction)((int)CardAction.Take1 + place);
        }

        /// <summary>For a team without players: what survivor 0 would like. -1 when nothing is left.</summary>
        internal static int DecideTeam(IMatchView view) =>
            Best(view, 0, view.Cards.Team.Offer, CardOffers.Dice(RunRules.CardSeed(view), -1, view.Cards.Team.Offer.Number), out _);

        private static bool PlayersAreDone(IMatchView view, float delay)
        {
            for (int id = 0; id < view.SurvivorCount; id++)
            {
                if (!view.Survivor(id).IsHuman || view.Survivor(id).Life == LifeState.Dead) continue;
                ref readonly HandState hand = ref view.Cards.Hand(id);
                if (hand.Turns > 0 || hand.TurnAge < delay) return false;
            }
            return true;
        }

        private static int Best(IMatchView view, int selfId, in CardOffer offer, SimRandom dice, out int bestScore)
        {
            int best = -1, equal = 0;
            bestScore = int.MinValue;
            for (int place = 0; place < 3; place++)
            {
                CardDef card = view.Config.Cards.Find(offer[place]);
                if (card == null) continue;
                int score = Score(view, selfId, card);
                equal = score > bestScore ? 1 : score == bestScore ? equal + 1 : equal;
                // Every one of the equally good ones gets the same chance.
                if (score < bestScore || dice.Range(0, equal) != 0) continue;
                bestScore = score;
                best = place;
            }
            return best;
        }

        private static int Score(IMatchView view, int selfId, CardDef card)
        {
            RogueliteConfig config = view.Config.Roguelite;
            int score = 0;
            for (int id = 0; id < view.SurvivorCount; id++)
                if (view.Survivor(id).IsHuman && OwnsGroup(view, id, card.group))
                {
                    score += config.botScoreLikeHuman;
                    break;
                }
            if (OwnsGroup(view, selfId, card.group)) score += config.botScoreLikeSelf;
            if (card.id == CardId.C12 ? !TeamIsClose(view) : card.botRefuses) score -= config.botPenaltyRefused;
            if (card.id == CardId.C06 && view.Config.Boss.enabled && OtherWhistlers(view, selfId) < config.botWhistlersLeft) score -= Never;
            return score;
        }

        /// <summary>Teammates who can call the boss for sure. The bots pick at the same moment, so one that comes earlier may take C06 as well.</summary>
        private static int OtherWhistlers(IMatchView view, int selfId)
        {
            int count = 0;
            for (int id = 0; id < view.SurvivorCount; id++)
            {
                if (id == selfId || view.Survivor(id).Life == LifeState.Dead || !CardRules.MayWhistle(view, id)) continue;
                CardOffer offer = view.Cards.Hand(id).Offer;
                bool mayTakeIt = (id < selfId || view.Survivor(id).IsHuman) && offer.Number != 0 && (CardOffers.Bits(offer) & CardOffers.Bit(CardId.C06)) != 0u;
                if (!mayTakeIt) count++;
            }
            return count;
        }

        /// <summary>Drawing special zombies onto oneself is only wise among teammates who stay close.</summary>
        private static bool TeamIsClose(IMatchView view)
        {
            int close = 0;
            for (int id = 0; id < view.SurvivorCount; id++)
                if (!view.Survivor(id).IsHuman && view.Survivor(id).Life != LifeState.Dead && OwnsGroup(view, id, CardGroup.Ke)) close++;
            return close >= view.Config.Cards.tauntBotCloseCards;
        }

        private static bool OwnsGroup(IMatchView view, int id, CardGroup group)
        {
            uint owned = view.Cards.Hand(id).Owned;
            if (owned == 0u) return false;
            for (int i = 0; i < view.Config.Cards.cards.Count; i++)
            {
                CardDef card = view.Config.Cards.cards[i];
                if (card.group == group && (owned & CardOffers.Bit(card.id)) != 0u) return true;
            }
            return false;
        }
    }
}
