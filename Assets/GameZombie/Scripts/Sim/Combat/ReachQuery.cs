using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>The zombies an arm can reach in front of a survivor, for a push as for a blade.</summary>
    internal sealed class ReachQuery
    {
        // Zombie chest, used for the line-of-sight check.
        internal const float ChestHeight = 1.2f;

        private readonly SimContext _ctx;
        private int[] _slots = new int[150];
        private int _count;
        private Vector3 _from;

        public ReachQuery(SimContext ctx) => _ctx = ctx;

        /// <param name="arc">The whole width in degrees.</param>
        public int Find(int id, float range, float arc)
        {
            ref readonly SurvivorState s = ref _ctx.Survivors[id];
            _from = s.Position;
            if (_slots.Length < _ctx.Horde.Capacity) _slots = new int[_ctx.Horde.Capacity];
            int near = _ctx.Horde.QueryRadius(_from, range, _slots);
            Vector3 eye = _ctx.Eye(id), forward = SurvivorGeometry.Forward(s.Yaw, 0f);
            _count = 0;
            for (int i = 0; i < near; i++)
            {
                Vector3 zombie = _ctx.Horde.Get(_slots[i]).Position;
                Vector3 offset = Flat(zombie - _from);
                bool inArc = offset.sqrMagnitude < 1e-6f || Vector3.Angle(forward, offset) <= arc * 0.5f;
                if (inArc && _ctx.World.HasLineOfSight(eye, zombie + Vector3.up * ChestHeight)) _slots[_count++] = _slots[i];
            }
            return _count;
        }

        /// <summary>The slot of the nearest one that is left. Ask for 0, 1, 2 and so on.</summary>
        public int Nearest(int index)
        {
            int best = index;
            float bestDistance = float.MaxValue;
            for (int i = index; i < _count; i++)
            {
                float distance = (_ctx.Horde.Get(_slots[i]).Position - _from).sqrMagnitude;
                if (distance >= bestDistance) continue;
                bestDistance = distance;
                best = i;
            }
            (_slots[index], _slots[best]) = (_slots[best], _slots[index]);
            return _slots[index];
        }

        public static Vector3 Away(Vector3 from, Vector3 to, Vector3 otherwise)
        {
            Vector3 away = Flat(to - from);
            return away.sqrMagnitude > 1e-6f ? away.normalized : otherwise;
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
