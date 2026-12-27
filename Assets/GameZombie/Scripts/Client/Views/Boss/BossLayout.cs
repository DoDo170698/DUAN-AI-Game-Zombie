using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>
    /// Where the parts of the showman's cart are, in metres from the middle of its floor on the ground, +Z ahead. From
    /// special_showman_cart.json. He holds the shafts with both hands, so the cart turns around him and not around itself.
    /// </summary>
    internal static class BossLayout
    {
        public const float BodyScale = 1.35f, Hitch = 2.05f, WheelRadius = 0.3f;
        public const int Speakers = 3, BodyBone = 0, FirstWheel = 1, Wheels = 4, FirstSpeaker = FirstWheel + Wheels, Bones = FirstSpeaker + Speakers;

        public static readonly Vector3[] Wheel = { new Vector3(-0.93f, 0.3f, 0.5f), new Vector3(-0.93f, 0.3f, -0.5f), new Vector3(0.93f, 0.3f, 0.5f), new Vector3(0.93f, 0.3f, -0.5f) };

        /// <summary>In the order in which they break: C on top, then B, then A at the bottom.</summary>
        public static readonly string[] SpeakerNames = { "C", "B", "A" };
        public static readonly Vector3[] Speaker = { new Vector3(0f, 2.405f, 0.1f), new Vector3(0f, 1.62f, 0.12f), new Vector3(0f, 0.665f, 0.14f) };
        /// <summary>The cone that is torn out of each.</summary>
        public static readonly Vector3[] Hole = { new Vector3(0.211f, 2.715f, 0.44f), new Vector3(0.156f, 2.01f, 0.51f), new Vector3(-0.356f, 1.14f, 0.58f) };
        public static readonly Vector3 Generator = new Vector3(0.1f, 1.06f, -0.51f), Post = new Vector3(0.6f, 2.55f, -0.45f), Lamps = new Vector3(0f, 2f, 1.1f),
            RimLamp = new Vector3(0f, 3.75f, 0.6f), RimAim = new Vector3(0f, 1.9f, Hitch), NightLamp = new Vector3(0f, 4.2f, Hitch + 0.3f);

        /// <summary>Half of each box; it stands on the point in Speaker. The match hits the same boxes, see BossSpeakers.</summary>
        private static readonly Vector3[] Half = { new Vector3(0.49f, 0.31f, 0.32f), new Vector3(0.62f, 0.39f, 0.37f), new Vector3(0.78f, 0.475f, 0.42f) };

        /// <summary>One of the speakers, in the space of the cart.</summary>
        public static Bounds BoxOf(int speaker) => new Bounds(Speaker[speaker] + Vector3.up * Half[speaker].y, Half[speaker] * 2f);

        /// <summary>The first whole speaker on a line in the space of the cart, -1 for none.</summary>
        public static int FirstBox(Ray line, int broken)
        {
            int first = -1;
            float best = float.PositiveInfinity;
            for (int i = broken; i < Speakers; i++)
                if (BoxOf(i).IntersectRay(line, out float at) && at < best) (first, best) = (i, at);
            return first;
        }

        public static Vector3 CartOf(Vector3 feet, Quaternion turn) => feet - turn * Vector3.forward * Hitch;

        /// <summary>Speakers that are gone in this stage of the fight.</summary>
        public static int BrokenIn(in BossState boss) => boss.Act == BossAct.Dying ? Speakers : Mathf.Clamp(boss.Stage - 1, 0, Speakers);
    }
}
