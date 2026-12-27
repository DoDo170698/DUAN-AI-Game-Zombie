using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Editor
{
    /// <summary>
    /// What LevelRogueBuilder adds to one piece of the map, in the metres of that piece (Level_M1 for P01, P02 and P03). It is
    /// not in the file of the piece, because nothing here takes part in the baked light.
    /// </summary>
    internal sealed class LevelRogueParts
    {
        internal readonly struct Item
        {
            public readonly string Piece;
            public readonly float X, Z, Yaw, Roll;

            /// <param name="roll">Turns the piece over its long side; its lowest point then rests on the ground.</param>
            public Item(string piece, float x, float z, float yaw = 0f, float roll = 0f)
            {
                Piece = piece;
                X = x;
                Z = z;
                Yaw = yaw;
                Roll = roll;
            }
        }

        private const float Fallen = 80f;

        /// <summary>
        /// Three groups; a match switches one of them on in all pieces. Two things side by side close a lane of the market: what
        /// is left is too narrow for anybody. In streets of 4 m one side stays open by 1.6 m or more.
        /// Group 0 was given up in a hurry: carts and tables. In 1 somebody meant to hold the line: fences and concrete.
        /// Group 2 is wrecks and stalls pushed together.
        /// </summary>
        public Item[][] Groups = { new Item[0], new Item[0], new Item[0] };

        /// <summary>
        /// A pickup lies on the best free place on top of the piece of art that stands nearest to (X, Z). The first name of
        /// the list that has such a place wins.
        /// </summary>
        public (PickupKind Kind, (string Piece, float X, float Z)[] On)[] Pickups = new (PickupKind, (string, float, float)[])[0];
        public MannequinSpot[] Mannequins = new MannequinSpot[0];
        /// <summary>The night guard walks one of these.</summary>
        public GuardPath[] Rounds = new GuardPath[0];
        /// <summary>A ring is turned so that its switch stands where Switch says.</summary>
        public (float X, float Z, float SwitchX, float SwitchZ)[] Rings = new (float, float, float, float)[0];
        public Vector3 BossDoor;

        public static readonly LevelRogueParts P01 = new LevelRogueParts
        {
            Groups = new[]
            {
                new[]
                {
                    new Item("BanhMi_Cart", 7.95f, 30.6f), new Item("Stool_Red", 8.5f, 31.7f), new Item("Stool_Red", 8.2f, 29.6f, 0f, Fallen)
                },
                new[]
                {
                    new Item("Tricycle_Cargo", 8.2f, 22.4f, 90f), new Item("Fence_Steel", 23.4f, 39.15f, 90f), new Item("Trash_Bin", 24f, 38.6f, 15f)
                },
                new[]
                {
                    new Item("Motorbike_Street", 7.9f, 32.2f, 8f, Fallen), new Item("Stall_Closed", 23f, 38.85f), new Item("Crate_Stack", 24.9f, 38.75f, 8f)
                }
            },
            Pickups = new[]
            {
                (PickupKind.Medkit, new[] { ("Kitchen_Counter", 13.2f, 22.47f), ("Bed_Wood", 17.95f, 30.75f) }),
                (PickupKind.AmmoBox, new[] { ("Table_Tea", 1.4f, 21.45f), ("Sofa_Wood", 1.4f, 20.58f), ("Bed_Wood", 17.95f, 30.75f) })
            },
            Rounds = new[] { Round(7.2f, 19.2f, 6.4f, 36.6f, 19.8f, 39.6f) }
        };

        // Rows of stalls stand at z 68, 75, 82 and 89; the lanes between them are 4.1 m wide. Group 0 leads round the east side,
        // group 1 round the west side, and group 2 closes the middle twice and narrows the alley behind the market.
        public static readonly LevelRogueParts P02 = new LevelRogueParts
        {
            Groups = new[]
            {
                new[]
                {
                    new Item("Barricade_Furniture", 27.8f, 82f), new Item("Crate_Stack", 29.75f, 82f, 5f), new Item("Tricycle_Cargo", 21f, 82f),
                    new Item("Crate_Stack", 22.85f, 82.1f, -7f), new Item("Table_Folding", 24.2f, 77.6f, 25f), new Item("Chair_Plastic", 23.4f, 78.2f, 70f, Fallen),
                    new Item("Chair_Plastic", 25f, 78.3f, 200f)
                },
                new[]
                {
                    new Item("Fence_Steel", 27.22f, 75f), new Item("Fence_Steel", 29.18f, 75.1f, 4f), new Item("Motorbike_Street", 28.1f, 73.9f, 12f, Fallen),
                    new Item("Stall_Closed", 33.98f, 75f), new Item("Crate_Stack", 35.72f, 75f, 3f)
                },
                new[]
                {
                    new Item("Tricycle_Cargo", 27.5f, 68f), new Item("Crate_Stack", 29.3f, 68.1f, -5f), new Item("Stall_Dry", 27.45f, 89f),
                    new Item("Crate_Stack", 29.2f, 89f, 4f), new Item("Fence_Steel", 45.1f, 98.6f), new Item("Crate_Stack", 44.8f, 97.7f, 6f)
                }
            },
            Pickups = new[]
            {
                (PickupKind.Medkit, new[] { ("Kitchen_Counter", 35.53f, 106.6f), ("Sofa_Wood", 35.42f, 98.2f) }),
                (PickupKind.AmmoBox, new[] { ("Stall", 44.5f, 82f), ("Stall", 44.5f, 75f), ("Stall", 44.5f, 89f) }),
                (PickupKind.AmmoBox, new[] { ("Stall", 18.5f, 68f), ("Stall", 18.5f, 75f), ("Stall", 18.5f, 89f), ("Stall", 12f, 68f) })
            },
            // By the cloth stalls and in front of shutters.
            Mannequins = new[]
            {
                Spot(12.95f, 76.1f, 8f, 0), Spot(32.05f, 66.85f, 172f, 1), Spot(32.4f, 80.85f, 188f, 2), Spot(11.1f, 90.1f, -10f, 3),
                Spot(18.3f, 60.95f, 4f, 1), Spot(38f, 95.05f, 176f, 0), Spot(5.95f, 76f, 88f, 2), Spot(54.05f, 78.5f, -94f, 3)
            },
            Rounds = new[] { Round(20.2f, 79f, 34.7f, 78.6f, 34.7f, 92.4f) }
        };

        public static readonly LevelRogueParts P03 = new LevelRogueParts
        {
            Groups = new[]
            {
                new[]
                {
                    new Item("Fence_Steel", 30.8f, 133.75f, -37f), new Item("Fence_Steel", 29.3f, 132.6f, -33f), new Item("Fence_Steel", 27.75f, 131.5f, -40f)
                },
                new[]
                {
                    new Item("Barrier_Concrete_3m", 29.1f, 132.4f, -37f), new Item("Sandbag_Wall_2m", 31.2f, 134.6f, -30f)
                },
                new[]
                {
                    new Item("BanhMi_Cart", 29f, 132.8f, -50f), new Item("Motorbike_Street", 31.2f, 134.7f, 20f, Fallen), new Item("Table_Folding", 27.4f, 131.5f, 30f)
                }
            },
            Pickups = new[]
            {
                (PickupKind.Medkit, new[] { ("Bench_Waiting", 39.3f, 153.45f) }),
                (PickupKind.AmmoBox, new[] { ("Bench_Waiting", 49.1f, 119f), ("Bench_Waiting", 52.1f, 119f) }),
                (PickupKind.AmmoBox, new[] { ("Generator_Portable", 28.9f, 153.4f), ("Sandbag_Wall_2m", 14.55f, 137.7f), ("Sandbag_Wall_2m", 14.55f, 135.6f), ("Bench_Waiting", 52.1f, 119f) })
            },
            Rings = new[] { (22f, 126f, 19f, 131.8f), (36f, 126f, 42.4f, 125f), (50f, 141f, 51.5f, 147.3f) },
            // Out of the lane behind the coach, far from the radio.
            BossDoor = new Vector3(55.2f, 0f, 125f)
        };

        /// <summary>The branches that P01 has in a stage.</summary>
        public static readonly LevelRogueParts P01Branches = new LevelRogueParts
        {
            Groups = new[]
            {
                new[] { new Item("BanhMi_Cart", 6f, 51.4f, 90f), new Item("Stool_Red", 5.6f, 53.2f, 0f, Fallen) },
                new[] { new Item("Fence_Steel", 1.2f, 47.15f, 90f), new Item("Trash_Bin", 0.6f, 46.8f, 15f), new Item("Fence_Steel", 6.1f, 55.2f, 6f) },
                new[] { new Item("Motorbike_Street", 7.9f, 50.6f, 8f, Fallen), new Item("Crate_Stack", -8.6f, 46.8f, 5f) }
            }
        };

        private static MannequinSpot Spot(float x, float z, float yaw, byte pose) => new MannequinSpot { Position = new Vector3(x, 0f, z), Yaw = yaw, Pose = pose };
        private static GuardPath Round(float ax, float az, float bx, float bz, float cx, float cz) =>
            new GuardPath { A = new Vector3(ax, 0f, az), B = new Vector3(bx, 0f, bz), C = new Vector3(cx, 0f, cz) };
    }
}
