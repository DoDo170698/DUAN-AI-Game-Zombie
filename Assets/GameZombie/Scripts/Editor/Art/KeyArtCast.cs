using System.Collections.Generic;
using System.Linq;
using GameZombie.Client;
using UnityEngine;

namespace GameZombie.Editor
{
    /// <summary>
    /// The zombies of the key pictures: who stands where, and how. As on a poster: the nearest is cut by the frame, one always
    /// reaches for the eye, the faces look at it, and no two neighbours hold themselves alike. Only numbers, so a test can check them.
    /// </summary>
    public static partial class KeyArt
    {
        /// <summary>One whose place and pose were chosen by hand.</summary>
        internal readonly struct Actor
        {
            /// <summary>Metres to the right of the eye and ahead of it; degrees by which he looks past it.</summary>
            public readonly float Right, Ahead, Past;
            public readonly ZombieMotion Motion;
            /// <summary>0 to 1 through the clip.</summary>
            public readonly float Moment;

            public Actor(float right, float ahead, ZombieMotion motion, float moment, float past = 0f) => (Right, Ahead, Motion, Moment, Past) = (right, ahead, motion, moment, past);
        }

        /// <summary>The front rows. The first of each is the nearest, and he keeps to the side: the lower middle is where the words are.</summary>
        internal static readonly Dictionary<string, Actor[]> Fronts = new Dictionary<string, Actor[]>
        {
            ["Menu"] = new[]
            {
                new Actor(1.17f, 2.2f, ZombieMotion.CrowdReachRight, 0.17f, -6f),
                new Actor(0.35f, 9.4f, ZombieMotion.HurryBent, 0.2f), new Actor(1.05f, 10.2f, ZombieMotion.RunReaching, 0.35f), new Actor(-0.35f, 10.6f, ZombieMotion.RunReeling, 0.1f),
                new Actor(1.75f, 11.2f, ZombieMotion.HurryArms, 0.6f), new Actor(0.5f, 11.9f, ZombieMotion.HurryReel, 0.4f), new Actor(1.25f, 12.8f, ZombieMotion.RunHunched, 0.7f)
            },
            ["Loading"] = new[]
            {
                new Actor(1.24f, 1.75f, ZombieMotion.CrowdReachRight, 0.17f, -4f), new Actor(-1.4f, 1.95f, ZombieMotion.CrowdClawLeft, 0.02f, 6f),
                new Actor(1.3f, 3.2f, ZombieMotion.HurryBent, 0.3f), new Actor(-1.3f, 3.4f, ZombieMotion.RunReeling, 0.15f),
                new Actor(2.3f, 3.5f, ZombieMotion.HurryReel, 0.6f), new Actor(-2.35f, 3.8f, ZombieMotion.HurryReach, 0.4f)
            },
            ["P01_HemGap"] = new[]
            {
                new Actor(1.06f, 1.35f, ZombieMotion.CrowdReachRight, 0.17f, -8f), new Actor(0.28f, 2.6f, ZombieMotion.HurryReel, 0.3f), new Actor(1.05f, 3.7f, ZombieMotion.CrowdClawRight, 0.03f),
                new Actor(-0.5f, 3.4f, ZombieMotion.RunHunched, 0.2f), new Actor(-0.1f, 4.7f, ZombieMotion.HurryArms, 0.5f)
            },
            ["P02_SanCho"] = new[]
            {
                new Actor(0.62f, 1.5f, ZombieMotion.CrowdGrab, 0.2f), new Actor(-0.45f, 2.9f, ZombieMotion.HurryBent, 0.3f), new Actor(1.5f, 3.1f, ZombieMotion.RunReeling, 0.15f),
                new Actor(0.2f, 3.9f, ZombieMotion.RunReaching, 0.4f), new Actor(2.9f, 3.1f, ZombieMotion.CrowdPushLeft, 0.2f)
            },
            ["P04_XomTro"] = new[]
            {
                new Actor(1.1f, 1.4f, ZombieMotion.CrowdReachLeft, 0.17f, 6f), new Actor(0.25f, 2.5f, ZombieMotion.RunReeling, 0.6f), new Actor(1f, 3.2f, ZombieMotion.CrowdPushRight, 0.2f),
                new Actor(-0.7f, 3.7f, ZombieMotion.HurryReach, 0.4f), new Actor(-0.05f, 4.6f, ZombieMotion.HurryBent, 0.8f)
            },
            ["P05_PhoQuan"] = new[]
            {
                new Actor(0.6f, 1.5f, ZombieMotion.CrowdReachRight, 0.17f, -4f), new Actor(-0.4f, 2.7f, ZombieMotion.HurrySlack, 0.3f), new Actor(1.4f, 3f, ZombieMotion.HurryReel, 0.7f),
                new Actor(0.12f, 3.9f, ZombieMotion.RunHunched, 0.5f), new Actor(2.7f, 2.9f, ZombieMotion.CrowdClawLeft, 0.03f)
            },
            ["P06_BaiGiuXe"] = new[]
            {
                // Through the gap of the first row, and in the lane behind it.
                new Actor(0.3f, 2f, ZombieMotion.CrowdReachLeft, 0.17f, 4f), new Actor(-0.45f, 2.9f, ZombieMotion.HurryBent, 0.3f), new Actor(1f, 3.3f, ZombieMotion.RunReeling, 0.15f),
                new Actor(0.2f, 3.9f, ZombieMotion.HurryReach, 0.4f), new Actor(-1.1f, 4.3f, ZombieMotion.RunHunched, 0.5f), new Actor(2.3f, 4f, ZombieMotion.HurryReel, 0.7f)
            },
            ["P07_HanhLang"] = new[]
            {
                // As narrow as the alley: one shoulder behind the other.
                new Actor(1.02f, 1.4f, ZombieMotion.CrowdClawLeft, 0.03f, 5f), new Actor(0.3f, 2.6f, ZombieMotion.HurryBent, 0.3f), new Actor(1.02f, 3.6f, ZombieMotion.RunReaching, 0.3f),
                new Actor(-0.5f, 3.4f, ZombieMotion.HurryReel, 0.7f), new Actor(-0.1f, 4.7f, ZombieMotion.RunReeling, 0.15f)
            },
            ["P03_BenXe"] = new[]
            {
                new Actor(1.08f, 1.35f, ZombieMotion.CrowdClawRight, 0.03f), new Actor(0.25f, 2.5f, ZombieMotion.RunReaching, 0.3f), new Actor(0.92f, 3.3f, ZombieMotion.RunHunched, 0.6f),
                new Actor(-0.7f, 3.6f, ZombieMotion.HurryReel, 0.7f), new Actor(-0.05f, 4.5f, ZombieMotion.HurryArms, 0.2f)
            }
        };

        /// <summary>What everybody else does. One in thirteen has both arms out.</summary>
        internal static readonly ZombieMotion[] Coming =
        {
            ZombieMotion.RunReaching, ZombieMotion.HurryBent, ZombieMotion.RunReeling, ZombieMotion.HurrySlack, ZombieMotion.RunHunched, ZombieMotion.HurryReel, ZombieMotion.HurryArms,
            ZombieMotion.HurryReach, ZombieMotion.WalkTwitch, ZombieMotion.WalkBent, ZombieMotion.WalkReach, ZombieMotion.WalkSlack, ZombieMotion.Jog
        };

        /// <summary>Deals out the poses of one picture.</summary>
        internal sealed class Cast
        {
            private readonly List<(Vector3 Foot, ZombieMotion Motion)> _there = new List<(Vector3, ZombieMotion)>();
            private readonly System.Random _random;
            private readonly Vector3 _eye;

            public Cast(System.Random random, Vector3 eye) => (_random, _eye) = (random, eye);

            public RigPose Chosen(Vector3 foot, in Actor actor)
            {
                _there.Add((foot, actor.Motion));
                return At(actor.Motion, actor.Moment, false);
            }

            public RigPose Any(Vector3 foot) => At(Next(foot), (float)_random.NextDouble(), _random.Next(2) == 0);

            /// <summary>What is seen least so far, but not what somebody beside him does, on the ground or in the picture.</summary>
            public ZombieMotion Next(Vector3 foot)
            {
                ZombieMotion motion = Coming.OrderBy(m => 0.9f * (float)_random.NextDouble()
                    + _there.Where(other => other.Motion == m).Sum(other => 1f + (Beside(other.Foot, foot, _eye) ? 1000f / (0.1f + (other.Foot - foot).sqrMagnitude) : 0f))).First();
                _there.Add((foot, motion));
                return motion;
            }

            public static bool Beside(Vector3 a, Vector3 b, Vector3 eye)
            {
                if ((a - b).sqrMagnitude < 1.5f * 1.5f) return true;
                Vector3 toA = a - eye, toB = b - eye;
                (toA.y, toB.y) = (0f, 0f);
                return Mathf.Abs(toA.magnitude - toB.magnitude) < 3f && Vector3.Angle(toA, toB) < 5f;
            }

            public IEnumerable<(Vector3 Foot, ZombieMotion Motion)> There => _there;
        }

        private static readonly Dictionary<ZombieMotion, List<RigPose>> s_Frames = new Dictionary<ZombieMotion, List<RigPose>>();

        /// <summary>One moment of a motion of the game, on the spot; "other" with left and right changed.</summary>
        internal static RigPose At(ZombieMotion motion, float moment, bool other)
        {
            if (!s_Frames.TryGetValue(motion, out List<RigPose> frames)) s_Frames[motion] = frames = ZombieAnimBaker.Frames(motion);
            RigPose pose = frames[Mathf.Min((int)(moment * frames.Count), frames.Count - 1)];
            pose = RigPose.Mix(pose, pose, 0f);
            if (other) ZombieStyles.Mirror(pose);
            pose.Hips = new Vector3(0f, pose.Hips.y, 0f);
            return pose;
        }
    }
}
