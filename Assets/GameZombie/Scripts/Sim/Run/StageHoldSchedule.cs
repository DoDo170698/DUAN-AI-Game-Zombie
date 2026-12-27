using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>Waves of the stand in front of a safe room, as pure functions of the time (04-game-design.md, section 1.3).</summary>
    internal static class StageHoldSchedule
    {
        private const float Tolerance = 0.001f;

        /// <summary>
        /// How many waves should have been ordered so far. The last one is announced, so its order goes out earlier by the
        /// time of the warning.
        /// </summary>
        /// <param name="bellSeconds">With D4 every wave is told so long before.</param>
        public static int WavesDue(StageHold hold, float elapsed, float warningSeconds, float bellSeconds = 0f)
        {
            int due = 0;
            while (due < hold.waves.Count && hold.waves[due].at - UnityEngine.Mathf.Max(bellSeconds, IsLast(hold, due) ? warningSeconds : 0f) <= elapsed + Tolerance) due++;
            return due;
        }

        public static bool IsLast(StageHold hold, int wave) => wave == hold.waves.Count - 1;
    }
}
