using System.Collections.Generic;
using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>Checks the parts of a level the simulation indexes into, before a match starts.</summary>
    public static class LevelValidator
    {
        /// <summary>One bit each in the network packets.</summary>
        private const int MaxCabinets = 2, MaxCircles = 3, MaxKaraoke = 8;

        public static void Validate(LevelData level, List<string> errors)
        {
            if (level == null)
            {
                errors.Add("LevelData is missing.");
                return;
            }
            if (level.SurvivorSpawns == null || level.SurvivorSpawns.Count < MatchSimulation.TeamSize)
                errors.Add("SurvivorSpawns must hold at least " + MatchSimulation.TeamSize + " poses.");
            if (level.ZombieSpawns == null) errors.Add("ZombieSpawns is missing.");
            if (level.Route == null) errors.Add("Route is missing.");
            if (level.HoldoutPoints == null) errors.Add("HoldoutPoints is missing.");

            if (level.Pickups == null) errors.Add("Pickups is missing.");
            else
                for (int i = 0; i < level.Pickups.Count; i++)
                {
                    if (level.Pickups[i].Id != i) errors.Add("Pickup " + i + " has id " + level.Pickups[i].Id + ".");
                    if (level.Pickups[i].Kind >= PickupKind.Gun != i >= level.FirstFind) errors.Add("Pickup " + i + " is of kind " + level.Pickups[i].Kind + ", but the places for finds come last.");
                }

            if (level.MannequinSpots == null || level.MannequinSpots.Count > byte.MaxValue)
                errors.Add("MannequinSpots must hold at most " + byte.MaxValue + " places.");
            if (level.ObstacleGroups < 0) errors.Add("ObstacleGroups must not be negative.");
            if (level.GuardPaths == null || level.GuardPaths.Count > byte.MaxValue)
                errors.Add("GuardPaths must hold at most " + byte.MaxValue + " paths.");
            if (level.Circles == null || level.Circles.Count > MaxCircles) errors.Add("Circles must hold at most " + MaxCircles + " entries.");
            else
                for (int i = 0; i < level.Circles.Count; i++)
                    if (level.Circles[i].Id != i) errors.Add("Circle " + i + " has id " + level.Circles[i].Id + ".");

            if (level.Karaoke == null || level.Karaoke.Count > MaxKaraoke) errors.Add("Karaoke must hold at most " + MaxKaraoke + " entries.");
            else
                for (int i = 0; i < level.Karaoke.Count; i++)
                {
                    KaraokeDef set = level.Karaoke[i];
                    if (set.Id != i) errors.Add("Karaoke " + i + " has id " + set.Id + ".");
                    if (!IsFinite(set.Switch) || !IsFinite(set.Stand) || !IsFinite(set.Speaker) || !IsFinite(set.Room)) errors.Add("Karaoke " + i + " has a point that is not finite.");
                }

            if (level.Exit.Exists && level.Exit.GateId >= (level.Gates?.Count ?? 0)) errors.Add("Exit.GateId is " + level.Exit.GateId + ", which does not exist.");
            if (level.Gates == null)
            {
                errors.Add("Gates is missing.");
                return;
            }
            for (int i = 0; i < level.Gates.Count; i++)
                if (level.Gates[i].Id != i) errors.Add("Gate " + i + " has id " + level.Gates[i].Id + ".");

            if (level.Cabinets == null || level.Cabinets.Count > MaxCabinets) errors.Add("Cabinets must hold at most " + MaxCabinets + " entries.");
            else
                for (int i = 0; i < level.Cabinets.Count; i++)
                {
                    if (level.Cabinets[i].Id != i) errors.Add("Cabinet " + i + " has id " + level.Cabinets[i].Id + ".");
                    if (level.Cabinets[i].GateId < 0 || level.Cabinets[i].GateId >= level.Gates.Count)
                        errors.Add("Cabinet " + i + " stands at gate " + level.Cabinets[i].GateId + ", which does not exist.");
                }

            int regions = level.Gates.Count + 1;
            if (level.RegionAnchors == null || level.RegionAnchors.Count != regions)
            {
                errors.Add("RegionAnchors must hold " + regions + " points, one per area between gates.");
                return;
            }
            for (int i = 0; i < regions; i++)
                if (!IsFinite(level.RegionAnchors[i])) errors.Add("RegionAnchors[" + i + "] is not a finite point.");
        }

        private static bool IsFinite(Vector3 v)
        {
            float sum = v.x + v.y + v.z;
            return !float.IsNaN(sum) && !float.IsInfinity(sum);
        }
    }
}
