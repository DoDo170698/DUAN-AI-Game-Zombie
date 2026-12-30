using System;
using System.Collections.Generic;
using System.Linq;
using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Host
{
    /// <summary>One of three places for a door.</summary>
    [Serializable]
    public struct DoorSpot
    {
        /// <summary>Only the way out of the first piece has a switch.</summary>
        public GateDef Gate;
        /// <summary>Blocks the place, and is on when the stage uses another one.</summary>
        public GameObject Shut;
        /// <summary>Added to the way through the level when the stage uses this place.</summary>
        public RouteNode[] Route;
    }

    /// <summary>Level data stored in a scene by its builder. A match works on a copy, so changing it later has no effect.</summary>
    public sealed class LevelDefinition : MonoBehaviour
    {
        public SpawnPose[] SurvivorSpawns = new SpawnPose[0];
        public ZombieSpawnPoint[] ZombieSpawns = new ZombieSpawnPoint[0];
        public RouteNode[] Route = new RouteNode[0];
        public GateDef[] Gates = new GateDef[0];
        public PickupState[] Pickups = new PickupState[0];
        /// <summary>Places where guns and gear may lie. What lies there follows from the seed.</summary>
        public FindSpot[] Finds = new FindSpot[0];
        public Vector3[] RegionAnchors = new Vector3[0];
        public Vector3 RadioPosition, RescueZoneCenter;
        public SpawnPose[] HoldoutPoints = new SpawnPose[0];
        [Header("Roguelite")]
        public CabinetDef[] Cabinets = new CabinetDef[0];
        public MannequinSpot[] MannequinSpots = new MannequinSpot[0];
        /// <summary>
        /// A match switches one of them on. Everything in them that blocks the way needs a NavMeshObstacle whose foot stands on
        /// the NavMesh, and the scene is saved with all of them switched off.
        /// </summary>
        public GameObject[] ObstacleGroups = new GameObject[0];
        public CircleDef[] Circles = new CircleDef[0];
        public Vector3 BossSpawn;
        public GuardPath[] GuardPaths = new GuardPath[0];
        public KaraokeDef[] Karaoke = new KaraokeDef[0];
        [Header("A stage of a run")]
        /// <summary>Three places for each door, west to east. A stage opens one of them; none in a level of its own.</summary>
        public DoorSpot[] OutOfFirst = new DoorSpot[0], IntoSecond = new DoorSpot[0], OutOfSecond = new DoorSpot[0];
        /// <summary>The breaker of the stand in front of the safe room.</summary>
        public Vector3 BreakerPosition;
        /// <summary>The door of the north safe room. SwitchPosition is where it is pulled shut, inside.</summary>
        public GateDef SafeDoor;
        /// <summary>The north room, from wall to wall. The south room is the same, one length of the stage further south.</summary>
        public Bounds SafeRoom;
        /// <summary>The two roads on the counter, A and B.</summary>
        public Vector3[] RoadCards = new Vector3[0];
        /// <summary>The vehicles of a jammed road, off in the saved scene, and the boxes in them. None where no such road leads.</summary>
        public GameObject Jam;
        public PickupState[] JamBoxes = new PickupState[0];
        [Header("One per gate, in the order of Gates")]
        public Transform[] GatePanels = new Transform[0];
        public Collider[] GateBlockers = new Collider[0];

        /// <summary>The middle place for every door.</summary>
        internal const byte MiddleDoors = 1 | 1 << 2 | 1 << 4;

        /// <param name="doors">Which place each door of a stage is in: <see cref="StagePlan.Doors"/>.</param>
        /// <param name="jammed">Whether the vehicles of <see cref="Jam"/> stand there.</param>
        public LevelData ToLevelData(byte doors = MiddleDoors, bool jammed = false)
        {
            LevelData level = AsBuilt(jammed);
            if (OutOfFirst.Length == 0) return level;
            DoorSpot gate = Chosen(OutOfFirst, doors, 0);
            Vector3 middle = SafeRoom.center;
            level.Gates = new[] { gate.Gate, SafeDoor };
            level.Route = Route.Concat(gate.Route).Concat(Chosen(IntoSecond, doors, 1).Route).Concat(Chosen(OutOfSecond, doors, 2).Route)
                .Append(new RouteNode { Position = new Vector3(middle.x, 0f, middle.z) }).ToArray();
            level.Exit = new StageExit { Breaker = BreakerPosition, Door = SafeDoor.SwitchPosition, Room = SafeRoom, GateId = SafeDoor.Id, RoadA = RoadCards[0], RoadB = RoadCards[1] };
            return level;
        }

        private static DoorSpot Chosen(DoorSpot[] places, byte doors, int row) => places[doors >> 2 * row & 3];

        /// <summary>What blocks the places that the doors are not in, and the vehicles of a jammed road.</summary>
        internal GameObject[] ShutPlaces(byte doors, bool jammed = false)
        {
            var shut = new List<GameObject>();
            if (jammed && Jam != null) shut.Add(Jam);
            DoorSpot[][] rows = { OutOfFirst, IntoSecond, OutOfSecond };
            for (int row = 0; row < rows.Length; row++)
                for (int place = 0; place < rows[row].Length; place++)
                    if (place != (doors >> 2 * row & 3)) shut.Add(rows[row][place].Shut);
            return shut.ToArray();
        }

        private LevelData AsBuilt(bool jammed) => new LevelData
        {
            SurvivorSpawns = (SpawnPose[])SurvivorSpawns.Clone(),
            ZombieSpawns = (ZombieSpawnPoint[])ZombieSpawns.Clone(),
            Route = (RouteNode[])Route.Clone(),
            Gates = (GateDef[])Gates.Clone(),
            Pickups = WithPlaces(jammed ? Pickups.Concat(JamBoxes).ToArray() : Pickups, Finds),
            Finds = (FindSpot[])Finds.Clone(),
            JamBoxes = jammed ? JamBoxes.Length : 0,
            RegionAnchors = (Vector3[])RegionAnchors.Clone(),
            RadioPosition = RadioPosition,
            RescueZoneCenter = RescueZoneCenter,
            HoldoutPoints = (SpawnPose[])HoldoutPoints.Clone(),
            Cabinets = (CabinetDef[])Cabinets.Clone(),
            MannequinSpots = (MannequinSpot[])MannequinSpots.Clone(),
            ObstacleGroups = ObstacleGroups.Length,
            Circles = (CircleDef[])Circles.Clone(),
            BossSpawn = BossSpawn,
            GuardPaths = (GuardPath[])GuardPaths.Clone(),
            Karaoke = (KaraokeDef[])Karaoke.Clone()
        };

        // Things that zombies drop appear in the first of these, and what is found lies in the others. A scene never holds any itself.
        private static PickupState[] WithPlaces(PickupState[] placed, FindSpot[] finds)
        {
            int firstFind = placed.Length + LevelData.DropSlots;
            var all = new PickupState[firstFind + finds.Length];
            placed.CopyTo(all, 0);
            for (int id = placed.Length; id < firstFind; id++) all[id] = new PickupState { Id = id, Kind = PickupKind.AmmoHalf };
            for (int i = 0; i < finds.Length; i++)
                all[firstFind + i] = new PickupState { Id = firstFind + i, Kind = PickupKind.Gun, Position = finds[i].Position, Available = true };
            return all;
        }
    }
}
