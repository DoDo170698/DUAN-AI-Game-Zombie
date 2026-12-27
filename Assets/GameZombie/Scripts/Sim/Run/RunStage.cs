using System;

namespace GameZombie.Sim
{
    /// <summary>
    /// Which stage of which run a match is. Doors, marks and offers follow from it, so this is all another machine needs to
    /// load the same place.
    /// </summary>
    public readonly struct RunStage : IEquatable<RunStage>
    {
        /// <summary>False for a match on its own.</summary>
        public readonly bool Exists;
        public readonly ulong Seed;
        /// <summary>Stage is 0 for the first; Choices has one bit for every road taken on the way.</summary>
        public readonly byte Stage, Choices;
        /// <summary>The other machine applies it to its own numbers.</summary>
        public readonly RunVariant Variant;

        public RunStage(ulong seed, byte stage, byte choices) : this(seed, stage, choices, RunVariant.Usual) { }

        public RunStage(ulong seed, byte stage, byte choices, RunVariant variant)
        {
            Exists = true;
            Seed = seed;
            Stage = stage;
            Choices = choices;
            Variant = variant;
        }

        /// <summary>A match on its own, with longer warnings or like any other.</summary>
        public static RunStage Alone(bool longWarnings) => longWarnings ? new RunStage(RunVariant.Usual.With(true)) : default;

        private RunStage(RunVariant variant)
        {
            (Exists, Seed, Stage, Choices) = (false, 0ul, 0, 0);
            Variant = variant;
        }

        /// <param name="carry">Null for a match on its own.</param>
        public static RunStage Of(RunCarry carry) => carry == null ? default : new RunStage(carry.RunSeed, carry.Stage, carry.Choices, carry.Variant);

        /// <summary>The numbers may come from another machine.</summary>
        public bool IsValid(MatchConfig config) => !Exists || Stage < config.Run.stages.Count && Choices >> Stage == 0 && Variant.IsValid(config);

        /// <summary>The numbers this match is played with.</summary>
        /// <param name="original">As they come from the assets.</param>
        public MatchConfig RulesOf(MatchConfig original) => Exists || Variant.LongWarnings ? Variant.Apply(original) : original;

        public StagePlan Plan(RunConfig config) => RunPlanner.Stage(Seed, Stage, Choices, config);

        /// <summary>The level as the match uses it: one without a safe room gets a place that stands in for it.</summary>
        public LevelData LevelOf(LevelData level, MatchConfig config) =>
            Exists && Stage + 1 < config.Run.stages.Count && !level.Exit.Exists ? StageRules.WithImprovisedExit(level, config.Rescue) : level;

        public bool Equals(RunStage other) => Exists == other.Exists && Seed == other.Seed && Stage == other.Stage && Choices == other.Choices && Variant.Equals(other.Variant);
        public override bool Equals(object other) => other is RunStage stage && Equals(stage);
        public override int GetHashCode() => Seed.GetHashCode() ^ Stage << 8 ^ Choices;
    }
}
