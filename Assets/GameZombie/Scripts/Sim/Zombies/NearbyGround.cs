using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>
    /// The walkable ground from which somebody standing on or between things can be reached. The nearest ground does not
    /// always do: it can lie behind a wall, and a horde that runs there stands in the next yard.
    /// </summary>
    internal sealed class NearbyGround
    {
        // Leaning on something: no wall together with the margins of the walkable ground on both sides is this thin.
        private const float SameSide = 0.5f;
        // Eight ways, one, two and three metres out: behind a deep market stall the ground is that far away.
        private const int Ways = 8, Rings = 3;
        private const float SampleReach = 0.75f;
        // On top of a wardrobe the ground is this far away, straight down included.
        private const float TopReach = 3.25f;

        private readonly INavQuery _nav;
        private readonly IWorldQuery _world;
        private readonly Vector3 _from, _to;
        // One noise is heard by many: they all ask for the same place in the same tick.
        private Vector3 _place, _nearest, _ground;
        private bool _found, _known;

        /// <param name="mouth">Height from which a zombie strikes.</param>
        /// <param name="eyes">Height of the eyes of a standing survivor.</param>
        public NearbyGround(INavQuery nav, IWorldQuery world, float mouth, float eyes)
        {
            _nav = nav;
            _world = world;
            _from = Vector3.up * mouth;
            _to = Vector3.up * eyes;
        }

        /// <summary>At the start of every tick: gates and obstacles may have changed.</summary>
        public void Forget() => _known = false;

        /// <summary>
        /// False when there is no ground on this side. The ground is then the best guess: the nearest one, or the place itself.
        /// </summary>
        public bool TryFind(Vector3 place, float reach, out Vector3 ground)
        {
            bool any = _nav.TrySample(place, reach, out ground);
            if (any && (HordeData.FlatDistance(place, ground) < SameSide || Reaches(ground, place))) return true;
            if (!any) ground = place;
            if (!_known || _place != place || _nearest != ground)
            {
                _known = true;
                _place = place;
                _nearest = ground;
                _found = LookBelow(place, any, ref ground) || LookAround(place, ref ground);
                _ground = ground;
            }
            ground = _ground;
            return _found;
        }

        private bool LookBelow(Vector3 place, bool any, ref Vector3 ground)
        {
            if (any || !_nav.TrySample(place, TopReach, out Vector3 below)) return false;
            ground = below;
            return Reaches(below, place);
        }

        private bool LookAround(Vector3 place, ref Vector3 ground)
        {
            float best = float.MaxValue, height = ground.y;
            for (int i = 0; i < Rings * Ways; i++)
            {
                float angle = i * (2f * Mathf.PI / Ways), away = 1 + i / Ways;
                Vector3 there = new Vector3(place.x + Mathf.Sin(angle) * away, height, place.z + Mathf.Cos(angle) * away);
                if (!_nav.TrySample(there, SampleReach, out Vector3 point)) continue;
                float distance = HordeData.FlatDistance(place, point);
                if (distance >= best || !Reaches(point, place)) continue;
                best = distance;
                ground = point;
            }
            return best < float.MaxValue;
        }

        private bool Reaches(Vector3 ground, Vector3 place) => _world.HasLineOfSight(ground + _from, place + _to);
    }
}
