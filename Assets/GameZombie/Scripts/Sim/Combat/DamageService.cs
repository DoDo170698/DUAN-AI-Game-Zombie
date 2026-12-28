using UnityEngine;

namespace GameZombie.Sim
{
    internal sealed class DamageService : IDamageService
    {
        private readonly SimContext _ctx;
        private readonly LifeSystem _life;

        public DamageService(SimContext ctx, LifeSystem life)
        {
            _ctx = ctx;
            _life = life;
        }

        public DamageResult DamageSurvivor(int survivorId, in DamageInfo info)
        {
            if (!_ctx.IsSurvivor(survivorId) || info.Source == DamageSource.Survivor || info.Amount <= 0 ||
                _ctx.Debug.Invulnerable) return DamageResult.Ignored;

            ref SurvivorState s = ref _ctx.Survivors[survivorId];
            if (s.Life == LifeState.Dead || s.InvulnerableLeft > SimTime.Epsilon) return DamageResult.Ignored;

            if (s.Life == LifeState.Downed)
            {
                if (s.ReviverId >= 0) return DamageResult.Ignored;
                float penalty = _ctx.Config.Survivor.downedHitTimePenalty;
                EmitDamaged(survivorId, info, 0, penalty);
                return _life.LoseBleedout(survivorId, penalty) ? DamageResult.Killed : DamageResult.Applied;
            }

            if (info.Source == DamageSource.Zombie && _ctx.Cards.Blocks(survivorId, info)) return DamageResult.Ignored;
            int amount = info.Amount;
            // The price of C04.
            if ((info.Source == DamageSource.BossWave || info.Source == DamageSource.Shock) && CardRules.Has(_ctx.View, survivorId, CardId.C04))
                amount = Mathf.RoundToInt(amount * (info.Source == DamageSource.Shock ? _ctx.Config.Specials.shockBarefootScale : _ctx.Config.Boss.waveBarefootScale));
            int shield = info.Source == DamageSource.Debug ? -1 : CardRules.ShieldOf(_ctx.View, survivorId);
            int taken = shield >= 0 ? Mathf.FloorToInt(amount * _ctx.Config.Cards.shieldShare) : 0;
            DamageResult result = Hurt(survivorId, info, amount - taken);
            if (taken > 0) TakeOver(shield, survivorId, info, taken);
            return result;
        }

        private DamageResult Hurt(int survivorId, in DamageInfo info, int amount)
        {
            ref SurvivorState s = ref _ctx.Survivors[survivorId];
            if (s.Armor > 0 && info.Source != DamageSource.Debug)
            {
                int kept = Mathf.Min(s.Armor, Mathf.FloorToInt(amount * _ctx.Config.Gear.vestShare));
                s.Armor -= kept;
                amount -= kept;
            }
            int lost = Mathf.Min(amount, s.Health);
            s.Health -= lost;
            _ctx.Runtime[survivorId].DamageSinceDirectorUpdate += lost;
            EmitDamaged(survivorId, info, lost, 0f);
            if (s.Health > 0) return DamageResult.Applied;
            _life.EnterDowned(survivorId, info.SourceId);
            return DamageResult.Downed;
        }

        /// <summary>C09: that much of the blow hits the teammate instead, who may push again at once. He passes nothing on.</summary>
        private void TakeOver(int id, int survivorId, DamageInfo info, int amount)
        {
            // It comes to him from the one he covers.
            info.Direction = (_ctx.Survivors[id].Position - _ctx.Survivors[survivorId].Position).normalized;
            _ctx.Survivors[id].ShoveCooldown = 0f;
            _ctx.Events.Emit(new GameplayEvent
            {
                Type = GameplayEventType.HitBlocked, ActorId = survivorId, TargetId = info.SourceId, Position = _ctx.Survivors[survivorId].Position,
                Direction = info.Direction, Amount = amount, Param = 1, Param2 = (byte)id
            });
            Hurt(id, info, amount);
        }

        public DamageResult DamageZombie(ZombieHandle zombie, in DamageInfo info)
        {
            if (info.Amount <= 0) return DamageResult.Ignored;
            // Both are gone once it is dead.
            bool special = _ctx.Horde.Specials.IndexOf(zombie.Slot) >= 0;
            Vector3 position = _ctx.Horde.Get(zombie.Slot).Position;
            DamageResult result = _ctx.Horde.ApplyDamage(zombie, info);
            if (result == DamageResult.Ignored) return result;

            bool killed = result == DamageResult.Killed;
            bool bySurvivor = info.Source == DamageSource.Survivor && _ctx.IsSurvivor(info.SourceId);
            if (killed)
            {
                _ctx.Match.ZombiesKilled++;
                if (bySurvivor)
                {
                    ref SurvivorStats stats = ref _ctx.Survivors[info.SourceId].Stats;
                    stats.Kills++;
                    if (info.Zone == HitZone.Head) stats.Headshots++;
                    if (_ctx.Survivors[info.SourceId].Life == LifeState.Downed)
                    {
                        stats.KillsWhileDowned++;
                        _life.EarnBleedout(info.SourceId);
                    }
                    if (special && CardRules.Has(_ctx.View, info.SourceId, CardId.C12)) _ctx.Cards.DropAmmo(position);
                }
            }
            if (info.Burns && !killed) return result;
            _ctx.Events.Emit(new GameplayEvent
            {
                Type = killed ? GameplayEventType.ZombieKilled : GameplayEventType.ZombieHit,
                ActorId = info.SourceId, TargetId = zombie.Slot, Position = info.Point, Direction = info.Direction,
                Amount = info.Amount, Param = (byte)info.Zone, Param2 = (byte)info.Weapon,
                Value = bySurvivor ? Vector3.Distance(_ctx.Eye(info.SourceId), info.Point) : 0f
            });
            return result;
        }

        private void EmitDamaged(int survivorId, in DamageInfo info, int amount, float bleedoutLost) =>
            _ctx.Events.Emit(new GameplayEvent
            {
                Type = GameplayEventType.SurvivorDamaged, ActorId = info.SourceId, TargetId = survivorId,
                Position = _ctx.Survivors[survivorId].Position, Direction = info.Direction, Amount = amount,
                Param = (byte)info.Source, Value = bleedoutLost
            });
    }
}
