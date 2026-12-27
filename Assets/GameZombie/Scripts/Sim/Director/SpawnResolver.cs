using System.Collections.Generic;
using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>
    /// Finds spawn points that obey BR-15: out of everyone's sight, not too near and not too far, with a complete path to
    /// the team. A rolling survey of a few points per tick says which groups are usable; the exact position is always checked
    /// again right before a zombie appears.
    /// </summary>
    internal sealed class SpawnResolver : ISpawnResolver
    {
        private const float Jitter = 0.7f;
        private const float AheadAngle = 60f, SideAngle = 120f;
        private const int PathMemoryTicks = SimTime.TicksPerSecond;
        private const int WayMemoryTicks = 5 * SimTime.TicksPerSecond;

        private readonly SimContext _ctx;
        private readonly DirectorConfig _config;
        private readonly IReadOnlyList<ZombieSpawnPoint> _points;
        private readonly bool[] _valid, _pathOk;
        private readonly uint[] _pathTick;
        private readonly float[] _way;
        private readonly byte[] _groupIds;
        private readonly Vector3[] _groupCenters;
        private readonly bool[] _groupUsable;
        private readonly float[] _groupWeights;
        private readonly Vector3[] _corners = new Vector3[64];
        private int _next, _surveyed;

        public SpawnResolver(SimContext ctx)
        {
            _ctx = ctx;
            _config = ctx.Config.Director;
            _points = ctx.Level.ZombieSpawns;
            _valid = new bool[_points.Count];
            _pathOk = new bool[_points.Count];
            _pathTick = new uint[_points.Count];
            _way = new float[_points.Count];
            var ids = new List<byte>();
            for (int i = 0; i < _points.Count; i++) if (!ids.Contains(_points[i].Group)) ids.Add(_points[i].Group);
            ids.Sort();
            _groupIds = ids.ToArray();
            _groupUsable = new bool[_groupIds.Length];
            _groupWeights = new float[_groupIds.Length];
            _groupCenters = new Vector3[_groupIds.Length];
            for (int g = 0; g < _groupIds.Length; g++)
            {
                int count = 0;
                for (int i = 0; i < _points.Count; i++)
                {
                    if (_points[i].Group != _groupIds[g]) continue;
                    _groupCenters[g] += _points[i].Position;
                    count++;
                }
                _groupCenters[g] /= count;
            }
        }

        private bool SurveyComplete => _surveyed >= _points.Count;

        public void Reset() => _surveyed = 0;

        public Vector3 CenterOf(byte group) => _groupCenters[System.Array.IndexOf(_groupIds, group)];

        public float ShortestWay(in SpawnGroups groups)
        {
            float shortest = float.MaxValue;
            for (int i = 0; i < _points.Count; i++)
                if (_pathOk[i] && _way[i] < shortest && _ctx.Match.Tick - _pathTick[i] <= WayMemoryTicks && groups.Contains(_points[i].Group)) shortest = _way[i];
            return shortest == float.MaxValue ? 0f : shortest;
        }

        public void Survey(IMatchView view)
        {
            int examined = 0;
            for (int i = 0; i < _points.Count && examined < _ctx.Config.Tech.spawnPointsPerTick; i++)
            {
                int index = _next;
                _next = (_next + 1) % _points.Count;
                if (_surveyed < _points.Count) _surveyed++;
                Vector3 position = _points[index].Position;
                _valid[index] = false;
                if (!DistanceOk(view, position, out Vector3 nearest)) continue;
                examined++;
                if (VisibilityCheck.AnyoneSeesRoughly(view, _ctx.World, position)) continue;
                if (_pathTick[index] == 0 || view.Match.Tick - _pathTick[index] >= PathMemoryTicks)
                {
                    _pathTick[index] = view.Match.Tick;
                    _way[index] = Way(position, nearest);
                    _pathOk[index] = IsShort(_way[index]);
                }
                _valid[index] = _pathOk[index];
            }
        }

        public bool TryChooseGroups(IMatchView view, int directions, ref SimRandom rng, out SpawnGroups groups)
        {
            groups = default;
            if (!SurveyComplete) return false;
            Weigh(view);
            for (int pick = 0; pick < Mathf.Min(directions, SpawnGroups.Max); pick++)
            {
                float total = 0f;
                for (int g = 0; g < _groupIds.Length; g++) total += _groupWeights[g];
                if (total <= 0f) break;
                float roll = rng.Value01() * total;
                int chosen = -1;
                for (int g = 0; g < _groupIds.Length; g++)
                {
                    if (_groupWeights[g] <= 0f) continue;
                    chosen = g;
                    roll -= _groupWeights[g];
                    if (roll < 0f) break;
                }
                groups.Add(_groupIds[chosen]);
                _groupWeights[chosen] = 0f;
            }
            return groups.Count > 0;
        }

        public bool TryResolve(IMatchView view, byte group, ref SimRandom rng, out Vector3 position)
        {
            position = default;
            int valid = 0;
            for (int i = 0; i < _points.Count; i++) if (_points[i].Group == group && _valid[i]) valid++;
            if (valid == 0) return false;
            int skip = rng.Range(0, valid);
            Vector3 offset = new Vector3(rng.Range(-Jitter, Jitter), 0f, rng.Range(-Jitter, Jitter));
            for (int i = 0; i < _points.Count; i++)
            {
                if (_points[i].Group != group || !_valid[i] || skip-- > 0) continue;
                if (IsAllowed(view, _points[i].Position + offset, out position) || IsAllowed(view, _points[i].Position, out position)) return true;
                _valid[i] = false;
                return false;
            }
            return false;
        }

        private bool IsAllowed(IMatchView view, Vector3 wanted, out Vector3 position) =>
            _ctx.Nav.TrySample(wanted, 1f, out position) && DistanceOk(view, position, out Vector3 nearest) &&
            !VisibilityCheck.AnyoneNotices(_ctx, position) && IsShort(Way(position, nearest));

        private bool DistanceOk(IMatchView view, Vector3 position, out Vector3 nearest)
        {
            nearest = default;
            float best = float.MaxValue;
            for (int id = 0; id < view.SurvivorCount; id++)
            {
                ref readonly SurvivorState survivor = ref view.Survivor(id);
                if (survivor.Life == LifeState.Dead) continue;
                float distance = (survivor.Position - position).sqrMagnitude;
                if (distance >= best) continue;
                best = distance;
                nearest = survivor.Position;
            }
            return best >= _config.spawnMinDistance * _config.spawnMinDistance && best <= _config.spawnMaxDistance * _config.spawnMaxDistance;
        }

        private bool IsShort(float way) => way >= 0f && way <= _config.spawnMaxPathLength;

        public float Way(Vector3 from, Vector3 to)
        {
            if (!_ctx.Nav.TrySample(to, 2f, out Vector3 goal) ||
                !_ctx.Nav.TryPath(from, goal, _corners, out int count, out bool complete) || !complete) return -1f;
            float length = 0f;
            for (int i = 1; i < count; i++) length += Vector3.Distance(_corners[i - 1], _corners[i]);
            return length;
        }

        /// <summary>Shares the weight of ahead, side and behind among the usable groups on that side.</summary>
        private void Weigh(IMatchView view)
        {
            for (int g = 0; g < _groupIds.Length; g++) _groupUsable[g] = false;
            for (int i = 0; i < _points.Count; i++)
                if (_valid[i]) _groupUsable[System.Array.IndexOf(_groupIds, _points[i].Group)] = true;

            Vector3 team = Vector3.zero;
            int alive = 0;
            for (int id = 0; id < view.SurvivorCount; id++)
            {
                if (view.Survivor(id).Life == LifeState.Dead) continue;
                team += view.Survivor(id).Position;
                alive++;
            }
            if (alive > 0) team /= alive;
            // The last stand has no way forward; every side counts the same.
            Vector3 forward = view.Match.Phase == MatchPhase.Advancing ? RouteGuide.DirectionAt(view.Level.Route, team) : Vector3.zero;
            int ahead = 0, side = 0, behind = 0;
            for (int g = 0; g < _groupIds.Length; g++)
            {
                if (!_groupUsable[g]) continue;
                switch (SideOf(forward, team, g))
                {
                    case 0: ahead++; break;
                    case 1: side++; break;
                    default: behind++; break;
                }
            }
            for (int g = 0; g < _groupIds.Length; g++)
            {
                _groupWeights[g] = 0f;
                if (!_groupUsable[g]) continue;
                if (forward == Vector3.zero)
                {
                    _groupWeights[g] = 1f;
                    continue;
                }
                switch (SideOf(forward, team, g))
                {
                    case 0: _groupWeights[g] = _config.spawnWeightAhead / ahead; break;
                    case 1: _groupWeights[g] = _config.spawnWeightSide / side; break;
                    default: _groupWeights[g] = _config.spawnWeightBehind / behind; break;
                }
            }
        }

        private int SideOf(Vector3 forward, Vector3 team, int group)
        {
            Vector3 offset = _groupCenters[group] - team;
            offset.y = 0f;
            float angle = Vector3.Angle(forward, offset);
            return angle <= AheadAngle ? 0 : angle <= SideAngle ? 1 : 2;
        }
    }
}
