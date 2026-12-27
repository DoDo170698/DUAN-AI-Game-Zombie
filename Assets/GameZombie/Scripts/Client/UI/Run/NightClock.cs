using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>What a clock in the town would show. Only for the eye: nothing depends on it (07-ly-do-quay-lai.md, section 2).</summary>
    internal static class NightClock
    {
        private const int DayMinutes = 24 * 60;
        /// <summary>Of every stage: when it begins, when the bus or the next shop is due, and the seconds that usually takes.</summary>
        private static readonly (int From, int To, float Seconds)[] Stages =
        {
            (22 * 60, 23 * 60 + 30, 360f), (23 * 60 + 45, DayMinutes + 90, 375f), (DayMinutes + 105, DayMinutes + 225, 390f), (DayMinutes + 240, DayMinutes + 300, 500f)
        };

        /// <param name="stage">0 for the first.</param>
        /// <param name="elapsed">Seconds in this stage.</param>
        public static string At(int stage, float elapsed)
        {
            (int from, int to, float seconds) = Stages[Mathf.Clamp(stage, 0, Stages.Length - 1)];
            int minutes = (from + Mathf.FloorToInt((to - from) * Mathf.Clamp01(elapsed / seconds))) % DayMinutes;
            return (minutes / 60).ToString("00") + ":" + (minutes % 60).ToString("00");
        }
    }
}
