using System.Collections.Generic;
using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>Where the main route leads from a place in the level.</summary>
    internal static class RouteGuide
    {
        private const float LookAhead = 12f;

        /// <summary>Flat unit direction along the route from the point of it that is nearest; zero without a route.</summary>
        public static Vector3 DirectionAt(IReadOnlyList<RouteNode> route, Vector3 position)
        {
            if (route.Count < 2) return Vector3.zero;
            float best = float.MaxValue;
            int segment = 0;
            Vector3 onRoute = route[0].Position;
            for (int i = 0; i + 1 < route.Count; i++)
            {
                Vector3 point = NearestOnSegment(route[i].Position, route[i + 1].Position, position);
                float distance = (point - position).sqrMagnitude;
                if (distance >= best) continue;
                best = distance;
                segment = i;
                onRoute = point;
            }

            float left = LookAhead;
            Vector3 ahead = onRoute;
            for (int i = segment + 1; i < route.Count && left > 0f; i++)
            {
                Vector3 step = route[i].Position - ahead;
                float length = step.magnitude;
                if (length < 1e-4f) continue;
                ahead += step * (Mathf.Min(left, length) / length);
                left -= length;
            }
            Vector3 direction = ahead - onRoute;
            if (direction.sqrMagnitude < 0.01f) direction = route[route.Count - 1].Position - route[route.Count - 2].Position;
            direction.y = 0f;
            return direction.normalized;
        }

        private static Vector3 NearestOnSegment(Vector3 a, Vector3 b, Vector3 point)
        {
            Vector3 along = b - a;
            float length = along.sqrMagnitude;
            return length < 1e-6f ? a : a + along * Mathf.Clamp01(Vector3.Dot(point - a, along) / length);
        }
    }
}
