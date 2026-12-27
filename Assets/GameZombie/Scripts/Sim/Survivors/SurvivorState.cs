using System;
using UnityEngine;

namespace GameZombie.Sim
{
    public enum LifeState : byte { Healthy, Downed, Dead }
    /// <summary>Sent as a number: new ones go to the end. Smg and Machete are never chosen in the menu, only found.</summary>
    public enum WeaponId : byte { Pistol, Rifle, Shotgun, Smg, Machete }
    public enum HoldAction : byte { None, Revive, HealSelf, HealOther, OpenGate, CallRescue, ThrowSwitch, HoldBreaker, CloseSafeDoor }
    public enum SurvivorOutcome : byte { None, Escaped, LeftBehind, Dead }

    [Serializable]
    public struct WeaponState
    {
        public WeaponId Id; public int Magazine;
        /// <summary>-1 means unlimited.</summary>
        public int Reserve;
        public float Cooldown;
    }

    [Serializable]
    public struct SurvivorStats
    {
        public int Kills;
        /// <summary>Kills made with a head hit.</summary>
        public int Headshots;
        public int TimesDowned, RevivesDone;
        /// <summary>Trigger pulls, and trigger pulls that hit at least one zombie.</summary>
        public int ShotsFired, ShotsHit;
        public SurvivorOutcome Outcome;
        // For the titles on the results screen.
        /// <summary>Zombies that came because of this survivor's voice, whistle or card.</summary>
        public int ZombiesLured;
        /// <summary>Radii of all noises added up, in metres.</summary>
        public int NoiseMade;
        public int KillsWhileDowned, HelmetsKnocked;
        /// <summary>Ticks spent keeping an eye on a mannequin.</summary>
        public int WatchTicks;
        public int SpeakersBroken;
        /// <summary>When this survivor last stepped into the rescue zone; zero for never.</summary>
        public int LastZoneEntryTick;
    }

    public struct SurvivorState
    {
        public int Id; public bool IsHuman; public LifeState Life;
        public Vector3 Position, PrevPosition, Velocity; public float Yaw, Pitch;
        public bool Grounded, Crouching, Aiming; public int Health;
        public WeaponState Primary, Pistol; public WeaponSlot Active;
        /// <summary>ReloadLeft is in seconds of a plain reload; with a card they pass faster.</summary>
        public bool Reloading; public float ReloadLeft, EquipLeft, ShoveCooldown; public int Medkits;
        /// <summary>RecoilPitch is zero or negative (muzzle climbs); it adds to Pitch, RecoilYaw adds to Yaw.</summary>
        public float AdsProgress, SpreadDeg, RecoilPitch, RecoilYaw;
        public HoldAction Action; public int ActionTargetId; public float ActionProgress;
        public float BleedoutLeft, InvulnerableLeft;
        /// <summary>-1 when nobody is reviving this survivor.</summary>
        public int ReviverId;
        public SurvivorStats Stats;
        /// <summary>Thrown by the boss: a speed on top of walking, and for how long.</summary>
        public Vector3 Push; public float PushLeft;
    }
}
