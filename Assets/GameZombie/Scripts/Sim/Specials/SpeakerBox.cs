using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>The box on the back of a speaker zombie: upright, and it turns with the body.</summary>
    internal static class SpeakerBox
    {
        public static Vector3 Center(Vector3 feet, float yaw, SpecialConfig config) =>
            feet + Vector3.up * config.boxHeight - SurvivorGeometry.Forward(yaw, 0f) * config.boxBehind;

        /// <param name="dir">Must be normalized.</param>
        public static bool Raycast(Vector3 origin, Vector3 dir, float maxDist, Vector3 feet, float yaw, SpecialConfig config, out float dist) =>
            RaycastBox(origin, dir, maxDist, Center(feet, yaw, config), yaw, new Vector3(config.boxHalfWidth, config.boxHalfHeight, config.boxHalfDepth), out dist);

        /// <summary>Any upright box that turns with a body. Half is half its width, height and depth.</summary>
        public static bool RaycastBox(Vector3 origin, Vector3 dir, float maxDist, Vector3 center, float yaw, Vector3 half, out float dist)
        {
            Vector3 forward = SurvivorGeometry.Forward(yaw, 0f), right = new Vector3(forward.z, 0f, -forward.x);
            Vector3 offset = origin - center;
            float enter = 0f, leave = maxDist;
            dist = maxDist;
            if (!Clip(Vector3.Dot(offset, right), Vector3.Dot(dir, right), half.x, ref enter, ref leave) ||
                !Clip(offset.y, dir.y, half.y, ref enter, ref leave) ||
                !Clip(Vector3.Dot(offset, forward), Vector3.Dot(dir, forward), half.z, ref enter, ref leave)) return false;
            dist = enter;
            return true;
        }

        /// <summary>Keeps the part of the ray between two sides of the box.</summary>
        private static bool Clip(float from, float slope, float half, ref float enter, ref float leave)
        {
            if (Mathf.Abs(slope) < 1e-6f) return Mathf.Abs(from) <= half;
            float a = (-half - from) / slope, b = (half - from) / slope;
            enter = Mathf.Max(enter, Mathf.Min(a, b));
            leave = Mathf.Min(leave, Mathf.Max(a, b));
            return enter <= leave;
        }

        /// <summary>The middle of the half that sticks out from behind the body.</summary>
        public static Vector3 AimPoint(Vector3 feet, float yaw, SpecialConfig config) =>
            Center(feet, yaw, config) - SurvivorGeometry.Forward(yaw, 0f) * (config.boxHalfDepth * 0.5f);

        /// <summary>Whether a shot at that point gets there without going through the zombie first.</summary>
        public static bool IsOpenTo(Vector3 eye, Vector3 feet, float yaw, MatchConfig config)
        {
            Vector3 path = AimPoint(feet, yaw, config.Specials) - eye;
            float length = path.magnitude;
            if (length < 0.01f) return true;
            Vector3 dir = path / length;
            if (!Raycast(eye, dir, length, feet, yaw, config.Specials, out float toBox)) return false;
            return !HitMath.RayZombie(eye, dir, toBox, feet, config.Tech.zombieBodyHeight, config.Zombie.bodyHitRadius,
                config.Zombie.headHitRadius, out _, out _);
        }
    }
}
