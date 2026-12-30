using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GameZombie.Editor
{
    /// <summary>
    /// What people leave along the walls of an alley: motorbikes, a tea stall that is packed up, tyres, water jugs, pots, bricks, rubbish; and on
    /// the walls leaflets, stencils, plates and pipes. Nothing here has a collider, so nothing stands out more than 0.45 m from the wall.
    /// </summary>
    internal static partial class LevelDressWalls
    {
        private const string Stuff = "Swatch", Paper = "DressPaper", Dirt = "DressGround";
        internal const float Farthest = 0.45f;

        /// <summary>Lower and upper corner of a piece of the kit. The host fills it in.</summary>
        internal static Func<string, (Vector3 Min, Vector3 Max)> Size;

        /// <summary>A stretch of wall that one scene fills. Its frame has x to the right as one looks out of the wall, and z towards the street.</summary>
        private sealed partial class Spot
        {
            public DressWall Wall;
            public DressSheet Sheet;
            public DressDice Dice;
            public float Middle, Width, Back;
            public DressFrame F;
            public DressMesh Mesh, Paper, Dirt;
            public DressPart Part;
            public float Room => (Deep > 0f ? Deep : Farthest) - Back;

            /// <summary>A piece of the kit with its back at the wall. False if it is too deep.</summary>
            /// <param name="half">What stands out more to its sides is pressed: a handlebar that is turned.</param>
            /// <param name="across">Its sides are along x and not along z.</param>
            public bool Put(string piece, float x, float yaw = 0f, float scale = 1f, float lift = 0f, float half = 0f, float gap = 0.005f, float lean = 0f, bool across = false, int skip = 0)
            {
                (Vector3 min, Vector3 max) = Size(piece);
                if (half > 0f && across) (min.x, max.x) = (-half, half);
                else if (half > 0f) (min.z, max.z) = (-half, half);
                float c = Mathf.Cos(yaw * Mathf.Deg2Rad), s = Mathf.Sin(yaw * Mathf.Deg2Rad), near = float.MaxValue, far = float.MinValue;
                foreach (float px in new[] { min.x, max.x })
                foreach (float pz in new[] { min.z, max.z })
                {
                    float z = (pz * c - px * s) * scale;
                    near = Mathf.Min(near, z);
                    far = Mathf.Max(far, z);
                }
                if (far - near + gap > Room + 0.012f) return false;
                Sheet.Pieces.Add(new DressPiece { Part = Part, Piece = piece, Position = F.At(x, lift, gap - near), Yaw = Wall.Yaw + yaw, Lean = lean, Scale = Vector3.one * scale, HalfDepth = half, Across = across, Skip = skip });
                if (lift < 0.02f) Shadow(x + (min.x + max.x) * 0.5f * scale * c, (far - near) * 0.5f + gap, (max.x - min.x) * scale * Mathf.Abs(c) + (max.z - min.z) * scale * Mathf.Abs(s), far - near);
                return true;
            }

            /// <summary>The ground under a thing is darker. Baked light cannot know that, so a soft patch says it.</summary>
            public void Shadow(float x, float z, float w, float d) => Dirt.Patch(F.At(x, 0f, z), w * 1.35f + 0.06f, d * 1.45f + 0.08f, Wall.Yaw, Atlas(1024, 1024, 256, 256), 0.0056f);
        }

        /// <summary>A part of an atlas of 2048 pixels, measured from the upper left as in the picture.</summary>
        internal static Rect Atlas(float x, float y, float w, float h) => new Rect((x + 2f) / 2048f, 1f - (y + h - 2f) / 2048f, (w - 4f) / 2048f, (h - 4f) / 2048f);

        private static readonly (string Name, float Width, int Weight, Action<Spot> Do)[] Scenes =
        {
            ("bikes 2", 3.75f, 3, s => Bikes(s, 2)), ("bikes 3", 5.6f, 3, s => Bikes(s, 3)), ("bikes 4", 7.4f, 1, s => Bikes(s, 4)), ("bikes 1", 1.95f, 2, s => Bikes(s, 1)), ("bicycle", 1.8f, 1, Bicycle),
            ("tea", 2f, 3, Tea), ("repair", 1.9f, 2, Repair), ("barber", 1.5f, 1, Barber), ("plants", 1.8f, 4, Plants), ("water", 1.5f, 2, Water), ("bricks", 1.7f, 2, Bricks), ("rubbish", 1.6f, 4, Rubbish),
            ("shrine", 0.9f, 1, Shrine), ("beer", 1.3f, 2, Beer), ("boxes", 1.5f, 3, Boxes), ("washing", 1.6f, 2, Washing), ("bench", 1.4f, 1, Bench), ("planks", 1.5f, 2, Planks), ("stools", 0.8f, 3, Stools)
        };

        internal static void Run(DressSite site, string stage, DressSheet sheet)
        {
            // Where the library has put nothing, everything is as it was.
            foreach (DressStood old in site.Stood.Where(o => !o.Done)) Back(site, sheet, old);
            Run(site, stage, sheet, null);
        }

        private static void Run(DressSite site, string stage, DressSheet sheet, List<DressStood> told)
        {
            foreach (Zone zone in site.Zones)
            {
                if (zone.Kind == ZoneKind.Room || zone.Kind == ZoneKind.Hall || zone.Kind == ZoneKind.Shop) continue;
                float share = zone.Kind == ZoneKind.Alcove ? 0.35f : zone.Kind == ZoneKind.Passage || zone.Kind == ZoneKind.Yard ? 0.6f : 0.8f;
                var dice = new DressDice($"{stage} walls {zone.Name}");
                var recent = new Queue<string>();
                foreach (DressWall wall in site.Walls.Where(w => w.Zone.Name == zone.Name))
                {
                    Stand(site, wall, sheet, dice, recent, share, site.Green ? Scenes.Where(s => s.Name != "plants").ToArray() : Scenes, DressPart.Walls, told);
                    Fix(wall, sheet, dice, zone);
                }
            }
        }

        // ---- On the ground ----

        /// <param name="told">Not null: every scene is laid out by itself and written down here, instead of on the sheet.</param>
        private static void Stand(DressSite site, DressWall wall, DressSheet sheet, DressDice dice, Queue<string> recent, float share, (string Name, float Width, int Weight, Action<Spot> Do)[] scenes, DressPart part, List<DressStood> told = null)
        {
            const float margin = 0.42f;
            for (float at = wall.From + margin + dice.Range(0f, 0.5f); at < wall.To - margin - 0.7f;)
            {
                // The deck without what stands next to it, by weight.
                var deck = scenes.Where(s => !recent.Contains(s.Name.Split(' ')[0]) && at + s.Width < wall.To - margin).ToList();
                bool done = false;
                for (int go = 0; go < 5 && deck.Count > 0 && !done; go++)
                {
                    int roll = dice.Whole(0, deck.Sum(s => s.Weight)), pick = 0;
                    while ((roll -= deck[pick].Weight) >= 0) pick++;
                    (string name, float width, int _, Action<Spot> run) = deck[pick];
                    deck.RemoveAt(pick);
                    float middle = at + width * 0.5f, low = name.EndsWith("^") ? 1.4f : 0f, back = Mathf.Max(0f, wall.Relief(at, at + width, low, low + 1.1f, out _)) + 0.012f;
                    bool nailed = name == "repair" || name == "barber", hooked = nailed || name == "washing";
                    float high = nailed || name == "planks" || name == "bricks" || name.EndsWith("+") || low > 0f ? 2.2f : 1.35f;
                    if (back > 0.13f || !wall.Free(at, at + width, low, high, 0.6f) || hooked && part == DressPart.Walls && wall.Opens(at, at + width) || site.Kept(wall.At(middle, 0f, 0.3f), width * 0.5f)) continue;
                    if (!dice.Chance(share)) break;
                    Vector3 foot = wall.At(middle, 0f, 0f);
                    DressSheet own = told == null ? sheet : new DressSheet { Dark = sheet.Dark };
                    run(new Spot
                    {
                        Wall = wall, Sheet = own, Dice = dice, Middle = middle, Width = width, Back = back, F = wall.Frame(middle, 0f, back),
                        Part = part, Mesh = own.Mesh(part, Stuff, foot), Paper = own.Mesh(part, Paper, foot, DressReach.Middle), Dirt = own.Mesh(part, Dirt, foot, DressReach.Middle), Purse = site.Green || told != null ? site.Purse : null
                    });
                    told?.Add(new DressStood { Wall = wall, Name = name, From = at, To = at + width, Low = low, High = high, Sheet = own, Mass = Weigh(own, wall, at, at + width) });
                    wall.Blocks.Add(new DressWall.Block { Piece = "Dress " + name, Kind = "Dress", From = at, To = at + width, Low = low, High = high, Near = 0f, Far = Farthest });
                    recent.Enqueue(name.Split(' ')[0]);
                    while (recent.Count > 4) recent.Dequeue();
                    at += width + dice.Range(0.05f, 0.5f);
                    done = true;
                }
                if (!done) at += dice.Range(0.2f, 0.5f);
            }
        }

        private static readonly string[] Motorbikes = { "Motorbike_Street", "St_Motorbike_Blue", "St_Motorbike_Black", "St_Motorbike_White" };
        private static readonly string[] StoolKinds = { "Stool_Red", "Stool_Blue", "Stool_Green" };

        private static void Bikes(Spot s, int count)
        {
            int first = s.Dice.Whole(0, 4), turned = s.Dice.Chance(0.5f) ? 0 : 180;
            for (int i = 0; i < count; i++)
            {
                float x = (i - (count - 1) * 0.5f) * 1.83f + s.Dice.Range(-0.03f, 0.03f), yaw = turned + (s.Dice.Chance(0.15f) ? 180 : 0);
                if (!Another(s, x, yaw)) s.Put(Motorbikes[(first + i + (i > 1 ? 1 : 0)) % 4], x, yaw, half: 0.17f);
                if (s.Dice.Chance(0.5f)) s.Dirt.Patch(s.F.At(x + s.Dice.Range(-0.2f, 0.2f), 0f, 0.2f), 0.5f, 0.4f, s.Dice.Range(0f, 360f), Atlas(s.Dice.Chance(0.5f) ? 1536 : 1792, 512, 256, 256), 0.0062f);
            }
        }

        private static readonly string[] Makes = { "Hq_MotorbikeCub", "Hq_ScooterOld" };

        /// <summary>Almost every other one is of the library, if this street has one. Those look along z, and they cost less than the ones of the kit.</summary>
        private static bool Another(Spot s, float x, float yaw)
        {
            if (s.Purse == null) return false;
            // A dice of its own: everything else in the street falls as it did before there was a library.
            Vector3 at = s.F.At(x, 0f, 0f);
            var dice = new DressDice($"make {Mathf.RoundToInt(at.x * 10f)} {Mathf.RoundToInt(at.z * 10f)}");
            HqThing[] kinds = dice.Chance(0.45f) ? HqStock.Kinds(dice.Pick(Makes)) : new HqThing[0];
            if (kinds.Length == 0) return false;
            HqThing bike = dice.Pick(kinds);
            return s.Put(bike.Name, x, yaw + 90f, half: 0.17f, across: true, skip: bike.Skip(3000));
        }

        private static void Bicycle(Spot s)
        {
            HqThing[] old = s.Purse == null ? new HqThing[0] : HqStock.Kinds("Hq_BicycleOld");
            float yaw = s.Dice.Chance(0.5f) ? 0f : 180f;
            if (old.Length == 0) s.Put("St_Bicycle", 0f, yaw, half: 0.16f);
            else
            {
                HqThing bike = old[Mathf.RoundToInt(s.Middle * 3f + 300f) % old.Length];
                s.Put(bike.Name, 0f, yaw + 90f, half: 0.16f, across: true, skip: bike.Skip(2000));
            }
            if (s.Dice.Chance(0.5f)) Pot(s, 0.75f, 0.12f);
        }

        /// <summary>Stools one in the other: only the rims and legs of the lower ones show.</summary>
        private static void Pile(Spot s, float x, int count, string piece)
        {
            for (int i = 0; i < count; i++) s.Put(piece, x + s.Dice.Range(-0.008f, 0.008f), s.Dice.Range(-4f, 4f), 0.98f, i * 0.052f + (i > 0 ? 0.021f : 0f), 0f, 0.012f);
        }

        private static void Stools(Spot s)
        {
            string kind = s.Dice.Pick(StoolKinds);
            Pile(s, -0.19f, s.Dice.Whole(3, 7), kind);
            if (s.Dice.Chance(0.7f)) Pile(s, 0.19f, s.Dice.Whole(1, 5), s.Dice.Chance(0.6f) ? kind : s.Dice.Pick(StoolKinds));
        }

        private static void Tea(Spot s)
        {
            string kind = s.Dice.Pick(StoolKinds);
            Pile(s, -0.78f, s.Dice.Whole(4, 7), kind);
            Pile(s, -0.42f, s.Dice.Whole(1, 5), kind);
            // The table is folded and leans on the wall.
            DressFrame board = s.F.Moved(0.12f, 0f, 0.15f).Turned(0f, -9f);
            s.Mesh.Box(board, 0f, 0.02f, 0f, 0.62f, 0.7f, 0.025f, s.Dice.Pick(new[] { "metal_iron", "wood_dark", "plywood" }), under: true);
            foreach (int k in new[] { -1, 1 }) s.Mesh.Bar(board.At(k * 0.27f, 0.02f, 0.03f), board.At(k * -0.24f, 0.66f, 0.03f), 0.011f, 4, "metal_iron");
            s.Shadow(0.12f, 0.1f, 0.62f, 0.2f);
            if (!s.Put("St_Coal_Stove", 0.66f, 90f, 0.9f)) s.Put("Crate_Bottle", 0.7f);
            Jug(s, 0.93f, 0.16f);
            if (s.Dice.Chance(0.8f)) Stick(s.Wall, s.Paper, s.Middle, 1.15f, s.Dice.Chance(0.5f) ? Atlas(384, 916, 384, 512) : Atlas(768, 916, 384, 512), 0.5f, 0.66f, s.Dice.Range(-2f, 2f));
        }

        private static void Repair(Spot s)
        {
            s.Put("Tire_Stack", -0.6f, 0f, 0.68f);
            // Tyres on nails, one behind the other.
            for (int i = 0; i < 3; i++) Tyre(s.Mesh, s.Wall.Frame(s.Middle + s.Wall.Right * (-0.55f + i * 0.5f), 1.72f + s.Dice.Range(-0.12f, 0.12f), s.Back + 0.05f), s.Dice.Range(0.24f, 0.29f), 0.04f);
            Tyre(s.Mesh, s.F.Moved(0.05f, 0.29f, 0.1f).Turned(0f, -14f), 0.28f, 0.045f);
            s.Mesh.Box(s.F, 0.52f, 0f, 0.15f, 0.42f, 0.2f, 0.2f, "paint_red", "metal_iron");
            s.Mesh.Bar(s.F.At(0.36f, 0.27f, 0.15f), s.F.At(0.68f, 0.27f, 0.15f), 0.012f, 4, "metal_iron");
            // A foot pump.
            s.Mesh.Lathe(s.F.Moved(0.86f, 0f, 0.14f), 7, "metal_iron", 0.05f, 0f, 0.03f, 0.02f, 0.026f, 0.5f, 0.008f, 0.5f, 0.008f, 0.62f);
            s.Mesh.Bar(s.F.At(0.74f, 0.62f, 0.14f), s.F.At(0.98f, 0.62f, 0.14f), 0.014f, 5, "plastic_black");
            s.Dirt.Patch(s.F.At(0.1f, 0f, 0.5f), 1.5f, 1.2f, s.Dice.Range(0f, 360f), Atlas(1024, 512, 512, 512), 0.006f);
            Stick(s.Wall, s.Paper, s.Middle + s.Wall.Right * 0.62f, 1.35f, Atlas(768, 0, 256, 340), 0.3f, 0.4f, s.Dice.Range(-3f, 3f));
        }

        private static void Tyre(DressMesh mesh, DressFrame f, float radius, float thick)
        {
            var points = new Vector3[17];
            for (int i = 0; i <= 16; i++) points[i] = f.At(Mathf.Cos(i * Mathf.PI / 8f) * radius, Mathf.Sin(i * Mathf.PI / 8f) * radius, 0f);
            mesh.Tube(points, thick, 6, "rubber", true);
        }

        private static void Barber(Spot s)
        {
            // Mirror, shelf with bottles, a stool and the cape on its nail.
            float back = s.Wall.Relief(s.Middle - 0.5f, s.Middle + 0.5f, 1f, 2f, out _) + 0.005f;
            DressFrame w = s.Wall.Frame(s.Middle, 0f, Mathf.Max(back, s.Back));
            s.Mesh.Box(w, 0f, 1.12f, 0.015f, 0.62f, 0.82f, 0.03f, "wood_dark", under: true);
            s.Mesh.Quad(w.At(0.27f, 1.16f, 0.032f), w.At(0.27f, 1.9f, 0.032f), w.At(-0.27f, 1.9f, 0.032f), w.At(-0.27f, 1.16f, 0.032f), s.Mesh.Cell("glass", 0.4f, 0.4f));
            s.Mesh.Box(w, 0f, 1.02f, 0.1f, 0.8f, 0.03f, 0.2f, "wood_light", under: true);
            foreach (int k in new[] { -1, 1 }) s.Mesh.Bar(w.At(k * 0.33f, 0.86f, 0f), w.At(k * 0.33f, 1.02f, 0.17f), 0.01f, 4, "metal_iron");
            string[] bottles = { "plastic_green", "plastic_blue", "ceramic_blue", "plastic_yellow", "plastic_red", "cloth_white" };
            for (int i = 0; i < 6; i++)
                s.Mesh.Lathe(w.Moved(-0.32f + i * 0.12f + s.Dice.Range(-0.02f, 0.02f), 1.05f, 0.1f), 7, bottles[i], 0.026f, 0f, 0.026f, s.Dice.Range(0.08f, 0.14f), 0.01f, 0.16f, 0.01f, 0.19f);
            s.Mesh.Sheet((u, v) => w.At(0.5f + (0.5f - u) * (0.16f + 0.18f * (1f - v)), 0.95f + v * 0.85f, 0.05f + 0.025f * Mathf.Sin(u * 14f)), 6, 2, s.Mesh.Cell("cloth_blue", 0.4f, 0.45f));
            Pile(s, 0f, s.Dice.Whole(1, 3), "Stool_Blue");
            s.Dirt.Patch(s.F.At(0f, 0f, 0.42f), 1.1f, 0.7f, 0f, Atlas(1536, 1792, 512, 256), 0.0058f);
        }

        /// <summary>Pots with herbs and flowers, foam boxes with greens: every sill of a Saigon alley.</summary>
        private static void Plants(Spot s)
        {
            for (float x = -0.78f; x < 0.8f;)
            {
                if (s.Dice.Chance(0.3f) && x < 0.45f)
                {
                    Trough(s, x + 0.26f);
                    x += 0.58f;
                    continue;
                }
                float r = s.Dice.Range(0.09f, 0.155f);
                Pot(s, x + r, r);
                x += r * 2f + s.Dice.Range(0.02f, 0.1f);
            }
        }

        private static void Pot(Spot s, float x, float r)
        {
            float h = r * s.Dice.Range(1.5f, 2.2f), z = Mathf.Min(s.Room - r, r + s.Dice.Range(0.02f, 0.1f));
            DressFrame f = s.F.Moved(x, 0f, z);
            s.Mesh.Lathe(f, 9, s.Dice.Pick(new[] { "paint_red", "concrete", "ceramic_blue", "cloth_red", "ash", "paint_teal" }), r * 0.68f, 0f, r * 0.94f, h * 0.86f, r, h * 0.86f, r, h);
            s.Shadow(x, z, r * 2f, r * 2f);
            Leaves(s, f.Moved(0f, h, 0f), r, s.Dice.Range(0.25f, 0.75f), s.Dice.Whole(9, 17), s.Room - z);
        }

        private static void Trough(Spot s, float x)
        {
            s.Mesh.Box(s.F, x, 0f, 0.17f, 0.52f, 0.24f, 0.3f, "sack", "ash");
            s.Shadow(x, 0.17f, 0.52f, 0.3f);
            for (int i = 0; i < 4; i++) Leaves(s, s.F.Moved(x - 0.18f + i * 0.12f, 0.24f, 0.16f + s.Dice.Range(-0.05f, 0.05f)), 0.05f, s.Dice.Range(0.14f, 0.3f), 7, s.Room - 0.17f);
        }

        private static void Leaves(Spot s, DressFrame f, float r, float height, int count, float room)
        {
            string green = s.Dice.Chance(0.7f) ? "leaf_green" : "leaf_light";
            bool blades = s.Dice.Chance(0.45f);
            for (int i = 0; i < count; i++)
            {
                float turn = s.Dice.Range(0f, 360f), reach = Mathf.Min(blades ? 0.12f : 0.2f, height * 0.5f) * s.Dice.Range(0.5f, 1.2f), top = height * s.Dice.Range(0.45f, 1f), wide = blades ? 0.022f : 0.055f;
                float c = Mathf.Cos(turn * Mathf.Deg2Rad), z = Mathf.Sin(turn * Mathf.Deg2Rad), from = blades ? 0f : top * 0.55f, most = r * 0.4f + reach;
                // Not into the wall and not into the way.
                if (z < 0f) z *= 0.4f; else z = Mathf.Min(z, Mathf.Max(0f, room - wide) / most);
                s.Mesh.Sheet((u, v) =>
                {
                    float w = (0.5f - u) * 2f * wide * Mathf.Sin(Mathf.PI * Mathf.Clamp(v * 0.86f + 0.12f, 0f, 1f)), d = r * 0.4f + reach * v * v;
                    return f.At(c * d - z * w, from + (top - from) * (v * 1.35f - 0.35f * v * v * v), z * d + c * w);
                }, 1, 3, s.Mesh.Cell(green, 0.1f, 0.3f));
                if (!blades) s.Mesh.Bar(f.At(0f, 0f, 0f), f.At(c * r * 0.5f, from, z * r * 0.5f), 0.005f, 3, "leaf_green");
            }
        }

        /// <summary>The blue twenty-litre jug of every kitchen.</summary>
        private static void Jug(Spot s, float x, float z, float y = 0f)
        {
            DressFrame f = s.F.Moved(x, y, z).Turned(s.Dice.Range(0f, 360f));
            s.Mesh.Lathe(f, 11, "plastic_blue", 0.118f, 0f, 0.134f, 0.02f, 0.134f, 0.11f, 0.126f, 0.13f, 0.134f, 0.15f, 0.134f, 0.31f, 0.12f, 0.36f, 0.04f, 0.42f, 0.03f, 0.43f);
            s.Mesh.Lathe(f.Moved(0f, 0.43f, 0f), 8, "concrete", 0.034f, 0f, 0.034f, 0.045f);
            if (y < 0.05f) s.Shadow(x, z, 0.27f, 0.27f);
        }

        private static void Water(Spot s)
        {
            // Two shelves of jugs on an iron rack, and the gas next to it.
            foreach (float x in new[] { -0.7f, 0.1f })
            foreach (float z in new[] { 0.03f, 0.3f }) s.Mesh.Bar(s.F.At(x, 0f, z), s.F.At(x, 1.06f, z), 0.014f, 4, "metal_iron");
            foreach (float y in new[] { 0.09f, 0.62f }) s.Mesh.Box(s.F, -0.3f, y, 0.165f, 0.84f, 0.025f, 0.3f, "metal_iron", under: true);
            for (int i = 0; i < 6; i++)
                if (s.Dice.Chance(0.8f)) Jug(s, -0.56f + i % 3 * 0.275f, 0.165f, i < 3 ? 0.115f : 0.645f);
            s.Shadow(-0.3f, 0.17f, 0.84f, 0.32f);
            s.Put("Gas_Cylinder", 0.33f, 0f, 0.88f);
            if (s.Dice.Chance(0.6f)) s.Put("Gas_Cylinder", 0.6f, 90f, 0.88f);
        }

        private static void Bricks(Spot s)
        {
            int rows = s.Dice.Whole(4, 8);
            for (int j = 0; j < rows; j++)
            for (int i = 0; i < 5 - (j == rows - 1 ? s.Dice.Whole(1, 4) : 0); i++)
                s.Mesh.Box(s.F, -0.68f + i * 0.19f + j % 2 * 0.03f + s.Dice.Range(-0.006f, 0.006f), j * 0.082f, 0.13f + s.Dice.Range(-0.008f, 0.008f), 0.18f, 0.078f, 0.22f, "meat");
            s.Shadow(-0.3f, 0.13f, 0.95f, 0.24f);
            // Two bags of cement on top of each other, a spade.
            for (int i = 0; i < 2; i++) s.Put("Sack_Rice", 0.5f + i * 0.03f, i * 180f, 0.8f, i * 0.25f, 0.17f);
            DressFrame spade = s.F.Moved(0.12f, 0f, 0.26f).Turned(8f, -10f);
            s.Mesh.Bar(spade.At(0f, 0.22f, 0f), spade.At(0f, 1.25f, 0f), 0.014f, 5, "wood_light");
            s.Mesh.Box(spade, 0f, 0f, 0f, 0.2f, 0.27f, 0.012f, "metal_rust", under: true);
            s.Dirt.Patch(s.F.At(0.2f, 0f, 0.3f), 1.5f, 1f, 0f, Atlas(1536, 1024, 512, 512), 0.0058f);
            s.Dirt.Patch(s.F.At(0f, 0f, 0.42f), 1.6f, 0.9f, 0f, Atlas(1024, 1792, 512, 256), 0.0064f);
        }

        private static void Rubbish(Spot s)
        {
            // Cartons pressed flat behind, bags before them, what fell out on the ground.
            for (int i = 0; i < 3; i++)
                s.Mesh.Box(s.F.Moved(s.Dice.Range(-0.4f, 0.4f), 0f, 0.1f + i * 0.02f).Turned(0f, -7f - i, s.Dice.Range(-6f, 6f)), 0f, 0f, 0f, s.Dice.Range(0.5f, 0.85f), s.Dice.Range(0.4f, 0.75f), 0.01f, "cardboard");
            const float scale = 0.72f;
            s.Put("Trash_Bag", -0.42f, s.Dice.Whole(0, 4) * 90f, scale);
            s.Put("Trash_Bag", 0f, s.Dice.Whole(0, 4) * 90f, scale * 0.94f);
            if (s.Dice.Chance(0.7f)) s.Put("Trash_Bag", -0.2f, s.Dice.Whole(0, 4) * 90f, scale * 0.8f, 0.27f);
            Broom(s, 0.58f);
            s.Dirt.Patch(s.F.At(0f, 0f, 0.35f), 1.3f, 0.9f, s.Dice.Range(0f, 360f), Atlas(1024, 512, 512, 512), 0.0058f);
            s.Paper.Patch(s.F.At(s.Dice.Range(-0.2f, 0.2f), 0f, 0.55f), 1.5f, 1.1f, s.Wall.Yaw, Atlas(512 * s.Dice.Whole(0, 4), 1440, 512, 512), 0.008f);
        }

        private static void Broom(Spot s, float x)
        {
            DressFrame f = s.F.Moved(x, 0f, 0.2f).Turned(s.Dice.Range(-15f, 15f), -8f);
            s.Mesh.Bar(f.At(0f, 0.3f, 0f), f.At(0f, 1.3f, 0f), 0.013f, 5, s.Dice.Pick(new[] { "wood_light", "plastic_red", "plastic_blue" }));
            for (int i = 0; i < 9; i++) s.Mesh.Bar(f.At((i - 4) * 0.006f, 0.42f, 0f), f.At((i - 4) * 0.032f, 0.02f, s.Dice.Range(-0.02f, 0.02f)), 0.008f, 3, "sack");
        }

        private static void Shrine(Spot s)
        {
            s.Put("Shrine", 0f, 0f, 0.8f);
            // A plate of fruit, and a cup with joss sticks.
            s.Mesh.Lathe(s.F.Moved(0.32f, 0f, 0.15f), 9, "ceramic_blue", 0.05f, 0f, 0.09f, 0.025f, 0.085f, 0.028f);
            for (int i = 0; i < 4; i++)
                s.Mesh.Lathe(s.F.Moved(0.32f + 0.036f * ((i & 1) * 2 - 1), 0.022f, 0.15f + 0.036f * ((i >> 1) * 2 - 1)), 7, i == 0 ? "banana" : "orange_fruit", 0.012f, 0f, 0.034f, 0.02f, 0.034f, 0.045f, 0.01f, 0.065f);
            s.Mesh.Lathe(s.F.Moved(-0.32f, 0f, 0.13f), 8, "shrine_red", 0.035f, 0f, 0.045f, 0.09f);
            for (int i = 0; i < 5; i++) s.Mesh.Bar(s.F.At(-0.32f, 0.07f, 0.13f), s.F.At(-0.32f + (i - 2) * 0.02f, 0.29f, 0.13f + 0.01f * (i % 2)), 0.0028f, 3, "cloth_red");
        }

        private static void Beer(Spot s)
        {
            if (!s.Put("St_Beer_Crates", -0.35f, 0f, 0.95f)) s.Put("Crate_Bottle", -0.35f);
            s.Put("Crate_Bottle", 0.18f);
            if (s.Dice.Chance(0.6f)) s.Put("Crate_Bottle", 0.18f, s.Dice.Range(-3f, 3f), 1f, 0.29f);
            Pile(s, 0.52f, s.Dice.Whole(1, 5), "Stool_Red");
        }

        private static void Boxes(Spot s)
        {
            if (s.Dice.Chance(0.4f) && s.Put("K01_Cartons", -0.2f, 0f, 0.86f))
            {
                s.Put("Foam_Box", 0.5f, 90f, 0.62f);
                return;
            }
            for (float x = -0.5f; x < 0.6f; x += 0.52f)
            {
                bool foam = s.Dice.Chance(0.5f);
                float h = 0f;
                for (int n = s.Dice.Whole(1, 4); n > 0; n--)
                {
                    s.Put(foam ? "Foam_Box" : "Cardboard_Box", x + s.Dice.Range(-0.02f, 0.02f), foam ? s.Dice.Range(-2f, 2f) : 90f, foam ? 0.8f : 0.88f, h);
                    h += foam ? 0.28f : 0.3f;
                }
            }
        }

        private static void Washing(Spot s)
        {
            // A tap on the wall, a hose on its hook, basins on their rims.
            DressFrame w = s.Wall.Frame(s.Middle, 0f, s.Back);
            s.Mesh.Bar(w.At(-0.45f, 0f, 0.03f), w.At(-0.45f, 0.85f, 0.03f), 0.012f, 5, "metal_iron");
            s.Mesh.Bar(w.At(-0.45f, 0.82f, 0.03f), w.At(-0.45f, 0.8f, 0.13f), 0.012f, 5, "metal_brass");
            s.Mesh.Coil(w.Moved(0.1f, 1.05f, 0.04f), 0.2f, 5, 0.013f, s.Dice.Range(0f, 9f));
            string[] colours = { "plastic_red", "plastic_blue", "plastic_green", "plastic_pink", "metal_iron" };
            for (int i = 0; i < 2; i++)
                s.Mesh.Lathe(s.F.Moved(0.25f + i * 0.07f, 0.26f - i * 0.03f, 0.06f + i * 0.07f).Turned(0f, 76f), 13, s.Dice.Pick(colours), 0.16f, 0f, 0.26f - i * 0.03f, 0.1f, 0.27f - i * 0.03f, 0.1f, 0.27f - i * 0.03f, 0.112f);
            s.Mesh.Lathe(s.F.Moved(-0.42f, 0f, 0.19f), 12, s.Dice.Pick(colours), 0.11f, 0f, 0.145f, 0.24f, 0.155f, 0.25f, 0.15f, 0.262f);
            s.Shadow(-0.42f, 0.19f, 0.3f, 0.3f);
            s.Sheet.Drains.Add((s.F.At(-0.4f, 0f, 0.3f), s.Wall.Yaw));
        }

        private static void Bench(Spot s)
        {
            // Poured concrete, as a neighbour once gave it to the alley.
            foreach (int k in new[] { -1, 1 }) s.Mesh.Box(s.F, k * 0.4f, 0f, 0.16f, 0.09f, 0.36f, 0.27f, "concrete");
            s.Mesh.Box(s.F, 0f, 0.36f, 0.16f, 1.15f, 0.06f, 0.31f, "concrete", "ash", true);
            s.Shadow(0f, 0.17f, 1.1f, 0.32f);
            if (s.Dice.Chance(0.6f)) s.Paper.Patch(s.F.At(0.2f, 0.42f, 0.15f), 0.27f, 0.2f, s.Wall.Yaw + 80f, Atlas(1280, 0, 256, 340), 0.003f);
        }

        private static void Planks(Spot s)
        {
            float high = s.Wall.Relief(s.Middle - 0.7f, s.Middle + 0.7f, 1f, 2.4f, out _) + 0.01f - s.Back;
            // Bamboo, planks and a ladder that lean on the wall.
            for (int i = 0; i < 5; i++)
            {
                float x = -0.6f + i * 0.09f + s.Dice.Range(-0.02f, 0.02f), h = s.Dice.Range(1.9f, 2.6f);
                s.Mesh.Bar(s.F.At(x, 0f, 0.27f), s.F.At(x + s.Dice.Range(-0.12f, 0.12f), h, high + 0.035f), s.Dice.Range(0.02f, 0.03f), 6, i % 2 == 0 ? "wood_light" : "sack");
            }
            for (int i = 0; i < 2; i++)
            {
                float h = s.Dice.Range(1.5f, 2.1f);
                s.Mesh.Box(s.F.Moved(-0.05f + i * 0.16f, 0f, 0.24f).Turned(0f, -Mathf.Atan2(0.2f - high, h) * Mathf.Rad2Deg), 0f, 0f, 0f, 0.15f, h, 0.028f, i == 0 ? "wood_dark" : "plywood");
            }
            Vector3 Rung(float x, float t) => s.F.At(x, 2.3f * t, Mathf.Lerp(0.3f, high + 0.04f, t));
            foreach (float x in new[] { 0.3f, 0.66f }) s.Mesh.Bar(Rung(x, 0f), Rung(x, 1f), 0.02f, 5, "metal_iron");
            for (int i = 1; i < 8; i++) s.Mesh.Bar(Rung(0.3f, i / 8f), Rung(0.66f, i / 8f), 0.013f, 4, "metal_iron");
            s.Shadow(0f, 0.18f, 1.3f, 0.3f);
        }

        // ---- On the wall ----

        /// <summary>A paper or a plate flat on the wall, if the wall is flat there.</summary>
        private static bool Stick(DressWall wall, DressMesh mesh, float along, float y, Rect picture, float w, float h, float tilt, float thick = 0.004f, bool rough = false)
        {
            if (along - w * 0.5f < wall.From + 0.1f || along + w * 0.5f > wall.To - 0.1f) return false;
            // Nobody glues a paper on the bars of a window.
            if (wall.ModuleAt(along) is DressWall.Module house && house.Piece == "Facade_House_4m" && y < 2.4f && y + h > 0.9f && house.Local(along) - w * 0.5f < -0.15f && house.Local(along) + w * 0.5f > -1.55f) return false;
            // Nor on the slats of a shutter.
            if (wall.ModuleAt(along) is DressWall.Module slats && slats.Piece == "Facade_Louvre_4m" && y < 3.22f && y + h > 0.65f && Mathf.Abs(slats.Local(along)) - w * 0.5f < 0.95f) return false;
            float relief = wall.Relief(along - w * 0.5f, along + w * 0.5f, y, y + h, out bool flat);
            // On plaster or on a shutter, not on the pane of a window that lies deeper.
            if (!rough && (!flat || Mathf.Abs(relief - wall.Face(along)) > 0.025f) || relief < 0f || relief > 0.16f) return false;
            mesh.Picture(wall.Frame(along, y, relief + thick).Turned(0f, 0f, tilt), 0f, 0f, 0f, w, h, picture);
            return true;
        }

        private static void Fix(DressWall wall, DressSheet sheet, DressDice dice, Zone zone)
        {
            // What there is to read keeps its place: nothing else is glued, screwed or led over it.
            void Words(float x, float y, float w, float h) =>
                wall.Blocks.Add(new DressWall.Block { Piece = "Words", Kind = "Words", From = x - w * 0.5f, To = x + w * 0.5f, Low = y, High = y + h, Near = 0f, Far = 0.03f });

            // Clusters of leaflets: where one is, others follow.
            for (float at = wall.From + dice.Range(0.4f, 2f); at < wall.To - 0.4f; at += dice.Range(1.6f, 4.2f))
            {
                DressMesh paper = sheet.Mesh(DressPart.Walls, Paper, wall.At(at, 0f, 0f), DressReach.Middle);
                float roll = dice.Range(0f, 1f);
                if (roll < 0.24f)
                {
                    float w = dice.Range(0.9f, 1.45f), y = dice.Range(1.15f, 1.9f);
                    if (wall.Free(at - w * 0.5f, at + w * 0.5f, y, y + w * 0.44f, 0.3f) && Stick(wall, paper, at, y, Atlas(512 * dice.Whole(0, 4), 344, 512, 224), w, w * 0.4375f, dice.Range(-3f, 3f), 0.003f)) Words(at, y, w, w * 0.4375f);
                }
                else if (roll < 0.36f)
                {
                    float y = dice.Range(1.05f, 1.45f);
                    if (wall.Free(at - 0.35f, at + 0.35f, y, y + 0.8f, 0.3f) && Stick(wall, paper, at, y, Atlas(dice.Pick(new[] { 0, 1152, 1536 }), 916, 384, 512), 0.57f, 0.76f, dice.Range(-2f, 2f))) Words(at, y, 0.57f, 0.76f);
                }
                else
                {
                    int same = dice.Whole(0, 8);
                    for (int n = dice.Whole(1, 6); n > 0; n--)
                    {
                        float x = at + dice.Range(-0.7f, 0.7f), y = dice.Range(1f, 1.95f), w = dice.Range(0.18f, 0.24f);
                        if (wall.Free(x - w * 0.5f, x + w * 0.5f, y, y + w * 1.33f, 0.3f))
                            Stick(wall, paper, x, y, Atlas(256 * (dice.Chance(0.5f) ? same : dice.Whole(0, 8)), 0, 256, 340), w, w * 1.328f, dice.Range(-7f, 7f), 0.004f + 0.0012f * n);
                    }
                }
            }
            // One plate with its number for every house, beside or over the door.
            foreach (DressWall.Module module in wall.Modules.Where(m => m.Piece.StartsWith("Facade_") && m.To - m.From > 1.5f))
            {
                DressMesh paper = sheet.Mesh(DressPart.Walls, Paper, wall.At(module.Middle, 0f, 0f), DressReach.Middle);
                Rect number = Atlas(256 * dice.Whole(0, 8), 752, 256, 160);
                for (int go = 0; go < 10; go++)
                {
                    float x = module.Middle + dice.Range(-0.47f, 0.47f) * (module.To - module.From), y = dice.Range(1.75f, 2.55f);
                    if (!wall.Free(x - 0.14f, x + 0.14f, y, y + 0.16f, 0.4f) || !Stick(wall, paper, x, y, number, 0.25f, 0.156f, dice.Range(-1.5f, 1.5f), 0.012f)) continue;
                    Words(x, y, 0.3f, 0.17f);
                    break;
                }
            }
            // The name of the alley at its mouth, high enough to be read over a crowd.
            if (zone.Kind != ZoneKind.Alcove && wall.Length > 1.2f)
                foreach (float x in new[] { wall.From + 0.55f, wall.To - 0.55f })
                {
                    float y = dice.Range(2.62f, 2.95f);
                    if (!dice.Chance(0.4f) || !wall.Free(x - 0.36f, x + 0.36f, y, y + 0.25f, 0.5f) ||
                        !Stick(wall, sheet.Mesh(DressPart.Walls, Paper, wall.At(x, 0f, 0f), DressReach.Middle), x, y, Atlas(512 * dice.Whole(0, 4), 572, 512, 176), 0.66f, 0.227f, 0f, 0.015f, true)) continue;
                    Words(x, y, 0.7f, 0.24f);
                    break;
                }
            // Drain pipes where two houses meet, thin hoses under the air conditioners.
            foreach (DressWall.Module module in wall.Modules)
            {
                float x = module.To - 0.07f;
                if (x > wall.To - 0.3f || x < wall.From + 0.3f || !dice.Chance(0.3f) || !wall.Free(x - 0.07f, x + 0.07f, 0.1f, 3.95f, 0.25f)) continue;
                float front = Mathf.Max(0f, wall.Relief(x - 0.05f, x + 0.05f, 0.1f, 3.9f, out _)) + 0.045f;
                if (front > 0.24f) continue;
                DressMesh mesh = sheet.Mesh(DressPart.Walls, Stuff, wall.At(x, 0f, 0f));
                string skin = dice.Pick(new[] { "ash", "paint_grey", "metal_rust", "concrete" });
                mesh.Bar(wall.At(x, 0.16f, front), wall.At(x, 3.96f, front), 0.04f, 7, skin);
                mesh.Bar(wall.At(x, 0.17f, front), wall.At(x, 0.09f, front + 0.1f), 0.04f, 7, skin);
                for (float y = 0.7f; y < 3.8f; y += 1.05f) mesh.Bar(wall.At(x, y, front), wall.At(x, y + 0.03f, front), 0.048f, 7, "metal_iron");
                sheet.Drains.Add((wall.At(x, 0f, front + 0.1f), wall.Yaw));
            }
            foreach (DressWall.Block cooler in wall.Blocks.Where(b => b.Piece == "Aircon_Outdoor" && b.Low < 6f && b.From > wall.From && b.To < wall.To).ToList())
            {
                // The gate of the coach takes this one away with its wall.
                if (wall.Gate((cooler.From + cooler.To) * 0.5f)) continue;
                float x = 0f, front = 1f;
                // Beside a canopy or a shutter box, not in front of it.
                for (int go = 0; go < 6 && front > 0.2f; go++)
                {
                    x = (cooler.From + cooler.To) * 0.5f + dice.Range(-0.45f, 0.45f);
                    front = Mathf.Max(0.02f, wall.Relief(x - 0.05f, x + 0.05f, 0.2f, 3.9f, out _)) + 0.015f;
                }
                if (front > 0.2f) continue;
                var points = new List<Vector3>();
                for (float y = cooler.Low + 0.05f; y > 0.25f; y -= 0.45f) points.Add(wall.At(x + 0.03f * Mathf.Sin(y * 3f), y, front));
                points.Add(wall.At(x, 0.12f, front + 0.03f));
                sheet.Mesh(DressPart.Walls, Stuff, wall.At(x, 0f, 0f)).Tube(points, 0.009f, 4, dice.Chance(0.5f) ? "ash" : "concrete");
                sheet.Drains.Add((wall.At(x, 0f, front + 0.04f), wall.Yaw));
            }
        }
    }
}
