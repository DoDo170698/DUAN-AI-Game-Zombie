using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>C16: a special zombie that stays in the light of a lamp for a while walks more slowly afterwards.</summary>
    internal sealed class LampSystem
    {
        private const float ChestHeight = 1.15f, HeadHeight = 1.6f;

        private readonly SimContext _ctx;
        private readonly CardConfig _cards;
        /// <summary>Per survivor: what is in his light, and for how long.</summary>
        private readonly ZombieHandle[] _lit;
        private readonly float[] _seconds;

        public LampSystem(SimContext ctx)
        {
            _ctx = ctx;
            _cards = ctx.Config.Cards;
            _lit = new ZombieHandle[ctx.Survivors.Length];
            _seconds = new float[ctx.Survivors.Length];
        }

        public void Tick(float dt)
        {
            for (int id = 0; id < _lit.Length; id++)
            {
                if (!CardRules.IsLampLit(_ctx.View, id))
                {
                    _seconds[id] = 0f;
                    continue;
                }
                int slot = Find(id);
                if (slot < 0)
                {
                    // A light that slips off for a moment loses that moment and not everything.
                    _seconds[id] = Mathf.Max(0f, _seconds[id] - dt);
                    continue;
                }
                ushort generation = _ctx.Horde.Get(slot).Generation;
                if (_lit[id].Slot != slot || _lit[id].Generation != generation)
                {
                    _lit[id] = new ZombieHandle((ushort)slot, generation);
                    _seconds[id] = 0f;
                }
                _seconds[id] += dt;
                if (_seconds[id] + SimTime.Epsilon < _cards.lampSeconds) continue;
                _seconds[id] = 0f;
                _ctx.Horde.Dazzle(slot, _cards.lampSlowSeconds);
                _ctx.Cards.HandOf(id).LampLeft = _cards.lampSlowSeconds;
            }
        }

        /// <summary>The special zombie nearest to the middle of the light, or -1.</summary>
        private int Find(int id)
        {
            ISpecialView specials = _ctx.Horde.Specials;
            Vector3 eye = _ctx.Eye(id), ahead = SurvivorGeometry.Forward(_ctx.Survivors[id].Yaw, _ctx.Survivors[id].Pitch);
            int best = -1;
            float bestAngle = _cards.lampAngle;
            for (int index = 0; index < specials.Capacity; index++)
            {
                if (!CardRules.MayDazzle(specials.Get(index))) continue;
                int slot = specials.Get(index).Slot;
                Vector3 feet = _ctx.Horde.Get(slot).Position, chest = feet + Vector3.up * ChestHeight, head = feet + Vector3.up * HeadHeight;
                if ((chest - eye).sqrMagnitude > _cards.lampRange * _cards.lampRange) continue;
                float angle = Mathf.Min(Vector3.Angle(ahead, chest - eye), Vector3.Angle(ahead, head - eye));
                if (angle > bestAngle || !_ctx.World.HasLineOfSight(eye, chest) && !_ctx.World.HasLineOfSight(eye, head)) continue;
                bestAngle = angle;
                best = slot;
            }
            return best;
        }
    }
}
