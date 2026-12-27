using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace GameZombie.Editor
{
    /// <summary>
    /// Boards that somebody painted with a brush, and the thin steel that holds them: made here from the materials of the kit,
    /// because no piece of it says what a parking lot has to say. Pictures only, lit by the probes. The same words always get
    /// the same strokes.
    /// </summary>
    internal static class HandPaint
    {
        // Strokes on a grid of 4 x 6: x to the right, y up. A letter with a mark is the letter and the mark.
        private static readonly Dictionary<char, string> Strokes = new Dictionary<char, string>
        {
            ['A'] = "00 26 40|12 32", ['B'] = "00 06 36 45 33 03|33 42 41 30 00", ['C'] = "45 36 16 05 01 10 30 41", ['D'] = "00 06 26 44 42 20 00", ['E'] = "46 06 00 40|03 33",
            ['F'] = "46 06 00|03 33", ['G'] = "45 36 16 05 01 10 30 41 43 23", ['I'] = "20 26", ['N'] = "00 06 40 46", ['U'] = "06 01 10 30 41 46", ['X'] = "00 46|06 40",
            ['5'] = "46 06 04 34 43 41 30 10 01", ['1'] = "14 26 20"
        };
        private static readonly Dictionary<char, (char Letter, string Mark)> Marked = new Dictionary<char, (char, string)>
        {
            // The horn of the letter, then the tilde above it.
            ['Ữ'] = ('U', "46 57 58|17 28 27 38"), ['À'] = ('A', "18 27")
        };
        private const float CellsWide = 4f, CellsHigh = 6f, Gap = 1.8f;

        /// <summary>A board whose back is at a place; it faces along yaw. The lines are as large as they fit.</summary>
        public static void Board(Transform parent, Vector3 middle, float yaw, Vector2 size, string board, string paint, params string[] lines)
        {
            var plank = new Shape();
            plank.Box(Vector3.forward * 0.012f, new Vector3(size.x, size.y, 0.024f));
            var words = new Shape();
            float row = size.y / lines.Length;
            for (int i = 0; i < lines.Length; i++)
            {
                // Two cells above every line for its marks.
                float cell = Mathf.Min(row * 0.8f / (CellsHigh + 2f), size.x * 0.9f / Width(lines[i]));
                Write(words, lines[i], new Vector2(0f, size.y * 0.5f - row * (i + 0.5f) - (CellsHigh + 1.4f) * 0.5f * cell), cell);
            }
            foreach ((Shape shape, string material) in new[] { (plank, board), (words, paint) })
                shape.Show(parent, "Painted Board", material).transform.SetPositionAndRotation(middle, Quaternion.Euler(0f, yaw, 0f));
        }

        private static float Width(string line)
        {
            float width = -Gap;
            foreach (char letter in line) width += (letter == ' ' ? CellsWide * 0.4f : CellsWide) + Gap;
            return width;
        }

        private static void Write(Shape shape, string line, Vector2 foot, float cell)
        {
            float x = -Width(line) * 0.5f;
            // Whoever stands before the board sees its x run to the left.
            int shake = 0;
            void Draw(string strokes)
            {
                foreach (string stroke in strokes.Split('|'))
                {
                    string[] points = stroke.Split(' ');
                    var way = new Vector3[points.Length];
                    for (int i = 0; i < way.Length; i++)
                    {
                        float wave = Mathf.Sin(++shake * 12.9898f + line.Length) * 0.16f, sway = Mathf.Sin(shake * 7.233f) * 0.16f;
                        way[i] = new Vector3(-(foot.x + (x + points[i][0] - '0' + wave) * cell), foot.y + (points[i][1] - '0' + sway) * cell, 0.027f);
                    }
                    for (int i = 1; i < way.Length; i++) shape.Stroke(way[i - 1], way[i], cell * (0.82f + 0.12f * Mathf.Sin(shake + i)));
                }
            }
            foreach (char letter in line)
            {
                if (letter != ' ')
                {
                    bool marked = Marked.TryGetValue(letter, out (char Letter, string Mark) with);
                    Draw(Strokes.TryGetValue(marked ? with.Letter : letter, out string strokes) ? strokes : throw new ArgumentException("The painter does not know " + letter + "."));
                    if (marked) Draw(with.Mark);
                }
                x += (letter == ' ' ? CellsWide * 0.4f : CellsWide) + Gap;
            }
        }

        /// <summary>One mesh made of boxes and flat strokes.</summary>
        internal sealed class Shape
        {
            private readonly List<Vector3> _points = new List<Vector3>(), _normals = new List<Vector3>();
            private readonly List<Vector2> _uvs = new List<Vector2>();
            private readonly List<int> _triangles = new List<int>();

            private void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal)
            {
                int first = _points.Count;
                Vector3 right = (b - a).normalized, up = Vector3.Cross(normal, right);
                foreach (Vector3 point in new[] { a, b, c, d })
                {
                    _points.Add(point);
                    _normals.Add(normal);
                    // In metres: the materials of the kit repeat every one to four of them.
                    _uvs.Add(new Vector2(Vector3.Dot(point, right), Vector3.Dot(point, up)) * 0.5f);
                }
                bool turned = Vector3.Dot(Vector3.Cross(b - a, c - a), normal) < 0f;
                _triangles.AddRange(turned ? new[] { first, first + 2, first + 1, first, first + 3, first + 2 } : new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
            }

            public void Box(Vector3 center, Vector3 size) => Bar(center - Vector3.right * size.x * 0.5f, center + Vector3.right * size.x * 0.5f, size.y, size.z);

            /// <summary>A bar from one point to another.</summary>
            public void Bar(Vector3 from, Vector3 to, float height, float depth)
            {
                Vector3 along = (to - from).normalized, side = Vector3.Cross(Mathf.Abs(along.y) > 0.9f ? Vector3.forward : Vector3.up, along).normalized, up = Vector3.Cross(along, side);
                side *= depth * 0.5f;
                up *= height * 0.5f;
                Vector3[] ring = { side + up, up - side, -side - up, side - up };
                for (int i = 0; i < 4; i++)
                {
                    Vector3 a = ring[i], b = ring[(i + 1) % 4];
                    Quad(from + a, to + a, to + b, from + b, (a + b).normalized);
                }
                Quad(from + ring[0], from + ring[1], from + ring[2], from + ring[3], -along);
                Quad(to + ring[0], to + ring[1], to + ring[2], to + ring[3], along);
            }

            /// <summary>One pull of the brush on a board that faces forward.</summary>
            public void Stroke(Vector3 from, Vector3 to, float width)
            {
                Vector3 along = (to - from).normalized * width * 0.32f, side = Vector3.Cross(Vector3.forward, (to - from).normalized) * width * 0.5f;
                Quad(from - along - side, to + along - side, to + along + side, from - along + side, Vector3.forward);
            }

            /// <summary>A chain between two posts, hanging by its own weight. Links are crossed bars, too thin to see more of.</summary>
            public void Chain(Vector3 from, Vector3 to, float sag)
            {
                int links = Mathf.Max(4, Mathf.RoundToInt(Vector3.Distance(from, to) / 0.11f));
                Vector3 At(float t) => Vector3.Lerp(from, to, t) + Vector3.down * (4f * sag * t * (1f - t));
                for (int i = 0; i < links; i++) Bar(At(i / (float)links), At((i + 0.85f) / links), i % 2 == 0 ? 0.034f : 0.012f, i % 2 == 0 ? 0.012f : 0.034f);
            }

            public GameObject Show(Transform parent, string name, string material)
            {
                var mesh = new Mesh { name = name };
                if (_points.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
                mesh.SetVertices(_points);
                mesh.SetNormals(_normals);
                mesh.SetUVs(0, _uvs);
                mesh.SetTriangles(_triangles, 0);
                mesh.RecalculateTangents();
                mesh.RecalculateBounds();
                var host = new GameObject(name);
                host.transform.SetParent(parent, false);
                host.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = host.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = EnvKit.Material(material);
                renderer.receiveGI = ReceiveGI.LightProbes;
                renderer.lightProbeUsage = LightProbeUsage.BlendProbes;
                return host;
            }
        }
    }
}
