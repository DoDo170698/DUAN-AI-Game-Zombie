using System;
using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>
    /// The loudspeakers of a room to sing in. Switch is where the hand goes and Stand the floor in front of it. Speaker is where the
    /// music comes from, and Room the floor in the middle: that is where the zombies run to.
    /// </summary>
    [Serializable] public struct KaraokeDef { public int Id; public Vector3 Switch, Stand, Speaker, Room; }

    /// <summary>It plays once. Broken is for good.</summary>
    public enum KaraokeMode : byte { Ready, Playing, Broken }

    public struct KaraokeState
    {
        public KaraokeMode Mode;
        /// <summary>Seconds until it breaks, while it plays.</summary>
        public float Left;
    }

    /// <summary>In the order of <see cref="LevelData.Karaoke"/>.</summary>
    public interface IKaraokeView
    {
        int Count { get; }
        ref readonly KaraokeState Speaker(int id);
    }

    /// <summary>A level without rooms to sing in.</summary>
    public sealed class NoKaraoke : IKaraokeView
    {
        public static readonly NoKaraoke Instance = new NoKaraoke();
        private readonly KaraokeState _none = new KaraokeState { Mode = KaraokeMode.Broken };

        private NoKaraoke() { }

        public int Count => 0;
        public ref readonly KaraokeState Speaker(int id) => ref _none;
    }
}
