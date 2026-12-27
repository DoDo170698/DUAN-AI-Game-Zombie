using System;
using System.Linq;
using GameZombie.Host;
using GameZombie.Sim;

namespace GameZombie.Client
{
    /// <summary>What the player can do with the run of the day.</summary>
    internal enum DailyState
    {
        /// <summary>The one that counts is still to come today.</summary>
        Fresh,
        /// <summary>It waits between two stages, from today or from an earlier day.</summary>
        Waiting,
        /// <summary>The points of today are final. From now on it is practice.</summary>
        Done
    }

    /// <summary>
    /// The run of the day on this machine: one that counts for every day, then as many as the player likes
    /// (roguelite-run/07-ly-do-quay-lai.md, section 2). It keeps the list of scores and the run between two stages in step,
    /// however the game ended.
    /// </summary>
    internal sealed class DailyRuns
    {
        private readonly ProfileStore _profile;
        private readonly Func<DateTime> _utcNow;
        /// <summary>Of the run that is being played; null for practice.</summary>
        private DailyRow _row;
        /// <summary>Special zombies countered in the stages behind the team.</summary>
        private int _countered;

        /// <param name="director">With a file of its own, so it never costs the player another run.</param>
        public DailyRuns(ProfileStore profile, RunDirector director, Func<DateTime> utcNow)
        {
            _profile = profile;
            Run = director;
            _utcNow = utcNow;
            Check();
        }

        public RunDirector Run { get; }
        public int Today => DailyRun.DayOf(_utcNow());
        public TimeSpan LeftToday => DailyRun.LeftOf(_utcNow());

        /// <summary>The day of the run that has been chosen, also when midnight has passed since.</summary>
        public int Day { get; private set; }
        /// <summary>It is played for fun: the day has its points already.</summary>
        public bool Practice { get; private set; }
        public ulong Seed => DailyRun.SeedOf(Day, RunContent.Version);
        /// <summary>What the run has come to, at the end of the last stage or when the player left.</summary>
        public RunScore Score { get; private set; }

        /// <summary>The row of the run that can go on, null when there is none.</summary>
        public DailyRow Waiting { get; private set; }
        /// <summary>The stage it goes on with, 0 for the first.</summary>
        public int WaitingStage { get; private set; }
        /// <summary>The row of a run that should be there and could not go on any more. The player is told once.</summary>
        public DailyRow Lost { get; private set; }
        public DailyRow OfToday => _profile.Current.Row(Today);
        public DailyState State => Waiting != null ? DailyState.Waiting : OfToday != null ? DailyState.Done : DailyState.Fresh;

        /// <summary>
        /// The game may have ended at any moment, and files come and go. Every open row without its run was left on the way and
        /// gets its final points, and a run without its row is thrown away. Not while one is being played.
        /// </summary>
        public void Check()
        {
            RunCarry kept = Run.Kept(out _);
            Waiting = null;
            // Points are final only once it is certain that the run is gone.
            if (Run.KeptIsUnread) return;
            DailyRow[] open = _profile.Current.daily.Where(row => !row.closed).ToArray();
            foreach (DailyRow row in open)
            {
                if (Waiting == null && kept != null && row.version == RunContent.Version && kept.RunSeed == DailyRun.SeedOf(row.day, row.version))
                {
                    Waiting = row;
                    WaitingStage = kept.Stage;
                }
                else Lost = row;
            }
            if (open.Any(row => row != Waiting))
                _profile.Edit(_ =>
                {
                    foreach (DailyRow row in open) row.closed = row.left = row != Waiting;
                });
            if (kept != null && Waiting == null) Forget();
        }

        /// <summary>Throws away the run between two stages.</summary>
        private void Forget()
        {
            Waiting = null;
            Run.Saves = true;
            Run.Abandon();
        }

        /// <summary>The player wants the run of today. From here on the day is fixed.</summary>
        public void Choose()
        {
            Day = Today;
            Practice = _profile.Current.Row(Day) != null;
        }

        /// <summary>The level is loaded next. A run that counts is in the list before anything can go wrong.</summary>
        /// <param name="survivor">Who the player is: the one with the job of the day.</param>
        public void Begin(int survivor = 0)
        {
            Waiting = Lost = _row = null;
            _countered = 0;
            Score = default;
            // Nothing else writes the list between the two, but one row per day is worth the look.
            Practice |= _profile.Current.Row(Day) != null;
            if (!Practice)
            {
                _row = new DailyRow { day = Day, version = RunContent.Version };
                _profile.Edit(profile => profile.Add(_row));
            }
            Run.Saves = !Practice;
            Run.Begin(Seed, DailyRun.Variant, survivor);
        }

        /// <returns>False when the kept run is gone; its points are final then.</returns>
        public bool Continue()
        {
            DailyRow row = Waiting;
            Run.Saves = true;
            if (row == null || !Run.Continue())
            {
                Check();
                return false;
            }
            Waiting = Lost = null;
            (Day, Practice, _row, _countered) = (row.day, false, row, row.countered);
            return true;
        }

        /// <summary>The run of an earlier day is not worth going on with. Its points stay as they are, and the turn of today is not used by this.</summary>
        public void GiveUp()
        {
            DailyRow row = Waiting;
            if (row == null) return;
            Forget();
            _profile.Edit(_ => row.closed = row.left = true);
        }

        /// <summary>The match of a stage is over. Before the director goes on: he still knows what the team had brought along.</summary>
        /// <param name="countered">Special zombies brought down the right way in this stage.</param>
        public void StageEnded(IMatchView view, int countered) => Note(view, countered, view.Match.Result != MatchResult.StageCleared, left: false);

        /// <summary>The player leaves in the middle of a stage: it counts as lost, and nothing of the run is kept.</summary>
        public void Leave(IMatchView view, int countered)
        {
            Note(view, countered, over: true, left: true);
            Run.Abandon();
        }

        private void Note(IMatchView view, int countered, bool over, bool left)
        {
            RunCarry before = Run.Carry;
            if (before == null) return;
            MatchState match = view.Match;
            bool won = match.Result == MatchResult.Won;
            int downs = 0;
            for (int id = 0; id < view.SurvivorCount; id++) downs += view.Survivor(id).Stats.TimesDowned;
            _countered += countered;
            int stages = before.Stage + (won || match.Result == MatchResult.StageCleared ? 1 : 0);
            double seconds = (double)before.Elapsed + match.Elapsed;
            Score = new RunScore(stages, won, match.EscapedCount, _countered, seconds, downs);
            if (_row == null) return;
            _profile.Edit(_ =>
            {
                (_row.score, _row.stages, _row.countered, _row.downs, _row.seconds) = (Score.Total, stages, _countered, downs, (int)seconds);
                (_row.escaped, _row.won, _row.closed, _row.left) = (won ? match.EscapedCount : 0, won, over, left);
            });
        }
    }
}
