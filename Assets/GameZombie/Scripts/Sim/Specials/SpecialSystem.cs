using System;
using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>What a special zombie remembers beyond the replicated <see cref="SpecialState"/>.</summary>
    internal struct SpecialMind
    {
        /// <summary>Until it thinks again about whom to go for and where to walk.</summary>
        public float ThinkLeft;

        // Speaker
        /// <summary>Time it has not seen the one it follows.</summary>
        public float HiddenTime;
        /// <summary>Walks a searched path and not just a few steps.</summary>
        public bool Follows;
        public float StepsLeft, PauseLeft;

        /// <summary>It was on a searched path in its last step: mannequin, cable and porter.</summary>
        public bool Walks;

        // Mannequin
        /// <summary>Somebody passed close by without looking at it.</summary>
        public bool Disturbed;
        /// <summary>Survivors who have it in their picture whatever is in between, and those who really see it.</summary>
        public byte InPicture, Seen;
        public float UnseenTime;

        // Guard
        /// <summary>Which round, -1 for none, and the stop of it that he heads for or stands at.</summary>
        public int Round, Stop;
        public bool HasRound, Back;
        public float StopYaw;
        /// <summary>How long somebody has been in his light, and for how long he looks where he saw or heard something.</summary>
        public float SeenTime, LookLeft;
        public Vector3 LookAt;
        /// <summary>Whoever hurt or pushed him on his round, counted from one. Zero for nobody.</summary>
        public int Offender;
        /// <summary>Until he has breath for the next whistle, and whether one of them was finished.</summary>
        public float CallLeft;
        public bool Called;

        // Cable
        /// <summary>What took the last of its health. It counts once the current is out.</summary>
        public DamageInfo LastBlow;
    }

    /// <summary>
    /// The special zombies among the horde. Each keeps an ordinary slot; what is special about it is decided here and by the
    /// ability of its kind. Ordinary zombies never come this way.
    /// </summary>
    internal sealed class SpecialSystem : ISpecialView
    {
        private const int AuraPeriodTicks = SimTime.TicksPerSecond / 10;

        public readonly HordeData Data;
        public readonly ZombieBehaviour Behaviour;
        public readonly ZombieLocomotion Locomotion;
        public readonly NavRegions Regions;
        public readonly IDamageService Damage;
        public readonly SpecialMind[] Minds = new SpecialMind[HordeData.MaxSpecials];
        public SimRandom Dice;

        private readonly SpecialConfig _config;
        private readonly SpecialAbility[] _abilities;
        private bool _anySteady;
        private int _called;

        public SpecialSystem(HordeData data, ZombieBehaviour behaviour, ZombieLocomotion locomotion, NavRegions regions, IDamageService damage)
        {
            Data = data;
            Behaviour = behaviour;
            Locomotion = locomotion;
            Regions = regions;
            Damage = damage;
            _config = data.Ctx.Config.Specials;
            // Index 0 of the stream belongs to the director.
            Dice = new SimRandom(data.Ctx.Match.Seed, RandomStream.Specials, 1);
            _abilities = new SpecialAbility[] { null, new HelmetAbility(this), new SpeakerAbility(this), new MannequinAbility(this), new GuardAbility(this), new ShowmanAbility(this),
                new CableAbility(this), new PorterAbility(this) };
        }

        public uint Tick { get; private set; }
        /// <summary>Mannequins that pass for real ones stay so, unless they are shot or pushed. The director decides.</summary>
        public bool HoldMannequins { get; set; }
        public bool HasRoom => Data.SpecialCount < HordeData.MaxSpecials;

        public int Capacity => HordeData.MaxSpecials;
        public ref readonly SpecialState Get(int index) => ref Data.Specials[index];
        public int IndexOf(int slot) => slot >= 0 && slot < HordeData.Capacity ? Data.SpecialIndex[slot] : -1;

        private SpecialAbility AbilityOf(int index) => _abilities[(int)Data.Specials[index].Kind];

        /// <summary>Makes the zombie that was just put into the slot a special one. Ask <see cref="HasRoom"/> first.</summary>
        public void Attach(int slot, SpecialKind kind)
        {
            int index = 0;
            while (Data.Specials[index].Kind != SpecialKind.None) index++;
            SpecialKindConfig numbers = _config.Of(kind);
            ref ZombieState zombie = ref Data.States[slot];
            zombie.Health = numbers.health;
            Data.Minds[slot].ChaseSpeed = numbers.chaseSpeed;
            Minds[index] = default;
            bool hidden = kind == SpecialKind.Mannequin;
            Data.Specials[index] = new SpecialState
            {
                Kind = kind, Phase = hidden ? SpecialPhase.Dormant : kind == SpecialKind.Guard ? SpecialPhase.Patrol : SpecialPhase.Active, Slot = (ushort)slot,
                Generation = zombie.Generation, PartHealth = numbers.partHealth, OtherPartHealth = kind == SpecialKind.Porter ? numbers.partHealth : 0, Revealed = !hidden
            };
            Data.SpecialIndex[slot] = (sbyte)index;
            Data.SpecialCount++;
            if (kind == SpecialKind.Showman)
            {
                Data.Heavy = slot;
                Data.Minds[slot].Lane = 0f;
            }
            RefreshAura();
            Emit(GameplayEventType.SpecialSpawned, index, -1, zombie.Position);
        }

        /// <summary>Before the zombies act.</summary>
        public void Prepare(uint tick)
        {
            Tick = tick;
            if (tick % AuraPeriodTicks == 0 && (_anySteady || Data.SpecialCount > 0)) RefreshAura();
        }

        public void Act(int index, float dt) => AbilityOf(index).Tick(index, dt);

        /// <summary>Whether it looks, listens and answers to shots like an ordinary zombie.</summary>
        public bool HasOrdinarySenses(int index) => AbilityOf(index).HasOrdinarySenses(index);

        public int FilterDamage(int index, in DamageInfo info) => AbilityOf(index).FilterDamage(index, info);

        public bool RaycastPart(int index, Vector3 origin, Vector3 dir, float maxDist, out float dist) =>
            AbilityOf(index).Raycast(index, origin, dir, maxDist, out dist);

        public void OnShoved(int index, int byId, Vector3 dir) => AbilityOf(index).OnShoved(index, byId, dir);
        public bool CanBePushed(int index) => AbilityOf(index).CanBePushed(index);
        public bool LetsBulletsThrough(int index) => AbilityOf(index).LetsBulletsThrough(index);
        public float Reach(int index) => AbilityOf(index).Reach(index);

        /// <summary>The whistle of a guard. Whoever sends the hordes asks for it every step.</summary>
        public void CallHorde(int count) => _called += count;

        public int TakeCalled()
        {
            int called = _called;
            _called = 0;
            return called;
        }

        /// <summary>Called while it is still in its slot.</summary>
        public void ReportKill(int index, in DamageInfo info)
        {
            ref SpecialState special = ref Data.Specials[index];
            Data.Ctx.Events.Emit(new GameplayEvent
            {
                Type = GameplayEventType.SpecialKilled, ActorId = info.SourceId, TargetId = special.Slot,
                Position = Data.States[special.Slot].Position, Direction = info.Direction, Param = (byte)special.Kind,
                Param2 = (byte)(special.Countered ? 1 : 0)
            });
        }

        /// <summary>Everybody near a working speaker keeps going when hit. Mannequins always do, a cable while it charges, a porter under its load.</summary>
        public void RefreshAura()
        {
            Array.Clear(Data.Steady, 0, Data.Steady.Length);
            _anySteady = false;
            float reach = _config.auraRadius * _config.auraRadius;
            for (int index = 0; index < HordeData.MaxSpecials; index++)
            {
                ref SpecialState special = ref Data.Specials[index];
                bool plays = special.Kind == SpecialKind.Speaker && special.Phase == SpecialPhase.Active;
                bool steady = special.Kind == SpecialKind.Mannequin || (special.Kind == SpecialKind.Cable && special.Phase == SpecialPhase.Windup) ||
                              (special.Kind == SpecialKind.Porter && special.Phase != SpecialPhase.Broken);
                if (!plays && !steady) continue;
                Data.Steady[special.Slot] = _anySteady = true;
                if (!plays) continue;
                Vector3 center = Data.States[special.Slot].Position;
                for (int slot = 0; slot < HordeData.Capacity; slot++)
                    if (Data.IsAlive(slot) && (Data.States[slot].Position - center).sqrMagnitude <= reach) Data.Steady[slot] = true;
            }
        }

        public void Emit(GameplayEventType type, int index, int actorId, Vector3 position, Vector3 direction = default,
            int amount = 0, float value = 0f, byte param2 = 0) =>
            Data.Ctx.Events.Emit(new GameplayEvent
            {
                Type = type, ActorId = actorId, TargetId = Data.Specials[index].Slot, Position = position, Direction = direction,
                Amount = amount, Param = (byte)Data.Specials[index].Kind, Param2 = param2, Value = value
            });
    }
}
