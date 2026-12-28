using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>Shock: the current of the cable. Sweep: the pole of the porter.</summary>
    public enum DamageSource : byte { Survivor, Zombie, Debug, BossWave, Shock, Sweep }
    /// <summary>Part is something a special zombie carries, not the zombie itself.</summary>
    public enum HitZone : byte { Body, Head, Part }

    public struct DamageInfo
    {
        public DamageSource Source; public int SourceId; public WeaponId Weapon;
        public HitZone Zone; public int Amount; public Vector3 Point, Direction;
        /// <summary>Goes through a helmet.</summary>
        public bool Pierces;
        /// <summary>Fire that eats on: nobody is told of it before it kills.</summary>
        public bool Burns;
    }

    public enum DamageResult : byte { Ignored, Applied, Downed, Killed }

    /// <summary>The only path that reduces health.</summary>
    internal interface IDamageService
    {
        DamageResult DamageSurvivor(int survivorId, in DamageInfo info);
        DamageResult DamageZombie(ZombieHandle zombie, in DamageInfo info);
    }
}
