using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GameZombie.Editor
{
    /// <summary>
    /// What is too big for the foot of an alley wall: covered cars, food carts, stacks of crates, beds with banana plants, the workshop of a yard. It stands only where
    /// an area is wide enough, at a wall or at something that stands there already. Before every cluster a way of 3.5 m stays clear, and it has boxes that a match can
    /// feel, so that nobody walks through a car.
    /// </summary>
    internal static partial class LevelDressWalls
    {
        /// <summary>So much stays clear before a cluster and before every mouth of a street.</summary>
        private const float Clear = 3.5f;
        /// <summary>What all clusters of a stage may cost, and the narrowest area that has some.</summary>
        private const int BulkShare = 175000, OneMost = 5200;
        private const float Narrowest = 5.9f;
        /// <summary>So many metres of wall and more make a large one: a car, a row of bikes, a kitchen.</summary>
        private const float Large = 3f;

        // Name, metres along the wall, metres to the next of its kind, what it cannot do without, what it does. Tall ones want the air up to 2.6 m, those that are plain a wall without doors behind them.
        private static readonly HqScene
            Parked = new HqScene("covered car", 4.8f, 14, "CoveredCar", Big.Parked, deep: 2.1f), Bus = new HqScene("old coach", 8.4f, 60, "BusAbandoned", Big.OldCoach, tall: true, deep: 2.85f), Row = new HqScene("bike row", 3.3f, 12, "", Big.Row, deep: 2.05f),
            Grove = new HqScene("grove", 3.3f, 10, "BananaPlant|FanPalm|Shrub02", Big.Grove, tall: true, plain: true, deep: 1.5f), Nursery = new HqScene("nursery", 3f, 10, Planted, Big.Nursery, deep: 1.25f), Moving = new HqScene("moving", 3.5f, 14, Closets, Big.Moving, deep: 1.4f),
            Tower = new HqScene("tower", 2.2f, 7, "WoodenCrate01", Big.Tower, deep: 0.95f), Cart = new HqScene("cart", 3.4f, 14, "FoodCart", Big.Cart, deep: 1.95f), Tricycle = new HqScene("tricycle", 3f, 14, "WoodenCrate01|PlasticBasin", Big.Tricycle, deep: 1.5f),
            Stall = new HqScene("stall", 3.3f, 6, "WoodenCrate01|PlasticContainer", Big.Stall, tall: true, deep: 1.65f), Building = new HqScene("building", 3.2f, 16, "CementBag", Big.Building, plain: true, deep: 1.35f), Depot = new HqScene("depot", 3.6f, 9, "OldTyre", Big.Depot, deep: 1.45f),
            Baggage = new HqScene("baggage", 3.2f, 9, "VintageSuitcase", Big.Baggage, deep: 1.35f), Laundry = new HqScene("laundry", 3.3f, 11, "WashingMachine|PlasticBasin|PlasticBasket", Big.Laundry, deep: 1.35f), Grill = new HqScene("grill", 3.5f, 9, "BarrelStove|SmallLpgTank", Big.Grill, tall: true, deep: 1.85f),
            Power = new HqScene("power", 2.3f, 25, "UtilityBox01,UtilityBox02", Big.Power, plain: true, deep: 0.8f), Barricade = new HqScene("barricade", 3.5f, 16, "ConcreteRoadBarrier02|ConcreteRoadBarrier", Big.Barricade, deep: 1.3f), Barrels = new HqScene("barrels", 2.2f, 12, "Barrel02,Barrel03", Big.Barrels, deep: 1.2f),
            Bins = new HqScene("bins", 2.3f, 14, "MetalTrashCan", Big.Bins, deep: 1.05f), Shade = new HqScene("shade", 2.5f, 6, "PlasticBasin|PlasticBasket|WickerBasket01|PlasticCrate03", Big.Shade, tall: true, deep: 1.5f),
            Ends = new HqScene("crates", 1.45f, 4, "WoodenCrate01", Big.Ends, deep: 0.56f),
            Shave = new HqScene("barber", 2.8f, 30, "BarberShopChair01", Big.Haircut, tall: true, plain: true, deep: 1.8f), Sewing = new HqScene("tailor", 2.9f, 26, "SewingMachine", Big.Tailor, tall: true, plain: true, deep: 1.45f),
            Mending = new HqScene("mender", 3.3f, 20, "FridgeOld|WashingMachine", Big.Mender, tall: true, deep: 1.25f), TeaTable = new HqScene("elders", 2.8f, 16, "ChineseTeaTable", Big.Elders, deep: 1.5f),
            StreetTree = new HqScene("tree", 1.8f, 15, "TreeSmall02", Big.StreetTree, tall: true, plain: true, deep: 2.05f) { May = (site, wall, at) => Airy(site, wall, at, 1.7f, 3.6f, 2.5f, 5.6f) },
            OldTree = new HqScene("old tree", 2.3f, 60, "IslandTree02", Big.OldTree, tall: true, plain: true, deep: 2.3f) { May = (site, wall, at) => Airy(site, wall, at, 2.4f, 4.6f, 2.4f, 5.2f) },
            Party = new HqScene("singers", 3.2f, 22, "StageSpeaker", Big.Singers, deep: 1.7f), Sofa = new HqScene("sofa", 3f, 18, "SofaLeatherRed|Sofa02", Big.Lounge, deep: 1.55f);

        private static readonly Dictionary<Trade, (HqScene Scene, int Weight)[]> HqBulk = new Dictionary<Trade, (HqScene, int)[]>
        {
            [Trade.Home] = new[] { (Nursery, 6), (StreetTree, 5), (Row, 5), (TeaTable, 4), (Grove, 3), (Moving, 3), (Party, 3), (Sofa, 2), (Sewing, 2), (Mending, 2), (Shave, 2), (Tricycle, 2), (Building, 2), (Laundry, 1), (Parked, 1), (Power, 1), (Bins, 1) },
            [Trade.Joint] = new[] { (StreetTree, 6), (Row, 4), (Nursery, 4), (Parked, 5), (OldTree, 1), (Grove, 2), (Cart, 2), (Mending, 2), (Shave, 2), (Tricycle, 2), (Power, 2), (Building, 2), (Tower, 2), (Sofa, 2), (Party, 1), (Moving, 1), (Bins, 1), (Barrels, 1) },
            [Trade.Market] = new[] { (Stall, 9), (Shade, 7), (Tower, 5), (Ends, 6), (Tricycle, 4), (Cart, 4), (Row, 2), (Barrels, 2), (Bins, 1), (OldTree, 2), (Nursery, 1), (Power, 1) },
            [Trade.Eat] = new[] { (Grill, 7), (Cart, 5), (StreetTree, 4), (Party, 5), (Row, 4), (Tower, 3), (TeaTable, 2), (Nursery, 2), (Shave, 1), (Grove, 1), (Parked, 1), (Power, 1), (Bins, 1) },
            [Trade.Yard] = new[] { (Laundry, 6), (Moving, 5), (StreetTree, 4), (Mending, 4), (Row, 4), (Party, 3), (Sofa, 3), (Sewing, 3), (TeaTable, 3), (Nursery, 3), (Tricycle, 2), (Grove, 2), (Building, 2), (Parked, 1), (Power, 1), (Bins, 1) },
            [Trade.Park] = new[] { (Depot, 8), (Parked, 5), (Barrels, 4), (Building, 3), (Barricade, 2), (Sofa, 2), (Mending, 1), (Bus, 1), (Power, 1), (Tricycle, 1), (StreetTree, 1) },
            [Trade.Coach] = new[] { (Baggage, 7), (StreetTree, 4), (OldTree, 1), (Barricade, 3), (Bus, 3), (Barrels, 2), (Cart, 2), (Row, 2), (Power, 2), (Nursery, 2), (Shave, 1), (TeaTable, 1), (Grove, 1), (Parked, 1) }
        };
        private static readonly (HqScene Scene, int Weight)[] HqStore = { (Stall, 6), (Shade, 4), (Tower, 6), (Ends, 5), (Barrels, 2), (Bins, 1) };

        /// <summary>A cluster that stands already: its own ground, and the ground before it that stays clear.</summary>
        private readonly struct Cluster
        {
            public readonly string Name;
            public readonly Vector3 Min, Max, FrontMin, FrontMax;
            public Cluster(string name, (Vector3 Min, Vector3 Max) own, (Vector3 Min, Vector3 Max) front) => (Name, Min, Max, FrontMin, FrontMax) = (name, own.Min, own.Max, front.Min, front.Max);
            public Vector3 Middle => (Min + Max) * 0.5f;
        }

        internal static void Bulk(DressSite site, string stage, DressSheet sheet)
        {
            if (HqStock.Empty) return;
            Park(site, stage, sheet, true);
            List<Zone> zones = site.Zones.Where(z => (Outside(z) && z.Kind != ZoneKind.Alcove || z.Kind == ZoneKind.Hall) && Mathf.Min(z.X1 - z.X0, z.Z1 - z.Z0) >= Narrowest).ToList();
            // The square before the shop is the first thing that anybody sees of the game.
            float Wants(Zone zone) => ((zone.Size.x + zone.Size.z) * 2f + zone.Size.x * zone.Size.z * 0.06f) * (zone.Contains(0f, 3f) ? 2.2f : 1f);
            float wanted = zones.Sum(Wants);
            int spend = Mathf.RoundToInt(BulkShare * (site.Purse.Whole / (float)HqPurse.Full));
            var stand = new List<Cluster>();
            Dictionary<int, int> loose = HqSwap.Yielding(site);
            var walk = new DressWalk(site);
            foreach (Zone zone in zones)
            {
                int before = site.Purse.Left;
                site.Purse.Floor = before - Mathf.RoundToInt(spend * Wants(zone) / wanted);
                wanted -= Wants(zone);
                var dice = new DressDice($"{stage} bulk {zone.Name}");
                Fill(site, zone, dice, stage, sheet, stand, loose, walk);
                if (TradeOf(site, zone) == Trade.Market) Skirts(site, zone, dice, sheet);
                if (Outside(zone)) Litter(site, zone, dice, sheet, stand);
                spend -= before - site.Purse.Left;
            }
            site.Purse.Floor = 0;
        }

        /// <summary>One area: clusters at its walls and at what stands in it, those under a lamp first, until no place is far from one.</summary>
        private static void Fill(DressSite site, Zone zone, DressDice dice, string stage, DressSheet sheet, List<Cluster> stand, Dictionary<int, int> loose, DressWalk walk)
        {
            Trade trade = TradeOf(site, zone);
            (HqScene Scene, int Weight)[] deck = (zone.Kind == ZoneKind.Hall ? HqStore : HqBulk[trade]).Where(s => HqStock.Meets(s.Scene.Needs)).ToArray();
            if (deck.Length == 0) return;
            (string[] tall, string[] small, int look) = GardenOf(stage, trade);
            List<(Vector3 Min, Vector3 Max)> mouths = Mouths(site, zone);
            Vector3[] lamps = site.Taken.Where(t => t.Kind == "Lamps").Select(t => t.Origin).ToArray();
            // Dense in one corner and loose in the next.
            var gaps = new Dictionary<(int, int), float>();
            var places = new List<(DressWall Wall, float At, float Order)>();
            foreach (DressWall wall in site.Walls.Where(w => w.Zone.Name == zone.Name).Concat(site.Sides(zone, 1.3f)))
                for (float at = wall.From + 0.9f; at < wall.To - 0.8f; at += 0.35f)
                {
                    Vector3 foot = wall.At(at, 0f, 1f);
                    float dark = lamps.Length == 0 ? 0f : Mathf.Min(9f, lamps.Min(lamp => Flat(lamp - foot))) / 9f;
                    places.Add((wall, at, dice.Range(0f, 1f) + dark * 0.6f));
                }
            // Large ones first, or the small ones have taken all places; one for every sixteen metres of wall.
            int large = Mathf.CeilToInt((zone.Size.x + zone.Size.z) / 8f);
            places.Sort((a, b) => a.Order.CompareTo(b.Order));
            foreach ((bool big, DressWall wall, float at) in new[] { true, false }.SelectMany(big => places.Select(p => (big, p.Wall, p.At))))
            {
                if (big && large <= 0) continue;
                // Not half a cluster because the rest was too dear.
                if (!site.Purse.Has(OneMost)) return;
                Vector3 foot = wall.At(at, 0f, 1f);
                (int, int) cell = (Mathf.FloorToInt(foot.x / 9f), Mathf.FloorToInt(foot.z / 9f));
                if (!gaps.TryGetValue(cell, out float gap)) gaps[cell] = gap = trade == Trade.Market ? dice.Range(0.4f, 1.9f) : dice.Range(0.9f, 3.4f);
                List<(HqScene Scene, int Weight)> left = deck.Where(s => !big || s.Scene.Width >= Large).ToList();
                for (int go = 0; go < 5 && left.Count > 0; go++)
                {
                    int roll = dice.Whole(0, left.Sum(s => s.Weight)), pick = 0;
                    while ((roll -= left[pick].Weight) >= 0) pick++;
                    HqScene scene = left[pick].Scene;
                    left.RemoveAt(pick);
                    if (stand.Any(c => Apart(c, foot) < scene.Width * 0.5f + gap || c.Name == scene.Name && Flat(c.Middle - foot) < scene.Weight) || scene.May != null && !scene.May(site, wall, at) || !Fits(site, zone, wall, at, scene, mouths, stand, loose, out Cluster cluster, out float back, out bool roofed)) continue;
                    int paid = site.Purse.Left;
                    var own = new DressSheet { Dark = sheet.Dark };
                    scene.Do(new Spot
                    {
                        Site = site, Roofed = roofed, Wall = wall, Sheet = own, Dice = dice, Middle = at, Width = scene.Width, Deep = scene.Deep, Back = back, F = wall.Frame(at, 0f, back), Part = DressPart.Hq, Purse = site.Purse, Trade = trade, Tall = tall, Small = small, Look = look,
                        Mesh = own.Mesh(DressPart.Hq, Stuff, foot, DressReach.Middle), Paper = own.Mesh(DressPart.Hq, Paper, foot, DressReach.Middle), Dirt = own.Mesh(DressPart.Hq, Dirt, foot, DressReach.Middle)
                    });
                    float from = at - scene.Width * 0.5f, to = at + scene.Width * 0.5f;
                    DressStood[] gone = site.Stood.Where(o => o.Wall == wall && o.Over(from + 0.1f, to - 0.1f)).ToArray();
                    if (own.Pieces.Count == 0 || gone.Length > 0 && Weigh(own, wall, from, to) < AsLarge * gone.Sum(o => o.Mass) || !walk.Add(cluster.Min, cluster.Max))
                    {
                        site.Purse.Left = paid;
                        continue;
                    }
                    Join(own.Solids, 0);
                    sheet.Add(own);
                    foreach (DressStood o in gone) o.Done = true;
                    stand.Add(cluster);
                    if (scene.Width >= Large) large--;
                    foreach (int thing in loose.Keys.Where(i => Touch((site.Taken[i].Min, site.Taken[i].Max), (cluster.Min, cluster.Max))).ToList())
                    {
                        HqSwap.Yield(site, sheet, loose[thing]);
                        loose.Remove(thing);
                    }
                    site.Occupy("Dress " + scene.Name, "Bulk", cluster.Min, cluster.Max);
                    break;
                }
            }
        }

        private static float Flat(Vector3 way) => Mathf.Sqrt(way.x * way.x + way.z * way.z);

        /// <summary>From a point to the nearest edge of a cluster.</summary>
        private static float Apart(Cluster c, Vector3 at) => Flat(new Vector3(Mathf.Max(0f, Mathf.Max(c.Min.x - at.x, at.x - c.Max.x)), 0f, Mathf.Max(0f, Mathf.Max(c.Min.z - at.z, at.z - c.Max.z))));

        private static bool Touch((Vector3 Min, Vector3 Max) a, (Vector3 Min, Vector3 Max) b) => a.Min.x < b.Max.x && a.Max.x > b.Min.x && a.Min.z < b.Max.z && a.Max.z > b.Min.z;

        /// <summary>May this scene stand here? Its ground is free, and everybody still gets past it.</summary>
        private static bool Fits(DressSite site, Zone zone, DressWall wall, float at, HqScene scene, List<(Vector3 Min, Vector3 Max)> mouths, List<Cluster> stand, Dictionary<int, int> loose, out Cluster cluster, out float back, out bool roofed)
        {
            cluster = default;
            roofed = false;
            // The side of a stall is no wall: there is nothing to keep away from at its ends.
            bool side = wall.Modules.Count == 0;
            float from = at - scene.Width * 0.5f, to = at + scene.Width * 0.5f, margin = side ? 0f : 0.35f;
            back = 0.012f;
            if (from < wall.From + margin || to > wall.To - margin || side && scene.Plain || wall.Gate(from) || wall.Gate(at) || wall.Gate(to)) return false;
            back += Mathf.Max(0f, wall.Relief(from, to, 0f, 1.1f, out _));
            if (back > 0.2f || scene.Plain && wall.Opens(from + 0.35f, to - 0.35f)) return false;
            foreach (DressWall.Block block in wall.Blocks)
            {
                if (loose.ContainsKey(block.Thing - 1)) continue;
                bool roof = block.Piece.StartsWith("Canopy_", StringComparison.Ordinal);
                if (block.From < to + 0.02f && block.To > from - 0.02f && block.Low < (scene.Tall ? 2.6f : 1.6f) && block.High > 0.05f && block.Near < scene.Deep + 0.1f && block.Far > (side ? 0.03f : 0f))
                {
                    // Under a tarpaulin there is room, but for its four poles.
                    if (!roof) return false;
                    foreach (float x in new[] { block.From + 0.1f, block.To - 0.1f })
                    foreach (float z in new[] { block.Near + 0.1f, block.Far - 0.1f })
                        if (x > from - 0.05f && x < to + 0.05f && z > 0f && z < scene.Deep) return false;
                    roofed = true;
                }
                if (block.Kind == "Solid" && block.High > 0.3f && block.Low < 1.8f && block.From < to + 0.3f && block.To > from - 0.3f && block.Near < scene.Deep + Clear && block.Far > scene.Deep) return false;
            }
            (Vector3 Min, Vector3 Max) Ground(float a, float b, float near, float far)
            {
                Vector3 p = wall.At(a, 0f, near), q = wall.At(b, 2f, far);
                return (Vector3.Min(p, q), Vector3.Max(p, q));
            }
            (Vector3 Min, Vector3 Max) own = Ground(from, to, 0f, scene.Deep), front = Ground(from - 0.3f, to + 0.3f, scene.Deep, scene.Deep + Clear), open = Ground(from, to, scene.Deep, scene.Deep + Clear);
            if (!zone.Contains(open.Min.x + 0.01f, open.Min.z + 0.01f) || !zone.Contains(open.Max.x - 0.01f, open.Max.z - 0.01f)) return false;
            if (site.Bars(own.Min, own.Max)) return false;
            if (mouths.Any(m => Touch(m, own))) return false;
            foreach (Cluster other in stand)
                if (Touch((other.Min, other.Max), own) || Touch((other.Min, other.Max), front) || Touch((other.FrontMin, other.FrontMax), own)) return false;
            cluster = new Cluster(scene.Name, own, front);
            return true;
        }

        /// <summary>Is there room for the crown of a tree over this place? Its leaves may hang into a balcony, but not before a lamp or a sign, and not through a tarpaulin.</summary>
        private static bool Airy(DressSite site, DressWall wall, float at, float half, float front, float low, float high)
        {
            if (wall.Modules.Count == 0) return false;
            Vector3 a = wall.At(at - half, low, 0.45f), b = wall.At(at + half, high, front);
            return !site.Hits(Vector3.Min(a, b), Vector3.Max(a, b), t => t.Kind == "Lamps" || t.Kind == "Signs" || t.Kind == "Walls" || t.Piece.StartsWith("Canopy_", StringComparison.Ordinal) || t.Piece == "Umbrella_Market" || t.Piece == "St_Parasol");
        }

        /// <summary>The ground before every gap in the walls of an area: there people come in, and there they run.</summary>
        private static List<(Vector3 Min, Vector3 Max)> Mouths(DressSite site, Zone zone)
        {
            var mouths = new List<(Vector3, Vector3)>();
            foreach (bool alongX in new[] { true, false })
            foreach (int facing in new[] { 1, -1 })
            {
                float line = alongX ? facing > 0 ? zone.Z0 : zone.Z1 : facing > 0 ? zone.X0 : zone.X1, at = alongX ? zone.X0 : zone.Z0, end = alongX ? zone.X1 : zone.Z1;
                void Open(float from, float to)
                {
                    if (to - from < 0.7f) return;
                    Vector3 a = alongX ? new Vector3(from, 0f, line) : new Vector3(line, 0f, from), b = alongX ? new Vector3(to, 0f, line + facing * Clear) : new Vector3(line + facing * Clear, 0f, to);
                    mouths.Add((Vector3.Min(a, b), Vector3.Max(a, b)));
                }
                foreach (DressWall wall in site.Walls.Where(w => w.Zone.Name == zone.Name && w.AlongX == alongX && w.Facing == facing).OrderBy(w => w.From))
                {
                    Open(at, wall.From - 0.16f);
                    at = Mathf.Max(at, wall.To + 0.16f);
                }
                Open(at, end);
            }
            return mouths;
        }

        /// <summary>Boxes that nobody could pass between become one, if that does not fill much air.</summary>
        private static void Join(List<DressSolid> solids, int first)
        {
            static float Room(Vector3 min, Vector3 max) => (max.x - min.x) * (max.y - min.y) * (max.z - min.z);
            for (int i = first; i < solids.Count; i++)
                for (int j = i + 1; j < solids.Count; j++)
                {
                    DressSolid a = solids[i], b = solids[j];
                    Vector3 min = Vector3.Min(a.Min, b.Min), max = Vector3.Max(a.Max, b.Max);
                    if (Mathf.Abs(a.Max.y - b.Max.y) > 0.35f || Room(min, max) > 1.45f * (Room(a.Min, a.Max) + Room(b.Min, b.Max))) continue;
                    solids[i] = new DressSolid { Name = a.Name, Min = min, Max = max };
                    solids.RemoveAt(j);
                    j = i;
                }
        }

        /// <summary>Goods along the foot of the stalls. Pictures only, no further out than at a wall: the box of the stall keeps everybody away from there already.</summary>
        private static void Skirts(DressSite site, Zone zone, DressDice dice, DressSheet sheet)
        {
            foreach (DressWall side in site.Sides(zone, 0f).Where(s => s.Length > 1f).ToList())
            {
                if (!dice.Chance(0.86f) || !side.Free(side.From + 0.02f, side.To - 0.02f, 0.02f, 0.7f, Farthest + 0.05f, 0.03f) || site.Kept(side.At((side.From + side.To) * 0.5f, 0f, 0.2f), side.Length * 0.5f) || Mouth(site, side)) continue;
                float middle = (side.From + side.To) * 0.5f, half = side.Length * 0.5f - 0.04f;
                Vector3 foot = side.At(middle, 0f, 0f);
                var s = new Spot
                {
                    Site = site, Wall = side, Sheet = sheet, Dice = dice, Middle = middle, Width = side.Length, Back = 0.015f, F = side.Frame(middle, 0f, 0.015f), Part = DressPart.Hq, Purse = site.Purse, Trade = Trade.Market,
                    Mesh = sheet.Mesh(DressPart.Hq, Stuff, foot), Paper = sheet.Mesh(DressPart.Hq, Paper, foot, DressReach.Middle), Dirt = sheet.Mesh(DressPart.Hq, Dirt, foot, DressReach.Middle)
                };
                // One seller, one kind of goods.
                string[] row = dice.Pick(new[] { new[] { "Basket_Tomato", "Basket_Greens", "Basket_Chayote" }, new[] { "Basket_Greens" }, new[] { "Sack_Rice" }, new[] { "Foam_Box", "Basket_Greens" }, new[] { "Foam_Box", "Basket_Chayote" } });
                for (float at = -half + dice.Range(0f, 0.2f); at < half - 0.2f;)
                {
                    if (dice.Chance(0.45f) && at < half - 0.4f)
                    {
                        float wide = s.Set(s.Any(Basins + "|" + Boxes_), at, most: 600, edge: true, broad: true, wide: half - at + 0.05f);
                        if (wide > 0f)
                        {
                            s.Heap();
                            at += wide + dice.Range(0.02f, 0.1f);
                            continue;
                        }
                    }
                    string piece = dice.Pick(row);
                    (Vector3 min, Vector3 max) = Size(piece);
                    float turn = max.z - min.z > max.x - min.x + 0.02f ? 90f : 0f, width = turn > 0f ? max.z - min.z : max.x - min.x, deep = turn > 0f ? max.x - min.x : max.z - min.z, scale = Mathf.Min(0.98f, s.Room / (deep + 0.006f));
                    if (at + width * scale > half + 0.05f) break;
                    if (scale > 0.8f) s.Put(piece, at + width * scale * 0.5f, turn, scale);
                    at += width * scale + dice.Range(0.02f, dice.Chance(0.25f) ? 0.6f : 0.1f);
                }
            }
        }

        /// <summary>What lies flat on a wide street since everybody ran: cartons that were trodden on, paper, a sheet. Lower than the sole of a shoe, so it may lie where people walk.</summary>
        private static void Litter(DressSite site, Zone zone, DressDice dice, DressSheet sheet, List<Cluster> stand)
        {
            for (int left = Mathf.RoundToInt(zone.Size.x * zone.Size.z / 38f), go = 0; left > 0 && go < 400; go++)
            {
                var spot = new Vector3(dice.Range(zone.X0 + 1.4f, zone.X1 - 1.4f), 0f, dice.Range(zone.Z0 + 1.4f, zone.Z1 - 1.4f));
                if (site.Kept(spot, 0.5f) || site.Pools.Any(p => Flat(p.Spot - spot) < p.Radius + 0.9f) || stand.Any(c => Apart(c, spot) < 0.8f) || site.Hits(spot - new Vector3(0.9f, 0f, 0.9f), spot + new Vector3(0.9f, 0.5f, 0.9f), t => t.Max.y > 0.05f)) continue;
                left--;
                var f = new DressFrame(spot, dice.Range(0f, 360f));
                int kind = dice.Whole(0, 10);
                if (kind < 4)
                {
                    DressMesh mesh = sheet.Mesh(DressPart.Hq, Stuff, spot, DressReach.Middle);
                    for (int i = dice.Whole(1, 4); i > 0; i--) mesh.Box(f.Moved(dice.Range(-0.5f, 0.5f), 0f, dice.Range(-0.4f, 0.4f)).Turned(dice.Range(-50f, 50f)), 0f, i * 0.006f, 0f, dice.Range(0.45f, 0.9f), 0.006f, dice.Range(0.4f, 0.7f), "cardboard");
                }
                else if (kind < 8) sheet.Mesh(DressPart.Hq, Paper, spot, DressReach.Middle).Patch(spot, 1.6f, 1.3f, dice.Range(0f, 360f), Atlas(512 * dice.Whole(0, 4), 1440, 512, 512), 0.0085f);
                else
                {
                    float wide = dice.Range(0.8f, 1.5f), deep = dice.Range(0.7f, 1.1f), a = dice.Range(0f, 6f), b = dice.Range(0f, 6f);
                    DressMesh mesh = sheet.Mesh(DressPart.Hq, Stuff, spot, DressReach.Middle);
                    mesh.Sheet((u, v) => f.At((u - 0.5f) * wide + 0.08f * Mathf.Sin(v * 5f + a), 0.012f + 0.009f * Mathf.Sin(u * 11f + a + v * 2f) * Mathf.Cos(v * 8f + b), (v - 0.5f) * deep + 0.07f * Mathf.Sin(u * 6f + b)), 7, 4, mesh.Cell(dice.Pick(new[] { "canvas", "plastic_blue", "cloth_red", "sack", "cloth_white" }), 0.45f, 0.45f), false);
                }
            }
        }

        /// <summary>Is there less than a man's width before this side? Then nothing more may narrow it.</summary>
        private static bool Mouth(DressSite site, DressWall side) => side.Blocks.Any(b => b.Kind == "Solid" && b.High > 0.3f && b.Low < 1.8f && b.Near > 0.02f && b.Near < 1.5f && b.From < side.To && b.To > side.From);

        private sealed partial class Spot
        {
            public DressSite Site;
            /// <summary>Not zero: a cluster that may come out so far from its wall.</summary>
            public float Deep;
            /// <summary>There is a tarpaulin over it already.</summary>
            public bool Roofed;

            /// <summary>The top of the last thing, however it lies.</summary>
            public float Crest => On.Corners(Under.Min, Under.Max).Max.y;

            /// <summary>What is as high as this throws its own shadow.</summary>
            private const float Tallish = 0.9f;

            /// <summary>A box that a match can feel, in the metres of this scene.</summary>
            /// <param name="shade">It throws the shadow of the small things in it.</param>
            public void Solid(string name, float x0, float x1, float z0, float z1, float high, bool shade = true)
            {
                Vector3 a = F.At(x0, 0f, z0), b = F.At(x1, high, z1);
                Sheet.Solids.Add(new DressSolid { Name = name, Min = Vector3.Min(a, b), Max = Vector3.Max(a, b), Shade = shade });
            }

            /// <summary>A thing of the library that stands free: the middle of its foot on x, z. False if there is none, or the purse is empty.</summary>
            public bool Stand(string family, float x, float z, float yaw = 0f, float scale = 1f, float lift = 0f, float lean = 0f, float roll = 0f, int most = 700, bool solid = false)
            {
                if (string.IsNullOrEmpty(family)) return false;
                HqThing[] kinds = HqStock.Kinds(HqStock.Prefix + family);
                if (kinds.Length == 0) return false;
                HqThing thing = Dice.Pick(kinds);
                var piece = new DressPiece { Part = Part, Piece = thing.Name, Yaw = yaw, Lean = lean, Roll = roll, Scale = Vector3.one * scale, Skip = thing.Skip(most) };
                if (!Purse.Take(thing.Triangles[piece.Skip])) return false;
                (Vector3 min, Vector3 max) = piece.Corners(thing.Min, thing.Max);
                float wide = max.x - min.x, deep = max.z - min.z;
                piece.Position = F.At(x - (min.x + max.x) * 0.5f, lift - min.y, z - (min.z + max.z) * 0.5f);
                piece.Yaw += Wall.Yaw;
                piece.Casts = max.y - min.y > Tallish;
                Sheet.Pieces.Add(piece);
                (Under, On) = (thing, piece);
                if (lift < 0.02f) Shadow(x, z, wide, deep);
                if (solid) Solid(family, x - wide * 0.5f, x + wide * 0.5f, z - deep * 0.5f, z + deep * 0.5f, lift + max.y - min.y, !piece.Casts);
                return true;
            }

            /// <summary>A piece of the old kit that stands free, by its own origin.</summary>
            public void Old(string piece, float x, float z, float yaw = 0f, float lift = 0f, float scale = 1f)
            {
                (Vector3 min, Vector3 max) = Size(piece);
                Sheet.Pieces.Add(new DressPiece { Part = Part, Piece = piece, Position = F.At(x, lift, z), Yaw = Wall.Yaw + yaw, Scale = Vector3.one * scale, Casts = max.y * scale > Tallish });
                bool turned = Mathf.Abs(Mathf.Sin(yaw * Mathf.Deg2Rad)) > 0.7f;
                float wide = (max.x - min.x) * scale, deep = (max.z - min.z) * scale;
                if (lift < 0.02f) Shadow(x, z, turned ? deep : wide, turned ? wide : deep);
            }

            /// <summary>A plant in a pot, with its stem on x, z.</summary>
            public bool Pot(string family, float x, float z, float tall, float wide, int most, float lift = 0f)
            {
                // Its leaves may touch the wall, but not come out on the other side.
                if (!Potted(Site, Sheet, Dice, family, F.At(x, lift, z), tall, Mathf.Min(wide, (z + 0.2f) * 2f), most)) return false;
                if (lift < 0.02f) Shadow(x, z, 0.36f, 0.36f);
                return true;
            }

            /// <summary>A plant that grows out of a bed. What comes in a pot goes into the earth with it.</summary>
            public bool Root(string family, float x, float z, float tall, float wide, int most, float lift)
            {
                HqThing[] kinds = HqStock.Kinds(HqStock.Prefix + family).Where(k => k.Size.y > 0.1f).ToArray();
                if (kinds.Length == 0) return false;
                HqThing plant = Dice.Pick(kinds);
                float scale = Mathf.Min(1.25f, Mathf.Min(tall / plant.Size.y, Mathf.Min(wide, (z + 0.22f) * 2f) / Mathf.Max(plant.Size.x, plant.Size.z)));
                if (scale < 0.3f || !Purse.Take(plant.Triangles[plant.Skip(most)])) return false;
                DressPiece grown = HqSwap.Rooted(plant, F.At(x, lift - HqStock.Pot(plant.Name) * scale * 0.96f, z), Dice.Range(0f, 360f), Vector3.one * scale, most);
                grown.Casts = plant.Size.y * scale > Tallish;
                Sheet.Pieces.Add(grown);
                return true;
            }
        }

        /// <summary>The clusters. x runs along the wall, z away from it, and what is higher than a knee has a box.</summary>
        private static partial class Big
        {
            private static readonly string[] Bikes = { "Motorbike_Street", "St_Motorbike_Blue", "St_Motorbike_Black", "St_Motorbike_White" };

            private static float Side(Spot s) => s.Dice.Chance(0.5f) ? 1f : -1f;
            /// <summary>A parasol whose cloth does not come out on the other side of the wall.</summary>
            private static void Parasol(Spot s, float x, float z)
            {
                string kind = s.Dice.Chance(0.6f) ? "St_Parasol" : "Umbrella_Market";
                float round = Size(kind).Max.x, scale = Mathf.Min(1f, (z + 0.24f) / round);
                if (scale < 0.86f) (kind, scale) = ("St_Parasol", Mathf.Min(1f, (z + 0.24f) / Size("St_Parasol").Max.x));
                s.Old(kind, x, z, s.Dice.Range(0f, 90f), scale: scale);
            }

            private static void Oil(Spot s, float x, float z, float size) => s.Dirt.Patch(s.F.At(x, 0f, z), size, size * 0.8f, s.Dice.Range(0f, 360f), Atlas(1024, 512, 512, 512), 0.006f);

            internal static void Parked(Spot s)
            {
                s.Stand("CoveredCar", 0f, 1.06f, 90f * Side(s) + s.Jitter(1.2f), most: 2500, solid: true);
                Oil(s, s.Jitter(1f), 1.3f, 1.5f);
            }

            /// <summary>Motorbikes with their noses at the wall or away from it, as close as they can stand.</summary>
            internal static void Row(Spot s)
            {
                int count = 4, first = s.Dice.Whole(0, 4), other = s.Dice.Whole(0, 4), odd = s.Dice.Whole(0, 11);
                float step = 0.77f, nose = 90f * Side(s);
                for (int i = 0; i < count; i++)
                {
                    float x = (i - (count - 1) * 0.5f) * step + s.Jitter(0.03f), z = 1.02f + s.Jitter(0.05f), turn = nose + s.Jitter(5f);
                    // Those of the library look along z, those of the kit along x.
                    if (i == other && s.Stand(s.Any("MotorbikeCub|ScooterOld"), x, z, turn + 90f, most: 3000) || i == odd && s.Stand("BicycleOld", x, z, turn + 90f, most: 2000)) continue;
                    s.Old(i == odd - 4 ? "Motorbike_Covered" : Bikes[(first + i) % 4], x, z, turn);
                }
                s.Solid("Bikes", -count * step * 0.5f + 0.04f, count * step * 0.5f - 0.04f, 0.12f, 1.92f, 1.02f, false);
                Oil(s, s.Jitter(1f), 1.2f, 1.1f);
            }

            /// <summary>A bed of bricks, and in it what grows by itself once somebody has planted it.</summary>
            internal static void Grove(Spot s)
            {
                float w = s.Width * 0.5f - 0.08f, d = s.Deep - 0.14f, high = s.Dice.Range(0.3f, 0.42f), side = Side(s);
                const float thick = 0.11f;
                string skin = s.Dice.Pick(new[] { "concrete", "meat", "ash" });
                s.Mesh.Box(s.F, 0f, 0f, d - thick * 0.5f, w * 2f, high, thick, skin, "concrete");
                foreach (int k in new[] { -1, 1 }) s.Mesh.Box(s.F, k * (w - thick * 0.5f), 0f, (d - thick) * 0.5f, thick, high, d - thick, skin, "concrete");
                float soil = high - 0.05f;
                s.Mesh.Quad(s.F.At(-w + thick, soil, 0f), s.F.At(-w + thick, soil, d - thick), s.F.At(w - thick, soil, d - thick), s.F.At(w - thick, soil, 0f), s.Mesh.Cell("wood_dark", 0.44f, 0.44f));
                s.Shadow(0f, d * 0.5f, w * 2f, d);
                s.Solid("Bed", -w, w, 0f, d, high + 0.3f, false);
                s.Root("BananaPlant", side * w * 0.42f, d * 0.62f, s.Dice.Range(2.5f, 3.2f), 2.6f, 1200, soil);
                string bush = s.Any("FanPalm|Shrub02");
                // The palm has a tub of several parts.
                s.Root(bush, -side * w * 0.45f, d * 0.52f, 1.7f, 1.7f, 1200, bush == "FanPalm" ? soil - 0.22f : soil);
                if (s.Dice.Chance(0.5f)) s.Root("Shrub02", -side * w * 0.02f, d * 0.4f, 1.3f, 1.1f, 700, soil);
                string low = s.Any("Fern02|AnthuriumBotany01|PeriwinklePlant");
                for (float x = -w + 0.25f; x < w - 0.2f; x += s.Dice.Range(0.3f, 0.55f)) s.Root(s.Dice.Chance(0.6f) ? low : "GrassMedium02", x, d - s.Dice.Range(0.24f, 0.4f), 0.45f, 0.6f, 330, soil);
            }

            /// <summary>The garden of somebody who has none: tall pots behind, small ones on boxes before them.</summary>
            internal static void Nursery(Spot s)
            {
                float w = s.Width * 0.5f;
                for (float x = -w + 0.45f; x < w - 0.3f; x += s.Dice.Range(0.8f, 1.1f)) s.Pot(s.Dice.Pick(s.Tall), x, 0.42f, s.Dice.Range(1.3f, 2.15f), 1.1f, 1100);
                float at = -w + 0.45f;
                if (s.Dice.Chance(0.6f) && s.Stand("PlanterBox03", at + 0.05f, 0.88f))
                {
                    float top = s.High - 0.08f, wide = s.Under.Size.x * 0.5f - 0.03f, deep = s.Under.Size.z * 0.5f - 0.03f;
                    // Its floor lies too deep for these roots.
                    s.Mesh.Quad(s.F.At(at + 0.05f - wide, top, 0.88f - deep), s.F.At(at + 0.05f - wide, top, 0.88f + deep), s.F.At(at + 0.05f + wide, top, 0.88f + deep), s.F.At(at + 0.05f + wide, top, 0.88f - deep), s.Mesh.Cell("wood_dark", wide * 2f, deep * 2f));
                    string low = s.Any("Fern02|PeriwinklePlant");
                    for (float x = at - 0.24f; x < at + 0.4f; x += s.Dice.Range(0.22f, 0.34f)) s.Root(low, x, 0.88f + s.Jitter(0.08f), 0.5f, 0.6f, 250, top);
                    at += 0.9f;
                }
                for (float step; at < w - 0.2f; at += step)
                {
                    float lift = 0f;
                    step = s.Dice.Range(0.5f, 0.75f);
                    // A chest is wider than a pot.
                    if (s.Dice.Chance(0.4f) && at < w - 0.5f && s.Stand("WoodenCrate01", at += 0.1f, 0.84f, s.Jitter(4f), most: 450)) (lift, step) = (s.High, s.Dice.Range(0.74f, 0.88f));
                    s.Pot(s.Dice.Chance(0.5f) ? "PottedPlant02" : s.Dice.Pick(s.Small), at, 0.84f + s.Jitter(0.06f), s.Dice.Range(0.45f, 0.8f), 0.62f, 720, lift);
                }
                s.Stand("WateringCanMetal01", s.Jitter(w - 0.4f), 1.12f, s.Dice.Range(0f, 360f), most: 470);
                s.Solid("Pots", -w + 0.12f, w - 0.12f, 0.1f, 1.08f, 0.62f);
            }

            /// <summary>A flat was cleared out, and the lorry never came.</summary>
            internal static void Moving(Spot s)
            {
                float w = s.Width * 0.5f, side = Side(s);
                if (s.Stand(s.Any(Closets), -side * (w - 0.72f), 0.34f, s.Jitter(2.5f), most: 1300, solid: true)) s.Load(0.4f, 520, s.High < 1.5f, Keepsakes);
                if (s.Dice.Chance(0.5f) && s.Stand("OldBedFrame", side * (w - 1.06f), 0.54f, side * 90f + s.Jitter(2f), most: 1300))
                {
                    // It stands there as it did upstairs, and on it lies what the lorry should have taken as well.
                    s.Load(0.6f, 560, true, "VintageSuitcase", "ThrowPillows01", "PlasticBasket_4", "Television02", "WickerBasket02", "Boombox");
                    s.Solid("Bed", side > 0f ? w - 2.06f : -w + 0.06f, side > 0f ? w - 0.06f : -w + 2.06f, 0.1f, 0.98f, 0.9f);
                    s.Stand(s.Any(Chair + "|ChineseArmchair"), -side * (w - 0.55f), 1f, s.Dice.Range(150f, 210f), most: 800);
                    s.Stand("VintageSuitcase", -side * 0.38f, 1.14f, s.Jitter(9f), most: 560);
                    s.Stand(s.Any("FanStanding|PlasticBasket_4|WickerBasket02"), side * (w - 0.5f), 1.2f, s.Jitter(30f), most: 1100);
                    return;
                }
                if (s.Stand(s.Any(Racks + "|" + Closets), side * (w - 0.7f), 0.33f, s.Jitter(3f), most: 1300, solid: true)) s.Load(0.4f, 520, s.High < 1.5f, Keepsakes);
                if (s.Stand(s.Any("PaintedWoodenCabinet|WoodenCrate01"), side * 0.05f, 0.36f, s.Jitter(4f), most: 1000, solid: true)) s.Top(s.Any("Television02|Television01|Boombox"), 0f, s.Jitter(14f), most: 700);
                string chair = s.Any(Chair + "|ChineseArmchair");
                s.Stand(chair, -side * 0.35f, 0.92f, s.Dice.Range(120f, 240f), most: 800);
                if (s.Dice.Chance(0.6f)) s.Stand(s.Any(Chair), side * 0.4f, 0.98f, s.Dice.Range(0f, 360f), lean: 88f, most: 560);
                s.Stand("VintageSuitcase", -side * (w - 0.6f), 0.92f, s.Jitter(16f), most: 560);
                s.Stand(s.Any("FanStanding|PlasticBasket_4|WickerBasket02"), side * (w - 0.35f), 1.05f, s.Jitter(30f), most: 1100);
            }

            /// <summary>Crates as high as a man, as the market leaves them at night.</summary>
            internal static void Tower(Spot s)
            {
                float w = s.Width * 0.5f, side = Side(s);
                // Shut chests, one pile higher than the other, with something green or something lost on them.
                for (int pile = 0; pile < 2; pile++)
                {
                    float x = -side * (w - 0.47f - pile * 0.87f), top = Pile(s, x, 0.27f, s.Dice.Range(1.05f, 1.5f) - pile * 0.34f);
                    if (pile == 0 && s.Dice.Chance(0.7f)) s.Pot(s.Dice.Pick(s.Small), x, 0.27f, 0.6f, 0.6f, 700, top);
                    else Goods(s, x + s.Jitter(0.1f), 0.27f, top);
                }
                Goods(s, -side * (w - 0.55f), 0.74f);
                if (s.Dice.Chance(0.7f)) Goods(s, -side * (w - 1.2f), 0.74f);
                s.Old("St_Beer_Crates", side * (w - 0.28f), 0.24f, s.Jitter(2f));
                if (s.Dice.Chance(0.6f)) s.Old("St_Beer_Crates", side * (w - 0.28f), 0.24f, 180f + s.Jitter(2f), 0.8f);
                s.Solid("Crates", -w + 0.06f, w - 0.06f, 0.04f, 0.8f, 1.05f);
            }

            /// <summary>A basket, a basin or a crate with something to sell in it; every third one is of the old kit, which has other vegetables.</summary>
            private static void Goods(Spot s, float x, float z, float lift = 0f)
            {
                if (lift > 0f && s.Dice.Chance(0.22f) && s.Stand("Bananas_1", x - 0.19f, z + s.Jitter(0.04f), s.Dice.Range(0f, 360f), 1.35f, lift, most: 350))
                    for (int i = 0; i < 2; i++) s.Stand("Bananas_1", x + i * 0.19f, z + s.Jitter(0.05f), s.Dice.Range(0f, 360f), 1.3f, lift, most: 350);
                else if (s.Dice.Chance(0.35f)) s.Old(s.Dice.Pick(new[] { "Basket_Tomato", "Basket_Chayote", "Basket_Greens" }), x, z, s.Dice.Range(0f, 360f), lift);
                else if (s.Stand(s.Any(lift > 0f ? Basins : "PlasticBasket_1|IndustrialPasticContainer|" + Basins), x, z, s.Jitter(lift > 0f ? 40f : 6f), lift: lift, most: 600)) s.Heap();
            }

            /// <summary>One woman, one parasol, and what she had to sell around her.</summary>
            internal static void Shade(Spot s)
            {
                float w = s.Width * 0.5f, side = Side(s);
                if (!s.Roofed) Parasol(s, side * 0.1f, 0.78f);
                for (float x = -w + 0.34f; x < w - 0.2f; x += s.Dice.Range(0.52f, 0.62f))
                    Goods(s, x, 1.08f + s.Jitter(0.07f));
                float left = -side * (w - 0.52f), high = 0f;
                for (int i = s.Roofed ? s.Dice.Whole(3, 5) : 1; i > 0 && s.Stand("WoodenCrate01", left + s.Jitter(0.03f), 0.36f, s.Jitter(5f), lift: high, most: 450); i--) high = s.High - 0.004f;
                if (high > 0f) Goods(s, left + s.Jitter(0.1f), 0.36f, high);
                s.Old(s.Dice.Pick(StoolKinds), side * 0.35f, 0.42f, s.Jitter(40f));
                s.Solid("Goods", -w + 0.12f, w - 0.12f, 0.16f, 1.3f, 0.5f);
            }

            /// <summary>Boxes of one kind on top of each other: crates of plastic, chests, foam boxes for fish and ice, crates of beer, cartons. Returns how high they stand.</summary>
            private static float Pile(Spot s, float x, float z, float tall)
            {
                float high = 0f;
                int kind = s.Dice.Whole(0, 10);
                if (kind < 4)
                {
                    // Three side by side, and a board over them: they are open above.
                    bool full = true;
                    while (full && high < tall - 0.15f)
                    {
                        for (int k = -1; k <= 1 && full; k++) full = s.Stand("PlasticCrate03", x + k * 0.273f + s.Jitter(0.005f), z + s.Jitter(0.012f), 90f + s.Jitter(1.5f), lift: high);
                        if (full) high = s.High - 0.003f;
                    }
                    if (high > 0f)
                    {
                        s.Mesh.Box(s.F.Moved(x + s.Jitter(0.02f), 0f, z).Turned(s.Jitter(2f)), 0f, high, 0f, 0.87f, 0.016f, 0.47f, s.Dice.Chance(0.5f) ? "plywood" : "wood_dark");
                        return high + 0.016f;
                    }
                }
                else if (kind < 6)
                {
                    while (high < tall - 0.15f && s.Stand("WoodenCrate01", x + s.Jitter(0.03f), z + s.Jitter(0.015f), s.Dice.Whole(0, 2) * 180f + s.Jitter(3f), lift: high, most: 450)) high = s.High - 0.004f;
                    if (high > 0f) return high;
                }
                // Cartons are a pile already, and beer comes in piles of three.
                string piece = kind < 8 ? "Foam_Box" : kind < 9 ? "St_Beer_Crates" : "K01_Cartons";
                float each = Size(piece).Max.y;
                do
                {
                    s.Old(piece, x + s.Jitter(0.03f), z + s.Jitter(0.015f), s.Dice.Whole(0, 2) * 180f + s.Jitter(kind < 8 ? 5f : 2f), high);
                    high += each;
                }
                while (kind < 9 && high < tall - 0.15f);
                if (kind != 8) return high;
                // Nothing stands on the necks of bottles.
                s.Mesh.Box(s.F.Moved(x + s.Jitter(0.02f), 0f, z).Turned(s.Jitter(2f)), 0f, high, 0f, 0.5f, 0.014f, 0.38f, "plywood");
                return high + 0.014f;
            }

            /// <summary>What does not fit on a stall any more: a pile of crates at its end, a sack beside it.</summary>
            internal static void Ends(Spot s)
            {
                float w = s.Width * 0.5f, side = Side(s), x = -side * (w - 0.45f), high = Pile(s, x, 0.27f, s.Dice.Range(0.7f, 1.4f));
                if (s.Dice.Chance(0.8f)) Goods(s, x + s.Jitter(0.1f), 0.27f, high);
                if (s.Dice.Chance(0.6f)) s.Old("Sack_Rice", side * (w - 0.3f), 0.27f, s.Jitter(20f), scale: 0.92f);
                else Goods(s, side * (w - 0.29f), 0.27f);
                s.Solid("Crates", -w + 0.06f, w - 0.06f, 0.02f, 0.5f, 0.86f);
            }

            /// <summary>The kitchen on wheels of somebody who sold noodles here every night.</summary>
            internal static void Cart(Spot s)
            {
                float w = s.Width * 0.5f, side = Side(s);
                // It says the same three words all night, until its battery is empty.
                if (s.Stand("FoodCart", side * 0.3f, 0.98f, s.Jitter(3f), most: 4000, solid: true)) s.Top("Megaphone01", side * 0.5f, s.Dice.Range(-60f, 60f), most: 480);
                s.Stand("SmallLpgTank", -side * (w - 0.42f), 0.45f, 90f * s.Dice.Whole(0, 4), most: 560);
                if (s.Stand("PlasticBasin", -side * (w - 0.38f), 1.05f, s.Jitter(180f), most: 400) && s.Dice.Chance(0.6f)) s.Heap(0.5f);
                string stool = s.Dice.Pick(StoolKinds);
                for (int i = 0; i < 3; i++) s.Old(stool, side * (0.1f + i * 0.52f) + s.Jitter(0.06f), 1.82f + s.Jitter(0.05f), s.Jitter(40f));
            }

            /// <summary>A cargo tricycle with a load that nobody took off.</summary>
            internal static void Tricycle(Spot s)
            {
                float side = Side(s);
                s.Old("Tricycle_Cargo", 0f, 0.8f, side > 0f ? 0f : 180f);
                s.Solid("Tricycle", -1.24f, 1.24f, 0.2f, 1.4f, 1.12f, false);
                if (s.Stand(s.Any("IndustrialPasticContainer|" + Basins), -side * 1.05f, 1.2f, s.Jitter(12f), most: 520)) s.Heap();
            }

            /// <summary>What was for sale this morning, under a parasol.</summary>
            internal static void Stall(Spot s)
            {
                float w = s.Width * 0.5f, side = Side(s), front = 0.98f;
                // Boxes with lids, chests of boards or crates of plastic in two steps, one kind to a seller.
                string kind = s.Any("PlasticContainer|WoodenCrate01|PlasticCrate03|PlasticCrate03");
                if (kind == "PlasticCrate03")
                    for (float x = -w + 0.37f; x < w - 0.3f; x += 0.485f)
                        for (int step = 0; step < 2; step++)
                        {
                            float high = 0f;
                            for (int i = 3 - step; i > 0 && s.Stand(kind, x + s.Jitter(0.006f), 0.2f + step * 0.285f, s.Jitter(1.5f), lift: high); i--) high = s.High - 0.003f;
                            if (high > 0f && s.Dice.Chance(step == 0 ? 0.7f : 0.95f)) s.Heap();
                        }
                else for (float x = -w + 0.52f; x < w - 0.4f; x += kind == "PlasticContainer" ? 0.94f : 0.86f)
                {
                    if (!s.Stand(kind, x, 0.34f, s.Dice.Whole(0, 2) * 180f + s.Jitter(2f), most: 600)) continue;
                    float high = s.High;
                    Goods(s, x + s.Jitter(0.12f), 0.32f, high);
                }
                for (float x = -w + 0.36f; x < w - 0.22f; x += s.Dice.Range(0.5f, 0.62f)) Goods(s, x, front + s.Jitter(0.05f));
                s.Solid("Stall", -w + 0.1f, w - 0.1f, 0.06f, 1.2f, 0.72f);
                if (!s.Roofed) Parasol(s, side * 0.55f, 0.95f);
                if (s.Dice.Chance(0.6f)) s.Paper.Patch(s.F.At(s.Jitter(0.7f), 0f, 1.35f), 1.5f, 1.1f, s.Wall.Yaw, Atlas(512 * s.Dice.Whole(0, 4), 1440, 512, 512), 0.0085f);
            }

            /// <summary>Cement, sand and bricks for a storey that will not be built.</summary>
            internal static void Building(Spot s)
            {
                float w = s.Width * 0.5f, side = Side(s);
                float high = 0f;
                for (int stack = 0; stack < 2; stack++)
                {
                    high = 0f;
                    for (int i = s.Dice.Whole(4, 7) - stack; i > 0; i--)
                    {
                        if (!s.Stand("CementBag", -side * (w - 0.36f - stack * 0.5f) + s.Jitter(0.02f), 0.44f + s.Jitter(0.02f), i % 2 * 180f + s.Jitter(4f), lift: high, most: 260)) break;
                        high = s.High - 0.012f;
                    }
                }
                float left = -side * (w - 0.1f), right = -side * (w - 1.12f);
                s.Solid("Cement", Mathf.Min(left, right), Mathf.Max(left, right), 0.06f, 0.82f, 0.8f);
                // Sand, as it slid from the barrow.
                foreach ((float x, float z, float r, float h) in new[] { (0.2f, 0.68f, 0.62f, 0.4f), (0.55f, 0.74f, 0.45f, 0.26f), (-0.12f, 0.8f, 0.4f, 0.2f) })
                    s.Mesh.Lathe(s.F.Moved(side * x, 0f, z).Turned(s.Dice.Range(0f, 360f), s.Jitter(4f), s.Jitter(4f)), 13, "sack", r, 0f, r * 0.72f, h * 0.42f, r * 0.42f, h * 0.76f, r * 0.12f, h);
                s.Stand("RustedSpade01", side * 0.32f, 0.6f, s.Dice.Range(-40f, 40f), lift: 0.16f, lean: -13f, most: 260);
                // Bricks, six rows of them.
                for (int j = 0; j < 7; j++)
                    for (int i = 0; i < 4 - (j == 6 ? 2 : 0); i++)
                        foreach (float z in new[] { 0.14f, 0.38f })
                            s.Mesh.Box(s.F, side * (w - 0.92f + i * 0.2f) + s.Jitter(0.006f), j * 0.084f, z + s.Jitter(0.008f), 0.19f, 0.08f, 0.22f, "meat");
                (left, right) = (side * (w - 1.04f), side * (w - 0.2f));
                s.Solid("Bricks", Mathf.Min(left, right), Mathf.Max(left, right), 0.02f, 0.5f, 0.58f);
                s.Stand("WoodenLadder", side * (w - 0.62f), 0.78f, s.Jitter(6f));
                s.Dirt.Patch(s.F.At(0f, 0f, 0.7f), 3f, 1.5f, s.Wall.Yaw, Atlas(1536, 1024, 512, 512), 0.0058f);
            }

            /// <summary>Half a workshop: a rack of spares, tyres in piles, the machine that filled them.</summary>
            internal static void Depot(Spot s)
            {
                float w = s.Width * 0.5f, side = Side(s);
                if (s.Stand(s.Any("SteelFrameShelves01|SteelFrameShelves02|MetalToolChest"), -side * (w - 0.6f), 0.32f, s.Jitter(1.5f), most: 1000, solid: true)) s.Load(0.6f, 520, false, Spares);
                // The big machine wants the wall for itself.
                bool filled = s.Dice.Chance(0.5f) && HqStock.Has("Hq_OldMilitaryCompressor");
                for (int stack = 0; stack < 3; stack++)
                {
                    bool before = stack == 2 || filled && stack == 1;
                    float x = side * (stack != 1 ? -0.42f : filled ? 0.29f : 0.21f) + s.Jitter(0.02f), z = before ? 1f : 0.36f, high = 0f, size = s.Dice.Range(0.9f, 1.02f);
                    for (int i = before ? s.Dice.Whole(1, 4) : s.Dice.Whole(4, 8); i > 0; i--)
                    {
                        if (!s.Stand("OldTyre", x + s.Jitter(0.03f), z + s.Jitter(0.03f), s.Dice.Range(0f, 360f), size, high, 90f, most: 360)) break;
                        high = s.Crest;
                    }
                    if (high > 0.3f) s.Solid("Tyres", x - 0.29f, x + 0.29f, z - 0.29f, z + 0.29f, high);
                }
                if (filled) s.Stand("OldMilitaryCompressor", side * (w - 0.88f), 0.38f, 90f + s.Jitter(3f), most: 2600, solid: true);
                else s.Stand("ToolCart", side * (w - 0.68f), 0.46f, s.Jitter(4f), most: 1300, solid: true);
                if (s.Dice.Chance(0.6f)) s.Stand("PortableGenerator", -side * (w - 0.75f), 1.02f, s.Jitter(14f), most: 1800, solid: true);
                s.Stand(s.Any("MetalJerrycan|MetalJerrycanGreen"), side * 0.84f, 1.12f, s.Jitter(40f), most: 700);
                if (!filled) s.Stand("RustedWheelRim01", -side * 0.05f, 1.2f, s.Jitter(180f), lean: 80f, most: 500);
                Oil(s, 0f, 0.95f, 2.4f);
            }

            /// <summary>The luggage of a coach that never left.</summary>
            internal static void Baggage(Spot s)
            {
                float w = s.Width * 0.5f, side = Side(s);
                bool seat = s.Stand("ModularStreetSeating", -side * 0.42f, 0.44f, s.Jitter(1f), most: 1100, solid: true);
                if (seat)
                    for (int i = 0; i < 2; i++) s.Stand("VintageSuitcase", -side * (0.1f + i * 0.74f), 0.42f, s.Jitter(8f), 0.95f, 0.44f, most: 560);
                s.Stand("HandTruck", side * (w - 0.4f), 0.5f, 180f + s.Jitter(8f), most: 1100, solid: true);
                // In piles, on edge, thrown down.
                for (int pile = 0; pile < 3; pile++)
                {
                    float x = side * (1.05f - pile * 0.82f), z = seat ? 1.02f : 0.55f + pile % 2 * 0.3f, high = 0f;
                    for (int i = s.Dice.Whole(1, 4); i > 0; i--)
                    {
                        bool chest = high == 0f && s.Dice.Chance(0.2f) && s.Stand("OldMilitaryCrate_1", x, z, s.Jitter(12f), most: 560);
                        if (!chest && !s.Stand("VintageSuitcase", x + s.Jitter(0.05f), z + s.Jitter(0.04f), s.Jitter(12f), lift: high, lean: 90f, most: 560)) break;
                        high = chest ? s.High : s.Crest;
                    }
                    if (high > 0f && high < 0.6f) s.Stand("VintageSuitcase", x + s.Jitter(0.1f), z, s.Jitter(20f), 0.95f, high, most: 560);
                }
                s.Solid("Luggage", -w + 0.55f, w - 0.55f, seat ? 0.7f : 0.2f, 1.28f, 0.62f);
                s.Stand("WickerBasket02", -side * (w - 0.3f), 0.95f, s.Jitter(90f), most: 700);
            }

            /// <summary>The machines of a house with twenty rooms, and what hangs over them.</summary>
            internal static void Laundry(Spot s)
            {
                float w = s.Width * 0.5f, side = Side(s);
                int machines = 0;
                for (int i = 0; i < 2; i++)
                    if (s.Stand("WashingMachine", -side * (w - 0.42f - i * 0.64f), 0.46f, s.Jitter(3f), most: 1000, solid: true)) machines++;
                if (machines > 0 && s.Dice.Chance(0.7f)) s.Top(s.Any("PlasticBasin|PlasticBasket_1"), 0f, s.Jitter(30f), 0.95f, 500);
                if (machines == 0) s.Stand(s.Any("DrawerCabinet|PaintedWoodenCabinet|Barrel02"), -side * (w - 0.7f), 0.36f, s.Jitter(3f), most: 1300, solid: true);
                s.Old("St_Drying_Rack", side * (w - 0.95f), 0.42f, s.Jitter(4f));
                string[] tubs = { "PlasticBasin", "PlasticBasket_1", "PlasticBasket_4", "PlasticBasin", "PlasticBottleGallon", "PlasticJerrycan" };
                for (float x = -w + 0.4f; x < w - 0.25f; x += s.Dice.Range(0.42f, 0.7f))
                    if (s.Dice.Chance(0.8f)) s.Stand(s.Dice.Pick(tubs), x, 1.13f + s.Jitter(0.04f), s.Jitter(20f), s.Dice.Range(0.9f, 1.05f), most: 420);
                s.Solid("Washing", side > 0f ? w - 1.75f : -w + 0.15f, side > 0f ? w - 0.15f : -w + 1.75f, 0.12f, 0.72f, 0.9f, false);
                s.Sheet.Drains.Add((s.F.At(-side * (w - 0.8f), 0f, 1f), s.Wall.Yaw));
            }

            /// <summary>Skewers over half a drum, beer on low tables.</summary>
            internal static void Grill(Spot s)
            {
                float w = s.Width * 0.5f, side = Side(s);
                if (!s.Stand("BarrelStove", -side * (w - 0.42f), 0.55f, s.Jitter(20f), solid: true)) s.Old("St_Grill", -side * (w - 0.6f), 0.5f);
                s.Stand("SmallLpgTank", -side * (w - 0.98f), 0.36f, 90f * s.Dice.Whole(0, 4), most: 560);
                string stool = s.Dice.Pick(StoolKinds);
                float x = side * 0.18f, z = 1.02f;
                s.Old("St_Table_Beer", x, z, s.Dice.Chance(0.5f) ? 0f : 90f);
                s.Solid("Table", x - 0.36f, x + 0.36f, z - 0.36f, z + 0.36f, 0.52f);
                foreach ((float dx, float dz) in new[] { (-0.62f, 0.05f), (0.62f, -0.08f), (0.05f, 0.6f), (0.1f, -0.58f) }) s.Old(stool, x + dx + s.Jitter(0.05f), z + dz + s.Jitter(0.04f), s.Jitter(45f));
                if (!s.Roofed) Parasol(s, x, z);
                // Crates of beer behind.
                float at = side * (w - 0.72f);
                s.Old("St_Beer_Crates_Wide", at, 0.24f, s.Jitter(1.5f));
                if (s.Dice.Chance(0.7f)) s.Old("St_Beer_Crates", at - 0.36f, 0.24f, 180f + s.Jitter(2f), 0.8f);
                if (s.Dice.Chance(0.7f)) s.Old("St_Beer_Crates", at + 0.3f, 0.6f, s.Jitter(3f));
                s.Solid("Beer", at - 0.66f, at + 0.66f, 0.06f, 0.6f, 0.95f);
                if (s.Dice.Chance(0.6f)) s.Old("St_Menu_Board", side * (w - 0.45f), 1.45f, s.Jitter(18f));
                if (s.Dice.Chance(0.6f)) s.Paper.Patch(s.F.At(x, 0f, z + 0.2f), 1.5f, 1.1f, s.Wall.Yaw, Atlas(512 * s.Dice.Whole(0, 4), 1440, 512, 512), 0.0085f);
            }

            /// <summary>The boxes of the power company on their plinth, and the pipes that run up from them.</summary>
            internal static void Power(Spot s)
            {
                const float plinth = 0.17f;
                float side = Side(s);
                s.Mesh.Box(s.F, 0f, 0f, 0.33f, 2.1f, plinth, 0.62f, "concrete");
                s.Shadow(0f, 0.33f, 2.1f, 0.62f);
                s.Stand("UtilityBox02", -side * 0.5f, 0.3f, lift: plinth);
                s.Stand("UtilityBox01", side * 0.42f, 0.3f, lift: plinth);
                s.Solid("Boxes", -1.04f, 1.04f, 0f, 0.62f, 1.3f, false);
                if (s.Wall.Modules.Count == 0 || !s.Wall.Free(s.Middle - 1f, s.Middle + 1f, 1.4f, 3.9f, 0.16f) || s.Wall.Opens(s.Middle - 1f, s.Middle + 1f)) return;
                float front = Mathf.Max(0f, s.Wall.Relief(s.Middle - 1f, s.Middle + 1f, 1.1f, 3.9f, out _)) + 0.035f;
                foreach (float x in new[] { -0.78f, -0.66f, 0.5f }) s.Mesh.Bar(s.Wall.At(s.Middle + s.Wall.Right * side * x, 1.1f, front), s.Wall.At(s.Middle + s.Wall.Right * side * x, 3.95f, front), 0.028f, 7, "metal_galvanised");
            }

            /// <summary>A road block that somebody pushed aside, and the lamps that lit it.</summary>
            internal static void Barricade(Spot s)
            {
                float side = Side(s);
                string kind = s.Any("ConcreteRoadBarrier02|ConcreteRoadBarrier");
                s.Stand(kind, -side * 0.86f, 0.98f, s.Jitter(5f), solid: true);
                s.Stand(kind, side * 0.8f, 0.48f, 180f + s.Jitter(7f), solid: true);
                s.Stand("FloodLights_1", -side * 0.8f, 0.36f, s.Jitter(14f), 0.9f, most: 1100);
                s.Stand(s.Any("WetFloorSign01|MetalJerrycanGreen"), side * 0.28f, 1.02f, s.Jitter(30f), most: 500);
            }

            internal static void Barrels(Spot s)
            {
                float w = s.Width * 0.5f, side = Side(s);
                for (int i = 0; i < 5; i++)
                {
                    float x = side * (-w + 0.38f + i % 3 * 0.62f + i / 3 * 0.3f), z = i < 3 ? 0.36f : 0.84f;
                    s.Stand(s.Dice.Chance(0.55f) ? "Barrel02" : "Barrel03", x + s.Jitter(0.02f), z + s.Jitter(0.02f), s.Dice.Range(0f, 360f));
                    if (i == 1 && s.Dice.Chance(0.7f)) s.Top(s.Any("IndustrialPasticContainer|PlasticJerrycan"), 0f, s.Jitter(40f), most: 700);
                }
                s.Solid("Drums", -w + 0.06f, w - 0.06f, 0.06f, 1.1f, 0.92f);
                s.Dirt.Patch(s.F.At(0f, 0f, 0.9f), 2f, 1.3f, s.Dice.Range(0f, 360f), Atlas(1536, 512, 256, 256), 0.006f);
            }

            /// <summary>Where the street puts what it does not want any more.</summary>
            internal static void Bins(Spot s)
            {
                float w = s.Width * 0.5f, side = Side(s);
                for (int i = 0; i < 2; i++) s.Stand("MetalTrashCan", side * (-w + 0.5f + i * 0.84f), 0.42f, s.Jitter(6f), most: 800, solid: true);
                foreach ((float x, float z, float lift) in new[] { (0.72f, 0.4f, 0f), (0.38f, 0.8f, 0f), (0.9f, 0.76f, 0f), (0.7f, 0.5f, 0.33f) }) s.Old("Trash_Bag", side * (x + s.Jitter(0.05f)), z, s.Dice.Range(0f, 360f), lift, s.Dice.Range(0.8f, 1f));
                for (int i = 0; i < 3; i++) s.Mesh.Box(s.F.Moved(side * (0.6f + s.Jitter(0.3f)), 0f, 0.12f + i * 0.02f).Turned(0f, -6f - i, s.Jitter(6f)), 0f, 0f, 0f, s.Dice.Range(0.6f, 0.9f), s.Dice.Range(0.6f, 1f), 0.01f, "cardboard");
                s.Paper.Patch(s.F.At(side * 0.3f, 0f, 1f), 1.5f, 1.1f, s.Wall.Yaw, Atlas(512 * s.Dice.Whole(0, 4), 1440, 512, 512), 0.008f);
                s.Stand("StreetRat", -side * 0.1f, 0.95f, s.Dice.Range(0f, 360f), 1.15f, most: 900);
            }
        }
    }
}
