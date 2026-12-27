using System.Collections.Generic;
using System.Linq;
using GameZombie.Sim;
using UnityEngine;
using static GameZombie.Editor.EnvLevelArt;
using static GameZombie.Editor.LevelFurniture;

namespace GameZombie.Editor
{
    /// <summary>
    /// "Bãi Giữ Xe": the lot behind the market where people leave their motorbikes. Six rows of them, 1.1 m high, from wall to
    /// wall: everybody sees and shoots over them, nobody walks through. Every row has two gaps, never in line with those of the
    /// next one, but only a few steps to the side: a longer way costs the team more than it can hold (P06 as the second piece of
    /// the first stage). Metres of a stage: middle door at x 0, south edge at z 0.
    /// </summary>
    internal sealed class P06BaiGiuXe : IStagePiece
    {
        internal const float RowHeight = 1.1f, RowDepth = 1.9f, FenceDepth = 0.5f;
        private const float West = -15f, East = 15f, South = 7f, North = 53f, BikePitch = 0.92f, RoofHeight = 2.95f;

        /// <summary>One row of the lot: its line, what stands in it from x to x, and whether it has a roof.</summary>
        private static readonly (float Z, bool Roof, (float From, float To, bool Fence)[] Runs)[] Rows =
        {
            (13f, false, new[] { (West, -10.4f, false), (-7.6f, 1.6f, false), (4.6f, East, true) }),
            (19.2f, true, new[] { (West, -3.5f, false), (-0.5f, 7f, false), (9.9f, East, false) }),
            (25.4f, false, new[] { (West, -9f, false), (-6.1f, 1.9f, false), (4.9f, East, false) }),
            (31.6f, true, new[] { (West, -2.8f, true), (0.2f, 8f, false), (10.9f, East, false) }),
            (37.8f, true, new[] { (West, -9.6f, false), (-6.7f, 2.3f, false), (5.3f, East, false) }),
            (44f, false, new[] { (West, -2f, false), (1f, 8.6f, false), (11.4f, East, false) })
        };
        private static readonly string[] Bikes =
            { "St_Motorbike_Blue", "Motorbike_Covered", "St_Motorbike_Black", "Motorbike_Street", "St_Motorbike_White", "Motorbike_Covered", "St_Motorbike_Black", "Motorbike_Covered" };

        public string Sign => "Sign_Wide_SuaXe";

        public Vector3 ShiftTo(float south) => new Vector3(0f, 0f, south);

        public void Plan(LevelPlan p)
        {
            p.Area("G0", ZoneKind.Cross, -22, 22, 0, South);
            p.Area("G1", ZoneKind.Yard, West, East, South, North);
            p.Area("G2", ZoneKind.Cross, -22, 22, North, 60);
            p.Area("G3", ZoneKind.Room, -24, West, 22, 31);
            p.Area("G4", ZoneKind.Room, East, 24, 36, 45);
            // One wide gate and a hole in the wall on either side, across from each other.
            p.DoorAlongX(South, -9, -4);
            p.DoorAlongX(South, 9, 11.4f);
            p.DoorAlongX(North, 4, 9);
            p.DoorAlongX(North, -11.4f, -9);
            p.DoorAlongZ(West, 27.6f, 29.6f, LevelBuilder.DoorHeight);
            p.DoorAlongZ(East, 39.9f, 41.9f, LevelBuilder.DoorHeight);

            p.BlindAlley(-22, 3.5f, Vector3.left);
            p.BlindAlley(22, 3.5f, Vector3.right);
            p.BlindAlley(-22, 56.5f, Vector3.left);
            p.BlindAlley(22, 56.5f, Vector3.right);
            p.HouseSpawn(-15.8f, 23f, -15.8f, 30.4f);
            p.HouseSpawn(15.8f, 37f, 15.8f, 44.2f);

            for (int row = 0; row < Rows.Length; row++)
                foreach ((float from, float to, bool fence) in Rows[row].Runs)
                    p.Obstacle("G1", "Row " + row + " " + from, (from + to) * 0.5f, Rows[row].Z, to - from, fence ? FenceDepth : RowDepth, RowHeight);
            p.Obstacle("G0", "Tricycle", 16.4f, 5.6f, 2.5f, 1.2f, 1.2f);
            p.Obstacle("G2", "Barrier 1", -4f, 57f, 3f, 0.6f, 1.2f);
            p.Obstacle("G3", "Table", -21f, 30f, 2f, 1f, LevelBuilder.TableHeight);
            p.Obstacle("G4", "Table", 21f, 37f, 2f, 1f, LevelBuilder.TableHeight);
            p.Furnish(new[]
            {
                // Whoever comes in passes the man with the tickets.
                new Item("G1", "Ticket_Booth", -11.4f, 8.1f, 0f, Booth), new Item("G1", "Bench_Waiting", -13.9f, 10.8f, 90f, Bench),
                new Item("G1", "Motorbike_Fallen", 7.6f, 22.4f, 20f, Fallen), new Item("G1", "Motorbike_Fallen", -11.4f, 34.5f, 170f, Fallen), new Item("G1", "Trash_Pile", 14.2f, 50.6f, -90f, Heap),
                new Item("G0", "Motorbike_Street", -14.6f, 6.4f, 178f, Parked), new Item("G0", "St_Motorbike_Blue", -12.5f, 6.4f, 183f, Parked), new Item("G2", "St_Motorbike_White", 13f, 53.6f, 3f, Parked),
                new Item("G2", "Trash_Pile", -15f, 53.8f, 0f, Heap),
                // Where the watchman sleeps, and where his brother-in-law repairs what fell over.
                new Item("G3", "Bed_Wood", -22.9f, 24.1f, 90f, Bed), new Item("G3", "TV_CRT", -18.6f, 22.4f, 0f, Tv), new Item("G3", "Fan_Standing", -20.6f, 22.7f, 20f), new Item("G3", "Calendar_Wall", -18f, 30.85f, 180f, y: 2f),
                new Item("G4", "Motorbike_Street", 19f, 44.3f, 176f, Parked), new Item("G4", "Kitchen_Counter", 23.5f, 41f, -90f, Kitchen), new Item("G4", "Calendar_Wall", 18f, 36.15f, 0f, y: 2f)
            });
            foreach ((string zone, string piece, float x, float z, float yaw) in new[]
                     {
                         ("G4", "Tire_Stack", 23.3f, 43.8f, 0f), ("G4", "Tire_Stack", 22.4f, 44.2f, 40f), ("G4", "Bucket_Set", 16f, 44.4f, 0f), ("G4", "Gas_Cylinder", 23.5f, 38.8f, 0f), ("G4", "Crate_Open", 18.2f, 37f, 15f),
                         ("G3", "Stool_Red", -19.4f, 24.4f, 0f), ("G3", "Debris_Paper", -19f, 27f, 60f), ("G1", "Stool_Blue", -9.6f, 9.3f, 20f), ("G1", "Tire_Stack", 14.1f, 8f, 0f), ("G1", "Potted_Plant", -3f, 7.7f, 0f),
                         // Tickets that nobody will ever ask for.
                         ("G1", "Debris_Paper", -8f, 9.4f, 30f), ("G1", "Debris_Paper", -6.2f, 10.6f, 120f), ("G1", "Debris_Paper", 3.4f, 15.6f, 80f), ("G1", "Debris_Paper", -6f, 27.4f, 10f), ("G1", "Debris_Paper", 6.8f, 40.2f, 200f)
                     })
                p.Put(zone, piece, x, z, yaw);

            p.Pickup(PickupKind.Medkit, -21f, 30f, LevelBuilder.TableHeight);
            p.Pickup(PickupKind.Medkit, 21f, 37f, LevelBuilder.TableHeight);
            p.Pickup(PickupKind.AmmoBox, -16.4f, 22.9f);
            p.Pickup(PickupKind.AmmoBox, 16.2f, 43.2f);
            p.Pickup(PickupKind.AmmoBox, 13.8f, 16f);
            p.Pickup(PickupKind.AmmoBox, -13.8f, 40.8f);
            p.Pickup(PickupKind.AmmoBox, 20.8f, 6.2f);
            p.Pickup(PickupKind.AmmoBox, -20.8f, 59f);

            p.Lamp("G0", LampKind.Pole, 6f, South, 180f, live: true);
            p.Lamp("G0", LampKind.Wall, -17f, 0f, 0f);
            p.Lamp("G1", LampKind.Pole, West, 34.7f, 90f, live: true, shadows: true);
            p.Lamp("G1", LampKind.Pole, East, 22.3f, -90f);
            p.Lamp("G1", LampKind.Pole, -2f, North, 180f, live: true);
            p.Lamp("G2", LampKind.Wall, -13f, North, 0f);
            p.Lamp("G2", LampKind.Wall, 14f, North, 0f);
            p.TubeLamp("G3", -19.5f, 2.9f, 30.85f, 180f, 7f);
            p.TubeLamp("G4", 19.5f, 2.9f, 44.85f, 180f, 7f);
            p.TubeLamp("G1", West + 0.15f, 2.78f, 28.6f, 90f, 3.4f);
            p.TubeLamp("G1", East - 0.15f, 2.78f, 40.9f, -90f, 3.4f);
            p.Stain(-5.8f, 16.4f, 1.9f);
            p.Stain(7.2f, 34.6f, 1.8f);
            p.Stain(-1.4f, 48.2f, 2.1f);
        }

        public void Dress(LevelPlan p)
        {
            Transform props = Group("G1", "Props"), roofs = Group("G1", "Upper"), lamps = Group("G1", "Lamps");
            var steel = new HandPaint.Shape();
            void Post(float x, float z, float height) => steel.Bar(p.At(x, 0f, z), p.At(x, height, z), 0.07f, 0.07f);
            int bike = 0;
            for (int row = 0; row < Rows.Length; row++)
            {
                (float z, bool roof, (float From, float To, bool Fence)[] runs) = Rows[row];
                foreach ((float from, float to, bool fence) in runs)
                {
                    if (fence) Chained(props, steel, p, from, to, z);
                    else
                    {
                        int count = Mathf.FloorToInt((to - from) / BikePitch);
                        for (int i = 0; i < count; i++, bike++)
                        {
                            // Parked by one hand, so nearly straight; some were ridden in front first.
                            float x = from + (i + 0.5f) * (to - from) / count, turn = 90f + 5f * Mathf.Sin(bike * 2.4f) + (bike % 5 == 2 ? 180f : 0f);
                            Place(props, Bikes[bike * 7 % Bikes.Length], p.At(x, 0f, z + 0.05f * Mathf.Sin(bike * 5.1f)), turn);
                        }
                    }
                }
                // The letter of the row on its first post, for whoever comes in and for whoever looks for the others.
                float sign = runs[runs.Length - 1].From + 0.35f;
                if (!roof) Post(sign, z, 2f);
                string letter = ((char)('A' + row)).ToString();
                HandPaint.Board(props, p.At(sign, 1.8f, z - 0.05f), 180f, new Vector2(0.42f, 0.5f), "MetalBlue", "PlasterCream", letter);
                HandPaint.Board(props, p.At(sign, 1.8f, z + 0.05f), 0f, new Vector2(0.42f, 0.5f), "MetalBlue", "PlasterCream", letter);
                if (roof) Roof(roofs, lamps, steel, p, z, sign);
            }

            // The board over the gate, and the chain the watchman hangs across at night. Tonight it lies on the ground.
            Post(-8.8f, South + 0.4f, 3.7f);
            Post(-4.2f, South + 0.4f, 3.7f);
            steel.Bar(p.At(-8.8f, 3.66f, South + 0.4f), p.At(-4.2f, 3.66f, South + 0.4f), 0.07f, 0.07f);
            HandPaint.Board(props, p.At(-6.5f, 3.2f, South + 0.36f), 180f, new Vector2(3.6f, 0.9f), "MetalBlue", "PlasterCream", "GIỮ XE");
            HandPaint.Board(props, p.At(-10.3f, 1.35f, 8.99f), 0f, new Vector2(0.62f, 0.5f), "WoodPlank", "PlasterCream", "5 NGÀN");
            Light(props, "Sign", LightType.Point, p.At(-6.5f, 3.3f, South - 1f), Vector3.down, Warm, 3.4f, 7f);
            steel.Chain(p.At(-8.8f, 0.9f, South + 0.4f), p.At(-8.3f, 0.02f, South + 0.8f), 0f);
            steel.Chain(p.At(-8.3f, 0.02f, South + 0.8f), p.At(-5.2f, 0.02f, South + 1.1f), 0f);
            steel.Show(props, "Steel Of The Lot", "MetalGrey");
            Tickets(props, p);

            Bulbs(props, p.At(-14.8f, 3.9f, 10f), p.At(14.8f, 3.9f, 11f), 0.7f, 17);
            Light(props, "Bulbs", LightType.Point, p.At(1f, 3f, 10.4f), Vector3.down, Warm, 4f, 10f);
            p.Porch(Group("G0", "Lamps"), 0f, 0.15f, 0f);
            Place(props, "St_Menu_Board", p.At(-9.6f, 0f, 10.2f), 30f);
        }

        /// <summary>Two back-to-back awnings make a roof with a ridge over a row; posts and a tube at every joint.</summary>
        private static void Roof(Transform roofs, Transform lamps, HandPaint.Shape steel, LevelPlan p, float z, float first)
        {
            const float width = 3f;
            int count = Mathf.RoundToInt((East - West) / width);
            for (int i = 0; i < count; i++)
            {
                float x = West + (i + 0.5f) * width;
                foreach (float yaw in new[] { 0f, 180f })
                {
                    GameObject tin = Place(roofs, "Awning_Tin_3m", p.At(x, RoofHeight, z), yaw, new Vector3(0.96f, 1f, 1.5f));
                    if ((i * 5 + (yaw > 0f ? 2 : 0)) % 7 < 3) Swap(tin, "TinGrey", "TinRust");
                }
                if (i % 3 != 1) continue;
                Place(lamps, "Lamp_Tube", p.At(x, RoofHeight - 0.36f, z - 0.02f), 180f, new Vector3(1.3f, 1f, 1f));
                Light(lamps, "Tube", LightType.Point, p.At(x, RoofHeight - 0.55f, z - 0.2f), Vector3.down, EnvLevelArt.Tube, 3f, 9f);
            }
            steel.Bar(p.At(West, RoofHeight - 0.3f, z), p.At(East, RoofHeight - 0.3f, z), 0.06f, 0.06f);
            // Only where a row stands: a post in a gap would look like something to walk around.
            foreach ((float from, float to, bool _) in Rows.First(row => row.Z == z).Runs)
                foreach (float x in new[] { from + 0.35f, to - 0.35f }.Concat(to - from > 9f ? new[] { (from + to) * 0.5f } : new float[0]))
                    steel.Bar(p.At(x, 0f, z), p.At(x, RoofHeight - 0.3f, z), 0.07f, 0.07f);
        }

        /// <summary>Barriers with a chain through them: this part of the lot was full.</summary>
        private static void Chained(Transform props, HandPaint.Shape steel, LevelPlan p, float from, float to, float z)
        {
            int count = Mathf.RoundToInt((to - from) / 2f);
            float width = (to - from) / count;
            for (int i = 0; i < count; i++)
            {
                Place(props, "Fence_Steel", p.At(from + (i + 0.5f) * width, 0f, z), i % 2 * 180f, new Vector3(width / 1.92f, 1f, 1f));
                steel.Chain(p.At(from + i * width + 0.05f, 0.98f, z - 0.03f), p.At(from + (i + 1) * width - 0.05f, 0.98f, z - 0.03f), 0.22f);
            }
        }

        /// <summary>The numbers that hang at the window of the booth, one for every motorbike.</summary>
        private static void Tickets(Transform props, LevelPlan p)
        {
            var wire = new HandPaint.Shape();
            var paper = new HandPaint.Shape();
            for (int line = 0; line < 2; line++)
            {
                float y = 1.98f - line * 0.24f;
                wire.Bar(p.At(-12.3f, y, 9.02f), p.At(-10.7f, y, 9.02f), 0.008f, 0.008f);
                for (int i = 0; i < 12; i++)
                    if ((i + line) % 5 != 3) paper.Box(p.At(-12.2f + i * 0.13f, y - 0.06f, 9.03f + 0.004f * (i % 3)), new Vector3(0.08f, 0.11f, 0.003f));
            }
            wire.Show(props, "Ticket Wire", "MetalGrey");
            paper.Show(props, "Tickets", "PlasterCream");
        }

        public IEnumerable<RouteNode> Enter(LevelPlan p, int door)
        {
            yield return p.Node(StageJoint.Doors[door], 3.5f);
            yield return p.Node(-6.5f, 5.2f);
            yield return p.Node(-6.5f, 10.2f);
            yield return p.Node(0.5f, 16.1f);
        }

        public IEnumerable<RouteNode> Leave(LevelPlan p, int door)
        {
            // In the lanes and not in the gaps: any gap may be blocked, and there is always another.
            yield return p.Node(0.8f, 22.3f);
            yield return p.Node(1.1f, 28.5f);
            yield return p.Node(1.3f, 34.7f);
            yield return p.Node(1.8f, 40.9f);
            if (door == 0) yield return p.Node(-10.2f, 50.4f);
            else yield return p.Node(6.5f, 51f);
        }

        public (Vector3 Back, float Yaw) Switch(LevelPlan p, int door) => (p.At(StageJoint.Doors[door] + (door == 2 ? -3f : 3f), 1.2f, 59.85f), 180f);

        public Vector3 Anchor(LevelPlan p) => p.At(-6.5f, 10.2f);

        /// <summary>What a match may choose from. Nothing here takes part in the baked light, but it stands between these rows.</summary>
        internal static readonly LevelRogueParts Rogue = new LevelRogueParts
        {
            Groups = new[]
            {
                // Each group shuts two gaps, and never both of one row.
                new[]
                {
                    new LevelRogueParts.Item("Tricycle_Cargo", -2f, 19.2f), new LevelRogueParts.Item("Tricycle_Cargo", 3.8f, 37.8f, 180f), new LevelRogueParts.Item("Crate_Stack", 10.4f, 47.6f, 10f)
                },
                new[]
                {
                    new LevelRogueParts.Item("Fence_Steel", -1.88f, 31.6f), new LevelRogueParts.Item("Fence_Steel", -0.74f, 31.75f, 6f), new LevelRogueParts.Item("Fence_Steel", 2.52f, 13f), new LevelRogueParts.Item("Fence_Steel", 3.66f, 13.12f, 5f),
                    new LevelRogueParts.Item("Sandbag_Wall_2m", -3.4f, 49.4f)
                },
                new[]
                {
                    new LevelRogueParts.Item("Motorbike_Street", 3.7f, 25.2f, 8f, 80f), new LevelRogueParts.Item("Crate_Stack", 2.5f, 26f, 5f), new LevelRogueParts.Item("Motorbike_Street", -0.8f, 44.2f, 4f, 80f),
                    new LevelRogueParts.Item("Crate_Stack", 0.4f, 44.9f, -8f)
                }
            },
            // Three rounds for the night guard: the south lanes, the middle, and the open end.
            Rounds = new[]
            {
                new GuardPath { A = new Vector3(-10f, 0f, 16.1f), B = new Vector3(9f, 0f, 16.1f), C = new Vector3(12.4f, 0f, 22.3f) },
                new GuardPath { A = new Vector3(-10f, 0f, 28.5f), B = new Vector3(8f, 0f, 28.5f), C = new Vector3(13.2f, 0f, 34.7f) },
                new GuardPath { A = new Vector3(-10f, 0f, 49f), B = new Vector3(9.5f, 0f, 49.6f), C = new Vector3(6.5f, 0f, 54.5f) }
            }
        };
    }
}
