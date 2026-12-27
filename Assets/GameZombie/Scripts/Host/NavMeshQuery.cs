using GameZombie.Sim;
using UnityEngine;
using UnityEngine.AI;

namespace GameZombie.Host
{
    /// <summary>Walkable-surface queries. One path object is reused, so nothing allocates after construction.</summary>
    internal sealed class NavMeshQuery : INavQuery
    {
        private const float SnapDistance = 0.5f;
        private const float EdgeOffset = 0.01f;
        /// <summary>Longer than one step of anybody.</summary>
        private const float FirstStep = 0.2f;

        private readonly NavMeshPath _path = new NavMeshPath();

        /// <summary>Areas that may be walked. GateWorld leaves closed gates out.</summary>
        public int AreaMask { get; set; } = NavMesh.AllAreas;

        public bool TrySample(Vector3 pos, float maxDist, out Vector3 onMesh)
        {
            bool found = NavMesh.SamplePosition(pos, out NavMeshHit hit, maxDist, AreaMask);
            onMesh = found ? hit.position : pos;
            return found;
        }

        public bool TryPath(Vector3 from, Vector3 to, Vector3[] corners, out int count, out bool complete)
        {
            count = 0;
            complete = false;
            if (!NavMesh.CalculatePath(from, to, AreaMask, _path)) return false;
            count = _path.GetCornersNonAlloc(corners);
            // A full buffer may have cut the path short; following it still leads the right way.
            complete = _path.status == NavMeshPathStatus.PathComplete;
            return count > 0;
        }

        public Vector3 MoveAlong(Vector3 from, Vector3 delta)
        {
            Vector3 moved = Slide(from, delta);
            if (moved != from) return moved;
            // Exactly on the corner of a hole a ray ends where it began, whatever its direction. The walkable point nearest to where
            // a short step would lead lies farther along the edge; the rest of the way begins there, so that nobody gets behind a wall.
            Vector3 first = Vector3.ClampMagnitude(delta, FirstStep), start = Snap(from + first, from);
            return start == from || first == delta ? start : Slide(start, delta - first);
        }

        private Vector3 Slide(Vector3 from, Vector3 delta)
        {
            Vector3 target = from + delta;
            if (NavMesh.Raycast(from, target, out NavMeshHit edge, AreaMask))
            {
                if (float.IsInfinity(edge.distance) || edge.mask == 0 && !TrySample(from, SnapDistance, out _)) return Snap(from, from);
                Vector3 normal = edge.normal;
                normal.y = 0f;
                Vector3 rest = target - edge.position;
                rest.y = 0f;
                Vector3 slide = rest - normal * Vector3.Dot(rest, normal);
                Vector3 start = edge.position + normal * EdgeOffset;
                target = slide.sqrMagnitude < 1e-8f ? start
                    : NavMesh.Raycast(start, start + slide, out NavMeshHit second, AreaMask) ? second.position : start + slide;
            }
            return Snap(target, from);
        }

        private Vector3 Snap(Vector3 position, Vector3 fallback) =>
            NavMesh.SamplePosition(position, out NavMeshHit hit, SnapDistance, AreaMask) ? hit.position : fallback;
    }
}
