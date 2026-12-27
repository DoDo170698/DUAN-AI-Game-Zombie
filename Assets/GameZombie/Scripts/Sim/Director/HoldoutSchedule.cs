using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>Waves of the last stand, as pure functions of the time (04-game-design.md section 5.5).</summary>
    internal static class HoldoutSchedule
    {
        private const float Tolerance = 0.001f;

        /// <summary>How many ordinary waves should have been ordered so far.</summary>
        /// <param name="bellSeconds">With D4 every wave is told so long before.</param>
        public static int WavesDue(HoldoutConfig config, float holdoutSeconds, float remaining, float bellSeconds = 0f)
        {
            float elapsed = holdoutSeconds - remaining;
            int due = 0;
            for (float at = config.firstWaveDelay; at - bellSeconds <= elapsed + Tolerance; at += config.waveInterval)
            {
                if (holdoutSeconds - at < config.waveSkipRemaining - Tolerance) break;
                due++;
            }
            return due;
        }

        /// <summary>When a wave comes, counted from the call.</summary>
        public static float WaveAt(HoldoutConfig config, int index) => config.firstWaveDelay + config.waveInterval * index;

        public static int WaveSize(HoldoutConfig config, int index) =>
            Mathf.Min(config.waveBaseSize + config.waveSizeStep * index, config.waveSizeMax);

        /// <summary>The final wave is ordered early enough for its warning to end at finalWaveRemaining.</summary>
        public static bool FinalWaveDue(HoldoutConfig config, float remaining, float bellSeconds = 0f) =>
            remaining <= config.finalWaveRemaining + Mathf.Max(config.finalWaveWarningSeconds, bellSeconds) + Tolerance;
    }
}
