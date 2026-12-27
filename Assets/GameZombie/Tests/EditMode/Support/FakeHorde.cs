using System;
using System.Collections.Generic;
using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Tests
{
    /// <summary>Motionless zombies with health: enough to test weapons and shoving before the real horde exists.</summary>
    internal sealed class FakeHorde : IZombieHordeCombat, ISpecialView
    {
        private readonly MatchConfig _config;
        private readonly ZombieState[] _zombies = new ZombieState[16];
        private readonly SpecialState[] _specials = new SpecialState[16];
        public readonly int[] ShoveCount = new int[16];
        public int LastShover = -1, LureCalls, Lured;
        public bool LastDomino;
        public float LureRadius, LureSeconds;
        /// <summary>Every noise so far, as zombies would hear it.</summary>
        public readonly List<NoiseEvent> Heard = new List<NoiseEvent>();
        public NoiseBus Noise;

        public FakeHorde(MatchConfig config) => _config = config;

        public int Capacity => _zombies.Length;
        /// <summary>A match with more than 8 cannot be sent to other machines.</summary>
        public int SpecialPlaces = 16;
        int ISpecialView.Capacity => SpecialPlaces;
        public int AliveCount
        {
            get
            {
                int alive = 0;
                foreach (ZombieState zombie in _zombies) if (zombie.Mode != ZombieMode.Inactive) alive++;
                return alive;
            }
        }

        public int UndisturbedCount => 0;

        public int Add(Vector3 position)
        {
            TrySpawn(new SpawnRequest { Position = position }, out ZombieHandle handle);
            return handle.Slot;
        }

        public ref readonly ZombieState Get(int slot) => ref _zombies[slot];

        public ISpecialView Specials => this;
        ref readonly SpecialState ISpecialView.Get(int index) => ref _specials[index];
        public int IndexOf(int slot) => _specials[slot].Kind == SpecialKind.None ? -1 : slot;
        /// <summary>Only in name: it has the health of any other zombie here.</summary>
        public void MakeSpecial(int slot, SpecialKind kind) => _specials[slot] = new SpecialState { Kind = kind, Slot = (ushort)slot };

        public int Lure(int survivorId, float radius, float seconds)
        {
            LureCalls++;
            LureRadius = radius;
            LureSeconds = seconds;
            return Lured;
        }

        public bool TrySpawn(in SpawnRequest request, out ZombieHandle handle)
        {
            int slot = Array.FindIndex(_zombies, z => z.Mode == ZombieMode.Inactive);
            handle = default;
            if (slot < 0) return false;
            ref ZombieState zombie = ref _zombies[slot];
            zombie.Mode = ZombieMode.Idle;
            zombie.Position = request.Position;
            zombie.Health = _config.Zombie.zombieHealth;
            handle = new ZombieHandle((ushort)slot, zombie.Generation);
            return true;
        }

        public void Despawn(ZombieHandle handle)
        {
            _zombies[handle.Slot].Mode = ZombieMode.Inactive;
            _zombies[handle.Slot].Generation++;
            _specials[handle.Slot] = default;
        }

        public void Tick(uint tick, float dt)
        {
            for (int i = 0; i < Noise?.Count; i++) Heard.Add(Noise[i]);
        }

        public int RaycastNearest(Vector3 origin, Vector3 dir, float maxDist, out HitZone zone, out float dist) =>
            RaycastNearest(origin, dir, maxDist, null, 0, out zone, out dist);

        public int RaycastNearest(Vector3 origin, Vector3 dir, float maxDist, int[] ignoredSlots, int ignoredCount,
            out HitZone zone, out float dist)
        {
            int best = -1;
            zone = HitZone.Body;
            dist = maxDist;
            for (int i = 0; i < _zombies.Length; i++)
            {
                if (_zombies[i].Mode == ZombieMode.Inactive) continue;
                if (ignoredCount > 0 && Array.IndexOf(ignoredSlots, i, 0, ignoredCount) >= 0) continue;
                if (!HitMath.RayZombie(origin, dir, dist, _zombies[i].Position, _config.Tech.zombieBodyHeight,
                        _config.Zombie.bodyHitRadius, _config.Zombie.headHitRadius, out HitZone hitZone, out float hitDist)) continue;
                best = i;
                zone = hitZone;
                dist = hitDist;
            }
            return best;
        }

        public int QueryRadius(Vector3 center, float radius, int[] slots)
        {
            int count = 0;
            for (int i = 0; i < _zombies.Length; i++)
                if (_zombies[i].Mode != ZombieMode.Inactive && Vector3.Distance(center, _zombies[i].Position) <= radius)
                    slots[count++] = i;
            return count;
        }

        public DamageResult ApplyDamage(ZombieHandle handle, in DamageInfo info)
        {
            ref ZombieState zombie = ref _zombies[handle.Slot];
            if (zombie.Mode == ZombieMode.Inactive || zombie.Generation != handle.Generation) return DamageResult.Ignored;
            zombie.Health -= info.Amount;
            if (zombie.Health > 0) return DamageResult.Applied;
            Despawn(handle);
            return DamageResult.Killed;
        }

        public void ApplyShove(ZombieHandle handle, Vector3 direction, float knockback, float stunSeconds)
        {
            _zombies[handle.Slot].Position += direction * knockback;
            ShoveCount[handle.Slot]++;
        }

        public void ApplyShove(ZombieHandle handle, int survivorId, Vector3 direction, float knockback, float stunSeconds, bool domino)
        {
            LastShover = survivorId;
            LastDomino = domino;
            ApplyShove(handle, direction, knockback, stunSeconds);
        }
    }
}
