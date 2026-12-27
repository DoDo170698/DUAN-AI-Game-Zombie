using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>
    /// Kẹo Kéo: stays behind the others and walks up and down there. As long as its speaker plays, hits do not make the zombies
    /// around it stagger. A broken speaker screams and stuns everything near it, and from then on it fights like the others.
    /// Walking up and down is what makes it fair: it shows the box on its back again and again.
    /// </summary>
    internal sealed class SpeakerAbility : SpecialAbility
    {
        private const float ThinkSeconds = 0.5f, NoWaySeconds = 3f;
        /// <summary>Out of sight this long, it comes closer by a real path instead of waiting for the team.</summary>
        private const float HiddenSeconds = 2f;
        private const float EyeHeight = 1.6f, Arrived = 0.4f;
        private const int Directions = 8;
        private const float StepsLength = 5f, StepsShortest = 1.5f, StepsMaxSeconds = 2.5f;
        private const float PauseMin = 0.5f, PauseMax = 1.2f;
        /// <summary>It walks to places this far inside its limits, so it does not turn around all the time.</summary>
        private const float Margin = 1.5f;

        public SpeakerAbility(SpecialSystem system) : base(system) { }

        private bool Plays(int index) => Data.Specials[index].Phase == SpecialPhase.Active;

        public override bool HasOrdinarySenses(int index) => !Plays(index);

        public override void Tick(int index, float dt)
        {
            int slot = Data.Specials[index].Slot;
            if (Plays(index)) SwitchOffSenses(slot);
            if (!Plays(index) || Data.States[slot].Mode == ZombieMode.Stagger)
            {
                System.Behaviour.Act(slot, System.Tick, dt, System.Behaviour.OrdinaryAttack);
                return;
            }
            ref SpecialMind mind = ref System.Minds[index];
            mind.ThinkLeft -= dt;
            if (mind.ThinkLeft <= 0f)
            {
                mind.ThinkLeft = ThinkSeconds;
                Think(slot, ref mind);
            }
            Walk(slot, ref mind, dt);
        }

        private void Think(int slot, ref SpecialMind mind)
        {
            ref ZombieState zombie = ref Data.States[slot];
            // A path that led nowhere has put it to rest.
            bool noWay = mind.Follows && zombie.Mode == ZombieMode.Idle;
            int target = noWay ? -1 : ChooseTarget(slot, zombie.TargetSurvivorId);
            if (target < 0)
            {
                mind.ThinkLeft = NoWaySeconds;
                mind.Follows = false;
                mind.StepsLeft = 0f;
                zombie.TargetSurvivorId = -1;
                if (zombie.Mode != ZombieMode.Idle) Data.SetMode(slot, ZombieMode.Idle);
                return;
            }
            Vector3 victim = Ctx.Survivors[target].Position;
            zombie.TargetSurvivorId = target;
            zombie.LastKnownPosition = victim;
            if (zombie.Mode != ZombieMode.Chase) Data.SetMode(slot, ZombieMode.Chase);

            bool seen = Ctx.World.HasLineOfSight(zombie.Position + Vector3.up * EyeHeight, Ctx.Eye(target));
            mind.HiddenTime = seen ? 0f : mind.HiddenTime + ThinkSeconds;
            float farthest = Config.keepDistanceMax - (mind.Follows ? Margin : 0f);
            bool tooClose = NearestSurvivor(zombie.Position) < Config.keepDistanceMin;
            bool follows = !tooClose && (HordeData.FlatDistance(zombie.Position, victim) > farthest || mind.HiddenTime >= HiddenSeconds);
            if (follows)
            {
                if (!mind.Follows) System.Locomotion.DropPath(slot);
                mind.Follows = true;
                Data.Minds[slot].Goal = Data.SurvivorGoals[target];
                return;
            }
            bool idle = mind.StepsLeft <= 0f && mind.PauseLeft <= 0f;
            if (mind.Follows || idle || (tooClose && mind.StepsLeft <= 0f)) ChooseSteps(slot, ref mind, target);
            mind.Follows = false;
        }

        /// <summary>A few steps to a place at the right distance, rather across the view of the team than toward it or away.</summary>
        private void ChooseSteps(int slot, ref SpecialMind mind, int target)
        {
            Vector3 from = Data.States[slot].Position, eye = Ctx.Eye(target);
            Vector3 toTeam = eye - from;
            toTeam.y = 0f;
            toTeam = toTeam.sqrMagnitude > 1e-4f ? toTeam.normalized : Vector3.forward;
            float turn = System.Dice.Range(0f, 360f / Directions), bestScore = float.MinValue;
            mind.StepsLeft = 0f;
            for (int i = 0; i < Directions; i++)
            {
                Vector3 direction = SurvivorGeometry.Forward(turn + i * 360f / Directions, 0f);
                Vector3 to = Ctx.Nav.MoveAlong(from, direction * StepsLength);
                float length = HordeData.FlatDistance(from, to);
                if (length < StepsShortest) continue;
                float distance = NearestSurvivor(to);
                float outside = Mathf.Max(0f, Mathf.Max(Config.keepDistanceMin + Margin - distance, distance - (Config.keepDistanceMax - Margin)));
                float score = length / StepsLength - outside - 1.5f * Mathf.Abs(Vector3.Dot(direction, toTeam));
                if (!Ctx.World.HasLineOfSight(to + Vector3.up * EyeHeight, eye)) score -= 2f;
                if (score <= bestScore) continue;
                bestScore = score;
                mind.StepsLeft = StepsMaxSeconds;
                Data.Minds[slot].Goal = to;
            }
            mind.PauseLeft = System.Dice.Range(PauseMin, PauseMax);
        }

        private void Walk(int slot, ref SpecialMind mind, float dt)
        {
            float speed = Data.Minds[slot].ChaseSpeed;
            if (mind.Follows && Data.States[slot].Mode == ZombieMode.Chase)
            {
                System.Locomotion.MoveByPath(slot, speed, System.Tick, dt);
                return;
            }
            if (mind.StepsLeft > 0f && HordeData.FlatDistance(Data.States[slot].Position, Data.Minds[slot].Goal) > Arrived)
            {
                mind.StepsLeft -= dt;
                System.Locomotion.MoveStraight(slot, speed, dt);
                return;
            }
            // It keeps its side to the team while it takes a breath.
            mind.StepsLeft = 0f;
            mind.PauseLeft -= dt;
            System.Locomotion.Stand(slot, Data.States[slot].Position, dt);
        }

        private float NearestSurvivor(Vector3 position)
        {
            float nearest = float.MaxValue;
            for (int id = 0; id < Ctx.Survivors.Length; id++)
                if (Ctx.Survivors[id].Life != LifeState.Dead) nearest = Mathf.Min(nearest, HordeData.FlatDistance(Ctx.Survivors[id].Position, position));
            return nearest;
        }

        public override bool Raycast(int index, Vector3 origin, Vector3 dir, float maxDist, out float dist)
        {
            dist = maxDist;
            ref ZombieState zombie = ref Data.States[Data.Specials[index].Slot];
            return Plays(index) && SpeakerBox.Raycast(origin, dir, maxDist, zombie.Position, zombie.Yaw, Config, out dist);
        }

        public override int FilterDamage(int index, in DamageInfo info)
        {
            if (info.Zone != HitZone.Part || !Plays(index)) return info.Amount;
            ref SpecialState special = ref Data.Specials[index];
            EmitPartHit(index, info);
            special.PartHealth = Mathf.Max(0, special.PartHealth - info.Amount);
            if (special.PartHealth == 0) Burst(index, info);
            return 0;
        }

        private void Burst(int index, in DamageInfo info)
        {
            ref SpecialState special = ref Data.Specials[index];
            special.Phase = SpecialPhase.Broken;
            special.Countered = true;
            if (Ctx.IsSurvivor(info.SourceId)) Ctx.Survivors[info.SourceId].Stats.SpeakersBroken++;
            Vector3 position = Data.States[special.Slot].Position;
            System.Emit(GameplayEventType.SpecialPartBroken, index, info.SourceId,
                SpeakerBox.Center(position, Data.States[special.Slot].Yaw, Config), info.Direction);
            System.RefreshAura();
            Data.StunAround(position, Config.burstRadius, Config.burstStunSeconds);
            // From now on it has the senses and the manners of an ordinary zombie.
            Data.Minds[special.Slot].IgnoreLeft = 0f;
            System.Locomotion.DropPath(special.Slot);
        }
    }
}
