using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>What a zombie remembers beyond the replicated <see cref="ZombieState"/>.</summary>
    internal struct ZombieMind
    {
        public SpawnKind Kind;
        /// <summary>Set the first time it investigates or chases. Until then an initial wanderer is never recycled.</summary>
        public bool Alerted;
        public int Region;
        public float ChaseSpeed;

        // Perception
        public int ConfirmId;
        public float ConfirmTime, LostTime, RetargetLeft, IgnoreLeft;
        public bool TargetSeen;
        /// <summary>Another visible survivor, or -1.</summary>
        public int OtherSeen;

        // Fighting
        public bool HasAttackSlot;
        public float AttackCooldown, StunLeft, StaggerCooldownLeft, SlowLeft, HitWindowLeft;
        /// <summary>D6: follows the loudspeaker until this step.</summary>
        public uint HornUntil;
        public int HitWindowDamage, LastKnockSource;
        public uint LastKnockTick;
        /// <summary>C16: a lamp has been on it.</summary>
        public float LitLeft;
        public Vector3 KnockbackLeft;

        // Movement
        public Vector3 Goal, PathGoal;
        public bool HasPath, WaitingForPath, ForcePath;
        public uint WaitingSince;
        public float LineCheckLeft;
        public int PathCount, PathIndex;
        public float PauseLeft, SearchLeft, CircleSign;

        // Place in the stream
        /// <summary>From -1, the left edge of the stream, to 1. Kept for life, so the horde does not walk in single file.</summary>
        public float Lane;
        /// <summary>Point of the path's centre line the zombie was last level with, and the point in its lane it heads for.</summary>
        public Vector3 LaneFrom, LaneAim;
        public float LaneLeft;

        // Clean-up
        public Vector3 StuckAnchor;
        public float StuckTime, FarTime;
    }

    /// <summary>Fixed arrays of the horde and the mode changes every part of it shares.</summary>
    internal sealed class HordeData
    {
        public const int Capacity = 150;
        public const int MaxCorners = 32;
        /// <summary>How many special zombies there can be at once.</summary>
        public const int MaxSpecials = 8;

        public readonly SimContext Ctx;
        public readonly IMatchView View;
        public readonly ZombieConfig Config;
        public readonly TechConfig Tech;
        public readonly ZombieState[] States = new ZombieState[Capacity];
        public readonly ZombieMind[] Minds = new ZombieMind[Capacity];
        public readonly SpecialState[] Specials = new SpecialState[MaxSpecials];
        public readonly HordeHistory History = new HordeHistory();
        /// <summary>Per slot: the place in <see cref="Specials"/>, or -1 for an ordinary zombie.</summary>
        public readonly sbyte[] SpecialIndex = new sbyte[Capacity];
        /// <summary>Per slot: hits do not make it stagger. A push still does.</summary>
        public readonly bool[] Steady = new bool[Capacity];
        /// <summary>Attack slots taken per survivor.</summary>
        public readonly int[] Attackers;
        /// <summary>The walkable point from which each survivor can be reached.</summary>
        public readonly Vector3[] SurvivorGoals;
        public readonly NearbyGround Ground;
        public SimRandom Rng;
        public int AliveCount, SpecialCount;
        /// <summary>The boss: nothing pushes or stuns him, and he pushes the others out of his way. -1 without one.</summary>
        public int Heavy = -1;

        public HordeData(SimContext ctx, IMatchView view)
        {
            Ctx = ctx;
            View = view;
            Config = ctx.Config.Zombie;
            Tech = ctx.Config.Tech;
            Attackers = new int[ctx.Survivors.Length];
            SurvivorGoals = new Vector3[ctx.Survivors.Length];
            Ground = new NearbyGround(ctx.Nav, ctx.World, Tech.zombieBodyHeight * 0.75f, ctx.Config.Survivor.eyeHeight);
            Rng = new SimRandom(ctx.Match.Seed, RandomStream.ZombieAi);
            System.Array.Fill(SpecialIndex, (sbyte)-1);
        }

        public bool IsAlive(int slot) => States[slot].Mode != ZombieMode.Inactive;

        public bool IsCurrent(ZombieHandle handle) =>
            handle.Slot < Capacity && IsAlive(handle.Slot) && States[handle.Slot].Generation == handle.Generation;

        /// <param name="speaker">The survivor whose voice is the reason, or -1.</param>
        public void SetMode(int slot, ZombieMode mode, int speaker = -1)
        {
            ref ZombieState state = ref States[slot];
            ref ZombieMind mind = ref Minds[slot];
            if (mode != ZombieMode.Chase && mode != ZombieMode.Attack) ReleaseAttackSlot(slot);
            state.Mode = mode;
            state.ModeTime = 0f;
            mind.StuckTime = 0f;
            mind.StuckAnchor = state.Position;
            // Speakers have to see what their voice does, so they hear of every zombie it draws and not only of the first time.
            if ((mind.Alerted && speaker < 0) || (mode != ZombieMode.Investigate && mode != ZombieMode.Chase)) return;
            mind.Alerted = true;
            Ctx.Events.Emit(new GameplayEvent
            {
                Type = GameplayEventType.ZombieAlerted, ActorId = speaker < 0 ? state.TargetSurvivorId : speaker, TargetId = slot,
                Position = state.Position, Param = speaker < 0 ? (byte)0 : (byte)NoiseKind.Voice
            });
        }

        /// <param name="speaker">The survivor whose voice it follows, or -1.</param>
        public void Investigate(int slot, Vector3 position, int speaker = -1)
        {
            ref ZombieState state = ref States[slot];
            ref ZombieMind mind = ref Minds[slot];
            // The slot is counted under the old target, so it goes back first.
            ReleaseAttackSlot(slot);
            state.TargetSurvivorId = -1;
            state.LastKnownPosition = position;
            mind.TargetSeen = false;
            mind.SearchLeft = -1f;
            Ground.TryFind(position, 3f, out mind.Goal);
            if (state.Mode != ZombieMode.Investigate) SetMode(slot, ZombieMode.Investigate, speaker);
        }

        public void Chase(int slot, int survivorId)
        {
            ref ZombieState state = ref States[slot];
            ref ZombieMind mind = ref Minds[slot];
            ReleaseAttackSlot(slot);
            state.TargetSurvivorId = survivorId;
            state.LastKnownPosition = Ctx.Survivors[survivorId].Position;
            mind.TargetSeen = true;
            mind.LostTime = 0f;
            mind.OtherSeen = -1;
            mind.RetargetLeft = Config.retargetInterval;
            SetMode(slot, ZombieMode.Chase);
        }

        public void Rest(int slot)
        {
            ReleaseAttackSlot(slot);
            States[slot].TargetSurvivorId = -1;
            Minds[slot].TargetSeen = false;
            Minds[slot].ConfirmId = -1;
            Minds[slot].PauseLeft = Rng.Range(1f, 4f);
            SetMode(slot, ZombieMode.Idle);
        }

        /// <summary>A longer stun is never cut short.</summary>
        public void Stun(int slot, float seconds)
        {
            if (slot == Heavy) return;
            ref ZombieMind mind = ref Minds[slot];
            mind.StunLeft = States[slot].Mode == ZombieMode.Stagger ? Mathf.Max(mind.StunLeft, seconds) : seconds;
            States[slot].Speed = 0f;
            SetMode(slot, ZombieMode.Stagger);
        }

        public int StunAround(Vector3 center, float radius, float seconds)
        {
            int count = 0;
            for (int slot = 0; slot < Capacity; slot++)
            {
                if (!IsAlive(slot) || (States[slot].Position - center).sqrMagnitude > radius * radius) continue;
                // One that is taken for a real mannequin does not give itself away.
                int special = SpecialIndex[slot];
                if (special >= 0 && (Specials[special].Phase == SpecialPhase.Dormant || Specials[special].Phase == SpecialPhase.Dying)) continue;
                Stun(slot, seconds);
                count++;
            }
            return count;
        }

        public bool TryTakeAttackSlot(int slot, int survivorId)
        {
            if (Attackers[survivorId] >= Config.maxAttackersPerTarget) return false;
            Attackers[survivorId]++;
            Minds[slot].HasAttackSlot = true;
            return true;
        }

        public void ReleaseAttackSlot(int slot)
        {
            if (!Minds[slot].HasAttackSlot) return;
            Minds[slot].HasAttackSlot = false;
            Attackers[States[slot].TargetSurvivorId]--;
        }

        public void Remove(int slot)
        {
            ReleaseAttackSlot(slot);
            ref ZombieState state = ref States[slot];
            state.Mode = ZombieMode.Inactive;
            state.TargetSurvivorId = -1;
            unchecked { state.Generation++; }
            AliveCount--;
            Steady[slot] = false;
            int special = SpecialIndex[slot];
            if (special < 0) return;
            if (slot == Heavy) Heavy = -1;
            SpecialIndex[slot] = -1;
            Specials[special] = default;
            SpecialCount--;
        }

        public static float FlatDistance(Vector3 a, Vector3 b)
        {
            float x = a.x - b.x, z = a.z - b.z;
            return Mathf.Sqrt(x * x + z * z);
        }
    }
}
