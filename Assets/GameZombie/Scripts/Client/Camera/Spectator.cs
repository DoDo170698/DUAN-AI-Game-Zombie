using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>Decides whose eyes the camera uses after the player died (04-ui-spec.md section 3.6). Reads only.</summary>
    internal sealed class Spectator
    {
        private const float DeathScreenSeconds = 1.5f, IgnoreInputSeconds = 0.5f, HoldSeconds = 1f;

        private readonly int _playerId;
        private readonly bool _always;
        private float _since, _watchedDeadFor;

        /// <param name="always">Six bots play and nobody is at the keyboard.</param>
        public Spectator(int playerId, bool always)
        {
            _playerId = playerId;
            _always = always;
            WatchedId = playerId;
        }

        public int WatchedId { get; private set; }
        public bool Active { get; private set; }
        public float DeadFor { get; private set; }

        /// <param name="step">+1 for the next teammate, -1 for the one before, 0 to stay.</param>
        public void Update(IMatchView view, float dt, int step)
        {
            if (!_always && view.Survivor(_playerId).Life != LifeState.Dead) return;
            if (!Active)
            {
                DeadFor += dt;
                if (!_always && DeadFor < DeathScreenSeconds) return;
                int first = _always && view.Survivor(_playerId).Life == LifeState.Healthy ? _playerId : Nearest(view);
                if (first < 0) return;
                Active = true;
                WatchedId = first;
                return;
            }
            _since += dt;
            if (view.Survivor(WatchedId).Life == LifeState.Dead)
            {
                _watchedDeadFor += dt;
                int next = _watchedDeadFor >= HoldSeconds ? Nearest(view) : -1;
                if (next >= 0) Watch(next);
            }
            else if (step != 0 && _since >= IgnoreInputSeconds) Watch(Neighbour(view, step));
        }

        private void Watch(int id)
        {
            WatchedId = id;
            _watchedDeadFor = 0f;
        }

        private int Neighbour(IMatchView view, int step)
        {
            for (int i = 1; i < view.SurvivorCount; i++)
            {
                int id = (WatchedId + step * i + view.SurvivorCount * i) % view.SurvivorCount;
                if (view.Survivor(id).Life != LifeState.Dead) return id;
            }
            return WatchedId;
        }

        /// <summary>The nearest healthy survivor, or the nearest downed one, or -1.</summary>
        private int Nearest(IMatchView view)
        {
            Vector3 from = view.Survivor(WatchedId).Position;
            int best = -1;
            float bestScore = float.MaxValue;
            for (int id = 0; id < view.SurvivorCount; id++)
            {
                ref readonly SurvivorState s = ref view.Survivor(id);
                if (s.Life == LifeState.Dead) continue;
                float score = Vector3.Distance(from, s.Position) + (s.Life == LifeState.Downed ? 10000f : 0f);
                if (score >= bestScore) continue;
                bestScore = score;
                best = id;
            }
            return best;
        }
    }
}
