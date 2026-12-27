using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>
    /// The three speakers on the cart behind the boss. He holds the shafts, so the cart turns around him. They break from the
    /// top down; only the one whose turn it is loses health.
    /// </summary>
    internal static class BossSpeakers
    {
        /// <summary>No part of a speaker is farther than this from the middle of his body.</summary>
        public const float Reach = 3.4f;
        /// <summary>From his feet back to the middle of the cart.</summary>
        private const float Hitch = 2.05f;
        // As modelled: height of the middle, how far it is in front of the middle of the cart, and half the size.
        private static readonly float[] Height = { 2.715f, 2.01f, 1.14f }, Ahead = { 0.1f, 0.12f, 0.14f };
        private static readonly Vector3[] Half = { new Vector3(0.49f, 0.31f, 0.32f), new Vector3(0.62f, 0.39f, 0.37f), new Vector3(0.78f, 0.475f, 0.42f) };

        public static Vector3 Center(Vector3 feet, float yaw, int speaker) =>
            feet + Vector3.up * Height[speaker] + SurvivorGeometry.Forward(yaw, 0f) * (Ahead[speaker] - Hitch);

        /// <param name="dir">Must be normalized.</param>
        public static bool Raycast(Vector3 origin, Vector3 dir, float maxDist, Vector3 feet, float yaw, int speaker, out float dist) =>
            SpeakerBox.RaycastBox(origin, dir, maxDist, Center(feet, yaw, speaker), yaw, Half[speaker], out dist);

        /// <summary>The nearest of those that are still whole, or -1.</summary>
        public static int RaycastWhole(Vector3 origin, Vector3 dir, float maxDist, Vector3 feet, float yaw, int broken, out float dist)
        {
            int hit = -1;
            dist = maxDist;
            for (int speaker = broken; speaker < BossConfig.Stages; speaker++)
            {
                if (!Raycast(origin, dir, dist, feet, yaw, speaker, out float to)) continue;
                hit = speaker;
                dist = to;
            }
            return hit;
        }

        /// <summary>Whether a shot at the middle of this speaker gets there without going through his body or another speaker first.</summary>
        public static bool IsOpenTo(Vector3 eye, Vector3 feet, float yaw, int speaker, MatchConfig config)
        {
            Vector3 path = Center(feet, yaw, speaker) - eye;
            float length = path.magnitude;
            if (length < 0.01f) return true;
            Vector3 dir = path / length;
            return RaycastWhole(eye, dir, length, feet, yaw, speaker, out float toBox) == speaker &&
                   !HitMath.RayZombie(eye, dir, toBox, feet, config.Tech.zombieBodyHeight, config.Zombie.bodyHitRadius, config.Zombie.headHitRadius, out _, out _);
        }
    }
}
