using System;
using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>None: there is no boss, or not yet. The match itself is in <see cref="MatchPhase.Holdout"/> meanwhile.</summary>
    public enum BossAct : byte { None, Arriving, Roaming, WaveWindup, Shorted, Dying }
    public enum CircleMode : byte { Ready, Powered, Cooling, Burnt }

    public struct BossState
    {
        public BossAct Act;
        /// <summary>1 to 3, one for each speaker.</summary>
        public byte Stage;
        /// <summary>The zombie that is its body.</summary>
        public ushort Slot;
        public int SpeakerHealth;
        /// <summary>Seconds.</summary>
        public float ActLeft, ChorusLeft;
        /// <summary>Whom it follows, -1 for nobody.</summary>
        public int LouderId;
        /// <summary>The circle the team is pointed to, -1 for none.</summary>
        public int HintCircle;
        /// <summary>Middle of the fan while it winds up.</summary>
        public Vector3 WaveDirection;
    }

    public struct CircleState { public CircleMode Mode; public float Left; }

    /// <summary>A ring of stage lights and the switch that gives it power.</summary>
    [Serializable] public struct CircleDef { public int Id; public Vector3 SwitchPosition, Center; }
    /// <summary>Where a guard walks up and down.</summary>
    [Serializable] public struct GuardPath { public Vector3 A, B, C; }

    /// <summary>The boss of the last stand. Read-only.</summary>
    public interface IBossView
    {
        ref readonly BossState State { get; }
        int CircleCount { get; }
        ref readonly CircleState Circle(int id);
    }

    /// <summary>A match without a boss.</summary>
    public sealed class NoBoss : IBossView
    {
        public static readonly NoBoss Instance = new NoBoss();
        private readonly BossState _state = new BossState { LouderId = -1, HintCircle = -1 };
        private readonly CircleState _circle;

        private NoBoss() { }

        public ref readonly BossState State => ref _state;
        public int CircleCount => 0;
        public ref readonly CircleState Circle(int id) => ref _circle;
    }
}
