using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GameZombie.Editor
{
    /// <summary>The scenes of the library, and which area plays which of them: houses with plants, a market with fruit, a coach stop with luggage, a yard with tyres.</summary>
    internal static partial class LevelDressWalls
    {
        /// <summary>With these there is real green.</summary>
        private const string Planted = "PottedPlant02|PottedPlant01|SnakePlant|PachiraAquatica01";
        private const string Closets = "DrawerCabinet|PaintedWoodenCabinet|WoodenBookshelfWorn|PaintedWoodenCabinet02|ChineseCabinet", Racks = "SteelFrameShelves02|SteelFrameShelves01|WoodenDisplayShelves01";
        private const string Seats = "PaintedWoodenStool|WoodenStool01|ChineseStool", Chair = "PaintedWoodenChair01|PaintedWoodenChair02";
        /// <summary>What fruit lies in: many crates and baskets of plastic, which cost next to nothing, and a few finer things between them.</summary>
        private const string Basins = "PlasticCrate03|PlasticBasket_1|PlasticCrate03|PlasticBasket_2|WickerBasket01|PlasticBasin", Boxes_ = "PlanterBox01|IndustrialPasticContainer|PlasticCrate03|PlasticCrate03";
        private static readonly string[] Keepsakes = { "Television02", "VintageRadioTransceiver", "CassettePlayer", "PlasticThermos", "AlarmClock01", "CeramicVase01", "PotEnamel01", "Lantern01", "MetalJug", "PottedPlant04" };
        private static readonly string[] Kitchenware = { "BrassPot01", "PotEnamel01", "BrassPan01", "MetalJug", "PlasticThermos", "RiceCooker", "PlasticBasin", "WickerBasket02", "CeramicVase01" };
        private static readonly string[] Spares = { "OilTin", "MetalToolbox", "PlasticJerrycan", "MetalJerrycan", "RustedWheelRim01", "PlasticBottleGallon", "MetalJerrycanGreen" };

        // Name, metres along the wall, weight, what it cannot do without, what it does.
        private static readonly HqScene
            Garden = new HqScene("garden", 2f, 6, Planted, Play.Garden), Step = new HqScene("step", 1.15f, 4, Planted, Play.Step), Trough_ = new HqScene("planter", 1.1f, 3, "PlanterBox01,Fern02|PeriwinklePlant", Play.Planter), Palm = new HqScene("palm", 0.85f, 2, Planted, Play.Palm, true),
            Cupboard = new HqScene("cupboard", 2f, 2, Closets, Play.Cupboard, true), Chairs = new HqScene("chairs", 1.7f, 2, Chair, Play.Chairs), Wash = new HqScene("wash", 1.8f, 3, "PlasticBasin|PlasticBasket", Play.Wash), Sweep = new HqScene("sweep", 0.8f, 2, "WoodenBroom|PlasticBroom", Play.Sweep, true),
            Gas = new HqScene("gas", 1.1f, 1, "SmallLpgTank", Play.Gas), Works = new HqScene("works", 1.6f, 1, "CementBag", Play.Works, true), Ladder = new HqScene("ladder", 1.25f, 1, "WoodenLadder", Play.Ladder, true), Slippers = new HqScene("shoes", 0.95f, 2, "FlipFlops|RubberBoots", Play.Shoes), Junk = new HqScene("junk", 1.5f, 1, "Television01|Television02", Play.Junk),
            Crates = new HqScene("fruit", 1.75f, 6, "WoodenCrate01|" + Boxes_, Play.Crates), Baskets = new HqScene("baskets", 1.5f, 4, Basins, Play.Baskets), Drums = new HqScene("drums", 1.45f, 2, "Barrel02|IndustrialPasticContainer", Play.Drums),
            Luggage = new HqScene("luggage", 1.9f, 5, "VintageSuitcase", Play.Luggage), Barriers = new HqScene("barrier", 1.75f, 2, "ConcreteRoadBarrier02", Play.Barrier), Cans = new HqScene("cans", 1.2f, 2, "MetalJerrycan|PlasticJerrycan|MetalJerrycanGreen", Play.Cans),
            Cooking = new HqScene("cooking", 1.9f, 4, "SmallLpgTank|PlasticBasin,BrassPot01|PotEnamel01|MetalJug", Play.Cooking), Bottles = new HqScene("bottles", 1.35f, 3, "WoodenCrate01,WineBottles01", Play.Bottles), Tools = new HqScene("tools", 1.8f, 4, "MetalToolChest|MetalToolbox", Play.Tools, true), Tyres = new HqScene("tyres", 1.75f, 4, "OldTyre", Play.Tyres),
            Rack = new HqScene("rack", 1.5f, 2, "SteelFrameShelves02|SteelFrameShelves01", Play.Rack, true), Cabinet = new HqScene("cabinet", 1.15f, 1, "UtilityBox01|UtilityBox02", Play.Cabinet, true),
            Chests = new HqScene("chests", 0.95f, 3, "WoodenCrate01", Play.Chests, true), Vat = new HqScene("vat", 0.85f, 3, "Barrel02|Barrel03", Play.Vat, true), Hedge = new HqScene("hedge", 2f, 4, "PachiraAquatica01|PottedPlant01", Play.Hedge, true), Pillar = new HqScene("pillar", 1.25f, 3, "PlasticJerrycan|PlasticBasin", Play.Pillar, true),
            Racked = new HqScene("racked", 1.25f, 2, Racks, Play.Racked, true), Ride = new HqScene("bike", 1.95f, 4, "", s => Bikes(s, 1)), Rides = new HqScene("bikes", 3.75f, 4, "", s => Bikes(s, 2)), Sign = new HqScene("sign", 0.6f, 1, "WetFloorSign01|KoreanFireExtinguisher01", Play.Sign),
            Pushbike = new HqScene("bicycle", 2f, 3, "BicycleOld", Play.Pushbike), Doors = new HqScene("doors", 1.35f, 1, "DoorOld", Play.Doors, true), Icebox = new HqScene("fridge", 1.5f, 1, "FridgeOld", Play.Icebox, true);

        private static readonly Dictionary<Trade, HqScene[]> HqDecks = new Dictionary<Trade, HqScene[]>
        {
            [Trade.Home] = new[] { Garden, Garden, Step, Trough_, Palm, Ride, Rides, Cupboard, Chairs, Chairs, Wash, Sweep, Slippers, Gas, Works, Ladder, Junk, Cabinet, Hedge, Hedge, Vat, Racked, Pushbike, Pushbike, Doors },
            [Trade.Market] = new[] { Crates, Baskets, Baskets, Drums, Bottles, Step, Sweep, Garden, Cans, Cabinet, Chests, Pillar, Vat, Racked },
            [Trade.Coach] = new[] { Luggage, Luggage, Barriers, Cans, Chairs, Garden, Works, Sign, Drums, Cabinet, Sweep, Chests, Hedge, Vat },
            [Trade.Yard] = new[] { Wash, Wash, Wash, Slippers, Step, Garden, Cupboard, Cupboard, Chairs, Ride, Gas, Junk, Junk, Sweep, Ladder, Trough_, Vat, Racked, Hedge, Pushbike, Doors, Icebox, Icebox },
            [Trade.Eat] = new[] { Cooking, Cooking, Bottles, Bottles, Garden, Step, Palm, Baskets, Chairs, Gas, Sweep, Sign, Cabinet, Pillar, Pillar, Chests, Hedge, Vat, Icebox },
            [Trade.Park] = new[] { Tools, Tools, Tyres, Tyres, Cans, Cans, Rack, Works, Works, Drums, Step, Cabinet, Sweep, Vat, Chests, Pillar, Pushbike },
            [Trade.Joint] = new[] { Garden, Step, Ride, Rides, Works, Drums, Cans, Cabinet, Barriers, Junk, Tyres, Sweep, Vat, Chests, Hedge, Pillar, Pushbike, Doors }
        };

        // Inside the light comes from the lamp of the room: fewer things, on boards and in corners.
        private static readonly HqScene
            Boards = new HqScene("boards", 1.3f, 4, Racks + "|WoodenBookshelfWorn", Play.Boards, true), Console = new HqScene("console", 1.8f, 3, "ChineseConsoleTable", Play.Console), Dresser = new HqScene("dresser", 1.35f, 3, Closets, Play.Dresser, true),
            Potrack = new HqScene("potrack", 1.25f, 4, Racks, Play.Potrack, true), Corner = new HqScene("corner", 0.8f, 2, Planted, Play.Palm), Altar = new HqScene("altar", 2.05f, 5, "ChineseCommode|ChineseConsoleTable,IncenseBurner", Play.Altar, true), Tank = new HqScene("fish tank", 2f, 2, "ChineseCommode,Aquarium", Play.Tank);
        private static readonly HqScene[] HqLiving = { Altar, Boards, Console, Dresser, Corner, Luggage, Slippers, Chairs, Junk, Sweep, Icebox, Tank }, HqKitchen = { Potrack, Cooking, Wash, Baskets, Bottles, Sweep, Gas, Icebox }, HqHall = { Crates, Crates, Baskets, Drums, Bottles, Rack, Sweep, Sign };

        /// <summary>What stands in the scenes. Things are as uneven as people leave them.</summary>
        private static class Play
        {
            /// <summary>What somebody waters every evening: tall ones and small ones in a row, and the can.</summary>
            internal static void Garden(Spot s)
            {
                float at = -s.Width * 0.5f, end = s.Width * 0.5f;
                bool tall = s.Dice.Chance(0.5f);
                if (s.Dice.Chance(0.35f)) s.Next(ref at, "WateringCanMetal01", s.Dice.Range(50f, 110f), front: 0.06f, most: 560);
                for (int i = 0; i < 7 && at < end - 0.22f; i++, tall = !tall || s.Dice.Chance(0.2f))
                {
                    float wide = s.Grow(s.Dice.Pick(tall ? s.Tall : s.Small), at, tall ? s.Dice.Range(0.85f, 1.35f) : s.Dice.Range(0.34f, 0.66f), true, tall ? 2000 : 1100, end + 0.12f - at);
                    // Leaves of neighbours touch.
                    at += wide > 0f ? wide * s.Dice.Range(0.82f, 1f) : 0.12f;
                }
            }

            /// <summary>One pot on a box, others at its foot.</summary>
            internal static void Step(Spot s)
            {
                float side = s.Dice.Chance(0.5f) ? 0.27f : -0.27f;
                string stand = s.Any(Seats + "|WoodenCrate01|PlasticCrate03");
                // An open crate stands on its head when it has to carry something.
                if (s.Set(stand, side, wide: 0.62f, most: 560, roll: stand == "PlasticCrate03" ? 180f : 0f) > 0f) s.Grow(s.Dice.Pick(s.Small), side, 0.55f, most: 720, room: 0.55f, lift: s.Crest);
                else s.Grow(s.Dice.Pick(s.Tall), side, 0.9f, most: 1100, room: 0.6f);
                if (s.Grow(s.Dice.Pick(s.Small), -side * 0.75f, 0.62f, most: 720, room: 0.55f) > 0f && s.Dice.Chance(0.5f)) s.Grow("PottedPlant04", -side * 1.95f, 0.3f, most: 560);
            }

            /// <summary>A box of boards with ferns or flowers in it.</summary>
            internal static void Planter(Spot s)
            {
                if (s.Set("PlanterBox01", 0f, tight: 0.8f, most: 600) <= 0f) return;
                float soil = s.High - 0.07f, wide = s.Under.Size.x * s.On.Scale.x, deep = s.Under.Size.z * s.On.Scale.z;
                s.Mesh.Quad(s.F.At(-wide * 0.5f + 0.02f, soil, 0.03f), s.F.At(-wide * 0.5f + 0.02f, soil, deep - 0.02f), s.F.At(wide * 0.5f - 0.02f, soil, deep - 0.02f), s.F.At(wide * 0.5f - 0.02f, soil, 0.03f), s.Mesh.Cell("wood_dark", wide, deep));
                string kind = s.Any("Fern02|PeriwinklePlant");
                for (float x = -wide * 0.5f + 0.15f; x < wide * 0.5f - 0.1f; x += s.Dice.Range(0.19f, 0.27f)) s.Set(kind, x, 90f * s.Dice.Whole(0, 4), s.Dice.Range(0.5f, 0.75f), 0.02f, soil - 0.01f, tight: 0.45f, most: 500, tall: 0.55f, wide: 0.6f);
            }

            internal static void Palm(Spot s) => s.Grow(s.Dice.Pick(s.Tall), 0f, 1.75f, most: 1200, room: s.Width + 0.1f);

            /// <summary>Old furniture that found no room inside any more.</summary>
            internal static void Cupboard(Spot s)
            {
                float at = -s.Width * 0.5f;
                if (!s.Next(ref at, s.Any(Closets), tight: 0.62f, most: 1300)) return;
                s.Load(0.35f, 700, s.High < 1.4f, Keepsakes);
                if (s.Dice.Chance(0.7f)) s.Next(ref at, s.Any(Chair + "|" + Seats), s.Dice.Chance(0.5f) ? 90f : -90f, gap: 0f, tight: 0.75f, most: 560);
            }

            /// <summary>Two chairs that still face each other, and what stood between them.</summary>
            internal static void Chairs(Spot s)
            {
                string chair = s.Any(Chair);
                s.Set(chair, -0.56f, 90f + s.Jitter(9f), tight: 0.7f, most: 560);
                if (s.Dice.Chance(0.75f)) s.Set(chair, 0.56f, -90f + s.Jitter(9f), tight: 0.7f, most: 560);
                if (s.Set(s.Any(Seats), 0f, s.Jitter(12f), 0.92f, tight: 0.75f, most: 560, wide: 0.52f) > 0f) s.Top(s.Any("PlasticThermos|MetalJug|CassettePlayer"), s.Jitter(0.07f), s.Jitter(40f), most: 560);
            }

            /// <summary>Basins, baskets and what the washing water runs into.</summary>
            internal static void Wash(Spot s)
            {
                float at = -s.Width * 0.5f;
                if (s.Dice.Chance(0.3f)) s.Next(ref at, "WashingMachine", tight: 0.62f, most: 1000);
                s.Next(ref at, "PlasticBasin", s.Quarter(), s.Dice.Range(0.85f, 0.95f), most: 500);
                // One dries on its rim.
                if (s.Dice.Chance(0.6f)) s.Set("PlasticBasin", at + 0.02f, 0f, 0.86f, lift: 0.01f, lean: -78f, tight: 0.6f, most: 500);
                s.Next(ref at, s.Any("PlasticBasket_1|PlasticBasket_4|IndustrialPasticContainer"), s.Jitter(3f), 0.95f, tight: 0.8f, most: 560, tall: 0.6f, broad: true);
                s.Next(ref at, s.Any("PlasticJerrycan|PlasticBottleGallon"), s.Jitter(30f), most: 520);
                if (!s.Wall.Opens(s.Middle - 0.3f, s.Middle + 0.3f)) s.Set("GardenHoseWallMounted01", 0f, lift: 0.95f, most: 600, tight: 0.9f);
                s.Sheet.Drains.Add((s.F.At(-0.3f, 0f, 0.34f), s.Wall.Yaw));
            }

            internal static void Sweep(Spot s)
            {
                s.Set(s.Any("WoodenBroom|WoodenBroom|PlasticBroom"), -0.1f, 180f, lean: 0f, tight: 0.62f, most: 560);
                s.Set("Dustpan", 0.24f, s.Jitter(35f), tight: 0.7f, most: 520);
            }

            internal static void Gas(Spot s)
            {
                float at = -s.Width * 0.5f + 0.04f;
                s.Next(ref at, "SmallLpgTank", 90f * s.Dice.Whole(0, 4), tight: 0.9f, most: 720);
                if (s.Dice.Chance(0.5f)) s.Next(ref at, "SmallLpgTank", 90f * s.Dice.Whole(0, 4), tight: 0.9f, most: 720);
                else s.Next(ref at, s.Any("PlasticJerrycan|PlasticBottleGallon"), s.Jitter(30f), most: 520);
            }

            /// <summary>Cement for a wall that nobody finished.</summary>
            internal static void Works(Spot s)
            {
                float side = s.Dice.Chance(0.5f) ? 1f : -1f, high = 0f;
                for (int i = s.Dice.Whole(2, 5); i > 0; i--)
                {
                    if (s.Set("CementBag", -0.35f * side + s.Jitter(0.03f), i % 2 * 180f, s.Dice.Range(0.96f, 1f), lift: high, tight: 0.8f, most: 500, broad: true) <= 0f) break;
                    high = s.High - 0.012f;
                }
                if (s.Dice.Chance(0.4f)) s.Set("CementBag", 0.42f * side, 0f, lean: -74f, tight: 0.8f, most: 500);
                s.Set(s.Any("RustedSpade01|Sledgehammer01"), 0.12f * side, s.Jitter(20f), lean: -9f, tight: 0.7f, most: 560);
                s.Dirt.Patch(s.F.At(0.1f * side, 0f, 0.3f), 1.5f, 0.9f, 0f, Atlas(1536, 1024, 512, 512), 0.0058f);
            }

            internal static void Ladder(Spot s)
            {
                s.Set("WoodenLadder", 0f, s.Dice.Chance(0.5f) ? 0f : 180f, tight: 0.72f, most: 700, broad: true);
                if (s.Dice.Chance(0.5f)) s.Set(s.Any("OilTin|PlasticBottleGallon|MetalJug"), s.Jitter(0.3f), s.Jitter(50f), front: 0.24f, most: 520);
            }

            /// <summary>Everybody leaves their shoes at the door.</summary>
            internal static void Shoes(Spot s)
            {
                float at = -s.Width * 0.5f;
                for (int i = 0; i < 4 && at < s.Width * 0.5f - 0.2f; i++)
                    if (s.Dice.Chance(0.3f)) { s.Next(ref at, "RubberBoots", s.Jitter(14f), gap: 0.015f, front: 0.05f, most: 520); s.Next(ref at, "RubberBoots", s.Jitter(14f), gap: 0.06f, front: 0.05f, most: 520); }
                    else s.Next(ref at, "FlipFlops", 180f + s.Jitter(25f), gap: s.Dice.Range(0.02f, 0.1f), front: s.Dice.Range(0.02f, 0.12f), most: 500);
            }

            /// <summary>Somebody carried a television down and got no further.</summary>
            internal static void Junk(Spot s)
            {
                float side = s.Dice.Chance(0.5f) ? 1f : -1f;
                for (int i = 0; i < 2; i++) s.Mesh.Box(s.F.Moved(s.Jitter(0.4f), 0f, 0.09f + i * 0.02f).Turned(0f, -8f - i, s.Jitter(5f)), 0f, 0f, 0f, s.Dice.Range(0.5f, 0.8f), s.Dice.Range(0.45f, 0.8f), 0.01f, "cardboard");
                s.Set(s.Any("Television01|Television02|FanStanding"), -0.38f * side, s.Jitter(18f), tight: 0.7f, most: 1000);
                if (s.Set("WoodenCrate01", 0.25f * side, s.Jitter(6f), tight: 0.8f, most: 560, wide: 0.9f) > 0f) s.Top(s.Any("Boombox|CassettePlayer|BrassPot01|Lantern01"), 0f, s.Jitter(20f), most: 600);
            }

            /// <summary>Fruit in open boxes, in crates on top of each other, and in basins on shut chests.</summary>
            internal static void Crates(Spot s)
            {
                for (float at = -s.Width * 0.5f; at < s.Width * 0.5f - 0.4f;)
                {
                    int kind = s.Dice.Whole(0, 10);
                    float left = s.Width * 0.5f - at + 0.06f, wide = kind < 4 ? Stack(s, at, left) : kind < 6 ? s.Set(s.Any(Boxes_), at, s.Jitter(1.5f), tight: 0.85f, most: 600, edge: true, wide: left, broad: true) : 0f;
                    if (wide > 0f) s.Heap();
                    else if ((wide = s.Set("WoodenCrate01", at, s.Dice.Whole(0, 2) * 180f, tight: 0.85f, most: 450, edge: true, wide: left)) > 0f)
                    {
                        float middle = at + wide * 0.5f, high = s.High - 0.004f;
                        if (s.Dice.Chance(0.5f) && s.Set("WoodenCrate01", middle + s.Jitter(0.02f), s.Dice.Whole(0, 2) * 180f, tight: 0.85f, most: 450, lift: high) > 0f) high = s.High - 0.004f;
                        Bowls(s, middle, high);
                    }
                    else if ((wide = s.Set(s.Any(Basins), at, s.Quarter(), 0.92f, most: 450, edge: true, wide: left)) > 0f) s.Heap();
                    if (wide <= 0f) break;
                    at += wide + s.Dice.Range(0.02f, 0.1f);
                }
                if (s.Dice.Chance(0.4f)) s.Paper.Patch(s.F.At(s.Jitter(0.3f), 0f, 0.5f), 1.4f, 0.9f, s.Wall.Yaw, Atlas(512 * s.Dice.Whole(0, 4), 1440, 512, 512), 0.0085f);
            }

            /// <summary>Crates of plastic on top of each other. Returns how wide they stand.</summary>
            private static float Stack(Spot s, float at, float left)
            {
                float wide = 0f, high = 0f;
                for (int i = s.Dice.Whole(1, 5); i > 0; i--)
                {
                    float w = s.Set("PlasticCrate03", at + s.Dice.Range(0f, 0.015f), s.Jitter(1.5f), lift: high, edge: true, wide: left);
                    if (w <= 0f) break;
                    (wide, high) = (Mathf.Max(wide, w), s.High - 0.004f);
                }
                return wide;
            }

            /// <summary>Two basins of fruit side by side on a chest, or one and a few hands of bananas.</summary>
            private static void Bowls(Spot s, float x, float high)
            {
                float side = s.Dice.Chance(0.5f) ? 0.2f : -0.2f;
                if (s.Set(s.Any(Basins), x + side, s.Quarter(), 0.87f, lift: high, tight: 0.8f, most: 450) > 0f) s.Heap();
                if (s.Dice.Chance(0.35f))
                    for (int i = 0; i < 2; i++) s.Set("Bananas_1", x - side + (i - 0.5f) * 0.19f, s.Quarter(30f), 1.35f, 0.07f, high, tight: 0.7f, most: 350);
                else if (s.Set(s.Any(Basins), x - side, s.Quarter(), 0.87f, lift: high, tight: 0.8f, most: 450) > 0f) s.Heap();
            }

            internal static void Baskets(Spot s)
            {
                float at = -s.Width * 0.5f;
                for (int i = 0; i < 4 && at < s.Width * 0.5f - 0.25f; i++)
                {
                    if (!s.Next(ref at, s.Any("PlasticBasket_4|IndustrialPasticContainer|WickerBasket02|" + Basins), s.Dice.Whole(0, 2) * 180f + s.Jitter(3f), s.Dice.Range(0.9f, 1f), front: s.Dice.Range(0.005f, 0.05f), tight: 0.78f, most: 520, tall: 0.6f, broad: true)) break;
                    // Not every basket is full.
                    if (s.Dice.Chance(0.65f)) s.Heap();
                }
            }

            internal static void Drums(Spot s)
            {
                float at = -s.Width * 0.5f;
                if (s.Next(ref at, "Barrel02", 90f * s.Dice.Whole(0, 4), 0.95f, tight: 0.85f, most: 600) && s.Dice.Chance(0.5f)) s.Next(ref at, "Barrel02", 90f * s.Dice.Whole(0, 4), 0.95f, tight: 0.85f, most: 600);
                string box = s.Any("IndustrialPasticContainer|PlasticContainer");
                // Only one of them has a lid that something can stand on.
                if (s.Next(ref at, box, tight: 0.64f, most: 600, broad: true) && box == "PlasticContainer" && s.Dice.Chance(0.5f)) s.Set(s.Any("PlasticJerrycan|PlasticBottleGallon|MetalJug"), at - 0.3f, s.Jitter(40f), lift: s.High - 0.005f, most: 520);
            }

            /// <summary>Suitcases of people who did not get on.</summary>
            internal static void Luggage(Spot s)
            {
                float at = -s.Width * 0.5f;
                for (int i = 0; i < 4 && at < s.Width * 0.5f - 0.35f; i++)
                {
                    bool turned = s.Dice.Chance(0.4f);
                    if (!s.Next(ref at, s.Any("VintageSuitcase|VintageSuitcase|VintageSuitcase|OldMilitaryCrate"), (turned ? 90f : 0f) + s.Jitter(7f), s.Dice.Range(0.72f, 1f), gap: s.Dice.Range(0f, 0.09f), front: s.Dice.Range(0.005f, 0.08f), lean: turned ? 0f : -s.Dice.Range(0f, 8f), tight: 0.55f, most: 600)) break;
                }
                if (s.Dice.Chance(0.4f)) s.Set("WickerBasket02", s.Jitter(0.5f), s.Jitter(90f), front: 0.1f, most: 560);
            }

            internal static void Barrier(Spot s) => s.Set("ConcreteRoadBarrier02", s.Jitter(0.04f), s.Dice.Chance(0.5f) ? 0f : 180f, tight: 0.85f, most: 700);

            internal static void Cans(Spot s)
            {
                float at = -s.Width * 0.5f;
                for (int i = s.Dice.Whole(2, 5); i > 0 && at < s.Width * 0.5f - 0.15f; i--)
                    s.Next(ref at, s.Any("MetalJerrycan|MetalJerrycanGreen|PlasticJerrycan|OilTin|PlasticBottleGallon|SmallLpgTank"), 90f * s.Dice.Whole(0, 2) + s.Jitter(16f), gap: s.Dice.Range(0.01f, 0.1f), front: s.Dice.Range(0.01f, 0.09f), tight: 0.8f, most: 560);
                s.Dirt.Patch(s.F.At(0f, 0f, 0.3f), 1.2f, 0.8f, s.Dice.Range(0f, 360f), Atlas(1536, 512, 256, 256), 0.006f);
            }

            /// <summary>The kitchen of a stall stands in the street.</summary>
            internal static void Cooking(Spot s)
            {
                float at = -s.Width * 0.5f;
                s.Next(ref at, "SmallLpgTank", 90f * s.Dice.Whole(0, 4), tight: 0.9f, most: 720);
                if (s.Next(ref at, s.Any("WoodenCrate01|PlasticContainer"), tight: 0.64f, most: 560))
                {
                    HqThing box = s.Under;
                    DressPiece on = s.On;
                    s.Top(s.Any("BrassPot01|PotEnamel01"), -0.16f, s.Jitter(40f), 1.05f, 900);
                    (s.Under, s.On) = (box, on);
                    if (s.Dice.Chance(0.6f)) s.Top(s.Any("BrassPan01|WoodenCuttingBoard|MetalJug"), 0.2f, s.Jitter(25f), 0.95f, 700);
                }
                if (s.Next(ref at, "PlasticBasin", s.Quarter(), 0.88f, most: 500) && s.Dice.Chance(0.5f)) s.Heap(0.5f);
                else s.Next(ref at, s.Any("MetalJug|PlasticBottleGallon"), s.Jitter(60f), most: 520);
            }

            /// <summary>Rice wine on a chest, and crates of beer beside it.</summary>
            internal static void Bottles(Spot s)
            {
                float side = s.Dice.Chance(0.5f) ? 1f : -1f, high = 0f;
                for (int i = s.Dice.Whole(1, 3); i > 0 && s.Set("WoodenCrate01", -0.26f * side, s.Dice.Whole(0, 2) * 180f, tight: 0.85f, most: 450, lift: high) > 0f; i--) high = s.High - 0.004f;
                if (high > 0f) s.Load(0.62f, 330, true, "WineBottles01");
                s.Put("St_Beer_Crates", 0.42f * side, side > 0f ? 0f : 180f);
            }

            internal static void Tools(Spot s)
            {
                float at = -s.Width * 0.5f;
                if (s.Next(ref at, s.Any("MetalToolChest|MetalToolChest|MetalToolbox"), s.Jitter(4f), tight: 0.8f, most: 800) && s.High < 0.4f && s.Dice.Chance(0.4f)) s.Top("OilTin", most: 500);
                s.Next(ref at, s.Any("TirePump|OilTin"), s.Jitter(20f), front: 0.05f, most: 560);
                s.Next(ref at, s.Any("MetalToolbox|MetalJerrycan|PlasticJerrycan"), s.Jitter(15f), tight: 0.8f, most: 560);
                foreach (string stick in new[] { "BoltCutters01", "RustedSpade01", "Crowbar01", "Sledgehammer01" }) if (s.Dice.Chance(0.4f)) s.Next(ref at, stick, s.Jitter(15f), gap: 0.07f, lean: -s.Dice.Range(7f, 12f), tight: 0.6f, most: 520);
                s.Dirt.Patch(s.F.At(0f, 0f, 0.34f), 1.7f, 0.9f, s.Dice.Range(0f, 360f), Atlas(1024, 512, 512, 512), 0.006f);
            }

            /// <summary>Tyres that lean on the wall like books, and a rim.</summary>
            internal static void Tyres(Spot s)
            {
                int count = s.Dice.Whole(2, 5);
                float step = s.Dice.Range(0.28f, 0.42f);
                for (int i = 0; i < count; i++) s.Set("OldTyre", -0.52f + i * step, s.Jitter(5f), s.Dice.Range(0.82f, 1f), 0.005f + i % 2 * 0.09f, 0f, -s.Dice.Range(6f, 11f), 0.7f, 700, roll: s.Dice.Range(0f, 0.1f));
                if (s.Dice.Chance(0.6f)) s.Set("RustedWheelRim01", 0.66f, s.Jitter(8f), 1f, 0.005f, 0f, -12f, 0.7f, 700);
                s.Dirt.Patch(s.F.At(0f, 0f, 0.3f), 1.7f, 0.9f, s.Dice.Range(0f, 360f), Atlas(1024, 512, 512, 512), 0.006f);
            }

            internal static void Rack(Spot s)
            {
                for (float at = -s.Width * 0.5f + 0.03f; at < s.Width * 0.5f - 0.5f;)
                {
                    if (!s.Next(ref at, s.Any("SteelFrameShelves02|SteelFrameShelves01"), gap: 0.02f, tight: 0.7f, most: 600)) break;
                    s.Load(0.6f, 700, false, s.Trade == Trade.Market ? Kitchenware : Spares);
                }
            }

            /// <summary>The box of the power company, with its pipe up the wall.</summary>
            internal static void Cabinet(Spot s)
            {
                if (s.Set(s.Any("UtilityBox01|UtilityBox02"), 0f, tight: 0.85f, most: 800) <= 0f || !s.Wall.Free(s.Middle - 0.08f, s.Middle + 0.08f, 1.2f, 3.9f, 0.25f) || s.Wall.Opens(s.Middle - 0.1f, s.Middle + 0.1f)) return;
                float front = Mathf.Max(0f, s.Wall.Relief(s.Middle - 0.06f, s.Middle + 0.06f, 1.1f, 3.9f, out _)) + 0.03f;
                s.Mesh.Bar(s.Wall.At(s.Middle, 1.05f, front), s.Wall.At(s.Middle, 3.95f, front), 0.026f, 7, "metal_galvanised");
                for (float y = 1.5f; y < 3.8f; y += 0.8f) s.Mesh.Bar(s.Wall.At(s.Middle, y, front), s.Wall.At(s.Middle, y + 0.03f, front), 0.033f, 7, "metal_iron");
            }

            /// <summary>An old bicycle against the wall, its handlebar turned out of the way.</summary>
            internal static void Pushbike(Spot s)
            {
                if (s.Set("BicycleOld", 0f, s.Dice.Chance(0.5f) ? 90f : -90f, tight: 0.7f, most: 2000) > 0f) s.Dirt.Patch(s.F.At(s.Jitter(0.3f), 0f, 0.24f), 0.6f, 0.45f, s.Dice.Range(0f, 360f), Atlas(s.Dice.Chance(0.5f) ? 1536 : 1792, 512, 256, 256), 0.0062f);
            }

            /// <summary>Doors that somebody took out and never put in again.</summary>
            internal static void Doors(Spot s)
            {
                if (s.Wall.Opens(s.Middle - 0.6f, s.Middle + 0.6f)) return;
                s.Set("DoorOld", s.Jitter(0.05f), 0f, 0.96f, 0.005f, 0f, -4.5f, 0.6f, 800);
            }

            internal static void Icebox(Spot s)
            {
                float side = s.Dice.Chance(0.5f) ? 1f : -1f;
                if (s.Set("FridgeOld", -0.36f * side, s.Dice.Chance(0.3f) ? 180f : 0f, tight: 0.6f, most: 900) > 0f) s.Set(s.Any("RiceCooker|PlasticThermos|Television02"), -0.36f * side, s.Jitter(20f), lift: s.High, tight: 0.7f, most: 560);
                s.Set(s.Any("PaintedWoodenStool|PlasticJerrycan|PlasticBottleGallon|WoodenCrate01"), 0.33f * side, s.Jitter(14f), tight: 0.7f, most: 460, wide: 0.75f);
            }

            internal static void Sign(Spot s) => s.Set(s.Any("WetFloorSign01|KoreanFireExtinguisher01"), 0f, s.Jitter(14f), tight: 0.8f, most: 560);

            // ---- As high as a man ----

            /// <summary>Shut chests on top of each other, and a plant or a wireless on the last.</summary>
            internal static void Chests(Spot s)
            {
                float top = 0f;
                for (int i = s.Dice.Whole(3, 5); i > 0; i--)
                {
                    if (s.Set("WoodenCrate01", s.Jitter(0.03f), s.Dice.Whole(0, 2) * 180f, tight: 0.85f, most: 450, lift: top) <= 0f) break;
                    top = s.High - 0.004f;
                }
                if (top <= 0f) return;
                if (s.Dice.Chance(0.7f)) s.Grow(s.Dice.Pick(s.Small), s.Jitter(0.1f), 0.6f, most: 720, room: 0.6f, lift: top);
                else s.Set(s.Any("Television02|Boombox|CassettePlayer|PlasticBasket_1"), s.Jitter(0.08f), s.Jitter(12f), lift: top, tight: 0.7f, most: 700, tall: 0.6f);
            }

            /// <summary>A drum that is no use any more but as a stand for something green.</summary>
            internal static void Vat(Spot s)
            {
                if (s.Set(s.Any("Barrel02|Barrel03"), 0f, 90f * s.Dice.Whole(0, 4), 0.94f, tight: 0.68f, most: 560) > 0f) s.Grow(s.Dice.Pick(s.Tall), 0f, 0.95f, most: 1100, room: 0.8f, lift: s.High - 0.02f);
            }

            /// <summary>Three or four tall ones side by side: a green wall before a grey one.</summary>
            internal static void Hedge(Spot s)
            {
                float at = -s.Width * 0.5f, end = s.Width * 0.5f;
                for (int i = 0; i < 4 && at < end - 0.3f; i++)
                {
                    float wide = s.Grow(s.Dice.Pick(new[] { "PachiraAquatica01", "PottedPlant01", "FanPalm", s.Dice.Pick(s.Tall) }), at, s.Dice.Range(1.45f, 2.1f), true, 1100, end + 0.15f - at);
                    at += wide > 0f ? wide * s.Dice.Range(0.8f, 0.95f) : 0.15f;
                }
            }

            /// <summary>Beer or water in crates up to the shoulder.</summary>
            internal static void Pillar(Spot s)
            {
                for (int k = -1; k <= 1; k += 2)
                {
                    if (!s.Put("St_Beer_Crates", k * 0.25f, k * 90f + 90f)) continue;
                    if (k > 0 || s.Dice.Chance(0.6f)) s.Put("St_Beer_Crates", k * 0.25f + s.Jitter(0.012f), k * 90f + 90f + s.Jitter(1.5f), lift: 0.8f);
                }
                s.Set(s.Any("PlasticJerrycan|PlasticBottleGallon|MetalJug|PlasticBasin"), 0.68f, s.Jitter(40f), tight: 0.7f, most: 500);
            }

            /// <summary>A rack that somebody filled with pots instead of tools.</summary>
            internal static void Racked(Spot s)
            {
                if (s.Set(s.Any(Racks), 0f, tight: 0.7f, most: 1100, wide: s.Width + 0.1f) > 0f) s.Load(0.6f, 300, false, "HousePlant", "HousePlant", "PlanterPotClay", "PottedPlant04", "PlasticBasket_3", "WateringCanMetal01");
            }

            // ---- Inside ----

            internal static void Boards(Spot s)
            {
                if (s.Set(s.Any(Racks + "|WoodenBookshelfWorn"), 0f, tight: 0.62f, most: 1100, wide: s.Width + 0.1f) > 0f) s.Load(0.5f, 700, false, Keepsakes);
            }

            internal static void Potrack(Spot s)
            {
                if (s.Set(s.Any(Racks), 0f, tight: 0.7f, most: 1100, wide: s.Width + 0.1f) > 0f) s.Load(0.6f, 700, false, Kitchenware);
            }

            internal static void Console(Spot s)
            {
                if (s.Set("ChineseConsoleTable", 0f, tight: 0.85f, most: 1100) > 0f) s.Load(0.6f, 1000, true, Keepsakes);
            }

            /// <summary>Incense for the grandparents, two vases, a lamp that must not go out, and a lotus above.</summary>
            internal static void Altar(Spot s)
            {
                if (s.Set(s.Any("ChineseCommode|ChineseConsoleTable"), 0f, tight: 0.82f, most: 1000) <= 0f) return;
                float high = s.High;
                s.Top("IncenseBurner", 0f, s.Jitter(5f), most: 720);
                foreach (int k in new[] { -1, 1 }) s.Top("CeramicVase01", k * 0.54f, s.Jitter(40f), 0.95f, 430);
                s.Top("VintageOilLamp", 0.27f, s.Jitter(30f), 0.8f, 360);
                string fruit = s.Any("Fruit_MandarinOrange|Fruit_Pomegranate|Fruit_Mango");
                foreach (float x in new[] { -0.23f, -0.33f }) s.Top(fruit, x, s.Dice.Range(0f, 360f), 1.2f, 220);
                if (s.Wall.Free(s.Middle - 0.35f, s.Middle + 0.35f, high + 0.5f, high + 1.35f, 0.1f)) s.Set("HangingPictureFrame01_1", 0f, front: 0f, lift: high + 0.46f, most: 200);
            }

            /// <summary>The pride of a living room: goldfish on the good sideboard.</summary>
            internal static void Tank(Spot s)
            {
                if (s.Set("ChineseCommode", 0f, tight: 0.82f, most: 1000) <= 0f) return;
                float side = s.Dice.Chance(0.5f) ? 1f : -1f, high = s.High;
                s.Set("Aquarium", -0.26f * side, lift: high, tight: 0.78f, most: 1000);
                s.Set(s.Any("CeramicVase01|AlarmClock01|PottedPlant04|PlasticThermos"), 0.66f * side, s.Jitter(30f), lift: high, front: 0.1f, tight: 0.7f, most: 430);
            }

            internal static void Dresser(Spot s)
            {
                if (s.Set(s.Any(Closets), 0f, tight: 0.62f, most: 1300, wide: s.Width + 0.1f) > 0f) s.Load(0.5f, 700, s.High < 1.4f, Keepsakes);
            }
        }

        // ---- The shop: the first thing that a player sees, twice the same room ----

        /// <summary>By x from the middle of the room and z from the wall to the street. What has a height stands on the last one before it that has none, and comes only with that.</summary>
        private static readonly (string Families, float X, float Z, float Yaw, float Scale, float Y, bool Fruit)[] ShopThings =
        {
            // Something green beside the doors and in the corners that the shelves leave free.
            ("PottedPlant02|SnakePlant", 1.32f, 0.46f, 40f, 0.76f, 0f, false), ("PottedPlant01|PottedPlant02", 1.33f, 11.5f, 120f, 0.84f, 0f, false), ("HousePlant_7|SnakePlant", -5.55f, 0.43f, 15f, 1f, 0f, false), ("HousePlant_6|SnakePlant", -5.67f, 9.87f, 200f, 1.15f, 0f, false),
            ("PachiraAquatica01_2|SnakePlant", 5.58f, 9.77f, 90f, 0.9f, 0f, false), ("SnakePlant", 5.68f, 10.87f, 70f, 1.2f, 0f, false),
            // Crates by the door, the last one full.
            ("PlasticCrate03", -1.43f, 0.31f, 0f, 1f, 0f, false), ("PlasticCrate03", -1.42f, 0.31f, 1.5f, 1f, 0.268f, false), ("PlasticCrate03", -1.43f, 0.32f, -1f, 1f, 0.536f, true),
            // Along the east wall what sells by the kilo.
            ("PlasticBasket_1|PlasticBasin", 5.67f, 1.21f, 90f, 0.98f, 0f, true), ("IndustrialPasticContainer", 5.6f, 2.82f, 0f, 0.98f, 0f, true),
            ("WoodenCrate01", 5.62f, 5.68f, 90f, 1f, 0f, false), ("WoodenCrate01", 5.62f, 5.67f, 269f, 1f, 0.336f, false), ("PlasticBasin", 5.61f, 5.47f, 0f, 0.9f, 0.672f, true), ("WickerBasket01|PlasticBasin", 5.62f, 5.9f, 90f, 0.95f, 0.672f, true),
            ("PlasticJerrycan", 5.66f, 6.62f, 90f, 0.95f, 0f, false), ("SmallLpgTank", 5.62f, 6.97f, 90f, 0.95f, 0f, false), ("PlasticJerrycan", -5.66f, 1.915f, 90f, 0.95f, 0f, false)
        };
        /// <summary>On the counter, and on nails above the bench: these places are always there.</summary>
        private static readonly (string Families, float X, float Z, float Yaw, float Scale, float Y, bool Fruit)[] ShopTrifles =
        {
            ("VintageRadioTransceiver|Boombox", -3.3f, 4.35f, 90f, 0.8f, 0.8f, false), ("PlasticThermos", -3.52f, 4.8f, 30f, 1f, 0.8f, false), ("AlarmClock01", -3.5f, 5.66f, 80f, 1f, 0.8f, false), ("MetalJug", -3.54f, 6.34f, 200f, 1f, 0.8f, false),
            ("HangingPictureFrame01_1", 5.836f, 7.85f, -90f, 1f, 1.2f, false), ("WallClock", 5.83f, 8.75f, -90f, 1f, 1.62f, false)
        };

        private static void Shops(DressSite site, DressSheet sheet)
        {
            foreach (Zone zone in site.Zones.Where(Grocery))
            {
                // The same dice for both rooms.
                var dice = new DressDice("shop library");
                bool stands = true;
                foreach ((string families, float x, float z, float yaw, float scale, float y, bool fruit) in ShopTrifles.Concat(ShopThings))
                {
                    if (y == 0f) stands = false;
                    else if (!stands) continue;
                    HqThing thing = families.Split('|').Select(name => HqStock.Kinds(HqStock.Prefix + name)).Where(kinds => kinds.Length > 0).Select(kinds => kinds[0]).FirstOrDefault();
                    if (thing == null) continue;
                    var piece = new DressPiece { Part = DressPart.Hq, Piece = thing.Name, Yaw = yaw, Scale = Vector3.one * scale, Skip = thing.Skip(thing.Size.y > 0.7f ? 1200 : 800) };
                    (Vector3 min, Vector3 max) = piece.Corners(thing.Min, thing.Max);
                    piece.Position = new Vector3(zone.X0 + 6f + x, y, zone.Z0 + z) - new Vector3((min.x + max.x) * 0.5f, min.y, (min.z + max.z) * 0.5f);
                    (min, max) = piece.Corners(thing.Min, thing.Max);
                    // Something else came to stand there, or lies there to be picked up. What stands on a table touches it.
                    if (site.Kept((min + max) * 0.5f, 0.1f) || y == 0f && site.Hits(min + new Vector3(0.03f, 0.05f, 0.03f), max - new Vector3(0.03f, 0f, 0.03f), t => t.Kind != "Walls" && t.Max.y > 0.1f) || !site.Purse.Take(thing.Triangles[piece.Skip])) continue;
                    sheet.Pieces.Add(piece);
                    stands = true;
                    if (fruit) new Spot { Sheet = sheet, Dice = dice, Purse = site.Purse, Under = thing, On = piece }.Heap();
                }
            }
        }

        // ---- On the walls and over the street ----

        /// <summary>What is screwed to a wall: cameras where somebody has something to lose, boxes with fuses, the horns that woke everybody at five.</summary>
        private static void Hang(DressSite site, DressWall wall, DressSheet sheet, DressDice dice, Trade trade)
        {
            void Row(float every, float chance, Func<float, bool> put)
            {
                for (float at = wall.From + dice.Range(0.4f, every); at < wall.To - 0.4f; at += dice.Range(0.7f, 1.4f) * every)
                    if (dice.Chance(chance))
                        for (int go = 0; go < 4 && !put(at + go * 0.45f); go++) { }
            }

            Row(trade == Trade.Park ? 9f : 17f, trade == Trade.Home || trade == Trade.Yard ? 0.35f : 0.8f, at => Nail(site, wall, sheet, dice, dice.Chance(0.5f) ? "SecurityCamera01" : "SecurityCamera02", at, dice.Range(2.72f, 3.25f), most: 900));
            Row(13f, 0.6f, at =>
            {
                string box = dice.Chance(0.8f) ? "PowerBox01" : "BreakerPanel";
                float y = dice.Range(1.3f, 1.7f);
                if (wall.Opens(at - 0.4f, at + 0.4f) || !Nail(site, wall, sheet, dice, box, at, y, box == "PowerBox01" ? 0.92f : 0.8f, 1300)) return false;
                float top = y + HqStock.Kinds(HqStock.Prefix + box)[0].Size.y * 0.8f;
                if (!wall.Free(at - 0.05f, at + 0.05f, top + 0.2f, 3.9f, 0.2f)) return true;
                float front = Mathf.Max(0f, wall.Relief(at - 0.05f, at + 0.05f, top, 3.9f, out _)) + 0.022f;
                sheet.Mesh(DressPart.Hq, Stuff, wall.At(at, 0f, 0f)).Bar(wall.At(at, top, front), wall.At(at, 3.95f, front), 0.018f, 6, dice.Chance(0.5f) ? "metal_galvanised" : "ash");
                return true;
            });
            foreach (DressWall.Block pole in wall.Blocks.Where(b => b.Piece == "Pole_Electric" && b.Near < 0.3f).ToList())
                if (dice.Chance(0.65f)) Transformer(site, wall, sheet, dice, (pole.From + pole.To) * 0.5f);
            if (trade != Trade.Home) Row(28f, 0.7f, at => Nail(site, wall, sheet, dice, "LoudspeakerHorn", at, dice.Range(3.3f, 3.6f), 1.1f, 900, turned: HqStock.Has("Hq_LoudspeakerHorn") && HqStock.Backwards("Hq_LoudspeakerHorn") ? 180f : 0f));
        }

        /// <summary>The grey can on a pole that hums at night.</summary>
        private static void Transformer(DressSite site, DressWall wall, DressSheet sheet, DressDice dice, float along)
        {
            HqThing thing = HqStock.Kinds("Hq_PoleTransformer").FirstOrDefault();
            if (thing == null || along < wall.From || along > wall.To || wall.Gate(along)) return;
            var piece = new DressPiece { Part = DressPart.Hq, Piece = thing.Name, Yaw = wall.Yaw, Scale = Vector3.one, Skip = thing.Skip(1200), Position = wall.At(along, dice.Range(4.45f, 4.75f), 0.29f) };
            (Vector3 min, Vector3 max) = piece.Corners(thing.Min, thing.Max);
            if (!site.Hits(min, max, t => t.Kind != "Walls" && t.Kind != "Cables" && t.Piece != "Pole_Electric") && site.Purse.Take(thing.Triangles[piece.Skip])) sheet.Pieces.Add(piece);
        }

        /// <summary>A large fan under the ceiling of a room, two of them in a long one. The power is gone, so they stand still.</summary>
        private static void Fans(DressSite site, Zone zone, DressSheet sheet, DressDice dice)
        {
            const float ceiling = 3.355f;
            HqThing thing = HqStock.Kinds("Hq_CeilingFan").FirstOrDefault();
            float w = zone.X1 - zone.X0, d = zone.Z1 - zone.Z0;
            if (thing == null || Mathf.Min(w, d) < 3f) return;
            int count = Mathf.Max(w, d) > 7f ? 2 : 1;
            float turn = dice.Range(0f, 90f);
            for (int i = 0; i < count; i++)
                // A lamp hangs in the middle of many rooms: then a step aside.
                foreach (float aside in new[] { 0f, 0.9f, -0.9f, 1.5f, -1.5f })
                {
                    float share = (i + 0.5f) / count;
                    var piece = new DressPiece { Part = DressPart.Hq, Piece = thing.Name, Yaw = turn, Scale = Vector3.one, Skip = thing.Skip(700), Position = new Vector3(zone.X0 + w * (w >= d ? share : 0.5f), ceiling, zone.Z0 + d * (w >= d ? 0.5f : share)) };
                    if (w >= d) piece.Position.x += aside; else piece.Position.z += aside;
                    (Vector3 min, Vector3 max) = (piece.Position + thing.Min, piece.Position + thing.Max);
                    if (min.x < zone.X0 + 0.3f || max.x > zone.X1 - 0.3f || min.z < zone.Z0 + 0.3f || max.z > zone.Z1 - 0.3f || site.Hits(min, max, t => t.Kind != "Walls")) continue;
                    if (site.Purse.Take(thing.Triangles[piece.Skip])) sheet.Pieces.Add(piece);
                    break;
                }
        }

        /// <summary>What a family hangs up: lotus flowers, a landscape, the good reports of a child, the clock. The one with the rules of a singing room stays where it belongs.</summary>
        private static readonly string[] Pictures = { "HangingPictureFrame01_1", "HangingPictureFrame02_1", "HangingPictureFrame02_2", "HangingPictureFrame02_2", "WallClock" };

        private static void Frames(DressSite site, DressWall wall, DressSheet sheet, DressDice dice)
        {
            for (float at = wall.From + dice.Range(0.6f, 2.4f); at < wall.To - 0.6f; at += dice.Range(1.8f, 4.2f))
                if (dice.Chance(0.7f) && !wall.Opens(at - 0.45f, at + 0.45f)) Nail(site, wall, sheet, dice, dice.Pick(Pictures), at, dice.Range(1.55f, 1.72f), most: 330);
        }

        internal const float LanternGlow = 1.15f;

        /// <summary>Paper lanterns over a street of eating houses. They burn on: nobody was left to turn them off.</summary>
        private static void Lanterns(DressSite site, Zone zone, DressSheet sheet, DressDice dice)
        {
            HqThing[] kinds = new[] { "Hq_LanternRound", "Hq_LanternPaper" }.SelectMany(HqStock.Kinds).ToArray();
            if (kinds.Length == 0 || zone.Kind == ZoneKind.Alcove) return;
            bool alongX = zone.X1 - zone.X0 > zone.Z1 - zone.Z0;
            List<DressWall> sides = site.Walls.Where(w => w.Zone.Name == zone.Name && w.AlongX == alongX).ToList();
            for (float at = (alongX ? zone.X0 : zone.Z0) + dice.Range(2f, 4f); at < (alongX ? zone.X1 : zone.Z1) - 1.5f; at += dice.Range(4.5f, 8f))
            {
                DressWall near = sides.FirstOrDefault(w => w.Facing > 0 && at > w.From + 0.2f && at < w.To - 0.2f), far = sides.FirstOrDefault(w => w.Facing < 0 && at > w.From + 0.2f && at < w.To - 0.2f);
                if (near == null || far == null || near.Gate(at) || far.Gate(at)) continue;
                HqThing thing = dice.Pick(kinds);
                float scale = Mathf.Min(1f, 0.5f / thing.Size.y), long_ = thing.Size.y * scale;
                Vector3 a = near.At(at, dice.Range(3.8f, 3.95f), 0.03f), b = far.At(at + dice.Range(-0.8f, 0.8f), dice.Range(3.8f, 3.95f), 0.03f);
                float street = Vector3.Distance(a, b), sag = street * 0.045f;
                int count = Mathf.Clamp(Mathf.FloorToInt(street / 1.05f), 2, 8);
                var spots = Enumerable.Range(1, count).Select(i => DressMesh.Hang(a, b, sag, i / (count + 1f))).ToList();
                // Signs, cables with lamps and balconies were there first.
                if (spots.Any(p => p.y - long_ < 2.85f || site.Hits(p - new Vector3(0.35f, long_ + 0.1f, 0.35f), p + new Vector3(0.35f, 0.15f, 0.35f), t => t.Kind != "Walls"))) continue;
                int cost = thing.Triangles[thing.Skip(800)];
                if (!site.Purse.Has(cost * count)) return;
                sheet.Mesh(DressPart.Hq, Stuff, (a + b) * 0.5f, DressReach.Middle).Wire(a, b, sag, 0.006f);
                foreach (Vector3 spot in spots)
                {
                    site.Purse.Take(cost);
                    var piece = new DressPiece { Part = DressPart.Hq, Piece = thing.Name, Yaw = dice.Range(0f, 360f), Roll = dice.Range(-3f, 3f), Scale = Vector3.one * scale, Skip = thing.Skip(800), Glow = LanternGlow };
                    piece.Position = spot - new Vector3((thing.Min.x + thing.Max.x) * 0.5f, thing.Max.y, (thing.Min.z + thing.Max.z) * 0.5f) * scale;
                    sheet.Pieces.Add(piece);
                }
            }
        }
    }
}
