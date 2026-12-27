using UnityEngine;

namespace GameZombie.Sim
{
    public enum SpecialKind : byte { None, Helmet, Speaker, Mannequin, Guard, Showman, Cable, Porter }
    /// <summary>
    /// Dormant: stands among the real mannequins. Broken: lost its helmet, its speaker or both baskets. Patrol and Alerted: the guard.
    /// Dying: the cable has no health left and will discharge once more; it is neither a target nor in the way of a bullet.
    /// </summary>
    public enum SpecialPhase : byte { Dormant, Active, Windup, Cracked, Broken, Patrol, Alerted, Dying }

    /// <summary>What a special zombie has beyond the <see cref="ZombieState"/> of its slot.</summary>
    public struct SpecialState
    {
        public SpecialKind Kind; public SpecialPhase Phase; public ushort Slot, Generation; public int PartHealth;
        /// <summary>The basket behind the porter; PartHealth is the one in front. Zero for every other kind.</summary>
        public int OtherPartHealth;
        public float PhaseLeft;
        /// <summary>One bit per survivor who keeps an eye on it.</summary>
        public byte Watchers;
        public bool Revealed, Countered;
    }

    /// <summary>The special zombies of a match. Read-only.</summary>
    public interface ISpecialView
    {
        int Capacity { get; }
        /// <summary>Kind is None for an unused place.</summary>
        ref readonly SpecialState Get(int index);
        /// <summary>-1 for an ordinary zombie.</summary>
        int IndexOf(int slot);
    }

    /// <summary>A match without special zombies.</summary>
    public sealed class NoSpecials : ISpecialView
    {
        public static readonly NoSpecials Instance = new NoSpecials();
        private readonly SpecialState _none;

        private NoSpecials() { }

        public int Capacity => 0;
        public ref readonly SpecialState Get(int index) => ref _none;
        public int IndexOf(int slot) => -1;
    }

    /// <summary>What a card or a broken speaker does to many zombies at once. Both return how many it reached.</summary>
    internal interface IHordeEffects
    {
        /// <summary>Ordinary zombies around a survivor drop what they are doing and chase that survivor. Specials do not listen.</summary>
        int Lure(int survivorId, float radius, float seconds) => 0;
        /// <summary>D6: ordinary zombies around a place go there and care for nobody, except those that have somebody within reach of their senses.</summary>
        /// <param name="blindRange">Nearer than this a survivor is noticed all the same.</param>
        int LureTo(Vector3 place, float radius, float blindRange, float seconds) => 0;
        int StunAround(Vector3 center, float radius, float seconds) => 0;
        /// <summary>C16: this one walks more slowly for so long.</summary>
        void Dazzle(int slot, float seconds) { }
        /// <summary>How many zombies the guards have whistled for since the last time somebody asked.</summary>
        int TakeCalled() => 0;
    }

    /// <summary>One class per kind; what it remembers is in <see cref="SpecialState"/>.</summary>
    internal interface ISpecialAbility
    {
        /// <summary>Changes the phase and sets speed, goal and attack.</summary>
        void Tick(int index, float dt);
        /// <summary>Tests the part it carries.</summary>
        bool Raycast(int index, Vector3 origin, Vector3 dir, float maxDist, out float dist);
        /// <summary>The health it really loses; zero is possible.</summary>
        int FilterDamage(int index, in DamageInfo info);
        void OnShoved(int index, int byId, Vector3 dir);
    }
}
