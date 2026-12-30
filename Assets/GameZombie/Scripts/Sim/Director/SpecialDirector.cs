using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>
    /// Brings in the special zombies of the night. Which ones was fixed by the seed before the match; when they come depends
    /// on the pace of the match and on how the team is doing. The ordinary director knows nothing about it.
    /// Every kind shows itself alone the first time, so there is a quiet moment to learn what helps against it.
    /// </summary>
    internal sealed class SpecialDirector
    {
        /// <summary>Feet, chest, shoulders and head, as in VisibilityCheck.</summary>
        private static readonly float[] BodyHeights = { 0.1f, 1.1f, 1.4f, 1.65f };
        /// <summary>With only one kind (DebugOptions): until the first one comes, and from the death of one to the next.</summary>
        private const float OnlyFirstSeconds = 10f, OnlyGapSeconds = 25f;

        private readonly SimContext _ctx;
        private readonly IMatchView _view;
        private readonly SpecialConfig _config;
        private readonly SpawnQueue _queue;
        private readonly ISpawnResolver _resolver;
        /// <summary>In the order in which they come. The last ones are kept for the last stand.</summary>
        private readonly List<SpecialKind> _waiting = new List<SpecialKind>(8);
        private readonly int _keptForTheStand;
        /// <summary>Nobody has room to step aside here: never a cable and a porter together.</summary>
        private readonly bool _isNarrow;
        private readonly SpecialKind _only;
        private readonly bool[] _shown = new bool[Enum.GetValues(typeof(SpecialKind)).Length];
        private SimRandom _random;
        private float _secondsToNext;
        private uint _aloneUntil, _downedUntil;
        /// <summary>One bit for each survivor.</summary>
        private int _downed;
        private bool _placed, _hasGroups, _tooManyDown;
        private SpawnGroups _groups;

        public SpecialDirector(SimContext ctx, IMatchView view, SpawnQueue queue, ISpawnResolver resolver)
        {
            _ctx = ctx;
            _view = view;
            _config = ctx.Config.Specials;
            _queue = queue;
            _resolver = resolver;
            _random = new SimRandom(ctx.Match.Seed, RandomStream.Specials);
            _isNarrow = ctx.Stage == null || IsNarrow(ctx.Stage.Plan.First) || IsNarrow(ctx.Stage.Plan.Second);
            _only = ctx.Debug.OnlySpecial;
            if (_only != SpecialKind.None)
            {
                _secondsToNext = OnlyFirstSeconds;
                return;
            }
            _keptForTheStand = Plan(SpecialPlan.Choose(ctx.Match.Seed, ctx.Config, ctx.Stage?.Plan));
            _secondsToNext = _config.firstDelaySeconds;
        }

        private static bool IsNarrow(RoutePiece piece) => piece == RoutePiece.P01 || piece == RoutePiece.P07;

        internal IReadOnlyList<SpecialKind> Waiting => _waiting;
        internal int KeptForTheStand => _keptForTheStand;

        /// <summary>One of each kind first, then half of the other helmets. The rest waits for the last stand.</summary>
        private int Plan(in SpecialPlan plan)
        {
            int helmets = plan.Helmets, speakers = plan.Speakers;
            bool speakerFirst = _random.Range(0, 2) == 0;
            for (int turn = 0; turn < 2; turn++)
            {
                bool speaker = speakerFirst == (turn == 0);
                if (speaker && speakers > 0) Add(SpecialKind.Speaker, ref speakers);
                if (!speaker && helmets > 0) Add(SpecialKind.Helmet, ref helmets);
            }
            for (int left = helmets / 2; left > 0; left--) Add(SpecialKind.Helmet, ref helmets);
            int kept = helmets + speakers;
            while (helmets + speakers > 0)
            {
                if (_random.Range(0, helmets + speakers) < helmets) Add(SpecialKind.Helmet, ref helmets);
                else Add(SpecialKind.Speaker, ref speakers);
            }
            // The first cable and the first porter go anywhere among the first of the others, one more among those for the stand.
            int firsts = (plan.Helmets > 0 ? 1 : 0) + (plan.Speakers > 0 ? 1 : 0);
            Mix(SpecialKind.Cable, plan.Cables, ref firsts, ref kept);
            Mix(SpecialKind.Porter, plan.Porters, ref firsts, ref kept);
            return kept;
        }

        private void Mix(SpecialKind kind, int count, ref int firsts, ref int kept)
        {
            if (count == 0) return;
            _waiting.Insert(_random.Range(0, ++firsts), kind);
            for (int left = count - 1; left > 0; left--) _waiting.Insert(_random.Range(_waiting.Count - kept++, _waiting.Count + 1), kind);
        }

        private void Add(SpecialKind kind, ref int left)
        {
            _waiting.Add(kind);
            left--;
        }

        public void Tick(PacingPhase phase, float dt)
        {
            if (_only != SpecialKind.None)
            {
                SendOnly(dt);
                return;
            }
            if (!_placed) PlaceMannequins();
            WatchTheDowned();
            if (_view.Specials.Capacity > 0) WatchMannequins(phase);
            if (_waiting.Count > 0) SendNext(phase, dt);
        }

        private uint Now => _ctx.Match.Tick;

        private bool TeamIsInTrouble => _tooManyDown || Now < _downedUntil;

        private void WatchTheDowned()
        {
            int downed = 0, count = 0;
            for (int id = 0; id < _ctx.Survivors.Length; id++)
            {
                if (_ctx.Survivors[id].Life != LifeState.Downed) continue;
                downed |= 1 << id;
                count++;
            }
            if ((downed & ~_downed) != 0) _downedUntil = Now + SimTime.ToTicks(_config.downedPauseSeconds);
            _downed = downed;
            _tooManyDown = count >= _config.downedLimit;
        }

        // Mannequins -----------------------------------------------------------------------------------------------------

        /// <summary>They stand there from the start; the layout has chosen which of the mannequins of the level they are.</summary>
        private void PlaceMannequins()
        {
            _placed = true;
            foreach (byte index in _ctx.Layout.LiveMannequins)
            {
                MannequinSpot spot = _ctx.Level.MannequinSpots[index];
                _ctx.Horde.TrySpawn(new SpawnRequest
                {
                    Kind = SpawnKind.Initial, Position = spot.Position, Yaw = spot.Yaw, ChaseSpeed = 1f, Special = SpecialKind.Mannequin
                }, out _);
            }
            foreach (byte index in _ctx.Layout.LiveGuards)
            {
                (Vector3 start, Vector3 next) = StartOf(_ctx.Level.GuardPaths[index]);
                Vector3 way = next - start;
                _ctx.Horde.TrySpawn(new SpawnRequest
                {
                    Kind = SpawnKind.Initial, Position = start, Yaw = Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg, ChaseSpeed = 1f, Special = SpecialKind.Guard
                }, out _);
            }
        }

        /// <summary>
        /// Where the guard of a round begins: at the stop farthest from the team, of those that keep the distance and that nobody could
        /// look at. A market lies open all the way; there he comes out of the hiding place of other zombies that is nearest to the
        /// farthest stop.
        /// </summary>
        /// <returns>The place, and where he turns to from there.</returns>
        private (Vector3 Start, Vector3 Next) StartOf(GuardPath round)
        {
            (Vector3 Start, Vector3 Next) hidden = default, farthest = (round.A, round.B);
            float hiddenFar = 0f, far = 0f;
            foreach ((Vector3 stop, Vector3 next) in new[] { (round.A, round.B), (round.B, round.C), (round.C, round.B) })
            {
                float distance = FromTheTeam(stop);
                if (distance > far) (farthest, far) = ((stop, next), distance);
                if (distance > hiddenFar && distance >= _ctx.Config.Director.spawnMinDistance && !InTheOpen(stop)) (hidden, hiddenFar) = ((stop, next), distance);
            }
            if (hiddenFar > 0f) return hidden;
            float nearest = float.MaxValue;
            var corners = new Vector3[64];
            foreach (ZombieSpawnPoint place in _ctx.Level.ZombieSpawns)
            {
                float way = Vector3.Distance(place.Position, farthest.Start);
                if (way >= nearest || FromTheTeam(place.Position) < _ctx.Config.Director.spawnMinDistance || InTheOpen(place.Position) ||
                    !_ctx.Nav.TryPath(place.Position, farthest.Start, corners, out _, out bool complete) || !complete) continue;
                nearest = way;
                hidden = (place.Position, farthest.Start);
            }
            return nearest < float.MaxValue ? hidden : farthest;
        }

        private float FromTheTeam(Vector3 place)
        {
            float nearest = float.MaxValue;
            for (int id = 0; id < _ctx.Survivors.Length; id++) nearest = Mathf.Min(nearest, Vector3.Distance(_ctx.Survivors[id].Position, place));
            return nearest;
        }

        /// <summary>Somebody would see a part of a zombie there if he looked that way. At the start everybody looks around first.</summary>
        private bool InTheOpen(Vector3 feet)
        {
            for (int id = 0; id < _ctx.Survivors.Length; id++)
            {
                Vector3 eye = _ctx.Eye(id), side = Vector3.Cross(Vector3.up, feet - eye).normalized * 0.3f;
                foreach (float height in BodyHeights)
                    for (int shoulder = -1; shoulder <= 1; shoulder++)
                        if (_ctx.World.HasLineOfSight(eye, feet + Vector3.up * height + side * shoulder)) return true;
            }
            return false;
        }

        private void WatchMannequins(PacingPhase phase)
        {
            bool awake = false;
            for (int i = 0; i < _view.Specials.Capacity; i++)
            {
                ref readonly SpecialState special = ref _view.Specials.Get(i);
                awake |= special.Kind == SpecialKind.Mannequin && special.Revealed;
            }
            if (awake && !_shown[(int)SpecialKind.Mannequin]) Introduce(SpecialKind.Mannequin);
            bool calm = _shown[(int)SpecialKind.Mannequin]
                ? phase != PacingPhase.Rest && phase != PacingPhase.Opening && Now >= _aloneUntil
                : MayIntroduce(phase);
            _ctx.Horde.HoldMannequins(!calm || TeamIsInTrouble);
        }

        // The others -----------------------------------------------------------------------------------------------------

        private void SendNext(PacingPhase phase, float dt)
        {
            bool stand = phase == PacingPhase.Holdout;
            if (stand)
            {
                // The last stand is no place to learn something new.
                _waiting.RemoveAll(IsNew);
                if (_waiting.Count == 0 || _ctx.Match.Phase == MatchPhase.Boarding) return;
            }
            else if (_waiting.Count <= _keptForTheStand || (phase != PacingPhase.BuildUp && !(phase == PacingPhase.Rest && IsNew(_waiting[0])))) return;

            _secondsToNext -= dt;
            if (_secondsToNext > 0f || Now < _aloneUntil) return;
            SpecialKind kind = _waiting[0];
            bool isNew = !_shown[(int)kind];
            if ((isNew && !MayIntroduce(phase)) || (kind != SpecialKind.Helmet && TeamIsInTrouble) || CountAlive(kind) >= MostAlive(kind)) return;
            if (_isNarrow && (kind == SpecialKind.Cable && CountAlive(SpecialKind.Porter) > 0 || kind == SpecialKind.Porter && CountAlive(SpecialKind.Cable) > 0)) return;
            if (_ctx.Stage != null && kind != SpecialKind.Helmet && CountBig() >= _ctx.Stage.SpecialsAlive) return;
            if (!TrySend(kind)) return;
            _waiting.RemoveAt(0);
            _secondsToNext = _random.Range(_config.gapMinSeconds, _config.gapMaxSeconds);
            if (isNew) Introduce(kind);
        }

        private int MostAlive(SpecialKind kind) => kind == SpecialKind.Cable ? SpecialPlan.CablesAtOnce(_config, _ctx.Stage?.Plan) : _config.Of(kind).maxAlive;
        private bool IsNew(SpecialKind kind) => !_shown[(int)kind];

        /// <summary>The first of its kind comes while little else is going on. A rest will do, or a team that hurries would never meet one.</summary>
        private bool MayIntroduce(PacingPhase phase)
        {
            if ((phase != PacingPhase.BuildUp && phase != PacingPhase.Rest) || Now < _aloneUntil) return false;
            int chasers = 0;
            for (int slot = 0; slot < _ctx.Horde.Capacity; slot++)
            {
                ref readonly ZombieState zombie = ref _ctx.Horde.Get(slot);
                if (zombie.Mode != ZombieMode.Inactive && zombie.TargetSurvivorId >= 0) chasers++;
            }
            return chasers <= _config.aloneMaxChasers;
        }

        private void Introduce(SpecialKind kind)
        {
            _shown[(int)kind] = true;
            _aloneUntil = Now + SimTime.ToTicks(_config.aloneSeconds);
            _queue.HoldHordeUntil = _aloneUntil;
        }

        /// <summary>Everything but helmets, mannequins only once they move, and a guard only once he has seen somebody.</summary>
        private int CountBig()
        {
            int count = 0;
            for (int i = 0; i < _view.Specials.Capacity; i++)
            {
                ref readonly SpecialState special = ref _view.Specials.Get(i);
                if (special.Kind != SpecialKind.None && special.Kind != SpecialKind.Helmet && special.Phase != SpecialPhase.Patrol && (special.Kind != SpecialKind.Mannequin || special.Revealed)) count++;
            }
            return count;
        }

        private int CountAlive(SpecialKind kind)
        {
            int count = 0;
            for (int i = 0; i < _view.Specials.Capacity; i++) if (_view.Specials.Get(i).Kind == kind) count++;
            return count;
        }

        /// <summary>However the team is doing, and whatever the numbers allow. The boss comes to his yard, and only once.</summary>
        private void SendOnly(float dt)
        {
            if (_only != SpecialKind.Showman && CountAlive(_only) > 0)
            {
                _secondsToNext = OnlyGapSeconds;
                return;
            }
            _secondsToNext -= dt;
            if (_secondsToNext > 0f) return;
            if (_only == SpecialKind.Showman) _ctx.Boss?.Begin(0f);
            else TrySend(_only);
        }

        /// <summary>From a place that obeys the same rules as every other zombie (BR-15).</summary>
        private bool TrySend(SpecialKind kind)
        {
            _resolver.Survey(_view);
            _hasGroups = _hasGroups || _resolver.TryChooseGroups(_view, 1, ref _random, out _groups);
            if (!_hasGroups) return false;
            bool found = _resolver.TryResolve(_view, _groups[0], ref _random, out Vector3 position);
            _hasGroups = false;
            if (!found || !_ctx.Horde.TrySpawn(new SpawnRequest
                {
                    Kind = SpawnKind.Group, Position = position, Yaw = _random.Range(0f, 360f), ChaseSpeed = 1f, Special = kind,
                    HasClue = true, Clue = _queue.NearestSurvivor(position)
                }, out ZombieHandle zombie)) return false;
            // It comes from nowhere, so it does not pass for a real one.
            if (kind == SpecialKind.Mannequin) _ctx.Horde.ApplyDamage(zombie, new DamageInfo { Source = DamageSource.Debug, SourceId = -1, Amount = 1, Zone = HitZone.Body });
            _resolver.Reset();
            return true;
        }
    }
}
