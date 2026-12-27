using System;
using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>What the last stand needs beside bodies. Written by ZombieSpecialBuilder into SpecialZombies.asset.</summary>
    [Serializable]
    public sealed class BossArt
    {
        public const int CartLods = 3;

        [Tooltip("The cart with none, one, two and three broken speakers; three levels each. Bones as in BossLayout.")]
        public Mesh[] Cart = Array.Empty<Mesh>();
        public Material CartMaterial;
        [Tooltip("A shell of light, one metre high and one metre in radius at its foot.")]
        public Mesh Beam;
        public Material BeamMaterial, Fan, Circle, Cable;
    }
}
