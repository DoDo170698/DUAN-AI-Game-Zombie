using System;
using UnityEngine;

namespace GameZombie.Editor
{
    /// <summary>
    /// The sign over the way out of the market. The house behind it has a floor with windows, and the cage of one of them cut
    /// through the name. Here it hangs lower, over the shutters. The other streets end at a wall without windows and keep theirs.
    /// A file of its own, so that only the light of this stage has to be baked again.
    /// </summary>
    internal static class AlleySign
    {
        private const float Before = 4.6f, After = 3.45f, Out = 0.1f;

        /// <summary>Changes nothing the second time: an environment that was kept with its light has been through it.</summary>
        public static void Lower(string piece)
        {
            bool lowered = false;
            foreach (Transform sign in GameObject.Find(EnvBake.ArtRoot).transform.Find("Openings/Signs"))
            {
                if (sign.name != piece) continue;
                if (Mathf.Abs(sign.position.y - Before) < 0.01f)
                {
                    sign.position = new Vector3(sign.position.x, After, sign.position.z - Out);
                    sign.localScale = Vector3.one;
                }
                lowered |= Mathf.Abs(sign.position.y - After) < 0.01f;
            }
            if (!lowered) throw new InvalidOperationException("There is no " + piece + " over the way out of the market.");
        }
    }
}
