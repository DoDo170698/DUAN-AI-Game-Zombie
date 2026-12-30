using UnityEngine;

namespace GameZombie.Editor
{
    /// <summary>What the bags on the survivors' backs mean for the rest of the body. The meshes come from tools/blender/survivor_gear.py.</summary>
    internal static class SurvivorGear
    {
        /// <summary>Where the gun that is not in the hands hangs, from the chest joint: flat against the bag instead of inside it.</summary>
        public static Vector3 Stow(string person)
        {
            switch (person)
            {
                case "Worker": return new Vector3(0.07f, 0.02f, -0.245f);
                case "Nurse": return new Vector3(0.08f, -0.03f, -0.32f);
                case "Doctor": return new Vector3(0.07f, 0.02f, -0.195f);
                case "Guard": return new Vector3(0.08f, -0.04f, -0.36f);
                case "Vendor": return new Vector3(0.08f, -0.04f, -0.34f);
                case "Mechanic": return new Vector3(0.08f, -0.03f, -0.37f);
                default: return new Vector3(0.07f, 0.02f, -0.125f);
            }
        }
    }
}
