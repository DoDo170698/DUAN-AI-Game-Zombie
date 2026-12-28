using System.Collections.Generic;
using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>
    /// Grenades, bottles of petrol and firecrackers. The button held raises the hand, and letting go throws. Where the thing comes
    /// down is settled in the hand; every machine draws the same arc to it.
    /// </summary>
    internal sealed class ThrowSystem
    {
        private const float LureEvery = 0.5f;

        private struct Thing { public GearKind Kind; public int Owner; public Vector3 Place; public float Left, Lure; public bool Lies; }

        private readonly SimContext _ctx;
        private readonly GearConfig _gear;
        private readonly BlastSystem _blasts;
        private readonly List<Thing> _things = new List<Thing>(8);

        public ThrowSystem(SimContext ctx, BlastSystem blasts)
        {
            _ctx = ctx;
            _gear = ctx.Config.Gear;
            _blasts = blasts;
        }

        public void Tick(float dt)
        {
            for (int id = 0; id < _ctx.Survivors.Length; id++) if (LetsGo(_ctx.Survivors[id], _ctx.Runtime[id])) Throw(id, ref _ctx.Survivors[id]);
            for (int i = _things.Count - 1; i >= 0; i--)
            {
                Thing thing = _things[i];
                bool stays = Follow(ref thing, dt);
                _things[i] = thing;
                if (!stays) _things.RemoveAt(i);
            }
        }

        /// <summary>Once in every step. A client asks the same of its own survivor, ahead of the host.</summary>
        /// <returns>True in the step in which the hand throws.</returns>
        internal static bool LetsGo(in SurvivorState s, SurvivorRuntime rt)
        {
            bool held = rt.Held(CommandButtons.Throw);
            if (!held) rt.HandDropped = false;
            bool able = s.Life == LifeState.Healthy && s.Throwables > 0 && s.Action == HoldAction.None;
            // Any other use of the hands takes it down again, until the next press.
            if (!able || held && (rt.Pressed(CommandButtons.Aim) || rt.Pressed(CommandButtons.Shove)))
            {
                rt.HandDropped |= held;
                rt.HandRaised = false;
                return false;
            }
            bool goes = !held && rt.HandRaised;
            rt.HandRaised = held && !rt.HandDropped;
            return goes;
        }

        private void Throw(int id, ref SurvivorState s)
        {
            Vector3 hand = ThrowPath.Hand(s, s.Yaw, _ctx.Config.Survivor);
            // Nobody throws through the wall he leans on.
            Vector3 eye = _ctx.Eye(id);
            if (!_ctx.World.HasLineOfSight(eye, hand)) hand = eye;
            ThrowPath.Trace(_ctx.World, hand, ThrowPath.Velocity(s.Yaw, s.Pitch, _gear), _gear.throwGravity, null, out Vector3 landing, out float seconds);
            var thing = new Thing { Kind = s.Throwable, Owner = id, Place = landing, Left = seconds };
            _things.Add(thing);
            if (--s.Throwables <= 0) (s.Throwable, s.Throwables) = (GearKind.None, 0);
            s.EquipLeft = Mathf.Max(s.EquipLeft, _gear.throwHandsSeconds);
            Emit(GameplayEventType.GearThrown, thing, hand, landing - hand, seconds);
        }

        /// <returns>False when nothing more comes of it.</returns>
        private bool Follow(ref Thing thing, float dt)
        {
            thing.Left -= dt;
            if (thing.Lies && thing.Kind == GearKind.Firecracker) Crack(ref thing, dt);
            if (thing.Left > SimTime.Epsilon) return true;
            if (thing.Lies)
            {
                if (thing.Kind == GearKind.Grenade) _blasts.Explode(thing.Place, _gear.grenadeRadius, _gear.grenadeDamage, thing.Owner, GearKind.Grenade);
                return false;
            }
            thing.Lies = true;
            thing.Left = thing.Kind == GearKind.Grenade ? _gear.grenadeFuse : thing.Kind == GearKind.Molotov ? _gear.fireSeconds : _gear.crackerSeconds;
            Emit(GameplayEventType.GearLanded, thing, thing.Place, Vector3.zero, thing.Left);
            if (thing.Kind != GearKind.Molotov) return true;
            _blasts.SetFire(thing.Place, thing.Owner);
            return false;
        }

        private void Crack(ref Thing thing, float dt)
        {
            thing.Lure -= dt;
            if (thing.Lure > SimTime.Epsilon) return;
            thing.Lure += LureEvery;
            _ctx.Horde.LureTo(thing.Place, _gear.crackerRadius, _gear.crackerBlindRange, Mathf.Max(LureEvery, thing.Left));
        }

        private void Emit(GameplayEventType type, in Thing thing, Vector3 position, Vector3 way, float seconds) => _ctx.Events.Emit(new GameplayEvent
        {
            Type = type, ActorId = thing.Owner, TargetId = -1, Position = position, Direction = way, Value = seconds, Param = (byte)thing.Kind
        });
    }
}
