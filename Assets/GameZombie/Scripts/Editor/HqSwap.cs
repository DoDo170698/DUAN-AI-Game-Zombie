using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace GameZombie.Editor
{
    /// <summary>
    /// Plain things of the kit give their place to things of the library. Only the picture changes: the box that a match feels, the way-finding and what lies on the
    /// old thing stay as they are. The new one is made to fit the room of the old one, not more than 15 % larger or smaller; where nothing fits, the old one stays.
    /// </summary>
    internal static class HqSwap
    {
        private const float Share = 0.15f, Slack = 0.05f;
        /// <summary>What is lower than this throws no shadow.</summary>
        internal const float Low = 0.5f;

        /// <summary>A piece of the kit in the scene, with the corners that it has in its own metres.</summary>
        internal struct Old
        {
            public string Piece;
            public Vector3 Origin, Right, Up, Forward, Min, Max;
            /// <summary>What it costs itself, at its finest: what comes in its place pays only for the rest.</summary>
            public int Triangles;
            /// <summary>Comes and goes with the match: its new picture has to hang beside the old one.</summary>
            public bool Rogue;
            /// <summary>Only in the Editor.</summary>
            public Transform Thing;
        }

        /// <summary>A thing of the library and the room it has to fill, in the metres of the old piece.</summary>
        private readonly struct Part
        {
            public readonly string Family;
            public readonly Vector3 Min, Max;
            public readonly float Yaw, Lean, Roll, Twist;
            /// <summary>Its long side may lie along x or along z in the library: whichever way fits.</summary>
            public readonly bool Any;
            /// <summary>Fruit lies in it.</summary>
            public readonly bool Full;

            public Part(string family, float x0, float x1, float y0, float y1, float z0, float z1, float yaw = 0f, float lean = 0f, float roll = 0f, float twist = 0f, bool any = false, bool full = false)
            {
                (Family, Min, Max) = (family, new Vector3(x0, y0, z0), new Vector3(x1, y1, z1));
                (Yaw, Lean, Roll, Twist, Any, Full) = (yaw, lean, roll, twist, any, full);
            }
        }

        /// <summary>One way to replace a piece.</summary>
        private sealed class Recipe
        {
            /// <summary>Most triangles for each of its things.</summary>
            public int Most = 3000;
            /// <summary>Not every piece needs it: how many of the same kind in a hundred, and how many in a stage.</summary>
            public float Chance = 1f;
            public int Limit = 1000;
            /// <summary>Only for what comes and goes with the match, or only for what does not.</summary>
            public bool? Rogue;
            public Part[] Parts;
        }

        private static readonly Dictionary<string, Recipe[]> Table = new Dictionary<string, Recipe[]>
        {
            ["Barrier_Concrete_3m"] = One(600, new Part("Hq_ConcreteRoadBarrier02", -1.49f, -0.003f, 0f, 1.26f, -0.29f, 0.29f), new Part("Hq_ConcreteRoadBarrier02", 0.003f, 1.49f, 0f, 1.26f, -0.29f, 0.29f, 180f)),
            ["Generator_Portable"] = One(1800, new Part("Hq_PortableGenerator", -0.42f, 0.38f, 0f, 0.59f, -0.28f, 0.42f), new Part("Hq_MetalJerrycan", -0.8f, -0.44f, 0f, 0.46f, -0.02f, 0.15f, twist: 74f)),
            ["Crate_Stack"] = new[]
            {
                new Recipe
                {
                    Most = 450, Parts = new[]
                    {
                        new Part("Hq_WoodenCrate01", -0.46f, 0.46f, 0f, 0.396f, -0.46f, -0.01f), new Part("Hq_WoodenCrate01", -0.45f, 0.47f, 0f, 0.396f, 0.01f, 0.46f, 180f),
                        new Part("Hq_WoodenCrate01", -0.47f, -0.02f, 0.396f, 0.792f, -0.46f, 0.46f, 90f, twist: 1.5f), new Part("Hq_WoodenCrate01", 0f, 0.45f, 0.396f, 0.792f, -0.45f, 0.47f, 270f, twist: -2f),
                        new Part("Hq_WoodenCrate01", -0.46f, 0.46f, 0.792f, 1.188f, -0.44f, 0.01f, twist: 4f), new Part("Hq_PlasticJerrycan", -0.3f, -0.03f, 0.792f, 1.112f, 0.08f, 0.42f, twist: -9f)
                    }
                },
                // Four drums and what is poured out of them.
                new Recipe
                {
                    Most = 700, Parts = new[]
                    {
                        new Part("Hq_Barrel02", -0.5f, -0.005f, 0f, 0.88f, -0.5f, -0.005f), new Part("Hq_Barrel02", 0.005f, 0.5f, 0f, 0.88f, -0.5f, -0.005f, 90f), new Part("Hq_Barrel02", -0.5f, -0.005f, 0f, 0.88f, 0.005f, 0.5f, 180f), new Part("Hq_Barrel02", 0.005f, 0.5f, 0f, 0.88f, 0.005f, 0.5f, 270f),
                        new Part("Hq_IndustrialPasticContainer", -0.47f, 0f, 0.88f, 1.24f, -0.32f, 0.3f, twist: 5f), new Part("Hq_PlasticJerrycan", 0.12f, 0.4f, 0.88f, 1.2f, -0.3f, 0.04f, twist: 25f)
                    }
                },
                // Empty crates of plastic, as the wholesale market sends them back. Two are missing from the last row.
                new Recipe { Most = 450, Parts = Enumerable.Range(0, 24).Where(i => i != 19 && i != 22).Select(i => Plastic(i % 2 * 0.48f - 0.24f, i / 6, i / 2 % 3 * 0.305f - 0.305f, i * 7 % 5 * 0.7f - 1.4f)).ToArray() }
            },
            ["Tire_Stack"] = One(400, Enumerable.Range(0, 3).Select(i => new Part("Hq_OldTyre", -0.3f + i % 2 * 0.02f, 0.3f + i % 2 * 0.02f, i * 0.146f, (i + 1) * 0.146f, -0.31f, 0.29f, lean: 90f, twist: i * 47f)).ToArray()),
            ["Luggage_Set"] = One(600,
                new Part("Hq_VintageSuitcase", -0.95f, -0.26f, 0f, 0.24f, -0.4f, 0.17f, lean: 90f, twist: 4f), new Part("Hq_VintageSuitcase", -0.92f, -0.23f, 0.24f, 0.48f, -0.38f, 0.19f, lean: 90f, twist: -9f),
                new Part("Hq_VintageSuitcase", -0.1f, 0.59f, 0f, 0.57f, -0.42f, -0.18f, twist: -6f), new Part("Hq_VintageSuitcase", 0.05f, 0.74f, 0f, 0.57f, 0.14f, 0.38f, twist: 16f)),
            ["Trash_Bin"] = One(800, new Part("Hq_MetalTrashCan", -0.33f, 0.33f, 0f, 1.07f, -0.42f, 0.39f)),
            ["Wardrobe_Wood"] = Any(1400, new Part("Hq_DrawerCabinet", -0.64f, 0.64f, 0f, 2.12f, -0.29f, 0.3f), new Part("Hq_WoodenBookshelfWorn", -0.64f, 0.64f, 0f, 2.12f, -0.29f, 0.3f), new Part("Hq_ChineseCabinet", -0.55f, 0.55f, 0f, 2.12f, -0.29f, 0.17f)),
            ["Fridge_Small"] = One(1200, new Part("Hq_FridgeOld", -0.3f, 0.28f, 0f, 1.4f, -0.3f, 0.38f)),
            ["Sofa_Wood"] = One(1500, new Part("Hq_ChineseSofa", -0.905f, 0.905f, 0f, 0.99f, -0.4f, 0.39f)),
            ["Table_Tea"] = One(1000, new Part("Hq_ModernCoffeeTable01", -0.5f, 0.5f, 0f, 0.54f, -0.25f, 0.25f, any: true)),
            ["Bench_Waiting"] = One(1100, new Part("Hq_ModularStreetSeating", -1.095f, 1.095f, 0f, 0.82f, -0.33f, 0.26f)),
            ["Fan_Standing"] = One(1200, new Part("Hq_FanStanding", -0.33f, 0.3f, 0f, 1.26f, -0.3f, 0.25f)),
            // Two cupboards, chairs and a drum: what a family drags before its door.
            ["Barricade_Furniture"] = One(1000,
                new Part("Hq_DrawerCabinet", -1.5f, 0.38f, 0f, 1.14f, -0.42f, 0.07f, roll: 90f, twist: 3f), new Part("Hq_PaintedWoodenCabinet", 0.38f, 1.5f, 0f, 1.18f, -0.5f, 0.1f, twist: -4f),
                new Part("Hq_PaintedWoodenChair01", -1.35f, -0.88f, 1.14f, 1.68f, -0.55f, 0.41f, lean: 90f, twist: 12f), new Part("Hq_PaintedWoodenChair01", -0.55f, -0.12f, 0f, 0.96f, 0.1f, 0.64f, twist: 25f),
                new Part("Hq_WoodenCrate01", 0.45f, 1.28f, 1.18f, 1.53f, -0.4f, 0.01f, twist: 9f), new Part("Hq_Barrel02", 0.72f, 1.21f, 0f, 0.88f, 0.12f, 0.6f)),
            ["St_HuTieu_Cart"] = new[] { new Recipe { Most = 4000, Chance = 0.55f, Rogue = true, Parts = new[] { new Part("Hq_FoodCart", -1.24f, 1.24f, 0f, 2.1f, -0.62f, 0.66f, any: true) } } },
            ["Bus_Coach"] = new[] { new Recipe { Most = 6000, Rogue = false, Parts = new[] { new Part("Hq_BusAbandoned", -5f, 5f, 0f, 2.99f, -1.38f, 1.38f, any: true) } } },
            ["St_Bicycle"] = One(2000, new Part("Hq_BicycleOld", -0.88f, 0.88f, 0f, 0.99f, -0.29f, 0.29f, 90f)),
            // The seller stands behind it, where it is highest.
            ["Stall_Vegetable"] = new[]
            {
                new Recipe
                {
                    Most = 450, Chance = 0.4f, Parts = Chests((-0.8f, -0.32f, 3), (0f, -0.32f, 2), (0.81f, -0.32f, 2), (-0.8f, 0.12f, 1), (0f, 0.12f, 1), (0.81f, 0.12f, 1)).Concat(new[]
                    {
                        Bowl(-0.8f, 1.01f, -0.32f), Bowl(0.02f, 0.675f, -0.32f), Bowl(0.86f, 0.675f, -0.31f), Bowl(-0.86f, 0.34f, 0.16f), Bowl(-0.28f, 0.34f, 0.18f), Bowl(0.3f, 0.34f, 0.16f), Bowl(0.87f, 0.34f, 0.18f)
                    }).ToArray()
                },
                // The other seller has boxes with lids.
                new Recipe
                {
                    Most = 600, Chance = 0.4f, Parts = Chests((-0.8f, -0.36f, 2), (0.02f, -0.36f, 2), (0.82f, -0.36f, 3)).Concat(new[]
                    {
                        new Part("Hq_PlasticContainer", -1.2f, -0.3f, 0f, 0.43f, -0.13f, 0.5f, twist: 2f), new Part("Hq_PlasticContainer", -0.27f, 0.63f, 0f, 0.43f, -0.12f, 0.51f, 180f, twist: -1.5f), new Part("Hq_WickerBasket02", -0.13f, 0.21f, 0.672f, 0.872f, -0.49f, -0.24f, twist: 14f),
                        Bowl(-0.97f, 0.43f, 0.19f), Bowl(-0.49f, 0.43f, 0.2f), Bowl(0.2f, 0.43f, 0.19f), Bowl(0.92f, 0f, 0.24f), Bowl(-0.78f, 0.675f, -0.36f), Bowl(0.82f, 1.01f, -0.36f)
                    }).ToArray()
                },
                // The third has them in steps, one kind of fruit in every column.
                new Recipe
                {
                    Most = 450, Chance = 0.6f, Parts = Enumerable.Range(0, 30).Select(i =>
                    {
                        // Three on top of each other behind, two before them, one in front.
                        int k = i % 6, row = k < 3 ? 0 : k < 5 ? 1 : 2, high = k < 3 ? k : k < 5 ? k - 3 : 0;
                        return Plastic(i / 6 * 0.482f - 0.964f, high, row * 0.285f - 0.37f, i * 5 % 7 * 0.5f - 1.5f, high == 2 - row);
                    }).ToArray()
                }
            },
            ["Basket_Tomato"] = One(500, Bowl(0f, 0f, 0f)),
            ["Basket_Chayote"] = One(500, Bowl(0f, 0f, 0f)),
            ["Bucket_Set"] = new[] { new Recipe { Most = 700, Chance = 0.6f, Parts = new[] { new Part("Hq_PlasticBasin", -0.68f, -0.23f, 0f, 0.2f, -0.28f, 0.17f), new Part("Hq_PlasticBottleGallon", -0.18f, -0.01f, 0f, 0.27f, -0.14f, -0.01f, twist: 24f), new Part("Hq_MetalJug", 0.04f, 0.24f, 0f, 0.29f, -0.06f, 0.13f, twist: 70f) } } }
        };

        private static readonly string[] Bikes = { "Motorbike_Street", "St_Motorbike_Blue", "St_Motorbike_Black", "St_Motorbike_White" };
        /// <summary>So many motorbikes are of another make, or a bicycle stands in the row. They look along z and those of the kit along x, and they are cheaper.</summary>
        private const float OtherMake = 0.44f;
        private static readonly (int Weight, Recipe Way)[] Makes =
        {
            (9, new Recipe { Most = 3000, Parts = new[] { new Part("Hq_MotorbikeCub", -0.93f, 0.93f, 0f, 1.1f, -0.38f, 0.38f, 90f) } }), (7, new Recipe { Most = 3000, Parts = new[] { new Part("Hq_ScooterOld", -0.88f, 0.88f, 0f, 1.3f, -0.34f, 0.34f, 90f) } }),
            (4, new Recipe { Most = 2000, Parts = new[] { new Part("Hq_BicycleOld", -0.9f, 0.9f, 0f, 0.99f, -0.29f, 0.29f, 90f) } })
        };

        /// <summary>Columns of shut chests: the middle of each, and how many lie on top of each other.</summary>
        private static Part[] Chests(params (float X, float Z, int High)[] columns) => columns.SelectMany((c, k) => Enumerable.Range(0, c.High).Select(i =>
            new Part("Hq_WoodenCrate01", c.X - 0.41f, c.X + 0.41f, i * 0.336f, i * 0.336f + 0.34f, c.Z - 0.205f, c.Z + 0.205f, (k + i) % 2 * 180f, twist: (k * 5 + i * 3) % 7 - 3f))).ToArray();

        /// <summary>A crate of plastic in a pile: the middle of its foot, and how many are under it.</summary>
        private static Part Plastic(float x, int under, float z, float twist, bool full = false) => new Part("Hq_PlasticCrate03", x - 0.24f, x + 0.24f, under * 0.268f, (under + 1) * 0.268f, z - 0.14f, z + 0.14f, twist: twist, full: full);

        /// <summary>A basin full of fruit.</summary>
        private static Part Bowl(float x, float y, float z) => new Part("Hq_PlasticBasin", x - 0.235f, x + 0.235f, y, y + 0.2f, z - 0.235f, z + 0.235f, full: true);

        private static Recipe[] One(int most, params Part[] parts) => new[] { new Recipe { Most = most, Parts = parts } };
        private static Recipe[] Any(int most, params Part[] parts) => parts.Select(part => new Recipe { Most = most, Parts = new[] { part } }).ToArray();

        /// <summary>Small things on the ground that go when a whole cluster comes to where they stand. It has more of the same.</summary>
        private static readonly HashSet<string> Loose = new HashSet<string>
        {
            "Potted_Plant", "Bucket_Set", "Sack_Rice", "Basket_Greens", "Stool_Red", "Stool_Blue", "Stool_Green", "Crate_Open", "Crate_Bottle", "Cardboard_Box", "Foam_Box", "Trash_Bag", "Trash_Pile", "Gas_Cylinder", "Fish_Tray"
        };

        /// <summary>Is this a piece that may give up its place?</summary>
        internal static bool Knows(string piece) => Loose.Contains(piece) || Table.ContainsKey(piece) || Bikes.Contains(piece);

        /// <summary>What a cluster may take the place of: by its number among all that stands there, its number among the old pieces.</summary>
        internal static Dictionary<int, int> Yielding(DressSite site)
        {
            var found = new Dictionary<int, int>();
            for (int i = 0; i < site.Old.Count; i++)
            {
                Old old = site.Old[i];
                if (old.Rogue || !Loose.Contains(old.Piece) || old.Origin.y > 0.3f || Carries(site, old)) continue;
                int thing = site.Taken.FindIndex(t => t.Kind != "Solid" && t.Piece == old.Piece && (t.Origin - old.Origin).sqrMagnitude < 0.0001f);
                if (thing >= 0) found[thing] = i;
            }
            return found;
        }

        /// <summary>This old piece goes for good, and so does what came in its place.</summary>
        internal static void Yield(DressSite site, DressSheet sheet, int index)
        {
            foreach ((int _, List<DressPiece> parts) in sheet.Swaps.Where(s => s.Index == index)) site.Purse.Left += Price(site.Old[index], parts);
            sheet.Swaps.RemoveAll(s => s.Index == index);
            sheet.Piles.Remove(index);
            sheet.Swaps.Add((index, new List<DressPiece>()));
        }

        /// <summary>Which things come where. Only arithmetic, so that the pictures outside the Editor come from the same call.</summary>
        internal static void Run(DressSite site, string stage, DressSheet sheet)
        {
            if (HqStock.Empty) return;
            // Not more than this for the old places: the new ones and the green want their part as well.
            site.Purse.Floor = site.Purse.Left - 60000;
            var count = new Dictionary<string, int>();
            // The green first: nothing changes a street as much.
            foreach (int index in Enumerable.Range(0, site.Old.Count).OrderBy(i => site.Old[i].Piece == "Potted_Plant" ? 0 : Bikes.Contains(site.Old[i].Piece) ? 2 : 1).ThenBy(i => i))
            {
                Old old = site.Old[index];
                // What was knocked over lies as it fell, but for a motorbike, and what somebody shall pick up lies on the old thing.
                bool fell = old.Up.normalized.y < 0.995f;
                if (fell && !Bikes.Contains(old.Piece) || Carries(site, old) || old.Piece != "Potted_Plant" && !Table.ContainsKey(old.Piece) && !Bikes.Contains(old.Piece)) continue;
                var dice = new DressDice($"{stage} swap {old.Piece} {Mathf.RoundToInt(old.Origin.x * 10f)} {Mathf.RoundToInt(old.Origin.z * 10f)}");
                Zone zone = site.ZoneAt(old.Origin);
                if (LevelDressWalls.Singing(zone)) continue;
                if (fell)
                {
                    List<DressPiece> lying = Lying(old, dice);
                    if (lying != null && site.Purse.Take(Price(old, lying))) sheet.Swaps.Add((index, lying));
                    continue;
                }
                // The two shops are the same room: what one saw last there must stand there again.
                bool shop = zone?.Kind == ZoneKind.Shop;
                if (shop) dice = new DressDice("shop swap " + old.Piece);
                List<DressPiece> parts = null;
                Recipe took = null;
                if (old.Piece == "Potted_Plant") parts = Green(site, sheet, old, dice);
                else if (Bikes.Contains(old.Piece))
                {
                    if (!dice.Chance(OtherMake)) continue;
                    int roll = dice.Whole(0, Makes.Sum(m => m.Weight)), pick = 0;
                    while ((roll -= Makes[pick].Weight) >= 0) pick++;
                    parts = Try(Makes[pick].Way, dice);
                }
                else
                {
                    Recipe[] ways = Table[old.Piece];
                    // From one of the ways on, the first that has everything and fits.
                    int first = ways.Length > 1 ? First(site, old, ways.Length, dice) : 0;
                    for (int go = 0; go < ways.Length && parts == null; go++)
                    {
                        Recipe way = ways[(first + go) % ways.Length];
                        // Fruit is part of a mesh of the street: it cannot come and go with a match.
                        if (way.Rogue != null && way.Rogue != old.Rogue || old.Rogue && way.Parts.Any(p => p.Full) || !shop && !dice.Chance(way.Chance) || Count(count, old.Piece) >= way.Limit) continue;
                        parts = Try(way, dice);
                        took = way;
                    }
                    if (parts != null) count[old.Piece] = Count(count, old.Piece) + 1;
                }
                if (parts == null || !site.Purse.Take(Price(old, parts))) continue;
                // Into the metres of the level.
                float yaw = Mathf.Atan2(old.Forward.x, old.Forward.z) * Mathf.Rad2Deg, scale = old.Up.magnitude;
                List<DressPiece> placed = parts.Select(part =>
                {
                    part.Position = old.Origin + old.Right * part.Position.x + old.Up * part.Position.y + old.Forward * part.Position.z;
                    part.Yaw += yaw;
                    part.Scale *= scale;
                    part.Part = DressPart.Hq;
                    return part;
                }).ToList();
                sheet.Swaps.Add((index, placed));
                float top = placed.Max(part => part.Corners(HqStock.Get(part.Piece).Min, HqStock.Get(part.Piece).Max).Max.y) - old.Origin.y;
                if (top > Low && placed.All(part => HqStock.Get(part.Piece).Size.y * part.Scale.y < Low)) sheet.Piles[index] = top;
                string[] wares = LevelDressWalls.Fruit;
                if (took == null || wares.Length == 0) continue;
                // What stands one behind the other is of one kind. What the old thing had left pays for it first.
                int fruit = 0;
                var rows = new Dictionary<int, string>();
                for (int i = 0; i < placed.Count; i++)
                {
                    if (!took.Parts[i].Full) continue;
                    int row = Mathf.RoundToInt(parts[i].Position.x / 0.48f);
                    if (!rows.TryGetValue(row, out string kind)) rows[row] = kind = dice.Pick(wares);
                    fruit += LevelDressWalls.Heap(sheet, placed[i], kind, dice);
                }
                site.Purse.Left -= Mathf.Max(0, fruit - Mathf.Max(0, old.Triangles - parts.Sum(Cost)));
            }
            site.Purse.Floor = 0;
        }

        /// <summary>Another make where a motorbike was knocked over: on its left side, as its own weight lays it, with its lowest point on the ground.</summary>
        private static List<DressPiece> Lying(Old old, DressDice dice)
        {
            HqThing bike = HqStock.Kinds(dice.Chance(0.6f) ? "Hq_MotorbikeCub" : "Hq_ScooterOld").FirstOrDefault();
            if (bike == null) return null;
            // Those of the library look along z and those of the kit along x.
            Vector3[] points = HqStock.Shape(bike.Name, bike.Triangles.Length / 2).Points.Select(p => new Vector3(p.z, p.y, -p.x)).ToArray();
            Vector3 up = SignSight.Rest(points), along = (Vector3.right - up * up.x).normalized, front = Vector3.Cross(along, up);
            float yaw = Mathf.Atan2(-old.Right.z, old.Right.x) * Mathf.Rad2Deg;
            var piece = new DressPiece
            {
                Part = DressPart.Hq, Piece = bike.Name, Scale = Vector3.one, Skip = bike.Skip(3000),
                Yaw = yaw + Mathf.Atan2(along.x, front.x) * Mathf.Rad2Deg, Lean = -Mathf.Asin(up.x) * Mathf.Rad2Deg, Roll = Mathf.Atan2(-up.z, up.y) * Mathf.Rad2Deg
            };
            Vector3 low = Vector3.positiveInfinity, high = Vector3.negativeInfinity;
            foreach (Vector3 point in HqStock.Shape(bike.Name, piece.Skip).Points)
            {
                Vector3 there = piece.Turn(point);
                (low, high) = (Vector3.Min(low, there), Vector3.Max(high, there));
            }
            Vector3 middle = (old.Min + old.Max) * 0.5f, over = old.Origin + old.Right * middle.x + old.Up * middle.y + old.Forward * middle.z;
            piece.Position = new Vector3(over.x - (low.x + high.x) * 0.5f, -low.y, over.z - (low.z + high.z) * 0.5f);
            return new List<DressPiece> { piece };
        }

        private static int Count(Dictionary<string, int> count, string name) => count.TryGetValue(name, out int had) ? had : 0;
        internal static int Cost(DressPiece piece) => HqStock.Get(piece.Piece).Triangles[piece.Skip];
        private static int Price(Old old, List<DressPiece> parts) => Mathf.Max(0, parts.Sum(Cost) - old.Triangles);

        /// <summary>Drums where people work, crates where they sell.</summary>
        private static int First(DressSite site, Old old, int ways, DressDice dice)
        {
            if (old.Piece != "Crate_Stack") return dice.Whole(0, ways);
            string zone = site.ZoneAt(old.Origin)?.Name ?? "";
            if (dice.Chance(zone.StartsWith("G") || zone.StartsWith("F") || zone.StartsWith("R") || zone.StartsWith("J") ? 0.62f : 0.1f)) return 1;
            return dice.Chance(0.6f) ? 2 : 0;
        }

        /// <summary>Does something to pick up rest on it? Then its top has to stay where it is.</summary>
        private static bool Carries(DressSite site, Old old)
        {
            foreach (Vector3 thing in site.Loot)
            {
                Vector3 from = thing - old.Origin;
                float x = Vector3.Dot(from, old.Right.normalized), y = Vector3.Dot(from, old.Up.normalized), z = Vector3.Dot(from, old.Forward.normalized);
                if (y > 0.2f && x > old.Min.x - 0.1f && x < old.Max.x + 0.1f && z > old.Min.z - 0.1f && z < old.Max.z + 0.1f) return true;
            }
            return false;
        }

        /// <summary>All things of a recipe in their places, or null if one is not there or does not fit.</summary>
        private static List<DressPiece> Try(Recipe recipe, DressDice dice)
        {
            var parts = new List<DressPiece>();
            foreach (Part part in recipe.Parts)
            {
                HqThing[] kinds = HqStock.Kinds(part.Family);
                bool done = false;
                for (int go = 0, first = kinds.Length > 1 ? dice.Whole(0, kinds.Length) : 0; go < kinds.Length && !done; go++)
                {
                    done = Fit(kinds[(first + go) % kinds.Length], part, 0f, recipe.Most, out DressPiece piece) || part.Any && Fit(kinds[(first + go) % kinds.Length], part, 90f, recipe.Most, out piece);
                    if (done) parts.Add(piece);
                }
                if (!done) return null;
            }
            return parts;
        }

        /// <summary>Makes a thing fill its room: the height exactly if it can, the other sides in the same measure as far as the room lets them.</summary>
        private static bool Fit(HqThing thing, Part part, float more, int most, out DressPiece piece)
        {
            piece = new DressPiece { Piece = thing.Name, Yaw = part.Yaw + more, Lean = part.Lean, Roll = part.Roll, Scale = Vector3.one, Skip = thing.Skip(most) };
            // Which side of the room each side of the thing lies along.
            var along = new int[3];
            for (int i = 0; i < 3; i++)
            {
                Vector3 axis = Vector3.zero;
                axis[i] = 1f;
                axis = piece.Turn(axis);
                along[i] = Mathf.Abs(axis.y) > 0.7f ? 1 : Mathf.Abs(axis.x) > Mathf.Abs(axis.z) ? 0 : 2;
            }
            Vector3 room = part.Max - part.Min, size = thing.Size, scale = Vector3.one;
            int up = Array.IndexOf(along, 1);
            float high = 0f;
            foreach (int i in new[] { up, (up + 1) % 3, (up + 2) % 3 })
            {
                float wanted = room[along[i]], least = Mathf.Max(1f - Share, (wanted * (1f - Share) - Slack) / size[i]), largest = Mathf.Min(1f + Share, (wanted * (1f + Share) + Slack) / size[i]);
                if (least > largest) return false;
                scale[i] = Mathf.Clamp(i == up ? wanted / size[i] : high, least, largest);
                if (i == up) high = scale[i];
            }
            piece.Scale = scale;
            Rest(thing, ref piece, new Vector3((part.Min.x + part.Max.x) * 0.5f, part.Min.y, (part.Min.z + part.Max.z) * 0.5f));
            piece.Yaw += part.Twist;
            // The twist is about the middle of the room, not about the origin of the thing.
            if (part.Twist != 0f) Rest(thing, ref piece, new Vector3((part.Min.x + part.Max.x) * 0.5f, part.Min.y, (part.Min.z + part.Max.z) * 0.5f));
            return true;
        }

        /// <summary>Puts the middle of the foot of a thing on this spot, however it is turned.</summary>
        private static void Rest(HqThing thing, ref DressPiece piece, Vector3 foot)
        {
            piece.Position = Vector3.zero;
            (Vector3 min, Vector3 max) = piece.Corners(thing.Min, thing.Max);
            piece.Position = foot - new Vector3((min.x + max.x) * 0.5f, min.y, (min.z + max.z) * 0.5f);
        }

        /// <summary>What may grow where the round bush of the kit stood: as wide as that at most, but as high as it likes.</summary>
        private static readonly string[] Bushes = { "Hq_PottedPlant02", "Hq_PottedPlant01", "Hq_FanPalm", "Hq_SnakePlant", "Hq_PachiraAquatica01", "Hq_AnthuriumBotany01", "Hq_CalatheaOrbifolia01", "Hq_PottedPlant02", "Hq_FanPalm" };

        private static List<DressPiece> Green(DressSite site, DressSheet sheet, Old old, DressDice dice)
        {
            Vector3 middle = (old.Min + old.Max) * 0.5f;
            float room = Mathf.Min(old.Max.x - old.Min.x, old.Max.z - old.Min.z) * 1.12f;
            for (int go = 0; go < 6; go++)
            {
                HqThing[] kinds = HqStock.Kinds(dice.Pick(Bushes)).Where(k => k.Size.y > 0.35f).ToArray();
                if (kinds.Length == 0) continue;
                HqThing plant = dice.Pick(kinds);
                float wide = Mathf.Max(plant.Size.x, plant.Size.z), scale = Mathf.Min(1.25f, room / wide) * dice.Range(0.92f, 1f);
                // The earth in a pot of clay is part of a mesh of the street.
                if (scale < 0.6f || plant.Size.y * scale > 1.7f || old.Rogue && Bare(plant.Name)) continue;
                var parts = new List<DressPiece>();
                float foot = 0f;
                if (Bare(plant.Name))
                {
                    // It has no pot of its own.
                    HqThing[] pots = HqStock.Kinds("Hq_PlanterPotClay");
                    if (pots.Length == 0) continue;
                    HqThing pot = dice.Pick(pots);
                    float round = Mathf.Clamp(wide * scale * 0.5f / pot.Size.x, 1f, 1.7f);
                    var vessel = new DressPiece { Piece = pot.Name, Yaw = dice.Range(0f, 360f), Scale = Vector3.one * round, Skip = pot.Skip(400) };
                    Rest(pot, ref vessel, new Vector3(middle.x, 0f, middle.z));
                    parts.Add(vessel);
                    foot = Soil(pot) * round;
                }
                parts.Add(Rooted(plant, new Vector3(middle.x, foot, middle.z), dice.Range(0f, 360f), Vector3.one * scale, 1200));
                return parts;
            }
            return null;
        }

        /// <summary>A plant with its stem, or a pot with its foot, on this spot.</summary>
        internal static DressPiece Rooted(HqThing plant, Vector3 foot, float yaw, Vector3 scale, int most)
        {
            var piece = new DressPiece { Part = DressPart.Hq, Piece = plant.Name, Yaw = yaw, Scale = scale, Skip = plant.Skip(most) };
            piece.Position = foot - piece.Turn(Vector3.Scale(HqStock.Stem(plant.Name), scale));
            return piece;
        }

        /// <summary>Is it a plant that comes without a pot?</summary>
        internal static bool Bare(string plant) => !HqStock.Stands(plant);

        /// <summary>How high the earth stands in a pot, in its own metres.</summary>
        internal static float Soil(HqThing pot)
        {
            float high = pot.Min.y + pot.Size.y * 0.78f;
            foreach (HqStock.Board board in HqStock.Boards(pot.Name))
                if (board.Height > pot.Min.y + pot.Size.y * 0.45f && board.Height < pot.Max.y - 0.005f) high = board.Height;
            return high;
        }

        // ---- In the Editor ----

        /// <summary>Shows again what an earlier build has hidden: the environment is kept from one build to the next.</summary>
        internal static void Restore(Transform art)
        {
            foreach (MeshRenderer renderer in art.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (renderer.enabled) continue;
                GameObject whole = PrefabUtility.GetNearestPrefabInstanceRoot(renderer);
                if (whole != null && Knows(Name(whole))) renderer.enabled = true;
            }
        }

        /// <summary>The piece that this is a copy of.</summary>
        private static string Name(GameObject copy)
        {
            string file = System.IO.Path.GetFileNameWithoutExtension(PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(copy));
            return file.StartsWith("PF_Env_", StringComparison.Ordinal) ? file.Substring("PF_Env_".Length) : "";
        }

        /// <summary>Every piece in the kept environment and among the things of the match that the library could replace.</summary>
        internal static void Find(Transform art, Transform rogue, List<Old> found)
        {
            foreach ((Transform root, bool goes) in new[] { (art, false), (rogue, true) })
                foreach (Transform thing in root.GetComponentsInChildren<Transform>(true))
                {
                    if (!PrefabUtility.IsAnyPrefabInstanceRoot(thing.gameObject)) continue;
                    string name = Name(thing.gameObject);
                    if (!Knows(name)) continue;
                    EnvKit.Piece piece = EnvKit.Get(name);
                    Matrix4x4 m = thing.localToWorldMatrix;
                    found.Add(new Old
                    {
                        Piece = name, Origin = thing.position, Right = m.GetColumn(0), Up = m.GetColumn(1), Forward = m.GetColumn(2), Rogue = goes, Thing = thing, Triangles = piece.triangles != null && piece.triangles.Length > 0 ? piece.triangles[0] : 0,
                        Min = new Vector3(piece.min[0], piece.min[1], piece.min[2]), Max = new Vector3(piece.max[0], piece.max[1], piece.max[2])
                    });
                }
        }

        /// <summary>Hides the old pictures and puts the new ones in their place. Boxes and obstacles are not touched.</summary>
        internal static void Show(Transform dress, DressSite site, DressSheet sheet)
        {
            if (sheet.Swaps.Count == 0) return;
            Transform kept = LevelBuilder.Child(dress, "Swaps");
            foreach ((int index, List<DressPiece> parts) in sheet.Swaps)
            {
                Old old = site.Old[index];
                Transform place = old.Rogue ? old.Thing.parent : kept;
                foreach (DressPiece part in parts)
                {
                    GameObject instance = LevelDress.Copy(place, part);
                    bool small = HqStock.Get(part.Piece).Size.y * part.Scale.y < Low;
                    foreach (MeshRenderer renderer in instance.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        if (old.Rogue) GameObjectUtility.SetStaticEditorFlags(renderer.gameObject, 0);
                        if (small) renderer.shadowCastingMode = ShadowCastingMode.Off;
                    }
                }
                if (sheet.Piles.TryGetValue(index, out float top))
                {
                    Vector3 middle = (old.Min + old.Max) * 0.5f, size = old.Max - old.Min;
                    LevelDress.Shade(place, old.Origin + old.Right * middle.x + old.Forward * middle.z, Quaternion.LookRotation(old.Forward, old.Up), new Vector3(size.x * old.Right.magnitude, top, size.z * old.Forward.magnitude));
                }
                foreach (MeshRenderer renderer in old.Thing.GetComponentsInChildren<MeshRenderer>(true)) renderer.enabled = false;
            }
            Debug.Log($"Object library: {sheet.Swaps.Count} old things gave up their place: " + string.Join(", ", sheet.Swaps.GroupBy(s => site.Old[s.Index].Piece).OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => g.Key + " " + g.Count())));
        }
    }
}
