using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>
    /// Ông Gác: walks his round behind a torch. Whoever stays in its light, talks anywhere near him or hurts him makes him blow
    /// his whistle, and a finished whistle brings a horde. Any blow that makes him stagger takes his breath away, and then he
    /// needs a while for the next one. When he has lost everybody he goes back to his round.
    /// </summary>
    internal sealed class GuardAbility : SpecialAbility
    {
        private const float LookPeriod = 0.1f;
        private const float EyeHeight = 1.6f, Arrived = 0.4f;
        /// <summary>How far he turns to each side while he stops.</summary>
        private const float SweepAngle = 50f;
        private const int Stops = 3;

        public GuardAbility(SpecialSystem system) : base(system) { }

        private SpecialPhase PhaseOf(int index) => Data.Specials[index].Phase;

        public override bool HasOrdinarySenses(int index) => PhaseOf(index) == SpecialPhase.Active;

        /// <summary>Read every step, because tests change the numbers of a running match.</summary>
        private AttackNumbers Blow => new AttackNumbers(Config.Guard.damage, Data.Config.attackWindupSeconds, Data.Config.attackIntervalSeconds);

        public override void Tick(int index, float dt)
        {
            int slot = Data.Specials[index].Slot;
            ref SpecialMind mind = ref System.Minds[index];
            mind.CallLeft = Mathf.Max(0f, mind.CallLeft - dt);
            bool staggers = Data.States[slot].Mode == ZombieMode.Stagger;
            if (PhaseOf(index) == SpecialPhase.Alerted)
            {
                if (staggers) EndWhistle(index, 0);
                else
                {
                    Whistle(index, slot, dt);
                    return;
                }
            }
            if (PhaseOf(index) == SpecialPhase.Patrol)
            {
                SwitchOffSenses(slot);
                if (!staggers)
                {
                    int found = Notice(slot, ref mind, dt);
                    if (found >= 0) Alert(index, slot, found);
                    else WalkRound(slot, ref mind, dt);
                    return;
                }
            }
            else if (!staggers)
            {
                ref ZombieState zombie = ref Data.States[slot];
                if (zombie.Mode == ZombieMode.Idle)
                {
                    // Nobody left to look for.
                    Data.Specials[index].Phase = SpecialPhase.Patrol;
                    StartRound(slot, ref mind);
                    return;
                }
                if (zombie.Mode == ZombieMode.Chase && Data.Minds[slot].TargetSeen && mind.CallLeft <= 0f)
                {
                    StartWhistle(index, slot);
                    return;
                }
            }
            System.Behaviour.Act(slot, System.Tick, dt, Blow);
            // Whatever made him stagger, he still has his round to walk.
            if (mind.HasRound && PhaseOf(index) == SpecialPhase.Patrol && Data.States[slot].Mode != ZombieMode.Stagger) Go(slot, ref mind);
        }

        // On his round -----------------------------------------------------------------------------------------------------

        /// <summary>To the nearest point of the round that begins nearest to him.</summary>
        private void StartRound(int slot, ref SpecialMind mind)
        {
            Vector3 position = Data.States[slot].Position;
            mind.HasRound = true;
            mind.Round = -1;
            mind.Offender = 0;
            mind.SeenTime = 0f;
            mind.LookLeft = -Config.guardLookSeconds;
            mind.StopYaw = Data.States[slot].Yaw;
            float best = float.MaxValue;
            for (int i = 0; i < Ctx.Level.GuardPaths.Count; i++)
                for (int stop = 0; stop < Stops; stop++)
                {
                    float distance = HordeData.FlatDistance(StopOf(i, stop), position);
                    if (distance >= best) continue;
                    best = distance;
                    mind.Round = i;
                    mind.Stop = stop;
                }
            Go(slot, ref mind);
        }

        private Vector3 StopOf(int round, int stop)
        {
            GuardPath path = Ctx.Level.GuardPaths[round];
            return stop == 0 ? path.A : stop == 1 ? path.B : path.C;
        }

        private void Go(int slot, ref SpecialMind mind)
        {
            Vector3 stop = mind.Round < 0 ? Data.States[slot].Position : StopOf(mind.Round, mind.Stop);
            Data.Minds[slot].Goal = Ctx.Nav.TrySample(stop, 2f, out Vector3 onMesh) ? onMesh : stop;
            mind.PauseLeft = Config.guardStopSeconds;
            mind.Walks = false;
            System.Locomotion.DropPath(slot);
        }

        private void WalkRound(int slot, ref SpecialMind mind, float dt)
        {
            if (!mind.HasRound) StartRound(slot, ref mind);
            ref ZombieState zombie = ref Data.States[slot];
            if (mind.LookLeft > 0f)
            {
                mind.Walks = false;
                Stand(slot, mind.LookAt, dt);
                return;
            }
            // A path that led nowhere has put him to rest; then he turns around here.
            bool noWay = mind.Walks && zombie.Mode == ZombieMode.Idle;
            mind.Walks = !noWay && HordeData.FlatDistance(zombie.Position, Data.Minds[slot].Goal) > Arrived;
            if (mind.Walks)
            {
                if (zombie.Mode != ZombieMode.Wander) Data.SetMode(slot, ZombieMode.Wander);
                System.Locomotion.MoveByPath(slot, Config.guardWalkSpeed, System.Tick, dt);
                mind.StopYaw = zombie.Yaw;
                return;
            }
            if (noWay) Data.Minds[slot].Goal = zombie.Position;
            mind.PauseLeft -= dt;
            float turn = Mathf.Sin(2f * Mathf.PI * Mathf.Clamp01(1f - mind.PauseLeft / Config.guardStopSeconds)) * SweepAngle;
            Stand(slot, zombie.Position + SurvivorGeometry.Forward(mind.StopYaw + turn, 0f), dt);
            if (mind.PauseLeft > 0f) return;
            if (mind.Stop == 0) mind.Back = false;
            else if (mind.Stop == Stops - 1) mind.Back = true;
            mind.Stop += mind.Back ? -1 : 1;
            Go(slot, ref mind);
        }

        private void Stand(int slot, Vector3 lookAt, float dt)
        {
            if (Data.States[slot].Mode != ZombieMode.Idle) Data.SetMode(slot, ZombieMode.Idle);
            System.Locomotion.Stand(slot, lookAt, dt);
        }

        // What he notices --------------------------------------------------------------------------------------------------

        /// <summary>The survivor he is sure about now, or -1.</summary>
        private int Notice(int slot, ref SpecialMind mind, float dt)
        {
            if (mind.Offender > 0 && CanGoFor(slot, mind.Offender - 1)) return mind.Offender - 1;
            mind.Offender = 0;
            mind.LookLeft -= dt;
            int speaker = Listen(slot, ref mind);
            if (speaker >= 0) return speaker;
            mind.ThinkLeft -= dt;
            if (mind.ThinkLeft > 0f) return -1;
            mind.ThinkLeft = LookPeriod;
            int seen = InLight(slot);
            if (seen < 0)
            {
                mind.SeenTime = Mathf.Max(0f, mind.SeenTime - LookPeriod);
                return -1;
            }
            // From the first moment on the light stays where somebody was.
            mind.SeenTime += LookPeriod;
            LookTo(ref mind, Ctx.Survivors[seen].Position);
            return mind.SeenTime + SimTime.Epsilon >= Config.guardConfirmSeconds ? seen : -1;
        }

        private void LookTo(ref SpecialMind mind, Vector3 point)
        {
            mind.LookAt = point;
            mind.LookLeft = Config.guardLookSeconds;
        }

        /// <summary>A voice is enough. Whatever else he hears only makes him look there, and then he walks on for as long.</summary>
        private int Listen(int slot, ref SpecialMind mind)
        {
            Vector3 position = Data.States[slot].Position;
            for (int i = 0; i < Ctx.Noise.Count; i++)
            {
                NoiseEvent noise = Ctx.Noise[i];
                bool fromSurvivor = Ctx.IsSurvivor(noise.SourceSurvivorId), voice = fromSurvivor && noise.Kind == NoiseKind.Voice;
                float radius = noise.Radius * Data.Config.hearingMultiplier * (voice ? Config.guardVoiceScale : 1f);
                if ((noise.Position - position).sqrMagnitude > radius * radius) continue;
                // Not through a gate that is still closed.
                if (fromSurvivor && !CanGoFor(slot, noise.SourceSurvivorId)) continue;
                if (voice) return noise.SourceSurvivorId;
                if (mind.LookLeft <= -Config.guardLookSeconds) LookTo(ref mind, noise.Position);
            }
            return -1;
        }

        /// <summary>The nearest one in the light, or close enough that he needs none. Whoever crouches is seen from half as far.</summary>
        private int InLight(int slot)
        {
            ref ZombieState zombie = ref Data.States[slot];
            Vector3 eye = zombie.Position + Vector3.up * EyeHeight, ahead = SurvivorGeometry.Forward(zombie.Yaw, 0f);
            int nearest = -1;
            float best = float.MaxValue;
            for (int id = 0; id < Ctx.Survivors.Length; id++)
            {
                if (!CanGoFor(slot, id)) continue;
                ref SurvivorState survivor = ref Ctx.Survivors[id];
                Vector3 offset = survivor.Position - zombie.Position;
                float distance = offset.magnitude;
                offset.y = 0f;
                float reach = Vector3.Angle(ahead, offset) <= Config.guardSightAngle * 0.5f ? CardRules.SeenFrom(Ctx.View, id, Config.guardSightRange) : Config.guardNearRange;
                if (survivor.Crouching || survivor.Life == LifeState.Downed) reach *= Config.guardLowScale;
                if (distance > reach || distance >= best || !Ctx.World.HasLineOfSight(eye, Ctx.Eye(id))) continue;
                best = distance;
                nearest = id;
            }
            return nearest;
        }

        public override int FilterDamage(int index, in DamageInfo info)
        {
            ref SpecialMind mind = ref System.Minds[index];
            if (info.Source == DamageSource.Survivor) Offend(index, info.SourceId);
            if (info.Amount >= Data.States[Data.Specials[index].Slot].Health) Data.Specials[index].Countered = !mind.Called;
            return info.Amount;
        }

        public override void OnShoved(int index, int byId, Vector3 dir) => Offend(index, byId);

        /// <summary>He turns on whoever hurts him as soon as he stands straight again.</summary>
        private void Offend(int index, int survivorId)
        {
            if (PhaseOf(index) == SpecialPhase.Patrol && Ctx.IsSurvivor(survivorId)) System.Minds[index].Offender = survivorId + 1;
        }

        // The whistle ------------------------------------------------------------------------------------------------------

        private void Alert(int index, int slot, int survivorId)
        {
            Data.Chase(slot, survivorId);
            Tell(GameplayEventType.GuardAlerted, index, survivorId);
            if (System.Minds[index].CallLeft <= 0f) StartWhistle(index, slot);
            else GoAfterThem(index);
        }

        private void StartWhistle(int index, int slot)
        {
            ref SpecialState special = ref Data.Specials[index];
            special.Phase = SpecialPhase.Alerted;
            special.PhaseLeft = Config.Guard.windupSeconds;
            System.Minds[index].CallLeft = Config.Guard.attackInterval;
            Data.ReleaseAttackSlot(slot);
            System.Locomotion.DropPath(slot);
            Tell(GameplayEventType.GuardWhistleStarted, index, Data.States[slot].TargetSurvivorId, 0, 0, special.PhaseLeft);
        }

        private void Whistle(int index, int slot, float dt)
        {
            SwitchOffSenses(slot);
            ref SpecialState special = ref Data.Specials[index];
            ref ZombieState zombie = ref Data.States[slot];
            System.Locomotion.Stand(slot, zombie.LastKnownPosition, dt);
            special.PhaseLeft -= dt;
            if (special.PhaseLeft > SimTime.Epsilon) return;
            System.Minds[index].Called = true;
            System.CallHorde(Config.guardCallSize);
            EndWhistle(index, Config.guardCallSize);
        }

        /// <param name="called">None when somebody took his breath away.</param>
        private void EndWhistle(int index, int called)
        {
            Tell(GameplayEventType.GuardWhistleEnded, index, -1, (byte)(called > 0 ? 0 : 1), called);
            GoAfterThem(index);
        }

        /// <summary>From now on he has the senses and the manners of an ordinary zombie.</summary>
        private void GoAfterThem(int index)
        {
            ref SpecialState special = ref Data.Specials[index];
            special.Phase = SpecialPhase.Active;
            special.PhaseLeft = 0f;
            Data.Minds[special.Slot].IgnoreLeft = 0f;
        }

        /// <summary>Unlike the events every kind has, these say more than which kind it is.</summary>
        private void Tell(GameplayEventType type, int index, int survivorId, byte param = 0, int amount = 0, float value = 0f)
        {
            int slot = Data.Specials[index].Slot;
            Ctx.Events.Emit(new GameplayEvent
            {
                Type = type, ActorId = survivorId, TargetId = slot, Position = Data.States[slot].Position, Param = param, Amount = amount, Value = value
            });
        }
    }
}
