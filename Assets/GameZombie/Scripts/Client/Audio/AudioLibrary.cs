using System;
using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>Volume groups (08-audio-plan.md section 3). There is no AudioMixer because one cannot be created by script.</summary>
    /// <summary>Voices are grunts and breath, Speech is lines with words. Serialized by number: add new ones at the end.</summary>
    public enum AudioBus : byte { Guns, Impacts, Zombies, Voices, Foley, World, Ambience, Music, UI, Speech }

    /// <summary>Which limit a sound counts against (section 4).</summary>
    public enum VoiceGroup : byte { OwnGuns, OtherGuns, Impacts, ZombieVoice, ZombieFoley, Crowd, Survivors, World, Ambience, Free }

    /// <summary>Serialized by number: add new ones at the end.</summary>
    public enum AudioCue : byte
    {
        None,
        PistolFire, RifleFire, ShotgunFire, PistolFireFar, RifleFireFar, ShotgunFireFar, ShotgunPump, Casing, DryFire,
        PistolReload, RifleReload, ShotgunReloadStart, ShotgunShell, WeaponSwitch, Shove, ShoveHit,
        ImpactConcrete, ImpactMetal, ImpactFlesh, ImpactHead, HitBody, HitHead, HitKill,
        ZombieIdle, ZombieAlert, ZombieAttack, ZombiePain, ZombieDeath, ZombieFall, ZombieStep, CrowdNear, CrowdFar, HordeHowl,
        Footstep, Land, Hurt, BreathHurt, Heartbeat, Downed, DownedDrone, Death, ReviveLoop, Revived, HealLoop, Healed,
        PickupMedkit, PickupAmmo,
        GateSwitch, GateStart, GateMove, GateStop, RadioStatic, RadioKey, RadioCall, Siren, BusArrive, BusIdle, BusHorn, BusDoor, BusDepart,
        AlleyNight, MarketNight, InteriorDark, StationNight, AirCon, NeonBuzz, Thunder, MetalCreak,
        MusicExplore, MusicTension, MusicHordeDrums, MusicHordeStrings, MusicHoldout, MusicMenu, MusicVictory, MusicDefeat,
        StingerHorde, StingerRescue,
        UiHover, UiClick, UiBack, UiToggle, UiStart, UiVolumeTest, UiReject, UiNotice, UiDanger, UiObjective, UiTick,
        HelmetBreath, HelmetHit, HelmetDrop, KeoKeoMusic, KeoKeoScreech, KeoKeoSpeakerDie, MannequinStep, MannequinCrack, MannequinWindup,
        Whistle, CardLocker, CardDeal, CardPick, CardTeam,
        ShowmanStep, ShowmanWaveWindup, ShowmanWave, ShowmanShort, ShowmanSpeakerBreak, ShowmanDeath, GuardStep, GuardWhistle, GuardWhistleCut,
        CircleOn, CircleOff, CircleBurn, LidRing, UiMark, MusicBossFloor, MusicBossBrass, MusicBossTune,
        FootstepTile, FootstepMetal, FootstepWater, ZombieStepTile, ZombieStepMetal, ZombieStepWater,
        BoardingNight, FoodStreetNight, Fan, DogFar, MotorbikeFar, Gecko, BrokenSpeaker, Drip, Shutter,
        RainOpen, RainTin, RainTarp, RainInside, RainEave, RainGutter, FootstepWet, ZombieStepWet,
        SmgFire, SmgFireFar, SmgReload, MacheteSwing, MacheteHit,
        CableHum, CableCharge, CableFizzle, CableShock, CableJump, CableShocked, CableDying, CableBurst,
        PorterStep, PorterWindup, PorterSweep, PorterHit, BasketHit, BasketBreak,
        AlarmGong, LureMusic,
        CarbineFire, CarbineFireFar, CarbineReload, SniperFire, SniperFireFar, SniperBolt, SniperReload, LmgFire, LmgFireFar, LmgReload, SawedFire, SawedFireFar,
        LauncherFire, LauncherFireFar, LauncherReload, CrossbowFire, CrossbowReload, RevolverFire, RevolverFireFar, RevolverReload, AxeSwing, AxeHit,
        SilencedFire, RoundBlast, RoundFire, ArrowHit, ZombieIgnite,
        GrenadeThrow, MolotovThrow, FirecrackerThrow, GrenadeLand, MolotovBreak, MolotovFire, FirecrackerLoop, FirecrackerEnd, Explosion, ExplosionFar,
        PickupRounds, PickupGrenade, PickupBottle, PickupFirecracker, PickupVest, PickupDrink, PickupSilencer,
        BlackoutNight, TransformerFar, GeneratorHum, KaraokeMusic
    }

    [Serializable]
    public sealed class AudioCueDef
    {
        public AudioCue Cue;
        public AudioClip[] Clips;
        public AudioBus Bus;
        public VoiceGroup Group;
        /// <summary>Metres; the volume is zero at MaxDistance.</summary>
        public float MinDistance, MaxDistance;
        public float Volume;
        /// <summary>0 is the most important, as in AudioSource.priority.</summary>
        public int Priority;
        public bool Loop;
        /// <summary>Random pitch, as a share up and down.</summary>
        public float PitchSpread;
        /// <summary>Degrees over which a 3D sound is spread.</summary>
        public float Spread;
    }

    /// <summary>Every sound of the game with its level and reach. Built by AudioBuilder; see section 2 of the audio plan.</summary>
    public sealed class AudioLibrary : ScriptableObject
    {
        [SerializeField] private AudioCueDef[] _cues = new AudioCueDef[0];

        private AudioCueDef[] _byCue;

        public AudioCueDef Get(AudioCue cue)
        {
            if (_byCue == null)
            {
                _byCue = new AudioCueDef[Enum.GetValues(typeof(AudioCue)).Length];
                foreach (AudioCueDef def in _cues) _byCue[(int)def.Cue] = def;
            }
            return _byCue[(int)cue] ?? throw new InvalidOperationException("No sound for " + cue + ". Run AudioBuilder.Build.");
        }

#if UNITY_EDITOR
        internal void SetCues(AudioCueDef[] cues)
        {
            _cues = cues;
            _byCue = null;
        }
#endif

        private void OnDisable() => _byCue = null;
    }
}
