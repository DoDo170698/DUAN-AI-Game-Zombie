using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>
    /// Places on the bodies of the cable thief and the porter, in metres in the pose they were modelled in, for
    /// <see cref="ZombieAnimator.OnBone"/>. From special_cable.json, special_porter_props.json and special_clips.json.
    /// </summary>
    internal static class SpecialLayout
    {
        // ---- Cable: bare copper in both hands, the hook over his shoulder, the meter on his belly.
        public const string LeftHand = "Bip01 L Hand", RightHand = "Bip01 R Hand", Chest = "Bip01 Spine2", Belly = "Bip01 Spine", Head = "Bip01 Head";
        public static readonly Vector3 LeftTip = new Vector3(-0.5421f, 0.9813f, 0.2734f), RightTip = new Vector3(0.5421f, 0.9813f, 0.2734f), HookTip = new Vector3(0.3618f, 1.8714f, -0.2135f),
            Breast = new Vector3(0f, 1.3f, 0.15f), Meter = new Vector3(-0.035f, 1.12f, 0.2f), Mouth = new Vector3(0f, 1.5856f, 0.1297f);

        // ---- Porter: the pole has its zero on the shoulder and +Z towards the front basket, a basket hangs down from its zero.
        public static readonly Vector3 Shoulder = new Vector3(0.122f, 1.505f, -0.045f);
        /// <summary>Along the pole, front and back.</summary>
        public static readonly Vector3[] Hang = { new Vector3(0f, -0.0726f, 1.15f), new Vector3(0f, -0.0726f, -1.15f) };
        /// <summary>From where it hangs down to its middle and to its bottom.</summary>
        public const float BasketMiddle = 0.72f, BasketBottom = 0.87f, BasketRadius = 0.3f;
        /// <summary>To the right of the way she goes.</summary>
        public const float PoleYaw = 35f;
        private const float Fps = 30f;

        // The clips turn the pole; its yaw at every frame of them.
        private static readonly float[] s_Brace =
        {
            35f, 34.46f, 32.97f, 30.71f, 27.85f, 24.58f, 21.07f, 17.51f, 14.08f, 10.95f, 8.31f, 6.33f,
            5.2f, 5f, 5f, 5f, 5f, 5f, 5f, 5f, 5f, 5f
        };
        private static readonly float[] s_Sweep =
        {
            5f, 14.69f, 62.02f, 108.73f, 147.64f, 176.95f, 204.37f, 230.19f, 254.41f, 277.04f, 298.06f, 317.46f,
            335.22f, 351.31f, 365.68f, 378.26f, 388.59f, 396.18f, 400.77f, 401.62f, 400.04f, 398.33f, 396.56f, 394.8f,
            393.15f, 391.67f, 390.44f, 389.55f, 389.06f, 389.08f, 389.62f, 390.56f, 391.7f, 392.89f, 393.95f, 394.71f,
            395f
        };

        /// <summary>Degrees between the way she faces and the pole at this moment of a clip. The sweep ends one whole turn later.</summary>
        public static float PoleYawAt(ZombieMotion motion, float seconds) =>
            motion == ZombieMotion.PorterBrace ? Sample(s_Brace, seconds) : motion == ZombieMotion.PorterSweep ? Sample(s_Sweep, seconds) : PoleYaw;

        /// <summary>Seconds of the sweep in which the baskets fly around her.</summary>
        public const float SweepFrom = 0.03f, SweepTo = 0.63f;

        private static float Sample(float[] frames, float seconds)
        {
            float at = Mathf.Clamp(seconds * Fps, 0f, frames.Length - 1);
            int low = Mathf.Min((int)at, frames.Length - 2);
            return Mathf.Lerp(frames[low], frames[low + 1], at - low);
        }
    }
}
