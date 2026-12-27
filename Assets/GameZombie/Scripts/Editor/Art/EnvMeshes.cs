using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace GameZombie.Editor
{
    /// <summary>Meshes that depend on the plan of a level: floors, the bodies of buildings, light cones. Stored in one asset per scene.</summary>
    internal static class EnvMeshes
    {
        private static string s_Path;
        private static Mesh s_Cone, s_Ring;

        /// <summary>Starts the asset over. Called once per scene, before its first mesh.</summary>
        public static void Reset(string scene)
        {
            s_Path = EnvKit.Generated + "/" + scene + "_Meshes.asset";
            BuildPaths.EnsureFolder(EnvKit.Generated);
            AssetDatabase.DeleteAsset(s_Path);
            s_Cone = s_Ring = null;
        }

        /// <summary>Goes on with the meshes of the last build.</summary>
        public static void Use(string scene)
        {
            s_Path = EnvKit.Generated + "/" + scene + "_Meshes.asset";
            Mesh Find(string name) => Array.Find(AssetDatabase.LoadAllAssetsAtPath(s_Path), asset => asset is Mesh && asset.name == name) as Mesh;
            s_Cone = Find("Light Cone");
            s_Ring = Find("Zone Ring");
        }

        /// <summary>A flat rectangle on the ground: middle, size, turn and its part of the texture.</summary>
        internal readonly struct Patch
        {
            public readonly Vector3 Middle;
            public readonly Vector2 Size;
            public readonly float Yaw;
            public readonly Rect Uv;
            public Patch(Vector3 middle, Vector2 size, float yaw, Rect uv) => (Middle, Size, Yaw, Uv) = (middle, size, yaw, uv);
        }

        /// <summary>All patches of one kind in a zone as one mesh, a few millimetres above the floor.</summary>
        public static void Patches(Transform parent, string name, List<Patch> patches, string material, float height)
        {
            if (patches.Count == 0) return;
            var vertices = new List<Vector3>();
            var uv = new List<Vector2>();
            var light = new List<Vector2>();
            var triangles = new List<int>();
            int cells = Mathf.CeilToInt(Mathf.Sqrt(patches.Count));
            for (int i = 0; i < patches.Count; i++)
            {
                Patch patch = patches[i];
                int first = vertices.Count;
                foreach (Vector2 corner in new[] { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f) })
                {
                    vertices.Add(patch.Middle + Quaternion.Euler(0f, patch.Yaw, 0f) * new Vector3((corner.x - 0.5f) * patch.Size.x, height, (corner.y - 0.5f) * patch.Size.y));
                    uv.Add(patch.Uv.position + Vector2.Scale(corner, patch.Uv.size));
                    light.Add((new Vector2(i % cells, i / cells) + Vector2.one * 0.08f + corner * 0.84f) / cells);
                }
                triangles.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
            }
            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.SetUVs(1, light);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            Show(parent, name, Store(mesh), EnvKit.Material(material), ReceiveGI.Lightmaps, StaticEditorFlags.ContributeGI | StaticEditorFlags.ReflectionProbeStatic, ShadowCastingMode.Off);
        }

        private static Mesh Store(Mesh mesh)
        {
            if (AssetDatabase.LoadMainAssetAtPath(s_Path) == null) AssetDatabase.CreateAsset(mesh, s_Path);
            else AssetDatabase.AddObjectToAsset(mesh, s_Path);
            return mesh;
        }

        private static MeshRenderer Show(Transform parent, string name, Mesh mesh, Material material, ReceiveGI receive, StaticEditorFlags flags, ShadowCastingMode shadows)
        {
            var host = new GameObject(name);
            host.transform.SetParent(parent, false);
            host.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = host.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            GameObjectUtility.SetStaticEditorFlags(host, flags);
            renderer.receiveGI = receive;
            renderer.shadowCastingMode = shadows;
            return renderer;
        }

        /// <summary>A flat floor with its top at zero. The texture runs in world metres, so neighbouring zones match.</summary>
        public static void Floor(Transform parent, string zone, float x0, float x1, float z0, float z1, string material)
        {
            float tile = EnvKit.MetresPerTile(material);
            var mesh = new Mesh { name = "Floor " + zone };
            mesh.vertices = new[] { new Vector3(x0, 0f, z0), new Vector3(x0, 0f, z1), new Vector3(x1, 0f, z1), new Vector3(x1, 0f, z0) };
            mesh.uv = Array.ConvertAll(mesh.vertices, p => new Vector2(p.x, p.z) / tile);
            mesh.uv2 = new[] { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f) };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            Show(parent, "Floor", Store(mesh), EnvKit.Material(material), ReceiveGI.Lightmaps, StaticEditorFlags.ContributeGI | StaticEditorFlags.ReflectionProbeStatic, ShadowCastingMode.Off);
        }

        /// <summary>The bodies behind the upper fronts: they close the skyline and stop the moon.</summary>
        public static void Mass(Transform parent, string name, List<Bounds> blocks)
        {
            if (blocks.Count == 0) return;
            float tile = EnvKit.MetresPerTile("PlasterCement");
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uv = new List<Vector2>();
            var triangles = new List<int>();
            foreach (Bounds block in blocks)
            foreach (Vector3 normal in new[] { Vector3.left, Vector3.right, Vector3.forward, Vector3.back, Vector3.up, Vector3.down })
            {
                Vector3 up = Mathf.Abs(normal.y) > 0.5f ? Vector3.forward : Vector3.up, right = Vector3.Cross(up, normal);
                Vector3 e = block.extents;
                Vector3 u = right * Mathf.Abs(Vector3.Dot(right, e)), v = up * Mathf.Abs(Vector3.Dot(up, e)), middle = block.center + Vector3.Scale(normal, e);
                int first = vertices.Count;
                foreach (Vector3 corner in new[] { middle - u - v, middle - u + v, middle + u + v, middle + u - v })
                {
                    vertices.Add(corner);
                    normals.Add(normal);
                    uv.Add(new Vector2(Vector3.Dot(corner, right), Vector3.Dot(corner, up)) / tile);
                }
                triangles.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
            }
            var mesh = new Mesh { name = "Mass " + name };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(triangles, 0);
            if (Vector3.Dot(Vector3.Cross(vertices[1] - vertices[0], vertices[2] - vertices[0]), normals[0]) < 0f)
            {
                triangles.Reverse();
                mesh.SetTriangles(triangles, 0);
            }
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            Show(parent, "Body " + name, Store(mesh), EnvKit.Material("PlasterCement"), ReceiveGI.LightProbes, StaticEditorFlags.ContributeGI | StaticEditorFlags.ReflectionProbeStatic,
                ShadowCastingMode.TwoSided);
        }

        /// <summary>A shell of light one metre high and one metre wide at its foot; its top sits at the origin.</summary>
        public static MeshRenderer Cone(Transform parent, Vector3 lamp, Quaternion rotation, float radius, float length, string material)
        {
            if (s_Cone == null) s_Cone = Store(Shell("Light Cone", 24, 6, t => Mathf.Lerp(0.07f, 1f, t), t => -t, t => Mathf.Pow(1f - t, 1.4f)));
            MeshRenderer cone = Show(parent, "Light Cone", s_Cone, EnvKit.Material(material), ReceiveGI.LightProbes, 0, ShadowCastingMode.Off);
            cone.receiveShadows = false;
            cone.transform.SetPositionAndRotation(lamp, rotation);
            cone.transform.localScale = new Vector3(radius, length, radius);
            return cone;
        }

        /// <summary>A low wall of light, radius one and height one.</summary>
        public static Mesh Ring()
        {
            if (s_Ring == null) s_Ring = Store(Shell("Zone Ring", 64, 4, t => 1f, t => t, t => (1f - t) * (1f - t)));
            return s_Ring;
        }

        private static Mesh Shell(string name, int around, int steps, Func<float, float> radius, Func<float, float> height, Func<float, float> brightness)
        {
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var colours = new List<Color>();
            var triangles = new List<int>();
            for (int step = 0; step <= steps; step++)
            for (int i = 0; i <= around; i++)
            {
                float t = step / (float)steps, angle = i * Mathf.PI * 2f / around;
                var outward = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                vertices.Add(outward * radius(t) + Vector3.up * height(t));
                normals.Add(outward);
                colours.Add(new Color(1f, 1f, 1f, brightness(t)));
                if (step == steps || i == around) continue;
                int a = step * (around + 1) + i, b = a + around + 1;
                triangles.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
            }
            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetColors(colours);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
