using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>What a zombie died with, on its head or hanging from its body. The three helmets are one mesh with the colour moved along the atlas.</summary>
    internal enum ZombieHeadwear : byte { None, HelmetRed, HelmetBlue, HelmetBlack, NonLa, BucketHat, Mask, Backpack, Sack, SlingBag, Apron }

    internal static class ZombieHeadwears
    {
        /// <summary>Meshes per body: the order in which the builder stores them, each with <see cref="LodCount"/> levels.</summary>
        public static readonly string[] MeshNames = { "Helmet_Red", "NonLa", "BucketHat", "Mask", "Backpack", "Sack", "SlingBag", "Apron" };
        /// <summary>So many of them sit on the head bone. The others bend with the body and have an atlas of their own.</summary>
        public const int HeadPieces = 4;
        public const int LodCount = 2;

        // Shares in percent, in the order of the enum from HelmetRed on; the rest go bareheaded and carry nothing. A helmet is the
        // mark of a zombie that survives a shot in the head, so an ordinary one never wears it.
        private static readonly float[] Shares = { 0f, 0f, 0f, 12f, 10f, 12f, 7f, 5f, 7f, 6f };

        /// <summary>The same roll (0 to 1) always gives the same thing. Only the picture knows; the match never does.</summary>
        public static ZombieHeadwear Choose(float roll)
        {
            float left = roll * 100f;
            for (int i = 0; i < Shares.Length; i++)
            {
                left -= Shares[i];
                if (left < 0f) return (ZombieHeadwear)(i + 1);
            }
            return ZombieHeadwear.None;
        }

        public static int MeshOf(ZombieHeadwear worn) => worn <= ZombieHeadwear.HelmetBlack ? 0 : worn - ZombieHeadwear.HelmetBlack;

        public static float UvOffset(ZombieHeadwear worn) =>
            worn == ZombieHeadwear.HelmetBlue ? 0.333008f : worn == ZombieHeadwear.HelmetBlack ? 0.666016f : 0f;
    }
}
