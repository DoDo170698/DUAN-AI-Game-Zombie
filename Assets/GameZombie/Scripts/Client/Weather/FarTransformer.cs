using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>
    /// "Cúp Điện": now and then a transformer on the far side of the town blows. When and where follows from the seed and the
    /// clock of the match, so a whole team sees the same one. Nothing in the match knows about it.
    /// </summary>
    internal static class FarTransformer
    {
        /// <summary>One in every such stretch of the clock, and never close to its end: two of them are at least 25 s apart.</summary>
        internal const float Stretch = 55f, Soonest = 8f, Latest = 38f;
        internal const float Seconds = 0.9f;
        private const float SecondFlash = 0.18f, Nearest = 160f, Farthest = 420f, SpeedOfSound = 340f;

        internal readonly struct Blow
        {
            /// <summary>On the clock of the match.</summary>
            public readonly float At;
            /// <summary>Metres. The bang needs its time for them.</summary>
            public readonly float Away;
            /// <summary>Flat, one metre long.</summary>
            public readonly Vector3 Way;

            public Blow(float at, float away, float turn) => (At, Away, Way) = (at, away, new Vector3(Mathf.Sin(turn * 2f * Mathf.PI), 0f, Mathf.Cos(turn * 2f * Mathf.PI)));

            public float HeardAt => At + Away / SpeedOfSound;
        }

        internal static int StretchAt(float elapsed) => Mathf.FloorToInt(elapsed / Stretch);

        internal static Blow In(ulong seed, int stretch)
        {
            ulong luck = Shuffled(seed + (ulong)stretch * 0x9E3779B97F4A7C15UL);
            return new Blow(stretch * Stretch + Mathf.Lerp(Soonest, Latest, Share(luck)), Mathf.Lerp(Nearest, Farthest, Share(luck >> 20)), Share(luck >> 40));
        }

        /// <summary>A weak flash and a stronger one that burns out: two in a fifth of a second, then nothing for a long while.</summary>
        internal static float Glow(float seconds) =>
            seconds < 0f || seconds >= Seconds ? 0f
                : 0.45f * Mathf.Exp(-16f * seconds) + (seconds < SecondFlash ? 0f : Mathf.Exp(-6f * (seconds - SecondFlash))) * Mathf.Clamp01((Seconds - seconds) / 0.3f);

        private static float Share(ulong luck) => (luck & 0xFFFFF) / (float)0x100000;

        private static ulong Shuffled(ulong x)
        {
            x = (x ^ (x >> 30)) * 0xBF58476D1CE4E5B9UL;
            x = (x ^ (x >> 27)) * 0x94D049BB133111EBUL;
            return x ^ (x >> 31);
        }
    }
}
