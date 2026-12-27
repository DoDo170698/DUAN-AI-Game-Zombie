using System.Collections.Generic;
using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>SourceSurvivorId must be -1 when no survivor stands at the source; zombies use it to look up the region.</summary>
    public struct NoiseEvent { public Vector3 Position; public float Radius; public NoiseKind Kind; public int SourceSurvivorId; }
    public enum NoiseKind : byte { Gunshot, Footstep, Gate, Rescue, Voice, Other }
    internal interface INoiseBus { void Emit(in NoiseEvent noise); }

    /// <summary>Noises of the current tick. Zombies read them, then the simulation clears them.</summary>
    internal sealed class NoiseBus : INoiseBus
    {
        private readonly List<NoiseEvent> _noises = new List<NoiseEvent>(64);

        /// <summary>For everything a survivor does.</summary>
        public float TeamScale { get; set; } = 1f;
        /// <summary>For every noise there is.</summary>
        public float RainScale { get; set; } = 1f;
        public int Count => _noises.Count;
        public NoiseEvent this[int index] => _noises[index];
        public void Emit(in NoiseEvent noise)
        {
            NoiseEvent heard = noise;
            if (noise.SourceSurvivorId >= 0) heard.Radius *= TeamScale;
            heard.Radius *= RainScale;
            _noises.Add(heard);
        }

        public void Clear() => _noises.Clear();
    }
}
