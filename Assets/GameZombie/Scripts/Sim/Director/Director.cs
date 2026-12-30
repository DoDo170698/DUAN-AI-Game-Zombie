using System.Collections.Generic;
using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>
    /// Alternates build-up, peak and rest, and decides how many zombies come and when. It only sees numbers and only gives
    /// orders, so the same seed and input always give the same sequence (AC-07).
    /// </summary>
    internal sealed class Director : IDirector
    {
        private const float MaxIntensity = 100f;

        private readonly DirectorConfig _config;
        private readonly HoldoutConfig _holdout;
        private readonly float _crowd, _hordeScale;
        /// <summary>The stand of a stage; null for the one before the rescue.</summary>
        private readonly StageHold _hold;
        private readonly float[] _intensity = new float[6];
        private readonly float[] _calmTime = new float[6];
        private float _phaseTime, _overThresholdTime, _groupBudget;
        private int _nextGroupSize, _wavesOrdered, _leftBehindOrdered;
        private bool _peakPending, _finalWaveOrdered;
        /// <summary>For the next peak alone, when a gate has asked for it.</summary>
        private float _askedScale = 1f;

        /// <param name="crowd">How many times the usual number of zombies come.</param>
        /// <param name="hordeScale">The same for the hordes of a peak alone.</param>
        public Director(DirectorConfig config, HoldoutConfig holdout, float crowd = 1f, StageHold hold = null, float hordeScale = 1f)
        {
            _hold = hold;
            _hordeScale = hordeScale;
            _config = config;
            _holdout = holdout;
            _crowd = crowd;
        }

        public PacingPhase Phase { get; private set; } = PacingPhase.Opening;
        public float TeamIntensity { get; private set; }
        public float Intensity(int survivorId) => _intensity[survivorId];

        public void Tick(DirectorInput input, ref SimRandom rng, List<SpawnOrder> orders)
        {
            UpdateIntensity(input);
            if (input.Match == MatchPhase.Preparing || input.Match == MatchPhase.Ended || input.Match == MatchPhase.SafeRoom) return;

            DifficultyPoint difficulty = Difficulty(_config.difficultyCurve, input.Elapsed);
            float scale = _config.humanCountSpawnMultiplier[Mathf.Clamp(input.HumanCount, 1, _config.humanCountSpawnMultiplier.Count) - 1] * _crowd * input.CrowdScale;
            _phaseTime += input.Dt;
            if (input.Match != MatchPhase.Advancing)
            {
                if (Phase != PacingPhase.Holdout) Enter(PacingPhase.Holdout);
                if (!TickLeftBehind(input, scale, ref rng, orders) && !input.Boss) TickHoldout(input, scale, ref rng, orders);
                return;
            }

            bool peakRequested = input.GateActivated && _config.gateRequestsPeak;
            if (peakRequested && Phase != PacingPhase.Peak) _askedScale = input.GateHordeScale;
            switch (Phase)
            {
                case PacingPhase.Opening:
                    _peakPending |= peakRequested;
                    if (_phaseTime < _config.openingGraceSeconds) break;
                    if (_peakPending) EnterPeak(difficulty, scale, input.BellSeconds, ref rng, orders);
                    else Enter(PacingPhase.BuildUp);
                    break;
                case PacingPhase.BuildUp:
                    bool tense = _phaseTime >= _config.buildUpMinSeconds && TeamIntensity >= _config.peakEnterIntensity;
                    if (peakRequested || tense || _phaseTime >= _config.buildUpMaxSeconds) EnterPeak(difficulty, scale, input.BellSeconds, ref rng, orders);
                    else OrderGroups(difficulty.buildUpRate * scale * input.Dt, ref rng, orders);
                    break;
                case PacingPhase.Peak:
                    _overThresholdTime = TeamIntensity >= _config.peakExitIntensity ? _overThresholdTime + input.Dt : 0f;
                    bool enough = _phaseTime >= _config.peakMinSeconds && _overThresholdTime >= _config.peakExitHoldSeconds;
                    if (enough || _phaseTime >= _config.peakMaxSeconds) Enter(PacingPhase.Rest);
                    else OrderTrickle(difficulty.buildUpRate * _config.peakTrickleMultiplier * scale * input.Dt, orders);
                    break;
                case PacingPhase.Rest:
                    _peakPending |= peakRequested;
                    bool calm = _phaseTime >= (input.RestSeconds > 0f ? input.RestSeconds : _config.restMinSeconds) && TeamIntensity <= _config.restExitIntensity;
                    if (!calm && _phaseTime < _config.restMaxSeconds) break;
                    if (_peakPending) EnterPeak(difficulty, scale, input.BellSeconds, ref rng, orders);
                    else Enter(PacingPhase.BuildUp);
                    break;
            }
        }

        private void Enter(PacingPhase phase)
        {
            Phase = phase;
            _phaseTime = 0f;
            _overThresholdTime = 0f;
            _groupBudget = 0f;
            _nextGroupSize = 0;
        }

        private void EnterPeak(in DifficultyPoint difficulty, float scale, float bell, ref SimRandom rng, List<SpawnOrder> orders)
        {
            Enter(PacingPhase.Peak);
            _peakPending = false;
            orders.Add(new SpawnOrder
            {
                Kind = SpawnKind.Horde, Count = Scaled(difficulty.hordeSize, scale * _hordeScale * _askedScale),
                Directions = rng.Range(_config.hordeDirectionsMin, _config.hordeDirectionsMax + 1),
                DelaySeconds = Mathf.Max(_config.hordeWarningSeconds, bell), ReleaseSeconds = _config.hordeReleaseSeconds
            });
            _askedScale = 1f;
        }

        private void OrderGroups(float zombies, ref SimRandom rng, List<SpawnOrder> orders)
        {
            if (_nextGroupSize == 0) _nextGroupSize = rng.Range(_config.spawnGroupMin, _config.spawnGroupMax + 1);
            _groupBudget += zombies;
            if (_groupBudget < _nextGroupSize) return;
            _groupBudget -= _nextGroupSize;
            orders.Add(new SpawnOrder { Kind = SpawnKind.Group, Count = _nextGroupSize, Directions = 1 });
            _nextGroupSize = 0;
        }

        private void OrderTrickle(float zombies, List<SpawnOrder> orders)
        {
            _groupBudget += zombies;
            int count = Mathf.FloorToInt(_groupBudget);
            if (count == 0) return;
            _groupBudget -= count;
            orders.Add(new SpawnOrder { Kind = SpawnKind.Trickle, Count = count, Directions = 1 });
        }

        /// <summary>First come the zombies the team ran past.</summary>
        /// <returns>False once the stand itself begins.</returns>
        private bool TickLeftBehind(DirectorInput input, float scale, ref SimRandom rng, List<SpawnOrder> orders)
        {
            float elapsed = input.HoldoutSeconds - input.PhaseTimeLeft;
            if (elapsed >= LeftBehind.Seconds(input.LeftBehind, _config)) return false;
            for (int due = LeftBehind.WavesDue(input.LeftBehind, elapsed, _config, input.BellSeconds); _leftBehindOrdered < due; _leftBehindOrdered++)
                orders.Add(new SpawnOrder
                {
                    Kind = SpawnKind.HoldoutWave, Count = Scaled(_config.leftBehindWave, scale), Directions = rng.Range(1, 3),
                    DelaySeconds = Told(input, LeftBehind.Seconds(_leftBehindOrdered, _config) - elapsed), ReleaseSeconds = _config.hordeReleaseSeconds
                });
            return true;
        }

        private void TickHoldout(DirectorInput input, float scale, ref SimRandom rng, List<SpawnOrder> orders)
        {
            if (_hold != null)
            {
                TickStageHold(input, scale, ref rng, orders);
                return;
            }
            if (input.Match == MatchPhase.Boarding)
            {
                OrderTrickle(_holdout.boardingTrickleRate * scale * input.Dt, orders);
                return;
            }
            OrderTrickle(_holdout.holdoutTrickleRate * scale * input.Dt, orders);
            int due = HoldoutSchedule.WavesDue(_holdout, input.HoldoutSeconds, input.PhaseTimeLeft, input.BellSeconds);
            for (; _wavesOrdered < due; _wavesOrdered++)
                orders.Add(new SpawnOrder
                {
                    Kind = SpawnKind.HoldoutWave, Count = Scaled(HoldoutSchedule.WaveSize(_holdout, _wavesOrdered), scale),
                    Directions = rng.Range(2, 4),
                    DelaySeconds = Told(input, HoldoutSchedule.WaveAt(_holdout, _wavesOrdered) - (input.HoldoutSeconds - input.PhaseTimeLeft)),
                    ReleaseSeconds = _config.hordeReleaseSeconds
                });
            if (_finalWaveOrdered || !HoldoutSchedule.FinalWaveDue(_holdout, input.PhaseTimeLeft, input.BellSeconds)) return;
            _finalWaveOrdered = true;
            orders.Add(new SpawnOrder
            {
                Kind = SpawnKind.FinalWave, Count = Scaled(_holdout.finalWaveSize, scale), Directions = 3,
                DelaySeconds = Told(input, input.PhaseTimeLeft - _holdout.finalWaveRemaining, _holdout.finalWaveWarningSeconds), ReleaseSeconds = _config.hordeReleaseSeconds
            });
        }

        /// <summary>The trickle goes on until the door of the safe room is shut.</summary>
        private void TickStageHold(DirectorInput input, float scale, ref SimRandom rng, List<SpawnOrder> orders)
        {
            OrderTrickle(_hold.trickleRate * scale * input.Dt, orders);
            float elapsed = input.HoldoutSeconds - input.PhaseTimeLeft - LeftBehind.Seconds(input.LeftBehind, _config);
            int due = StageHoldSchedule.WavesDue(_hold, elapsed, _holdout.finalWaveWarningSeconds, input.BellSeconds);
            for (; _wavesOrdered < due; _wavesOrdered++)
            {
                bool last = StageHoldSchedule.IsLast(_hold, _wavesOrdered);
                int count = Scaled(_hold.waves[_wavesOrdered].size, scale);
                if (_wavesOrdered == 0) count = Mathf.Max(0, count - input.Early);
                orders.Add(new SpawnOrder
                {
                    Kind = last ? SpawnKind.FinalWave : SpawnKind.HoldoutWave, Count = count,
                    Directions = last ? 3 : rng.Range(2, 4), DelaySeconds = Told(input, _hold.waves[_wavesOrdered].at - elapsed, last ? _holdout.finalWaveWarningSeconds : 0f),
                    ReleaseSeconds = _config.hordeReleaseSeconds
                });
            }
        }

        /// <summary>How long after its order a wave of a stand comes out. With the bell it is ordered early, so the time left until then counts.</summary>
        private static float Told(DirectorInput input, float left, float usual = 0f) => input.BellSeconds > 0f ? Mathf.Max(0f, left) : usual;

        private static int Scaled(float count, float scale) => Mathf.Max(1, Mathf.RoundToInt(count * scale));

        private void UpdateIntensity(DirectorInput input)
        {
            float weights = 0f, sum = 0f, highest = 0f;
            for (int i = 0; i < _intensity.Length; i++)
            {
                DirectorSurvivorInput survivor = input.Survivors[i];
                if (survivor.Life == LifeState.Dead) continue;
                float rise = survivor.DamageTaken * _config.intensityPerDamage +
                             Mathf.Min(survivor.NearChasers * _config.intensityPerNearZombie, _config.intensityNearCap) * input.Dt;
                if (survivor.Life == LifeState.Downed)
                {
                    _intensity[i] = MaxIntensity;
                    _calmTime[i] = 0f;
                }
                else if (rise > 0f)
                {
                    _intensity[i] = Mathf.Min(MaxIntensity, _intensity[i] + rise);
                    _calmTime[i] = 0f;
                }
                else if ((_calmTime[i] += input.Dt) > _config.intensityDecayDelay)
                    _intensity[i] = Mathf.Max(0f, _intensity[i] - _config.intensityDecay * input.Dt);

                float weight = survivor.IsHuman ? _config.intensityHumanWeight : _config.intensityBotWeight;
                weights += weight;
                sum += weight * _intensity[i];
                highest = Mathf.Max(highest, _intensity[i]);
            }
            TeamIntensity = weights > 0f ? _config.teamAverageShare * sum / weights + _config.teamMaxShare * highest : 0f;
        }

        /// <summary>Linear between the points of the curve, constant outside them.</summary>
        public static DifficultyPoint Difficulty(IReadOnlyList<DifficultyPoint> curve, float elapsedSeconds)
        {
            float minute = elapsedSeconds / 60f;
            if (minute <= curve[0].minute) return curve[0];
            for (int i = 1; i < curve.Count; i++)
            {
                if (minute > curve[i].minute) continue;
                DifficultyPoint a = curve[i - 1], b = curve[i];
                float t = Mathf.InverseLerp(a.minute, b.minute, minute);
                return new DifficultyPoint(minute, Mathf.Lerp(a.buildUpRate, b.buildUpRate, t), Mathf.Lerp(a.hordeSize, b.hordeSize, t),
                    Mathf.Lerp(a.maxAlive, b.maxAlive, t), Mathf.Lerp(a.speedMultiplier, b.speedMultiplier, t));
            }
            return curve[curve.Count - 1];
        }
    }
}
