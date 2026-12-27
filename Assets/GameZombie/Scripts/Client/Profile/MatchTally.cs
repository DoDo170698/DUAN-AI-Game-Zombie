using GameZombie.Sim;

namespace GameZombie.Client
{
    /// <summary>What one match adds to the profile of whoever plays at this machine.</summary>
    internal sealed class MatchTally
    {
        private readonly IMatchView _view;
        private readonly RunStage _stage;
        private readonly int _seat;
        private readonly ChallengeCounter _own;
        private bool _winTaken;

        /// <param name="stage">What the match is a stage of.</param>
        /// <param name="seat">The survivor of the player.</param>
        /// <param name="body">The one he is in now: another one when he has died before.</param>
        public MatchTally(IMatchView view, RunStage stage, int seat, int body)
        {
            _view = view;
            _stage = stage;
            _seat = seat;
            _own = new ChallengeCounter(view, body);
        }

        public IMatchView View => _view;
        /// <summary>Special zombies the whole team has brought down the right way.</summary>
        public int Countered { get; private set; }

        public void OnEvent(in GameplayEvent e)
        {
            _own.OnEvent(e, _seat);
            if (e.Type == GameplayEventType.SpecialKilled && e.Param2 == 1) Countered++;
        }

        /// <summary>At the end of the match and when he leaves it. Everything counts once.</summary>
        public void AddTo(PlayerProfile profile)
        {
            profile.progress += _own.Take();
            // A match on its own is no night that could be won.
            bool won = _stage.Exists && _view.Match.Phase == MatchPhase.Ended && _view.Match.Result == MatchResult.Won && _own.Body >= 0 && _view.Survivor(_own.Body).IsHuman;
            if (!won || _winTaken) return;
            _winTaken = true;
            profile.wins[_stage.Variant.Difficulty]++;
            // Whoever ended in the body of a bot has still played the run in his own job.
            if (JobCards.AreOn(_view.Config) && JobCards.IsSurvivor(_seat)) profile.jobWins[_seat]++;
        }
    }
}
