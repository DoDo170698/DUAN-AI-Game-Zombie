using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>
    /// Points at something for the others: a zombie first, then an item, then the place behind the crosshair. Whoever also says
    /// something around the press makes a call of it, which lasts longer and which bots obey.
    /// </summary>
    internal sealed class MarkSystem : IMarkView
    {
        /// <summary>Degrees next to the crosshair in which something still counts as meant.</summary>
        private const float ZombieAngle = 3f, PickupAngle = 4f;
        private const float ChestHeight = 1.1f, PickupHeight = 0.2f;

        private readonly SimContext _ctx;
        private readonly RogueliteConfig _config;
        private readonly MarkState[] _marks;
        /// <summary>Since the last word, and since the last press.</summary>
        private readonly float[] _silence, _age;

        public MarkSystem(SimContext ctx)
        {
            _ctx = ctx;
            _config = ctx.Config.Roguelite;
            _marks = new MarkState[ctx.Survivors.Length];
            _silence = new float[_marks.Length];
            _age = new float[_marks.Length];
            for (int id = 0; id < _marks.Length; id++) _silence[id] = _age[id] = float.MaxValue;
        }

        public ref readonly MarkState Of(int survivorId) => ref _marks[survivorId];

        /// <summary>After the voices and whistles, while their noise is still in the air.</summary>
        public void Tick(float dt)
        {
            for (int id = 0; id < _marks.Length; id++)
            {
                _silence[id] += dt;
                _age[id] += dt;
            }
            for (int i = 0; i < _ctx.Noise.Count; i++)
                if (_ctx.Noise[i].Kind == NoiseKind.Voice && _ctx.IsSurvivor(_ctx.Noise[i].SourceSurvivorId)) _silence[_ctx.Noise[i].SourceSurvivorId] = 0f;
            for (int id = 0; id < _marks.Length; id++)
            {
                Follow(ref _marks[id], dt);
                if (_ctx.Survivors[id].Life != LifeState.Dead && _ctx.Runtime[id].Pressed(CommandButtons.Mark) && _age[id] >= _config.markCooldown) Press(id);
                else if (_silence[id] <= 0f && _marks[id].Kind != MarkKind.None && !_marks[id].Called && _age[id] <= _config.markCallWindow) Call(id);
            }
        }

        private void Press(int id)
        {
            if (!TryFind(id, out MarkState mark)) return;
            _age[id] = 0f;
            _marks[id] = mark;
            if (_silence[id] <= _config.markCallWindow) Call(id);
            else
            {
                _marks[id].Left = _config.markSeconds;
                Tell(id);
            }
        }

        private void Call(int id)
        {
            _marks[id].Called = true;
            _marks[id].Left = _config.markCalledSeconds;
            Tell(id);
        }

        /// <summary>A mark goes where its zombie goes, and ends with what it points at.</summary>
        private void Follow(ref MarkState mark, float dt)
        {
            if (mark.Kind == MarkKind.None) return;
            mark.Left -= dt;
            bool gone = mark.Left <= SimTime.Epsilon;
            if (mark.Kind == MarkKind.Pickup) gone |= !_ctx.Pickups[mark.Slot].Available;
            else if (mark.Kind == MarkKind.Zombie && !gone)
            {
                ref readonly ZombieState zombie = ref _ctx.Horde.Get(mark.Slot);
                gone = zombie.Mode == ZombieMode.Inactive || zombie.Generation != mark.Generation;
                if (!gone) mark.Position = zombie.Position;
            }
            if (gone) mark = default;
        }

        private bool TryFind(int id, out MarkState mark)
        {
            mark = default;
            ref readonly SurvivorState s = ref _ctx.Survivors[id];
            Vector3 eye = _ctx.Eye(id), way = SurvivorGeometry.Forward(s.Yaw + s.RecoilYaw, s.Pitch + s.RecoilPitch);
            bool hit = _ctx.World.Raycast(eye, way, _config.markRange, out WorldHit wall);
            float reach = hit ? wall.Distance : _config.markRange;
            // What the player saw when he pressed counts, as for a shot.
            int slot = _ctx.Horde.RaycastPast(_ctx.Runtime[id].TicksBack, eye, way, reach, null, 0, out _, out _);
            if (slot < 0) slot = NearestZombie(eye, way);
            if (slot >= 0)
            {
                ref readonly ZombieState zombie = ref _ctx.Horde.Get(slot);
                // Nobody learns this way that a mannequin is none.
                mark = new MarkState
                {
                    Kind = PassesForReal(slot) ? MarkKind.Place : MarkKind.Zombie, Slot = (ushort)slot, Generation = zombie.Generation, Position = zombie.Position
                };
                if (mark.Kind == MarkKind.Place) mark.Slot = mark.Generation = 0;
                return true;
            }
            int pickup = NearestPickup(eye, way);
            if (pickup >= 0) mark = new MarkState { Kind = MarkKind.Pickup, Slot = (ushort)pickup, Position = _ctx.Pickups[pickup].Position };
            else if (hit) mark = new MarkState { Kind = MarkKind.Place, Position = wall.Point };
            return mark.Kind != MarkKind.None;
        }

        private bool PassesForReal(int slot)
        {
            int index = _ctx.Horde.Specials.IndexOf(slot);
            return index >= 0 && _ctx.Horde.Specials.Get(index).Kind == SpecialKind.Mannequin && !_ctx.Horde.Specials.Get(index).Revealed;
        }

        private int NearestZombie(Vector3 eye, Vector3 way)
        {
            int nearest = -1;
            float best = ZombieAngle;
            for (int slot = 0; slot < _ctx.Horde.Capacity; slot++)
            {
                ref readonly ZombieState zombie = ref _ctx.Horde.Get(slot);
                if (zombie.Mode != ZombieMode.Inactive && Comes(eye, way, zombie.Position + Vector3.up * ChestHeight, ref best)) nearest = slot;
            }
            return nearest;
        }

        private int NearestPickup(Vector3 eye, Vector3 way)
        {
            int nearest = -1;
            float best = PickupAngle;
            for (int i = 0; i < _ctx.Pickups.Length; i++)
                if (_ctx.Pickups[i].Available && Comes(eye, way, _ctx.Pickups[i].Position + Vector3.up * PickupHeight, ref best)) nearest = i;
            return nearest;
        }

        /// <summary>Nearer to the crosshair than the best so far, and in plain sight.</summary>
        private bool Comes(Vector3 eye, Vector3 way, Vector3 point, ref float best)
        {
            Vector3 offset = point - eye;
            if (offset.sqrMagnitude > _config.markRange * _config.markRange) return false;
            float angle = Vector3.Angle(way, offset);
            if (angle >= best || !_ctx.World.HasLineOfSight(eye, point)) return false;
            best = angle;
            return true;
        }

        private void Tell(int id) => _ctx.Events.Emit(new GameplayEvent
        {
            Type = GameplayEventType.MarkPlaced, ActorId = id, TargetId = _marks[id].Kind == MarkKind.Zombie ? _marks[id].Slot : -1,
            Position = _marks[id].Position, Param = (byte)_marks[id].Kind, Param2 = (byte)(_marks[id].Called ? 1 : 0)
        });
    }
}
