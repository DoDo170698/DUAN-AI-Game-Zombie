using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>
    /// C03 in the hands of a bot. When many are on their way and none has arrived, it throws the lid as far from the team as it
    /// can and still into their ears.
    /// </summary>
    internal sealed class BotLid
    {
        private const int Directions = 12;
        /// <summary>To turn and to hold the key. After that something is in the way.</summary>
        private const float MostSeconds = 2f;
        private const float AimTolerance = 6f, EarShare = 0.8f, ComingWithin = 45f, HeadedForUs = 20f;

        private readonly BotSquad _squad;
        private readonly BotConfig _config;
        private readonly int _id;
        private float _left, _yaw;

        public BotLid(BotSquad squad, BotConfig config, int id)
        {
            _squad = squad;
            _config = config;
            _id = id;
        }

        /// <summary>Both hands are at it.</summary>
        public bool Busy => _left > 0f;

        public void Decide(IMatchView view, in SurvivorState self, float nearestChaser)
        {
            if (Busy || !CardRules.Has(view, _id, CardId.C03) || self.Life != LifeState.Healthy || self.Action != HoldAction.None ||
                nearestChaser <= _config.botLidClearRange || view.Cards.Hand(_id).LidCooldownLeft > 0f || SomebodyElseThrows(view)) return;
            if (FindHorde(view, self.Position, out Vector3 horde) && FindWay(view, horde, out _yaw)) _left = MostSeconds;
        }

        /// <summary>Turns there and holds the key until the lid is in the air.</summary>
        public CommandButtons Throw(IMatchView view, in SurvivorState self, BotGunner gunner, float dt)
        {
            _left -= dt;
            if (self.Life != LifeState.Healthy || view.Cards.Hand(_id).LidCooldownLeft > 0f) _left = 0f;
            if (!Busy) return CommandButtons.None;
            gunner.LookToward(_yaw, 0f, dt);
            return Mathf.Abs(Mathf.DeltaAngle(gunner.Yaw, _yaw)) <= AimTolerance ? CommandButtons.Shove : CommandButtons.None;
        }

        /// <summary>One lid at a time is enough. Of two bots that could throw now the first does.</summary>
        private bool SomebodyElseThrows(IMatchView view)
        {
            float fresh = view.Config.Cards.lidCooldown - view.Config.Cards.lidRingSeconds - MostSeconds;
            for (int id = 0; id < view.SurvivorCount; id++)
            {
                if (id == _id || !CardRules.Has(view, id, CardId.C03)) continue;
                float left = view.Cards.Hand(id).LidCooldownLeft;
                ref readonly SurvivorState other = ref view.Survivor(id);
                if (left > fresh || (id < _id && left <= 0f && !other.IsHuman && other.Life == LifeState.Healthy && other.Action == HoldAction.None)) return true;
            }
            return false;
        }

        /// <summary>The middle of those who are on their way here and have seen nobody yet.</summary>
        private bool FindHorde(IMatchView view, Vector3 here, out Vector3 middle)
        {
            middle = Vector3.zero;
            int count = 0;
            for (int slot = 0; slot < view.Zombies.Capacity; slot++)
            {
                ref readonly ZombieState zombie = ref view.Zombies.Get(slot);
                if (zombie.Mode != ZombieMode.Investigate || HordeData.FlatDistance(zombie.LastKnownPosition, here) > HeadedForUs) continue;
                float distance = HordeData.FlatDistance(zombie.Position, here);
                if (distance > ComingWithin || distance < _config.botLidClearRange) continue;
                middle += zombie.Position;
                count++;
            }
            if (count < _config.botLidZombies) return false;
            middle /= count;
            return true;
        }

        private bool FindWay(IMatchView view, Vector3 horde, out float yaw)
        {
            yaw = 0f;
            float best = float.MinValue;
            for (int i = 0; i < Directions; i++)
            {
                float candidate = i * 360f / Directions;
                Vector3 landing = LidSystem.LandingPoint(view, _squad.World, _squad.Nav, _id, candidate, 0f);
                float ears = HordeData.FlatDistance(landing, horde), mate = NearestMate(view, landing);
                if (mate < _config.botLidClearRange || ears > view.Config.Cards.lidNoiseRadius * EarShare) continue;
                // Of two places as far from the team, the one nearer to them.
                float score = mate - 0.1f * ears;
                if (score <= best) continue;
                best = score;
                yaw = candidate;
            }
            return best > float.MinValue;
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
