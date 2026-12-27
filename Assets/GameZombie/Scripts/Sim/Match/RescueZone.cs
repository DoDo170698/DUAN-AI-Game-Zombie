using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>The upright cylinder where survivors board, and the ground before the gate where the coach stands. The only place that decides who is inside.</summary>
    public static class RescueZone
    {
        // Uneven ground around the zone centre must not leave someone "outside".
        private const float FloorTolerance = 0.5f;

        /// <summary>Metres from the middle, west to east and south to north: whoever runs up to the coach (RescueBusTrack) must not be left behind next to it.</summary>
        private const float GateWest = -13f, GateEast = -3f, GateSouth = 4f, GateNorth = 10.5f;

        public static bool Contains(IMatchView view, Vector3 position)
        {
            RescueConfig config = view.Config.Rescue;
            Vector3 offset = position - view.Level.RescueZoneCenter;
            return offset.y >= -FloorTolerance && offset.y <= config.rescueZoneHeight &&
                   (offset.x * offset.x + offset.z * offset.z <= config.rescueZoneRadius * config.rescueZoneRadius ||
                    offset.x >= GateWest && offset.x <= GateEast && offset.z >= GateSouth && offset.z <= GateNorth);
        }
    }
}
