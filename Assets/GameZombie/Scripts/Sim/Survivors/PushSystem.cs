using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>Throws survivors. <see cref="SurvivorMovement"/> carries the throw out and walls stop it as they stop walking.</summary>
    internal sealed class PushSystem
    {
        private const float StepLength = 0.25f, ShortestLength = 0.3f;
        /// <summary>How far a point may be from the walkable ground and still be on it: beside it, and above or below it.</summary>
        private const float Beside = 0.1f, Above = 0.6f;

        private readonly SimContext _ctx;

        public PushSystem(SimContext ctx) => _ctx = ctx;

        /// <summary>
        /// Never off the walkable ground: the way ends where it ends. Whatever he was holding the button for is over, even when
        /// there is no room to fly. False when he stays where he is.
        /// </summary>
        /// <param name="velocity">Level; its length is the speed.</param>
        public bool Apply(int id, Vector3 velocity, float seconds)
        {
            ref SurvivorState s = ref _ctx.Survivors[id];
            velocity.y = 0f;
            float speed = velocity.magnitude;
            if (s.Life != LifeState.Healthy || s.InvulnerableLeft > SimTime.Epsilon || speed < 0.01f || seconds <= SimTime.Epsilon) return false;
            float length = Room(s.Position, velocity / speed, speed * seconds);
            HoldActions.Cancel(_ctx, id);
            if (length < ShortestLength) return false;
            // Whole steps, a little slower if need be: a part of a step would carry him past the end.
            s.PushLeft = Mathf.CeilToInt(length / (speed * SimTime.TickSeconds) - 0.001f) * SimTime.TickSeconds;
            s.Push = velocity * (length / (speed * s.PushLeft));
            return true;
        }

        /// <summary>How far one can go from here in a straight line without leaving the walkable ground.</summary>
        private float Room(Vector3 from, Vector3 direction, float most)
        {
            float room = 0f;
            while (room < most)
            {
                float next = Mathf.Min(room + StepLength, most);
                Vector3 point = from + direction * next;
                if (!_ctx.Nav.TrySample(point, Above, out Vector3 ground) || HordeData.FlatDistance(point, ground) > Beside) break;
                room = next;
            }
            return room;
        }
    }
}
