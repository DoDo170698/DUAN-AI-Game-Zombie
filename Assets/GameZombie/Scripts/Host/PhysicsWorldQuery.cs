using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Host
{
    internal sealed class PhysicsWorldQuery : IWorldQuery
    {
        public bool Raycast(Vector3 origin, Vector3 dir, float maxDist, out WorldHit hit)
        {
            bool found = Physics.Raycast(origin, dir, out RaycastHit physicsHit, maxDist, GameLayers.WorldMask, QueryTriggerInteraction.Ignore);
            hit = found
                ? new WorldHit { Point = physicsHit.point, Normal = physicsHit.normal, Distance = physicsHit.distance }
                : default;
            return found;
        }

        public bool HasLineOfSight(Vector3 from, Vector3 to) =>
            !Physics.Linecast(from, to, GameLayers.WorldMask, QueryTriggerInteraction.Ignore);
    }
}
