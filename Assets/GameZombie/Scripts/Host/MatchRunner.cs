using System;
using System.Collections.Generic;
using System.Diagnostics;
using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Host
{
    /// <summary>What a match needs from the loaded scene, or from a test.</summary>
    internal sealed class MatchWorld
    {
        public MatchConfig Config;
        public LevelData Level;
        public IWorldQuery World;
        public INavQuery Nav;
        public IGateWorld Gates;
        /// <summary>Null when the level has none.</summary>
        public ObstacleWorld Obstacles;
        public ISurvivorMotor[] Motors;
        public HordeFactory Horde;
    }

    /// <summary>
    /// Owns the match and steps it at 60 Hz, or follows one that runs on another machine. The client uses only the public
    /// members.
    /// </summary>
    public sealed class MatchRunner : MonoBehaviour
    {
        [SerializeField] private MatchConfigAsset _configAsset;
        [SerializeField] private LevelDefinition _level;
        [SerializeField] private CharacterMotor[] _motors;

        private readonly Stopwatch _stopwatch = new Stopwatch();
        private MatchWorld _world;
        /// <summary>Of the world made from the scene; null for one that a test gave.</summary>
        private (byte Doors, bool Jammed)? _sceneDoors;
        private MatchSimulation _simulation;
        private IMatchSource _source;
        private GateMode[] _shownGates;
        private bool _paused;
        private float _accumulator;
        private float _speedMultiplier = 1f;

        public IMatchView View => _source != null ? _source.View : _simulation;
        /// <summary>0..1 between PrevPosition and Position.</summary>
        public float InterpolationAlpha => _source?.InterpolationAlpha ?? Mathf.Clamp01(_accumulator / SimTime.TickSeconds);
        /// <summary>A match with players on other machines goes on whatever one of them does.</summary>
        public bool Paused { get => _paused && !Shared; set => _paused = value; }
        /// <summary>Other machines take part.</summary>
        public bool Shared { get; set; }
        /// <summary>The match waits for players who are still loading.</summary>
        public bool Held { get; set; }
        /// <summary>Above 1 is for tests only.</summary>
        public float SpeedMultiplier
        {
            get => _speedMultiplier;
            set => _speedMultiplier = Mathf.Max(0f, value);
        }
        public event Action<GameplayEvent> GameplayEventRaised;
        /// <summary>After the events of a step. For monitoring, tests and sending the match to other machines.</summary>
        public event Action TickCompleted;

        /// <summary>Steps skipped because a frame took too long; part of the performance report.</summary>
        public int DroppedTicks { get; private set; }
        /// <summary>Time spent on simulation in the last frame, including event handlers. For the performance report.</summary>
        public float LastFrameSimMs { get; private set; }
        internal MatchSimulation Simulation => _simulation;
        /// <summary>What the team takes into the next stage of the run; null before this one is cleared.</summary>
        public RunCarry Carry => _simulation?.Carry;
        /// <summary>False for the first frames of a match whose obstacles are still cutting their holes. Who steps it by hand has to wait for this.</summary>
        internal bool Prepared { get; private set; }

        internal void Configure(MatchWorld world) => _world = world ?? throw new ArgumentNullException(nameof(world));

        public void StartMatch(MatchSetup setup)
        {
            // Somebody may have asked for the place before it was known which stage it is.
            if (_world == null || _sceneDoors.HasValue && _sceneDoors != Doors(RunStage.Of(setup.Carry), _world.Config)) _world = CreateSceneWorld(RunStage.Of(setup.Carry));
            AbortMatch();
            (_world.Gates as GateWorld)?.Begin();
            _simulation = new MatchSimulation(setup, _world.Config, _world.Level, _world.World, _world.Nav, _world.Gates,
                _world.Motors, _world.Horde);
            _world.Obstacles?.Show(_simulation.Context.Layout.ObstacleGroup);
            Prepared = _world.Obstacles == null;
        }

        /// <summary>The level of this scene.</summary>
        public MatchPlace Place => new MatchPlace(_world ??= CreateSceneWorld(default));

        /// <summary>The level of this scene with the doors of a stage, for a match that is to be followed.</summary>
        public MatchPlace PlaceOf(RunStage stage)
        {
            if (_world == null || _sceneDoors.HasValue && _sceneDoors != Doors(stage, _world.Config)) _world = CreateSceneWorld(stage);
            return new MatchPlace(_world);
        }

        /// <summary>Shows a match from another machine instead of running one.</summary>
        public void Follow(IMatchSource source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            _world ??= CreateSceneWorld(default);
            AbortMatch();
            (_world.Gates as GateWorld)?.Begin();
            _source = source;
            _source.GameplayEventRaised += RaiseFollowed;
            _shownGates = null;
            Shared = true;
        }

        private void FollowSource()
        {
            _source.Update(FrameClock.Seconds);
            // An event handler may have ended the match.
            IMatchView view = _source?.View;
            if (view == null) return;
            bool first = _shownGates == null;
            _shownGates ??= new GateMode[view.GateCount];
            // The host has switched on the same ones: they follow from the seed.
            if (first) _world.Obstacles?.Show(MatchLayout.Of(view).ObstacleGroup);
            SlideGates(1f);
            for (int id = 0; id < _shownGates.Length; id++)
            {
                ref readonly GateState gate = ref view.Gate(id);
                if (!first && gate.Mode == _shownGates[id] && gate.Mode != GateMode.Opening) continue;
                _shownGates[id] = gate.Mode;
                _world.Gates.Apply(gate);
            }
        }

        private void SlideGates(float speed) => (_world.Gates as GateWorld)?.Slide(FrameClock.Seconds * speed);

        private void RaiseFollowed(GameplayEvent e) => GameplayEventRaised?.Invoke(e);

        private static (byte Doors, bool Jammed) Doors(RunStage stage, MatchConfig config)
        {
            if (!stage.Exists) return (LevelDefinition.MiddleDoors, false);
            StagePlan plan = stage.Plan(config.Run);
            return (plan.Doors, plan.Mark == RouteMark.Jam);
        }

        /// <param name="stage">It says which doors the level has.</param>
        private MatchWorld CreateSceneWorld(RunStage stage)
        {
            if (_configAsset == null || _level == null || _motors == null)
                throw new InvalidOperationException("MatchRunner needs a config, a level and motors before starting a match.");
            MatchConfig config = _configAsset.CreateMatchConfig();
            foreach (CharacterMotor motor in _motors) motor.Configure(config.Survivor);
            var nav = new NavMeshQuery();
            (byte doors, bool jammed) = Doors(stage, config);
            _sceneDoors = (doors, jammed);
            LevelData level = _level.ToLevelData(doors, jammed);
            GameObject[] shut = _level.ShutPlaces(doors, jammed);
            return new MatchWorld
            {
                Config = config, Level = level, World = new PhysicsWorldQuery(), Nav = nav,
                Gates = level.Gates.Count > 0 ? new GateWorld(_level, level.Gates, nav) : (IGateWorld)new NoGateWorld(), Motors = _motors,
                Obstacles = _level.ObstacleGroups.Length + shut.Length > 0 ? new ObstacleWorld(_level.ObstacleGroups, shut) : null
            };
        }

        public void AbortMatch()
        {
            _simulation?.DetachBrains();
            _simulation = null;
            if (_source != null)
            {
                _source.GameplayEventRaised -= RaiseFollowed;
                _source.Close();
                _source = null;
            }
            Shared = Held = false;
            _accumulator = 0f;
            DroppedTicks = 0;
        }

        /// <summary>Null gives the survivor back to its bot.</summary>
        public void SetBrain(int survivorId, ISurvivorBrain brain)
        {
            if (_source != null)
            {
                _source.SetBrain(survivorId, brain);
                return;
            }
            if (_simulation == null) throw new InvalidOperationException("No match is running.");
            _simulation.SetBrain(survivorId, brain);
        }

        /// <summary>Seconds until a dead player may go on as a bot, below zero when that never happens in this match.</summary>
        public float TakeBodyIn(int survivorId) => _source?.TakeBodyIn ?? _simulation?.Stage?.TakeBodyIn(survivorId) ?? -1f;

        /// <summary>Runs steps right now, even while paused. For tests and fast forward.</summary>
        public void StepTicks(int count)
        {
            MatchSimulation running = _simulation;
            for (int i = 0; i < count && running != null && running == _simulation; i++)
            {
                running.Tick();
                RaiseEvents(running);
                if (running == _simulation) TickCompleted?.Invoke();
            }
        }

        private void Update()
        {
            LastFrameSimMs = 0f;
            if (_source != null)
            {
                FollowSource();
                return;
            }
            if (_simulation == null) return;
            if (!Prepared) Prepared = _world.Obstacles.Ready();
            if (Paused || !Prepared || Held) return;
            SlideGates(_speedMultiplier);
            _accumulator += FrameClock.Seconds * _speedMultiplier;
            int due = Mathf.FloorToInt(_accumulator / SimTime.TickSeconds);
            if (due <= 0) return;
            _accumulator -= due * SimTime.TickSeconds;

            int allowed = _world.Config.Tech.maxTicksPerFrame * Mathf.Max(1, Mathf.CeilToInt(_speedMultiplier));
            if (due > allowed)
            {
                DroppedTicks += due - allowed;
                due = allowed;
            }
            _stopwatch.Restart();
            StepTicks(due);
            LastFrameSimMs = (float)_stopwatch.Elapsed.TotalMilliseconds;
        }

        private void RaiseEvents(MatchSimulation source)
        {
            List<GameplayEvent> events = source.Events;
            // A handler may abort the match; the remaining events of that tick are then stale.
            for (int i = 0; i < events.Count && source == _simulation; i++) GameplayEventRaised?.Invoke(events[i]);
        }

        private void OnDestroy() => AbortMatch();
    }
}
