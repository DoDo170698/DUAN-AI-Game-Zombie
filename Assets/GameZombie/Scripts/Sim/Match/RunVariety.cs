namespace GameZombie.Sim
{
    /// <summary>Chooses the seed of a match, so that a player does not start the same night twice in a row.</summary>
    public static class RunVariety
    {
        private const int Tries = 64;

        /// <summary>
        /// The first seed from a random number on whose opening cards and special zombies both differ from those of the last two
        /// matches.
        /// </summary>
        /// <param name="last">Seed of the last match, 0 for none.</param>
        /// <param name="beforeLast">Seed of the one before it, 0 for none.</param>
        /// <returns>Never 0.</returns>
        public static ulong NextSeed(ulong random, ulong last, ulong beforeLast, int survivorId, MatchConfig config)
        {
            for (int i = 0; i < Tries; i++)
            {
                ulong seed = Valid(random + (ulong)i);
                if (!StartsAlike(seed, last, survivorId, config) && !StartsAlike(seed, beforeLast, survivorId, config)) return seed;
            }
            return Valid(random);
        }

        private static ulong Valid(ulong seed) => seed == 0ul ? 1ul : seed;

        private static bool StartsAlike(ulong seed, ulong other, int survivorId, MatchConfig config)
        {
            if (other == 0ul) return false;
            if (seed == other || Opening(seed, survivorId, config) == Opening(other, survivorId, config)) return true;
            SpecialPlan a = SpecialPlan.Choose(seed, config), b = SpecialPlan.Choose(other, config);
            return a.Equals(b);
        }

        /// <summary>The first three cards whatever their order. Whoever has a job starts with one, and the three come a turn later.</summary>
        private static uint Opening(ulong seed, int survivorId, MatchConfig config)
        {
            CardId job = JobCards.Card(config, survivorId);
            return CardOffers.Bits(job == CardId.None ? CardOffers.Personal(seed, survivorId, 0, 0, 0u, config.Cards)
                : CardOffers.Personal(seed, survivorId, 1, 0, CardOffers.Bit(job), config.Cards));
        }
    }
}
