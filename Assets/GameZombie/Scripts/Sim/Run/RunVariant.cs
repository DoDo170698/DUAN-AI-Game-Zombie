using System;
using System.Linq;
using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>
    /// What kind of night a run is: how hard, and which cards may come (07-ly-do-quay-lai.md, section 1). The host fixes it
    /// at the start of a run and every machine applies it to its own numbers. A match on its own plays the usual night.
    /// </summary>
    public readonly struct RunVariant : IEquatable<RunVariant>
    {
        public const byte Easy = 0, Normal = 1, Hard = 2;
        public const int Difficulties = 3;
        public const uint EveryCard = uint.MaxValue;
        private const int CardsOfAnOffer = 3;
        // 100 times 1.15 is a hair below 115 for some machines and exactly 115 for others.
        private const float Hair = 0.001f;

        /// <summary>The middle of the three with every card there is. Its numbers are those of the config.</summary>
        public static readonly RunVariant Usual = new RunVariant(Normal, EveryCard);

        /// <summary>Easy, Normal or Hard.</summary>
        public readonly byte Difficulty;
        /// <summary>One bit per <see cref="CardId"/>. It takes cards out of the offers and never puts one in.</summary>
        public readonly uint CardPool;

        /// <summary>
        /// Big blows show themselves for longer. That is help for whoever needs it and no part of the difficulty: it costs no
        /// points, any stage may have it, and a match on its own as well.
        /// </summary>
        public readonly bool LongWarnings;

        public RunVariant(byte difficulty, uint cardPool, bool longWarnings = false)
        {
            Difficulty = difficulty;
            CardPool = cardPool;
            LongWarnings = longWarnings;
        }

        public RunVariant With(bool longWarnings) => new RunVariant(Difficulty, CardPool, longWarnings);

        /// <summary>The numbers may come from a file or another machine. An offer needs three cards, for one and for the team.</summary>
        public bool IsValid(MatchConfig config) =>
            Difficulty < config.Run.difficulties.Count && CountCards(config.Cards, false) >= CardsOfAnOffer && CountCards(config.Cards, true) >= CardsOfAnOffer;

        /// <summary>The cards that may come up in a run like this.</summary>
        public int CountCards(CardConfig cards, bool team)
        {
            int count = 0;
            foreach (CardDef card in cards.cards) if (card.team == team && card.enabled && Has(card.id)) count++;
            return count;
        }

        public bool Has(CardId card) => (CardPool & CardOffers.Bit(card)) != 0u;

        /// <summary>
        /// The numbers of such a run. Always ask with the original ones: what comes out of here must not go in again.
        /// </summary>
        /// <returns>A copy. The original may belong to an asset and stays as it is.</returns>
        public MatchConfig Apply(MatchConfig original)
        {
            if (original == null) throw new ArgumentNullException(nameof(original));
            DifficultyNumbers level = original.Run.difficulties[Difficulty];
            if (LongWarnings) level = level.WithWarnings(original.Run.longWarningScale);
            MatchConfig config = original.Copy();
            config.Roguelite = original.Roguelite.Copy();
            config.Roguelite.spawnMultiplier *= level.hordeScale;
            config.Boss = original.Boss.Copy();
            config.Boss.chorusSize = original.Boss.chorusSize.Select(size => Nearest(size, level.chorusScale)).ToArray();
            config.Boss.waveWarningSeconds *= level.warningScale;
            config.Specials = original.Specials.Copy();
            config.Specials.Helmet = Warning(original.Specials.Helmet, level);
            config.Specials.Mannequin = Warning(original.Specials.Mannequin, level);
            config.Specials.Guard = Warning(original.Specials.Guard, level);
            config.Specials.Cable = Warning(original.Specials.Cable, level);
            config.Specials.Porter = Warning(original.Specials.Porter, level);
            config.Run = original.Run.Copy();
            config.Run.stages = original.Run.stages.Select(stage => Scaled(stage, level, original.Director.hardMaxAlive)).ToArray();
            if (level.safeAmmoShare > 0f) config.Run.safeAmmoShare = level.safeAmmoShare;
            config.Cards = original.Cards.Copy();
            RunVariant own = this;
            config.Cards.cards = original.Cards.cards.Select(card => own.Has(card.id) ? card : card.SwitchedOff()).ToArray();
            return config;
        }

        private static SpecialKindConfig Warning(SpecialKindConfig original, DifficultyNumbers level)
        {
            SpecialKindConfig kind = original.Copy();
            kind.windupSeconds *= level.warningScale;
            return kind;
        }

        private static StageNumbers Scaled(StageNumbers original, DifficultyNumbers level, int most)
        {
            StageNumbers stage = original.Copy();
            stage.specialBudget = Nearest(original.specialBudget, level.specialScale);
            stage.wayZombies = Nearest(original.wayZombies, level.hordeScale);
            stage.maxAlive = Mathf.Min(Mathf.FloorToInt(original.maxAlive * level.aliveScale + Hair), Mathf.Max(original.maxAlive, most));
            return stage;
        }

        private static int Nearest(int number, float scale) => Mathf.FloorToInt(number * scale + 0.5f);

        public bool Equals(RunVariant other) => Difficulty == other.Difficulty && CardPool == other.CardPool && LongWarnings == other.LongWarnings;
        public override bool Equals(object other) => other is RunVariant variant && Equals(variant);
        public override int GetHashCode() => (int)CardPool ^ Difficulty;
    }
}
