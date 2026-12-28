using System.Collections.Generic;
using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>Explosions, burning petrol and burning zombies, on the account of whoever threw or shot. Survivors come to no harm by them.</summary>
    internal sealed class BlastSystem
    {
        private const float BurnEvery = 0.5f, FireEvery = 0.25f, SparkHeight = 0.4f;
        /// <summary>A zombie in the fire is told of again when this share of its last time is left, so its flames never go out too soon.</summary>
        private const float ToldAgain = 0.4f;

        private struct Fire { public Vector3 Place; public float Left, Next; public int Owner; }
        private struct Shell { public Vector3 Place; public float Left; public int Owner; public WeaponConfig Gun; }
        private struct Burn { public ushort Generation; public float Left, Next, Told; public int Owner; }

        private readonly SimContext _ctx;
        private readonly GearConfig _gear;
        private readonly IDamageService _damage;
        private readonly List<Fire> _fires = new List<Fire>(8);
        private readonly List<Shell> _shells = new List<Shell>(8);
        private readonly Burn[] _burns;
        private readonly int[] _slots;

        public BlastSystem(SimContext ctx, IDamageService damage)
        {
            _ctx = ctx;
            _gear = ctx.Config.Gear;
            _damage = damage;
            _burns = new Burn[ctx.Horde.Capacity];
            _slots = new int[Mathf.Max(1, ctx.Horde.Capacity)];
        }

        /// <summary>After the shots and throws, before the zombies move.</summary>
        public void Tick(float dt)
        {
            for (int i = _shells.Count - 1; i >= 0; i--)
            {
                Shell shell = _shells[i];
                shell.Left -= dt;
                _shells[i] = shell;
                if (shell.Left > SimTime.Epsilon) continue;
                _shells.RemoveAt(i);
                if (Explode(shell.Place, shell.Gun.blastRadius, shell.Gun.blastDamage, shell.Owner, GearKind.None)) _ctx.Survivors[shell.Owner].Stats.ShotsHit++;
            }
            for (int i = _fires.Count - 1; i >= 0; i--)
            {
                Fire fire = _fires[i];
                fire.Left -= dt;
                fire.Next -= dt;
                if (fire.Next <= SimTime.Epsilon)
                {
                    fire.Next += FireEvery;
                    int near = _ctx.Horde.QueryRadius(fire.Place, _gear.fireRadius, _slots);
                    for (int n = 0; n < near; n++) Ignite(_slots[n], fire.Owner, _gear.burnSeconds);
                }
                _fires[i] = fire;
                if (fire.Left <= SimTime.Epsilon) _fires.RemoveAt(i);
            }
            for (int slot = 0; slot < _burns.Length; slot++) if (_burns[slot].Left > 0f) KeepBurning(slot, ref _burns[slot], dt);
        }

        /// <summary>A shell that has left the barrel and bursts there, whatever happens on the way.</summary>
        public void Launch(Vector3 place, float distance, int owner, WeaponConfig gun) =>
            _shells.Add(new Shell { Place = place, Left = distance / _gear.shellSpeed, Owner = owner, Gun = gun });

        public void SetFire(Vector3 place, int owner) => _fires.Add(new Fire { Place = place, Left = _gear.fireSeconds, Owner = owner });

        /// <summary>Of a round with a charge: small, and told by the impact of the bullet.</summary>
        public void Pop(Vector3 center, int owner) => Hurt(center, _gear.blastRoundRadius, _gear.blastRoundDamage, owner, 0f);

        /// <returns>Whether it hit anybody.</returns>
        public bool Explode(Vector3 center, float radius, int damage, int owner, GearKind thrown)
        {
            int hit = Hurt(center, radius, damage, owner, _gear.blastKnockback);
            _ctx.Noise.Emit(new NoiseEvent { Position = center, Radius = _gear.blastNoiseRadius, Kind = NoiseKind.Gunshot, SourceSurvivorId = owner });
            _ctx.Events.Emit(new GameplayEvent
            {
                Type = GameplayEventType.Exploded, ActorId = owner, TargetId = -1, Position = center, Value = radius, Amount = hit, Param = (byte)thrown
            });
            return hit > 0;
        }

        private int Hurt(Vector3 center, float radius, int damage, int owner, float knockback)
        {
            Vector3 spark = center + Vector3.up * SparkHeight;
            int near = _ctx.Horde.QueryRadius(center, radius, _slots), hit = 0;
            for (int n = 0; n < near; n++)
            {
                int slot = _slots[n];
                ZombieState zombie = _ctx.Horde.Get(slot);
                Vector3 chest = zombie.Position + Vector3.up * ReachQuery.ChestHeight;
                if (!_ctx.World.HasLineOfSight(spark, chest)) continue;
                hit++;
                Vector3 away = ReachQuery.Away(center, zombie.Position, Vector3.forward);
                float share = Mathf.Lerp(1f, _gear.blastEdgeShare, Vector3.Distance(center, zombie.Position) / radius) * (IsBoss(slot) ? _gear.blastBossShare : 1f);
                var handle = new ZombieHandle((ushort)slot, zombie.Generation);
                DamageResult result = _damage.DamageZombie(handle, new DamageInfo
                {
                    Source = DamageSource.Survivor, SourceId = owner, Weapon = WeaponId.Launcher, Zone = HitZone.Body, Amount = Mathf.Max(1, Mathf.RoundToInt(damage * share)),
                    Point = chest, Direction = (away + Vector3.up * 0.5f).normalized
                });
                if (result != DamageResult.Killed && knockback > 0f) _ctx.Horde.ApplyShove(handle, away, knockback, _gear.blastStunSeconds);
            }
            return hit;
        }

        public void Ignite(int slot, int owner, float seconds)
        {
            ZombieState zombie = _ctx.Horde.Get(slot);
            if (zombie.Mode == ZombieMode.Inactive) return;
            ref Burn burn = ref _burns[slot];
            bool burns = burn.Left > 0f && burn.Generation == zombie.Generation;
            if (!burns) burn = new Burn { Generation = zombie.Generation, Next = BurnEvery };
            burn.Owner = owner;
            burn.Left = Mathf.Max(burn.Left, seconds);
            if (burns && burn.Told > seconds * ToldAgain) return;
            burn.Told = seconds;
            _ctx.Events.Emit(new GameplayEvent
            {
                Type = GameplayEventType.ZombieBurning, ActorId = owner, TargetId = slot, Position = zombie.Position, Value = seconds
            });
        }

        private void KeepBurning(int slot, ref Burn burn, float dt)
        {
            ZombieState zombie = _ctx.Horde.Get(slot);
            if (zombie.Mode == ZombieMode.Inactive || zombie.Generation != burn.Generation)
            {
                burn.Left = 0f;
                return;
            }
            burn.Left -= dt;
            burn.Told -= dt;
            burn.Next -= dt;
            if (burn.Next > SimTime.Epsilon) return;
            burn.Next += BurnEvery;
            float amount = _gear.burnDamagePerSecond * BurnEvery * (IsBoss(slot) ? _gear.blastBossShare : 1f);
            _damage.DamageZombie(new ZombieHandle((ushort)slot, zombie.Generation), new DamageInfo
            {
                Source = DamageSource.Survivor, SourceId = burn.Owner, Weapon = WeaponId.Pistol, Zone = HitZone.Body, Amount = Mathf.RoundToInt(amount), Burns = true,
                Point = zombie.Position + Vector3.up * ReachQuery.ChestHeight, Direction = Vector3.up
            });
        }

        private bool IsBoss(int slot)
        {
            ISpecialView specials = _ctx.Horde.Specials;
            int index = specials.IndexOf(slot);
            return index >= 0 && specials.Get(index).Kind == SpecialKind.Showman;
        }
    }
}
