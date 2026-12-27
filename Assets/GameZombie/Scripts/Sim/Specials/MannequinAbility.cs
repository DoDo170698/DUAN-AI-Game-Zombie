using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>
    /// Ma-nơ-canh: stands among the real mannequins until somebody passes without looking at it. It only moves while nobody
    /// looks, and a look makes it hard as well. A push cracks the shell for a while.
    /// </summary>
    internal sealed class MannequinAbility : SpecialAbility
    {
        private const int LookPeriodTicks = SimTime.TicksPerSecond / 10;
        private const float ThinkSeconds = 0.5f, NoWaySeconds = 3f;
        /// <summary>Share of the range of its attack at which it stops walking up to its victim.</summary>
        private const float CloseEnough = 0.7f;

        public MannequinAbility(SpecialSystem system) : base(system) { }

        public override bool HasOrdinarySenses(int index) => false;

        public override void Tick(int index, float dt)
        {
            ref SpecialState special = ref Data.Specials[index];
            ref SpecialMind mind = ref System.Minds[index];
            int slot = special.Slot;
            SwitchOffSenses(slot);
            if (special.Phase == SpecialPhase.Dormant)
            {
                // Nothing about it changes from one step to the next, so it has time.
                if ((System.Tick + (uint)index) % LookPeriodTicks != 0 || !Notices(index)) return;
                Wake(index);
            }

            Look(index, dt);
            special.Watchers = mind.Seen;
            CountWatchers(special);
            if (special.Phase == SpecialPhase.Cracked && (special.PhaseLeft -= dt) <= SimTime.Epsilon) Enter(ref special, SpecialPhase.Active, 0f);

            ref ZombieState zombie = ref Data.States[slot];
            if (zombie.Mode == ZombieMode.Stagger)
            {
                System.Locomotion.GiveWay(slot, dt);
                Data.Minds[slot].StunLeft -= dt;
                if (Data.Minds[slot].StunLeft <= SimTime.Epsilon) Data.SetMode(slot, ZombieMode.Chase);
                return;
            }
            // Bullets do not move it, only a push does.
            Data.Minds[slot].KnockbackLeft = Vector3.zero;
            if (mind.UnseenTime + SimTime.Epsilon < Config.unwatchedSeconds)
            {
                if (special.Phase == SpecialPhase.Windup)
                {
                    Enter(ref special, SpecialPhase.Active, 0f);
                    Data.SetMode(slot, ZombieMode.Chase);
                }
                System.Locomotion.GiveWay(slot, dt);
                return;
            }
            if (special.Phase == SpecialPhase.Windup) Lunge(index, dt);
            else Hunt(index, dt);
        }

        private static void Enter(ref SpecialState special, SpecialPhase phase, float seconds)
        {
            special.Phase = phase;
            special.PhaseLeft = seconds;
        }

        /// <summary>
        /// Whoever comes close without looking at it disturbs it for good. It then waits for a moment in which nobody looks
        /// and the director lets it go, as long as somebody is still near enough to follow.
        /// </summary>
        private bool Notices(int index)
        {
            int slot = Data.Specials[index].Slot;
            ref SpecialMind mind = ref System.Minds[index];
            Vector3 position = Data.States[slot].Position;
            float nearest = float.MaxValue;
            for (int id = 0; id < Ctx.Survivors.Length; id++)
                if (CanGoFor(slot, id)) nearest = Mathf.Min(nearest, HordeData.FlatDistance(Ctx.Survivors[id].Position, position));
            if (nearest > Config.stalkRange)
            {
                mind.UnseenTime = 0f;
                return false;
            }
            // Every look counts for the whole time until the next one.
            mind.InPicture = 0;
            Look(index, SimTime.ToSeconds(LookPeriodTicks));
            for (int id = 0; id < Ctx.Survivors.Length && !mind.Disturbed; id++)
                mind.Disturbed = Ctx.Survivors[id].Life == LifeState.Healthy && (mind.Seen & (1 << id)) == 0 && CanGoFor(slot, id) &&
                                 HordeData.FlatDistance(Ctx.Survivors[id].Position, position) <= Config.wakeRange;
            return mind.Disturbed && !System.HoldMannequins && mind.UnseenTime + SimTime.Epsilon >= Config.unwatchedSeconds;
        }

        private void Wake(int index)
        {
            ref SpecialState special = ref Data.Specials[index];
            Enter(ref special, SpecialPhase.Active, 0f);
            System.Minds[index].ThinkLeft = 0f;
            ref ZombieState zombie = ref Data.States[special.Slot];
            if (Ctx.Nav.TrySample(zombie.Position, 1f, out Vector3 onMesh)) zombie.Position = onMesh;
        }

        private void Reveal(int index)
        {
            if (Data.Specials[index].Revealed) return;
            Data.Specials[index].Revealed = true;
            System.Emit(GameplayEventType.SpecialRevealed, index, -1, Data.States[Data.Specials[index].Slot].Position);
        }

        /// <summary>
        /// Whoever turns to it freezes it in the same step, but no bot does as long as a player lives. Walls are only tested
        /// when it comes into the picture and ten times a second after that. A player on another machine sees it where it was a
        /// moment ago: that place counts, and when nobody else was looking, it goes back there, so it never moves on the screen
        /// of the one who looks.
        /// </summary>
        private void Look(int index, float dt)
        {
            ref SpecialMind mind = ref System.Minds[index];
            int slot = Data.Specials[index].Slot;
            ref ZombieState zombie = ref Data.States[slot];
            bool all = (System.Tick + (uint)index) % LookPeriodTicks == 0;
            int inPicture = 0, seen = mind.Seen, oldest = 0;
            bool anyPlayer = false;
            for (int id = 0; id < Ctx.Survivors.Length; id++) anyPlayer |= Ctx.Survivors[id].IsHuman && Ctx.Survivors[id].Life != LifeState.Dead;
            for (int id = 0; id < Ctx.Survivors.Length; id++)
            {
                int bit = 1 << id, age = Ctx.Runtime[id].PictureAge;
                Vector3 feet = age > 0 ? Data.History.Position(slot, age, zombie) : zombie.Position;
                if (Ctx.Survivors[id].Life == LifeState.Dead || (anyPlayer && !Ctx.Survivors[id].IsHuman) || !VisibilityCheck.Sees(Ctx.View, null, id, feet, Config.watchMarginDegrees))
                {
                    seen &= ~bit;
                    continue;
                }
                inPicture |= bit;
                if (!all && (mind.InPicture & bit) != 0) continue;
                seen = VisibilityCheck.Sees(Ctx.View, Ctx.World, id, feet, Config.watchMarginDegrees) ? seen | bit : seen & ~bit;
                if ((seen & bit) != 0) oldest = Mathf.Max(oldest, age);
            }
            if (mind.Seen == 0 && seen != 0 && oldest > 0)
            {
                zombie.Position = zombie.PrevPosition = Data.History.Position(slot, oldest, zombie);
                Data.History.Hold(slot, oldest, zombie.Position);
            }
            mind.InPicture = (byte)inPicture;
            mind.Seen = (byte)seen;
            mind.UnseenTime = seen != 0 ? 0f : mind.UnseenTime + dt;
        }

        private void CountWatchers(in SpecialState special)
        {
            if (!special.Revealed || special.Watchers == 0) return;
            for (int id = 0; id < Ctx.Survivors.Length; id++)
                if ((special.Watchers & (1 << id)) != 0) Ctx.Survivors[id].Stats.WatchTicks++;
        }

        private void Hunt(int index, float dt)
        {
            ref SpecialState special = ref Data.Specials[index];
            ref SpecialMind mind = ref System.Minds[index];
            int slot = special.Slot;
            ref ZombieState zombie = ref Data.States[slot];
            // A path that led nowhere has put it to rest.
            if (mind.Walks && zombie.Mode == ZombieMode.Idle) mind.ThinkLeft = NoWaySeconds;
            mind.Walks = false;
            mind.ThinkLeft -= dt;
            if (mind.ThinkLeft <= 0f)
            {
                mind.ThinkLeft = ThinkSeconds;
                zombie.TargetSurvivorId = ChooseTarget(slot, zombie.TargetSurvivorId);
            }
            int target = zombie.TargetSurvivorId;
            if (target < 0 || Ctx.Survivors[target].Life == LifeState.Dead)
            {
                zombie.TargetSurvivorId = -1;
                if (zombie.Mode != ZombieMode.Idle) Data.SetMode(slot, ZombieMode.Idle);
                System.Locomotion.GiveWay(slot, dt);
                return;
            }

            if (zombie.Mode != ZombieMode.Chase) Data.SetMode(slot, ZombieMode.Chase);
            Reveal(index);
            Vector3 victim = Ctx.Survivors[target].Position;
            zombie.LastKnownPosition = victim;
            float distance = HordeData.FlatDistance(zombie.Position, victim);
            bool inReach = distance <= System.Behaviour.StartRange(target) &&
                           Mathf.Abs(victim.y - zombie.Position.y) <= Data.Tech.attackMaxHeightDelta && System.Behaviour.HasFreeArm(slot, target);
            if (inReach && special.Phase == SpecialPhase.Active && Data.Minds[slot].AttackCooldown <= SimTime.Epsilon)
            {
                Enter(ref special, SpecialPhase.Windup, Config.Mannequin.windupSeconds);
                Data.Minds[slot].AttackCooldown = Config.Mannequin.attackInterval;
                Data.SetMode(slot, ZombieMode.Attack);
                System.Emit(GameplayEventType.SpecialWindup, index, target, zombie.Position, default, 0, special.PhaseLeft);
                return;
            }
            if (inReach && distance <= Data.Config.attackStartRange * CloseEnough)
            {
                System.Locomotion.Stand(slot, victim, dt);
                return;
            }
            mind.Walks = true;
            Data.Minds[slot].Goal = Data.SurvivorGoals[target];
            System.Locomotion.MoveByPath(slot, Data.Minds[slot].ChaseSpeed, System.Tick, dt);
        }

        private void Lunge(int index, float dt)
        {
            ref SpecialState special = ref Data.Specials[index];
            int slot = special.Slot;
            System.Locomotion.Stand(slot, Ctx.Survivors[Data.States[slot].TargetSurvivorId].Position, dt);
            special.PhaseLeft -= dt;
            if (special.PhaseLeft > SimTime.Epsilon) return;
            Enter(ref special, SpecialPhase.Active, 0f);
            System.Behaviour.Strike(slot, Config.Mannequin.damage);
        }

        public override int FilterDamage(int index, in DamageInfo info)
        {
            ref SpecialState special = ref Data.Specials[index];
            if (special.Phase == SpecialPhase.Dormant) StartUp(index);
            float scale = special.Phase == SpecialPhase.Cracked ? Config.crackedDamageScale
                : System.Minds[index].Seen != 0 ? Config.watchedDamageScale : 1f;
            return Mathf.Max(1, Mathf.RoundToInt(info.Amount * scale));
        }

        public override void OnShoved(int index, int byId, Vector3 dir)
        {
            ref SpecialState special = ref Data.Specials[index];
            if (special.Phase == SpecialPhase.Dormant) StartUp(index);
            bool wasWhole = special.Phase != SpecialPhase.Cracked;
            Enter(ref special, SpecialPhase.Cracked, Config.crackedSeconds);
            special.Countered = true;
            if (wasWhole)
                System.Emit(GameplayEventType.SpecialPartBroken, index, byId,
                    Data.States[special.Slot].Position + Vector3.up * (Data.Tech.zombieBodyHeight * 0.6f), dir);
        }

        /// <summary>A hit gives it away at once, whoever is looking.</summary>
        private void StartUp(int index)
        {
            Wake(index);
            Data.SetMode(Data.Specials[index].Slot, ZombieMode.Chase);
            Reveal(index);
        }
    }
}
