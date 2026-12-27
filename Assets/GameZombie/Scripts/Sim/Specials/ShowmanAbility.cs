using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>
    /// The body of the boss: walks where <see cref="BossSystem"/> wants him to be, stands when he has to, and passes every hit on.
    /// His own health never counts; he dies with his last speaker.
    /// </summary>
    internal sealed class ShowmanAbility : SpecialAbility
    {
        /// <summary>What the last ray reached. The hit that belongs to it follows at once.</summary>
        private int _struck = -1;

        public ShowmanAbility(SpecialSystem system) : base(system) { }

        public override bool HasOrdinarySenses(int index) => false;

        public override void Tick(int index, float dt)
        {
            int slot = Data.Specials[index].Slot;
            SwitchOffSenses(slot);
            ref ZombieState body = ref Data.States[slot];
            BossSystem boss = Ctx.Boss;
            if (boss == null || !boss.IsAlive)
            {
                System.Locomotion.Stand(slot, body.Position, dt);
                return;
            }
            ref readonly BossState state = ref boss.State;
            Data.Minds[slot].ChaseSpeed = Ctx.Config.Boss.speed[boss.OpenSpeaker];
            Data.Specials[index].PartHealth = state.SpeakerHealth;
            int target = state.LouderId;
            Follow(slot, ref body, target);
            if (state.Act == BossAct.WaveWindup) System.Locomotion.Stand(slot, body.Position + state.WaveDirection, dt);
            else if (state.Act != BossAct.Roaming || target < 0) System.Locomotion.Stand(slot, body.Position, dt);
            else if (IsThere(body.Position, target)) System.Locomotion.Stand(slot, Ctx.Survivors[target].Position, dt);
            else
            {
                Data.Minds[slot].Goal = Data.SurvivorGoals[target];
                System.Locomotion.MoveByPath(slot, Data.Minds[slot].ChaseSpeed, System.Tick, dt);
                // He never disappears; at worst he looks for another way.
                if (System.Locomotion.UpdateStuck(slot, dt)) Data.Minds[slot].StuckTime = 0f;
            }
        }

        private bool IsThere(Vector3 position, int target) =>
            HordeData.FlatDistance(position, Ctx.Survivors[target].Position) <= Ctx.Config.Boss.closestDistance;

        /// <summary>Always awake and on his way to somebody. A path that led nowhere has put him to rest.</summary>
        private void Follow(int slot, ref ZombieState body, int target)
        {
            if (target < 0)
            {
                body.TargetSurvivorId = -1;
                if (body.Mode != ZombieMode.Idle) Data.SetMode(slot, ZombieMode.Idle);
                return;
            }
            body.TargetSurvivorId = target;
            body.LastKnownPosition = Ctx.Survivors[target].Position;
            if (body.Mode != ZombieMode.Chase) Data.SetMode(slot, ZombieMode.Chase);
        }

        public override bool Raycast(int index, Vector3 origin, Vector3 dir, float maxDist, out float dist)
        {
            ref ZombieState body = ref Data.States[Data.Specials[index].Slot];
            _struck = BossSpeakers.RaycastWhole(origin, dir, maxDist, body.Position, body.Yaw, Ctx.Boss?.OpenSpeaker ?? 0, out dist);
            return _struck >= 0;
        }

        public override int FilterDamage(int index, in DamageInfo info)
        {
            if (info.Zone != HitZone.Part || Ctx.Boss == null) return 0;
            int speaker = _struck >= 0 ? _struck : Ctx.Boss.OpenSpeaker;
            _struck = -1;
            int health = Data.States[Data.Specials[index].Slot].Health, lost = Ctx.Boss.HitSpeaker(speaker, info, out bool killed);
            System.Emit(GameplayEventType.SpecialPartHit, index, info.SourceId, info.Point, info.Direction, lost);
            if (!killed) return 0;
            Data.Specials[index].Countered = true;
            return health;
        }
    }
}
