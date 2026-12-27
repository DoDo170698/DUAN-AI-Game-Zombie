using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>Preparing, Advancing, Holdout, Boarding, Ended, and the final result.</summary>
    internal sealed class MatchFlow
    {
        private readonly SimContext _ctx;
        private readonly IMatchView _view;
        private readonly RescueConfig _config;
        /// <summary>Null for a match that belongs to no run.</summary>
        private readonly StageFlow _stage;
        private uint _phaseStartTick, _phaseEndTick, _allInsideTicks;

        public MatchFlow(SimContext ctx, IMatchView view, StageFlow stage)
        {
            _stage = stage;
            _ctx = ctx;
            _view = view;
            _config = ctx.Config.Rescue;
        }

        public void BeginAdvancing()
        {
            _ctx.Match.Phase = MatchPhase.Advancing;
            _ctx.Events.Emit(new GameplayEvent { Type = GameplayEventType.MatchStarted, ActorId = -1 });
        }

        public void CallRescue(int survivorId)
        {
            ref MatchState match = ref _ctx.Match;
            if (match.Phase != MatchPhase.Advancing) return;
            // The boss has no clock: the stand is over when he is. The one here runs until he comes, after those the team ran past.
            _ctx.LeftBehind = _ctx.Boss != null ? LeftBehind.Waves(_view) : 0;
            match.HoldoutSeconds = _ctx.Boss != null ? LeftBehind.Seconds(_ctx.LeftBehind, _ctx.Config.Director) : HoldoutSeconds(_config, match.Elapsed);
            Enter(MatchPhase.Holdout, match.HoldoutSeconds);
            _ctx.Boss?.Begin(match.HoldoutSeconds);
            _ctx.Events.Emit(new GameplayEvent
            {
                Type = GameplayEventType.RescueCalled, ActorId = survivorId, Position = _ctx.Level.RadioPosition,
                Value = match.HoldoutSeconds, Amount = _ctx.LeftBehind
            });
        }

        public void ThrowBreaker(int survivorId) => _stage?.ThrowBreaker(survivorId, this);
        public void ShutDoor(int survivorId) => _stage?.ShutDoor(survivorId, this);
        public void VoteForRoad(int survivorId, int place) => _stage?.VoteForRoad(survivorId, place);

        internal static float HoldoutSeconds(RescueConfig config, float elapsed) =>
            Mathf.Clamp(config.rescueEarliestArrival - elapsed, config.holdoutMin, config.holdoutMax);

        /// <summary>The radio siren. Runs with the other noise sources, before zombies listen. The boss is loud enough without it.</summary>
        public void EmitNoise()
        {
            if (_ctx.Match.Phase != MatchPhase.Holdout || _ctx.Boss != null || RunRules.DoorIsOpen(_view)) return;
            HoldoutConfig holdout = _ctx.Config.Holdout;
            uint interval = System.Math.Max(1u, SimTime.ToTicks(holdout.rescueNoiseInterval));
            if ((_ctx.Match.Tick - _phaseStartTick) % interval != 0) return;
            _ctx.Noise.Emit(new NoiseEvent
            {
                Position = RunRules.LeadsToSafeRoom(_view) ? _ctx.Level.Exit.Breaker : _ctx.Level.RadioPosition, Radius = holdout.rescueNoiseRadius, Kind = NoiseKind.Rescue,
                SourceSurvivorId = -1
            });
        }

        /// <summary>Last rule of the tick. Losing the team is checked first, so a tie is a loss (BR-26).</summary>
        public void Tick()
        {
            ref MatchState match = ref _ctx.Match;
            NoteZoneEntries();
            if (!AnyHealthy(insideOnly: false))
            {
                End(MatchResult.Lost, LossReason.TeamDown);
                return;
            }
            if (_stage != null && _stage.Tick(this)) return;
            if (match.Phase != MatchPhase.Holdout && match.Phase != MatchPhase.Boarding) return;

            bool timeUp = TimeIsUp();
            if (match.Phase == MatchPhase.Holdout)
            {
                if (_ctx.Boss != null ? !_ctx.Boss.IsOver : !timeUp) return;
                Enter(MatchPhase.Boarding, _config.boardingSeconds);
                _allInsideTicks = 0;
                _ctx.Events.Emit(new GameplayEvent
                {
                    Type = GameplayEventType.RescueArrived, ActorId = -1, Position = _ctx.Level.RescueZoneCenter, Value = _config.boardingSeconds
                });
                return;
            }

            _allInsideTicks = EveryoneInside() ? _allInsideTicks + 1 : 0;
            bool closeEarly = _allInsideTicks > 0 && _allInsideTicks >= SimTime.ToTicks(_config.boardingEarlyCloseSeconds);
            if (!timeUp && !closeEarly) return;

            _ctx.Events.Emit(new GameplayEvent { Type = GameplayEventType.ZoneClosed, ActorId = -1, Position = _ctx.Level.RescueZoneCenter });
            if (AnyHealthy(insideOnly: true)) End(MatchResult.Won, LossReason.None);
            else End(MatchResult.Lost, LossReason.ZoneEmpty);
        }

        /// <summary>Of the current phase. Also tells the match how much is left.</summary>
        public bool TimeIsUp()
        {
            bool timeUp = _ctx.Match.Tick >= _phaseEndTick;
            _ctx.Match.PhaseTimeLeft = timeUp ? 0f : SimTime.ToSeconds(_phaseEndTick - _ctx.Match.Tick);
            return timeUp;
        }

        /// <summary>The team is on its way into the next one; nobody has escaped yet.</summary>
        public void EndStage()
        {
            _ctx.Match.Phase = MatchPhase.Ended;
            _ctx.Match.Result = MatchResult.StageCleared;
            _ctx.Match.PhaseTimeLeft = 0f;
        }

        private void NoteZoneEntries()
        {
            for (int id = 0; id < _ctx.Survivors.Length; id++)
            {
                bool inside = _ctx.Survivors[id].Life != LifeState.Dead && RescueZone.Contains(_view, _ctx.Survivors[id].Position);
                if (inside && !_ctx.Runtime[id].InRescueZone) _ctx.Survivors[id].Stats.LastZoneEntryTick = (int)_ctx.Match.Tick;
                _ctx.Runtime[id].InRescueZone = inside;
            }
        }

        public void Enter(MatchPhase phase, float seconds)
        {
            _phaseStartTick = _ctx.Match.Tick;
            _phaseEndTick = _phaseStartTick + SimTime.ToTicks(seconds);
            _ctx.Match.Phase = phase;
            _ctx.Match.PhaseTimeLeft = seconds;
        }

        private void End(MatchResult result, LossReason reason)
        {
            ref MatchState match = ref _ctx.Match;
            match.Phase = MatchPhase.Ended;
            match.Result = result;
            match.Reason = reason;
            match.PhaseTimeLeft = 0f;
            match.EscapedCount = 0;
            for (int id = 0; id < _ctx.Survivors.Length; id++)
            {
                ref SurvivorState s = ref _ctx.Survivors[id];
                if (s.Life == LifeState.Dead) s.Stats.Outcome = SurvivorOutcome.Dead;
                else if (result == MatchResult.Won && RescueZone.Contains(_view, s.Position))
                {
                    s.Stats.Outcome = SurvivorOutcome.Escaped;
                    match.EscapedCount++;
                }
                else s.Stats.Outcome = SurvivorOutcome.LeftBehind;
            }
            _ctx.Events.Emit(new GameplayEvent
            {
                Type = GameplayEventType.MatchEnded, ActorId = -1, Param = (byte)result, Param2 = (byte)reason, Amount = match.EscapedCount
            });
        }

        private bool AnyHealthy(bool insideOnly)
        {
            for (int id = 0; id < _ctx.Survivors.Length; id++)
                if (_ctx.Survivors[id].Life == LifeState.Healthy && (!insideOnly || RescueZone.Contains(_view, _ctx.Survivors[id].Position)))
                    return true;
            return false;
        }

        /// <summary>The caller already knows that at least one survivor is healthy.</summary>
        private bool EveryoneInside()
        {
            for (int id = 0; id < _ctx.Survivors.Length; id++)
                if (_ctx.Survivors[id].Life != LifeState.Dead && !RescueZone.Contains(_view, _ctx.Survivors[id].Position)) return false;
            return true;
        }
    }
}
