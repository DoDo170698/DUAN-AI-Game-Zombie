using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>Walks one bot along paths: finds them again when the goal moves or the bot gets stuck.</summary>
    internal sealed class BotMover
    {
        private const float CornerDistance = 0.35f, GoalMoved = 1f;
        private const float MinRepathSeconds = 0.4f, MaxRepathSeconds = 2f, NudgeSeconds = 0.5f;

        private readonly INavQuery _nav;
        private readonly BotConfig _config;
        private readonly Vector3[] _corners = new Vector3[32];
        private int _count, _corner;
        private float _pathAge, _stuckTime, _nudgeLeft;
        private Vector3 _goal, _pathGoal, _stuckAnchor, _nudge;
        private bool _hasGoal, _hasPath;
        private float _stopDistance;

        public BotMover(INavQuery nav, BotConfig config)
        {
            _nav = nav;
            _config = config;
        }

        public bool Moving => _hasGoal;

        public void GoTo(Vector3 goal, float stopDistance)
        {
            _goal = goal;
            _stopDistance = stopDistance;
            _hasGoal = true;
        }

        public void Stop()
        {
            _hasGoal = _hasPath = false;
            _stuckTime = _nudgeLeft = 0f;
        }

        /// <summary>Flat unit direction to walk in, or zero. Stops by itself on arrival.</summary>
        public Vector3 Tick(Vector3 position, float dt, ref SimRandom random)
        {
            if (!_hasGoal) return Vector3.zero;
            if (Flat(_goal - position).magnitude <= _stopDistance && Mathf.Abs(_goal.y - position.y) < 2f)
            {
                Stop();
                return Vector3.zero;
            }

            _pathAge += dt;
            bool moved = (_goal - _pathGoal).sqrMagnitude > GoalMoved * GoalMoved;
            if (!_hasPath || (moved && _pathAge >= MinRepathSeconds) || _pathAge >= MaxRepathSeconds) FindPath(position);
            WatchProgress(position, dt, ref random);
            if (_nudgeLeft > 0f)
            {
                _nudgeLeft -= dt;
                return _nudge;
            }
            while (_corner < _count - 1 && Flat(_corners[_corner] - position).magnitude < CornerDistance) _corner++;
            Vector3 way = _corner < _count ? Flat(_corners[_corner] - position) : Vector3.zero;
            if (way.magnitude > 0.05f) return way.normalized;
            // The end of an incomplete path: as close as it gets.
            _hasPath = _pathAge < MinRepathSeconds;
            return Vector3.zero;
        }

        private void FindPath(Vector3 position)
        {
            _hasPath = true;
            _pathAge = 0f;
            _pathGoal = _goal;
            _corner = 1;
            _count = 0;
            if (!_nav.TrySample(position, 2f, out Vector3 from) || !_nav.TrySample(_goal, 3f, out Vector3 to)) return;
            if (!_nav.TryPath(from, to, _corners, out _count, out _)) _count = 0;
        }

        private void WatchProgress(Vector3 position, float dt, ref SimRandom random)
        {
            if (Flat(position - _stuckAnchor).magnitude >= _config.botStuckMoveThreshold)
            {
                _stuckAnchor = position;
                _stuckTime = 0f;
                return;
            }
            _stuckTime += dt;
            if (_stuckTime < _config.botStuckSeconds) return;
            _stuckTime = 0f;
            _hasPath = false;
            float angle = random.Range(0f, 2f * Mathf.PI);
            _nudge = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            _nudgeLeft = NudgeSeconds;
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
