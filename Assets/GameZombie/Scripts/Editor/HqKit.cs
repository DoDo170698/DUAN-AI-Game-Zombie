using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.Collections;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace GameZombie.Editor
{
    /// <summary>
    /// The library of scanned and modelled things, Hq_...: turns its list, EnvKit_HQ.json, into the materials and prefabs that the kit would make of it, under the
    /// same names. EnvKit does not know about it on purpose: the light of every scene depends on that file, and these are only pictures. A thing that is not
    /// there yet, or that came out wrong, is told in one line and left out; nothing here stops a build. Safe to run again.
    /// </summary>
    public static class HqKit
    {
        private const string Set = "HQ", MaterialFolder = BuildPaths.Materials + "/Environment", PrefabFolder = EnvKit.Folder + "/Prefabs", Pictures = BuildPaths.Root + "/Art/Textures/HQ/";
        /// <summary>The pictures of the library: a few large ones, each for all things of a kind.</summary>
        internal const string Texture = "T_Env_Hq";
        /// <summary>Pages of things that are small or that nobody looks at from near.</summary>
        private static readonly string[] Small = { "Market", "Food", "Fruit", "Kitchen", "HomeB_N" };
        /// <summary>All pictures of the library together, in megabytes: the download must stay below two gigabytes.</summary>
        private const float MostPictures = 550f;

        /// <summary>The widest side that a picture is imported with. The colour of a page stays whole; its shape and its gloss do not need that at a player's distance.</summary>
        internal static int Largest(string texture) => texture.EndsWith("_MOS", StringComparison.Ordinal) ? 1024
            : texture.StartsWith(Texture, StringComparison.Ordinal) && !texture.EndsWith("_N", StringComparison.Ordinal) && !Small.Any(texture.Contains) ? 4096 : 2048;

        // Written by JsonUtility.
#pragma warning disable 0649
        [Serializable]
        private sealed class Sheet
        {
            public EnvKit.MaterialEntry[] materials;
            public EnvKit.Piece[] pieces;
        }

        /// <summary>The same things in other paints: pages that take the place of the first colour page, and which things are on them.</summary>
        [Serializable]
        private sealed class Paints
        {
            public Page[] pages;
            public Dye[] dyes;
        }

        [Serializable]
        private sealed class Page
        {
            public string material, letter, baseMap;
        }

        [Serializable]
        private sealed class Dye
        {
            public string piece, letters;
        }
#pragma warning restore 0649

        private const string PaintFile = EnvKit.Folder + "/EnvKit_HQ_Dyes.json";

        private static Sheet s_Sheet;
        private static DateTime s_Written, s_Tried;
        private static bool s_Told;

        /// <summary>The list as it is on the disk now, or null.</summary>
        private static Sheet Read()
        {
            string file = EnvKit.SetManifest(Set);
            if (!File.Exists(file)) return s_Sheet = null;
            DateTime written = File.GetLastWriteTimeUtc(file);
            if (s_Sheet == null || s_Written != written) (s_Sheet, s_Written) = (JsonUtility.FromJson<Sheet>(File.ReadAllText(file)), written);
            return s_Sheet;
        }

        private static Paints ReadPaints()
        {
            Paints paints = File.Exists(PaintFile) ? JsonUtility.FromJson<Paints>(File.ReadAllText(PaintFile)) : null;
            return paints?.pages != null && paints.dyes != null ? paints : new Paints { pages = new Page[0], dyes = new Dye[0] };
        }

        /// <summary>This material in another paint, or itself if there is none.</summary>
        internal static Material Dyed(Material look, char dye)
        {
            if (look == null || !look.name.StartsWith("M_Env_", StringComparison.Ordinal)) return look;
            string name = look.name.Substring("M_Env_".Length), other = HqStock.Dyed(name, dye);
            return other == name ? look : EnvKit.Material(other);
        }

        private static string PrefabPath(string piece) => PrefabFolder + "/PF_Env_" + piece + ".prefab";

        /// <summary>Is this the picture of a cut-out material of the library? Its leaves must not vanish in the distance.</summary>
        internal static bool IsCutout(string texture) =>
            texture.StartsWith(Texture, StringComparison.Ordinal) && Read()?.materials.Any(m => m.alphaClip > 0f && (texture + "_").StartsWith(Path.GetFileNameWithoutExtension(m.baseMap) + "_", StringComparison.Ordinal)) == true;

        [MenuItem("GameZombie/Build Object Library")]
        public static void Build()
        {
            Sheet sheet = Read();
            if (sheet == null)
            {
                if (!s_Told) Debug.LogWarning("Object library: " + EnvKit.SetManifest(Set) + " is not there. The scenes keep the things of the kit.");
                s_Told = true;
                return;
            }
            BuildPaths.EnsureFolder(MaterialFolder);
            BuildPaths.EnsureFolder(PrefabFolder);
            var wrong = new List<string>();
            foreach (EnvKit.MaterialEntry entry in sheet.materials)
            {
                // Glass and lamps are those of the kit, which has made them already.
                if (string.IsNullOrEmpty(entry.baseMap) && AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "/" + entry.name + ".mat") != null) continue;
                try { BuildMaterial(entry); }
                catch (Exception problem) { wrong.Add(entry.name + ": " + problem.Message); }
            }
            Page[] others = ReadPaints().pages;
            foreach (Page page in others)
            {
                try
                {
                    // The first one with another colour page: shape and gloss are the same.
                    var entry = JsonUtility.FromJson<EnvKit.MaterialEntry>(JsonUtility.ToJson(sheet.materials.First(m => m.name == page.material)));
                    entry.name = page.material + "_" + page.letter;
                    entry.baseMap = page.baseMap;
                    BuildMaterial(entry);
                }
                catch (Exception problem) { wrong.Add(page.baseMap + ": " + problem.Message); }
            }
            AssetDatabase.SaveAssets();
            int made = 0;
            foreach (EnvKit.Piece piece in sheet.pieces.Where(p => string.IsNullOrEmpty(p.of)))
            {
                try
                {
                    BuildPrefab(piece, sheet.pieces.Where(p => p.of == piece.name).ToArray());
                    made++;
                }
                catch (Exception problem) { wrong.Add(piece.name + ": " + problem.Message); }
            }
            AssetDatabase.SaveAssets();
            s_Tried = s_Written;
            string[] pictures = sheet.materials.SelectMany(m => new[] { m.baseMap, m.normalMap, m.maskMap, m.emissionMap }).Concat(others.Select(page => page.baseMap)).Where(file => !string.IsNullOrEmpty(file) && File.Exists(Pictures + file)).Distinct().ToArray();
            // What was taken in before its page was named above is still as large as it was then.
            foreach (string file in pictures)
                if (AssetImporter.GetAtPath(Pictures + file) is TextureImporter importer && importer.maxTextureSize > Largest(Path.GetFileNameWithoutExtension(file))) AssetDatabase.ImportAsset(Pictures + file, ImportAssetOptions.ForceUpdate);
            // Packed pictures take one byte for a pixel, and their smaller copies a third more.
            float weight = pictures.Select(file => AssetDatabase.LoadAssetAtPath<Texture2D>(Pictures + file)).Where(picture => picture != null).Sum(picture => picture.width * (float)picture.height * 4f / 3f) / (1024f * 1024f);
            Debug.Log($"Object library built: {made} prefabs, {sheet.materials.Length} materials, {others.Length} pages in other paints, {weight:0} MB of pictures.");
            if (weight > MostPictures) Debug.LogWarning($"Object library: {weight:0} MB of pictures, not more than {MostPictures:0} were agreed. Name pages of small things in HqKit.Small.");
            if (wrong.Count > 0) Debug.LogWarning($"Object library: {wrong.Count} left out.\n" + string.Join("\n", wrong));
        }

        /// <summary>Shows the dressing what there is. Builds before that what is missing or older than its source.</summary>
        internal static void Offer()
        {
            Sheet sheet = Read();
            if (sheet == null || s_Tried != s_Written && sheet.pieces.Any(IsOld)) Build();
            HqStock.Read = Shape;
            Paints paints = ReadPaints();
            string[] pages = paints.pages.Where(page => AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "/" + page.material + "_" + page.letter + ".mat") != null).Select(page => page.material.Substring("M_Env_".Length) + "_" + page.letter).ToArray();
            Dictionary<string, string> dyes = pages.Length == 0 ? new Dictionary<string, string>() : paints.dyes.ToDictionary(dye => dye.piece, dye => dye.letters);
            HqStock.Fill(sheet == null ? Enumerable.Empty<HqThing>() : sheet.pieces.Where(p => string.IsNullOrEmpty(p.of) && p.triangles != null && AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath(p.name)) != null).Select(p => new HqThing
            {
                Name = p.name, Min = new Vector3(p.min[0], p.min[1], p.min[2]), Max = new Vector3(p.max[0], p.max[1], p.max[2]), Triangles = p.triangles, Glass = sheet.pieces.Any(pane => pane.of == p.name),
                Dyes = dyes.TryGetValue(p.name, out string letters) ? letters : ""
            }), pages);

            bool IsOld(EnvKit.Piece piece) => string.IsNullOrEmpty(piece.of) && File.Exists(piece.path) && (!File.Exists(PrefabPath(piece.name)) || File.GetLastWriteTimeUtc(PrefabPath(piece.name)) < File.GetLastWriteTimeUtc(piece.path));
        }

        // The settings are those of EnvKit: no keyword that the kit does not have already, so no new shader variant.
        private static void BuildMaterial(EnvKit.MaterialEntry entry)
        {
            Material material = EnvKit.LoadOrCreate(entry.name, "Universal Render Pipeline/Lit");
            material.enableInstancing = true;
            Color tint = string.IsNullOrEmpty(entry.baseColor) ? Color.white : EnvKit.Parse(entry.baseColor);
            material.SetColor("_BaseColor", tint);
            if (entry.kind == "glow")
            {
                EnvKit.Glow(material, EnvKit.Parse(entry.emissionColor), entry.emissionIntensity);
                return;
            }
            if (entry.kind == "glass")
            {
                // The pane is hardly seen; what shows is the reflection.
                material.SetFloat("_Smoothness", 0.94f);
                material.SetFloat("_Surface", 1f);
                material.SetFloat("_Blend", 0f);
                material.SetFloat("_BlendModePreserveSpecular", 1f);
                material.SetFloat("_SrcBlend", (float)BlendMode.One);
                material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
                material.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
                material.SetFloat("_ZWrite", 0f);
                material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                material.EnableKeyword("_ALPHAPREMULTIPLY_ON");
                material.SetOverrideTag("RenderType", "Transparent");
                material.renderQueue = (int)RenderQueue.Transparent;
                return;
            }
            Texture2D normal = Map(entry.normalMap), mask = Map(entry.maskMap), glow = Map(entry.emissionMap);
            material.SetTexture("_BaseMap", Map(entry.baseMap));
            material.SetTexture("_BumpMap", normal);
            Switch(material, "_NORMALMAP", normal != null);
            material.SetTexture("_MetallicGlossMap", mask);
            material.SetTexture("_OcclusionMap", mask);
            material.SetFloat("_Smoothness", mask != null ? 1f : 0.25f);
            material.SetFloat("_OcclusionStrength", 1f);
            Switch(material, "_METALLICSPECGLOSSMAP", mask != null);
            Switch(material, "_OCCLUSIONMAP", mask != null);
            if (glow != null)
            {
                material.SetTexture("_EmissionMap", glow);
                EnvKit.Glow(material, Color.white, entry.emissionIntensity);
            }
            if (entry.alphaClip <= 0f) return;
            material.SetFloat("_AlphaClip", 1f);
            material.SetFloat("_Cutoff", entry.alphaClip);
            material.SetFloat("_Cull", (float)CullMode.Off);
            material.EnableKeyword("_ALPHATEST_ON");
            material.renderQueue = (int)RenderQueue.AlphaTest;
            material.SetOverrideTag("RenderType", "TransparentCutout");
        }

        private static void Switch(Material material, string keyword, bool on)
        {
            if (on) material.EnableKeyword(keyword);
            else material.DisableKeyword(keyword);
        }

        private static Texture2D Map(string file) => string.IsNullOrEmpty(file) ? null : BuildPaths.Load<Texture2D>((File.Exists(Pictures + file) ? Pictures : EnvKit.Surfaces) + file);

        private static MeshRenderer[] Levels(EnvKit.Piece piece)
        {
            if (!File.Exists(piece.path)) throw new InvalidOperationException("no mesh " + piece.path);
            MeshRenderer[] levels = BuildPaths.Load<GameObject>(piece.path).GetComponentsInChildren<MeshRenderer>(true).OrderBy(r => r.name, StringComparer.Ordinal).ToArray();
            return levels.Length == piece.triangles.Length ? levels : throw new InvalidOperationException($"{levels.Length} detail levels, the list says {piece.triangles.Length}");
        }

        /// <param name="panes">Glass that belongs to it: a mesh of its own, seen from near only.</param>
        private static void BuildPrefab(EnvKit.Piece piece, EnvKit.Piece[] panes)
        {
            MeshRenderer[] levels = Levels(piece);
            Bounds bounds = levels[0].bounds;
            for (int axis = 0; axis < 3; axis++)
            {
                // A wrong axis or unit, not a rounded number.
                float wrong = Mathf.Max(Mathf.Abs(bounds.min[axis] - piece.min[axis]), Mathf.Abs(bounds.max[axis] - piece.max[axis]));
                if (wrong > 0.03f + piece.Size[axis] * 0.02f) throw new InvalidOperationException($"imported from {bounds.min} to {bounds.max}, the list says {string.Join(" ", piece.min)} to {string.Join(" ", piece.max)}");
            }
            var root = new GameObject("PF_Env_" + piece.name);
            try
            {
                var group = root.AddComponent<LODGroup>();
                var lods = new LOD[levels.Length];
                for (int i = 0; i < levels.Length; i++)
                {
                    // Seen by the probes like every prop of the kit; what is large takes part when light is baked.
                    bool large = i == 0 && Mathf.Max(piece.Size.x, piece.Size.y, piece.Size.z) > 0.9f;
                    lods[i] = new LOD(ScreenHeight(piece.name, piece.Size, i, levels.Length), new Renderer[] { Level(root.transform, "LOD" + i, levels[i], Vector3.zero, large) });
                }
                foreach (EnvKit.Piece pane in panes)
                {
                    MeshRenderer glass = Level(root.transform, "Glass", Levels(pane)[0], pane.offset != null && pane.offset.Length == 3 ? new Vector3(pane.offset[0], pane.offset[1], pane.offset[2]) : Vector3.zero, false);
                    glass.shadowCastingMode = ShadowCastingMode.Off;
                    for (int i = 0; i < Mathf.Max(1, lods.Length - 1); i++) lods[i].renderers = lods[i].renderers.Append(glass).ToArray();
                }
                group.fadeMode = LODFadeMode.CrossFade;
                group.animateCrossFading = true;
                group.SetLODs(lods);
                group.RecalculateBounds();
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath(piece.name));
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        private static MeshRenderer Level(Transform root, string name, MeshRenderer source, Vector3 offset, bool large)
        {
            var child = new GameObject(name);
            child.transform.SetParent(root, false);
            child.transform.SetLocalPositionAndRotation(offset + source.transform.position, source.transform.rotation);
            child.transform.localScale = source.transform.lossyScale;
            child.AddComponent<MeshFilter>().sharedMesh = source.GetComponent<MeshFilter>().sharedMesh;
            var renderer = child.AddComponent<MeshRenderer>();
            // By name: the materials inside the mesh file are only stand-ins.
            renderer.sharedMaterials = source.sharedMaterials.Select(slot => BuildPaths.Load<Material>(MaterialFolder + "/" + (slot != null ? slot.name : "none") + ".mat")).ToArray();
            GameObjectUtility.SetStaticEditorFlags(child, StaticEditorFlags.ReflectionProbeStatic | (large ? StaticEditorFlags.ContributeGI : 0));
            renderer.receiveGI = ReceiveGI.LightProbes;
            renderer.lightProbeUsage = LightProbeUsage.BlendProbes;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.BlendProbesAndSkybox;
            renderer.shadowCastingMode = ShadowCastingMode.On;
            return renderer;
        }

        /// <summary>The same distances as in the kit, but for the boxes that others stand on.</summary>
        private static float ScreenHeight(string name, Vector3 sizes, int level, int count)
        {
            float size = Mathf.Max(sizes.x, sizes.y, sizes.z);
            float[] distances = size > 3.5f ? new[] { 16f, 34f } : size > 1.5f ? new[] { 11f, 26f } : new[] { 6f, 15f };
            float distance = level < count - 1 ? distances[Mathf.Min(level, 1)] : HqStock.Vanish(name, sizes);
            const float tanHalfFov = 0.577f, lodBias = 2f;
            return Mathf.Clamp(size * lodBias / (2f * distance * tanHalfFov), 0.0005f, 0.95f - level * 0.05f);
        }

        /// <summary>The mesh of one level in the metres of the piece.</summary>
        private static HqShape Shape(string piece, int level)
        {
            GameObject prefab = EnvKit.Prefab(piece);
            MeshFilter filter = prefab.GetComponentsInChildren<MeshFilter>(true)[level];
            Matrix4x4 toPiece = prefab.transform.worldToLocalMatrix * filter.transform.localToWorldMatrix;
            using Mesh.MeshDataArray source = MeshUtility.AcquireReadOnlyMeshData(filter.sharedMesh);
            Mesh.MeshData data = source[0];
            using var points = new NativeArray<Vector3>(data.vertexCount, Allocator.Temp);
            using var normals = new NativeArray<Vector3>(data.vertexCount, Allocator.Temp);
            using var uvs = new NativeArray<Vector2>(data.vertexCount, Allocator.Temp);
            data.GetVertices(points);
            data.GetNormals(normals);
            data.GetUVs(0, uvs);
            Material[] looks = filter.GetComponent<MeshRenderer>().sharedMaterials;
            var parts = new (string, int[])[data.subMeshCount];
            for (int i = 0; i < parts.Length; i++)
            {
                using var corners = new NativeArray<int>(data.GetSubMesh(i).indexCount, Allocator.Temp);
                data.GetIndices(corners, i);
                parts[i] = (looks[i].name.Substring("M_Env_".Length), corners.ToArray());
            }
            return new HqShape
            {
                Points = points.Select(p => toPiece.MultiplyPoint3x4(p)).ToArray(), Normals = normals.Select(n => toPiece.MultiplyVector(n).normalized).ToArray(), Uvs = uvs.ToArray(), Parts = parts
            };
        }
    }
}
