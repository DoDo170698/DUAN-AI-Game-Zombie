using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>Path searches allowed in the current tick, shared by zombies and region lookups.</summary>
    internal sealed class PathBudget
    {
        private readonly int _perTick;
        public PathBudget(int perTick) => _perTick = perTick;
        public int Left { get; private set; }
        public void Refill() => Left = _perTick;
        public void Spend() => Left--;
    }

    /// <summary>
    /// Areas separated by closed gates, compared as integers instead of searching a path per zombie.
    /// An open gate merges the areas on both sides.
    /// </summary>
    internal sealed class NavRegions
    {
        /// <summary>Not looked up yet.</summary>
        public const int Pending = -2;
        /// <summary>No anchor can be reached.</summary>
        public const int None = -1;
        private const int SurvivorRefreshTicks = SimTime.TicksPerSecond / 2;

        private readonly SimContext _ctx;
        private readonly PathBudget _budget;
        private readonly NearbyGround _ground;
        private readonly Vector3[] _corners;
        private readonly int[] _merged;
        private readonly int[] _survivorRegion;
        private readonly bool[] _survivorDue;
        private int _openGates;

        public NavRegions(SimContext ctx, PathBudget budget, NearbyGround ground, Vector3[] cornerBuffer)
        {
            _ctx = ctx;
            _budget = budget;
            _ground = ground;
            _corners = cornerBuffer;
            _merged = new int[ctx.Level.RegionAnchors.Count];
            _survivorRegion = new int[ctx.Survivors.Length];
            _survivorDue = new bool[ctx.Survivors.Length];
            for (int i = 0; i < _merged.Length; i++) _merged[i] = i;
            for (int id = 0; id < _survivorRegion.Length; id++)
            {
                _survivorRegion[id] = None;
                RefreshSurvivor(id);
            }
        }

        public void Tick(uint tick)
        {
            bool gateOpened = MergeOpenGates();
            for (int id = 0; id < _survivorDue.Length; id++)
            {
                // Spread over the half second so the six lookups never land on one tick.
                if (gateOpened || (tick + (uint)(id * SurvivorRefreshTicks / _survivorDue.Length)) % SurvivorRefreshTicks == 0)
                    _survivorDue[id] = true;
                if (!_survivorDue[id] || !CanLookUp) continue;
                _survivorDue[id] = false;
                RefreshSurvivor(id);
            }
        }

        /// <summary>True when a whole lookup fits in what is left of this tick.</summary>
        public bool CanLookUp => _budget.Left >= Mathf.Min(_merged.Length, _ctx.Config.Tech.pathsPerTick);

        public int OfSurvivor(int id) => _survivorRegion[id];

        /// <summary>The first anchor with a complete path from the point.</summary>
        public int LookUp(Vector3 point)
        {
            for (int i = 0; i < _merged.Length; i++)
                if (Reaches(point, i)) return i;
            return None;
        }

        public bool Connected(int a, int b) => a >= 0 && b >= 0 && _merged[a] == _merged[b];

        private void RefreshSurvivor(int id)
        {
            Vector3 position = _ctx.Survivors[id].Position;
            // Standing off the mesh, for example on a crate, keeps the last known region.
            if (!_ground.TryFind(position, 1f, out Vector3 onMesh)) return;
            int current = _survivorRegion[id];
            if (current >= 0 && Reaches(onMesh, current)) return;
            int found = LookUp(onMesh);
            if (found >= 0) _survivorRegion[id] = found;
        }

        private bool Reaches(Vector3 point, int anchor)
        {
            _budget.Spend();
            return _ctx.Nav.TryPath(point, _ctx.Level.RegionAnchors[anchor], _corners, out _, out bool complete) && complete;
        }

        private bool MergeOpenGates()
        {
            int open = 0;
            for (int i = 0; i < _ctx.Gates.Length; i++)
                if (GateRules.LetsWalk(_ctx.Level.Gates[i], _ctx.Gates[i])) open++;
            if (open == _openGates) return false;
            _openGates = open;
            for (int i = 0; i < _ctx.Gates.Length; i++)
                _merged[i + 1] = GateRules.LetsWalk(_ctx.Level.Gates[i], _ctx.Gates[i]) ? _merged[i] : i + 1;
            return true;
        }
    }
}
