using System;
using System.Collections.Generic;
using System.IO;
using GameZombie.Sim;

namespace GameZombie.Client
{
    /// <summary>
    /// What the picture of a run tells. Copied when the results open: the match may be gone by the time anybody wants the picture.
    /// </summary>
    internal sealed class TripSummary
    {
        internal readonly struct Person
        {
            public readonly int Id;
            public readonly string Name;
            public readonly bool IsBot;
            public readonly RunTitle Title;
            /// <summary>One bit per card.</summary>
            public readonly uint Cards;
            public readonly SurvivorOutcome Outcome;

            public Person(int id, string name, bool isBot, RunTitle title, uint cards, SurvivorOutcome outcome) =>
                (Id, Name, IsBot, Title, Cards, Outcome) = (id, name, isBot, title, cards, outcome);
        }

        public MatchConfig Config { get; private set; }
        /// <summary>The last stage the team was in.</summary>
        public RunStage Stage { get; private set; }
        public bool Won { get; private set; }
        /// <summary>By survivor id.</summary>
        public Person[] People { get; private set; }
        public uint TeamCards { get; private set; }
        /// <summary>Of the whole run, below zero when this machine does not know.</summary>
        public int Seconds { get; private set; }
        /// <summary>What a clock in the town showed at the end.</summary>
        public string Clock { get; private set; }
        /// <summary>As in <see cref="DailyRun.DayOf"/>.</summary>
        public int Day { get; private set; }
        /// <summary>The run of the day, with or without points in the list.</summary>
        public bool IsDaily { get; private set; }
        public bool IsPractice { get; private set; }
        public int Score { get; private set; }
        /// <summary>What is worth telling, in the order it happened.</summary>
        public IReadOnlyList<Moment> Moments { get; set; } = Array.Empty<Moment>();
        /// <summary>Where the picture is, null as long as nobody has saved it.</summary>
        public string SavedAs { get; private set; }

        /// <param name="titles">By survivor id.</param>
        /// <param name="ownName">What the player calls himself, null when he plays under the name of his character.</param>
        /// <param name="secondsBefore">Of the stages behind the team, below zero when nobody knows.</param>
        /// <param name="daily">Null when it was no run of the day.</param>
        /// <param name="day">Of a run that was none.</param>
        public static TripSummary Of(IMatchView view, RunStage stage, int playerId, RunTitle[] titles, string ownName, double secondsBefore, DailyRuns daily, int day)
        {
            MatchState match = view.Match;
            var trip = new TripSummary
            {
                Config = view.Config, Stage = stage, Won = match.Result == MatchResult.Won, People = new Person[view.SurvivorCount], TeamCards = view.Cards.Team.Owned,
                Seconds = secondsBefore < 0d ? -1 : (int)(secondsBefore + match.Elapsed), Clock = NightClock.At(stage.Stage, match.Elapsed), Day = daily?.Day ?? day,
                IsDaily = daily != null, IsPractice = daily != null && daily.Practice, Score = daily?.Score.Total ?? 0
            };
            for (int id = 0; id < trip.People.Length; id++)
            {
                ref readonly SurvivorState s = ref view.Survivor(id);
                // Outside a room there is one person, whatever body he is in.
                bool bot = UiText.Room != null ? UiText.IsBot(id) : id != playerId;
                string name = UiText.Room == null && !bot && ownName != null ? ownName : UiText.Name(id);
                trip.People[id] = new Person(id, name, bot, titles[id], view.Cards.Hand(id).Owned, s.Stats.Outcome);
            }
            return trip;
        }

        /// <summary>The same run on the same day has the same name, whoever makes the picture.</summary>
        public string FileName => "Chuyen-" + (Day / 10000).ToString("0000") + "-" + (Day / 100 % 100).ToString("00") + "-" + (Day % 100).ToString("00") + "-" + Stage.Seed;

        /// <summary>Writes the picture once. An older one of the same name stays: it may show another try at the same run.</summary>
        /// <returns>False when the folder or the disk does not take it.</returns>
        public bool Save(string folder, byte[] png)
        {
            if (SavedAs != null) return true;
            try
            {
                Directory.CreateDirectory(folder);
                string path = Path.Combine(folder, FileName + ".png");
                for (int i = 2; File.Exists(path); i++) path = Path.Combine(folder, FileName + "-" + i + ".png");
                string fresh = path + ".tmp";
                File.WriteAllBytes(fresh, png);
                File.Move(fresh, path);
                SavedAs = path;
                return true;
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                UnityEngine.Debug.LogWarning("Cannot write a picture into " + folder + ": " + error.Message);
                return false;
            }
        }
    }
}
