using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GameZombie.Editor
{
    /// <summary>One scene of the first dressing, as it stood along its wall before there was a library.</summary>
    internal sealed class DressStood
    {
        public DressWall Wall;
        public string Name;
        public float From, To, Low, High;
        /// <summary>What it shows to somebody in the street, in square metres.</summary>
        public float Mass;
        /// <summary>Its own pieces and meshes, and nothing else.</summary>
        public DressSheet Sheet;
        /// <summary>It stands again, or something at least as large does.</summary>
        public bool Done;
        /// <summary>The library may try to do better in this place.</summary>
        public bool Offered;

        public bool Over(float from, float to, float low = 0f, float high = 9f) => !Done && From < to && To > from && Low < high && High > low;
    }

    /// <summary>
    /// What the library has to leave behind: no street may be emptier than it was without it. The first dressing is laid out once more, on paper. Its motorbikes come first of
    /// all and stay where they were, every street has a few of them, and every other scene stands again unless something as large takes its place.
    /// </summary>
    internal static partial class LevelDressWalls
    {
        /// <summary>One motorbike for so many metres of a street, and what one of them shows, in square metres.</summary>
        private const float Apiece = 7f, BikeMass = 1.5f;
        /// <summary>What lies on the ground and is no higher than this, like paper, is in nobody's way.</summary>
        private const float Sole = 0.05f;
        /// <summary>From here on an area is a square, where one looks around from the middle.</summary>
        private const float Square = 14f;
        /// <summary>A new scene has to show more than the old one, because one looks along a wall and not straight at it.</summary>
        private const float AsLarge = 1.25f;

        /// <summary>Lays out the scenes of the first dressing and takes them away again, all but the motorbikes. It has the same dice, so everything falls as it did then.</summary>
        internal static void Remember(DressSite site, string stage, DressSheet sheet)
        {
            site.Stood.Clear();
            if (HqStock.Empty) return;
            int[] blocks = site.Walls.Select(w => w.Blocks.Count).ToArray();
            Run(site, stage, new DressSheet { Dark = sheet.Dark }, site.Stood);
            for (int i = 0; i < blocks.Length; i++) site.Walls[i].Blocks.RemoveRange(blocks[i], site.Walls[i].Blocks.Count - blocks[i]);
            // Nothing else says as quickly which country this is, so nothing may take their walls.
            foreach (DressStood old in site.Stood.Where(o => o.Name.StartsWith("bi", StringComparison.Ordinal))) Back(site, sheet, old);
        }

        /// <summary>An old scene stands again where it stood. False if something is there now.</summary>
        private static bool Back(DressSite site, DressSheet sheet, DressStood old)
        {
            old.Done = true;
            // The folded plants of the kit go when there are real ones.
            if (site.Green && old.Name == "plants" || !old.Wall.Free(old.From, old.To, old.Low, old.High, 0.6f)) return false;
            sheet.Add(old.Sheet);
            Occupy(site, old.Wall, old.Name, old.From, old.To, old.Low, old.High);
            return true;
        }

        /// <summary>From now on this stretch of wall is taken, also for the clusters at the end of a stall close by.</summary>
        private static void Occupy(DressSite site, DressWall wall, string name, float from, float to, float low, float high)
        {
            Vector3 a = wall.At(from, low, 0f), b = wall.At(to, high, Farthest);
            site.Occupy("Dress " + name, "Dress", Vector3.Min(a, b), Vector3.Max(a, b));
        }

        private static bool Rolls(string piece) => Motorbikes.Contains(piece) || piece == "Motorbike_Covered" || piece == "Hq_MotorbikeCub" || piece == "Hq_ScooterOld";

        /// <summary>From where somebody looks along a street, which way, and how far a motorbike is large enough to be noticed: from both of its ends, and in a square from its middle to all sides.</summary>
        private static (Vector3 Eye, Vector3 Way, float Far)[] Looks(Zone zone)
        {
            Vector3 way = zone.Size.x > zone.Size.z ? Vector3.right : Vector3.forward, middle = new Vector3((zone.X0 + zone.X1) * 0.5f, 1.5f, (zone.Z0 + zone.Z1) * 0.5f);
            float half = Mathf.Max(zone.Size.x, zone.Size.z) * 0.5f - 0.8f;
            var looks = new List<(Vector3, Vector3, float)> { (middle - way * half, way, 17f), (middle + way * half, -way, 17f) };
            if (Mathf.Min(zone.Size.x, zone.Size.z) > Square) looks.AddRange(new[] { Vector3.right, Vector3.left, Vector3.forward, Vector3.back }.Select(side => (middle, side, half + 4f)));
            return looks.ToArray();
        }

        /// <summary>Does a motorbike at this spot show from there?</summary>
        /// <param name="high">Walls, stalls, clusters: whatever may stand between.</param>
        private static bool Shows((Vector3 Eye, Vector3 Way, float Far) look, Vector3 spot, List<(Vector3 Min, Vector3 Max)> high)
        {
            Vector3 to = new Vector3(spot.x, 0.6f, spot.z) - look.Eye;
            float ahead = Vector3.Dot(to, look.Way);
            if (ahead < 1.5f || ahead > look.Far || Flat(to - look.Way * ahead) > ahead * 0.95f) return false;
            foreach ((Vector3 min, Vector3 max) in high)
            {
                // A bike that has a box itself, or stands in the shade of something.
                if (spot.x > min.x - 0.3f && spot.x < max.x + 0.3f && spot.z > min.z - 0.3f && spot.z < max.z + 0.3f) continue;
                float enter = 0f, leave = 1f;
                for (int axis = 0; axis < 3 && enter < leave; axis++)
                {
                    float d = to[axis], a = min[axis] - look.Eye[axis], b = max[axis] - look.Eye[axis];
                    if (Mathf.Abs(d) < 1e-4f)
                    {
                        if (a > 0f || b < 0f) leave = -1f;
                        continue;
                    }
                    enter = Mathf.Max(enter, Mathf.Min(a / d, b / d));
                    leave = Mathf.Min(leave, Mathf.Max(a / d, b / d));
                }
                if (enter < leave) return false;
            }
            return true;
        }

        /// <summary>More motorbikes where a street has too few of them, before the small scenes come.</summary>
        internal static void Park(DressSite site, string stage, DressSheet sheet) => Park(site, stage, sheet, false);

        /// <param name="first">Before the clusters have taken the walls: only so many that whoever looks down a street sees two at least.</param>
        private static void Park(DressSite site, string stage, DressSheet sheet, bool first)
        {
            if (HqStock.Empty) return;
            Vector3[] lamps = site.Taken.Where(t => t.Kind == "Lamps").Select(t => t.Origin).ToArray();
            bool Airy(string piece) => piece.StartsWith("Canopy_", StringComparison.Ordinal) || piece == "Umbrella_Market" || piece == "St_Parasol";
            List<(Vector3 Min, Vector3 Max)> high = site.Taken.Where(t => (t.Kind == "Walls" || t.Kind == "Solid" && t.Group == null || t.Kind == "Bulk" || t.Kind == "Props" || t.Kind == "Street") && t.Max.y > 0.7f && t.Min.y < 0.5f && !Airy(t.Piece)).Select(t => (t.Min, t.Max)).ToList();
            List<Vector3> all = site.Old.Where(o => Rolls(o.Piece)).Select(o => o.Origin).Concat(sheet.Pieces.Where(p => Rolls(p.Piece)).Select(p => p.Position)).ToList();
            foreach (Zone zone in site.Zones.Where(z => Outside(z) && z.Kind != ZoneKind.Alcove))
            {
                var dice = new DressDice($"{stage} park {zone.Name}{(first ? " first" : "")}");
                List<Vector3> bikes = all.Where(p => zone.Contains(p.x, p.z)).ToList();
                List<DressWall> walls = site.Walls.Where(w => w.Zone.Name == zone.Name).ToList();
                (Vector3 Eye, Vector3 Way, float Far)[] looks = Looks(zone);
                int[] seen = looks.Select(look => all.Count(bike => Shows(look, bike, high))).ToArray();
                int wanted = first ? 0 : Mathf.Max(1, Mathf.RoundToInt(Mathf.Max(zone.Size.x, zone.Size.z) / Apiece)) - bikes.Count, more = looks.Length + 1;
                for (int wide = 2; wide > 0 && (wanted > 0 || more > 0 && seen.Any(n => n < 2));)
                {
                    int count = Mathf.Min(wide, wanted > 1 || seen.Any(n => n == 0) ? 2 : 1);
                    float width = count == 2 ? 3.75f : 1.95f, best = float.NegativeInfinity, spot = 0f, back = 0f;
                    DressWall place = null;
                    foreach (DressWall wall in walls)
                        for (float at = wall.From + 0.42f; at + width < wall.To - 0.42f; at += 0.45f)
                        {
                            // Where they are missed, far from the others, under a lamp, and rather where nothing stood than in the place of something. Never in the place of what is larger.
                            Vector3 foot = wall.At(at + width * 0.5f, 0f, 0.3f);
                            float apart = bikes.Count == 0 ? 99f : bikes.Min(b => Flat(b - foot)), gone = site.Stood.Where(o => o.Wall == wall && o.Over(at, at + width)).Sum(o => o.Mass);
                            float good = Mathf.Min(9f, apart) - (lamps.Length == 0 ? 0f : Mathf.Min(9f, lamps.Min(l => Flat(l - foot))) * 0.35f) - gone * 7f + dice.Range(0f, 2f);
                            if (good + looks.Length * 5f <= best || gone * AsLarge > count * BikeMass) continue;
                            // Close to what is there already, so that a long stretch stays whole for something large.
                            good -= Mathf.Min(3f, wall.Blocks.Where(b => b.Low < 1.35f && b.High > 0f && b.Near < 0.6f).Select(b => b.From >= at + width ? b.From - at - width : at - b.To).Where(gap => gap > -0.01f).Append(at - wall.From).Append(wall.To - at - width).Min()) * 0.6f;
                            int helps = looks.Where((look, i) => seen[i] < 2 && Shows(look, foot, high)).Count();
                            good += helps * 5f;
                            if (good <= best || wanted <= 0 && helps == 0) continue;
                            float out_ = Mathf.Max(0f, wall.Relief(at, at + width, 0f, 1.1f, out _)) + 0.012f;
                            if (out_ > 0.13f || !wall.Free(at, at + width, Sole, 1.35f, 0.6f) || wall.Gate(at) || wall.Gate(at + width * 0.5f) || wall.Gate(at + width) || site.Kept(foot, width * 0.5f)) continue;
                            (best, place, spot, back) = (good, wall, at, out_);
                        }
                    if (place == null)
                    {
                        wide--;
                        continue;
                    }
                    float middle = spot + width * 0.5f;
                    Vector3 ground = place.At(middle, 0f, 0f);
                    Bikes(new Spot
                    {
                        Wall = place, Sheet = sheet, Dice = dice, Middle = middle, Width = width, Back = back, F = place.Frame(middle, 0f, back), Part = DressPart.Walls, Purse = site.Purse,
                        Mesh = sheet.Mesh(DressPart.Walls, Stuff, ground), Paper = sheet.Mesh(DressPart.Walls, Paper, ground, DressReach.Middle), Dirt = sheet.Mesh(DressPart.Walls, Dirt, ground, DressReach.Middle)
                    }, count);
                    Occupy(site, place, "bikes " + count, spot, spot + width, 0f, 1.35f);
                    for (int i = 0; i < count; i++)
                    {
                        Vector3 bike = place.At(middle + (i - (count - 1) * 0.5f) * 1.83f, 0f, 0.3f);
                        all.Add(bike);
                        bikes.Add(bike);
                        for (int k = 0; k < looks.Length; k++) seen[k] += Shows(looks[k], bike, high) ? 1 : 0;
                    }
                    if (wanted <= 0) more -= count;
                    wanted -= count;
                }
            }
        }

        /// <summary>How likely a scene of the first dressing stays although the library could take its place: those that one knows from every alley more than the others.</summary>
        private static float Stays(string name) => name == "beer" || name == "boxes" ? 0.9f : name == "tea" ? 0.7f : name == "water" || name == "bench" || name == "shrine" ? 0.5f : name == "plants" ? 0f : 0.35f;

        /// <summary>What pieces and shapes show to somebody who looks at this stretch of wall: every square of five centimetres that one of them covers, in square metres.</summary>
        private static float Weigh(DressSheet sheet, DressWall wall, float from, float to)
        {
            const float step = 0.05f;
            const int rows = 48;
            int columns = Mathf.Max(1, Mathf.CeilToInt((to - from) / step));
            var covered = new bool[columns, rows];
            void Cover(Vector3 min, Vector3 max)
            {
                float a = Mathf.Min(wall.AlongOf(min), wall.AlongOf(max)), b = Mathf.Max(wall.AlongOf(min), wall.AlongOf(max));
                for (int x = Mathf.Max(0, Mathf.RoundToInt((a - from) / step)); x < columns && from + (x + 0.5f) * step < b; x++)
                for (int y = Mathf.Max(0, Mathf.RoundToInt(min.y / step)); y < rows && (y + 0.5f) * step < max.y; y++) covered[x, y] = true;
            }
            foreach (DressPiece piece in sheet.Pieces)
                if (piece.Piece.StartsWith(HqStock.Prefix, StringComparison.Ordinal))
                {
                    // One sees through a ladder and under a table.
                    HqShape shape = HqStock.Shape(piece.Piece, HqStock.Get(piece.Piece).Triangles.Length - 1);
                    foreach ((string _, int[] corners) in shape.Parts)
                        for (int i = 0; i + 2 < corners.Length; i += 3)
                        {
                            Vector3 On(int corner) => piece.Position + piece.Turn(Vector3.Scale(shape.Points[corner], piece.Scale));
                            Vector3 a = On(corners[i]), b = On(corners[i + 1]), c = On(corners[i + 2]);
                            Cover(Vector3.Min(a, Vector3.Min(b, c)), Vector3.Max(a, Vector3.Max(b, c)));
                        }
                }
                else
                {
                    (Vector3 min, Vector3 max) = Size(piece.Piece);
                    (min, max) = piece.Corners(min, max);
                    // Over the seat of a motorbike there is not much of it.
                    Cover(min, Rolls(piece.Piece) ? new Vector3(max.x, Mathf.Lerp(min.y, max.y, 0.7f), max.z) : max);
                }
            foreach (var pair in sheet.Meshes.Where(m => m.Key.Material == Stuff))
                for (int i = 0; i + 2 < pair.Value.Triangles.Count; i += 3)
                {
                    Vector3 a = pair.Value.Points[pair.Value.Triangles[i]], b = pair.Value.Points[pair.Value.Triangles[i + 1]], c = pair.Value.Points[pair.Value.Triangles[i + 2]];
                    Cover(Vector3.Min(a, Vector3.Min(b, c)), Vector3.Max(a, Vector3.Max(b, c)));
                }
            int count = 0;
            foreach (bool there in covered) count += there ? 1 : 0;
            return count * step * step;
        }
    }
}
