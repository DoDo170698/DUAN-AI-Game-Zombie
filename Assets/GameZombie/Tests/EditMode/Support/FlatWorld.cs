using System.Collections.Generic;
using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Tests
{
    /// <summary>Endless floor at y = 0 plus boxes. A gate blocks its box until somebody can walk under it.</summary>
    internal sealed class FlatWorld : IWorldQuery, INavQuery, IGateWorld
    {
        public readonly List<Bounds> Walls = new List<Bounds>();
        /// <summary>Low things. They stop feet but no looks and no blows, and the walkable ground ends a little before them.</summary>
        public readonly List<Bounds> Props = new List<Bounds>();
        private const float Margin = 0.35f;
        public readonly List<GateState> AppliedGates = new List<GateState>();
        public readonly Dictionary<int, Bounds> GateBlockers = new Dictionary<int, Bounds>();

        public void Apply(in GateState gate)
        {
            AppliedGates.Add(gate);
            if (GateBlockers.TryGetValue(gate.Id, out Bounds box) && GateRules.LetsWalk(new GateDef { Size = box.size }, gate)) GateBlockers.Remove(gate.Id);
        }

        public bool Raycast(Vector3 origin, Vector3 dir, float maxDist, out WorldHit hit)
        {
            hit = default;
            float best = maxDist;
            bool found = false;
            if (dir.y < -1e-6f && origin.y / -dir.y <= best)
            {
                best = origin.y / -dir.y;
                hit.Normal = Vector3.up;
                found = true;
            }
            foreach (Bounds wall in Walls)
            {
                if (!wall.IntersectRay(new Ray(origin, dir), out float dist) || dist < 0f || dist > best) continue;
                best = dist;
                hit.Normal = -dir;
                found = true;
            }
            hit.Distance = best;
            hit.Point = origin + dir * best;
            return found;
        }

        public bool HasLineOfSight(Vector3 from, Vector3 to)
        {
            Vector3 offset = to - from;
            return !Raycast(from, offset.normalized, offset.magnitude, out _);
        }

        public bool Blocks(Vector3 feet)
        {
            Vector3 point = feet + Vector3.up * 0.5f;
            foreach (Bounds wall in Walls) if (wall.Contains(point)) return true;
            foreach (Bounds gate in GateBlockers.Values) if (gate.Contains(point)) return true;
            return false;
        }

        /// <summary>The height counts as much as the way across, as it does on the real walkable ground.</summary>
        public bool TrySample(Vector3 pos, float maxDist, out Vector3 onMesh)
        {
            onMesh = pos;
            if (Mathf.Abs(pos.y) > maxDist) return false;
            Vector3 below = new Vector3(pos.x, 0f, pos.z);
            if (Props.Count == 0 || IsWalkable(below))
            {
                onMesh = below;
                return true;
            }
            float across = Mathf.Sqrt(maxDist * maxDist - pos.y * pos.y);
            for (float away = 0.05f; away <= across; away += 0.05f)
            for (int i = 0; i < 64; i++)
            {
                float angle = i * Mathf.PI / 32f;
                Vector3 point = new Vector3(pos.x + Mathf.Sin(angle) * away, 0f, pos.z + Mathf.Cos(angle) * away);
                if (!IsWalkable(point)) continue;
                onMesh = point;
                return true;
            }
            return false;
        }

        /// <summary>Height of the thing somebody stands on: a prop holds whoever was above it, the others stand between props.</summary>
        public float FloorAt(Vector3 feet, float height)
        {
            float floor = 0f;
            foreach (Bounds prop in Props)
            {
                float top = prop.center.y + prop.size.y * 0.5f;
                if (height >= top - 0.01f && Mathf.Abs(feet.x - prop.center.x) <= prop.size.x * 0.5f &&
                    Mathf.Abs(feet.z - prop.center.z) <= prop.size.z * 0.5f) floor = Mathf.Max(floor, top);
            }
            return floor;
        }

        private bool IsWalkable(Vector3 point) => !Props.Exists(prop => Covers(prop, point)) && !Walls.Exists(wall => Covers(wall, point));

        private static bool Covers(Bounds box, Vector3 point) =>
            Mathf.Abs(point.x - box.center.x) < box.size.x * 0.5f + Margin && Mathf.Abs(point.z - box.center.z) < box.size.z * 0.5f + Margin;

        /// <summary>Straight line, incomplete when a closed gate lies across it. No path at all to a place above the ground.</summary>
        public bool TryPath(Vector3 from, Vector3 to, Vector3[] corners, out int count, out bool complete)
        {
            PathCalls++;
            count = 0;
            complete = false;
            if (!TrySample(to, 1f, out _)) return false;
            corners[0] = from;
            corners[1] = to;
            count = 2;
            complete = !PathsBlocked;
            Vector3 origin = from + Vector3.up, offset = to - from;
            foreach (Bounds gate in GateBlockers.Values)
                if (gate.IntersectRay(new Ray(origin, offset.normalized), out float dist) && dist <= offset.magnitude) complete = false;
            return true;
        }

        public int PathCalls;
        public bool PathsBlocked;

        public Vector3 MoveAlong(Vector3 from, Vector3 delta)
        {
            Vector3 origin = from + Vector3.up;
            delta.y = 0f;
            foreach (Bounds box in Walls) if (Crosses(box, origin, delta)) return from;
            foreach (Bounds gate in GateBlockers.Values) if (Crosses(gate, origin, delta)) return from;
            if (Props.Count > 0)
            {
                int steps = Mathf.CeilToInt(delta.magnitude / 0.1f);
                for (int i = 1; i <= steps; i++) if (!IsWalkable(from + delta * ((float)i / steps))) return from;
            }
            return from + delta;
        }

        private static bool Crosses(Bounds box, Vector3 origin, Vector3 delta) =>
            delta.sqrMagnitude > 0f && box.IntersectRay(new Ray(origin, delta.normalized), out float dist) && dist <= delta.magnitude;
    }

    internal sealed class FakeMotor : ISurvivorMotor
    {
        private readonly FlatWorld _world;
        public FakeMotor(FlatWorld world) => _world = world;

        public bool LowCeiling;
        public Vector3 Position { get; private set; }
        public bool Grounded { get; private set; } = true;

        public void Move(Vector3 displacement)
        {
            Vector3 next = Position + displacement;
            float floor = _world.FloorAt(next, Position.y);
            next.y = Mathf.Max(floor, next.y);
            if (_world.Blocks(next)) next = new Vector3(Position.x, next.y, Position.z);
            Grounded = next.y <= floor;
            Position = next;
        }

        public bool TrySetCrouched(bool crouched) => crouched || !LowCeiling;

        public void Teleport(Vector3 position)
        {
            Position = position;
            Grounded = position.y <= _world.FloorAt(position, position.y);
        }
    }

    internal sealed class ScriptedBrain : ISurvivorBrain
    {
        public SurvivorCommand Command;
        public bool Human;
        public int ThinkCount;
        public bool Attached;

        public bool IsHuman => Human;
        public void OnAttached(int survivorId) => Attached = true;
        public void OnDetached() => Attached = false;
        public SurvivorCommand Think(in BrainContext ctx)
        {
            ThinkCount++;
            return Command;
        }
    }
}
