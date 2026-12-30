using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GameZombie.Editor
{
    /// <summary>A thing of the library as the dressing knows it: its corners, and how many triangles each of its levels has.</summary>
    internal sealed class HqThing
    {
        public string Name;
        public Vector3 Min, Max;
        public int[] Triangles;
        /// <summary>It has a pane, which is a mesh of its own.</summary>
        public bool Glass;
        /// <summary>The letters of the pages that show it in another paint.</summary>
        public string Dyes = "";
        public Vector3 Size => Max - Min;

        /// <summary>How many of its finest levels are left out so that it costs no more than this.</summary>
        public int Skip(int most)
        {
            // Only the finest level of these flowers still has their stems.
            if (Name.StartsWith("Hq_Periwinkle", StringComparison.Ordinal)) return 0;
            int level = 0;
            // A little dearer than wanted is better than a level that is far too coarse.
            while (level < Triangles.Length - 1 && Triangles[level] > most * 1.15f) level++;
            // Levels that are all the same would only be more draws.
            while (level < Triangles.Length - 1 && Triangles[level + 1] == Triangles[level]) level++;
            return level;
        }
    }

    /// <summary>The triangles of one level, by material. Points are in the metres of the piece.</summary>
    internal sealed class HqShape
    {
        public Vector3[] Points, Normals;
        public Vector2[] Uvs;
        /// <summary>Name of the material without M_Env_, and its corners, three for a triangle.</summary>
        public (string Look, int[] Corners)[] Parts;
    }

    /// <summary>What a stage may still spend on the library, in triangles of the finest level that is shown.</summary>
    internal sealed class HqPurse
    {
        /// <summary>For one stage. Far less of it is ever in one picture: see the reaches.</summary>
        internal const int Full = 600000;
        /// <summary>For a stage with the karaoke house, which costs much itself.</summary>
        internal const int Singing = 520000;

        /// <summary>What was in it at the start.</summary>
        public int Whole { get; private set; } = Full;
        public int Left = Full;
        /// <summary>What must stay in it for those who come later.</summary>
        public int Floor;

        /// <summary>Before anything is bought.</summary>
        public void Fill(int triangles) => Left = Whole = triangles;

        public bool Has(int triangles) => Left - triangles >= Floor;

        public bool Take(int triangles)
        {
            // What costs nothing more than the old thing did is always welcome.
            if (triangles > 0 && !Has(triangles)) return false;
            Left -= triangles;
            return true;
        }
    }

    /// <summary>
    /// The library of things that the dressing can put into a scene. The host fills it in: HqKit in the Editor, the preview outside of it. Whoever asks for a
    /// family that is not there yet gets nothing, and the name is remembered for one warning.
    /// </summary>
    internal static class HqStock
    {
        internal const string Prefix = "Hq_";
        private static readonly Dictionary<string, HqThing> s_All = new Dictionary<string, HqThing>();
        private static readonly Dictionary<string, HqThing[]> s_Kinds = new Dictionary<string, HqThing[]>();
        private static readonly Dictionary<string, List<Board>> s_Boards = new Dictionary<string, List<Board>>();
        private static readonly Dictionary<(string, int), HqShape> s_Shapes = new Dictionary<(string, int), HqShape>();
        private static readonly Dictionary<string, Vector3> s_Stems = new Dictionary<string, Vector3>();
        private static readonly Dictionary<string, (bool Stands, float Pot)> s_Feet = new Dictionary<string, (bool, float)>();
        private static readonly HashSet<string> s_Pages = new HashSet<string>();
        private static (string Look, Vector2 Spot, float Reach)? s_Earth;

        /// <summary>The mesh of a level. The host fills it in.</summary>
        internal static Func<string, int, HqShape> Read;
        /// <summary>Families that somebody asked for in vain.</summary>
        internal static readonly SortedSet<string> Missing = new SortedSet<string>(StringComparer.Ordinal);

        /// <summary>A level face that something can stand on.</summary>
        internal struct Board
        {
            public float Height, X0, X1, Z0, Z1;
            /// <summary>The air up to the next board, or 0 over the highest one.</summary>
            public float Free;
        }

        internal static bool Empty => s_All.Count == 0;

        /// <param name="pages">The materials without M_Env_ that show things in another paint: the name of the first one, a line and a letter.</param>
        internal static void Fill(IEnumerable<HqThing> things, IEnumerable<string> pages = null)
        {
            s_Feet.Clear();
            s_Pages.Clear();
            if (pages != null) s_Pages.UnionWith(pages);
            s_All.Clear();
            s_Kinds.Clear();
            s_Boards.Clear();
            s_Shapes.Clear();
            s_Stems.Clear();
            Missing.Clear();
            s_Earth = null;
            foreach (HqThing thing in things)
                if (thing.Triangles.Length > 0) s_All[thing.Name] = thing;
        }

        /// <summary>The thing of this name, or all of its kinds: a set of plants comes as Name_1, Name_2 and so on.</summary>
        internal static HqThing[] Kinds(string family)
        {
            if (s_Kinds.TryGetValue(family, out HqThing[] found)) return found;
            found = s_All.TryGetValue(family, out HqThing one)
                ? new[] { one }
                : s_All.Values.Where(t => t.Name.Length > family.Length + 1 && t.Name.StartsWith(family + "_", StringComparison.Ordinal) && t.Name.Skip(family.Length + 1).All(char.IsDigit)).OrderBy(t => t.Name.Length).ThenBy(t => t.Name, StringComparer.Ordinal).ToArray();
            if (found.Length == 0 && s_All.Count > 0) Missing.Add(family);
            return s_Kinds[family] = found;
        }

        internal static bool Has(string family) => Kinds(family).Length > 0;

        /// <summary>The needs of a scene: groups between commas must all be there, and one of the names between bars is enough for a group.</summary>
        internal static bool Meets(string needs) => needs.Length == 0 || needs.Split(',').All(group => group.Split('|').Any(name => Has(Prefix + name)));

        internal static HqThing Get(string name) => s_All[name];

        /// <summary>Boxes that half of a market stands on. There are too many of them to melt, so they are seen from as far as what lies on them.</summary>
        internal static bool Bears(string name) => name == "Hq_WoodenCrate01" || name == "Hq_PlasticContainer";

        /// <summary>How high the highest face of a thing lies over a point of its ground: where a cushion comes to rest on a sofa. 0 where there is none.</summary>
        internal static float Crest(string name, float x, float z)
        {
            HqShape shape = Shape(name, 1);
            float best = 0f;
            foreach ((string _, int[] corners) in shape.Parts)
                for (int i = 0; i + 2 < corners.Length; i += 3)
                {
                    Vector3 a = shape.Points[corners[i]], b = shape.Points[corners[i + 1]], c = shape.Points[corners[i + 2]];
                    float d = (b.z - c.z) * (a.x - c.x) + (c.x - b.x) * (a.z - c.z);
                    if (Mathf.Abs(d) < 1e-9f) continue;
                    float u = ((b.z - c.z) * (x - c.x) + (c.x - b.x) * (z - c.z)) / d, v = ((c.z - a.z) * (x - c.x) + (a.x - c.x) * (z - c.z)) / d;
                    if (u >= 0f && v >= 0f && u + v <= 1f) best = Mathf.Max(best, u * a.y + v * b.y + (1f - u - v) * c.y);
                }
            return best;
        }

        /// <summary>How far away a thing is still drawn, in metres.</summary>
        internal static float Vanish(string name, Vector3 size) => Mathf.Max(Bears(name) ? 95f : 28f, Mathf.Min(400f, Mathf.Max(size.x, Mathf.Max(size.y, size.z)) * 55f));

        internal static HqShape Shape(string name, int level)
        {
            level = Mathf.Min(level, s_All[name].Triangles.Length - 1);
            if (!s_Shapes.TryGetValue((name, level), out HqShape shape)) s_Shapes[(name, level)] = shape = Read(name, level);
            return shape;
        }

        /// <summary>The material that shows this one in another paint, if there is such a page.</summary>
        internal static string Dyed(string look, char dye) => dye != 0 && s_Pages.Contains(look + "_" + dye) ? look + "_" + dye : look;

        /// <summary>Does it stand on a foot of its own, or is it a bare plant that needs a pot?</summary>
        internal static bool Stands(string name) => Foot(name).Stands;

        /// <summary>How high the pot is that a plant came with, in its own metres. 0 if it has none.</summary>
        internal static float Pot(string name) => Foot(name).Pot;

        private static (bool Stands, float Pot) Foot(string name)
        {
            if (s_Feet.TryGetValue(name, out (bool Stands, float Pot) foot)) return foot;
            HqThing thing = s_All[name];
            HqShape shape = Shape(name, Mathf.Min(1, thing.Triangles.Length - 1));
            Vector3 low = Vector3.positiveInfinity, high = Vector3.negativeInfinity;
            int lowest = 0;
            for (int i = 0; i < shape.Points.Length; i++)
            {
                Vector3 point = shape.Points[i];
                if (point.y < shape.Points[lowest].y) lowest = i;
                if (point.y <= thing.Min.y + thing.Size.y * 0.04f) (low, high) = (Vector3.Min(low, point), Vector3.Max(high, point));
            }
            float sole = Mathf.Min(high.x - low.x, high.z - low.z);
            if (!(sole > 0.1f)) return s_Feet[name] = (false, 0f);
            // The pot is what hangs together with the lowest point: round, wider than its sole, and not the whole thing.
            var welded = new Dictionary<(int, int, int), int>();
            var up = new int[shape.Points.Length];
            for (int i = 0; i < up.Length; i++)
            {
                Vector3 p = shape.Points[i] * 1000f;
                var key = (Mathf.RoundToInt(p.x), Mathf.RoundToInt(p.y), Mathf.RoundToInt(p.z));
                if (!welded.TryGetValue(key, out up[i])) welded[key] = up[i] = i;
            }
            int Root(int i)
            {
                while (up[i] != i) i = up[i] = up[up[i]];
                return i;
            }
            foreach ((string _, int[] corners) in shape.Parts)
                for (int i = 0; i + 2 < corners.Length; i += 3)
                {
                    up[Root(corners[i + 1])] = Root(corners[i]);
                    up[Root(corners[i + 2])] = Root(corners[i]);
                }
            int pot = Root(lowest);
            (low, high) = (Vector3.positiveInfinity, Vector3.negativeInfinity);
            for (int i = 0; i < up.Length; i++)
                if (Root(i) == pot) (low, high) = (Vector3.Min(low, shape.Points[i]), Vector3.Max(high, shape.Points[i]));
            Vector3 size = high - low;
            float wide = Mathf.Max(size.x, size.z);
            bool round = Mathf.Abs(size.x - size.z) < wide * 0.08f && sole > wide * 0.42f && size.y < thing.Size.y * 0.7f;
            return s_Feet[name] = (true, round ? high.y - thing.Min.y : 0f);
        }

        /// <summary>Is its wider end at its back? Then it was modelled with its mouth to the wall.</summary>
        internal static bool Backwards(string name)
        {
            HqThing thing = s_All[name];
            float End(float from, float to)
            {
                Vector3 low = Vector3.positiveInfinity, high = Vector3.negativeInfinity;
                foreach (Vector3 point in Shape(name, 0).Points)
                    if (point.z >= thing.Min.z + thing.Size.z * from && point.z <= thing.Min.z + thing.Size.z * to) (low, high) = (Vector3.Min(low, point), Vector3.Max(high, point));
                return (high.x - low.x) * (high.y - low.y);
            }
            return End(0f, 0.12f) > End(0.88f, 1f);
        }

        /// <summary>Where a plant comes out of the ground: the middle of its lowest part, not of its leaves.</summary>
        internal static Vector3 Stem(string name)
        {
            if (s_Stems.TryGetValue(name, out Vector3 stem)) return stem;
            HqThing thing = s_All[name];
            HqShape shape = Shape(name, Mathf.Min(1, thing.Triangles.Length - 1));
            Vector3 low = Vector3.positiveInfinity, high = Vector3.negativeInfinity;
            for (float share = 0.04f; low.x > high.x; share *= 2f)
                foreach (Vector3 point in shape.Points)
                    if (point.y <= thing.Min.y + thing.Size.y * share) (low, high) = (Vector3.Min(low, point), Vector3.Max(high, point));
            return s_Stems[name] = new Vector3((low.x + high.x) * 0.5f, thing.Min.y, (low.z + high.z) * 0.5f);
        }

        /// <summary>
        /// Earth to fill a pot with: a page of the library, the middle of the patch there and how far it reaches. It is what the largest level face in the pot of a
        /// plant shows that came with one. The page is empty if there is no such plant.
        /// </summary>
        internal static (string Look, Vector2 Spot, float Reach) Earth()
        {
            if (s_Earth != null) return s_Earth.Value;
            const string donor = Prefix + "PottedPlant02";
            s_Earth = ("", Vector2.zero, 0f);
            if (!Has(donor)) return s_Earth.Value;
            HqThing thing = s_All[donor];
            HqShape shape = Shape(donor, 0);
            float most = 0f;
            foreach ((string look, int[] corners) in shape.Parts)
                for (int i = 0; i + 2 < corners.Length; i += 3)
                {
                    Vector3 a = shape.Points[corners[i]], b = shape.Points[corners[i + 1]], c = shape.Points[corners[i + 2]], cross = Vector3.Cross(b - a, c - a);
                    float high = ((a.y + b.y + c.y) / 3f - thing.Min.y) / thing.Size.y;
                    if (high < 0.25f || high > 0.5f || cross.y < 0.9f * cross.magnitude || cross.y <= most) continue;
                    Vector2 p = shape.Uvs[corners[i]], q = shape.Uvs[corners[i + 1]], r = shape.Uvs[corners[i + 2]];
                    float x = (q - r).magnitude, y = (r - p).magnitude, z = (p - q).magnitude, round = x + y + z;
                    if (round < 1e-5f) continue;
                    most = cross.y;
                    // The largest circle in the triangle, and a little of what is around it.
                    s_Earth = (look, (p * x + q * y + r * z) / round, 1.4f * Mathf.Abs((q.x - p.x) * (r.y - p.y) - (q.y - p.y) * (r.x - p.x)) / round);
                }
            return s_Earth.Value;
        }

        /// <summary>The trunk of a tree at this height: its middle and how thick it is there, in the metres of the piece.</summary>
        internal static (Vector3 Middle, float Round) Trunk(string name, float height)
        {
            HqShape shape = Shape(name, 0);
            Vector3 low = Vector3.positiveInfinity, high = Vector3.negativeInfinity;
            foreach ((string _, int[] corners) in shape.Parts)
                for (int i = 0; i < corners.Length; i++)
                {
                    Vector3 a = shape.Points[corners[i]], b = shape.Points[corners[i % 3 == 2 ? i - 2 : i + 1]];
                    if ((a.y - height) * (b.y - height) >= 0f) continue;
                    Vector3 cut = Vector3.LerpUnclamped(a, b, (height - a.y) / (b.y - a.y));
                    (low, high) = (Vector3.Min(low, cut), Vector3.Max(high, cut));
                }
            return low.x > high.x ? (Vector3.zero, 0f) : ((low + high) * 0.5f, Mathf.Max(high.x - low.x, high.z - low.z) * 0.5f);
        }

        /// <summary>The boards of a shelf, the top of a table, the floor of a crate: everything level that covers a good part of the thing, from the lowest up.</summary>
        internal static IReadOnlyList<Board> Boards(string name)
        {
            if (s_Boards.TryGetValue(name, out List<Board> boards)) return boards;
            const float step = 0.01f;
            HqThing thing = s_All[name];
            HqShape shape = Shape(name, Mathf.Min(1, thing.Triangles.Length - 1));
            var levels = new SortedDictionary<int, (float Area, Board Board)>();
            foreach ((string _, int[] corners) in shape.Parts)
                for (int i = 0; i + 2 < corners.Length; i += 3)
                {
                    Vector3 a = shape.Points[corners[i]], b = shape.Points[corners[i + 1]], c = shape.Points[corners[i + 2]], cross = Vector3.Cross(b - a, c - a);
                    float area = cross.magnitude * 0.5f;
                    if (area < 1e-6f || cross.y < 0.94f * 2f * area) continue;
                    float height = (a.y + b.y + c.y) / 3f;
                    int key = Mathf.RoundToInt(height / step);
                    float x0 = Mathf.Min(a.x, Mathf.Min(b.x, c.x)), x1 = Mathf.Max(a.x, Mathf.Max(b.x, c.x)), z0 = Mathf.Min(a.z, Mathf.Min(b.z, c.z)), z1 = Mathf.Max(a.z, Mathf.Max(b.z, c.z));
                    if (levels.TryGetValue(key, out var had))
                        levels[key] = (had.Area + area, new Board { Height = Mathf.Max(height, had.Board.Height), X0 = Mathf.Min(x0, had.Board.X0), X1 = Mathf.Max(x1, had.Board.X1), Z0 = Mathf.Min(z0, had.Board.Z0), Z1 = Mathf.Max(z1, had.Board.Z1) });
                    else levels[key] = (area, new Board { Height = height, X0 = x0, X1 = x1, Z0 = z0, Z1 = z1 });
                }
            boards = new List<Board>();
            float foot = thing.Size.x * thing.Size.z, before = 0f;
            foreach ((float area, Board board) in levels.Values)
            {
                if (area < foot * 0.22f || (board.X1 - board.X0) * (board.Z1 - board.Z0) < foot * 0.4f) continue;
                // Two halves of one board may lie a hair apart: the larger one counts.
                if (boards.Count > 0 && board.Height - boards[boards.Count - 1].Height < 0.035f)
                {
                    if (area < before) continue;
                    boards.RemoveAt(boards.Count - 1);
                }
                boards.Add(board);
                before = area;
            }
            for (int b = 0; b + 1 < boards.Count; b++)
            {
                Board board = boards[b];
                board.Free = boards[b + 1].Height - board.Height;
                boards[b] = board;
            }
            // What stands behind the door of a cupboard nobody sees.
            if (thing.Size.y > 0.8f) boards.RemoveAll(board => board.Free > 0f && Front(thing, shape, board.Height, board.Height + board.Free) > 0.6f * thing.Size.x * board.Free);
            return s_Boards[name] = boards;
        }

        /// <summary>How much of a thing looks at whoever stands before it, between two heights.</summary>
        private static float Front(HqThing thing, HqShape shape, float low, float high)
        {
            float sum = 0f, near = thing.Max.z - thing.Size.z * 0.35f;
            foreach ((string _, int[] corners) in shape.Parts)
                for (int i = 0; i + 2 < corners.Length; i += 3)
                {
                    Vector3 a = shape.Points[corners[i]], b = shape.Points[corners[i + 1]], c = shape.Points[corners[i + 2]], cross = Vector3.Cross(b - a, c - a), middle = (a + b + c) / 3f;
                    if (middle.y > low && middle.y < high && middle.z > near && cross.z > 0.8f * cross.magnitude) sum += cross.magnitude * 0.5f;
                }
            return sum;
        }

        /// <summary>Melts a thing into a mesh that many share. For what is too small and too many to be a piece of its own.</summary>
        internal static void Add(this DressMesh mesh, HqShape shape, int[] corners, DressFrame f, Vector3 scale)
        {
            var placed = new Dictionary<int, int>();
            foreach (int corner in corners)
            {
                if (!placed.TryGetValue(corner, out int index))
                {
                    placed[corner] = index = mesh.Points.Count;
                    Vector3 p = shape.Points[corner], n = shape.Normals[corner];
                    mesh.Points.Add(f.At(p.x * scale.x, p.y * scale.y, p.z * scale.z));
                    mesh.Normals.Add(f.Dir(n.x / scale.x, n.y / scale.y, n.z / scale.z).normalized);
                    mesh.Uvs.Add(shape.Uvs[corner]);
                }
                mesh.Triangles.Add(index);
            }
        }
    }
}
