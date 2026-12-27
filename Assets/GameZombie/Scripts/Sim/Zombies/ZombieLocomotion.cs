using System;
using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>Path requests, steering, separation and stuck detection for the whole horde.</summary>
    internal sealed class ZombieLocomotion
    {
        private const int GridSize = 256;
        private const int MaxNeighbours = 8;
        private const float CornerReached = 0.45f;
        /// <summary>So far around a corner it goes when the wall is still in the way, and that near counts as there.</summary>
        private const float AroundCorner = 0.25f, AtTheSpot = 0.1f;
        /// <summary>A step of that length shows whether a wall lets it slide along: then it gets ahead at least so far.</summary>
        private const float Feeler = 0.4f, LeastHeadway = 0.1f;
        /// <summary>One that has stood for that long without its corner in sight looks for another way.</summary>
        private const float Patience = 0.5f;
        private const float LineCheckInterval = 0.2f;
        private const float SeparationSpeed = 3f;
        private const float KnockbackSpeed = 10f;
        private const float NoPathIgnoreSeconds = 3f;
        /// <summary>Half the width of the stream where there is room for it.</summary>
        private const float LaneWidth = 2.5f;
        private const float LaneLookAhead = 4f;
        /// <summary>This close to the goal everybody heads straight for it.</summary>
        private const float LaneEnd = 3f;
        private const float LaneInterval = 0.3f;

        private readonly HordeData _data;
        private readonly SimContext _ctx;
        private readonly TechConfig _tech;
        private readonly PathBudget _budget;
        private readonly NavRegions _regions;
        private readonly Vector3[] _corners = new Vector3[HordeData.Capacity * HordeData.MaxCorners];
        private readonly Vector3[] _buffer;
        private readonly int[] _gridHead = new int[GridSize];
        private readonly int[] _gridNext = new int[HordeData.Capacity];
        private readonly float _spacing;

        public ZombieLocomotion(HordeData data, NavRegions regions, PathBudget budget, Vector3[] cornerBuffer)
        {
            _data = data;
            _ctx = data.Ctx;
            _tech = data.Tech;
            _regions = regions;
            _budget = budget;
            _buffer = cornerBuffer;
            _spacing = Mathf.Max(0.05f, _tech.zombieSeparationRadius * 2f);
        }

        /// <summary>Serves the longest-waiting requests until the tick's budget is spent.</summary>
        public void ServePathQueue(uint tick)
        {
            while (_budget.Left > 0)
            {
                int oldest = -1;
                uint oldestAge = 0;
                for (int slot = 0; slot < HordeData.Capacity; slot++)
                {
                    ref ZombieMind mind = ref _data.Minds[slot];
                    if (!_data.IsAlive(slot) || (!mind.WaitingForPath && mind.Region != NavRegions.Pending)) continue;
                    uint age = tick - mind.WaitingSince + 1;
                    if (age <= oldestAge) continue;
                    oldestAge = age;
                    oldest = slot;
                }
                if (oldest < 0) return;
                if (_data.Minds[oldest].Region == NavRegions.Pending)
                {
                    if (!_regions.CanLookUp) return;
                    _data.Minds[oldest].Region = _regions.LookUp(_data.States[oldest].Position);
                }
                else FindPath(oldest);
            }
        }

        private void FindPath(int slot)
        {
            ref ZombieMind mind = ref _data.Minds[slot];
            _budget.Spend();
            mind.WaitingForPath = false;
            mind.ForcePath = false;
            bool found = _ctx.Nav.TryPath(_data.States[slot].Position, mind.Goal, _buffer, out int count, out bool complete);
            if (!found || !complete || count == 0)
            {
                // Unreachable: forget it for a moment instead of pressing against a wall.
                mind.HasPath = false;
                mind.IgnoreLeft = NoPathIgnoreSeconds;
                _data.Rest(slot);
                return;
            }
            Array.Copy(_buffer, 0, _corners, slot * HordeData.MaxCorners, count);
            if (count > 1)
            {
                // The path starts at the zombie, which may already be off the centre line.
                Vector3 position = _data.States[slot].Position, start = position - Right(position, _buffer[1]) * LaneOffset(mind, position, _buffer[1]);
                bool sameWay = LineIsClear(position, start) && LineIsClear(start, _buffer[1]) &&
                    (count == 2 || Turn(position, _buffer[1], _buffer[2]) * Turn(start, _buffer[1], _buffer[2]) > 0f);
                _corners[slot * HordeData.MaxCorners] = sameWay ? start : position;
            }
            mind.PathCount = count;
            mind.PathIndex = count > 1 ? 1 : 0;
            mind.LaneLeft = 0f;
            mind.PathGoal = mind.Goal;
            mind.HasPath = true;
        }

        public void RebuildGrid()
        {
            Array.Fill(_gridHead, -1);
            for (int slot = 0; slot < HordeData.Capacity; slot++)
            {
                if (!_data.IsAlive(slot)) continue;
                int cell = Cell(_data.States[slot].Position);
                _gridNext[slot] = _gridHead[cell];
                _gridHead[cell] = slot;
            }
        }

        /// <summary>Follows a searched path to the goal, or the straight line when nothing is in the way.</summary>
        public void MoveByPath(int slot, float speed, uint tick, float dt)
        {
            ref ZombieMind mind = ref _data.Minds[slot];
            Vector3 position = _data.States[slot].Position;
            mind.LineCheckLeft -= dt;
            float drift = (mind.Goal - mind.PathGoal).sqrMagnitude;
            bool direct = mind.HasPath && mind.PathCount == 1;
            float tolerance = Mathf.Max(1f, 0.15f * HordeData.FlatDistance(position, mind.Goal));
            if ((!mind.HasPath || mind.ForcePath || drift > tolerance * tolerance) && mind.LineCheckLeft <= 0f && !mind.WaitingForPath)
            {
                mind.LineCheckLeft = LineCheckInterval;
                if (!mind.ForcePath && LineIsClear(position, mind.Goal))
                {
                    mind.PathCount = 1;
                    mind.PathIndex = 0;
                    mind.PathGoal = mind.Goal;
                    if (!mind.HasPath) mind.LaneFrom = position;
                    mind.HasPath = direct = true;
                    mind.LaneLeft = 0f;
                }
                else
                {
                    mind.WaitingForPath = true;
                    mind.WaitingSince = tick;
                }
            }
            if (!mind.HasPath)
            {
                Step(slot, Vector3.zero, 0f, dt);
                return;
            }
            if (direct) _corners[slot * HordeData.MaxCorners] = mind.Goal;
            // Once for every time it stands, and not for the crowd in a doorway.
            else if (mind.StuckTime >= Patience && mind.StuckTime < Patience + dt &&
                !LineIsClear(position, _corners[slot * HordeData.MaxCorners + mind.PathIndex])) mind.ForcePath = true;

            while (mind.PathIndex < mind.PathCount - 1 && PassedCorner(slot, position))
            {
                // At the corner but still behind it: the next leg would lead square into the wall, where nobody slides along.
                if (mind.PathIndex > 0 && !CanTurn(slot, position, out Vector3 around))
                {
                    if (!GetsAhead(position, around)) mind.ForcePath = true;
                    Step(slot, around - position, speed, dt);
                    return;
                }
                mind.PathIndex++;
                mind.LaneLeft = 0f;
            }
            Vector3 corner = _corners[slot * HordeData.MaxCorners + mind.PathIndex];
            if (mind.PathIndex == mind.PathCount - 1 && HordeData.FlatDistance(position, corner) <= LaneEnd)
            {
                mind.LaneFrom = position;
                mind.LaneLeft = 0f;
                Step(slot, corner - position, speed, dt);
                return;
            }
            mind.LaneLeft -= dt;
            if (mind.LaneLeft <= 0f)
            {
                // Not all in the same tick after a wave spawned.
                mind.LaneLeft = LaneInterval * (1f - 0.3f * Mathf.Abs(mind.Lane));
                PickLaneAim(slot, position, corner, direct);
            }
            Step(slot, mind.LaneAim - position, speed, dt);
        }

        /// <summary>
        /// A path hugs the inner side of every corner, so a horde on the same path would walk in single file. Each zombie
        /// heads for its own place across the open width instead, which shrinks to nothing in a narrow passage.
        /// </summary>
        private void PickLaneAim(int slot, Vector3 position, Vector3 corner, bool direct)
        {
            ref ZombieMind mind = ref _data.Minds[slot];
            Vector3 start = direct
                ? position - Right(position, corner) * LaneOffset(mind, position, corner)
                : _corners[slot * HordeData.MaxCorners + Mathf.Max(0, mind.PathIndex - 1)];
            float length = HordeData.FlatDistance(start, corner);
            mind.LaneAim = corner;
            if (length < 0.01f) return;
            Vector3 right = Right(start, corner);
            float along = Mathf.Clamp((position.x - start.x) * -right.z + (position.z - start.z) * right.x, 0f, length);
            float left = length - along, ahead = Mathf.Min(LaneLookAhead, left), width = LaneWidth;
            if (mind.PathIndex == mind.PathCount - 1)
            {
                width *= Mathf.Clamp01((left - LaneEnd) / LaneLookAhead);
                if (left < LaneEnd + LaneLookAhead) ahead = left;
            }
            mind.LaneFrom = Vector3.Lerp(start, corner, along / length);
            Vector3 centre = Vector3.Lerp(start, corner, (along + ahead) / length);

            // A wall on one side moves the whole stream to the other.
            float roomRight = Room(centre, right, 2f * width), roomLeft = Room(centre, -right, 2f * width);
            float rightEdge = Mathf.Min(roomRight, 2f * width - Mathf.Min(roomLeft, width));
            float leftEdge = Mathf.Min(roomLeft, 2f * width - Mathf.Min(roomRight, width));
            Vector3 aim = centre + right * Mathf.Lerp(-leftEdge, rightEdge, (mind.Lane + 1f) * 0.5f);
            if (LineIsClear(position, aim)) mind.LaneAim = aim;
            else if (LineIsClear(position, centre)) mind.LaneAim = centre;
            // The straight line was free from where the zombie stood then, not from its lane. And whoever cut a corner or was pushed
            // back behind it now stands in front of a wall.
            else if (direct || (slot == _data.Heavy ? !LineIsClear(position, corner) : !GetsAhead(position, corner))) mind.ForcePath = true;
        }

        /// <summary>Whether the next leg can begin here.</summary>
        /// <param name="around">Where it surely can: on the side of the corner that faces away from the wall.</param>
        private bool CanTurn(int slot, Vector3 position, out Vector3 around)
        {
            int at = slot * HordeData.MaxCorners + _data.Minds[slot].PathIndex;
            Vector3 leg = Along(_corners[at - 1], _corners[at]), away = leg - Along(_corners[at], _corners[at + 1]);
            around = _corners[at] + (away.sqrMagnitude > 0.01f ? away.normalized : leg) * AroundCorner;
            return LineIsClear(position, _corners[at + 1]) || HordeData.FlatDistance(position, around) < AtTheSpot;
        }

        /// <summary>Positive for a turn to one side, negative for one to the other.</summary>
        private static float Turn(Vector3 from, Vector3 corner, Vector3 to) =>
            (corner.x - from.x) * (to.z - corner.z) - (corner.z - from.z) * (to.x - corner.x);

        private static Vector3 Along(Vector3 from, Vector3 to)
        {
            Vector3 way = to - from;
            way.y = 0f;
            return way.normalized;
        }

        private bool GetsAhead(Vector3 from, Vector3 to)
        {
            Vector3 way = Along(from, to), moved = _ctx.Nav.MoveAlong(from, way * Feeler) - from;
            return moved.x * way.x + moved.z * way.z >= LeastHeadway;
        }

        private bool PassedCorner(int slot, Vector3 position)
        {
            int index = slot * HordeData.MaxCorners + _data.Minds[slot].PathIndex;
            Vector3 corner = _corners[index];
            if (HordeData.FlatDistance(position, corner) < CornerReached) return true;
            if (_data.Minds[slot].PathIndex == 0) return false;
            Vector3 right = Right(_corners[index - 1], corner), rest = corner - position;
            return rest.x * -right.z + rest.z * right.x < CornerReached && Mathf.Abs(rest.x * right.x + rest.z * right.z) < 2f * LaneWidth;
        }

        /// <summary>How far to the right of the centre line the zombie walks.</summary>
        private static float LaneOffset(in ZombieMind mind, Vector3 position, Vector3 toward)
        {
            if (!mind.HasPath) return 0f;
            Vector3 right = Right(mind.LaneFrom, toward), offset = position - mind.LaneFrom;
            return Mathf.Clamp(offset.x * right.x + offset.z * right.z, -LaneWidth, LaneWidth);
        }

        private static Vector3 Right(Vector3 from, Vector3 to)
        {
            float x = to.x - from.x, z = to.z - from.z, length = Mathf.Sqrt(x * x + z * z);
            return length < 0.01f ? Vector3.zero : new Vector3(z / length, 0f, -x / length);
        }

        private float Room(Vector3 from, Vector3 side, float most)
        {
            if (most <= 0f) return 0f;
            Vector3 offset = _ctx.Nav.MoveAlong(from, side * most) - from;
            return Mathf.Clamp(offset.x * side.x + offset.z * side.z, 0f, most);
        }

        /// <summary>Walks straight at the goal, sliding along edges. For short moves that need no search.</summary>
        public void MoveStraight(int slot, float speed, float dt) =>
            Step(slot, _data.Minds[slot].Goal - _data.States[slot].Position, speed, dt);

        public void Stand(int slot, Vector3 lookAt, float dt)
        {
            Step(slot, Vector3.zero, 0f, dt);
            Turn(slot, lookAt - _data.States[slot].Position, dt);
        }

        /// <summary>
        /// For one that stands like a statue: it neither walks nor turns nor minds the crowd, but a push moves it, and so does
        /// a survivor who walks into it.
        /// </summary>
        public void GiveWay(int slot, float dt)
        {
            ref ZombieState state = ref _data.States[slot];
            state.Speed = 0f;
            Vector3 push = Vector3.zero;
            PushOfSurvivors(state.Position, ref push);
            Vector3 displacement = Vector3.ClampMagnitude(push, SeparationSpeed * dt) + TakeKnockback(ref _data.Minds[slot], dt);
            if (displacement.sqrMagnitude > 1e-8f) state.Position = _ctx.Nav.MoveAlong(state.Position, displacement);
        }

        public void DropPath(int slot)
        {
            _data.Minds[slot].HasPath = false;
            _data.Minds[slot].WaitingForPath = false;
            _data.Minds[slot].ForcePath = false;
            _data.Minds[slot].LineCheckLeft = 0f;
        }

        private void Step(int slot, Vector3 toward, float targetSpeed, float dt)
        {
            ref ZombieState state = ref _data.States[slot];
            ref ZombieMind mind = ref _data.Minds[slot];
            toward.y = 0f;
            float distance = toward.magnitude;
            Vector3 direction = distance > 0.01f ? toward / distance : Vector3.zero;
            if (mind.SlowLeft > 0f) targetSpeed *= _data.Config.hitSlowMultiplier;
            if (mind.LitLeft > 0f) targetSpeed *= _ctx.Config.Cards.lampSlowScale;
            state.Speed = Mathf.MoveTowards(state.Speed, distance > 0.01f ? targetSpeed : 0f, _tech.zombieAcceleration * dt);
            if (distance > 0.01f) Turn(slot, direction, dt);

            Vector3 displacement = direction * Mathf.Min(state.Speed * dt, distance) + Separation(slot, state.Position, direction, dt);
            if (mind.KnockbackLeft != Vector3.zero) displacement += TakeKnockback(ref mind, dt);
            if (displacement.sqrMagnitude > 1e-8f) state.Position = _ctx.Nav.MoveAlong(state.Position, displacement);
        }

        private static Vector3 TakeKnockback(ref ZombieMind mind, float dt)
        {
            Vector3 knock = Vector3.ClampMagnitude(mind.KnockbackLeft, KnockbackSpeed * dt);
            mind.KnockbackLeft -= knock;
            return knock;
        }

        private void Turn(int slot, Vector3 direction, float dt)
        {
            if (direction.x * direction.x + direction.z * direction.z < 1e-6f) return;
            float wanted = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
            float speed = slot == _data.Heavy ? _ctx.Config.Boss.turnSpeedDeg : _tech.zombieTurnSpeedDeg;
            ref ZombieState state = ref _data.States[slot];
            state.Yaw = Mathf.Repeat(Mathf.MoveTowardsAngle(state.Yaw, wanted, speed * dt), 360f);
        }

        /// <param name="way">Where it wants to go.</param>
        private Vector3 Separation(int slot, Vector3 position, Vector3 way, float dt)
        {
            Vector3 push = Vector3.zero;
            if (slot == _data.Heavy) return push;
            int neighbours = 0;
            int cellX = Mathf.FloorToInt(position.x), cellZ = Mathf.FloorToInt(position.z);
            for (int x = -1; x <= 1 && neighbours < MaxNeighbours; x++)
            for (int z = -1; z <= 1 && neighbours < MaxNeighbours; z++)
                for (int other = _gridHead[Cell(cellX + x, cellZ + z)]; other >= 0 && neighbours < MaxNeighbours; other = _gridNext[other])
                {
                    if (other == slot || !Overlap(position, _data.States[other].Position, slot < other, out Vector3 away)) continue;
                    if (other != _data.Heavy) away *= 0.5f;
                    // It stands there for as long as somebody looks, at a corner if need be: the others are moved aside, not held up.
                    if (IsStatue(other)) away -= way * Mathf.Min(0f, away.x * way.x + away.z * way.z);
                    push += away;
                    neighbours++;
                }
            PushOfSurvivors(position, ref push);
            return Vector3.ClampMagnitude(push, SeparationSpeed * dt);
        }

        private bool IsStatue(int slot)
        {
            int special = _data.SpecialIndex[slot];
            return special >= 0 && _data.Specials[special].Kind == SpecialKind.Mannequin && _data.States[slot].Speed <= 0f;
        }

        private void PushOfSurvivors(Vector3 position, ref Vector3 push)
        {
            for (int id = 0; id < _ctx.Survivors.Length; id++)
                if (_ctx.Survivors[id].Life != LifeState.Dead &&
                    Overlap(position, _ctx.Survivors[id].Position, true, out Vector3 away)) push += away;
        }

        private bool Overlap(Vector3 position, Vector3 other, bool tieBreak, out Vector3 away)
        {
            away = position - other;
            bool sameFloor = Mathf.Abs(away.y) < _tech.zombieBodyHeight;
            away.y = 0f;
            float square = away.sqrMagnitude;
            if (!sameFloor || square >= _spacing * _spacing) return false;
            float distance = Mathf.Sqrt(square);
            away = distance > 0.001f ? away * ((_spacing - distance) / distance) : (tieBreak ? Vector3.left : Vector3.right) * _spacing;
            return true;
        }

        private bool LineIsClear(Vector3 from, Vector3 to) =>
            HordeData.FlatDistance(_ctx.Nav.MoveAlong(from, to - from), to) < 0.15f;

        private static int Cell(Vector3 position) => Cell(Mathf.FloorToInt(position.x), Mathf.FloorToInt(position.z));
        private static int Cell(int x, int z) => unchecked((x * 73856093) ^ (z * 19349663)) & (GridSize - 1);

        /// <summary>Returns true when the zombie has made no headway for so long that it may be removed.</summary>
        public bool UpdateStuck(int slot, float dt)
        {
            ref ZombieMind mind = ref _data.Minds[slot];
            Vector3 position = _data.States[slot].Position;
            if (HordeData.FlatDistance(position, mind.StuckAnchor) >= _data.Config.stuckMoveThreshold)
            {
                mind.StuckAnchor = position;
                mind.StuckTime = 0f;
                return false;
            }
            if (mind.WaitingForPath) return false;
            float before = mind.StuckTime;
            mind.StuckTime += dt;
            if (before < _data.Config.stuckRepathSeconds && mind.StuckTime >= _data.Config.stuckRepathSeconds) mind.ForcePath = true;
            return mind.StuckTime >= _data.Config.stuckRemoveSeconds;
        }
    }
}
