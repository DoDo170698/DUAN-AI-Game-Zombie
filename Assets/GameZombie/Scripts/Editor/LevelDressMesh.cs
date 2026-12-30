using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameZombie.Editor
{
    /// <summary>A place and three axes. Forward is the front of a thing; on a wall it points into the street.</summary>
    internal readonly struct DressFrame
    {
        public readonly Vector3 Origin, Right, Up, Forward;

        public DressFrame(Vector3 origin, float yaw)
        {
            float turn = yaw * Mathf.Deg2Rad;
            Origin = origin;
            Forward = new Vector3(Mathf.Sin(turn), 0f, Mathf.Cos(turn));
            Right = new Vector3(Mathf.Cos(turn), 0f, -Mathf.Sin(turn));
            Up = Vector3.up;
        }

        private DressFrame(Vector3 origin, Vector3 right, Vector3 up, Vector3 forward) => (Origin, Right, Up, Forward) = (origin, right, up, forward);

        public Vector3 At(float x, float y, float z) => Origin + Right * x + Up * y + Forward * z;
        public Vector3 Dir(float x, float y, float z) => Right * x + Up * y + Forward * z;
        public DressFrame Moved(float x, float y, float z) => new DressFrame(At(x, y, z), Right, Up, Forward);

        /// <summary>Turned about its own axes: yaw first, then the top leans to the front, then to the right.</summary>
        public DressFrame Turned(float yaw, float lean = 0f, float roll = 0f)
        {
            (Vector3 right, Vector3 forward) = Spin(Right, Forward, -yaw);
            (Vector3 front, Vector3 up) = Spin(forward, Up, -lean);
            (Vector3 side, Vector3 top) = Spin(right, up, -roll);
            return new DressFrame(Origin, side, top, front);
        }

        /// <summary>Both axes turned in their own plane, a towards b.</summary>
        private static (Vector3, Vector3) Spin(Vector3 a, Vector3 b, float degrees)
        {
            float c = Mathf.Cos(degrees * Mathf.Deg2Rad), s = Mathf.Sin(degrees * Mathf.Deg2Rad);
            return (a * c + b * s, b * c - a * s);
        }
    }

    /// <summary>
    /// Triangles of one material, in the metres of the scene. Only arithmetic, no call into the engine: the same code draws the
    /// pictures that are looked at outside the Editor.
    /// </summary>
    internal sealed class DressMesh
    {
        // The atlas of plain stuffs: eight by eight cells, in the order of SWATCHES in tools/blender/env_textures.py.
        private static readonly string[] Cells =
        {
            "plastic_red", "plastic_blue", "plastic_green", "plastic_yellow", "plastic_white", "plastic_black", "plastic_orange", "plastic_pink",
            "metal_galvanised", "metal_stainless", "metal_black", "metal_rust", "metal_brass", "metal_iron", "metal_aluminium", "metal_chrome",
            "paint_green", "paint_blue", "paint_red", "paint_yellow", "paint_white", "paint_grey", "paint_teal", "paint_cream",
            "wood_light", "wood_dark", "plywood", "cardboard", "styrofoam", "rubber", "concrete", "paper",
            "cloth_red", "cloth_blue", "cloth_green", "cloth_yellow", "cloth_white", "cloth_black", "sack", "canvas",
            "leaf_green", "leaf_light", "tomato", "orange_fruit", "pumpkin", "eggplant", "radish", "mango",
            "meat", "meat_fat", "fish", "rice", "egg", "banana", "bean", "cabbage",
            "glass", "ceramic_white", "ceramic_blue", "ash", "gold", "lamp_off", "cable", "shrine_red"
        };
        /// <summary>Two cells for a metre, as in the kit.</summary>
        private const float CellsPerMetre = 2f, Used = 0.9f;

        public readonly List<Vector3> Points = new List<Vector3>(), Normals = new List<Vector3>();
        public readonly List<Vector2> Uvs = new List<Vector2>();
        public readonly List<int> Triangles = new List<int>();
        private int _turn;

        /// <summary>A piece of a cell as large as the face, from another corner every time.</summary>
        public Rect Cell(string name, float width, float height)
        {
            int index = Array.IndexOf(Cells, name);
            if (index < 0) throw new ArgumentException("No swatch is called " + name);
            float w = Mathf.Min(Used, width * CellsPerMetre), h = Mathf.Min(Used, height * CellsPerMetre);
            _turn = (_turn * 73 + 41) % 1009;
            float x = 0.05f + (Used - w) * (_turn % 101 / 100f), y = 0.05f + (Used - h) * (_turn % 89 / 88f);
            return new Rect((index % 8 + x) / 8f, 1f - (index / 8 + 1 - y) / 8f, w / 8f, h / 8f);
        }

        /// <summary>Corners from the lower left, then up: clockwise as one looks at the front.</summary>
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Rect uv)
        {
            Vector3 normal = Vector3.Cross(b - a, d - a);
            if (normal.sqrMagnitude < 1e-12f) normal = Vector3.Cross(c - b, d - c);
            normal = normal.normalized;
            Quad(a, b, c, d, normal, normal, normal, normal, uv);
        }

        private void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 na, Vector3 nb, Vector3 nc, Vector3 nd, Rect uv)
        {
            int first = Points.Count;
            Points.Add(a); Points.Add(b); Points.Add(c); Points.Add(d);
            Normals.Add(na); Normals.Add(nb); Normals.Add(nc); Normals.Add(nd);
            Uvs.Add(new Vector2(uv.xMin, uv.yMin)); Uvs.Add(new Vector2(uv.xMin, uv.yMax)); Uvs.Add(new Vector2(uv.xMax, uv.yMax)); Uvs.Add(new Vector2(uv.xMax, uv.yMin));
            Triangles.Add(first); Triangles.Add(first + 1); Triangles.Add(first + 2);
            Triangles.Add(first); Triangles.Add(first + 2); Triangles.Add(first + 3);
        }

        /// <summary>An upright picture; the middle of its lower edge is at x, y of the frame.</summary>
        public void Picture(DressFrame f, float x, float y, float z, float width, float height, Rect uv)
        {
            // The right hand of a thing that looks at us is on our left, so the picture runs from right to left.
            float w = width * 0.5f;
            Quad(f.At(x + w, y, z), f.At(x + w, y + height, z), f.At(x - w, y + height, z), f.At(x - w, y, z), uv);
        }

        /// <summary>Flat on the ground, a few millimetres above it.</summary>
        public void Patch(Vector3 middle, float width, float length, float yaw, Rect uv, float height)
        {
            var f = new DressFrame(new Vector3(middle.x, middle.y + height, middle.z), yaw);
            float w = width * 0.5f, l = length * 0.5f;
            Quad(f.At(-w, 0f, -l), f.At(-w, 0f, l), f.At(w, 0f, l), f.At(w, 0f, -l), uv);
        }

        /// <summary>A box by the middle of its foot. Its underside is left out: nobody looks at it.</summary>
        public void Box(DressFrame f, float x, float y, float z, float sx, float sy, float sz, string cell, string top = null, bool under = false)
        {
            float a = x - sx * 0.5f, b = x + sx * 0.5f, c = z - sz * 0.5f, d = z + sz * 0.5f, h = y + sy;
            Rect front = Cell(cell, sx, sy), side = Cell(cell, sz, sy);
            Quad(f.At(b, y, d), f.At(b, h, d), f.At(a, h, d), f.At(a, y, d), front);
            Quad(f.At(a, y, c), f.At(a, h, c), f.At(b, h, c), f.At(b, y, c), front);
            Quad(f.At(a, y, d), f.At(a, h, d), f.At(a, h, c), f.At(a, y, c), side);
            Quad(f.At(b, y, c), f.At(b, h, c), f.At(b, h, d), f.At(b, y, d), side);
            Quad(f.At(a, h, c), f.At(a, h, d), f.At(b, h, d), f.At(b, h, c), Cell(top ?? cell, sx, sz));
            if (under) Quad(f.At(a, y, d), f.At(a, y, c), f.At(b, y, c), f.At(b, y, d), Cell(cell, sx, sz));
        }

        /// <summary>A box that is wider above than below, about the middle of the frame: half its width and half its depth at both heights. It has no underside either.</summary>
        public void Tub(DressFrame f, float y0, float x0, float z0, float y1, float x1, float z1, string cell, string top)
        {
            Rect front = Cell(cell, x1 * 2f, y1 - y0), side = Cell(cell, z1 * 2f, y1 - y0);
            Quad(f.At(x0, y0, z0), f.At(x1, y1, z1), f.At(-x1, y1, z1), f.At(-x0, y0, z0), front);
            Quad(f.At(-x0, y0, -z0), f.At(-x1, y1, -z1), f.At(x1, y1, -z1), f.At(x0, y0, -z0), front);
            Quad(f.At(-x0, y0, z0), f.At(-x1, y1, z1), f.At(-x1, y1, -z1), f.At(-x0, y0, -z0), side);
            Quad(f.At(x0, y0, -z0), f.At(x1, y1, -z1), f.At(x1, y1, z1), f.At(x0, y0, z0), side);
            Quad(f.At(-x1, y1, -z1), f.At(-x1, y1, z1), f.At(x1, y1, z1), f.At(x1, y1, -z1), Cell(top, x1 * 2f, z1 * 2f));
        }

        /// <summary>Turned on a lathe about the up axis of the frame: pairs of radius and height from the foot to the top. Bands have hard edges between them.</summary>
        public void Lathe(DressFrame f, int around, string cell, params float[] profile)
        {
            float widest = 0f;
            for (int i = 0; i < profile.Length; i += 2) widest = Mathf.Max(widest, profile[i]);
            for (int band = 0; band + 3 < profile.Length; band += 2)
            {
                float r0 = profile[band], h0 = profile[band + 1], r1 = profile[band + 2], h1 = profile[band + 3];
                float rise = h1 - h0, slope = r0 - r1, length = Mathf.Sqrt(rise * rise + slope * slope);
                if (length < 1e-5f) continue;
                Rect uv = Cell(cell, widest * 2f, length);
                for (int i = 0; i < around; i++)
                {
                    float t0 = i / (float)around, t1 = (i + 1) / (float)around;
                    (float s0, float c0) = Round(t0);
                    (float s1, float c1) = Round(t1);
                    Vector3 Out(float s, float c) => f.Dir(c * rise / length, slope / length, s * rise / length);
                    var part = new Rect(uv.x + uv.width * t0, uv.y, uv.width / around, uv.height);
                    Quad(f.At(c0 * r0, h0, s0 * r0), f.At(c0 * r1, h1, s0 * r1), f.At(c1 * r1, h1, s1 * r1), f.At(c1 * r0, h0, s1 * r0),
                        Out(s0, c0), Out(s0, c0), Out(s1, c1), Out(s1, c1), part);
                }
            }
            // The lid, if the profile does not close by itself.
            float rim = profile[profile.Length - 2], high = profile[profile.Length - 1];
            if (rim > 0.004f) Disc(f.Moved(0f, high, 0f), rim, around, Cell(cell, rim * 2f, rim * 2f));
        }

        private static (float Sin, float Cos) Round(float share) => (Mathf.Sin(share * Mathf.PI * 2f), Mathf.Cos(share * Mathf.PI * 2f));

        /// <summary>A flat round lid that looks up.</summary>
        public void Disc(DressFrame f, float radius, int around, Rect uv)
        {
            int first = Points.Count;
            for (int i = 0; i < around; i++)
            {
                (float s, float c) = Round(i / (float)around);
                Points.Add(f.At(c * radius, 0f, s * radius));
                Normals.Add(f.Up);
                Uvs.Add(new Vector2(uv.x + uv.width * (0.5f + c * 0.5f), uv.y + uv.height * (0.5f + s * 0.5f)));
            }
            for (int i = 1; i + 1 < around; i++)
            {
                Triangles.Add(first); Triangles.Add(first + i + 1); Triangles.Add(first + i);
            }
        }

        /// <summary>A round bar, rope or wire through all the points.</summary>
        public void Tube(IReadOnlyList<Vector3> points, float radius, int sides, string cell, bool closed = false)
        {
            if (points.Count < 2) return;
            Rect uv = Cell(cell, radius * 6f, 0.4f);
            Vector3 up = Vector3.zero;
            int first = Points.Count;
            for (int i = 0; i < points.Count; i++)
            {
                Vector3 before = points[i > 0 ? i - 1 : closed ? points.Count - 2 : 0], after = points[i + 1 < points.Count ? i + 1 : closed ? 1 : i];
                Vector3 along = (after - before).normalized;
                if (up == Vector3.zero) up = Vector3.Cross(along, Mathf.Abs(along.y) < 0.9f ? Vector3.up : Vector3.right);
                up = (up - along * Vector3.Dot(up, along)).normalized;
                Vector3 side = Vector3.Cross(along, up);
                for (int k = 0; k <= sides; k++)
                {
                    (float s, float c) = Round(k / (float)sides);
                    Vector3 outward = up * c + side * s;
                    Points.Add(points[i] + outward * radius);
                    Normals.Add(outward);
                    Uvs.Add(new Vector2(uv.x + uv.width * k / sides, uv.y + uv.height * (i % 2)));
                }
                if (i == 0) continue;
                int row = sides + 1, a = first + (i - 1) * row, b = first + i * row;
                for (int k = 0; k < sides; k++)
                {
                    Triangles.Add(a + k); Triangles.Add(a + k + 1); Triangles.Add(b + k + 1);
                    Triangles.Add(a + k); Triangles.Add(b + k + 1); Triangles.Add(b + k);
                }
            }
        }

        /// <summary>All triangles of another mesh as well.</summary>
        public void Add(DressMesh other)
        {
            int first = Points.Count;
            Points.AddRange(other.Points);
            Normals.AddRange(other.Normals);
            Uvs.AddRange(other.Uvs);
            foreach (int corner in other.Triangles) Triangles.Add(first + corner);
        }

        public void Bar(Vector3 from, Vector3 to, float radius, int sides, string cell) => Tube(new[] { from, to }, radius, sides, cell);

        /// <summary>A rope between two points that hangs through by this much in the middle.</summary>
        public static Vector3 Hang(Vector3 from, Vector3 to, float sag, float t) => Vector3.LerpUnclamped(from, to, t) + Vector3.down * (4f * sag * t * (1f - t));

        public void Wire(Vector3 from, Vector3 to, float sag, float radius, string cell = "cable", int sides = 3)
        {
            int steps = Mathf.Clamp(Mathf.CeilToInt(Vector3.Distance(from, to) / 1.4f), sag < 0.05f ? 1 : 4, 16);
            var points = new Vector3[steps + 1];
            for (int i = 0; i <= steps; i++) points[i] = Hang(from, to, sag, i / (float)steps);
            Tube(points, radius, sides, cell);
        }

        /// <summary>A spare length of cable, wound up and tied to something. The frame looks out of the coil.</summary>
        public void Coil(DressFrame f, float radius, int turns, float thick, float seed)
        {
            const int steps = 11;
            var points = new Vector3[turns * steps + 1];
            for (int i = 0; i < points.Length; i++)
            {
                (float s, float c) = Round(i / (float)steps);
                float wobble = radius * (1f + 0.09f * Mathf.Sin(i * 0.61f + seed));
                points[i] = f.At(c * wobble, s * wobble * 1.12f - radius * 0.1f, thick * 1.6f * Mathf.Sin(i * 0.37f + seed) + thick);
            }
            Tube(points, thick, 3, "cable");
        }

        /// <summary>A curved sheet: the point for u to the right and v upwards, both from 0 to 1, as one looks at the front.</summary>
        public void Sheet(Func<float, float, Vector3> shape, int across, int high, Rect uv, bool back = true)
        {
            int row = across + 1, first = Points.Count;
            foreach (bool turned in new[] { false, true })
            {
                if (turned && !back) return;
                int start = Points.Count;
                for (int j = 0; j <= high; j++)
                for (int i = 0; i <= across; i++)
                {
                    float u = i / (float)across, v = j / (float)high;
                    const float step = 0.02f;
                    Vector3 du = shape(Mathf.Min(1f, u + step), v) - shape(Mathf.Max(0f, u - step), v), dv = shape(u, Mathf.Min(1f, v + step)) - shape(u, Mathf.Max(0f, v - step));
                    Vector3 normal = Vector3.Cross(dv, du).normalized;
                    Points.Add(shape(u, v));
                    Normals.Add(turned ? -normal : normal);
                    Uvs.Add(new Vector2(uv.x + uv.width * u, uv.y + uv.height * v));
                }
                for (int j = 0; j < high; j++)
                for (int i = 0; i < across; i++)
                {
                    int a = start + j * row + i, b = a + row;
                    if (turned) { Triangles.Add(a); Triangles.Add(b + 1); Triangles.Add(b); Triangles.Add(a); Triangles.Add(a + 1); Triangles.Add(b + 1); }
                    else { Triangles.Add(a); Triangles.Add(b); Triangles.Add(b + 1); Triangles.Add(a); Triangles.Add(b + 1); Triangles.Add(a + 1); }
                }
            }
        }
    }
}
