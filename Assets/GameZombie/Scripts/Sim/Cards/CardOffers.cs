namespace GameZombie.Sim
{
    /// <summary>
    /// Draws the cards of an offer. The same seed, survivor, turn and reroll always give the same three, whatever the others
    /// do in between; the menu asks here before there is a match.
    /// </summary>
    public static class CardOffers
    {
        /// <summary>Numbers of offers go from 1 to this and round again.</summary>
        public const byte LastNumber = 15;
        private const int Places = 3;
        private const uint TeamKey = 15u;

        /// <param name="turnIndex">0 for the card at the start of the match, then counting every turn of this survivor.</param>
        /// <param name="reroll">How often the cards of this turn were changed. New ones differ from the last three while there are enough.</param>
        /// <param name="owned">One bit per card, as in <see cref="HandState.Owned"/>.</param>
        /// <returns>The match gives the offer its number.</returns>
        public static CardOffer Personal(ulong seed, int survivorId, int turnIndex, int reroll, uint owned, CardConfig config)
        {
            uint avoid = reroll > 0 ? Bits(Personal(seed, survivorId, turnIndex, reroll - 1, owned, config)) : 0u;
            return Draw(new SimRandom(seed, RandomStream.Cards, Key((uint)survivorId, turnIndex, reroll)), owned, avoid, false, config);
        }

        /// <param name="rare">Nothing common, even if that leaves fewer than three. It changes nothing when nothing better is left.</param>
        public static CardOffer Team(ulong seed, int turnIndex, uint owned, CardConfig config, bool rare = false) =>
            Draw(new SimRandom(seed, RandomStream.Cards, Key(TeamKey, turnIndex, 0)), rare ? WithoutCommon(owned, config) : owned, 0u, true, config);

        /// <summary>The common ones count as taken, unless nothing better is left.</summary>
        private static uint WithoutCommon(uint owned, CardConfig config)
        {
            uint taken = owned;
            for (int i = 0; i < config.cards.Count; i++)
                if (config.cards[i].team && config.cards[i].rarity == CardRarity.Common) taken |= Bit(config.cards[i].id);
            return Count(CardRarity.Rare, taken, true, config) + Count(CardRarity.Unique, taken, true, config) > 0 ? taken : owned;
        }

        /// <summary>For decisions that belong to an offer but must not shift the cards.</summary>
        internal static SimRandom Dice(ulong seed, int survivorId, int offerNumber) =>
            new SimRandom(seed, RandomStream.Cards, 1u << 31 | (uint)(survivorId < 0 ? (int)TeamKey : survivorId) | (uint)offerNumber << 4);

        public static uint Bit(CardId card) => 1u << (int)card;
        internal static uint Bits(in CardOffer offer) => (Bit(offer.A) | Bit(offer.B) | Bit(offer.C)) & ~Bit(CardId.None);

        private static uint Key(uint who, int turnIndex, int reroll) => who | (uint)turnIndex << 4 | (uint)reroll << 16;

        private static CardOffer Draw(SimRandom dice, uint owned, uint avoid, bool team, CardConfig config)
        {
            var offer = new CardOffer();
            uint taken = owned;
            for (int place = 0; place < Places; place++)
            {
                CardId card = Pick(ref dice, taken | avoid, team, config);
                if (card == CardId.None) card = Pick(ref dice, taken, team, config);
                if (card == CardId.None) break;
                taken |= Bit(card);
                if (place == 0) offer.A = card;
                else if (place == 1) offer.B = card;
                else offer.C = card;
            }
            return offer;
        }

        /// <summary>First the rarity by its weight among those that still have a card, then any card of it.</summary>
        private static CardId Pick(ref SimRandom dice, uint taken, bool team, CardConfig config)
        {
            float total = 0f;
            for (CardRarity rarity = CardRarity.Common; rarity <= CardRarity.Unique; rarity++)
                if (Count(rarity, taken, team, config) > 0) total += config.WeightOf(rarity);
            if (total <= 0f) return CardId.None;

            float roll = dice.Value01() * total;
            CardRarity chosen = CardRarity.Common;
            for (CardRarity rarity = CardRarity.Common; rarity <= CardRarity.Unique; rarity++)
            {
                float weight = Count(rarity, taken, team, config) > 0 ? config.WeightOf(rarity) : 0f;
                if (weight <= 0f) continue;
                chosen = rarity;
                if (roll < weight) break;
                roll -= weight;
            }

            int index = dice.Range(0, Count(chosen, taken, team, config));
            for (int i = 0; i < config.cards.Count; i++)
                if (IsOpen(config.cards[i], chosen, taken, team) && index-- == 0) return config.cards[i].id;
            return CardId.None;
        }

        private static int Count(CardRarity rarity, uint taken, bool team, CardConfig config)
        {
            int count = 0;
            for (int i = 0; i < config.cards.Count; i++) if (IsOpen(config.cards[i], rarity, taken, team)) count++;
            return count;
        }

        private static bool IsOpen(CardDef card, CardRarity rarity, uint taken, bool team) =>
            card.enabled && card.team == team && card.rarity == rarity && (taken & Bit(card.id)) == 0u;
    }
}
