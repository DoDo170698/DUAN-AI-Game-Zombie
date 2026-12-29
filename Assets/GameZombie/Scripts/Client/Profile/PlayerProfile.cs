using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using GameZombie.Sim;

namespace GameZombie.Client
{
    /// <summary>The run of one day, as it stands in the list of scores.</summary>
    internal sealed class DailyRow
    {
        /// <summary>As a number: 20261227.</summary>
        public int day;
        /// <summary>See <see cref="RunContent"/>: with another one the same day was another run.</summary>
        public int version;
        public int score, stages, escaped, countered, downs, seconds;
        public bool won;
        /// <summary>Its points are final.</summary>
        public bool closed;
        /// <summary>The player stopped before the end.</summary>
        public bool left;
    }

    /// <summary>
    /// What a player takes from one run to the next: what he has won, what he has unlocked and his scores. Nothing of it makes
    /// anybody stronger (roguelite-run/07-ly-do-quay-lai.md, section 4).
    /// </summary>
    internal sealed class PlayerProfile
    {
        public const int MostDays = 30;
        private const int MostRowsRead = 1000;
        private const int Format = 1;

        public int lastDifficulty = RunVariant.Normal;
        /// <summary>Runs won, by difficulty.</summary>
        public readonly int[] wins = new int[RunVariant.Difficulties];
        /// <summary>What he has done himself in all his matches. Which cards he has follows from it.</summary>
        public ChallengeProgress progress;
        /// <summary>One bit per card he has looked at since he got it. Only for the stamp on a new one.</summary>
        public uint cardsSeen;
        /// <summary>Runs won, by the survivor he was. The second card of a job needs one.</summary>
        public readonly int[] jobWins = new int[JobCards.Count];
        /// <summary>The survivor he chose last, and whether with the second card.</summary>
        public int lastJob;
        public bool lastSecond;
        /// <summary>One row per day, the newest day first.</summary>
        public readonly List<DailyRow> daily = new List<DailyRow>();

        public bool HasSecondCard(int survivorId) => jobWins[survivorId] > 0;

        /// <summary>The hard nights open with the first usual one that was won.</summary>
        public bool MayPlay(int difficulty) => difficulty != RunVariant.Hard || wins[RunVariant.Normal] > 0;

        /// <summary>The kind of night he played last, or the usual one when that is closed to him.</summary>
        public int NextDifficulty => MayPlay(lastDifficulty) ? lastDifficulty : RunVariant.Normal;

        /// <summary>The kind of night that waits under the enter key: the mild one until he has won a run, then the one he played last.</summary>
        public int OfferedDifficulty => wins.All(count => count == 0) ? RunVariant.Easy : NextDifficulty;

        public DailyRow Row(int day) => daily.Find(row => row.day == day);

        /// <summary>The highest score, the first of several.</summary>
        public DailyRow Best => daily.Where(row => row.closed && row.score > 0).OrderByDescending(row => row.score).ThenBy(row => row.day).FirstOrDefault();

        /// <summary>Another day in the list. The oldest ones make room for it, whatever the clock says.</summary>
        public void Add(DailyRow row)
        {
            daily.RemoveAll(other => other.day == row.day);
            if (daily.Count >= MostDays) daily.RemoveRange(MostDays - 1, daily.Count - MostDays + 1);
            int place = daily.FindIndex(other => other.day < row.day);
            daily.Insert(place < 0 ? daily.Count : place, row);
        }

        // The file --------------------------------------------------------------------------------

        public string ToJson()
        {
            var json = new StringBuilder("{\n");
            void Line(string key, string value, bool last = false) => json.Append("  \"").Append(key).Append("\": ").Append(value).Append(last ? "\n}\n" : ",\n");
            string Text(long value) => value.ToString(CultureInfo.InvariantCulture);
            Line("format", Text(Format));
            Line(nameof(lastDifficulty), Text(lastDifficulty));
            Line(nameof(wins), "[" + string.Join(", ", wins.Select(count => Text(count))) + "]");
            Line("helmetsKnocked", Text(progress.Helmets));
            Line("speakersBroken", Text(progress.Speakers));
            Line("headshots", Text(progress.Headshots));
            Line("revives", Text(progress.Revives));
            Line("hurtKills", Text(progress.HurtKills));
            Line("downedKills", Text(progress.DownedKills));
            Line("watchSeconds", Text(progress.WatchSeconds));
            Line("closeKills", Text(progress.CloseKills));
            Line("gatesOpened", Text(progress.Gates));
            Line("specialsKilled", Text(progress.Specials));
            Line("itemsFound", Text(progress.Finds));
            Line("standsHeld", Text(progress.Stands));
            Line(nameof(cardsSeen), Text(cardsSeen));
            Line(nameof(jobWins), "[" + string.Join(", ", jobWins.Select(count => Text(count))) + "]");
            Line(nameof(lastJob), Text(lastJob));
            Line(nameof(lastSecond), lastSecond ? "true" : "false");
            string rows = string.Join(",", daily.Select(row => "\n    { " + string.Join(", ", new[]
            {
                (nameof(row.day), Text(row.day)), (nameof(row.version), Text(row.version)), (nameof(row.score), Text(row.score)), (nameof(row.stages), Text(row.stages)),
                (nameof(row.escaped), Text(row.escaped)), (nameof(row.countered), Text(row.countered)), (nameof(row.downs), Text(row.downs)), (nameof(row.seconds), Text(row.seconds)),
                (nameof(row.won), row.won ? "true" : "false"), (nameof(row.closed), row.closed ? "true" : "false"), (nameof(row.left), row.left ? "true" : "false")
            }.Select(pair => "\"" + pair.Item1 + "\": " + pair.Item2)) + " }"));
            Line(nameof(daily), "[" + rows + (daily.Count > 0 ? "\n  " : "") + "]", last: true);
            return json.ToString();
        }

        /// <summary>
        /// Every value is read on its own, as in <see cref="GameSettings"/>, so a bad one costs only itself.
        /// <paramref name="complete"/> is false when anything had to be replaced.
        /// </summary>
        /// <param name="startingCards">Those everybody has from the start are nothing new to anybody.</param>
        /// <returns>Null when the text is no profile at all.</returns>
        public static PlayerProfile Parse(string json, uint startingCards, out bool complete)
        {
            complete = false;
            if (!IsWhole(json)) return null;
            bool all = true;
            string Raw(string text, string key, string pattern)
            {
                Match match = Regex.Match(text, "\"" + key + "\"\\s*:\\s*(" + pattern + ")\\s*(?=[,}])", RegexOptions.Singleline);
                if (!match.Success) all = false;
                return match.Success ? match.Groups[1].Value : null;
            }
            // Nobody gets that far by playing, but a number that is too long must not count as a wrong one.
            long Number(string text, string key, long fallback) => Raw(text, key, @"\d{1,18}") is string raw ? long.Parse(raw, CultureInfo.InvariantCulture) : fallback;
            int Count(string text, string key, int fallback = 0) => (int)Math.Min(int.MaxValue, Number(text, key, fallback));
            // Came with a later version: a file without it is as good as any other.
            int Later(string text, string key) => text.Contains("\"" + key + "\"") ? Count(text, key) : 0;
            bool Flag(string text, string key) => Raw(text, key, "true|false") == "true";

            var profile = new PlayerProfile();
            string days = Raw(json, nameof(daily), @"\[[^\[\]]*\]") ?? "";
            // The names in the rows must not be taken for others.
            string head = days.Length > 0 ? json.Replace(days, "[]") : json;
            if (Count(head, "format", Format) != Format) all = false;
            profile.lastDifficulty = Count(head, nameof(lastDifficulty), profile.lastDifficulty);
            if (profile.lastDifficulty >= RunVariant.Difficulties) (profile.lastDifficulty, all) = (RunVariant.Normal, false);
            void Counts(string key, int[] into)
            {
                string[] counts = (Raw(head, key, @"\[[^\[\]{}]*\]") ?? "[]").Trim('[', ']').Split(',');
                for (int i = 0; i < into.Length; i++)
                    if (i >= counts.Length || !int.TryParse(counts[i], NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite, CultureInfo.InvariantCulture, out into[i])) all = false;
            }
            bool IsThere(string key) => head.Contains("\"" + key + "\"");
            Counts(nameof(wins), profile.wins);
            if (IsThere(nameof(jobWins))) Counts(nameof(jobWins), profile.jobWins);
            profile.lastJob = Later(head, nameof(lastJob));
            if (!JobCards.IsSurvivor(profile.lastJob)) (profile.lastJob, all) = (0, false);
            profile.lastSecond = IsThere(nameof(lastSecond)) && Flag(head, nameof(lastSecond));
            profile.progress = new ChallengeProgress
            {
                Helmets = Count(head, "helmetsKnocked"), Speakers = Count(head, "speakersBroken"), Headshots = Count(head, "headshots"), CloseKills = Count(head, "closeKills"),
                Gates = Later(head, "gatesOpened"), Specials = Later(head, "specialsKilled"), Finds = Later(head, "itemsFound"), Stands = Later(head, "standsHeld")
            };
            (profile.progress.Revives, profile.progress.HurtKills) = (Later(head, "revives"), Later(head, "hurtKills"));
            (profile.progress.DownedKills, profile.progress.WatchSeconds) = (Later(head, "downedKills"), Later(head, "watchSeconds"));
            // Whatever an older version has written there: a card that everybody has is not called new.
            profile.cardsSeen = startingCards | (uint)Math.Min(uint.MaxValue, Number(head, nameof(cardsSeen), startingCards));
            int read = 0;
            foreach (Match match in Regex.Matches(days, @"\{[^{}]*\}"))
            {
                // The game never writes that many. Whoever did must not make it wait.
                if (++read > MostRowsRead)
                {
                    all = false;
                    break;
                }
                string text = match.Value;
                var row = new DailyRow
                {
                    day = Count(text, nameof(DailyRow.day)), version = Count(text, nameof(DailyRow.version)), score = Count(text, nameof(DailyRow.score)), stages = Count(text, nameof(DailyRow.stages)),
                    escaped = Count(text, nameof(DailyRow.escaped)), countered = Count(text, nameof(DailyRow.countered)), downs = Count(text, nameof(DailyRow.downs)),
                    seconds = Count(text, nameof(DailyRow.seconds)), won = Flag(text, nameof(DailyRow.won)), closed = Flag(text, nameof(DailyRow.closed)), left = Flag(text, nameof(DailyRow.left))
                };
                if (DailyRun.TryDate(row.day, out _) && row.version > 0 && profile.Row(row.day) == null) profile.daily.Add(row);
                else all = false;
            }
            profile.daily.Sort((a, b) => b.day.CompareTo(a.day));
            if (profile.daily.Count > MostDays) profile.daily.RemoveRange(MostDays, profile.daily.Count - MostDays);
            complete = all;
            return profile;
        }

        /// <summary>One object from the first brace to the last, whatever is in it. Half a file is none.</summary>
        private static bool IsWhole(string json)
        {
            string text = (json ?? "").Trim();
            if (text.Length < 2 || text[0] != '{') return false;
            var open = new Stack<char>();
            bool quoted = false;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (quoted)
                {
                    if (c == '\\') i++;
                    else if (c == '"') quoted = false;
                }
                else if (c == '"') quoted = true;
                else if (c == '{' || c == '[') open.Push(c);
                else if (c == '}' || c == ']')
                {
                    if (open.Count == 0 || open.Pop() != (c == '}' ? '{' : '[')) return false;
                    if (open.Count == 0) return i == text.Length - 1;
                }
            }
            return false;
        }
    }
}
