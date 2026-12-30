using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>State of one match, shared by its systems. Only the simulation and the host can reach it.</summary>
    internal sealed class SimContext
    {
        public MatchConfig Config;
        public LevelData Level;
        public DebugOptions Debug;
        public IWorldQuery World;
        public INavQuery Nav;
        public IGateWorld GateWorld;
        public ISurvivorMotor[] Motors;
        /// <summary>The same match as presentation sees it. Rules that ask questions about it, like <see cref="CardRules"/>, take this.</summary>
        public IMatchView View;
        /// <summary>Which items, obstacles and mannequins this match uses.</summary>
        public MatchLayout Layout;
        /// <summary>Null for a match that belongs to no run.</summary>
        public StageRules Stage;
        /// <summary>Null where a client predicts its own body.</summary>
        public CardSystem Cards;
        /// <summary>Null where <see cref="Cards"/> is.</summary>
        public TeamCards TeamCards;
        /// <summary>Null when the last stand has none.</summary>
        public BossSystem Boss;
        /// <summary>Null where <see cref="Cards"/> is.</summary>
        public BlastSystem Blasts;
        /// <summary>Null where <see cref="Cards"/> is.</summary>
        public KaraokeSystem Karaoke;

        public MatchState Match;
        /// <summary>Set once, when the stand begins: so many waves of it are zombies the team ran past, and so many of its first wave are there.</summary>
        public int LeftBehind, Early;
        public SurvivorState[] Survivors;
        public SurvivorRuntime[] Runtime;
        public PickupState[] Pickups;
        public GateState[] Gates;
        public IZombieHordeCombat Horde;
        public readonly NoiseBus Noise = new NoiseBus();
        public readonly EventBuffer Events = new EventBuffer();

        public WeaponConfig Weapon(WeaponId id) => Config.Weapons[(int)id];
        public Vector3 Eye(int survivorId) => SurvivorGeometry.EyePosition(Survivors[survivorId], Config.Survivor);
        public bool IsSurvivor(int id) => id >= 0 && id < Survivors.Length;

        public void Reject(int survivorId, RejectReason reason, InteractKind kind = InteractKind.None, int targetId = 0)
        {
            Events.Emit(new GameplayEvent
            {
                Type = GameplayEventType.CommandRejected, ActorId = survivorId, TargetId = targetId,
                Position = Survivors[survivorId].Position, Param = (byte)reason, Param2 = (byte)kind
            });
        }
    }

    /// <summary>Per-survivor data that presentation does not need.</summary>
    internal sealed class SurvivorRuntime
    {
        public ISurvivorBrain Brain;
        public SurvivorCommand Command;
        public CommandButtons PreviousButtons;
        public WeaponSlot PreviousSelect;
        public float FireBufferLeft, Bloom, FootstepLeft;
        public bool Sprinting, DryFireLatched;
        /// <summary>The hand with something to throw is up; it was taken down again, until the next press.</summary>
        public bool HandRaised, HandDropped;
        /// <summary>Half a second, in steps.</summary>
        public const int OldestPicture = 30;
        /// <summary>How old the picture was that the player aimed at.</summary>
        public int TicksBack;
        /// <summary>The same without the limit for shots, for what the player looks at.</summary>
        public int PictureAge;
        /// <summary>Degrees by which the view turns in one step, the most of the last moments.</summary>
        public float TurnPerTick;
        public PressLatch InteractPress, MedkitPress, WhistlePress;
        public CardAction PreviousCard;
        public byte PreviousCardOffer;
        /// <summary>Raised a shout or a whistle in this step.</summary>
        public bool Shouted;
        /// <summary>Of the reload that is going on: how much faster it is, whose magazine it uses and what that one has paid.</summary>
        public float ReloadScale = 1f;
        /// <summary>D8: this reload takes nothing from the reserve.</summary>
        public bool ReloadFree;
        public int ReloadDonor = -1, ReloadPaid;
        public bool InRescueZone;
        public WeaponSlot SlotBeforeDown;
        /// <summary>The director reads and clears it.</summary>
        public int DamageSinceDirectorUpdate;
        public SimRandom WeaponRandom;
        /// <summary>Loudest since the last voice noise, and the time until the next one.</summary>
        public VoiceLoudness VoicePeak;
        public float VoiceLeft;
        /// <summary>What was chosen on the wheel one step ago, and the time until the next one is heard.</summary>
        public QuickWord PreviousWord;
        public float WordRest;

        public bool Held(CommandButtons button) => (Command.Buttons & button) != 0;
        public bool Pressed(CommandButtons button) => Held(button) && (PreviousButtons & button) == 0;

        /// <summary>A new brain starts with no memory of what the old one was holding.</summary>
        public void ClearPresses()
        {
            PreviousButtons = CommandButtons.None;
            PreviousSelect = WeaponSlot.None;
            FireBufferLeft = 0f;
            DryFireLatched = false;
            HandRaised = HandDropped = false;
            VoicePeak = VoiceLoudness.Silent;
            InteractPress = default;
            MedkitPress = default;
            WhistlePress = default;
            PreviousCard = CardAction.None;
            PreviousCardOffer = 0;
            PreviousWord = QuickWord.None;
        }
    }

    /// <summary>One press may be rejected once and, after it did its job, does nothing until released.</summary>
    internal struct PressLatch { public bool Rejected, Consumed; }
}
