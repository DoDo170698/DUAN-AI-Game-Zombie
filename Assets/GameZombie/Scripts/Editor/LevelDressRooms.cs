using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GameZombie.Editor
{
    /// <summary>
    /// The rooms behind the doors: somebody cooked, slept and watched television here until last night. The same rules as along the walls outside:
    /// no collider, not more than 0.45 m from the wall. No lamp of its own either: the arcs and the voices look for lamps in the scene.
    /// </summary>
    internal static partial class LevelDressWalls
    {
        private const string Cloth = "Home";

        // A name with + needs the wall from the floor up to 2.2 m, one with ^ only the upper half of it.
        private static readonly (string Name, float Width, int Weight, Action<Spot> Do)[] Kitchen =
        {
            ("stove+", 1.95f, 6, Stove), ("dishes+", 1.6f, 5, Dishes), ("washing", 1.6f, 2, Washing), ("water", 1.5f, 2, Water), ("rice", 1.6f, 2, Rice), ("stools", 0.8f, 2, Stools), ("boxes", 1.5f, 1, Boxes)
        };

        private static readonly (string Name, float Width, int Weight, Action<Spot> Do)[] Living =
        {
            ("tv", 1.25f, 5, Television), ("mat", 2.2f, 3, Bedding), ("clothes+", 1.7f, 5, Clothes), ("desk", 1.2f, 3, Desk), ("shoes", 1.1f, 2, Shoes), ("fan", 0.7f, 2, Fan), ("shelf+", 1.4f, 2, s => Shelves(s, false)), ("water", 1.5f, 1, Water), ("stools", 0.8f, 2, Stools), ("boxes", 1.5f, 2, Boxes), ("rice", 1.6f, 1, Rice)
        };

        /// <summary>What hangs over the things that stand.</summary>
        private static readonly (string Name, float Width, int Weight, Action<Spot> Do)[] Over = { ("photos^", 1.3f, 3, Photos), ("board^", 1.2f, 3, s => Shelf(s, 1.62f, false)) };
        private static readonly (string Name, float Width, int Weight, Action<Spot> Do)[] OverStove = { ("hooks^", 1.4f, 3, s => Hooks(s, 1.98f, 4)), ("board^", 1.2f, 3, s => Shelf(s, 1.62f, true)) };

        private static readonly HashSet<string> s_Told = new HashSet<string>();

        internal static void Inside(DressSite site, string stage, DressSheet sheet)
        {
            s_Told.Clear();
            foreach (Zone zone in site.Zones)
            {
                if (zone.Kind != ZoneKind.Room && zone.Kind != ZoneKind.Hall) continue;
                var dice = new DressDice($"{stage} rooms {zone.Name}");
                var recent = new Queue<string>();
                List<DressWall> walls = site.Walls.Where(w => w.Zone.Name == zone.Name).ToList();
                foreach (DressWall wall in walls)
                {
                    bool tiles = wall.Modules.Any(m => m.Piece == "Wall_Tile_4m");
                    bool Has(string piece) => walls.Any(w => w.Blocks.Any(b => b.Piece == piece));
                    // One set, one fan and one stove for a household.
                    var deck = (tiles ? Kitchen : Living).Where(s => !(s.Name == "tv" && (Has("TV_CRT") || Has("Dress tv")) || s.Name == "fan" && (Has("Fan_Standing") || Has("Dress fan")) || s.Name == "stove+" && (Has("Kitchen_Counter") || Has("Dress stove+")) || s.Name == "mat" && Has("Dress mat"))).ToArray();
                    Stand(site, wall, sheet, dice, recent, 0.92f, deck, DressPart.Rooms);
                    Stand(site, wall, sheet, dice, recent, 0.7f, tiles ? OverStove : Over, DressPart.Rooms);
                    Sockets(wall, sheet, dice);
                }
            }
        }

        /// <summary>The wall itself at this height, in the middle of the scene: plaster and tiles do not stand out equally far.</summary>
        private static DressFrame OnWall(Spot s, float low, float high) =>
            s.Wall.Frame(s.Middle, 0f, Mathf.Clamp(s.Wall.Relief(s.Middle - s.Width * 0.45f, s.Middle + s.Width * 0.45f, low, high, out _), 0f, 0.13f) + 0.004f);

        private static void Pan(Spot s, DressFrame f, float r, float h, string skin)
        {
            s.Mesh.Lathe(f, 11, skin, r * 0.92f, 0f, r, 0.02f, r, h, r * 1.04f, h + 0.006f, r * 0.5f, h + 0.036f, 0.012f, h + 0.04f, 0.017f, h + 0.062f, 0.004f, h + 0.068f);
            foreach (int k in new[] { -1, 1 }) s.Mesh.Bar(f.At(k * (r + 0.012f), h * 0.78f, -0.035f), f.At(k * (r + 0.012f), h * 0.78f, 0.035f), 0.009f, 4, "plastic_black");
        }

        /// <summary>A brick counter with a stove of two rings, the gas under it, pots on it and pans over it.</summary>
        private static void Stove(Spot s)
        {
            foreach (float x in new[] { -0.9f, -0.12f, 0.9f }) s.Mesh.Box(s.F, x, 0f, 0.155f, 0.07f, 0.72f, 0.3f, "concrete");
            s.Mesh.Box(s.F, 0f, 0.72f, 0.16f, 1.88f, 0.055f, 0.32f, "ceramic_white", "ash", true);
            s.Shadow(0f, 0.16f, 1.8f, 0.3f);
            s.Put("Gas_Cylinder", -0.5f, 0f, 0.86f);
            s.Mesh.Box(s.F, -0.48f, 0.775f, 0.16f, 0.62f, 0.075f, 0.27f, "metal_iron", "cloth_black");
            foreach (int k in new[] { -1, 1 })
            {
                DressFrame ring = s.F.Moved(-0.48f + k * 0.155f, 0.85f, 0.16f);
                s.Mesh.Lathe(ring, 8, "cloth_black", 0.075f, 0f, 0.075f, 0.018f, 0.05f, 0.02f);
                s.Mesh.Lathe(s.F.Moved(-0.48f + k * 0.2f, 0.81f, 0.296f).Turned(0f, 90f), 7, "plastic_black", 0.018f, 0f, 0.016f, 0.02f, 0.004f, 0.021f);
                if (s.Dice.Chance(0.8f)) Pan(s, ring.Moved(0f, 0.02f, 0f), s.Dice.Range(0.085f, 0.12f), s.Dice.Range(0.09f, 0.17f), s.Dice.Pick(new[] { "metal_iron", "ash", "ceramic_blue" }));
            }
            // The rice cooker, a board with a knife, the bottles.
            s.Mesh.Lathe(s.F.Moved(0.12f, 0.775f, 0.16f), 13, "ceramic_white", 0.1f, 0f, 0.125f, 0.03f, 0.125f, 0.17f, 0.12f, 0.19f, 0.06f, 0.225f, 0.02f, 0.23f, 0.02f, 0.25f, 0.004f, 0.252f);
            s.Mesh.Box(s.F.Moved(0.42f, 0.775f, 0.17f).Turned(s.Dice.Range(-14f, 14f)), 0f, 0f, 0f, 0.3f, 0.02f, 0.19f, "wood_light");
            s.Mesh.Box(s.F.Moved(0.42f, 0.796f, 0.17f).Turned(s.Dice.Range(20f, 60f)), 0f, 0f, 0f, 0.2f, 0.003f, 0.035f, "metal_iron");
            for (int i = 0; i < 4; i++) Bottle(s, s.F.Moved(0.66f + i * 0.075f, 0.775f, 0.1f + 0.05f * (i & 1)), s.Dice.Range(0.026f, 0.034f), s.Dice.Range(0.17f, 0.27f));
            Hooks(s, 1.62f, 3 + s.Dice.Whole(0, 2));
        }

        private static void Bottle(Spot s, DressFrame f, float r, float h) =>
            s.Mesh.Lathe(f, 7, s.Dice.Pick(new[] { "plastic_green", "wood_dark", "glass", "cloth_red", "plastic_yellow", "ash" }), r, 0f, r, h * 0.62f, r * 0.36f, h * 0.8f, r * 0.36f, h, 0.004f, h);

        /// <summary>Pans and ladles on nails.</summary>
        private static void Hooks(Spot s, float y, int count)
        {
            DressFrame w = OnWall(s, y - 0.5f, y + 0.1f);
            s.Mesh.Box(w, 0f, y, 0.01f, count * 0.3f + 0.1f, 0.05f, 0.018f, "wood_dark", under: true);
            for (int i = 0; i < count; i++)
            {
                float x = (i - (count - 1) * 0.5f) * 0.3f + s.Dice.Range(-0.03f, 0.03f), r = s.Dice.Range(0.09f, 0.13f), low = y - 0.17f - r;
                s.Mesh.Bar(w.At(x, y + 0.01f, 0.03f), w.At(x, low + r * 0.9f, 0.035f), 0.009f, 4, "plastic_black");
                if (s.Dice.Chance(0.7f)) s.Mesh.Lathe(w.Moved(x, low, 0.012f).Turned(0f, 90f), 12, s.Dice.Pick(new[] { "cloth_black", "metal_iron", "ash" }), r * 0.8f, 0f, r, 0.045f, r * 0.96f, 0.047f, r * 0.76f, 0.01f, 0.004f, 0.01f);
                else s.Mesh.Lathe(w.Moved(x, low + r * 0.7f, 0.012f).Turned(0f, 90f), 8, "metal_iron", 0.03f, 0f, 0.045f, 0.03f, 0.04f, 0.03f, 0.004f, 0.006f);
            }
        }

        private static void Dishes(Spot s)
        {
            Shelves(s, true);
            // What did not fit stands under it.
            if (s.Dice.Chance(0.6f)) s.Put("Crate_Bottle", -0.4f);
            else Jug(s, -0.45f, 0.17f);
            Pan(s, s.F.Moved(0.02f, 0f, 0.17f), 0.145f, 0.24f, "metal_iron");
            s.Shadow(0.02f, 0.17f, 0.3f, 0.3f);
            string skin = s.Dice.Pick(new[] { "plastic_red", "plastic_blue", "plastic_green" });
            s.Mesh.Lathe(s.F.Moved(0.42f, 0f, 0.17f), 12, skin, 0.11f, 0f, 0.145f, 0.24f, 0.155f, 0.25f, 0.15f, 0.262f);
            s.Shadow(0.42f, 0.17f, 0.3f, 0.3f);
        }

        /// <summary>Two boards on the wall, full.</summary>
        private static void Shelves(Spot s, bool kitchen)
        {
            Shelf(s, 1.22f, kitchen);
            Shelf(s, 1.66f, kitchen);
        }

        private static void Shelf(Spot s, float y, bool kitchen)
        {
            DressFrame w = OnWall(s, 1.05f, 2.1f);
            float width = s.Width - 0.2f;
            s.Mesh.Box(w, 0f, y, 0.115f, width, 0.022f, 0.22f, "wood_dark", under: true);
            foreach (int k in new[] { -1, 1 }) s.Mesh.Bar(w.At(k * width * 0.4f, y - 0.16f, 0.006f), w.At(k * width * 0.4f, y, 0.19f), 0.009f, 4, "metal_iron");
            for (float x = -width * 0.5f + 0.04f; x < width * 0.5f - 0.15f;)
            {
                float r = s.Dice.Range(0.032f, 0.07f), h = s.Dice.Range(0.09f, 0.2f);
                DressFrame f = w.Moved(x + r, y + 0.022f, 0.115f + s.Dice.Range(-0.02f, 0.02f));
                int kind = s.Dice.Whole(0, kitchen ? 6 : 4);
                if (kind == 0) Bottle(s, f, Mathf.Min(r, 0.035f), h + 0.06f);
                else if (kind == 1) s.Mesh.Lathe(f, 9, s.Dice.Pick(new[] { "metal_iron", "paint_red", "plastic_yellow", "paint_teal", "ash" }), r, 0f, r, h, r * 0.9f, h + 0.004f, 0.004f, h + 0.006f);
                else if (kind == 2) s.Mesh.Box(f.Turned(s.Dice.Range(-8f, 8f)), 0f, 0f, 0f, r * 1.9f, h, s.Dice.Range(0.08f, 0.15f), s.Dice.Pick(new[] { "cardboard", "cloth_blue", "cloth_red", "paint_teal", "plastic_yellow" }));
                else if (kind == 3 && !kitchen)
                    for (int i = 0; i < 5; i++) s.Mesh.Box(f, -r + 0.014f + i * r * 0.42f, 0f, 0f, r * 0.36f, 0.15f + 0.05f * (i * 7 % 3) * 0.5f, 0.13f, s.Dice.Pick(new[] { "cloth_red", "cloth_blue", "canvas", "cloth_green", "wood_dark" }), "ash");
                else
                {
                    // Bowls one in the other.
                    string skin = s.Dice.Pick(new[] { "ceramic_white", "ceramic_blue", "ash" });
                    r = 0.062f;
                    for (int i = s.Dice.Whole(2, 6); i > 0; i--) s.Mesh.Lathe(f.Moved(0f, (i - 1) * 0.02f, 0f), 10, skin, r * 0.5f, 0f, r * 0.85f, 0.025f, r, 0.055f, r * 0.94f, 0.055f, r * 0.6f, 0.012f, 0.004f, 0.01f);
                }
                x += r * 2f + s.Dice.Range(0.01f, 0.08f);
            }
        }

        private static void Rice(Spot s)
        {
            for (int i = 0; i < 2; i++) s.Put("Sack_Rice", -0.35f + i * 0.04f, i * 180f, 0.8f, i * 0.25f, 0.17f);
            float h = 0f;
            for (int i = s.Dice.Whole(1, 4); i > 0; i--)
            {
                s.Mesh.Box(s.F.Moved(0.4f + s.Dice.Range(-0.02f, 0.02f), h, 0.165f).Turned(s.Dice.Range(-3f, 3f)), 0f, 0f, 0f, 0.44f, 0.24f, 0.29f, "cardboard");
                h += 0.242f;
            }
            s.Shadow(0.4f, 0.165f, 0.44f, 0.29f);
        }

        /// <summary>The set still runs in some rooms. There is nothing on but snow.</summary>
        private static void Television(Spot s)
        {
            s.Mesh.Box(s.F, 0f, 0.03f, 0.165f, 1.12f, 0.42f, 0.31f, "wood_dark", "wood_dark");
            foreach (int k in new[] { -1, 1 })
            {
                s.Mesh.Box(s.F, k * 0.275f, 0.06f, 0.325f, 0.5f, 0.34f, 0.012f, "wood_light");
                s.Mesh.Box(s.F, k * 0.06f, 0.22f, 0.334f, 0.014f, 0.06f, 0.012f, "metal_brass");
            }
            s.Shadow(0f, 0.165f, 1.12f, 0.31f);
            const float left = -0.16f;
            s.Mesh.Box(s.F, left, 0.45f, 0.15f, 0.58f, 0.46f, 0.25f, "plastic_black");
            s.Mesh.Box(s.F, left, 0.5f, 0.279f, 0.54f, 0.39f, 0.012f, "ash");
            DressFrame glass = s.F.Moved(left + 0.035f, 0.535f, 0.288f);
            if (s.Dice.Chance(0.5f) && !s.Sheet.Dark) s.Sheet.Mesh(s.Part, "DressWindow", s.F.Origin).Picture(glass, 0f, 0f, 0f, 0.42f, 0.32f, new Rect(856f / 1024f, 1f - 190f / 1024f, 80f / 1024f, 44f / 1024f));
            else s.Mesh.Picture(glass, 0f, 0f, 0f, 0.42f, 0.32f, s.Mesh.Cell("glass", 0.42f, 0.32f));
            foreach (int k in new[] { -1, 1 }) s.Mesh.Bar(s.F.At(left, 0.91f, 0.12f), s.F.At(left + k * s.Dice.Range(0.16f, 0.3f), 1.3f, 0.1f), 0.004f, 3, "metal_iron");
            // The player, films in their sleeves, a flower in a glass.
            s.Mesh.Box(s.F, 0.36f, 0.45f, 0.16f, 0.32f, 0.055f, 0.23f, "ash");
            for (int i = 0; i < 6; i++) s.Mesh.Box(s.F.Moved(0.3f, 0.505f + i * 0.014f, 0.16f).Turned(s.Dice.Range(-9f, 9f)), 0f, 0f, 0f, 0.13f, 0.013f, 0.18f, s.Dice.Pick(new[] { "cloth_red", "cloth_blue", "plastic_yellow", "canvas" }));
            Leaves(s, s.F.Moved(0.46f, 0.505f, 0.14f), 0.03f, 0.24f, 6, 0.12f);
            s.Mesh.Lathe(s.F.Moved(0.46f, 0.505f, 0.14f), 7, "ceramic_blue", 0.03f, 0f, 0.035f, 0.09f, 0.03f, 0.09f);
        }

        /// <summary>A mat on the floor, the pillow and the folded blanket at the wall, a second mat rolled up.</summary>
        private static void Bedding(Spot s)
        {
            Rect cloth = s.Dice.Pick(new[] { LevelDressWires.Home(640, 0, 512, 512), LevelDressWires.Home(1408, 512, 384, 384), LevelDressWires.Home(640, 512, 512, 500) });
            s.Sheet.Mesh(s.Part, Cloth, s.F.Origin).Patch(s.F.At(-0.08f, 0f, 0.56f), 1.86f, 0.92f, s.Wall.Yaw + s.Dice.Range(-3f, 3f), cloth, 0.0085f);
            DressFrame pillow = s.F.Moved(-0.78f, 0.01f, 0.2f).Turned(s.Dice.Range(-14f, 14f));
            string skin = s.Dice.Pick(new[] { "cloth_red", "canvas", "cloth_blue" });
            s.Mesh.Sheet((u, v) => pillow.At((u - 0.5f) * 0.3f, 0.11f * Mathf.Pow(Mathf.Max(0f, 16f * u * (1f - u) * v * (1f - v)), 0.4f), (0.5f - v) * 0.24f), 8, 6, s.Mesh.Cell(skin, 0.3f, 0.3f));
            for (int i = 0; i < 3; i++) s.Mesh.Box(s.F.Moved(0.55f, 0.01f + i * 0.055f, 0.16f).Turned(s.Dice.Range(-4f, 4f)), 0f, 0f, 0f, 0.42f - i * 0.02f, 0.05f, 0.27f - i * 0.02f, s.Dice.Pick(new[] { "cloth_green", "cloth_blue", "canvas", "eggplant" }));
            s.Mesh.Bar(s.F.At(0.98f, 0f, 0.2f), s.F.At(0.94f, 1.45f, 0.07f), 0.052f, 9, "sack");
        }

        /// <summary>Shirts and trousers on nails, sandals under them.</summary>
        private static void Clothes(Spot s)
        {
            const float y = 1.74f;
            DressFrame w = OnWall(s, 0.8f, 1.85f);
            DressMesh cloth = s.Sheet.Mesh(s.Part, Cloth, s.F.Origin);
            s.Mesh.Box(w, 0f, y, 0.012f, 1.5f, 0.07f, 0.02f, "wood_dark", under: true);
            for (float at = -0.64f; at < 0.66f; at += s.Dice.Range(0.21f, 0.33f))
            {
                float x = at, width = s.Dice.Range(0.32f, 0.44f), height = s.Dice.Range(0.62f, 0.98f), fold = s.Dice.Range(0f, 6f);
                s.Mesh.Bar(w.At(x, y + 0.035f, 0.02f), w.At(x, y + 0.03f, 0.075f), 0.006f, 4, "metal_brass");
                if (!s.Dice.Chance(0.82f)) continue;
                bool plain = s.Dice.Chance(0.6f);
                Rect uv = plain ? s.Mesh.Cell(s.Dice.Pick(new[] { "cloth_blue", "cloth_black", "canvas", "cloth_red", "ash", "cloth_green" }), 0.4f, 0.8f) : LevelDressWires.Home(s.Dice.Chance(0.5f) ? 384 : 768, 1024, 384, 384);
                (plain ? s.Mesh : cloth).Sheet((u, v) =>
                {
                    float down = 1f - v, spread = 0.22f + 0.78f * Mathf.Min(1f, down * 2.4f);
                    return w.At(x + (u - 0.5f) * width * spread, y + 0.03f - down * height, 0.06f + 0.035f * down + 0.028f * Mathf.Sin(u * 13f + fold) * Mathf.Min(1f, down * 2f));
                }, 7, 4, uv);
            }
            for (int i = s.Dice.Whole(1, 4); i > 0; i--) Sandals(s, s.F.Moved(-0.55f + i * 0.32f, 0f, 0.17f).Turned(s.Dice.Range(-25f, 25f)));
        }

        private static void Sandals(Spot s, DressFrame f)
        {
            string skin = s.Dice.Pick(new[] { "plastic_blue", "plastic_red", "wood_dark", "plastic_green", "plastic_black" });
            foreach (int k in new[] { -1, 1 })
            {
                DressFrame one = f.Moved(k * 0.06f, 0f, s.Dice.Range(-0.02f, 0.02f)).Turned(s.Dice.Range(-9f, 9f));
                s.Mesh.Box(one, 0f, 0f, 0f, 0.085f, 0.02f, 0.23f, skin, "ash");
                s.Mesh.Bar(one.At(-0.04f, 0.02f, -0.01f), one.At(0f, 0.045f, 0.05f), 0.007f, 4, skin);
                s.Mesh.Bar(one.At(0.04f, 0.02f, -0.01f), one.At(0f, 0.045f, 0.05f), 0.007f, 4, skin);
            }
        }

        private static void Shoes(Spot s)
        {
            foreach (int k in new[] { -1, 1 })
            foreach (float z in new[] { 0.04f, 0.28f }) s.Mesh.Bar(s.F.At(k * 0.46f, 0f, z), s.F.At(k * 0.46f, 0.6f, z), 0.011f, 4, "metal_iron");
            foreach (float y in new[] { 0.1f, 0.34f, 0.58f })
            {
                s.Mesh.Box(s.F, 0f, y, 0.16f, 0.95f, 0.018f, 0.27f, "plywood", under: true);
                for (float x = -0.36f; x < 0.4f; x += 0.21f)
                    if (s.Dice.Chance(0.72f)) Sandals(s, s.F.Moved(x + s.Dice.Range(-0.015f, 0.015f), y + 0.018f, 0.16f).Turned(180f + s.Dice.Range(-6f, 6f)));
            }
            s.Shadow(0f, 0.16f, 0.95f, 0.28f);
        }

        /// <summary>A small table where a child did its homework.</summary>
        private static void Desk(Spot s)
        {
            foreach (int k in new[] { -1, 1 })
            foreach (float z in new[] { 0.04f, 0.29f }) s.Mesh.Bar(s.F.At(k * 0.44f, 0f, z), s.F.At(k * 0.42f, 0.62f, z), 0.014f, 4, "metal_iron");
            s.Mesh.Box(s.F, 0f, 0.62f, 0.165f, 0.98f, 0.025f, 0.32f, "wood_light", under: true);
            s.Shadow(0f, 0.165f, 0.98f, 0.32f);
            for (int i = 0; i < 5; i++) s.Mesh.Box(s.F.Moved(-0.3f, 0.645f + i * 0.017f, 0.16f).Turned(s.Dice.Range(-12f, 12f)), 0f, 0f, 0f, 0.17f, 0.016f, 0.23f, s.Dice.Pick(new[] { "cloth_red", "cloth_blue", "plastic_yellow", "paint_teal", "canvas" }));
            // An open exercise book, a pencil, a thermos and two glasses.
            s.Mesh.Box(s.F.Moved(0.02f, 0.645f, 0.19f).Turned(s.Dice.Range(-15f, 15f)), 0f, 0f, 0f, 0.3f, 0.008f, 0.2f, "cloth_blue", "ceramic_white");
            s.Mesh.Bar(s.F.At(0.05f, 0.658f, 0.16f), s.F.At(0.17f, 0.658f, 0.22f), 0.004f, 4, "plastic_yellow");
            s.Mesh.Lathe(s.F.Moved(0.36f, 0.645f, 0.13f), 10, s.Dice.Pick(new[] { "plastic_red", "paint_teal", "plastic_green" }), 0.055f, 0f, 0.058f, 0.02f, 0.058f, 0.22f, 0.04f, 0.26f, 0.034f, 0.3f, 0.004f, 0.305f);
            foreach (float x in new[] { 0.24f, 0.29f }) s.Mesh.Lathe(s.F.Moved(x, 0.645f, 0.24f - (x - 0.24f)), 7, "glass", 0.022f, 0f, 0.028f, 0.09f, 0.024f, 0.09f, 0.02f, 0.01f);
            Pile(s, 0f, 1, s.Dice.Pick(StoolKinds));
        }

        private static void Fan(Spot s)
        {
            string skin = s.Dice.Pick(new[] { "plastic_blue", "ash", "plastic_green" });
            DressFrame f = s.F.Moved(0f, 0f, 0.165f).Turned(s.Dice.Range(-22f, 22f)), head = f.Moved(0f, 1.02f, 0f).Turned(0f, s.Dice.Range(-10f, 6f));
            s.Mesh.Lathe(f, 12, skin, 0.15f, 0f, 0.15f, 0.028f, 0.035f, 0.05f, 0.015f, 0.06f, 0.015f, 0.94f);
            s.Mesh.Lathe(head.Moved(0f, 0f, -0.1f).Turned(0f, 90f), 9, skin, 0.035f, 0f, 0.06f, 0.02f, 0.06f, 0.085f, 0.02f, 0.1f);
            for (int i = 0; i < 3; i++)
            {
                float turn = i * 120f + s.Dice.Range(0f, 20f);
                DressFrame blade = head.Turned(0f, 0f, turn);
                s.Mesh.Sheet((u, v) => blade.At((u - 0.5f) * (0.05f + 0.1f * v), 0.02f + 0.14f * v, 0.035f + (u - 0.5f) * 0.035f), 1, 2, s.Mesh.Cell(skin == "ash" ? "plastic_blue" : "ash", 0.12f, 0.15f));
            }
            foreach (float r in new[] { 0.19f, 0.125f, 0.055f }) Tyre(s.Mesh, head.Moved(0f, 0f, 0.045f + (0.19f - r) * 0.13f), r, r > 0.18f ? 0.008f : 0.0038f);
            Tyre(s.Mesh, head.Moved(0f, 0f, 0.005f), 0.175f, 0.0028f);
            for (int i = 0; i < 14; i++)
            {
                float a = i * Mathf.PI / 7f, x = Mathf.Cos(a), y = Mathf.Sin(a);
                s.Mesh.Bar(head.At(x * 0.03f, y * 0.03f, 0.066f), head.At(x * 0.19f, y * 0.19f, 0.045f), 0.003f, 3, "metal_iron");
            }
            s.Mesh.Tube(new[] { f.At(0f, 0.02f, -0.1f), f.At(0.12f, 0.012f, -0.12f), f.At(0.3f, 0.01f, -0.1f) }, 0.004f, 3, "cable");
        }

        /// <summary>The family in frames, the clock, the calendar.</summary>
        private static void Photos(Spot s)
        {
            DressFrame w = OnWall(s, 1.4f, 2.15f);
            // One clock and one calendar for a family.
            if (s_Told.Add(s.Wall.Zone.Name)) s.Put("K01_Clock", 0.45f, 0f, 1f, 2.02f);
            else if (s_Told.Add(s.Wall.Zone.Name + " day") && !s.Wall.Blocks.Any(b => b.Piece == "Calendar_Wall")) s.Put("K01_CalendarBloc", 0.45f, 0f, 1f, 1.5f);
            for (int i = 0; i < 4; i++)
            {
                bool wide = s.Dice.Chance(0.4f);
                float fw = wide ? 0.27f : 0.19f, fh = wide ? 0.2f : 0.25f;
                DressFrame f = w.Moved(-0.5f + i % 2 * 0.36f + s.Dice.Range(-0.02f, 0.02f), 1.44f + i / 2 * 0.34f + s.Dice.Range(-0.02f, 0.02f), 0f).Turned(0f, 0f, s.Dice.Range(-2.5f, 2.5f));
                s.Mesh.Box(f, 0f, 0f, 0.009f, fw, fh, 0.018f, s.Dice.Pick(new[] { "wood_dark", "wood_light", "metal_brass" }), under: true);
                s.Mesh.Picture(f, 0f, 0.018f, 0.0186f, fw - 0.036f, fh - 0.036f, s.Mesh.Cell(s.Dice.Pick(new[] { "canvas", "ash", "paint_teal" }), 0.2f, 0.2f));
                // Heads and shoulders; at this size nobody sees more.
                for (int k = wide ? 3 : 1; k > 0; k--)
                {
                    float x = wide ? (k - 2) * 0.065f : 0f, y = wide ? 0.018f : 0.022f, r = wide ? 0.02f : 0.032f;
                    s.Mesh.Picture(f, x, y, 0.0192f, r * 2.9f, r * 2.1f, s.Mesh.Cell(s.Dice.Pick(new[] { "cloth_black", "cloth_blue", "cloth_red" }), 0.1f, 0.1f));
                    s.Mesh.Disc(f.Moved(x, y + r * 2.9f, 0.0194f).Turned(0f, 90f), r, 9, s.Mesh.Cell("cardboard", 0.06f, 0.06f));
                }
            }
        }

        /// <summary>A switch with its wire up to the ceiling, as nobody ever hid them in the wall.</summary>
        private static void Sockets(DressWall wall, DressSheet sheet, DressDice dice)
        {
            for (float at = wall.From + dice.Range(0.35f, 1.5f); at < wall.To - 0.25f; at += dice.Range(2.2f, 4.6f))
            {
                if (!wall.Free(at - 0.09f, at + 0.09f, 1.15f, 2.95f, 0.3f)) continue;
                float front = Mathf.Max(0f, wall.Relief(at - 0.06f, at + 0.06f, 1.1f, 2.9f, out _));
                if (front > 0.1f) continue;
                DressMesh mesh = sheet.Mesh(DressPart.Rooms, Stuff, wall.At(at, 0f, 0f));
                DressFrame w = wall.Frame(at, 0f, front + 0.003f);
                mesh.Box(w, 0f, 1.2f, 0.014f, 0.085f, 0.13f, 0.028f, "ash", under: true);
                mesh.Box(w, 0f, 1.245f, 0.03f, 0.028f, 0.045f, 0.01f, "plastic_black");
                mesh.Bar(w.At(0f, 1.33f, 0.009f), w.At(0f, 2.88f, 0.009f), 0.006f, 4, "cable");
                float end = Mathf.Clamp(at + (dice.Chance(0.5f) ? 1f : -1f) * dice.Range(0.6f, 2f), wall.From + 0.1f, wall.To - 0.1f);
                if (wall.Free(Mathf.Min(at, end), Mathf.Max(at, end), 2.75f, 2.95f, 0.2f)) 
                {
                    mesh.Wire(w.At(0f, 2.88f, 0.009f), wall.At(end, 2.88f, front + 0.012f), 0.035f, 0.006f);
                    mesh.Box(wall.Frame(end, 2.84f, front + 0.003f), 0f, 0f, 0.018f, 0.075f, 0.075f, 0.035f, "ash", under: true);
                }
            }
        }
    }
}
