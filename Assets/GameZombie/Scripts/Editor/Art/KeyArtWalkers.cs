using UnityEngine;

namespace GameZombie.Editor
{
    public static partial class KeyArt
    {
        /// <summary>Some walkers so many metres before the eye, for RenderLook: whoever shoots has to make them out.</summary>
        internal static void Walkers(Transform eye, params float[] metres)
        {
            var random = new System.Random(5);
            var horde = new Horde("", random, eye, 0);
            foreach (float far in metres)
            {
                int tries = 0;
                while (tries < 60 && !horde.Stand(horde.Place(Range(random, -1.8f, 1.8f), far + Range(random, -0.5f, 0.5f)), 0.6f, true, 40f)) tries++;
            }
            Physics.SyncTransforms();
        }
    }
}
