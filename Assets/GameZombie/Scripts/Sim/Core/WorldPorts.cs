using UnityEngine;

namespace GameZombie.Sim
{
    public struct WorldHit { public Vector3 Point, Normal; public float Distance; }

    public interface IWorldQuery
    {
        bool Raycast(Vector3 origin, Vector3 dir, float maxDist, out WorldHit hit);
        bool HasLineOfSight(Vector3 from, Vector3 to);
    }

    public interface INavQuery
    {
        bool TrySample(Vector3 pos, float maxDist, out Vector3 onMesh);
        bool TryPath(Vector3 from, Vector3 to, Vector3[] corners, out int count, out bool complete);
        /// <summary>Moves on the walkable surface, sliding along its edges.</summary>
        Vector3 MoveAlong(Vector3 from, Vector3 delta);
    }

    public interface ISurvivorMotor
    {
        /// <summary>Feet position.</summary>
        Vector3 Position { get; }
        bool Grounded { get; }
        void Move(Vector3 displacement);
        /// <summary>False when the change is blocked, for example no headroom to stand up.</summary>
        bool TrySetCrouched(bool crouched);
        void Teleport(Vector3 position);
    }

    public interface IGateWorld { void Apply(in GateState gate); }
}
