using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>Ray tests against the head sphere and body capsule of a zombie. No colliders involved.</summary>
    internal static class HitMath
    {
        /// <param name="dir">Must be normalized.</param>
        public static bool RayZombie(Vector3 origin, Vector3 dir, float maxDist, Vector3 feet, float height,
            float bodyRadius, float headRadius, out HitZone zone, out float dist)
        {
            zone = HitZone.Body;
            dist = maxDist;
            bool hit = false;
            Vector3 head = feet + Vector3.up * (height - headRadius);
            if (RaySphere(origin, dir, head, headRadius, out float headDist) && headDist <= dist)
            {
                zone = HitZone.Head;
                dist = headDist;
                hit = true;
            }

            float top = Mathf.Max(bodyRadius, height - 2f * headRadius - bodyRadius);
            if (RayVerticalCapsule(origin, dir, feet + Vector3.up * bodyRadius, top - bodyRadius, bodyRadius, out float bodyDist) &&
                (bodyDist < dist || (!hit && bodyDist <= dist)))
            {
                zone = HitZone.Body;
                dist = bodyDist;
                hit = true;
            }
            return hit;
        }

        /// <summary>Distance is zero when the ray starts inside.</summary>
        public static bool RaySphere(Vector3 origin, Vector3 dir, Vector3 center, float radius, out float dist)
        {
            dist = 0f;
            Vector3 offset = origin - center;
            float c = offset.sqrMagnitude - radius * radius;
            if (c <= 0f) return true;
            float b = Vector3.Dot(offset, dir);
            float discriminant = b * b - c;
            if (b > 0f || discriminant < 0f) return false;
            dist = -b - Mathf.Sqrt(discriminant);
            return true;
        }

        /// <param name="bottom">Centre of the lower cap.</param>
        public static bool RayVerticalCapsule(Vector3 origin, Vector3 dir, Vector3 bottom, float length, float radius, out float dist)
        {
            Vector3 top = bottom + Vector3.up * length;
            bool hit = RaySphere(origin, dir, bottom, radius, out dist);
            if (RaySphere(origin, dir, top, radius, out float topDist) && (!hit || topDist < dist))
            {
                dist = topDist;
                hit = true;
            }

            // Infinite cylinder around the axis, then keep the part between the caps.
            float ox = origin.x - bottom.x, oz = origin.z - bottom.z;
            float a = dir.x * dir.x + dir.z * dir.z;
            float c = ox * ox + oz * oz - radius * radius;
            float side = 0f;
            if (c > 0f)
            {
                float b = ox * dir.x + oz * dir.z;
                float discriminant = b * b - a * c;
                if (a < 1e-8f || b > 0f || discriminant < 0f) return hit;
                side = (-b - Mathf.Sqrt(discriminant)) / a;
            }
            float y = origin.y + dir.y * side;
            if (y < bottom.y || y > top.y || (hit && side >= dist)) return hit;
            dist = side;
            return true;
        }
    }
}
