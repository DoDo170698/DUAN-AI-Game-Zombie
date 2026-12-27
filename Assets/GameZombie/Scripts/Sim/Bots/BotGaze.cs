using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>
    /// Where a bot looks while it has nothing to shoot at and nowhere to go: to where those who hunt will come from, else along
    /// the way onwards and over its own share of the surroundings. Never for long at something right in front of its face.
    /// </summary>
    internal sealed class BotGaze
    {
        private const int Directions = 24;
        private const float ShareAngle = 75f, WayStep = 1.5f, WayLength = 18f, CheckSeconds = 0.5f, AlertSeconds = 1f;
        private const float LookLevel = 1.3f, MateNear = 1.2f, MateFar = 8f;
        /// <summary>Degrees between one look and the next.</summary>
        private const float Another = 20f;
        /// <summary>Metres: so much of the way of a hunter has to lie open, and so far a bot steps out for it.</summary>
        private const float OpenWay = 5f, StepOut = 4f;
        /// <summary>How often it looks along the way onwards instead of over its own share.</summary>
        private const float OnwardsChance = 0.3f;

        private readonly BotSquad _squad;
        private readonly BotConfig _config;
        private readonly int _id;
        private readonly Vector3[] _corners = new Vector3[64];
        private readonly float[] _free = new float[Directions];
        private SimRandom _random;
        private float _yaw;
        /// <summary>The way to the hunter in even steps, and how far along it the bot can see.</summary>
        private readonly Vector3[] _wayAhead = new Vector3[16];
        private int _wayPoints;
        private float _seen = float.MaxValue;
        private uint _until, _nextCheck;
        private bool _around;
        /// <summary>It only knows of them by the bell, which is no reason to leave its place.</summary>
        private bool _told;

        public BotGaze(BotSquad squad, BotConfig config, int id)
        {
            _squad = squad;
            _config = config;
            _id = id;
            // Not the numbers of the brain, which decide about its shots.
            _random = new SimRandom(squad.Seed, RandomStream.Bot, (uint)id + 100u);
        }

        /// <summary>It sees those who hunt coming, or the corner they will come around.</summary>
        public bool Alert { get; private set; }

        /// <summary>
        /// Somebody hunts and will only be seen a few steps away, because a corner is in between: the first place on the way there from
        /// which a good piece of that way lies open. Not further than a few steps, and not where another one stands.
        /// </summary>
        public bool TryStepOut(IMatchView view, in SurvivorState self, Vector3 anchor, out Vector3 place)
        {
            place = default;
            if (!Alert || _told || _seen >= OpenWay || _wayPoints < 2) return false;
            for (int i = 1; i < _wayPoints; i++)
            {
                Vector3 point = _wayAhead[i];
                if (HordeData.FlatDistance(point, anchor) > _config.botFollowMax || i * WayStep > StepOut) return false;
                int far = Mathf.Min(_wayPoints - 1, i + Mathf.CeilToInt(OpenWay / WayStep));
                if (!_squad.World.HasLineOfSight(point + Vector3.up * LookLevel, _wayAhead[far] + Vector3.up * LookLevel) || IsTaken(view, point)) continue;
                place = point;
                return true;
            }
            return false;
        }

        private bool IsTaken(IMatchView view, Vector3 point)
        {
            for (int id = 0; id < view.SurvivorCount; id++)
                if (id != _id && view.Survivor(id).Life != LifeState.Dead && HordeData.FlatDistance(view.Survivor(id).Position, point) < _config.botPersonalSpace) return true;
            return false;
        }

        /// <param name="share">The middle of what this bot looks after.</param>
        public float Yaw(IMatchView view, in SurvivorState self, float share)
        {
            uint now = view.Match.Tick;
            if (now < _until && now < _nextCheck) return _yaw;
            Vector3 eye = SurvivorGeometry.EyePosition(self, view.Config.Survivor);
            bool due = now >= _until;
            _nextCheck = now + SimTime.ToTicks(CheckSeconds);
            // Something new, or it has moved and now has a wall before its eyes.
            bool hunted = TryFindHunter(view, self.Position, out Vector3 hunter);
            if (hunted || BotCardUse.TryHearBell(view, _id, out hunter))
            {
                due |= hunted && _told;
                _told = !hunted;
                if (due || !Alert) Alert = TryLookAlong(self.Position, eye, hunter, out _yaw);
                if (Alert)
                {
                    if (due) _until = now + SimTime.ToTicks(AlertSeconds);
                    return _yaw;
                }
            }
            else if (Alert)
            {
                Alert = false;
                due = true;
            }
            if (!due && Free(eye, _yaw) >= _config.botGazeNear) return _yaw;
            _until = now + SimTime.ToTicks(_random.Range(_config.botGazeMinSeconds, _config.botGazeMaxSeconds));
            if (view.Match.Phase == MatchPhase.SafeRoom) _yaw = InRoom(view, self, eye);
            else
            {
                float before = _yaw;
                if (_random.Value01() >= OnwardsChance || !TryLookOnwards(view, self.Position, eye) || Mathf.Abs(Mathf.DeltaAngle(before, _yaw)) < Another)
                {
                    _yaw = before;
                    _yaw = Open(eye, share, ShareAngle);
                }
            }
            return _yaw;
        }

        /// <summary>To a place; with a wall right before its eyes, to where somebody from there will appear.</summary>
        public float Toward(IMatchView view, in SurvivorState self, Vector3 place)
        {
            float straight = YawOf(place - self.Position);
            uint now = view.Match.Tick;
            if (now >= _nextCheck)
            {
                _nextCheck = now + SimTime.ToTicks(CheckSeconds);
                Vector3 eye = SurvivorGeometry.EyePosition(self, view.Config.Survivor);
                _around = HordeData.FlatDistance(place, self.Position) > _config.botGazeNear && Free(eye, straight) < _config.botGazeNear;
                if (_around && !TryLookAlong(self.Position, eye, place, out _yaw)) _yaw = Past(eye, straight);
            }
            return _around ? _yaw : straight;
        }

        private bool TryFindHunter(IMatchView view, Vector3 position, out Vector3 hunter)
        {
            hunter = default;
            float best = _config.botAlertRange * _config.botAlertRange;
            bool found = false;
            for (int slot = 0; slot < view.Zombies.Capacity; slot++)
            {
                ref readonly ZombieState zombie = ref view.Zombies.Get(slot);
                if (zombie.Mode == ZombieMode.Inactive || zombie.TargetSurvivorId < 0 && zombie.Mode != ZombieMode.Investigate) continue;
                if (_squad.Board.Stances[slot] != BotStance.Ordinary) continue;
                float distance = (zombie.Position - position).sqrMagnitude;
                if (distance >= best) continue;
                best = distance;
                hunter = zombie.Position;
                found = true;
            }
            return found;
        }

        private bool TryLookOnwards(IMatchView view, Vector3 position, Vector3 eye)
        {
            Vector3 forward = RouteGuide.DirectionAt(view.Level.Route, position);
            return forward != Vector3.zero && _squad.Nav.TrySample(position + forward * WayLength * 0.7f, 4f, out Vector3 ahead) &&
                   TryLookAlong(position, eye, ahead, out _yaw);
        }

        /// <summary>To the last point of the way there that it can see. Whoever comes from there appears at that point.</summary>
        private bool TryLookAlong(Vector3 position, Vector3 eye, Vector3 goal, out float yaw)
        {
            yaw = _yaw;
            if (!_squad.Nav.TrySample(position, 2f, out Vector3 start) || !_squad.Nav.TryPath(start, goal, _corners, out int count, out bool complete) || !complete) return false;
            float left = WayLength;
            Vector3 seen = position;
            _wayPoints = 0;
            for (int i = 1; i < count && left > 0f; i++)
            {
                Vector3 step = _corners[i] - _corners[i - 1];
                float length = Mathf.Min(step.magnitude, left);
                left -= length;
                if (length < 0.01f) continue;
                step = step.normalized;
                for (float along = Mathf.Min(WayStep, length); ; along = Mathf.Min(along + WayStep, length))
                {
                    Vector3 point = _corners[i - 1] + step * along;
                    if (_squad.World.HasLineOfSight(eye, point + Vector3.up * LookLevel)) seen = point;
                    if (_wayPoints < _wayAhead.Length) _wayAhead[_wayPoints++] = point;
                    if (along >= length) break;
                }
            }
            _seen = HordeData.FlatDistance(seen, position);
            if (_seen < 0.3f) return false;
            yaw = YawOf(seen - position);
            if (Free(eye, yaw) < _config.botGazeNear) yaw = Past(eye, yaw);
            return true;
        }

        /// <summary>At the others and the door, not at the shelves.</summary>
        private float InRoom(IMatchView view, in SurvivorState self, Vector3 eye)
        {
            int start = _random.Range(0, view.SurvivorCount + 1);
            for (int i = 0; i <= view.SurvivorCount; i++)
            {
                int id = (start + i) % (view.SurvivorCount + 1);
                Vector3 point = id == view.SurvivorCount ? view.Level.Exit.Door : view.Survivor(id).Position;
                if (id == _id || id < view.SurvivorCount && view.Survivor(id).Life == LifeState.Dead) continue;
                float distance = HordeData.FlatDistance(point, self.Position), yaw = YawOf(point - self.Position);
                if (Mathf.Abs(Mathf.DeltaAngle(yaw, _yaw)) < Another) continue;
                if (distance >= MateNear && distance <= MateFar && Free(eye, yaw) >= _config.botGazeNear) return yaw;
            }
            return Open(eye, YawOf(view.Level.Exit.Door - self.Position), 180f);
        }

        /// <summary>
        /// Another direction of its share, the more likely the further it can see there. Without any, one of all the others, and in
        /// a hole the most open one.
        /// </summary>
        private float Open(Vector3 eye, float share, float halfAngle)
        {
            float longest = -1f, best = share;
            for (int i = 0; i < Directions; i++)
            {
                float offset = i * (360f / Directions) - 180f;
                _free[i] = Free(eye, share + offset);
                if (_free[i] < longest || _free[i] == longest && Mathf.Abs(offset) >= Mathf.Abs(Mathf.DeltaAngle(share, best))) continue;
                longest = _free[i];
                best = share + offset;
            }
            if (TryRoll(share, halfAngle, out float yaw) || halfAngle < 180f && TryRoll(share, 180f, out yaw)) return yaw;
            return best;
        }

        private bool TryRoll(float share, float halfAngle, out float yaw)
        {
            float total = 0f;
            for (int i = 0; i < Directions; i++) total += Weight(i, share, halfAngle);
            yaw = share;
            // Not a slit of a metre while there is a whole street on the other side.
            if (total < 4f) return false;
            float roll = _random.Value01() * total;
            for (int i = 0; i < Directions; i++)
            {
                float weight = Weight(i, share, halfAngle);
                if (weight <= 0f) continue;
                yaw = share + i * (360f / Directions) - 180f;
                roll -= weight;
                if (roll < 0f) break;
            }
            return true;
        }

        private float Weight(int direction, float share, float halfAngle)
        {
            float offset = direction * (360f / Directions) - 180f, open = _free[direction] - _config.botGazeNear;
            return open <= 0f || Mathf.Abs(offset) > halfAngle || Mathf.Abs(Mathf.DeltaAngle(share + offset, _yaw)) < Another ? 0f : open * open;
        }

        /// <summary>The direction nearest to one that has a wall in it.</summary>
        private float Past(Vector3 eye, float yaw)
        {
            for (int i = 1; i <= Directions / 2; i++)
                for (int side = -1; side <= 1; side += 2)
                {
                    float past = yaw + side * i * (360f / Directions);
                    if (Free(eye, past) >= _config.botGazeNear + 1f) return past;
                }
            return Open(eye, yaw, 180f);
        }

        private float Free(Vector3 eye, float yaw) =>
            _squad.World.Raycast(eye, new Vector3(Mathf.Sin(yaw * Mathf.Deg2Rad), 0f, Mathf.Cos(yaw * Mathf.Deg2Rad)), _config.botGazeFar, out WorldHit hit) ? hit.Distance : _config.botGazeFar;

        private static float YawOf(Vector3 direction) => Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
    }
}
