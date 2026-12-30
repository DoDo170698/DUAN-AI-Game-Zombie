using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GameZombie.Editor
{
    /// <summary>
    /// The library along the walls: scanned plants, furniture, tools and goods in small scenes, another choice of them in each area. The rules are those of the other
    /// decks: no collider, not more than 0.45 m from the wall below 2.6 m. Some stretches stay empty, so that the eye can rest.
    /// </summary>
    internal static partial class LevelDressWalls
    {
        /// <summary>What an area lives on.</summary>
        private enum Trade { Home, Market, Coach, Yard, Eat, Park, Joint }

        private sealed class HqScene
        {
            public readonly string Name, Needs;
            public readonly float Width;
            public readonly int Weight;
            public readonly Action<Spot> Do;
            /// <summary>Needs the wall up to 2.2 m; or only the upper half of it; or a wall without doors.</summary>
            public readonly bool Tall, Upper, Plain;
            /// <summary>Not zero: a cluster that comes out so far from the wall.</summary>
            public readonly float Deep;
            /// <summary>Something else that has to be true of a place, or nothing.</summary>
            public Func<DressSite, DressWall, float, bool> May;

            /// <param name="needs">Families without Hq_: those between commas must all be there, of those between bars one is enough.</param>
            public HqScene(string name, float width, int weight, string needs, Action<Spot> run, bool tall = false, bool upper = false, bool plain = false, float deep = 0f) => (Name, Width, Weight, Needs, Do, Tall, Upper, Plain, Deep) = (name, width, weight, needs, run, tall, upper, plain, deep);
        }

        private sealed partial class Spot
        {
            public HqPurse Purse;
            public Trade Trade;
            /// <summary>The plants of this area. A street where everybody has the same few looks more like a street, and is cheaper to draw.</summary>
            public string[] Tall, Small;
            public int Look;
            /// <summary>The thing that was set last, for those that stand on it.</summary>
            public HqThing Under;
            public DressPiece On;
            /// <summary>The height of its top.</summary>
            public float High => On.Position.y + Under.Max.y * On.Scale.y;
            private string[] _wares;

            /// <summary>One of these families that is there: names between bars. Empty if none is.</summary>
            public string Any(string names)
            {
                string[] there = names.Split('|').Where(name => HqStock.Has(HqStock.Prefix + name)).ToArray();
                return there.Length == 0 ? "" : Dice.Pick(there);
            }

            public float Jitter(float degrees) => Dice.Range(-degrees, degrees);

            /// <summary>Any of four ways round, and a little off. For what is round itself: turned any further, the box around it would not fit at the wall.</summary>
            public float Quarter(float degrees = 5f) => 90f * Dice.Whole(0, 4) + Jitter(degrees);

            /// <summary>
            /// A thing of the library with its back at the wall. Of a family with several kinds it takes any that fits. What is too deep is pressed a little, but not below
            /// tight. Returns its width, or 0 if nothing was there, nothing fitted or it cost too much.
            /// </summary>
            /// <param name="edge">x is the left side of the thing and not its middle.</param>
            /// <param name="broad">Its longer side goes along the wall.</param>
            public float Set(string family, float x, float yaw = 0f, float scale = 1f, float front = 0.005f, float lift = 0f, float lean = 0f, float tight = 0.85f, int most = 2500, float tall = 9f, float wide = 9f, bool edge = false, bool broad = false, float roll = 0f)
            {
                if (string.IsNullOrEmpty(family)) return 0f;
                HqThing[] kinds = HqStock.Kinds(HqStock.Prefix + family);
                if (kinds.Length == 0) return 0f;
                for (int go = 0, first = Dice.Whole(0, kinds.Length); go < kinds.Length; go++)
                {
                    HqThing thing = kinds[(first + go) % kinds.Length];
                    float turn = yaw + (broad && thing.Size.z > thing.Size.x * 1.12f ? 90f : 0f), quarter = turn / 90f;
                    var piece = new DressPiece { Part = Part, Piece = thing.Name, Yaw = turn, Lean = lean, Roll = roll, Scale = Vector3.one * scale, Skip = thing.Skip(most) };
                    (Vector3 min, Vector3 max) = piece.Corners(thing.Min, thing.Max);
                    if (max.y - min.y > tall || max.x - min.x > wide) continue;
                    float press = (Room - front) / (max.z - min.z);
                    if (press < tight) continue;
                    if (press < 1f)
                    {
                        // Only the side that looks at the wall, if there is one.
                        bool square = lean == 0f && roll == 0f && Mathf.Abs(quarter - Mathf.Round(quarter)) < 0.001f;
                        piece.Scale = !square ? piece.Scale * press : Mathf.RoundToInt(quarter) % 2 == 0 ? new Vector3(scale, scale, scale * press) : new Vector3(scale * press, scale, scale);
                        (min, max) = piece.Corners(thing.Min, thing.Max);
                    }
                    if (!Purse.Take(thing.Triangles[piece.Skip])) return 0f;
                    float width = max.x - min.x, middle = edge ? x + width * 0.5f : x;
                    piece.Position = F.At(middle - (min.x + max.x) * 0.5f, lift - min.y, front - min.z);
                    piece.Yaw += Wall.Yaw;
                    Sheet.Pieces.Add(piece);
                    (Under, On) = (thing, piece);
                    if (lift < 0.02f) Shadow(middle, front + (max.z - min.z) * 0.5f, width, max.z - min.z);
                    return width;
                }
                return 0f;
            }

            /// <summary>Things in a row from the left to the right; at moves on.</summary>
            public bool Next(ref float at, string family, float yaw = 0f, float scale = 1f, float gap = 0.03f, float front = 0.005f, float lean = 0f, float tight = 0.85f, int most = 2500, float tall = 9f, bool broad = false)
            {
                float width = Set(family, at, yaw, scale, front, 0f, lean, tight, most, tall, Width * 0.5f - at + 0.06f, true, broad);
                if (width <= 0f) return false;
                at += width + gap;
                return true;
            }

            /// <summary>Fills the boards of the last thing: a shelf, a table, the top of a cupboard.</summary>
            /// <param name="full">How many of the places are taken.</param>
            /// <param name="top">Only the highest board.</param>
            public void Load(float full, int most, bool top, params string[] families)
            {
                HqThing under = Under;
                DressPiece on = On;
                if (under == null) return;
                IReadOnlyList<HqStock.Board> boards = HqStock.Boards(under.Name);
                string[] there = families.Where(name => HqStock.Has(HqStock.Prefix + name)).ToArray();
                if (there.Length == 0) return;
                for (int b = top ? Mathf.Max(0, boards.Count - 1) : 0; b < boards.Count; b++)
                {
                    HqStock.Board board = boards[b];
                    // Along the longer side of the board, whichever way it is.
                    bool alongX = board.X1 - board.X0 >= board.Z1 - board.Z0;
                    Vector3 side = alongX ? new Vector3(on.Scale.x, 0f, 0f) : new Vector3(0f, 0f, on.Scale.z);
                    float length = alongX ? (board.X1 - board.X0) * on.Scale.x : (board.Z1 - board.Z0) * on.Scale.z, depth = alongX ? (board.Z1 - board.Z0) * on.Scale.z : (board.X1 - board.X0) * on.Scale.x;
                    float free = board.Free > 0f ? board.Free * on.Scale.y - 0.03f : 0.62f;
                    var middle = new Vector3((board.X0 + board.X1) * 0.5f, board.Height, (board.Z0 + board.Z1) * 0.5f);
                    for (float at = -length * 0.5f + 0.05f + Dice.Range(0f, 0.08f); at < length * 0.5f - 0.1f;)
                    {
                        HqThing thing = Dice.Pick(HqStock.Kinds(HqStock.Prefix + Dice.Pick(there)));
                        float yaw = Dice.Range(-14f, 14f) + (thing.Size.z > thing.Size.x * 1.3f && thing.Size.z > depth ? 90f : 0f);
                        var piece = new DressPiece { Part = Part, Piece = thing.Name, Yaw = yaw, Scale = Vector3.one, Skip = thing.Skip(most) };
                        (Vector3 min, Vector3 max) = piece.Corners(thing.Min, thing.Max);
                        float width = max.x - min.x;
                        if (max.y - min.y > free || max.z - min.z > depth + 0.05f || at + width > length * 0.5f + 0.02f || !Dice.Chance(full))
                        {
                            at += 0.09f;
                            continue;
                        }
                        if (!Purse.Take(thing.Triangles[piece.Skip])) return;
                        Vector3 spot = on.Position + on.Turn(Vector3.Scale(middle, on.Scale) + side.normalized * (at + width * 0.5f));
                        piece.Yaw = on.Yaw + yaw + (alongX ? 0f : -90f);
                        (min, max) = piece.Corners(thing.Min, thing.Max);
                        piece.Position = spot - new Vector3((min.x + max.x) * 0.5f, min.y, (min.z + max.z) * 0.5f);
                        Sheet.Pieces.Add(piece);
                        at += width + Dice.Range(0.015f, 0.12f);
                    }
                }
            }

            /// <summary>One thing on the highest board of the last one, or on its top if it has none.</summary>
            public bool Top(string family, float aside = 0f, float yaw = 0f, float scale = 1f, int most = 1500)
            {
                if (string.IsNullOrEmpty(family) || Under == null) return false;
                HqThing[] kinds = HqStock.Kinds(HqStock.Prefix + family);
                if (kinds.Length == 0) return false;
                HqThing thing = Dice.Pick(kinds), under = Under;
                IReadOnlyList<HqStock.Board> boards = HqStock.Boards(under.Name);
                float high = boards.Count > 0 && boards[boards.Count - 1].Height > under.Max.y - under.Size.y * 0.3f ? boards[boards.Count - 1].Height : under.Max.y;
                var piece = new DressPiece { Part = Part, Piece = thing.Name, Yaw = On.Yaw + yaw, Scale = Vector3.one * scale, Skip = thing.Skip(most) };
                if (!Purse.Take(thing.Triangles[piece.Skip])) return false;
                (Vector3 min, Vector3 max) = piece.Corners(thing.Min, thing.Max);
                var middle = new Vector3((under.Min.x + under.Max.x) * 0.5f + aside, high, (under.Min.z + under.Max.z) * 0.5f);
                piece.Position = On.Position + On.Turn(Vector3.Scale(middle, On.Scale)) - new Vector3((min.x + max.x) * 0.5f, min.y, (min.z + max.z) * 0.5f);
                Sheet.Pieces.Add(piece);
                return true;
            }

            /// <summary>A plant, in the pot that it has or in one of clay. Its leaves are pressed to the wall, but not into the way. Returns its width.</summary>
            /// <param name="room">So much space along the wall is there for it.</param>
            public float Grow(string family, float x, float tall, bool edge = false, int most = 3000, float room = 9f, float lift = 0f)
            {
                HqThing[] kinds = HqStock.Kinds(HqStock.Prefix + family).Where(k => k.Size.y > 0.12f).ToArray();
                if (kinds.Length == 0) return 0f;
                HqThing plant = kinds[(Look + Dice.Whole(0, 2)) % kinds.Length];
                float turn = 90f * Dice.Whole(0, 4), wide = Mathf.Max(plant.Size.x, plant.Size.z);
                string name = plant.Name.Substring(HqStock.Prefix.Length);
                if (!HqSwap.Bare(plant.Name))
                {
                    float size = Mathf.Min(Mathf.Min(1.2f, tall / plant.Size.y), Mathf.Min(Room / 0.7f, room) / wide);
                    return size < 0.5f ? 0f : Set(name, x, turn, size * Dice.Range(0.94f, 1f), 0.005f, lift, tight: 0.66f, most: most, edge: edge);
                }
                HqThing[] pots = HqStock.Kinds("Hq_PlanterPotClay");
                if (pots.Length == 0) return 0f;
                HqThing pot = Dice.Pick(pots);
                float grown = Mathf.Min(Mathf.Min(1.15f, (tall - 0.2f) / plant.Size.y), Mathf.Min(Room / 0.7f, room) / wide);
                if (grown < 0.4f) return 0f;
                float round = Mathf.Clamp(wide * grown * 0.52f, pot.Size.x * 0.8f, Mathf.Min(0.4f, pot.Size.x * 1.6f)) / pot.Size.x, reach = wide * grown;
                if (!Purse.Take(pot.Triangles[pot.Skip(700)] + plant.Triangles[plant.Skip(most)])) return 0f;
                // The stem stands in the middle of the pot, however its leaves hang. A few of them may touch the wall.
                float full = Mathf.Max(pot.Size.x * round, reach * 0.8f), middle = edge ? x + full * 0.5f : x, rim = pot.Size.z * round * 0.5f;
                Vector3 stem = HqStock.Stem(plant.Name);
                var piece = new DressPiece { Part = Part, Piece = plant.Name, Yaw = turn, Scale = Vector3.one * grown, Skip = plant.Skip(most) };
                (Vector3 min, Vector3 max) = piece.Corners(plant.Min - stem, plant.Max - stem);
                float press = Mathf.Min(1f, (Room + 0.04f) / (max.z - min.z)), z = Mathf.Clamp(-min.z * press - 0.04f, rim + 0.005f, Mathf.Max(rim + 0.005f, Room - rim));
                press = Mathf.Min(press, (Room - z) / max.z);
                // Pressed only towards the wall, whichever way the plant is turned.
                piece.Scale = Mathf.RoundToInt(turn / 90f) % 2 == 0 ? new Vector3(grown, grown, grown * press) : new Vector3(grown * press, grown, grown);
                DressPiece vessel = HqSwap.Rooted(pot, F.At(middle, lift, z), Wall.Yaw, Vector3.one * round, 700);
                Sheet.Pieces.Add(vessel);
                piece.Yaw += Wall.Yaw;
                piece.Position = F.At(middle, lift + HqSwap.Soil(pot) * round, z) - piece.Turn(Vector3.Scale(stem, piece.Scale));
                Sheet.Pieces.Add(piece);
                (Under, On) = (pot, vessel);
                if (lift < 0.02f) Shadow(middle, z, rim * 2f, rim * 2f);
                return full;
            }

            /// <summary>Fruit in the last box, basket or basin, heaped up over its rim. What has a lid stays shut. A seller has three kinds of it and not fourteen.</summary>
            public void Heap(float full = 0f)
            {
                if (_wares == null)
                {
                    string[] fruit = Fruit;
                    _wares = fruit.Length == 0 ? fruit : new[] { Dice.Pick(fruit), Dice.Pick(fruit), Dice.Pick(fruit) };
                }
                if (_wares.Length > 0 && Under != null && Open(Under.Name) && Purse.Has(2500)) Purse.Take(LevelDressWalls.Heap(Sheet, On, Dice.Pick(_wares), Dice, full));
            }
        }

        /// <summary>What is open above, so that something may be heaped up in it.</summary>
        private static readonly string[] Vessels = { "Hq_PlasticBasin", "Hq_PlasticBasket", "Hq_WickerBasket01", "Hq_PlasticCrate03", "Hq_PlanterBox01", "Hq_IndustrialPasticContainer" };
        private static bool Open(string name) => Vessels.Any(v => name == v || name.StartsWith(v + "_", StringComparison.Ordinal));

        /// <summary>What a market here sells by the kilo, and the colour of plain stuff that comes next to it.</summary>
        private static readonly Dictionary<string, string> Juice = new Dictionary<string, string>
        {
            ["Hq_Fruit_Mango"] = "mango", ["Hq_Fruit_MandarinOrange"] = "orange_fruit", ["Hq_Fruit_Pomegranate"] = "tomato", ["Hq_Fruit_Apple"] = "tomato", ["Hq_Fruit_RedPear"] = "tomato", ["Hq_Fruit_Watermelon"] = "leaf_green", ["Hq_Fruit_Pumpkin"] = "pumpkin",
            ["Hq_Fruit_Peach"] = "orange_fruit", ["Hq_Fruit_DecorativeGourd"] = "mango", ["Hq_FoodLime01"] = "leaf_light", ["Hq_FoodPomegranate01"] = "tomato", ["Hq_FoodLychee01"] = "tomato", ["Hq_SweetPotato"] = "meat", ["Hq_YellowOnion"] = "wood_light"
        };
        /// <summary>Those that are there, as far as their coarsest shape is cheap enough for a heap.</summary>
        internal static string[] Fruit => Juice.Keys.Where(name => HqStock.Has(name) && HqStock.Kinds(name)[0].Triangles.Last() <= 160).ToArray();

        /// <summary>The page of what has holes in it, where nobody may look into an empty box.</summary>
        private const string Pierced = "HqCut";

        /// <summary>One kind of fruit in a box, basket or basin that stands upright in the scene, heaped up over its rim. Returns what it costs.</summary>
        /// <param name="full">How high it lies, as a part of the height of the box, or 0 for what looks best.</param>
        internal static int Heap(DressSheet sheet, DressPiece vessel, string kind, DressDice dice, float full = 0f)
        {
            HqThing thing = HqStock.Get(vessel.Piece);
            Vector3 size = Vector3.Scale(thing.Size, vessel.Scale), middle = Vector3.Scale((thing.Min + thing.Max) * 0.5f, vessel.Scale);
            DressFrame f = new DressFrame(vessel.Position, vessel.Yaw).Moved(middle.x, thing.Min.y * vessel.Scale.y, middle.z);
            // A deep box is full to the rim, and dark under its fruit: nobody shall look at its bottom.
            bool pierced = HqStock.Shape(vessel.Piece, vessel.Skip).Parts[0].Look == Pierced, deep = pierced || thing.Size.y > 0.35f;
            float rim = deep ? 0.05f : 0.035f, x = size.x * 0.5f - rim, z = size.z * 0.5f - rim, high = size.y * (full > 0f ? full : deep ? 0.86f : 0.72f), under = high - 0.03f;
            // The fruit is only drawn nearby. From further away what lies under it stands in for it.
            DressMesh stuff = sheet.Mesh(DressPart.Hq, Stuff, f.Origin, DressReach.Middle);
            if (pierced)
            {
                // Through its holes one sees more of the same fruit.
                float floor = 0.01f, x0 = size.x * 0.4f, z0 = size.z * 0.4f;
                foreach (HqStock.Board board in HqStock.Boards(vessel.Piece))
                    if ((board.Height - thing.Min.y) * vessel.Scale.y < under - 0.05f)
                        (floor, x0, z0) = ((board.Height - thing.Min.y) * vessel.Scale.y + 0.006f, (board.X1 - board.X0) * 0.5f * vessel.Scale.x - 0.012f, (board.Z1 - board.Z0) * 0.5f * vessel.Scale.z - 0.012f);
                float share = Mathf.Clamp01((under - floor) / Mathf.Max(0.01f, size.y - floor));
                stuff.Tub(f, floor, x0, z0, under, Mathf.Lerp(x0, size.x * 0.5f - 0.02f, share), Mathf.Lerp(z0, size.z * 0.5f - 0.02f, share), Juice[kind], Juice[kind]);
            }
            else stuff.Quad(f.At(-x, under, -z), f.At(-x, under, z), f.At(x, under, z), f.At(x, under, -z), stuff.Cell(Juice[kind], x * 2f, z * 2f));
            sheet.Carriers.Add(vessel.Piece);
            return Mound(sheet, f, kind, x, z, high, 0.07f, dice);
        }

        /// <summary>Fruit or roots in a heap, melted into the mesh of their cell. Returns what they cost.</summary>
        internal static int Mound(DressSheet sheet, DressFrame f, string family, float halfX, float halfZ, float low, float rise, DressDice dice, int most = 80)
        {
            HqThing[] kinds = HqStock.Kinds(family);
            if (kinds.Length == 0) return 0;
            HqThing thing = dice.Pick(kinds);
            int level = thing.Skip(most), cost = 0;
            HqShape shape = HqStock.Shape(thing.Name, level);
            // A few large ones read better than many small ones, and cost less.
            float across = (thing.Size.x + thing.Size.z) * 0.5f, scale = Mathf.Clamp(0.12f / across, 0.72f, 1.6f), step = Mathf.Max(0.1f, across * scale * 0.98f);
            for (int row = 0; row * step * 0.87f < halfZ * 2f - step * 0.4f; row++)
            for (float x = -halfX + step * (0.5f + row % 2 * 0.5f); x < halfX - step * 0.35f; x += step)
            {
                float z = -halfZ + step * 0.5f + row * step * 0.87f, away = Mathf.Max(Mathf.Abs(x) / halfX, Mathf.Abs(z) / halfZ);
                DressFrame at = f.Moved(x + dice.Range(-0.12f, 0.12f) * step, low + rise * (1f - away * away) + dice.Range(0f, 0.012f), z + dice.Range(-0.12f, 0.12f) * step).Turned(dice.Range(0f, 360f), dice.Range(-50f, 50f), dice.Range(-50f, 50f));
                foreach ((string look, int[] corners) in shape.Parts) sheet.Mesh(DressPart.Hq, look, f.Origin).Add(shape, corners, at.Moved(-(thing.Min.x + thing.Max.x) * 0.5f * scale, -(thing.Min.y + thing.Max.y) * 0.5f * scale, -(thing.Min.z + thing.Max.z) * 0.5f * scale), Vector3.one * scale);
                cost += thing.Triangles[level];
            }
            return cost;
        }

        /// <summary>The two safe rooms are the same grocery. The other shops are the rooms of the karaoke house, which has things of its own.</summary>
        internal static bool Grocery(Zone zone) => zone?.Kind == ZoneKind.Shop && zone.Name.Length == 2 && zone.Name[0] == 'K' && char.IsDigit(zone.Name[1]);
        internal static bool Singing(Zone zone) => zone?.Kind == ZoneKind.Shop && !Grocery(zone);

        private static Trade TradeOf(DressSite site, Zone zone)
        {
            if (zone.Kind == ZoneKind.Alcove)
            {
                // A blind alley belongs to the street that it opens to.
                Zone near = site.Zones.Where(z => z.Kind != ZoneKind.Alcove && z.Kind != ZoneKind.Shop).OrderBy(z => Mathf.Max(0f, Mathf.Max(z.X0 - zone.X1, zone.X0 - z.X1)) + Mathf.Max(0f, Mathf.Max(z.Z0 - zone.Z1, zone.Z0 - z.Z1))).First();
                return TradeOf(site, near);
            }
            switch (zone.Name[0])
            {
                case 'A': case 'B': case 'W': case 'N': return Trade.Home;
                case 'E': return zone.Name == "E" ? Trade.Market : Trade.Home;
                case 'C': case 'D': return Trade.Market;
                case 'F': case 'R': return Trade.Coach;
                case 'T': case 'Q': return Trade.Yard;
                case 'V': return Trade.Eat;
                // Two streets of another piece have the same letter: those before and behind the karaoke house.
                case 'G': return site.Zones.Any(Singing) ? Trade.Eat : Trade.Park;
                default: return Trade.Joint;
            }
        }

        /// <summary>How much of the purse an area may have for each metre of its walls, and how close its scenes stand.</summary>
        private static float Thick(Zone zone, Trade trade)
        {
            if (zone.Kind == ZoneKind.Alcove) return 0.35f;
            if (zone.Kind == ZoneKind.Room || zone.Kind == ZoneKind.Hall) return 1.1f;
            return trade == Trade.Home || trade == Trade.Yard ? 1.15f : trade == Trade.Joint ? 0.8f : 1f;
        }

        /// <summary>The scenes of the library, area by area. Each has its share of the purse; what one does not spend goes on to the next.</summary>
        internal static void Library(DressSite site, string stage, DressSheet sheet)
        {
            if (HqStock.Empty) return;
            site.Green = HqStock.Meets(Planted);
            // What grows at the end wants its part as well.
            int kept = Mathf.RoundToInt(site.Purse.Whole * Wild);
            List<Zone> zones = site.Zones.Where(z => z.Kind != ZoneKind.Shop).ToList();
            float Share(Zone zone) => site.Walls.Where(w => w.Zone.Name == zone.Name).Sum(w => w.Length) * Thick(zone, TradeOf(site, zone));
            float left = zones.Sum(Share);
            if (site.Zones.Any(Grocery))
            {
                site.Purse.Floor = site.Purse.Left - 26000;
                Shops(site, sheet);
            }
            foreach (Zone zone in zones)
            {
                float part = Share(zone);
                site.Purse.Floor = site.Purse.Left - Mathf.RoundToInt(Mathf.Max(0, site.Purse.Left - kept) * part / Mathf.Max(1f, left));
                left -= part;
                Trade trade = TradeOf(site, zone);
                var dice = new DressDice($"{stage} library {zone.Name}");
                (string[] tall, string[] small, int look) = GardenOf(stage, trade);
                bool inside = !Outside(zone);
                var recent = new Queue<string>();
                List<DressWall> walls = site.Walls.Where(w => w.Zone.Name == zone.Name).ToList();
                float length = walls.Sum(w => w.Length);
                int last = site.Purse.Floor;
                foreach (DressWall wall in walls)
                {
                    // Every wall has its share, or the first ones would have it all.
                    site.Purse.Floor = site.Purse.Left - Mathf.RoundToInt((site.Purse.Left - last) * wall.Length / length);
                    length -= wall.Length;
                    bool tiles = inside && wall.Modules.Any(m => m.Piece == "Wall_Tile_4m");
                    // Ivy first: it needs a whole wall.
                    if (!inside) Climb(site, wall, sheet, dice, zone.Kind == ZoneKind.Alcove || trade == Trade.Home || trade == Trade.Yard ? 0.75f : 0.4f);
                    // A street has all the bikes that it needs by now.
                    HqScene[] deck = (inside ? tiles ? HqKitchen : zone.Kind == ZoneKind.Hall ? HqHall : HqLiving : HqDecks[trade]).Where(s => HqStock.Meets(s.Needs) && (zone.Kind == ZoneKind.Alcove || s != Ride && s != Rides)).ToArray();
                    if (deck.Length > 0) Settle(site, wall, sheet, dice, recent, deck, trade, tall, small, look, inside ? 0.8f : zone.Kind == ZoneKind.Alcove ? 0.5f : 1f, inside);
                    if (!inside) Hang(site, wall, sheet, dice, trade);
                    else if (zone.Kind == ZoneKind.Room && !tiles) Frames(site, wall, sheet, dice);
                }
                site.Purse.Floor = last;
                if (trade == Trade.Eat && !inside) Lanterns(site, zone, sheet, dice);
                if (zone.Kind == ZoneKind.Room) Fans(site, zone, sheet, dice);
            }
            // The bikes that come later may take the rest, but not what the green needs.
            site.Purse.Floor = kept;
        }

        /// <summary>The plants belong to the stage: three tall kinds and three small ones for each trade.</summary>
        private static (string[] Tall, string[] Small, int Look) GardenOf(string stage, Trade trade)
        {
            var garden = new DressDice($"{stage} garden {trade}");
            return (Some(garden, 3, "PottedPlant02", "PottedPlant01", "SnakePlant", "PachiraAquatica01"), Some(garden, 3, "CalatheaOrbifolia01", "AnthuriumBotany01", "Fern02", "PottedPlant04", "SnakePlant", "HousePlant", "PeriwinklePlant"), garden.Whole(0, 60));
        }

        private static string[] Some(DressDice dice, int count, params string[] names)
        {
            var there = names.Where(name => HqStock.Has(HqStock.Prefix + name)).ToList();
            var some = new List<string>();
            while (some.Count < count && there.Count > 0)
            {
                int i = dice.Whole(0, there.Count);
                some.Add(there[i]);
                there.RemoveAt(i);
            }
            return some.ToArray();
        }

        /// <summary>One wall: scenes with gaps between them for what the other decks bring, and here and there a stretch with nothing at all.</summary>
        private static void Settle(DressSite site, DressWall wall, DressSheet sheet, DressDice dice, Queue<string> recent, HqScene[] scenes, Trade trade, string[] tall, string[] small, int look, float share, bool inside)
        {
            const float margin = 0.42f, high_ = 4.5f;
            DressStood[] stood = site.Stood.Where(o => o.Wall == wall && !o.Done).ToArray();
            // Where the last thing as high as a man stood. A street of low things alone looks as if nobody lived there.
            float peak = wall.From - dice.Range(0f, high_);
            for (float at = wall.From + margin + dice.Range(0f, inside ? 0.5f : 1.2f); at < wall.To - margin - 0.5f;)
            {
                // What stood here before stays, or is offered to the library.
                DressStood old = stood.FirstOrDefault(o => !o.Offered && o.Over(at, at + 0.6f));
                if (old != null)
                {
                    old.Offered = true;
                    if (dice.Chance(Stays(old.Name)) && Back(site, sheet, old))
                    {
                        at = old.To + dice.Range(0.08f, 0.5f);
                        continue;
                    }
                }
                float length = dice.Range(1.6f, 3.4f);
                if (!inside && dice.Chance(0.08f) && wall.Free(at, at + length, 0f, 0.9f, 0.6f) && !stood.Any(o => o.Over(at, at + length)))
                {
                    // Nothing stands here, as before. Papers may hang above.
                    wall.Blocks.Add(new DressWall.Block { Piece = "Calm", Kind = "Calm", From = at, To = at + length, Low = 0f, High = 0.9f, Near = 0f, Far = Farthest });
                    at += length;
                    continue;
                }
                var deck = scenes.Where(s => !recent.Contains(s.Name) && at + s.Width < wall.To - margin).ToList();
                if (!inside && at - peak > high_ && deck.Any(s => s.Tall)) deck.RemoveAll(s => !s.Tall);
                bool done = false;
                for (int go = 0; go < 6 && deck.Count > 0 && !done; go++)
                {
                    int roll = dice.Whole(0, deck.Sum(s => s.Weight)), pick = 0;
                    while ((roll -= deck[pick].Weight) >= 0) pick++;
                    HqScene scene = deck[pick];
                    deck.RemoveAt(pick);
                    float middle = at + scene.Width * 0.5f, low = scene.Upper ? 1.35f : 0f, high = scene.Tall || scene.Upper ? 2.2f : 1.35f;
                    float back = Mathf.Max(0f, wall.Relief(at, at + scene.Width, low, low + 1.1f, out _)) + 0.012f;
                    if (back > 0.11f || !wall.Free(at, at + scene.Width, Mathf.Max(low, Sole), high, 0.6f) || site.Kept(wall.At(middle, 0f, 0.3f), scene.Width * 0.5f)) continue;
                    if (!dice.Chance(share)) break;
                    Vector3 foot = wall.At(middle, 0f, 0f);
                    int paid = site.Purse.Left;
                    var own = new DressSheet { Dark = sheet.Dark };
                    scene.Do(new Spot
                    {
                        Wall = wall, Sheet = own, Dice = dice, Middle = middle, Width = scene.Width, Back = back, F = wall.Frame(middle, 0f, back), Part = DressPart.Hq, Purse = site.Purse, Trade = trade, Tall = tall, Small = small, Look = look,
                        Mesh = own.Mesh(DressPart.Hq, Stuff, foot), Paper = own.Mesh(DressPart.Hq, Paper, foot, DressReach.Middle), Dirt = own.Mesh(DressPart.Hq, Dirt, foot, DressReach.Middle)
                    });
                    // The purse is empty, or nothing of it fitted, or what stood here showed more: the place stays free for others.
                    DressStood[] gone = stood.Where(o => o.Over(at + 0.1f, at + scene.Width - 0.1f, low, high)).ToArray();
                    if (own.Pieces.Count == 0 || gone.Length > 0 && Weigh(own, wall, at, at + scene.Width) < AsLarge * gone.Sum(o => o.Mass))
                    {
                        site.Purse.Left = paid;
                        continue;
                    }
                    sheet.Add(own);
                    foreach (DressStood o in gone) o.Done = true;
                    wall.Blocks.Add(new DressWall.Block { Piece = "Dress " + scene.Name, Kind = "Dress", From = at, To = at + scene.Width, Low = low, High = high, Near = 0f, Far = Farthest });
                    recent.Enqueue(scene.Name);
                    while (recent.Count > (inside ? 4 : 3)) recent.Dequeue();
                    if (scene.Tall) peak = at + scene.Width;
                    // Close together, or far apart: never at even steps.
                    at += scene.Width + (inside ? dice.Range(0.05f, 0.7f) : dice.Chance(0.62f) ? dice.Range(0.08f, 0.6f) : dice.Range(1.6f, 4f));
                    done = true;
                }
                if (!done) at += dice.Range(0.25f, 0.6f);
            }
            // Before anything is nailed over it.
            foreach (DressStood old in stood.Where(o => !o.Done)) Back(site, sheet, old);
        }

        /// <summary>A thing of the library on the wall, its back at the plaster. False if there is no room for it.</summary>
        private static bool Nail(DressSite site, DressWall wall, DressSheet sheet, DressDice dice, string family, float at, float y, float scale = 1f, int most = 1500, float glow = 0f, float turned = 0f)
        {
            HqThing[] kinds = HqStock.Kinds(HqStock.Prefix + family);
            if (kinds.Length == 0) return false;
            HqThing thing = dice.Pick(kinds);
            Vector3 size = thing.Size * scale;
            float a = at - size.x * 0.5f, b = at + size.x * 0.5f;
            if (a < wall.From + 0.08f || b > wall.To - 0.08f || wall.Gate(at) || !wall.Free(a - 0.05f, b + 0.05f, y - 0.05f, y + size.y + 0.05f, size.z + 0.12f)) return false;
            float front = wall.Relief(a, b, y, Mathf.Min(3.95f, y + size.y), out bool flat);
            if (!flat && y < 3.9f || front < 0f || front > 0.16f || y < 2.6f && front + size.z > Farthest || !site.Purse.Take(thing.Triangles[thing.Skip(most)])) return false;
            var piece = new DressPiece { Part = DressPart.Hq, Piece = thing.Name, Yaw = wall.Yaw + turned, Scale = Vector3.one * scale, Skip = thing.Skip(most), Glow = glow };
            piece.Position = Onto(wall, piece, thing, at, y, front + 0.002f);
            sheet.Pieces.Add(piece);
            wall.Blocks.Add(new DressWall.Block { Piece = "Dress " + family, Kind = "Dress", From = a, To = b, Low = y, High = y + size.y, Near = 0f, Far = front + size.z });
            return true;
        }

        /// <summary>Where a thing has to be so that its nearest corner touches the wall at this place, whichever way it looks.</summary>
        private static Vector3 Onto(DressWall wall, DressPiece piece, HqThing thing, float at, float y, float front)
        {
            piece.Position = wall.At(at, y, front);
            (Vector3 min, Vector3 max) = piece.Corners(thing.Min, thing.Max);
            float near = Mathf.Min(wall.FrontOf(min), wall.FrontOf(max)), middle = (wall.AlongOf(min) + wall.AlongOf(max)) * 0.5f;
            Vector3 along = wall.AlongX ? Vector3.right : Vector3.forward;
            return piece.Position + wall.Normal * (front - near) + along * (at - middle) + Vector3.up * (y - min.y);
        }
    }
}
