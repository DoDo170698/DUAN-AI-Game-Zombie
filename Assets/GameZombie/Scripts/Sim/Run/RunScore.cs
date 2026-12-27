using System;

namespace GameZombie.Sim
{
    /// <summary>What a run is worth, part by part (07-ly-do-quay-lai.md, section 2). Other factors need another <see cref="RunContent.Version"/>.</summary>
    public readonly struct RunScore
    {
        public const int PerStage = 1000, PerEscaped = 200, PerCountered = 50, PerSecond = 2, PerDown = 50;
        /// <summary>Whoever is faster gets something for it.</summary>
        public const double ParSeconds = 1800.0;

        /// <summary>In points. Downs is what is taken off, as a positive number.</summary>
        public readonly int Stages, Escaped, Countered, Seconds, Downs;

        /// <param name="stages">Stages behind the team; all of them when it won.</param>
        /// <param name="escaped">Survivors on the bus. They and the time count only after a rescue.</param>
        /// <param name="countered">Special zombies of the whole run that were brought down the right way.</param>
        /// <param name="seconds">Of all stages together.</param>
        /// <param name="downs">How often any of the six went down.</param>
        public RunScore(int stages, bool won, int escaped, int countered, double seconds, int downs)
        {
            Stages = PerStage * stages;
            Escaped = won ? PerEscaped * escaped : 0;
            Countered = PerCountered * countered;
            Seconds = won ? PerSecond * (int)Math.Max(0.0, Math.Floor(ParSeconds - seconds)) : 0;
            Downs = PerDown * downs;
        }

        public int Total => Math.Max(0, Stages + Escaped + Countered + Seconds - Downs);
    }
}
