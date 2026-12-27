using UnityEngine;

namespace GameZombie.Sim
{
    public enum MarkKind : byte { None, Zombie, Pickup, Place }

    public struct MarkState
    {
        public MarkKind Kind;
        /// <summary>Its owner spoke or whistled around the press.</summary>
        public bool Called;
        /// <summary>The zombie, or the pickup id in Slot.</summary>
        public ushort Slot, Generation;
        public Vector3 Position;
        public float Left;
    }

    /// <summary>One mark for each survivor; a new one takes the place of the old one. Read-only.</summary>
    public interface IMarkView { ref readonly MarkState Of(int survivorId); }

    /// <summary>A match without marks.</summary>
    public sealed class NoMarks : IMarkView
    {
        public static readonly NoMarks Instance = new NoMarks();
        private readonly MarkState _none;

        private NoMarks() { }

        public ref readonly MarkState Of(int survivorId) => ref _none;
    }
}
