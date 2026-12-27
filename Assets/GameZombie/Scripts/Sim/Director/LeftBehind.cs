using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>
    /// Zombies a team ran past. Every way has a number of them. Those that are neither dead nor on their way to the team when the
    /// breaker is thrown or the rescue is called come to the stand in waves, before its own, and it lasts so much longer. Whoever
    /// clears the way owes nothing, and whoever runs has the same fight later (04-game-design.md of the roguelite run, section 1.3).
    /// </summary>
    public static class LeftBehind
    {
        /// <summary>The waves they would make if the stand began now.</summary>
        public static int Waves(IMatchView view) => Mathf.Max(0, Owed(view) - Coming(view)) / view.Config.Director.leftBehindWave;

        /// <summary>
        /// Those on their way to a team that owes nothing. They are the beginning of the first wave of the stand, so that it does
        /// not come on top of a horde.
        /// </summary>
        public static int Early(IMatchView view) => Mathf.Max(0, Coming(view) - Mathf.Max(0, Owed(view)));

        /// <summary>How much longer the stand is with them.</summary>
        public static float Seconds(int waves, DirectorConfig config) => waves * config.leftBehindWaveSeconds;

        /// <summary>How many of them should have been ordered so long after the call. The first one comes at once.</summary>
        /// <param name="bellSeconds">With D4 every later one is told so long before.</param>
        public static int WavesDue(int waves, float elapsed, DirectorConfig config, float bellSeconds = 0f) =>
            Mathf.Clamp(Mathf.FloorToInt((elapsed + bellSeconds) / config.leftBehindWaveSeconds + 0.001f) + 1, 0, waves);

        private static int Owed(IMatchView view)
        {
            ref readonly RunViewState run = ref view.Run.State;
            // In the rain fewer of them hear the team, and nobody owes the others.
            int all = run.StageCount > 0 ? Mathf.RoundToInt(view.Config.Run.stages[run.Stage].wayZombies * RunRules.HearingScale(view))
                : BossSystem.ComesTo(view) ? view.Config.Boss.wayZombies : 0;
            return all - view.Match.ZombiesKilled;
        }

        private static int Coming(IMatchView view)
        {
            int coming = 0;
            for (int slot = 0; slot < view.Zombies.Capacity; slot++)
            {
                ZombieMode mode = view.Zombies.Get(slot).Mode;
                if (mode != ZombieMode.Inactive && mode != ZombieMode.Idle && mode != ZombieMode.Wander) coming++;
            }
            return coming;
        }
    }
}
