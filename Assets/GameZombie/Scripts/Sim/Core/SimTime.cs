using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>Fixed simulation step. Long timers count ticks so they do not drift.</summary>
    public static class SimTime
    {
        public const int TicksPerSecond = 60;
        public const float TickSeconds = 1f / TicksPerSecond;

        /// <summary>Tolerance for float timers that are stepped down tick by tick.</summary>
        internal const float Epsilon = 1e-4f;

        public static uint ToTicks(float seconds) => (uint)Mathf.Max(0, Mathf.RoundToInt(seconds * TicksPerSecond));
        public static float ToSeconds(uint ticks) => (float)(ticks / (double)TicksPerSecond);
    }
}
