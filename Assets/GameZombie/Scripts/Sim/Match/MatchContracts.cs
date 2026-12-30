using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameZombie.Sim
{
    public enum MatchPhase : byte { Preparing, Advancing, Holdout, Boarding, Ended, SafeRoom }
    public enum MatchResult : byte { None, Won, Lost, StageCleared }
    public enum LossReason : byte { None, TeamDown, ZoneEmpty }

    public struct MatchState
    {
        public MatchPhase Phase; public MatchResult Result; public LossReason Reason;
        public ulong Seed; public uint Tick; public float Elapsed, PhaseTimeLeft, HoldoutSeconds; public int ZombiesKilled, EscapedCount;
    }

    [Serializable] public struct SpawnPose { public Vector3 Position; public float Yaw; }
    [Serializable] public struct ZombieSpawnPoint { public Vector3 Position; public byte Group; }
    [Serializable] public struct RouteNode { public Vector3 Position; public InteractKind Interact; public int TargetId; }
    [Serializable] public struct GateDef { public int Id; public Vector3 SwitchPosition, Center, Size; }
    public enum GateMode : byte { Closed, Opening, Open }
    public struct GateState { public int Id; public GateMode Mode; public float Progress; }

    /// <summary>A cabinet next to a gate. Once that gate is open, whoever opens it gives the whole team a turn to pick cards.</summary>
    [Serializable] public struct CabinetDef { public int Id, GateId; public Vector3 Position; }
    /// <summary>A place where a mannequin stands; <see cref="MatchLayout"/> says which of them are alive. Pose is 0 to 3.</summary>
    [Serializable] public struct MannequinSpot { public Vector3 Position; public float Yaw; public byte Pose; }

    /// <summary>
    /// The way out of a stage: a breaker, and behind the stand a safe room. A level without a room has none; as a stage of a
    /// run it then gets an improvised one around its rescue zone.
    /// </summary>
    [Serializable]
    public struct StageExit
    {
        /// <summary>Door is where the door is pulled shut, inside the room.</summary>
        public Vector3 Breaker, Door;
        /// <summary>From wall to wall, with the bottom a little under the floor.</summary>
        public Bounds Room;
        /// <summary>The door in the list of gates, -1 when there is only the room. Nobody opens it by hand.</summary>
        public int GateId;
        /// <summary>The two roads on the counter.</summary>
        public Vector3 RoadA, RoadB;

        public bool Exists => Room.size.sqrMagnitude > 0f;
    }

    /// <summary>Static level description, read-only outside the simulation and host. Gate and pickup ids equal their list index.</summary>
    public sealed class LevelData
    {
        /// <summary>How many things dropped by zombies can lie around at once.</summary>
        public const int DropSlots = 4;

        public IReadOnlyList<SpawnPose> SurvivorSpawns { get; internal set; }
        public IReadOnlyList<ZombieSpawnPoint> ZombieSpawns { get; internal set; }
        public IReadOnlyList<RouteNode> Route { get; internal set; }
        public IReadOnlyList<GateDef> Gates { get; internal set; }
        /// <summary>
        /// Every place an item can lie. A match uses as many as the rescue config says and <see cref="MatchLayout"/> picks them.
        /// Entries of kind AmmoHalf are empty places for what zombies drop.
        /// </summary>
        public IReadOnlyList<PickupState> Pickups { get; internal set; }
        /// <summary>
        /// Where guns and gear can lie. They are the last of the pickups, in the same order, and of kind Gun there;
        /// <see cref="MatchLayout.Finds"/> says what really lies in them.
        /// </summary>
        public IReadOnlyList<FindSpot> Finds { get; internal set; } = Array.Empty<FindSpot>();
        public int FirstFind => Pickups.Count - Finds.Count;
        /// <summary>How many of the placed items, the last ones, belong to a jammed road. They are not among what a match picks from.</summary>
        public int JamBoxes { get; internal set; }
        /// <summary>One point in each area that closed gates separate, in route order: gate i joins anchors i and i + 1.</summary>
        public IReadOnlyList<Vector3> RegionAnchors { get; internal set; }
        public Vector3 RadioPosition { get; internal set; }
        public Vector3 RescueZoneCenter { get; internal set; }
        public IReadOnlyList<SpawnPose> HoldoutPoints { get; internal set; }
        public IReadOnlyList<CabinetDef> Cabinets { get; internal set; } = Array.Empty<CabinetDef>();
        public IReadOnlyList<KaraokeDef> Karaoke { get; internal set; } = Array.Empty<KaraokeDef>();
        public IReadOnlyList<MannequinSpot> MannequinSpots { get; internal set; } = Array.Empty<MannequinSpot>();
        /// <summary>Sets of obstacles in the scene; a match switches on one of them.</summary>
        public int ObstacleGroups { get; internal set; }
        /// <summary>For the boss. A level without them has none.</summary>
        public IReadOnlyList<CircleDef> Circles { get; internal set; } = Array.Empty<CircleDef>();
        public Vector3 BossSpawn { get; internal set; }
        public IReadOnlyList<GuardPath> GuardPaths { get; internal set; } = Array.Empty<GuardPath>();
        public StageExit Exit { get; internal set; }

        internal LevelData Copy() => (LevelData)MemberwiseClone();
    }

    /// <summary>A place where a gun or gear can lie. OnMat: on the mat beside the start.</summary>
    [Serializable] public struct FindSpot { public Vector3 Position; public float Yaw; public bool OnMat; }

    public enum PickupKind : byte { Medkit, AmmoBox, AmmoHalf, Gun, Gear }
    [Serializable] public struct PickupState
    {
        public int Id; public PickupKind Kind; public Vector3 Position; public bool Available;
        /// <summary>Only for a gun. Whoever takes it leaves his own there, so it never goes away. A client knows what it is and roughly how full.</summary>
        [NonSerialized] public WeaponState Gun;
        /// <summary>Only for gear. Of things to throw there can be more than one.</summary>
        [NonSerialized] public GearKind Gear;
        [NonSerialized] public int Count;
    }

    /// <summary>Everything presentation and brains may see. Read-only.</summary>
    public interface IMatchView
    {
        ref readonly MatchState Match { get; }
        int SurvivorCount { get; }
        ref readonly SurvivorState Survivor(int id);
        IZombieHordeView Zombies { get; }
        int PickupCount { get; }
        ref readonly PickupState Pickup(int id);
        int GateCount { get; }
        ref readonly GateState Gate(int id);
        PacingPhase Pacing { get; }
        float TeamIntensity { get; }
        LevelData Level { get; }
        MatchConfig Config { get; }
        ICardView Cards => NoCards.Instance;
        ISpecialView Specials => NoSpecials.Instance;
        IBossView Boss => NoBoss.Instance;
        IMarkView Marks => NoMarks.Instance;
        IRunView Run => NoRun.Instance;
        IKaraokeView Karaoke => NoKaraoke.Instance;
        /// <summary>How hard it rains: 0 is dry, 1 is a downpour. It comes up at the start of a rainy stage and stays.</summary>
        float Rain => RunRules.Rain(this);
    }

    public sealed class MatchSetup
    {
        /// <summary>HumanPrimary as it is means what the rules say: a machete where guns are found, otherwise a rifle.</summary>
        public ulong Seed; public WeaponId HumanPrimary; public bool AutoPlay;
        public int HumanSurvivorId = 0; public DebugOptions Debug;
        /// <summary>Cards picked before the match, by survivor. Null, or None for one of them: that survivor picks at the start of the match.</summary>
        public StartCard[] StartCards;
        /// <summary>The match is a stage of this run. Its seed then follows from the run, and what the team carries wins over the guns and cards above.</summary>
        public RunCarry Carry;
        /// <summary>For a match on its own. A stage has it from its run.</summary>
        public bool LongWarnings;
    }

    public struct StartCard { public CardId Card; public bool RerollUsed; }

    public struct DebugOptions
    {
        public bool Invulnerable, InfiniteReserve, HoldZombieCount;
        /// <summary>For films and tests: this kind comes again and again, soon after the start, and no other. None: what the night brings.</summary>
        public SpecialKind OnlySpecial;
        /// <summary>The human begins as if this had been picked up already.</summary>
        public GearKind Gear;
    }
}
