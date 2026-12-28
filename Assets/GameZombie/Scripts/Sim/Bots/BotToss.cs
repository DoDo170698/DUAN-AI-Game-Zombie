using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>
    /// What a bot does with something to throw. A grenade or a bottle goes to where most of those who come run together,
    /// firecrackers away from the team and still into their ears. One at a time is enough for everybody.
    /// </summary>
    internal sealed class BotToss
    {
        private const int Directions = 12;
        /// <summary>To turn and to raise the hand. After that it puts the thing away again.</summary>
        private const float MostSeconds = 2f, RaisedSeconds = 0.25f;
        private const float AimTolerance = 3f, ReachShare = 0.8f, EarShare = 0.8f, Miss = 2.5f, FlightSeconds = 0.9f;
        /// <summary>Steps of the hand from high up to down before the feet.</summary>
        private const float HighestPitch = -35f, LowestPitch = 20f, PitchStep = 5f;

        private readonly BotSquad _squad;
        private readonly BotConfig _config;
        private readonly int _id;
        private float _left, _raised, _yaw, _pitch;

        public BotToss(BotSquad squad, BotConfig config, int id)
        {
            _squad = squad;
            _config = config;
            _id = id;
        }

        /// <summary>The hand is up.</summary>
        public bool Busy => _left > 0f;

        public void Decide(IMatchView view, in SurvivorState self, float nearestChaser)
        {
            if (Busy || self.Throwables <= 0 || self.Life != LifeState.Healthy || self.Action != HoldAction.None ||
                nearestChaser <= _config.botTossClearRange || view.Match.Tick < _squad.Board.NextToss) return;
            int hunters = BotCardUse.Hunters(view);
            bool cracker = self.Throwable == GearKind.Firecracker;
            if (hunters < (cracker ? _config.botCrackerZombies : _config.botTossZombies)) return;
            if (!(cracker ? FindFarCorner(view, self) : FindCrowd(view, self))) return;
            _left = MostSeconds;
            _raised = 0f;
            _squad.Board.NextToss = view.Match.Tick + SimTime.ToTicks(_config.botTossInterval);
        }

        /// <summary>Turns there with the hand up, and lets go.</summary>
        public CommandButtons Throw(in SurvivorState self, BotGunner gunner, float dt)
        {
            _left -= dt;
            _raised += dt;
            if (self.Life != LifeState.Healthy || self.Throwables <= 0 || self.Action != HoldAction.None) _left = 0f;
            // Any other use of the hands takes it down without a throw.
            if (!Busy) return CommandButtons.Throw | CommandButtons.Aim;
            gunner.LookToward(_yaw, _pitch, dt);
            bool there = Mathf.Abs(Mathf.DeltaAngle(gunner.Yaw, _yaw)) <= AimTolerance && Mathf.Abs(gunner.Pitch - _pitch) <= AimTolerance;
            if (!there || _raised < RaisedSeconds) return CommandButtons.Throw;
            _left = 0f;
            return CommandButtons.None;
        }

        private bool FindCrowd(IMatchView view, in SurvivorState self)
        {
            GearConfig gear = view.Config.Gear;
            bool grenade = self.Throwable == GearKind.Grenade;
            float radius = (grenade ? gear.grenadeRadius : gear.fireRadius) * ReachShare;
            int most = _config.botTossZombies - 1, middle = -1;
            for (int slot = 0; slot < view.Zombies.Capacity; slot++)
            {
                ref readonly ZombieState zombie = ref view.Zombies.Get(slot);
                if (!Hunts(zombie)) continue;
                float distance = HordeData.FlatDistance(zombie.Position, self.Position);
                if (distance <= _config.botTossClearRange || distance > _config.botTossRange) continue;
                int count = HuntersAround(view, zombie.Position, radius);
                if (count <= most) continue;
                most = count;
                middle = slot;
            }
            if (middle < 0) return false;
            // They do not wait for it.
            ref readonly ZombieState first = ref view.Zombies.Get(middle);
            Vector3 way = view.Survivor(first.TargetSurvivorId).Position - first.Position;
            way.y = 0f;
            float ahead = Mathf.Min(first.Speed * (FlightSeconds + (grenade ? gear.grenadeFuse : 0f)), Mathf.Max(0f, way.magnitude - _config.botTossClearRange));
            return FindHand(view, self, first.Position + way.normalized * ahead);
        }

        /// <summary>The height of the hand at which it comes down there.</summary>
        private bool FindHand(IMatchView view, in SurvivorState self, Vector3 place)
        {
            _yaw = Mathf.Atan2(place.x - self.Position.x, place.z - self.Position.z) * Mathf.Rad2Deg;
            float best = Miss;
            bool found = false;
            for (float pitch = HighestPitch; pitch <= LowestPitch; pitch += PitchStep)
            {
                Vector3 landing = Landing(view, self, _yaw, pitch);
                float miss = Vector3.Distance(landing, place);
                if (miss >= best || NearestMate(view, landing) < _config.botTossClearRange) continue;
                best = miss;
                _pitch = pitch;
                found = true;
            }
            return found;
        }

        private bool FindFarCorner(IMatchView view, in SurvivorState self)
        {
            Vector3 middle = Vector3.zero;
            int count = 0;
            for (int slot = 0; slot < view.Zombies.Capacity; slot++)
            {
                ref readonly ZombieState zombie = ref view.Zombies.Get(slot);
                if (!Hunts(zombie)) continue;
                middle += zombie.Position;
                count++;
            }
            middle /= Mathf.Max(1, count);
            float best = float.MinValue;
            for (int i = 0; i < Directions * 2; i++)
            {
                float yaw = i * 360f / Directions, pitch = i < Directions ? 0f : HighestPitch * 0.5f;
                Vector3 landing = Landing(view, self, yaw, pitch);
                float ears = HordeData.FlatDistance(landing, middle), mate = NearestMate(view, landing);
                if (mate < _config.botLidClearRange || ears > view.Config.Gear.crackerRadius * EarShare) continue;
                float score = mate - 0.1f * ears;
                if (score <= best) continue;
                (best, _yaw, _pitch) = (score, yaw, pitch);
            }
            return best > float.MinValue;
        }

        private Vector3 Landing(IMatchView view, in SurvivorState self, float yaw, float pitch)
        {
            GearConfig gear = view.Config.Gear;
            ThrowPath.Trace(_squad.World, ThrowPath.Hand(self, yaw, view.Config.Survivor), ThrowPath.Velocity(yaw, pitch, gear), gear.throwGravity, null, out Vector3 landing, out _);
            return landing;
        }

        private static bool Hunts(in ZombieState zombie) => zombie.Mode != ZombieMode.Inactive && zombie.TargetSurvivorId >= 0;

        private static int HuntersAround(IMatchView view, Vector3 point, float radius)
        {
            int count = 0;
            for (int slot = 0; slot < view.Zombies.Capacity; slot++)
                if (Hunts(view.Zombies.Get(slot)) && (view.Zombies.Get(slot).Position - point).sqrMagnitude <= radius * radius) count++;
            return count;
        }

        private static float NearestMate(IMatchView view, Vector3 point)
        {
            float nearest = float.MaxValue;
            for (int id = 0; id < view.SurvivorCount; id++)
                if (view.Survivor(id).Life != LifeState.Dead) nearest = Mathf.Min(nearest, HordeData.FlatDistance(view.Survivor(id).Position, point));
            return nearest;
        }
    }
}
