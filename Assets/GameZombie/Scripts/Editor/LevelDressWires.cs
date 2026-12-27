using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GameZombie.Editor
{
    /// <summary>
    /// What hangs over an alley: bundles of cable from bracket to bracket, boxes, spare coils, lines of washing, tarpaulins and strings of bulbs.
    /// Everything ends higher than 2.6 m, so nothing here can be walked into.
    /// </summary>
    internal static class LevelDressWires
    {
        private const string Stuff = "Swatch", Cloth = "Home", Lit = "GlowWarm";
        /// <summary>The lowest that anything may hang, and how far a balcony and its rail stand out.</summary>
        internal const float Lowest = 2.9f;
        private const float Balcony = 1.36f, Rail = 0.97f;

        private sealed class Post
        {
            public DressWall Wall;
            public float Along;
            public Vector3 Head, Side;
            public bool Pole;
        }

        /// <summary>All walls in one line that look the same way: the side of a street, over all its doors and side alleys.</summary>
        private sealed class Row
        {
            public bool AlongX;
            public float Line;
            public int Facing;
            public List<DressWall> Walls;
            public readonly List<Post> Posts = new List<Post>();
        }

        internal static bool Open(DressSite site, Zone zone) =>
            zone.Kind != ZoneKind.Room && zone.Kind != ZoneKind.Hall && zone.Kind != ZoneKind.Shop && zone.Kind != ZoneKind.Alcove && !Roofed(site, zone);

        private static bool Roofed(DressSite site, Zone zone)
        {
            float x = (zone.X0 + zone.X1) * 0.5f, z = (zone.Z0 + zone.Z1) * 0.5f;
            return site.Taken.Any(t => (t.Piece == "Roof_Tin_4m" || t.Piece == "Ceiling_4m") && t.Min.x < x + 1f && t.Max.x > x - 1f && t.Min.z < z + 1f && t.Max.z > z - 1f && t.Min.y < 6f);
        }

        internal static void Run(DressSite site, string stage, DressSheet sheet)
        {
            var rows = site.Walls.Where(w => Open(site, w.Zone))
                .GroupBy(w => (w.AlongX, Line: Mathf.RoundToInt(w.Line * 10f), w.Facing)).OrderBy(g => g.Key.AlongX).ThenBy(g => g.Key.Line).ThenBy(g => g.Key.Facing)
                .Select(g => new Row { AlongX = g.Key.AlongX, Line = g.First().Line, Facing = g.Key.Facing, Walls = g.OrderBy(w => w.From).ToList() }).ToList();
            var high = site.Taken.Where(t => t.Max.y > Lowest && t.Kind != "Cables" && t.Kind != "Walls").Select(Slim).ToList();
            for (int i = 0; i < rows.Count; i++) Masts(rows[i], sheet, new DressDice($"{stage} masts {i}"));
            for (int i = 0; i < rows.Count; i++) Posts(site, rows[i], sheet, high, new DressDice($"{stage} posts {i}"));
            for (int i = 0; i < rows.Count; i++) Bundles(site, rows[i], sheet, high, new DressDice($"{stage} bundles {i}"));
            for (int i = 0; i < rows.Count; i++)
            for (int k = 0; k < rows.Count; k++)
            {
                Row a = rows[i], b = rows[k];
                float apart = (b.Line - a.Line) * a.Facing;
                if (a.AlongX != b.AlongX || a.Facing != 1 || b.Facing != -1 || apart < 3f || apart > 52f) continue;
                var dice = new DressDice($"{stage} across {i} {k}");
                Across(site, a, b, apart, sheet, high, dice);
                if (apart < 5f) Alley(site, a, b, apart, sheet, high, dice);
            }
            foreach (Zone zone in site.Zones.Where(z => z.Kind != ZoneKind.Alley && Open(site, z))) Web(site, zone, rows, sheet, high, new DressDice($"{stage} web {zone.Name}"));
            for (int i = 0; i < rows.Count; i++)
            {
                var dice = new DressDice($"{stage} sticks {i}");
                Poles(site, rows[i], sheet, high, dice);
                foreach (DressWall wall in rows[i].Walls) Rails(wall, sheet, high, dice);
            }
        }

        /// <summary>The box of an upper storey is mostly air: a balcony ends at its rail, and of a window only the bars stand out here and there.</summary>
        private static DressTaken Slim(DressTaken thing)
        {
            if (thing.Piece == "Upper_Balcony_4m") thing.Max.y = thing.Min.y + 1.3f;
            else if (thing.Piece == "Upper_Window_4m")
            {
                Vector3 front = thing.Origin + thing.Forward.normalized * 0.3f;
                if (thing.Forward.x > 0.5f) thing.Max.x = Mathf.Min(thing.Max.x, front.x); else if (thing.Forward.x < -0.5f) thing.Min.x = Mathf.Max(thing.Min.x, front.x);
                if (thing.Forward.z > 0.5f) thing.Max.z = Mathf.Min(thing.Max.z, front.z); else if (thing.Forward.z < -0.5f) thing.Min.z = Mathf.Max(thing.Min.z, front.z);
            }
            return thing;
        }

        /// <summary>More poles of concrete, where two houses meet. They stand against the wall and reach 0.3 m into the street.</summary>
        private static void Masts(Row row, DressSheet sheet, DressDice dice)
        {
            var there = row.Walls.SelectMany(w => w.Blocks.Where(b => b.Piece == "Pole_Electric" && b.Near < 0.3f).Select(b => (b.From + b.To) * 0.5f)).ToList();
            foreach (DressWall wall in row.Walls)
            foreach (DressWall.Module module in wall.Modules.OrderBy(m => m.From))
            {
                float along = module.To;
                if (along < wall.From + 0.6f || along > wall.To - 0.6f || there.Any(x => Mathf.Abs(x - along) < 15f) || !dice.Chance(0.7f)) continue;
                if (wall.Blocks.Any(b => b.From < along + 0.75f && b.To > along - 0.75f && b.Near < 0.5f && b.Piece != "Upper_Window_4m" && b.Piece != "Upper_Parapet_4m" && b.Kind != "Cables")) continue;
                there.Add(along);
                sheet.Pieces.Add(new DressPiece { Part = DressPart.Overhead, Piece = "Pole_Electric", Position = wall.At(along, 0f, 0.13f), Yaw = wall.Yaw, Scale = Vector3.one, Reach = DressReach.Always });
                wall.Blocks.Add(new DressWall.Block { Piece = "Pole_Electric", Kind = "Lamps", From = along - 0.2f, To = along + 0.2f, Low = 0f, High = 8.5f, Near = 0f, Far = 0.32f });
            }
        }

        // ---- Brackets ----

        private static void Posts(DressSite site, Row row, DressSheet sheet, List<DressTaken> high, DressDice dice)
        {
            float next = float.MinValue;
            foreach (DressWall wall in row.Walls)
            {
                // The poles that stand there already take the first cables.
                foreach (DressWall.Block pole in wall.Blocks.Where(b => b.Piece == "Pole_Electric" && b.Near < 0.3f && b.From >= wall.From - 0.6f && b.To <= wall.To + 0.6f))
                {
                    float along = (pole.From + pole.To) * 0.5f;
                    var post = new Post { Wall = wall, Along = along, Head = wall.At(along, dice.Range(5.6f, 6.2f), 0.42f), Pole = true };
                    row.Posts.Add(post);
                    Crown(wall, post, sheet, dice);
                }
                if (wall.Length < 1.6f) continue;
                next = Mathf.Max(next, wall.From + dice.Range(0.5f, 1.6f));
                while (next < wall.To - 0.5f)
                {
                    float along = next;
                    next += dice.Range(3.4f, 6.2f);
                    if (row.Posts.Any(p => p.Pole && Mathf.Abs(p.Along - along) < 2.4f)) continue;
                    bool balcony = wall.Blocks.Any(b => b.Own && b.Piece == "Upper_Balcony_4m" && b.From < along + 7f && b.To > along - 7f && b.Low < 5f);
                    float reach = balcony ? Balcony + dice.Range(0f, 0.12f) : dice.Range(0.42f, 0.8f), top = wall.TopAt(along);
                    float height = balcony ? dice.Range(4.12f, 5f) : top > 6f ? dice.Range(4.7f, 5.8f) : dice.Range(4.6f, 5.4f);
                    bool found = false;
                    for (int go = 0; go < 9 && !found; go++)
                    {
                        float at = along + (go % 2 == 0 ? 1f : -1f) * (go / 2 + go % 2) * 0.45f;
                        if (at < wall.From + 0.3f || at > wall.To - 0.3f || !Empty(high, wall.At(at, height, reach), 0.16f)) continue;
                        // Nothing in the way of the arm either, but the balcony that carries it.
                        bool on = wall.Blocks.Any(b => b.Own && b.Piece == "Upper_Balcony_4m" && b.From < at + 0.1f && b.To > at - 0.1f && b.Low < 5f);
                        if (!on && !wall.Free(at - 0.12f, at + 0.12f, height - 0.35f, height + 0.05f, reach, 0.12f)) continue;
                        found = true;
                        along = at;
                        var post = new Post { Wall = wall, Along = at, Head = wall.At(at, height, reach) };
                        row.Posts.Add(post);
                        Bracket(wall, post, on, top, height, reach, sheet, dice);
                    }
                }
            }
            row.Posts.Sort((p, q) => p.Along.CompareTo(q.Along));
        }

        private static bool Empty(List<DressTaken> things, Vector3 at, float around)
        {
            foreach (DressTaken t in things)
                if (at.x > t.Min.x - around && at.x < t.Max.x + around && at.y > t.Min.y - around && at.y < t.Max.y + around && at.z > t.Min.z - around && at.z < t.Max.z + around) return false;
            return true;
        }

        private static void Bracket(DressWall wall, Post post, bool onBalcony, float top, float height, float reach, DressSheet sheet, DressDice dice)
        {
            DressMesh mesh = sheet.Mesh(DressPart.Overhead, Stuff, post.Head, DressReach.Middle);
            string steel = dice.Chance(0.6f) ? "metal_rust" : "metal_iron";
            DressFrame f = wall.Frame(post.Along, height, 0f);
            if (onBalcony)
            {
                mesh.Box(f, 0f, -0.1f, reach - 0.03f, 0.07f, 0.2f, 0.06f, steel, under: true);
                // From the rail out to it.
                mesh.Bar(f.At(0f, -0.05f, 0.93f), f.At(0f, -0.05f, reach), 0.016f, 4, steel);
            }
            else
            {
                // A garden wall is lower than the cables: a pipe carries them.
                if (top < height) mesh.Bar(wall.At(post.Along, 2.75f, 0.13f), wall.At(post.Along, height + 0.25f, 0.13f), 0.028f, 6, steel);
                mesh.Bar(f.At(0f, 0f, 0f), f.At(0f, 0f, reach + 0.05f), 0.019f, 4, steel);
                mesh.Bar(f.At(0f, -0.42f, 0.02f), f.At(0f, -0.02f, reach * 0.8f), 0.013f, 4, steel);
            }
            for (int i = 0; i < 3; i++)
                mesh.Lathe(f.Moved(0f, 0.02f, reach - 0.02f - i * 0.11f), 6, "wood_dark", 0.022f, 0f, 0.03f, 0.03f, 0.018f, 0.05f, 0.026f, 0.075f, 0.01f, 0.1f);

            float low = Mathf.Min(3.75f, height - 0.8f);
            // The box of the telephone company, a pipe down to it and a whisk of cables from the bracket.
            if (dice.Chance(0.62f) && wall.Free(post.Along - 0.32f, post.Along + 0.32f, low - 0.65f, low + 0.1f, 0.3f))
            {
                float w = dice.Range(0.26f, 0.42f), h = dice.Range(0.34f, 0.55f), out_ = Mathf.Max(0.02f, wall.Relief(post.Along - 0.25f, post.Along + 0.25f, low - h, low, out _));
                string skin = dice.Pick(new[] { "ash", "rubber", "metal_iron", "ash" });
                mesh.Box(f, 0f, low - h - height, out_ + 0.07f, w, h, 0.14f, skin, under: true);
                mesh.Box(f, 0f, low - h * 0.8f - height, out_ + 0.145f, w * 0.82f, h * 0.7f, 0.012f, skin);
                for (int i = 0; i < 6; i++)
                    Slack(mesh, wall.At(post.Along + dice.Range(-0.4f, 0.4f) * w, low - 0.01f, out_ + 0.07f), post.Head + Vector3.up * dice.Range(-0.1f, 0.02f), dice.Range(0.02f, 0.16f), dice.Range(0.006f, 0.011f), Colour(dice));
                for (int i = 0; i < 4; i++)
                {
                    float to = dice.Range(-1.6f, 1.6f);
                    // Not to the wall that makes room for the coach.
                    if (wall.Gate(post.Along + to)) to = -to;
                    Slack(mesh, wall.At(post.Along + (i - 1.5f) * w * 0.2f, low - h + 0.01f, out_ + 0.07f), wall.At(post.Along + to, dice.Range(2.75f, 3f), out_ + 0.03f), dice.Range(0.05f, 0.25f), 0.007f, Colour(dice));
                }
            }
            if (dice.Chance(0.55f)) Hang(mesh, wall, post.Along + dice.Range(-0.1f, 0.1f), height - dice.Range(0.18f, 0.3f), Mathf.Max(0.2f, reach - dice.Range(0f, 0.25f)), dice);
        }

        /// <summary>Everything that gathers on a pole in thirty years.</summary>
        private static void Crown(DressWall wall, Post post, DressSheet sheet, DressDice dice)
        {
            DressMesh mesh = sheet.Mesh(DressPart.Overhead, Stuff, post.Head, DressReach.Middle);
            for (int i = 0; i < 4; i++)
            {
                float h = 3.1f + i * 0.72f + dice.Range(-0.1f, 0.1f);
                int side = i % 2 == 0 ? 1 : -1;
                if (dice.Chance(0.8f))
                    mesh.Box(wall.Frame(post.Along, h, 0.12f).Turned(side * 90f), 0f, 0f, 0.27f, 0.3f, dice.Range(0.3f, 0.5f), 0.18f, dice.Pick(new[] { "ash", "metal_iron", "rubber" }), under: true);
                Hang(mesh, wall, post.Along + side * dice.Range(0f, 0.2f), h + dice.Range(0.6f, 0.8f), dice.Range(0.3f, 0.42f), dice);
            }
            for (int i = 0; i < 16; i++)
            {
                float a = dice.Range(0f, 6.283f), r = dice.Range(0.16f, 0.24f);
                Vector3 foot = wall.At(post.Along + Mathf.Cos(a) * r, dice.Range(2.9f, 3.6f), 0.05f + Mathf.Abs(Mathf.Sin(a)) * r);
                Slack(mesh, foot, wall.At(post.Along + Mathf.Cos(a + 0.7f) * r, dice.Range(5.2f, 7.2f), 0.05f + Mathf.Abs(Mathf.Sin(a + 0.7f)) * r), dice.Range(0f, 0.08f), dice.Range(0.007f, 0.014f), Colour(dice));
            }
        }

        /// <summary>A bundle on a wall, but not before the words of a sign.</summary>
        private static void Hang(DressMesh mesh, DressWall wall, float along, float height, float front, DressDice dice)
        {
            if (!wall.Blocks.Any(b => b.Piece.Contains("Sign") && b.From < along + 0.45f && b.To > along - 0.45f && b.Low < height && b.High > height - 0.55f && b.Near < front)) Coils(mesh, wall.Frame(along, height, front), dice);
        }

        private static void Coils(DressMesh mesh, DressFrame at, DressDice dice)
        {
            float radius = dice.Range(0.13f, 0.27f);
            mesh.Coil(at.Moved(0f, -radius, 0f).Turned(dice.Range(-50f, 50f), dice.Range(-8f, 8f)), radius, dice.Whole(3, 6), dice.Range(0.007f, 0.012f), dice.Range(0f, 9f));
        }

        // ---- Cables ----

        private static string Colour(DressDice dice)
        {
            float roll = dice.Range(0f, 1f);
            return roll < 0.7f ? "cable" : roll < 0.93f ? "rubber" : roll < 0.985f ? "ash" : "cloth_blue";
        }

        private static void Slack(DressMesh mesh, Vector3 from, Vector3 to, float sag, float radius, string colour, int sides = 3)
        {
            // Never lower than a tall man with his arm up.
            float room = Mathf.Min(from.y, to.y) - Lowest;
            mesh.Wire(from, to, Mathf.Clamp(sag, 0f, Mathf.Max(0.02f, room)), radius, colour, sides);
        }

        private static bool Clear(List<DressTaken> things, Vector3 from, Vector3 to, float sag, float around = 0.05f)
        {
            float length = Vector3.Distance(from, to);
            int steps = Mathf.Clamp(Mathf.CeilToInt(length / 0.5f), 3, 80);
            float skip = 0.35f / Mathf.Max(0.7f, length);
            for (int i = 0; i <= steps; i++)
            {
                float t = Mathf.Lerp(skip, 1f - skip, i / (float)steps);
                if (!Empty(things, DressMesh.Hang(from, to, sag, t), around)) return false;
            }
            return true;
        }

        /// <summary>From bracket to bracket along one side: a thick one that carries, and the thin ones that were tied to it over the years.</summary>
        private static void Bundles(DressSite site, Row row, DressSheet sheet, List<DressTaken> high, DressDice dice)
        {
            for (int i = 0; i + 1 < row.Posts.Count; i++)
            {
                Post a = row.Posts[i], b = row.Posts[i + 1];
                float length = Vector3.Distance(a.Head, b.Head);
                if (length > 16f || length < 1.5f) continue;
                float sag = length * dice.Range(0.03f, 0.055f);
                if (!Clear(high, a.Head, b.Head, sag, 0.1f)) continue;
                Bundle(a.Head, b.Head, sag, dice.Whole(6, 12), sheet, dice);
            }
            foreach (Post post in row.Posts)
            foreach (DressWall.Block thing in post.Wall.Blocks)
            {
                float middle = (thing.From + thing.To) * 0.5f;
                if (Mathf.Abs(middle - post.Along) > 4.5f || thing.Near > 0.4f || thing.High > post.Head.y || thing.High < 1.6f) continue;
                int count = thing.Piece == "Meter_Cluster" || thing.Piece == "St_Meter_Row" ? 4 : thing.Piece == "Aircon_Outdoor" || thing.Kind == "Signs" || thing.Piece.StartsWith("Sign_") || thing.Kind == "Lamps" && thing.Piece != "Pole_Electric" ? 1 : 0;
                for (int n = 0; n < count; n++)
                {
                    Vector3 end = post.Wall.At(middle + dice.Range(-0.3f, 0.3f) * (thing.To - thing.From), thing.High - 0.04f, Mathf.Clamp(thing.Near + 0.1f, 0.06f, 0.3f));
                    // Close to the wall it may hang lower: nobody walks there.
                    sheet.Mesh(DressPart.Overhead, Stuff, post.Head, DressReach.Middle).Wire(post.Head + Vector3.up * dice.Range(-0.1f, 0.1f), end, dice.Range(0.05f, 0.3f), dice.Range(0.006f, 0.01f), Colour(dice));
                }
            }
        }

        private static void Bundle(Vector3 from, Vector3 to, float sag, int count, DressSheet sheet, DressDice dice)
        {
            Vector3 middle = (from + to) * 0.5f, along = to - from;
            Vector3 side = new Vector3(-along.z, 0f, along.x).normalized;
            DressMesh mesh = sheet.Mesh(DressPart.Overhead, Stuff, middle, DressReach.Always);
            float length = along.magnitude;
            int steps = Mathf.Clamp(Mathf.CeilToInt(length / 1.1f), 5, 16);
            float thick = dice.Range(0.02f, 0.032f);
            var points = new Vector3[steps + 1];
            for (int i = 0; i <= steps; i++) points[i] = DressMesh.Hang(from, to, sag, i / (float)steps);
            mesh.Tube(points, thick, 5, "cable");
            for (int n = 0; n < count; n++)
            {
                // Held together at the ties, loose between them.
                float x = dice.Range(-0.13f, 0.13f), y = dice.Range(-0.16f, 0.12f), more = sag + (dice.Chance(0.25f) ? dice.Range(0.12f, 0.5f) : dice.Range(-0.03f, 0.1f)), wave = dice.Range(0f, 6.28f);
                float room = Mathf.Min(from.y, to.y) - 0.2f - Lowest;
                more = Mathf.Min(more, Mathf.Max(0f, room));
                for (int i = 0; i <= steps; i++)
                {
                    float t = i / (float)steps, tie = 0.35f + 0.65f * Mathf.Abs(Mathf.Sin(t * length * 1.05f + wave));
                    points[i] = DressMesh.Hang(from, to, more, t) + side * (x * tie) + Vector3.up * (y * tie);
                }
                mesh.Tube(points, dice.Range(0.006f, 0.0125f), 3, Colour(dice));
            }
            DressMesh near = sheet.Mesh(DressPart.Overhead, Stuff, middle, DressReach.Middle);
            float yaw = Mathf.Atan2(along.x, along.z) * Mathf.Rad2Deg;
            for (float at = dice.Range(0.8f, 1.6f); at < length - 0.6f; at += dice.Range(1.5f, 2.6f))
            {
                Vector3 spot = DressMesh.Hang(from, to, sag, at / length);
                near.Bar(spot - along * (0.03f / length), spot + along * (0.03f / length), thick + 0.022f, 5, "plastic_black");
                if (dice.Chance(0.2f))
                {
                    // A closure where the cables were joined: a black bottle that hangs along the bundle.
                    var f = new DressFrame(spot + Vector3.down * 0.13f - along * (0.2f / length), yaw).Turned(0f, 90f);
                    near.Lathe(f, 7, "plastic_black", 0.02f, 0f, 0.06f, 0.03f, 0.062f, 0.3f, 0.05f, 0.4f, 0.015f, 0.42f);
                }
                else if (dice.Chance(0.16f)) Coils(near, new DressFrame(spot, yaw + 90f), dice);
            }
        }

        /// <summary>From one side of the street to the other.</summary>
        private static void Across(DressSite site, Row a, Row b, float apart, DressSheet sheet, List<DressTaken> high, DressDice dice)
        {
            float every = apart < 5f ? 1f : apart < 12f ? 0.75f : 0.5f;
            foreach (Post from in a.Posts)
            {
                foreach (Post to in b.Posts.Where(p => Mathf.Abs(p.Along - from.Along) < Mathf.Max(5f, apart * 0.45f)).OrderBy(p => Mathf.Abs(p.Along - from.Along)).Take(2))
                {
                    if (!dice.Chance(every)) continue;
                    if (site.ZoneAt((from.Head + to.Head) * 0.5f) == null) continue;
                    float sag = Mathf.Min(Mathf.Min(from.Head.y, to.Head.y) - 3.3f, apart * dice.Range(0.03f, 0.05f));
                    if (sag < 0f || !Clear(high, from.Head, to.Head, sag)) continue;
                    if (apart > 5f) Bundle(from.Head, to.Head, sag, dice.Whole(3, 7), sheet, dice);
                    else
                    {
                        DressMesh mesh = sheet.Mesh(DressPart.Overhead, Stuff, (from.Head + to.Head) * 0.5f, DressReach.Always);
                        for (int n = dice.Whole(3, 7); n > 0; n--)
                            Slack(mesh, from.Head + Vector3.up * dice.Range(-0.12f, 0.1f), to.Head + Vector3.up * dice.Range(-0.12f, 0.1f), sag + dice.Range(-0.05f, 0.35f), dice.Range(0.006f, 0.014f), Colour(dice));
                    }
                }
                // To the houses on the other side.
                for (int n = dice.Whole(1, 4); n > 0 && apart < 12f; n--)
                {
                    float along = from.Along + dice.Range(-5f, 5f);
                    DressWall wall = b.Walls.FirstOrDefault(w => w.From + 0.2f < along && w.To - 0.2f > along);
                    if (wall == null) continue;
                    Vector3 end = wall.At(along, dice.Range(4.1f, wall.TopAt(along) > 6f ? 6f : 4.15f), 0.08f);
                    float sag = dice.Range(0.1f, 0.3f);
                    if (Clear(high, from.Head, end, sag)) Slack(sheet.Mesh(DressPart.Overhead, Stuff, (from.Head + end) * 0.5f, DressReach.Always), from.Head, end, sag, dice.Range(0.006f, 0.011f), Colour(dice));
                }
            }
        }

        // ---- Between the houses of a narrow alley ----

        private static void Alley(DressSite site, Row a, Row b, float apart, DressSheet sheet, List<DressTaken> high, DressDice dice)
        {
            float from = Mathf.Max(a.Walls[0].From, b.Walls[0].From), to = Mathf.Min(a.Walls[a.Walls.Count - 1].To, b.Walls[b.Walls.Count - 1].To);
            int turn = dice.Whole(0, 4);
            for (float wish = from + dice.Range(1.5f, 3f); wish < to - 1f; wish += dice.Range(2.4f, 4.2f), turn++)
            for (int go = 0; go < 7; go++)
            {
                float along = wish + (go % 2 == 0 ? 0.45f : -0.45f) * ((go + 1) / 2);
                DressWall left = a.Walls.FirstOrDefault(w => w.From + 0.2f < along && w.To - 0.2f > along), right = b.Walls.FirstOrDefault(w => w.From + 0.2f < along && w.To - 0.2f > along);
                if (left == null || right == null || site.ZoneAt((left.At(along, 0f, 0f) + right.At(along, 0f, 0f)) * 0.5f) == null) continue;
                if (turn % 5 == 1 ? Bulbs(left, right, along, sheet, high, dice) : turn % 5 == 3 ? Tarpaulin(site, left, right, along, apart, sheet, high, dice) : Washing(left, right, along, apart, sheet, high, dice)) break;
            }
        }

        private static bool Washing(DressWall left, DressWall right, float along, float apart, DressSheet sheet, List<DressTaken> high, DressDice dice)
        {
            float top = Mathf.Min(left.TopAt(along), right.TopAt(along));
            float height = top > 9.5f && dice.Chance(0.4f) ? dice.Range(8.5f, 9.3f) : top > 6f ? dice.Range(5.35f, 6.4f) : 4.05f;
            Vector3 a = left.At(along, height, 0.05f), b = right.At(along + dice.Range(-0.6f, 0.6f), height + (top > 6f ? dice.Range(-0.3f, 0.3f) : 0f), 0.05f);
            const float sag = 0.16f;
            // The clothes hang almost a metre below the line, and they need room to the sides.
            if (!Clear(high, a, b, sag + 0.05f, 0.12f) || !Clear(high, a + Vector3.down * 0.6f, b + Vector3.down * 0.6f, sag, 0.2f)) return false;
            Vector3 middle = (a + b) * 0.5f;
            sheet.Mesh(DressPart.Overhead, Stuff, middle, DressReach.Middle).Wire(a, b, sag, 0.007f, dice.Chance(0.5f) ? "cloth_blue" : "ash");
            Hangings(a, b, sag, sheet, dice, 0.55f, apart - 0.35f);
            return true;
        }

        /// <summary>Shirts, trousers, towels and a sheet on a line, one next to the other with gaps.</summary>
        private static void Hangings(Vector3 a, Vector3 b, float sag, DressSheet sheet, DressDice dice, float from, float to)
        {
            Vector3 along = b - a;
            float length = along.magnitude;
            DressMesh cloth = sheet.Mesh(DressPart.Overhead, Cloth, (a + b) * 0.5f, DressReach.Middle), plain = sheet.Mesh(DressPart.Overhead, Stuff, (a + b) * 0.5f, DressReach.Middle);
            float yaw = Mathf.Atan2(-along.z, along.x) * Mathf.Rad2Deg, wind = dice.Range(-0.12f, 0.12f);
            for (float at = from + dice.Range(0f, 0.3f); at < to - 0.3f;)
            {
                int kind = dice.Whole(0, 6);
                float width = kind < 3 ? 0.5f : kind == 3 ? 0.36f : kind == 4 ? 0.48f : 1.05f;
                if (at + width > to) break;
                Vector3 spot = DressMesh.Hang(a, b, sag, (at + width * 0.5f) / length);
                var f = new DressFrame(spot, yaw);
                float turn = dice.Range(-9f, 9f), sway = wind + dice.Range(-0.05f, 0.05f), wave = dice.Range(0f, 6f);
                f = f.Turned(turn);
                bool flat = dice.Chance(0.55f);
                DressMesh mesh = flat ? plain : cloth;
                string colour = dice.Pick(new[] { "cloth_red", "cloth_blue", "cloth_green", "canvas", "cloth_black", "ash", "eggplant" });
                Rect Uv(Rect picture, float w, float h) => flat ? plain.Cell(colour, w, h) : picture;
                if (kind < 3)
                {
                    Rect uv = Uv(dice.Pick(Shirts), 0.46f, 0.6f);
                    Hang(mesh, f, 0f, 0f, 0.44f, 0.62f, uv, sway, wave);
                    // Sleeves hang from the shoulders outwards.
                    foreach (int s in new[] { -1, 1 })
                    {
                        float x = s * 0.21f;
                        mesh.Sheet((u, v) => f.At(x + s * ((s > 0 ? u : 1f - u) * 0.15f), -0.02f - (1f - v) * 0.21f - (s > 0 ? u : 1f - u) * 0.1f, sway * 0.1f + 0.015f * s), 1, 1, Part(uv, 0.1f, 0.6f, 0.4f, 0.35f));
                    }
                }
                else if (kind == 3)
                {
                    Rect uv = flat ? plain.Cell(dice.Pick(new[] { "cloth_blue", "cloth_black", "canvas", "ash" }), 0.4f, 0.9f) : Jeans;
                    Hang(mesh, f, 0f, 0f, 0.36f, 0.26f, Part(uv, 0f, 0.7f, 1f, 0.3f), sway * 0.3f, wave);
                    foreach (int s in new[] { -1, 1 }) Hang(mesh, f.Moved(0f, -0.25f, sway * 0.08f), s * 0.095f, 0f, 0.17f, dice.Range(0.55f, 0.62f), Part(uv, s > 0 ? 0.5f : 0f, 0f, 0.5f, 0.7f), sway, wave + s);
                }
                else if (kind == 4) Hang(mesh, f, 0f, 0f, 0.46f, dice.Range(0.6f, 0.8f), Uv(Towel, 0.45f, 0.45f), sway, wave);
                else Hang(cloth, f, 0f, 0f, 1.02f, dice.Range(0.85f, 1f), dice.Pick(Sheets), sway * 0.8f, wave);
                // Two pegs.
                foreach (int s in new[] { -1, 1 }) plain.Box(f, s * width * 0.32f, -0.03f, 0f, 0.012f, 0.06f, 0.025f, dice.Pick(new[] { "plastic_red", "plastic_green", "plastic_yellow" }));
                at += width + dice.Range(0.04f, 0.3f);
            }
        }

        private static void Hang(DressMesh mesh, DressFrame f, float x, float y, float width, float height, Rect uv, float sway, float wave) =>
            mesh.Sheet((u, v) =>
            {
                float down = 1f - v;
                return f.At(x + (u - 0.5f) * width * (1f - 0.06f * down), y - down * height, sway * down * down + 0.028f * Mathf.Sin(u * 9f + wave) * (0.25f + down));
            }, 5, 3, uv);

        private static Rect Part(Rect whole, float x, float y, float w, float h) => new Rect(whole.x + whole.width * x, whole.y + whole.height * y, whole.width * w, whole.height * h);

        /// <summary>A piece of the atlas of the homes, given as in the picture: pixels of 2048 from the upper left.</summary>
        internal static Rect Home(float x, float y, float w, float h) => new Rect((x + 4f) / 2048f, 1f - (y + h - 4f) / 2048f, (w - 8f) / 2048f, (h - 8f) / 2048f);

        private static readonly Rect[] Shirts = { Home(384, 1024, 384, 384), Home(768, 1024, 384, 384), Home(384, 1024, 384, 384) };
        private static readonly Rect[] Sheets = { Home(640, 0, 512, 512), Home(1408, 512, 384, 384), Home(640, 512, 512, 500) };
        private static readonly Rect Jeans = Home(1152, 1024, 384, 384), Towel = Home(640, 256, 384, 384);

        /// <summary>Bulbs on a wire. One in four has burnt out.</summary>
        private static bool Bulbs(DressWall left, DressWall right, float along, DressSheet sheet, List<DressTaken> high, DressDice dice)
        {
            float height = dice.Range(3.55f, 3.95f);
            Vector3 a = left.At(along - dice.Range(0.4f, 1.4f), height, 0.12f), b = right.At(along + dice.Range(0.4f, 1.4f), height + dice.Range(-0.15f, 0.15f), 0.12f);
            if (!Clear(high, a, b, 0.3f, 0.12f)) return false;
            String(a, b, 0.3f, sheet, dice);
            return true;
        }

        internal static void String(Vector3 a, Vector3 b, float sag, DressSheet sheet, DressDice dice)
        {
            float length = Vector3.Distance(a, b);
            Vector3 middle = (a + b) * 0.5f;
            DressMesh mesh = sheet.Mesh(DressPart.Overhead, Stuff, middle, DressReach.Middle), lit = sheet.Mesh(DressPart.Overhead, Lit, middle, DressReach.Always);
            mesh.Wire(a, b, sag, 0.008f);
            for (float at = 0.35f; at < length - 0.2f; at += 0.52f)
            {
                var f = new DressFrame(DressMesh.Hang(a, b, sag, at / length), dice.Range(0f, 90f));
                mesh.Lathe(f.Moved(0f, -0.055f, 0f), 5, "plastic_black", 0.014f, 0f, 0.014f, 0.06f);
                if (dice.Chance(0.75f)) lit.Lathe(f.Moved(0f, -0.12f, 0f), 6, "lamp_off", 0.004f, 0f, 0.026f, 0.018f, 0.028f, 0.038f, 0.012f, 0.066f);
                else mesh.Lathe(f.Moved(0f, -0.12f, 0f), 6, "lamp_off", 0.004f, 0f, 0.026f, 0.018f, 0.028f, 0.038f, 0.012f, 0.066f);
            }
        }

        /// <summary>A sheet of plastic tied across the alley against the rain.</summary>
        private static bool Tarpaulin(DressSite site, DressWall left, DressWall right, float along, float apart, DressSheet sheet, List<DressTaken> high, DressDice dice)
        {
            float half = dice.Range(1.1f, 1.6f), h = dice.Range(3.5f, 3.85f), tilt = dice.Range(-0.22f, 0.22f), sag = dice.Range(0.18f, 0.34f);
            Vector3 a0 = left.At(along - half, h - 0.1f, 0.1f), a1 = left.At(along + half, h + 0.05f, 0.1f), b0 = right.At(along - half, h + tilt, 0.1f), b1 = right.At(along + half, h + tilt + 0.1f, 0.1f);
            Vector3 middle = (a0 + a1 + b0 + b1) * 0.25f;
            Vector3 min = Vector3.Min(Vector3.Min(a0, a1), Vector3.Min(b0, b1)) - new Vector3(0.1f, sag + 0.2f, 0.1f), max = Vector3.Max(Vector3.Max(a0, a1), Vector3.Max(b0, b1)) + new Vector3(0.1f, 0.1f, 0.1f);
            if (left.From > along - half || right.From > along - half || left.To < along + half || right.To < along + half || site.Kept(middle, half + 1f)) return false;
            // It would hide a sign, and a lamp under or over it would light it from the wrong side.
            if (site.Hits(min, max, t => t.Kind != "Walls" && t.Kind != "Cables" && t.Kind != "Solid" && t.Kind != "Upper")) return false;
            if (site.Taken.Any(t => t.Kind == "Lamps" && Mathf.Abs((t.Min.x + t.Max.x) * 0.5f - middle.x) < 2.4f && Mathf.Abs((t.Min.z + t.Max.z) * 0.5f - middle.z) < 2.4f)) return false;
            string colour = dice.Pick(new[] { "plastic_blue", "plastic_blue", "canvas", "plastic_green", "cloth_blue", "plastic_orange" });
            DressMesh mesh = sheet.Mesh(DressPart.Overhead, Stuff, middle, DressReach.Middle);
            float wave = dice.Range(0f, 6f), inset = 0.16f;
            Rect uv = mesh.Cell(colour, 0.45f, 0.45f);
            Vector3 Spot(float u, float v)
            {
                float x = Mathf.Lerp(inset / apart, 1f - inset / apart, u);
                Vector3 low = Vector3.LerpUnclamped(a0, b0, x), up = Vector3.LerpUnclamped(a1, b1, x);
                float hang = sag * 4f * (u * (1f - u) * 0.7f + v * (1f - v) * 0.3f) + 0.02f * Mathf.Sin(u * 14f + wave) * Mathf.Sin(v * 7f + wave);
                return Vector3.LerpUnclamped(low, up, v) + Vector3.down * hang;
            }
            mesh.Sheet(Spot, 8, 6, uv);
            foreach ((Vector3 corner, float u, float v) in new[] { (a0, 0f, 0f), (a1, 0f, 1f), (b0, 1f, 0f), (b1, 1f, 1f) }) mesh.Bar(Spot(u, v), corner + (corner - middle).normalized * 0.02f, 0.006f, 3, "ash");
            return true;
        }

        // ---- Along the houses of a wide street ----

        /// <summary>From anywhere to anywhere over a square: what every owner strung for himself, and a few strings of bulbs.</summary>
        private static void Web(DressSite site, Zone zone, List<Row> rows, DressSheet sheet, List<DressTaken> high, DressDice dice)
        {
            List<(Post Post, Row Row)> posts = rows.SelectMany(r => r.Posts.Where(p => p.Wall.Zone.Name == zone.Name).Select(p => (p, r))).ToList();
            if (posts.Count < 2) return;
            int wanted = Mathf.Clamp(Mathf.RoundToInt((zone.X1 - zone.X0) * (zone.Z1 - zone.Z0) / 22f), 5, 34), strings = Mathf.Max(1, wanted / 5);
            for (int go = 0; go < wanted * 9 && wanted > 0; go++)
            {
                (Post Post, Row Row) a = dice.Pick(posts), b = dice.Pick(posts);
                float length = Vector3.Distance(a.Post.Head, b.Post.Head);
                if (a.Row == b.Row || length < 4.5f || length > 27f) continue;
                Vector3 from = a.Post.Head + Vector3.up * dice.Range(-0.15f, 0.25f), to = b.Post.Head + Vector3.up * dice.Range(-0.15f, 0.25f);
                float sag = Mathf.Min(length * dice.Range(0.025f, 0.05f), Mathf.Min(from.y, to.y) - 3.4f);
                if (sag < 0.05f || !Clear(high, from, to, sag)) continue;
                wanted--;
                if (strings > 0 && length < 20f) { strings--; String(from, to, sag, sheet, dice); }
                else Bundle(from, to, sag, dice.Whole(2, 6), sheet, dice);
            }
        }

        /// <summary>Washing over the rail of a balcony, on the side of the street.</summary>
        private static void Rails(DressWall wall, DressSheet sheet, List<DressTaken> high, DressDice dice)
        {
            foreach (DressWall.Block balcony in wall.Blocks.Where(b => b.Own && b.Piece == "Upper_Balcony_4m" && b.Low < 8f && b.From > wall.From - 0.2f && b.To < wall.To + 0.2f).ToList())
            {
                if (!dice.Chance(0.42f)) continue;
                float height = balcony.Low + 1.12f, middle = (balcony.From + balcony.To) * 0.5f, half = dice.Range(0.9f, 1.6f), shift = dice.Range(-0.3f, 0.3f);
                Vector3 a = wall.At(middle - half + shift, height, Rail), b = wall.At(middle + half + shift, height, Rail);
                if (sheet.Pieces.Any(p => p.Piece == "Pole_Electric" && Vector3.Distance(new Vector3(p.Position.x, a.y, p.Position.z), (a + b) * 0.5f) < half + 0.5f)) continue;
                sheet.Mesh(DressPart.Overhead, Stuff, a, DressReach.Middle).Bar(a, b, 0.012f, 4, "metal_iron");
                Hangings(a, b, 0f, sheet, dice, 0.05f, half * 2f - 0.05f);
            }
        }

        /// <summary>Bamboo poles with washing that stick out of the upper windows.</summary>
        private static void Poles(DressSite site, Row row, DressSheet sheet, List<DressTaken> high, DressDice dice)
        {
            foreach (DressWall wall in row.Walls)
            for (float along = wall.From + dice.Range(1.5f, 6f); along < wall.To - 1f; along += dice.Range(6f, 12f))
            {
                if (wall.TopAt(along) < 6.8f || wall.Blocks.Any(b => b.Own && b.Piece == "Upper_Balcony_4m" && b.From < along + 0.8f && b.To > along - 0.8f && b.Low < 5f)) continue;
                float height = dice.Range(4.55f, 5f), reach = dice.Range(1.7f, 2.1f);
                Vector3 a = wall.At(along, height, 0.04f), b = wall.At(along + dice.Range(-0.4f, 0.4f), height + 0.4f, reach);
                if (!Clear(high, a, b, 0f, 0.12f) || !Clear(high, a + Vector3.down * 0.6f, b + Vector3.down * 0.6f, 0f, 0.2f)) continue;
                sheet.Mesh(DressPart.Overhead, Stuff, a, DressReach.Middle).Bar(a, b, 0.016f, 5, dice.Chance(0.6f) ? "wood_light" : "metal_iron");
                Hangings(a, b, 0f, sheet, dice, 0.3f, reach);
            }
        }
    }
}
