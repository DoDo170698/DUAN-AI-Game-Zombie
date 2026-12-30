using System.Collections.Generic;
using GameZombie.Sim;
using UnityEngine;
using static GameZombie.Editor.LevelFurniture;

namespace GameZombie.Editor
{
    /// <summary>
    /// "Karaoke Ngõ Nhỏ": the first piece of the town that is a house. An alley leads to a front full of neon; behind it lie a
    /// lobby, a corridor 3 m wide that turns twice, and eight rooms to sing in. Whoever does not like the corridor takes the way
    /// of the staff: garage, back passage, beer store, kitchen. Every room has a second way out, a hole in the wall or a door.
    /// Metres of a stage: middle door at x 0, south edge at z 0. The pictures of the house come from <see cref="KaraokeArt"/>;
    /// tools/blender/karaoke_plan.py repeats the lines of the rooms and karaoke_check.py compares both.
    /// </summary>
    internal sealed class P07KaraokeNgoNho : IStagePiece
    {
        internal const float West = -12f, East = 12f, South = 7f, North = 53f, HoleHeight = 2.15f, ArchHeight = 2.6f, CeilingBottom = 3.05f;

        /// <summary>The rooms of the house: name and the four lines. Neighbours share a wall, so only the openings below connect them.</summary>
        internal static readonly (string Name, float X0, float X1, float Z0, float Z1)[] Rooms =
        {
            ("O", West, -8f, South, 15f), ("L", -8f, 5f, South, 15f), ("M", 5f, East, South, 15f),
            ("R1", West, -5.3f, 15f, 22.5f), ("R2", West, -5.3f, 22.5f, 30f), ("C1", -5.3f, -2f, 15f, 30f), ("R3", -2f, 5f, 15f, 22.5f), ("W", 5f, 8.7f, 15f, 22.5f), ("R4", -2f, 8.7f, 22.5f, 30f),
            ("S", 8.7f, East, 15f, 30f), ("C2", -5.3f, East, 30f, 33.3f), ("T", West, -5.3f, 30f, 43f), ("R5", -5.3f, 2f, 33.3f, 39.6f), ("R6", -5.3f, 2f, 39.6f, 46f), ("C3", 2f, 5.3f, 33.3f, 46f),
            ("R7", 5.3f, East, 33.3f, 39.6f), ("R8", 5.3f, East, 39.6f, 46f), ("K", West, -5.3f, 43f, North), ("B", -5.3f, 5.3f, 46f, North), ("Y", 5.3f, East, 46f, North)
        };

        /// <summary>Line, from, to and the height where the wall goes on. Along x first, then along z.</summary>
        internal static readonly (float Z, float From, float To, float Lintel)[] DoorsAlongX =
        {
            (South, -1f, 3f, 2.8f), (South, 6.9f, 10.1f, 2.6f), (15f, -5.15f, -2.15f, ArchHeight), (15f, 9f, 11.4f, LevelBuilder.DoorHeight),
            (22.5f, -10.4f, -8.4f, HoleHeight), (22.5f, 1.8f, 3.8f, HoleHeight), (30f, -9.8f, -7.8f, HoleHeight), (30f, -5.15f, -2.15f, ArchHeight), (30f, 8.85f, 11.85f, LevelBuilder.DoorHeight),
            (33.3f, 2.15f, 5.15f, ArchHeight), (39.6f, -3.7f, -1.7f, HoleHeight), (39.6f, 8.4f, 10.4f, HoleHeight), (43f, -9.6f, -7.4f, LevelBuilder.DoorHeight), (46f, 2.15f, 5.15f, ArchHeight),
            (North, -2f, 2f, 2.6f), (North, -10.2f, -8f, LevelBuilder.DoorHeight)
        };
        internal static readonly (float X, float From, float To, float Lintel)[] DoorsAlongZ =
        {
            (-8f, 10.4f, 12f, LevelBuilder.DoorHeight), (5f, 10.9f, 12.9f, LevelBuilder.DoorHeight),
            // The doors of the rooms to sing in, one each.
            (-5.3f, 17.4f, 19f, LevelBuilder.DoorHeight), (-5.3f, 25.2f, 26.8f, LevelBuilder.DoorHeight), (-2f, 19.4f, 21f, LevelBuilder.DoorHeight), (-2f, 26.4f, 28f, LevelBuilder.DoorHeight),
            (2f, 35.2f, 36.8f, LevelBuilder.DoorHeight), (2f, 42.4f, 44f, LevelBuilder.DoorHeight), (5.3f, 36.8f, 38.4f, LevelBuilder.DoorHeight), (5.3f, 40.8f, 42.4f, LevelBuilder.DoorHeight),
            (5f, 17.2f, 19.2f, HoleHeight), (8.7f, 20f, 21.6f, LevelBuilder.DoorHeight), (8.7f, 24.6f, 26.2f, LevelBuilder.DoorHeight), (-5.3f, 30.9f, 32.5f, LevelBuilder.DoorHeight),
            (-5.3f, 43.6f, 45.4f, HoleHeight), (-5.3f, 48.4f, 50.2f, LevelBuilder.DoorHeight), (5.3f, 48.8f, 50.4f, LevelBuilder.DoorHeight)
        };

        /// <summary>What one cannot walk through: zone, name, middle, size, height. The pictures stand in the manifest.</summary>
        internal static readonly (string Zone, string Name, float X, float Z, float SizeX, float SizeZ, float Height)[] Solids =
        {
            ("L", "Desk", 2.2f, 13.2f, 4f, 0.75f, 1.12f), ("L", "Drinks", 2.6f, 14.62f, 3.4f, 0.4f, 2.1f), ("L", "Aquarium", -7.55f, 8.75f, 0.55f, 1.8f, 1.35f), ("L", "Sofa", -4.4f, 7.62f, 2f, 0.84f, 0.85f),
            ("L", "Low Table", -4.4f, 8.72f, 1.2f, 0.6f, 0.42f), ("L", "Beer", -0.05f, 13.3f, 0.5f, 0.4f, 0.8f), ("L", "Tree", 4.35f, 7.7f, 0.5f, 0.5f, 1.4f),
            ("O", "Lockers", -11.6f, 10.2f, 0.5f, 3.6f, 1.85f), ("O", "Dressing Table", -10.6f, 7.42f, 1.8f, 0.5f, 0.8f), ("O", "Table", -10.84f, 14.34f, 1.98f, 0.98f, LevelBuilder.TableHeight),
            ("M", "Beer Wall", 7f, 14.55f, 3f, 0.45f, 1.35f),

            ("R1", "Sofa West", -11.43f, 18.4f, 0.84f, 4f, 0.85f), ("R1", "Sofa South", -9f, 15.57f, 4f, 0.84f, 0.85f), ("R1", "Glass Table", -9.4f, 17.75f, 2.4f, 0.75f, 0.45f),
            ("R1", "Screen Cabinet", -6.95f, 22.12f, 1.8f, 0.45f, 0.6f), ("R1", "Selector", -5.68f, 20.2f, 0.4f, 0.5f, 1.3f),
            ("R2", "Sofa West", -11.43f, 26.3f, 0.84f, 6f, 0.85f), ("R2", "Tables", -10.15f, 26.4f, 0.75f, 3f, 0.72f), ("R2", "Screen Cabinet", -6.85f, 22.9f, 1.8f, 0.45f, 0.6f),
            ("R2", "Selector", -5.68f, 24.1f, 0.4f, 0.5f, 1.3f), ("R2", "Beer", -6.4f, 29.45f, 1.7f, 0.7f, 1.15f),
            ("R3", "Sofa South", 1f, 15.57f, 4f, 0.84f, 0.85f), ("R3", "Glass Table", 1.1f, 17.6f, 2.4f, 0.75f, 0.45f), ("R3", "Screen Cabinet", -0.3f, 22.12f, 1.8f, 0.45f, 0.6f), ("R3", "Selector", -1.62f, 17.6f, 0.4f, 0.5f, 1.3f),
            ("W", "Stalls", 6.85f, 15.85f, 3.4f, 1.4f, 2.1f), ("W", "Basins", 5.45f, 21.1f, 0.6f, 2f, 0.86f),
            ("R4", "Sofa North", 3.6f, 29.43f, 6f, 0.84f, 0.95f), ("R4", "Glass Table", 3.6f, 27.55f, 2.6f, 1f, 0.45f), ("R4", "Screen Cabinet", 6.3f, 22.92f, 3f, 0.5f, 0.6f), ("R4", "Selector", -1.62f, 24.8f, 0.4f, 0.5f, 1.3f),
            ("S", "Rack", 11.55f, 17.4f, 0.6f, 2.2f, 2f), ("S", "Power Board", 11.68f, 24.6f, 0.34f, 1f, 1.9f),
            ("T", "Shelves", -5.8f, 37.4f, 0.7f, 6.6f, 2.1f), ("T", "Pallet South", -11.1f, 31.7f, 1.3f, 2.4f, 1.5f), ("T", "Pallet North", -11.15f, 40.7f, 1.2f, 2.8f, 1.5f), ("T", "Island", -8.9f, 39.4f, 1.5f, 1.1f, 1.1f),

            ("R5", "Sofa West", -4.73f, 36.3f, 0.84f, 4f, 0.7f), ("R5", "Ball Pit", 0.55f, 34.28f, 2.2f, 1.6f, 0.5f), ("R5", "Glass Table", -2.55f, 36.2f, 1f, 0.7f, 0.48f), ("R5", "Screen Cabinet", -2.7f, 33.7f, 1.8f, 0.45f, 0.6f),
            ("R5", "Selector", 1.62f, 38f, 0.4f, 0.5f, 1.3f),
            ("R6", "Plaster", 0.8f, 40.4f, 1.9f, 1.1f, 0.75f), ("R6", "Workbench", -1.6f, 45.42f, 2.2f, 0.8f, 0.86f), ("R6", "Sofa Wrapped", -4.68f, 41.3f, 0.9f, 2f, 0.9f), ("R6", "Pull Speaker", 1.55f, 44.95f, 0.45f, 0.5f, 1.05f),
            ("R7", "Sofa Upturned", 6.75f, 34.9f, 0.95f, 2f, 1.2f), ("R7", "Sofa South", 9.7f, 33.87f, 4f, 0.84f, 0.85f), ("R7", "Glass Table", 9.9f, 35.75f, 1.2f, 0.75f, 0.45f), ("R7", "Screen Cabinet", 11.6f, 37.4f, 0.45f, 1.8f, 0.6f),
            ("R7", "Selector", 5.62f, 39f, 0.4f, 0.5f, 1.3f),
            ("R8", "Sofa Burnt", 8.4f, 45.4f, 4f, 0.84f, 0.75f), ("R8", "Fallen Ceiling", 7.3f, 43.55f, 1.2f, 0.9f, 0.5f), ("R8", "Screen Cabinet", 5.7f, 44.55f, 0.45f, 1.7f, 0.55f), ("R8", "Selector", 7.3f, 39.95f, 0.5f, 0.4f, 1.3f),

            ("K", "Counter", -11.53f, 47.4f, 0.64f, 6.4f, 0.9f), ("K", "Prep Table", -8.4f, 47.4f, 1f, 2.2f, 0.88f), ("K", "Fridge", -5.85f, 46.9f, 0.7f, 0.9f, 1.8f), ("K", "Rack", -5.8f, 52.1f, 0.6f, 1.3f, 2f),
            ("B", "Towel Shelf", -3f, 46.42f, 3.4f, 0.5f, 1.9f), ("B", "Beer", -4.55f, 52.35f, 1f, 0.8f, 1.2f), ("B", "Lockers", 4.85f, 47.5f, 0.5f, 1.8f, 1.85f),
            ("Y", "Bed", 10.75f, 47.35f, 2.1f, 1.7f, 0.5f), ("Y", "Desk", 11.5f, 50.6f, 0.62f, 1.5f, 0.76f), ("Y", "Safe", 8.8f, 46.5f, 0.6f, 0.6f, 0.9f), ("Y", "Table", 9.4f, 52.34f, 1.98f, 0.98f, LevelBuilder.TableHeight)
        };

        internal readonly struct SingingSet
        {
            /// <summary>Where a hand switches the music on, and the middle of the loudspeaker.</summary>
            public readonly Vector3 Switch, Speaker;
            /// <summary>Towards whoever stands before the switch.</summary>
            public readonly float Yaw;

            public SingingSet(float x, float z, float yaw, float speakerX, float speakerY, float speakerZ) =>
                (Switch, Yaw, Speaker) = (new Vector3(x, 1.1f, z), yaw, new Vector3(speakerX, speakerY, speakerZ));
        }

        /// <summary>The song selectors of rooms 1 to 8. In room 6 it is the pull-along loudspeaker of the workmen.</summary>
        internal static readonly SingingSet[] Sets =
        {
            new SingingSet(-5.88f, 20.2f, -90f, -7.9f, 2.28f, 22.1f), new SingingSet(-5.88f, 24.1f, -90f, -7.85f, 2.28f, 22.9f), new SingingSet(-1.42f, 17.6f, 90f, 0.95f, 2.28f, 22.1f),
            new SingingSet(-1.42f, 24.8f, 90f, 4.55f, 2.2f, 22.9f), new SingingSet(1.42f, 38f, -90f, -1.55f, 2.25f, 33.7f), new SingingSet(1.3f, 44.95f, -90f, 1.55f, 0.75f, 44.95f),
            new SingingSet(5.82f, 39f, 90f, 11.6f, 2.28f, 38.7f), new SingingSet(7.3f, 40.15f, 0f, 5.75f, 0.9f, 44.55f)
        };

        public string Sign => "Kr_Sign_Way";

        public Vector3 ShiftTo(float south) => new Vector3(0f, 0f, south);

        public void Plan(LevelPlan p)
        {
            p.Area("G0", ZoneKind.Cross, -22, 22, 0, South);
            foreach ((string name, float x0, float x1, float z0, float z1) in Rooms) p.Area(name, ZoneKind.Shop, x0, x1, z0, z1);
            p.Area("G9", ZoneKind.Cross, -22, 22, North, 60);
            p.PlainWalls.Add("G0");
            p.PlainWalls.Add("G9");
            foreach ((float z, float from, float to, float lintel) in DoorsAlongX) p.DoorAlongX(z, from, to, lintel);
            foreach ((float x, float from, float to, float lintel) in DoorsAlongZ) p.DoorAlongZ(x, from, to, lintel);

            p.BlindAlley(-22, 3.5f, Vector3.left);
            p.BlindAlley(22, 3.5f, Vector3.right);
            // The gate where the beer comes in, and where the fire ate the wall of room 8.
            p.BlindAlley(West, 36.5f, Vector3.left);
            p.BlindAlley(East, 42.8f, Vector3.right);
            p.BlindAlley(-22, 56.5f, Vector3.left);
            p.BlindAlley(22, 56.5f, Vector3.right);
            p.HouseSpawn(-8.8f, 7.9f, -8.8f, 14.1f);
            p.HouseSpawn(6.1f, 46.9f, 6.1f, 52.1f);

            foreach ((string zone, string name, float x, float z, float sizeX, float sizeZ, float height) in Solids) p.Obstacle(zone, name, x, z, sizeX, sizeZ, height);
            foreach ((string name, float x0, float x1, float z0, float z1) in Rooms)
                p.Solid(name, "Ceiling", new Vector3((x0 + x1) * 0.5f, CeilingBottom + 0.1f, (z0 + z1) * 0.5f), new Vector3(x1 - x0 - LevelBuilder.WallThickness, 0.2f, z1 - z0 - LevelBuilder.WallThickness), "M_Wall");
            // The mouths of the two alleys are as high as the wall: a beam, and a roller door that was pushed half way up.
            p.Solid("T", "Beam", new Vector3(West, 3.2f, 36.5f), new Vector3(LevelBuilder.WallThickness, 1.6f, LevelBuilder.AlcoveWidth), "M_Wall");
            p.Solid("R8", "Beam", new Vector3(East, 3.3f, 42.8f), new Vector3(LevelBuilder.WallThickness, 1.4f, LevelBuilder.AlcoveWidth), "M_Wall");

            p.Obstacle("G0", "Tricycle", -9.6f, 5.6f, 2.5f, 1.2f, 1.2f);
            p.Obstacle("G9", "Barrier 1", 8.6f, 57f, 3f, 0.6f, 1.2f);
            p.Furnish(new[]
            {
                new Item("G0", "St_Motorbike_Blue", 12.7f, 5.95f, 92f, Parked), new Item("G0", "Motorbike_Street", 13.6f, 5.95f, 87f, Parked), new Item("G9", "Trash_Pile", -13.6f, 53.8f, 0f, Heap),
                new Item("G9", "Trash_Pile", 5.2f, 53.8f, 0f, Heap), new Item("G9", "Motorbike_Fallen", -15.8f, 57.6f, 30f, Fallen),
                new Item("M", "St_Motorbike_White", 10.8f, 7.75f, 178f, Parked), new Item("M", "Motorbike_Covered", 10.85f, 8.75f, 184f, Parked), new Item("M", "St_Motorbike_Black", 10.75f, 9.75f, 181f, Parked)
            });

            p.Pickup(PickupKind.Medkit, -10.9f, 14.3f, LevelBuilder.TableHeight);
            p.Pickup(PickupKind.Medkit, 9.4f, 52.35f, LevelBuilder.TableHeight);
            p.Pickup(PickupKind.AmmoBox, 5.75f, 13.6f);
            p.Pickup(PickupKind.AmmoBox, 11.2f, 21.2f);
            p.Pickup(PickupKind.AmmoBox, -11.2f, 33.6f);
            p.Pickup(PickupKind.AmmoBox, 11.2f, 35.6f);
            p.Pickup(PickupKind.AmmoBox, -20.8f, 6f);
            p.Pickup(PickupKind.AmmoBox, 20.8f, 59f);

            p.Lamp("G0", LampKind.Pole, -16f, South, 180f, live: true);
            p.Lamp("G0", LampKind.Wall, 17f, 0f, 0f);
            p.Lamp("G9", LampKind.Wall, -15f, North, 0f);
            p.Lamp("G9", LampKind.Pole, 14f, North, 0f, live: true);
            p.Stain(4.4f, 4.4f, 1.7f);
            p.Stain(-3.4f, 21.4f, 1.5f);
            p.Stain(6.4f, 31.8f, 1.6f);
            p.Stain(3.7f, 43.4f, 1.5f);
        }

        public void Dress(LevelPlan p) => KaraokeArt.Dress(p);

        public IEnumerable<RouteNode> Enter(LevelPlan p, int door)
        {
            yield return p.Node(StageJoint.Doors[door], 3.5f);
            yield return p.Node(1f, 5.2f);
            yield return p.Node(-1.4f, 11f);
            yield return p.Node(-3.65f, 16.4f);
        }

        public IEnumerable<RouteNode> Leave(LevelPlan p, int door)
        {
            // Where two ways meet and not between them: any stretch may be blocked, and there is always another.
            yield return p.Node(-3.65f, 29f);
            yield return p.Node(3.65f, 31.7f);
            yield return p.Node(3.65f, 44.9f);
            yield return p.Node(0f, 50.4f);
            yield return p.Node(0f, 55.4f);
        }

        public (Vector3 Back, float Yaw) Switch(LevelPlan p, int door) => (p.At(StageJoint.Doors[door] + (door == 2 ? -3f : 3f), 1.2f, 59.85f), 180f);

        public Vector3 Anchor(LevelPlan p) => p.At(-1.4f, 11f);

        /// <summary>What a match may choose from. Nothing here takes part in the baked light, but it stands between these walls.</summary>
        internal static readonly LevelRogueParts Rogue = new LevelRogueParts
        {
            Groups = new[]
            {
                // Somebody dragged the sofas into the corridor; around it lead rooms 1 and 2, or the way of the staff.
                new[]
                {
                    new LevelRogueParts.Item("Barricade_Furniture", -3.65f, 23.4f), new LevelRogueParts.Item("Crate_Stack", 0.2f, 47.6f, 12f)
                },
                // The passage of the staff and the last corridor: through the rooms or through the beer.
                new[]
                {
                    new LevelRogueParts.Item("Crate_Stack", 9.5f, 22.9f, 5f), new LevelRogueParts.Item("Crate_Stack", 10.55f, 22.9f, -8f), new LevelRogueParts.Item("Fence_Steel", 11.2f, 23.7f, 80f),
                    new LevelRogueParts.Item("Barricade_Furniture", 3.65f, 39.7f)
                },
                // The end of the back passage and the door to the beer: past the VIP room and on through the middle.
                new[]
                {
                    new LevelRogueParts.Item("Barricade_Furniture", 10.35f, 28.9f), new LevelRogueParts.Item("Crate_Stack", -4.6f, 31.15f, 8f), new LevelRogueParts.Item("Crate_Stack", -4.6f, 32.25f, -6f),
                    new LevelRogueParts.Item("Sandbag_Wall_2m", -1.5f, 52f)
                }
            },
            // Three rounds for the night guard: the lobby, the long corridor with the VIP room, and the back.
            Rounds = new[]
            {
                new GuardPath { A = new Vector3(3.4f, 0f, 10.2f), B = new Vector3(-6.2f, 0f, 12.6f), C = new Vector3(-3.65f, 0f, 19.4f) },
                new GuardPath { A = new Vector3(-3.65f, 0f, 28.4f), B = new Vector3(7.6f, 0f, 31.7f), C = new Vector3(10.3f, 0f, 27f) },
                new GuardPath { A = new Vector3(3.65f, 0f, 45f), B = new Vector3(-3.6f, 0f, 49.4f), C = new Vector3(-8.9f, 0f, 51.6f) }
            }
        };
    }
}
