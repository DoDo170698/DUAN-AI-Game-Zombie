using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>In the order of UiText.Titles.</summary>
    internal enum RunTitle { ToTheEnd, Voice, Whisperer, Gatekeeper, NotDoneYet, Doctor, Marksman, Sweeper, HelmetsOff, NoBlinking, MusicOff }

    /// <summary>
    /// One title for everybody after a match (roguelite-run/04-ui-spec.md section 5): what a survivor did that stands out most
    /// from the average of the team. No title twice, none for a zero, and the best fitting ones are given first.
    /// </summary>
    internal static class RunTitles
    {
        private const int ShotsForMarksman = 30;
        private static readonly RunTitle[] Order =
        {
            RunTitle.Voice, RunTitle.Whisperer, RunTitle.Gatekeeper, RunTitle.NotDoneYet, RunTitle.Doctor, RunTitle.Marksman, RunTitle.Sweeper, RunTitle.HelmetsOff,
            RunTitle.NoBlinking, RunTitle.MusicOff
        };

        /// <param name="stats">By survivor id.</param>
        public static RunTitle[] Choose(SurvivorStats[] stats)
        {
            var titles = new RunTitle[stats.Length];
            var fit = new float[Order.Length, stats.Length];
            for (int t = 0; t < Order.Length; t++) Measure(Order[t], stats, fit, t);
            while (true)
            {
                int title = -1, who = -1;
                float best = 0f;
                for (int t = 0; t < Order.Length; t++)
                    for (int id = 0; id < stats.Length; id++)
                    {
                        if (fit[t, id] <= best) continue;
                        best = fit[t, id];
                        (title, who) = (t, id);
                    }
                if (title < 0) return titles;
                titles[who] = Order[title];
                for (int id = 0; id < stats.Length; id++) fit[title, id] = 0f;
                for (int t = 0; t < Order.Length; t++) fit[t, who] = 0f;
            }
        }

        /// <summary>
        /// Only the best of the team can get a title. How well it fits is how far that number is from the average of the team, in
        /// shares of the average, so kills and revives can be compared.
        /// </summary>
        private static void Measure(RunTitle title, SurvivorStats[] stats, float[,] fit, int row)
        {
            float sum = 0f, best = 0f;
            int winner = -1, count = 0;
            bool least = title == RunTitle.Whisperer;
            for (int id = 0; id < stats.Length; id++)
            {
                float value = Value(title, stats[id]);
                if (title == RunTitle.Gatekeeper && value <= 0f || title == RunTitle.Marksman && stats[id].ShotsFired < ShotsForMarksman) continue;
                sum += value;
                count++;
                if (value <= 0f || winner >= 0 && (least ? value >= best : value <= best)) continue;
                best = value;
                winner = id;
            }
            if (winner < 0 || count < 2) return;
            // Being last into the bus is a matter of seconds; what counts is only that somebody was.
            float average = sum / count;
            fit[row, winner] = title == RunTitle.Gatekeeper ? 0.5f : Mathf.Abs(best - average) / average;
        }

        private static float Value(RunTitle title, in SurvivorStats s)
        {
            switch (title)
            {
                case RunTitle.Voice: return s.ZombiesLured;
                case RunTitle.Whisperer: return s.NoiseMade;
                case RunTitle.Gatekeeper: return s.Outcome == SurvivorOutcome.Escaped ? s.LastZoneEntryTick : 0f;
                case RunTitle.NotDoneYet: return s.KillsWhileDowned;
                case RunTitle.Doctor: return s.RevivesDone;
                case RunTitle.Marksman: return s.ShotsHit > 0 ? (float)s.Headshots / s.ShotsFired : 0f;
                case RunTitle.Sweeper: return s.Kills;
                case RunTitle.HelmetsOff: return s.HelmetsKnocked;
                case RunTitle.NoBlinking: return s.WatchTicks;
                case RunTitle.MusicOff: return s.SpeakersBroken;
                default: return 0f;
            }
        }
    }
}
