using System.Collections.Generic;
using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>
    /// Turns orders into zombies: warns, spreads them over time, and holds them back while a cap, the rate or BR-15 forbids
    /// it. Nothing is ever relaxed to get rid of a delayed order.
    /// </summary>
    internal sealed class SpawnQueue
    {
        // Shorter waits are normal spacing between zombies, not a delay worth logging.
        private const float DeferLogSeconds = 0.5f;
        private const float WaySeconds = 0.25f;

        private struct Entry
        {
            public SpawnKind Kind;
            public int Count, Spawned, Directions, Helmets;
            public float DelayLeft, ReleaseSeconds, Age;
            public bool HasGroups, Released;
            public SpawnGroups Groups;
            // What the team is told of it: the howl, and the start so long after the howl. Nothing for the small ones.
            public bool Warned, Started;
            /// <summary>D4: the bell has told where they come from.</summary>
            public bool Belled;
            public float StartLeft, WayLeft;
            public Vector3 Place;
            public byte Sides;
            public ZombieHandle First, Second, Third;
        }

        private readonly SimContext _ctx;
        private readonly IMatchView _view;
        private readonly ISpawnResolver _resolver;
        private readonly DirectorConfig _config;
        private readonly List<Entry> _entries = new List<Entry>(16);
        /// <summary>All of these are out, but they have howled so late that their start is yet to come.</summary>
        private readonly List<Entry> _starting = new List<Entry>(4);
        private readonly int[] _deferred = new int[(int)DeferReason.RateLimit + 1];
        private readonly float[] _longestWait = new float[(int)DeferReason.RateLimit + 1];
        private readonly uint _ticksBetweenSpawns;
        private SimRandom _random, _variants;
        private uint _lastSpawnTick;

        public SpawnQueue(SimContext ctx, IMatchView view, ISpawnResolver resolver)
        {
            _ctx = ctx;
            _view = view;
            _resolver = resolver;
            _config = ctx.Config.Director;
            // Not the streams' first values: InitialWanderers uses index 0.
            _random = new SimRandom(ctx.Match.Seed, RandomStream.Spawn, 1);
            _variants = new SimRandom(ctx.Match.Seed, RandomStream.ZombieVariant, 1);
            _ticksBetweenSpawns = (uint)Mathf.Max(1, Mathf.CeilToInt(SimTime.TicksPerSecond / _config.maxSpawnsPerSecond));
        }

        /// <summary>Until this step nothing comes out. What was ordered waits; nothing is lost.</summary>
        public uint HoldHordeUntil { get; set; }

        public int PendingCount
        {
            get
            {
                int pending = 0;
                foreach (Entry entry in _entries) pending += entry.Count - entry.Spawned;
                return pending;
            }
        }

        public void Add(in SpawnOrder order)
        {
            int count = order.Count;
            if (IsSmall(order.Kind))
            {
                int waiting = 0;
                foreach (Entry entry in _entries) if (IsSmall(entry.Kind)) waiting += entry.Count - entry.Spawned;
                count = Mathf.Min(count, _config.spawnBudgetCap - waiting);
            }
            if (count <= 0) return;
            // The price of D6, not of one that somebody calls in between.
            if (_ctx.TeamCards != null && (order.Kind == SpawnKind.HoldoutWave || order.Kind == SpawnKind.FinalWave)) count = Mathf.RoundToInt(count * _ctx.TeamCards.TakeWaveScale());
            _entries.Add(new Entry
            {
                Kind = order.Kind, Count = count, Directions = Mathf.Max(1, order.Directions), Helmets = order.Helmets,
                DelayLeft = order.DelaySeconds, ReleaseSeconds = order.ReleaseSeconds, Started = IsSmall(order.Kind), StartLeft = order.DelaySeconds
            });
        }

        public void Clear()
        {
            _entries.Clear();
            _starting.Clear();
            _resolver.Reset();
        }

        public void Tick(float dt)
        {
            for (int i = _starting.Count - 1; i >= 0; i--)
            {
                Entry entry = _starting[i];
                Announce(ref entry, dt);
                if (entry.Started) _starting.RemoveAt(i);
                else _starting[i] = entry;
            }
            if (_entries.Count > 0 && _ctx.Match.Tick >= HoldHordeUntil)
            {
                _resolver.Survey(_view);
                for (int i = 0; i < _entries.Count; i++)
                {
                    Entry entry = _entries[i];
                    Advance(ref entry, dt);
                    _entries[i] = entry;
                }
                for (int i = _entries.Count - 1; i >= 0; i--)
                {
                    Entry entry = _entries[i];
                    if (entry.Spawned < entry.Count) continue;
                    _entries.RemoveAt(i);
                    if (entry.Started) continue;
                    if (!entry.Warned) Warn(ref entry);
                    _starting.Add(entry);
                }
                if (_entries.Count == 0) _resolver.Reset();
            }
            if (_ctx.Match.Tick % SimTime.TicksPerSecond == 0) ReportDeferred();
        }

        private void Advance(ref Entry entry, float dt)
        {
            if (!entry.HasGroups)
            {
                entry.HasGroups = _resolver.TryChooseGroups(_view, entry.Directions, ref _random, out entry.Groups);
                if (!entry.HasGroups)
                {
                    if (entry.Released) Announce(ref entry, dt);
                    entry.Age += dt;
                    Defer(DeferReason.NoValidPoint, entry.Count - entry.Spawned, entry.Age);
                    return;
                }
                if (!entry.Released)
                {
                    entry.Age = 0f;
                    // The zombies are dealt out one by one, so the first and lowest group is the largest or ties with it.
                    entry.Place = _resolver.CenterOf(entry.Groups[0]);
                    entry.Sides = (byte)entry.Groups.Count;
                }
            }
            Ring(ref entry);
            Announce(ref entry, dt);
            if (entry.DelayLeft > 0f)
            {
                entry.DelayLeft -= dt;
                if (entry.DelayLeft > SimTime.Epsilon) return;
                entry.Age = 0f;
            }
            entry.Released = true;

            entry.Age += dt;
            float interval = entry.ReleaseSeconds / entry.Count;
            int due = interval > 0f ? Mathf.Min(entry.Count, Mathf.FloorToInt(entry.Age / interval) + 1) : entry.Count;
            if (entry.Spawned >= due) return;
            float overdue = entry.Age - entry.Spawned * interval;
            if (TrySpawn(ref entry, out DeferReason reason)) entry.Spawned++;
            else Defer(reason, due - entry.Spawned, overdue);
        }

        private bool TrySpawn(ref Entry entry, out DeferReason reason)
        {
            reason = DeferReason.RateLimit;
            if (_lastSpawnTick != 0 && _ctx.Match.Tick - _lastSpawnTick < _ticksBetweenSpawns) return false;
            DifficultyPoint difficulty = Director.Difficulty(_config.difficultyCurve, _ctx.Stage?.CurveSeconds(_ctx.Match.Elapsed) ?? _ctx.Match.Elapsed);
            reason = DeferReason.AliveCap;
            if (_ctx.Horde.AliveCount >= _config.hardMaxAlive || _ctx.Horde.AliveCount - _ctx.Horde.UndisturbedCount >= Cap(difficulty)) return false;

            reason = DeferReason.NoValidPoint;
            Vector3 position = default;
            bool found = false;
            for (int i = 0; i < entry.Groups.Count && !found; i++)
                found = _resolver.TryResolve(_view, entry.Groups[(entry.Spawned + i) % entry.Groups.Count], ref _random, out position);
            if (!found)
            {
                // The chosen sides are no longer usable: choose again without a second warning.
                entry.HasGroups = false;
                // Whoever was told another side has to know.
                entry.Belled &= entry.Spawned > 0;
                return false;
            }

            byte variant = ZombieVariants.Pick(_ctx.Config.Zombie, ref _variants);
            var request = new SpawnRequest
            {
                Kind = entry.Kind, Position = position, Yaw = _random.Range(0f, 360f), Variant = variant,
                ChaseSpeed = ZombieVariants.ChaseSpeed(_ctx.Config.Zombie, variant, difficulty.speedMultiplier),
                Special = entry.Spawned < entry.Helmets ? SpecialKind.Helmet : SpecialKind.None
            };
            if (!IsSmall(entry.Kind))
            {
                request.HasClue = true;
                request.Clue = NearestSurvivor(position);
            }
            if (!_ctx.Horde.TrySpawn(request, out ZombieHandle zombie))
            {
                // Too many special ones at once: then it comes without its helmet.
                if (request.Special == SpecialKind.None) return false;
                request.Special = SpecialKind.None;
                if (!_ctx.Horde.TrySpawn(request, out zombie)) return false;
            }
            // One of every group is among the first three.
            if (entry.Spawned == 0) entry.First = zombie;
            else if (entry.Spawned == 1) entry.Second = zombie;
            else if (entry.Spawned == 2) entry.Third = zombie;
            _lastSpawnTick = _ctx.Match.Tick;
            reason = DeferReason.None;
            return true;
        }

        private float Cap(in DifficultyPoint difficulty)
        {
            if (_ctx.Boss != null && _ctx.Boss.RulesTheStand) return _ctx.Config.Boss.bossMaxAlive;
            int most = _ctx.Stage?.MaxAlive ?? _ctx.Config.Holdout.holdoutMaxAlive;
            if (_ctx.Match.Phase != MatchPhase.Advancing) return most;
            return _ctx.Stage != null ? Mathf.Min(most, Mathf.Floor(difficulty.maxAlive)) : Mathf.Floor(difficulty.maxAlive);
        }

        /// <summary>Where the nearest living survivor stands.</summary>
        public Vector3 NearestSurvivor(Vector3 position)
        {
            Vector3 nearest = position;
            float best = float.MaxValue;
            for (int id = 0; id < _ctx.Survivors.Length; id++)
            {
                if (_ctx.Survivors[id].Life == LifeState.Dead) continue;
                float distance = (_ctx.Survivors[id].Position - position).sqrMagnitude;
                if (distance >= best) continue;
                best = distance;
                nearest = _ctx.Survivors[id].Position;
            }
            return nearest;
        }

        /// <summary>
        /// The howl comes when the first of them are near enough, wherever they begin. After it nobody has to look down an empty
        /// street for long. When and where they come out does not depend on it.
        /// </summary>
        private void Announce(ref Entry entry, float dt)
        {
            if (entry.Started) return;
            // Nobody is warned of a wave that comes at once.
            if (entry.StartLeft > 0f && !entry.Warned)
            {
                entry.WayLeft -= dt;
                if (entry.WayLeft > 0f) return;
                entry.WayLeft = WaySeconds;
                if (entry.Kind == SpawnKind.Horde && Arrival(entry) > _config.hordeArrivalSeconds) return;
                Warn(ref entry);
            }
            entry.StartLeft -= dt;
            if (entry.StartLeft <= SimTime.Epsilon) Start(ref entry);
        }

        /// <summary>D4: as soon as they are on their way, once for every side. A wave that comes at once is not told.</summary>
        private void Ring(ref Entry entry)
        {
            if (entry.Belled || entry.DelayLeft <= 0f || _ctx.TeamCards == null || IsSmall(entry.Kind) || TeamCardRules.BellSeconds(_view) <= 0f) return;
            entry.Belled = true;
            for (int i = 0; i < entry.Groups.Count; i++)
                _ctx.TeamCards.Ring(_resolver.CenterOf(entry.Groups[i]), i, entry.Groups.Count, entry.Count, Mathf.Max(0f, entry.DelayLeft));
        }

        /// <summary>In how many seconds the first of them can be with somebody. Zero when nobody knows.</summary>
        private float Arrival(in Entry entry)
        {
            float shortest = entry.Spawned == 0 ? _resolver.ShortestWay(entry.Groups) : float.MaxValue;
            for (int i = 0; i < SpawnGroups.Max && i < entry.Spawned; i++)
            {
                ZombieHandle leader = i == 0 ? entry.First : i == 1 ? entry.Second : entry.Third;
                ref readonly ZombieState zombie = ref _ctx.Horde.Get(leader.Slot);
                // Whoever killed it has met them.
                if (zombie.Mode == ZombieMode.Inactive || zombie.Generation != leader.Generation) return 0f;
                shortest = Mathf.Min(shortest, _resolver.Way(zombie.Position, NearestSurvivor(zombie.Position)));
            }
            return shortest <= 0f ? 0f : Mathf.Max(0f, entry.DelayLeft) + shortest / _ctx.Config.Zombie.chaseSpeed;
        }

        private void Start(ref Entry entry)
        {
            entry.Started = true;
            Tell(GameplayEventType.HordeStarted, entry);
        }

        private void Warn(ref Entry entry)
        {
            entry.Warned = true;
            Tell(GameplayEventType.HordeWarning, entry);
        }

        private void Tell(GameplayEventType type, in Entry entry) => _ctx.Events.Emit(new GameplayEvent
        {
            Type = type, ActorId = -1, Position = entry.Place, Amount = entry.Count, Param = entry.Sides, Param2 = (byte)entry.Kind
        });

        private void Defer(DeferReason reason, int count, float waited)
        {
            if (waited < DeferLogSeconds) return;
            _deferred[(int)reason] = Mathf.Max(_deferred[(int)reason], count);
            _longestWait[(int)reason] = Mathf.Max(_longestWait[(int)reason], waited);
        }

        private void ReportDeferred()
        {
            for (int i = 1; i < _deferred.Length; i++)
            {
                if (_deferred[i] == 0) continue;
                _ctx.Events.Emit(new GameplayEvent
                {
                    Type = GameplayEventType.SpawnDeferred, ActorId = -1, Param = (byte)i, Amount = _deferred[i], Value = _longestWait[i]
                });
                _deferred[i] = 0;
                _longestWait[i] = 0f;
            }
        }

        private static bool IsSmall(SpawnKind kind) => kind == SpawnKind.Group || kind == SpawnKind.Trickle;
    }
}
