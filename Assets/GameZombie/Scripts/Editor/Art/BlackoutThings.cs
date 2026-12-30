using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Flame = GameZombie.Editor.BlackoutLook.Flame;
using Kind = GameZombie.Editor.BlackoutLook.Kind;

namespace GameZombie.Editor
{
    /// <summary>
    /// What burns when the power is out, made here because the kit has none of it: candles on a saucer, the storm lantern every
    /// Vietnamese household keeps for such nights, the box with two heads and a battery, the sign over a way out, a work lamp on a
    /// mast. Pictures only. One mesh of each for all scenes, made anew under its old name, so the baked light does not depend on it.
    /// </summary>
    internal static class BlackoutThings
    {
        private const string Asset = EnvKit.Generated + "/Blackout_Meshes.asset", Lit = "Universal Render Pipeline/Lit";
        private const string Fire = "BlackoutFlame", Wax = "BlackoutWax", Lamp = "BlackoutLamp", Tail = "BlackoutTail", Case = "BlackoutCase", Panel = "BlackoutExit", Words = "BlackoutWords";
        internal const string Ember = "BlackoutEmber", BeamCone = "BlackoutBeam";
        internal const float MastHeight = 2.3f;
        internal static readonly Color ExitGreen = new Color32(0x4C, 0xFF, 0x9A, 0xFF);

        /// <summary>From the bottom of the tank to the flame, and to the top of the handle.</summary>
        private const float FlameUp = 0.12f, HandleUp = 0.33f;
        private static readonly Dictionary<string, (Mesh Mesh, Material[] Looks)> s_Made = new Dictionary<string, (Mesh, Material[])>();

        public static void Build()
        {
            BuildPaths.EnsureFolder(EnvKit.Generated);
            Glow(Fire, new Color32(0xFF, 0xA8, 0x48, 0xFF), 8f);
            Glow(Lamp, new Color32(0xF4, 0xF6, 0xFF, 0xFF), 9f);
            Glow(Tail, new Color32(0xFF, 0x24, 0x14, 0xFF), 3f);
            Glow(Panel, new Color32(0x18, 0xB8, 0x62, 0xFF), 0.9f);
            Glow(Words, new Color32(0xEC, 0xFF, 0xF4, 0xFF), 2.2f);
            Glow(Ember, new Color32(0xFF, 0x7E, 0x32, 0xFF), 0.9f);
            // The upper end of a candle that burns shines through.
            Glow(Wax, new Color32(0xFF, 0x9A, 0x48, 0xFF), 0.1f, new Color(0.86f, 0.82f, 0.72f), 0.4f);
            Glow(Case, Color.black, 0f, new Color(0.74f, 0.74f, 0.7f), 0.35f);
            Material cone = EnvKit.LoadOrCreate("M_Env_" + BeamCone, "GameZombie/LightCone");
            cone.SetColor("_Color", new Color32(0xFF, 0xE8, 0xC4, 0xFF));
            cone.SetFloat("_Strength", 0.05f);
            cone.SetFloat("_FadeNear", 2.5f);
            cone.SetFloat("_Rim", 1.6f);
            s_Made.Clear();
            Candles();
            Lantern();
            Battery();
            Exit();
            Mast();
        }

        private static void Glow(string name, Color colour, float strength, Color? skin = null, float shine = 0.5f)
        {
            Material material = EnvKit.LoadOrCreate("M_Env_" + name, Lit);
            material.enableInstancing = true;
            material.SetColor("_BaseColor", skin ?? new Color(0.06f, 0.06f, 0.06f));
            material.SetFloat("_Smoothness", shine);
            if (strength > 0f) EnvKit.Glow(material, colour, strength);
        }

        // ---- Put into a scene

        public static void Show(Transform parent, Flame flame)
        {
            Vector3 up = Vector3.up, front = flame.Front;
            switch (flame.Kind)
            {
                case Kind.Candles: Put("Candles", parent, flame.Place, flame.Yaw); break;
                case Kind.Lantern: Put("Lantern", parent, flame.Place, flame.Yaw); break;
                case Kind.Hanging:
                    Put("Lantern", parent, flame.Place - up * FlameUp, flame.Yaw);
                    Rod(parent, flame.Place + up * (HandleUp - FlameUp), flame.Place + up * flame.Reach, 0.007f);
                    break;
                case Kind.OnWall:
                    // On a bent nail, a hand's breadth from the plaster.
                    Vector3 handle = flame.Place + front * 0.17f + up * (HandleUp - FlameUp);
                    Put("Lantern", parent, handle - up * HandleUp, flame.Yaw);
                    Rod(parent, flame.Place + up * (HandleUp - FlameUp), handle, 0.012f);
                    break;
                case Kind.Battery: Put("Battery Lamp", parent, flame.Place, flame.Yaw); break;
                case Kind.Exit: Put("Exit Sign", parent, flame.Place, flame.Yaw); break;
            }
        }

        public static void Mast(Transform parent, Vector3 foot, float yaw)
        {
            // Made for the ground; on the bed of a tricycle the same lamp has a shorter pole.
            GameObject head = Put("Work Lamp", parent, new Vector3(foot.x, MastHeight, foot.z), yaw);
            Rod(head.transform.parent, foot, head.transform.position, 0.036f);
        }

        /// <summary>The lamp in front and the red one behind of a motorbike that faces along its own x.</summary>
        public static void Headlamp(Transform parent, Vector3 nose, Vector3 tail, float yaw)
        {
            EnvLevelArt.Glowing(parent, "Headlight Lens", nose, new Vector3(0.13f, 0.13f, 0.13f), Lamp);
            EnvLevelArt.Shape(parent, "Tail Lamp", PrimitiveType.Cube, tail, new Vector3(0.03f, 0.05f, 0.1f), Tail, yaw);
        }

        private static GameObject Put(string thing, Transform parent, Vector3 place, float yaw)
        {
            var host = new GameObject(thing);
            host.transform.SetParent(parent, false);
            host.transform.SetPositionAndRotation(place, Quaternion.Euler(0f, yaw, 0f));
            host.AddComponent<MeshFilter>().sharedMesh = s_Made[thing].Mesh;
            var renderer = host.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = s_Made[thing].Looks;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            GameObjectUtility.SetStaticEditorFlags(host, StaticEditorFlags.ReflectionProbeStatic);
            return host;
        }

        private static void Rod(Transform parent, Vector3 from, Vector3 to, float thick)
        {
            float length = Vector3.Distance(from, to);
            if (length < 0.02f) return;
            EnvLevelArt.Shape(parent, "Rod", PrimitiveType.Cylinder, (from + to) * 0.5f, new Vector3(thick, length * 0.5f, thick), EnvMaterials.Wire);
            parent.GetChild(parent.childCount - 1).rotation = Quaternion.FromToRotation(Vector3.up, to - from);
        }

        // ---- The meshes

        private static void Candles()
        {
            var model = new Model();
            model.Lathe("MetalGrey", 14, 0f, 0f, 0.07f, 0f, 0.088f, 0.012f, 0.084f, 0.014f, 0.066f, 0.004f, 0f, 0.004f);
            foreach ((float x, float z, float tall) in new[] { (-0.03f, 0.012f, 0.115f), (0.032f, 0.022f, 0.078f), (0.006f, -0.036f, 0.05f) })
            {
                model.At = new Vector3(x, 0.004f, z);
                model.Lathe(Wax, 9, 0.02f, 0f, 0.0155f, 0.008f, 0.0145f, tall, 0.009f, tall + 0.002f, 0f, tall - 0.002f);
                Flicker(model, new Vector3(x, tall + 0.008f, z), 1f);
            }
            Keep("Candles", model);
        }

        private static void Flicker(Model model, Vector3 foot, float size)
        {
            model.At = foot;
            model.Lathe(Fire, 7, 0f, 0f, 0.0065f * size, 0.008f * size, 0.0075f * size, 0.017f * size, 0.004f * size, 0.031f * size, 0f, 0.044f * size);
            model.At = Vector3.zero;
        }

        private static void Lantern()
        {
            var model = new Model();
            // Tank, burner, the cap with its chimney.
            model.Lathe("MetalGrey", 16, 0f, 0f, 0.07f, 0f, 0.076f, 0.006f, 0.076f, 0.038f, 0.062f, 0.052f, 0.03f, 0.058f, 0.03f, 0.074f, 0f, 0.076f);
            model.Lathe("MetalGrey", 16, 0.042f, 0.196f, 0.048f, 0.2f, 0.034f, 0.222f, 0.03f, 0.24f, 0.036f, 0.246f, 0.02f, 0.256f, 0f, 0.258f);
            model.Lathe("GlassClear", 16, 0.032f, 0.076f, 0.05f, 0.106f, 0.053f, 0.13f, 0.046f, 0.166f, 0.038f, 0.198f);
            foreach (float side in new[] { -1f, 1f })
            {
                // The two pipes that carry the globe.
                model.Bar("MetalGrey", new Vector3(side * 0.07f, 0.03f, 0f), new Vector3(side * 0.078f, 0.17f, 0f), 0.009f);
                model.Bar("MetalGrey", new Vector3(side * 0.078f, 0.17f, 0f), new Vector3(side * 0.044f, 0.212f, 0f), 0.009f);
            }
            Vector3 Ring(int i) => new Vector3(-Mathf.Cos(i * Mathf.PI / 8f) * 0.066f, 0.2f + Mathf.Sin(i * Mathf.PI / 8f) * (HandleUp - 0.2f), 0f);
            for (int i = 0; i < 8; i++) model.Bar("WireBlack", Ring(i), Ring(i + 1), 0.004f);
            Flicker(model, new Vector3(0f, 0.09f, 0f), 1.25f);
            Keep("Lantern", model);
        }

        private static void Battery()
        {
            var model = new Model();
            model.Box(Case, new Vector3(0f, 0f, 0.035f), new Vector3(0.27f, 0.13f, 0.07f));
            model.Box(Panel, new Vector3(0.105f, -0.045f, 0.071f), new Vector3(0.012f, 0.012f, 0.004f));
            foreach (float side in new[] { -1f, 1f })
            {
                model.Bar(Case, new Vector3(side * 0.075f, 0.06f, 0.04f), new Vector3(side * 0.085f, 0.1f, 0.045f), 0.018f);
                // The heads look down and to both sides.
                model.At = new Vector3(side * 0.09f, 0.125f, 0.03f);
                model.Turned = Quaternion.Euler(118f, side * 24f, 0f);
                model.Lathe(Case, 14, 0f, -0.03f, 0.03f, -0.028f, 0.047f, 0.02f, 0.047f, 0.034f, 0.041f, 0.034f);
                model.Lathe(Lamp, 14, 0.041f, 0.031f, 0f, 0.036f);
                model.Turned = Quaternion.identity;
                model.At = Vector3.zero;
            }
            Keep("Battery Lamp", model);
        }

        // Points on a grid of 4 x 6, as in HandPaint; a letter with a mark is the letter and its marks.
        private static readonly string[] Letters = { "06 00 40", "10 01 05 16 36 45 41 30 10|07 18 27|29 48", "20 26", "", "00 06 36 45 44 33 03|23 40", "00 26 40|12 32" };

        private static void Exit()
        {
            var model = new Model();
            model.Box(Case, new Vector3(0f, 0f, 0.022f), new Vector3(0.48f, 0.21f, 0.044f));
            model.Box(Panel, new Vector3(0f, 0f, 0.046f), new Vector3(0.45f, 0.18f, 0.006f));
            const float cell = 0.0155f;
            float x = -Letters.Sum(letter => letter == "" ? 2.4f : 5.6f) * 0.5f + 0.8f;
            foreach (string letter in Letters)
            {
                foreach (string stroke in letter.Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    // Whoever stands before the sign sees its x run to the left.
                    Vector3[] way = stroke.Split(' ').Select(point => new Vector3(-(x + point[0] - '0') * cell, (point[1] - '0' - 3.9f) * cell, 0.0505f)).ToArray();
                    for (int i = 1; i < way.Length; i++) model.Bar(Words, way[i - 1], way[i], 0.011f, 0.003f);
                }
                x += letter == "" ? 2.4f : 5.6f;
            }
            Keep("Exit Sign", model);
        }

        private static void Mast()
        {
            var model = new Model { Turned = Quaternion.Euler(17f, 0f, 0f) };
            model.Box("MetalGrey", new Vector3(0f, 0f, 0.03f), new Vector3(0.34f, 0.24f, 0.09f));
            model.Box(Lamp, new Vector3(0f, 0f, 0.077f), new Vector3(0.29f, 0.19f, 0.006f));
            foreach (float side in new[] { -1f, 1f }) model.Box("MetalGrey", new Vector3(side * 0.18f, 0f, 0.02f), new Vector3(0.014f, 0.1f, 0.05f));
            Keep("Work Lamp", model);
        }

        private static void Keep(string name, Model model)
        {
            var mesh = AssetDatabase.LoadAllAssetsAtPath(Asset).OfType<Mesh>().FirstOrDefault(old => old.name == name);
            bool fresh = mesh == null;
            if (fresh) mesh = new Mesh { name = name };
            string[] looks = model.Fill(mesh);
            if (!fresh) EditorUtility.SetDirty(mesh);
            else if (AssetDatabase.LoadMainAssetAtPath(Asset) == null) AssetDatabase.CreateAsset(mesh, Asset);
            else AssetDatabase.AddObjectToAsset(mesh, Asset);
            s_Made[name] = (mesh, looks.Select(EnvKit.Material).ToArray());
        }

        /// <summary>One mesh of turned and square parts, each with its material.</summary>
        private sealed class Model
        {
            /// <summary>Where the next part stands and how it is turned.</summary>
            public Vector3 At;
            public Quaternion Turned = Quaternion.identity;

            private readonly List<Vector3> _points = new List<Vector3>(), _normals = new List<Vector3>();
            private readonly List<Vector2> _uvs = new List<Vector2>();
            private readonly List<(string Look, List<int> Corners)> _parts = new List<(string, List<int>)>();

            private List<int> Part(string look)
            {
                int found = _parts.FindIndex(part => part.Look == look);
                if (found < 0) _parts.Add((look, new List<int>()));
                return _parts[found < 0 ? _parts.Count - 1 : found].Corners;
            }

            private int Point(Vector3 place, Vector3 normal, Vector2 uv)
            {
                _points.Add(At + Turned * place);
                _normals.Add(Turned * normal);
                _uvs.Add(uv);
                return _points.Count - 1;
            }

            /// <summary>Radius and height in turns, from the foot up along the outside. Every edge of the outline stays sharp.</summary>
            public void Lathe(string look, int sides, params float[] outline)
            {
                List<int> corners = Part(look);
                for (int i = 0; i + 3 < outline.Length; i += 2)
                {
                    float r0 = outline[i], y0 = outline[i + 1], r1 = outline[i + 2], y1 = outline[i + 3];
                    Vector2 slope = new Vector2(y1 - y0, r0 - r1).normalized;
                    int first = _points.Count;
                    for (int side = 0; side <= sides; side++)
                    {
                        float turn = side * Mathf.PI * 2f / sides;
                        var outward = new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn));
                        Vector3 normal = outward * slope.x + Vector3.up * slope.y;
                        Point(outward * r0 + Vector3.up * y0, normal, new Vector2(turn * 0.04f, y0) * 0.5f);
                        Point(outward * r1 + Vector3.up * y1, normal, new Vector2(turn * 0.04f, y1) * 0.5f);
                    }
                    for (int side = 0; side < sides; side++)
                    {
                        int a = first + side * 2;
                        if (r0 > 0f) corners.AddRange(new[] { a, a + 1, a + 2 });
                        if (r1 > 0f) corners.AddRange(new[] { a + 2, a + 1, a + 3 });
                    }
                }
            }

            public void Box(string look, Vector3 middle, Vector3 size) =>
                Bar(look, middle - Vector3.right * size.x * 0.5f, middle + Vector3.right * size.x * 0.5f, size.y, size.z);

            public void Bar(string look, Vector3 from, Vector3 to, float thick) => Bar(look, from, to, thick, thick);

            public void Bar(string look, Vector3 from, Vector3 to, float height, float depth)
            {
                List<int> corners = Part(look);
                Vector3 along = (to - from).normalized, side = Mathf.Abs(along.z) > 0.9f ? Vector3.right : Vector3.forward, up = Vector3.Cross(side, along).normalized;
                side = Vector3.Cross(along, up) * (depth * 0.5f);
                up *= height * 0.5f;
                Vector3[] ring = { side + up, up - side, -side - up, side - up };
                for (int i = 0; i < 4; i++)
                {
                    Vector3 a = ring[i], b = ring[(i + 1) % 4];
                    Quad(corners, from + a, to + a, to + b, from + b, (a + b).normalized);
                }
                Quad(corners, from + ring[0], from + ring[1], from + ring[2], from + ring[3], -along);
                Quad(corners, to + ring[0], to + ring[1], to + ring[2], to + ring[3], along);
            }

            private void Quad(List<int> corners, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal)
            {
                Vector3 right = (b - a).normalized, up = Vector3.Cross(normal, right);
                int first = _points.Count;
                foreach (Vector3 point in new[] { a, b, c, d }) Point(point, normal, new Vector2(Vector3.Dot(point, right), Vector3.Dot(point, up)) * 0.5f);
                bool turned = Vector3.Dot(Vector3.Cross(b - a, c - a), normal) < 0f;
                corners.AddRange(turned ? new[] { first, first + 2, first + 1, first, first + 3, first + 2 } : new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
            }

            /// <summary>The materials of the parts, in their order in the mesh.</summary>
            public string[] Fill(Mesh mesh)
            {
                mesh.Clear();
                mesh.SetVertices(_points);
                mesh.SetNormals(_normals);
                mesh.SetUVs(0, _uvs);
                mesh.subMeshCount = _parts.Count;
                for (int i = 0; i < _parts.Count; i++) mesh.SetTriangles(_parts[i].Corners, i);
                mesh.RecalculateTangents();
                mesh.RecalculateBounds();
                return _parts.Select(part => part.Look).ToArray();
            }
        }
    }
}
