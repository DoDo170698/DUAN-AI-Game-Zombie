using System;
using UnityEngine;

namespace GameZombie.Sim
{
    public readonly struct ZombieHandle
    {
        public readonly ushort Slot, Generation;
        public ZombieHandle(ushort slot, ushort generation) { Slot = slot; Generation = generation; }
    }

    public enum ZombieMode : byte { Inactive, Idle, Wander, Investigate, Chase, WaitTurn, Attack, Stagger }

    public struct ZombieState
    {
        public ushort Generation; public ZombieMode Mode; public byte Variant;
        public Vector3 Position, PrevPosition; public float Yaw, Speed;
        public int Health;
        /// <summary>-1 when there is no target.</summary>
        public int TargetSurvivorId;
        public Vector3 LastKnownPosition; public float ModeTime;
    }

    public interface IZombieHordeView
    {
        int Capacity { get; }
        int AliveCount { get; }
        ref readonly ZombieState Get(int slot);
    }

    internal interface IZombieHorde : IZombieHordeView
    {
        /// <summary>False when the cap is reached.</summary>
        bool TrySpawn(in SpawnRequest request, out ZombieHandle handle);
        void Despawn(ZombieHandle handle);
        void Tick(uint tick, float dt);
        /// <summary>Initial wanderers nobody has disturbed yet; only hardMaxAlive counts them.</summary>
        int UndisturbedCount { get; }
        /// <summary>Returns the slot, or -1 on a miss.</summary>
        int RaycastNearest(Vector3 origin, Vector3 dir, float maxDist, out HitZone zone, out float dist);
        int QueryRadius(Vector3 center, float radius, int[] slots);
    }

    /// <summary>
    /// What weapons and shoving need. A stale generation is ignored; hit and kill events come from the damage service.
    /// </summary>
    internal interface IZombieHordeCombat : IZombieHorde, IHordeEffects
    {
        /// <summary>Which of the zombies are special. A horde that knows none has none.</summary>
        ISpecialView Specials => NoSpecials.Instance;
        int RaycastNearest(Vector3 origin, Vector3 dir, float maxDist, int[] ignoredSlots, int ignoredCount,
            out HitZone zone, out float dist);
        /// <summary>The same against the zombies as they stood some steps ago. A horde without a memory uses the present.</summary>
        int RaycastPast(int ticksBack, Vector3 origin, Vector3 dir, float maxDist, int[] ignoredSlots, int ignoredCount,
            out HitZone zone, out float dist) =>
            RaycastNearest(origin, dir, maxDist, ignoredSlots, ignoredCount, out zone, out dist);
        /// <summary>Called only by the damage service, which raises the events and counts the kill.</summary>
        DamageResult ApplyDamage(ZombieHandle zombie, in DamageInfo info);
        void ApplyShove(ZombieHandle zombie, Vector3 direction, float knockback, float stunSeconds);
        /// <summary>The same by a survivor. With domino the pushed zombie also staggers every other one it bumps into, once each.</summary>
        void ApplyShove(ZombieHandle zombie, int survivorId, Vector3 direction, float knockback, float stunSeconds, bool domino) =>
            ApplyShove(zombie, direction, knockback, stunSeconds);
        /// <summary>While held, mannequins that pass for real ones stay so, unless they are shot or pushed.</summary>
        void HoldMannequins(bool hold) { }
    }

    /// <summary>A horde with no zombies. For tests that only need the rest of the match.</summary>
    internal sealed class EmptyHorde : IZombieHordeCombat
    {
        public int Capacity => 0;
        public int AliveCount => 0;
        public int UndisturbedCount => 0;
        public ref readonly ZombieState Get(int slot) => throw new ArgumentOutOfRangeException(nameof(slot));
        public bool TrySpawn(in SpawnRequest request, out ZombieHandle handle) { handle = default; return false; }
        public void Despawn(ZombieHandle handle) { }
        public void Tick(uint tick, float dt) { }
        public int QueryRadius(Vector3 center, float radius, int[] slots) => 0;
        public DamageResult ApplyDamage(ZombieHandle zombie, in DamageInfo info) => DamageResult.Ignored;
        public void ApplyShove(ZombieHandle zombie, Vector3 direction, float knockback, float stunSeconds) { }

        public int RaycastNearest(Vector3 origin, Vector3 dir, float maxDist, out HitZone zone, out float dist)
        {
            zone = HitZone.Body;
            dist = maxDist;
            return -1;
        }

        public int RaycastNearest(Vector3 origin, Vector3 dir, float maxDist, int[] ignoredSlots, int ignoredCount,
            out HitZone zone, out float dist) => RaycastNearest(origin, dir, maxDist, out zone, out dist);
    }
}
