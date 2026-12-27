using System;
using System.Globalization;

namespace GameZombie.Sim
{
    /// <summary>
    /// The run of a day: everybody who plays it on the same day with the same build gets the same town, the same special
    /// zombies and the same cards (07-ly-do-quay-lai.md, section 2).
    /// </summary>
    public static class DailyRun
    {
        /// <summary>The usual night with every card, whatever the player has unlocked.</summary>
        public static RunVariant Variant => RunVariant.Usual;

        /// <summary>The one job everybody has in it.</summary>
        public static Job JobOf(ulong seed) => (Job)(1 + new SimRandom(seed, RandomStream.Cards, uint.MaxValue).Range(0, JobCards.Count));

        /// <summary>A day begins at midnight in Viet Nam, wherever the machine is.</summary>
        private static readonly TimeSpan FromUtc = TimeSpan.FromHours(7);

        /// <summary>As a number: 20261227.</summary>
        public static int DayOf(DateTime utc)
        {
            DateTime there = utc + FromUtc;
            return there.Year * 10000 + there.Month * 100 + there.Day;
        }

        /// <summary>How long the day still lasts.</summary>
        public static TimeSpan LeftOf(DateTime utc)
        {
            DateTime there = utc + FromUtc;
            return there.Date.AddDays(1) - there;
        }

        /// <summary>False for a number that is no day at all.</summary>
        public static bool TryDate(int day, out DateTime date) =>
            DateTime.TryParseExact(day.ToString("D8", CultureInfo.InvariantCulture), "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date);

        /// <param name="version">Of the content, see <see cref="RunContent"/>.</param>
        public static ulong SeedOf(int day, int version)
        {
            ulong hash = 14695981039346656037ul;
            foreach (char c in day.ToString("D8", CultureInfo.InvariantCulture) + "|" + version.ToString(CultureInfo.InvariantCulture))
                hash = unchecked((hash ^ c) * 1099511628211ul);
            return hash;
        }
    }
}
