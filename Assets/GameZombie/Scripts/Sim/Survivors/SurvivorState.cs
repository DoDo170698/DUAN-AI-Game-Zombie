using System;
using UnityEngine;

namespace GameZombie.Sim
{
    public enum LifeState : byte { Healthy, Downed, Dead }
    /// <summary>Sent as a number: new ones go to the end.</summary>
    public enum WeaponId : byte { Pistol, Rifle, Shotgun, Smg, Machete, Carbine, Sniper, Lmg, Sawed, Launcher, Crossbow, Axe, Revolver }

    public static class WeaponIds
    {
        public const WeaponId Last = WeaponId.Revolver;
        public const int Count = (int)Last + 1;

        /// <summary>Carried beside a big gun, and all that is left to somebody on the ground.</summary>
        public static bool IsSidearm(this WeaponId id) => id == WeaponId.Pistol || id == WeaponId.Revolver;

        /// <summary>The one of the first five that it handles like. For whatever does not tell all of them apart.</summary>
        public static WeaponId Like(this WeaponId id)
        {
            switch (id)
            {
                case WeaponId.Carbine:
                case WeaponId.Sniper:
                case WeaponId.Lmg:
                case WeaponId.Crossbow: return WeaponId.Rifle;
                case WeaponId.Sawed:
                case WeaponId.Launcher: return WeaponId.Shotgun;
                case WeaponId.Axe: return WeaponId.Machete;
                case WeaponId.Revolver: return WeaponId.Pistol;
                default: return id;
            }
        }
    }

    public enum HoldAction : byte { None, Revive, HealSelf, HealOther, OpenGate, CallRescue, ThrowSwitch, HoldBreaker, CloseSafeDoor }
    public enum SurvivorOutcome : byte { None, Escaped, LeftBehind, Dead }

    [Serializable]
    public struct WeaponState
    {
        public WeaponId Id; public int Magazine;
        /// <summary>-1 means unlimited.</summary>
        public int Reserve;
        public float Cooldown;
        /// <summary>From a tin: the next shots are of this kind, as many as are left. They stay with the gun.</summary>
        public RoundKind Rounds; public int RoundsLeft;
        public bool Silenced;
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
        /// <summary>Primary is whatever is on the shoulder, a blade too. Pistol is the sidearm.</summary>
        public WeaponState Primary, Pistol; public WeaponSlot Active;
        public readonly WeaponState Held => Active == WeaponSlot.Pistol ? Pistol : Primary;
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
        /// <summary>What the hand throws, and how many of them are left. None with zero.</summary>
        public GearKind Throwable; public int Throwables;
        /// <summary>What is left of the vest.</summary>
        public int Armor;
        /// <summary>Seconds of a quicker step, from a drink.</summary>
        public float BoostLeft;
    }
}
