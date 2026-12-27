using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace GameZombie.Editor
{
    /// <summary>
    /// Turns the exported environment kit into materials and prefabs. EnvKit.json, the meshes and the textures are written by
    /// tools/blender/env_unity_export.py. No prefab has a collider: LevelBuilder owns every solid shape. Safe to run again.
    /// </summary>
    public static class EnvKit
    {
        public const string Folder = BuildPaths.Root + "/Art/Environment";
        public const string Manifest = Folder + "/EnvKit.json";
        /// <summary>Pieces that only some scenes use. A change here leaves the light of the others alone.</summary>
        internal static string SetManifest(string set) => Folder + "/EnvKit_" + set + ".json";
        private static readonly string[] Sets = { "K01", "Street" };
        public const string Generated = Folder + "/Generated";
        public const string Surfaces = BuildPaths.Root + "/Art/Textures/Surfaces/", Decals = BuildPaths.Root + "/Art/Textures/Decals/";
        private const string MaterialFolder = BuildPaths.Materials + "/Environment", PrefabFolder = Folder + "/Prefabs";
        private const float BoundsTolerance = 0.03f;

        // Written by JsonUtility.
#pragma warning disable 0649
        [Serializable]
        internal sealed class MaterialEntry
        {
            public string name, kind, baseMap, normalMap, maskMap, emissionMap, baseColor, emissionColor;
            public float emissionIntensity, alphaClip, metresPerTile;
        }

        [Serializable]
        internal sealed class Piece
        {
            public string name, path, group;
            /// <summary>The piece this one belongs to, or empty, and its place on it.</summary>
            public string of;
            public float[] offset;
            public bool structural;
            public int[] triangles;
            public float[] min, max;
            public string[] slots;
            public Vector3 Size => new Vector3(max[0] - min[0], max[1] - min[1], max[2] - min[2]);
        }

        [Serializable]
        private sealed class File_
        {
            public MaterialEntry[] materials;
            public Piece[] pieces;
        }
#pragma warning restore 0649

        private static File_ s_File;
        private static Dictionary<string, Piece> s_Pieces;
        private static Dictionary<string, MaterialEntry> s_Materials;

        /// <summary>A piece and everything that belongs to it, each with its place.</summary>
        internal static IEnumerable<(string Name, Vector3 Offset)> Parts(string piece)
        {
            Read();
            return s_File.pieces.Where(p => p.name == piece || p.of == piece).Select(p => (p.name, p.of == piece ? new Vector3(p.offset[0], p.offset[1], p.offset[2]) : Vector3.zero));
        }

        internal static Piece Get(string piece)
        {
            Read();
            return s_Pieces.TryGetValue(piece, out Piece found) ? found : throw new InvalidOperationException("The kit has no piece " + piece);
        }

        public static Material Material(string shortName) => BuildPaths.Load<Material>(MaterialPath("M_Env_" + shortName));

        internal static float MetresPerTile(string shortName)
        {
            Read();
            return s_Materials["M_Env_" + shortName].metresPerTile;
        }

        public static GameObject Prefab(string piece) => BuildPaths.Load<GameObject>(PrefabPath(piece));

        [MenuItem("GameZombie/Build Environment Kit")]
        public static void Build()
        {
            s_File = null;
            Read();
            BuildPaths.EnsureFolder(MaterialFolder);
            BuildPaths.EnsureFolder(PrefabFolder);
            BuildPaths.EnsureFolder(Generated);
            foreach (MaterialEntry entry in s_File.materials) BuildMaterial(entry);
            EnvMaterials.BuildExtra();
            AssetDatabase.SaveAssets();
            AssignMaterials();
            foreach (Piece piece in s_File.pieces) BuildPrefab(piece);
            AssetDatabase.SaveAssets();
            Debug.Log("Environment kit built: " + s_File.pieces.Length + " prefabs, " + s_File.materials.Length + " materials.");
        }

        private static string MaterialPath(string name) => MaterialFolder + "/" + name + ".mat";
        private static string PrefabPath(string piece) => PrefabFolder + "/PF_Env_" + piece + ".prefab";

        private static void Read()
        {
            if (s_File != null) return;
            s_File = JsonUtility.FromJson<File_>(File.ReadAllText(Manifest));
            foreach (string set in Sets)
            {
                var more = JsonUtility.FromJson<File_>(File.ReadAllText(SetManifest(set)));
                // Two sets may bring the same glass.
                s_File.materials = s_File.materials.Concat(more.materials.Where(m => s_File.materials.All(old => old.name != m.name))).ToArray();
                s_File.pieces = s_File.pieces.Concat(more.pieces).ToArray();
            }
            s_Pieces = s_File.pieces.ToDictionary(p => p.name);
            s_Materials = s_File.materials.ToDictionary(m => m.name);
        }

        internal static Material LoadOrCreate(string name, string shader)
        {
            BuildPaths.EnsureFolder(MaterialFolder);
            Shader found = Shader.Find(shader);
            if (found == null) throw new InvalidOperationException("Shader not found: " + shader);
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath(name));
            if (material == null)
            {
                material = new Material(found);
                AssetDatabase.CreateAsset(material, MaterialPath(name));
            }
            else if (material.shader != found) material.shader = found;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void BuildMaterial(MaterialEntry entry)
        {
            if (entry.kind == "decal")
            {
                Material decal = LoadOrCreate(entry.name, "Shader Graphs/Decal");
                decal.SetTexture("Base_Map", BuildPaths.Load<Texture2D>(Decals + entry.baseMap));
                decal.SetFloat("Normal_Blend", 0f);
                decal.enableInstancing = true;
                return;
            }
            Material material = LoadOrCreate(entry.name, "Universal Render Pipeline/Lit");
            material.enableInstancing = true;
            if (entry.kind == "glow")
            {
                material.SetColor("_BaseColor", Parse(entry.baseColor));
                Glow(material, Parse(entry.emissionColor), entry.emissionIntensity);
                return;
            }
            if (entry.kind == "glass")
            {
                // The pane is hardly seen; what shows is the reflection.
                material.SetColor("_BaseColor", Parse(entry.baseColor));
                material.SetFloat("_Smoothness", 0.94f);
                Blend(material, 0);
                material.SetFloat("_BlendModePreserveSpecular", 1f);
                material.SetFloat("_SrcBlend", (float)BlendMode.One);
                material.EnableKeyword("_ALPHAPREMULTIPLY_ON");
                return;
            }
            Texture2D mask = Map(entry.maskMap);
            material.SetTexture("_BaseMap", Map(entry.baseMap));
            material.SetColor("_BaseColor", Color.white);
            material.SetTexture("_BumpMap", Map(entry.normalMap));
            material.EnableKeyword("_NORMALMAP");
            material.SetTexture("_MetallicGlossMap", mask);
            material.SetTexture("_OcclusionMap", mask);
            material.SetFloat("_Smoothness", 1f);
            material.SetFloat("_OcclusionStrength", 1f);
            material.EnableKeyword("_METALLICSPECGLOSSMAP");
            material.EnableKeyword("_OCCLUSIONMAP");
            if (entry.emissionMap != "")
            {
                material.SetTexture("_EmissionMap", Map(entry.emissionMap));
                Glow(material, Color.white, entry.emissionIntensity);
            }
            if (entry.alphaClip > 0f)
            {
                material.SetFloat("_AlphaClip", 1f);
                material.SetFloat("_Cutoff", entry.alphaClip);
                material.SetFloat("_Cull", (float)CullMode.Off);
                material.EnableKeyword("_ALPHATEST_ON");
                material.renderQueue = (int)RenderQueue.AlphaTest;
                material.SetOverrideTag("RenderType", "TransparentCutout");
            }
        }

        /// <summary>A flat patch on the ground with cut-out edges.</summary>
        internal static void Cutout(string shortName, string textures) => BuildMaterial(new MaterialEntry
        {
            name = "M_Env_" + shortName, kind = "tile", baseMap = "T_Env_" + textures + "_BC.png", normalMap = "T_Env_" + textures + "_N.png",
            maskMap = "T_Env_" + textures + "_MOS.png", emissionMap = "", alphaClip = 0.5f
        });

        /// <summary>The same, blended: water whose rim fades into the ground.</summary>
        internal static void Water(string shortName, string textures)
        {
            Cutout(shortName, textures);
            Material water = Material(shortName);
            water.SetFloat("_AlphaClip", 0f);
            water.DisableKeyword("_ALPHATEST_ON");
            // Under the light cones and the ring on the ground.
            Blend(water, -50);
        }

        private static void Blend(Material material, int queue)
        {
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_BlendModePreserveSpecular", 0f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            material.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.SetOverrideTag("RenderType", "Transparent");
            material.renderQueue = (int)RenderQueue.Transparent + queue;
        }

        internal static void Decal(string shortName) => BuildMaterial(new MaterialEntry { name = "M_Env_" + shortName, kind = "decal", baseMap = "T_Env_" + shortName + "_BC.png" });

        internal static void Glow(Material material, Color color, float intensity)
        {
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", color.linear * intensity);
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
        }

        internal static Color Parse(string html) => ColorUtility.TryParseHtmlString(html, out Color color) ? color : throw new InvalidOperationException("Not a colour: " + html);
        private static Texture2D Map(string file) => BuildPaths.Load<Texture2D>(Surfaces + file);

        /// <summary>Points the material slots of every mesh file at the shared materials, so no material is stored inside a mesh file.</summary>
        private static void AssignMaterials()
        {
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (Piece piece in s_File.pieces)
                {
                    var importer = (ModelImporter)AssetImporter.GetAtPath(piece.path);
                    if (importer == null) throw new InvalidOperationException("Missing mesh: " + piece.path);
                    Dictionary<AssetImporter.SourceAssetIdentifier, UnityEngine.Object> map = importer.GetExternalObjectMap();
                    bool changed = false;
                    foreach (string slot in piece.slots)
                    {
                        var id = new AssetImporter.SourceAssetIdentifier(typeof(Material), slot);
                        var material = BuildPaths.Load<Material>(MaterialPath(slot));
                        if (map.TryGetValue(id, out UnityEngine.Object current) && current == material) continue;
                        importer.AddRemap(id, material);
                        changed = true;
                    }
                    if (changed) importer.SaveAndReimport();
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }
        }

        private static void BuildPrefab(Piece piece)
        {
            var model = BuildPaths.Load<GameObject>(piece.path);
            MeshRenderer[] levels = model.GetComponentsInChildren<MeshRenderer>(true).OrderBy(r => r.name, StringComparer.Ordinal).ToArray();
            if (levels.Length != piece.triangles.Length)
                throw new InvalidOperationException(piece.name + " has " + levels.Length + " detail levels, the kit says " + piece.triangles.Length);
            CheckBounds(piece, levels[0]);

            // Ground floors carry lightmaps. A second detail level would need its own, and the switch would flicker, so they keep one.
            bool single = piece.structural && piece.group != "tầng trên" || levels.Length == 1;
            var root = new GameObject("PF_Env_" + piece.name);
            if (single) Level(root, levels[0], piece, true);
            else
            {
                var group = root.AddComponent<LODGroup>();
                var lods = new LOD[levels.Length];
                for (int i = 0; i < levels.Length; i++)
                {
                    var child = new GameObject("LOD" + i);
                    child.transform.SetParent(root.transform, false);
                    lods[i] = new LOD(ScreenHeight(piece, i, levels.Length), new Renderer[] { Level(child, levels[i], piece, i == 0) });
                }
                group.fadeMode = LODFadeMode.CrossFade;
                group.animateCrossFading = true;
                group.SetLODs(lods);
                group.RecalculateBounds();
            }
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath(piece.name));
            UnityEngine.Object.DestroyImmediate(root);
        }

        private static MeshRenderer Level(GameObject host, MeshRenderer source, Piece piece, bool first)
        {
            host.AddComponent<MeshFilter>().sharedMesh = source.GetComponent<MeshFilter>().sharedMesh;
            var renderer = host.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = source.sharedMaterials;
            foreach (Material material in renderer.sharedMaterials)
                if (material == null || !material.name.StartsWith("M_Env_", StringComparison.Ordinal))
                    throw new InvalidOperationException(piece.name + " has a slot without a kit material.");
            bool lightmapped = piece.structural && piece.group != "tầng trên";
            bool large = Mathf.Max(piece.Size.x, piece.Size.y, piece.Size.z) > 0.9f && string.IsNullOrEmpty(piece.of);
            StaticEditorFlags flags = StaticEditorFlags.ReflectionProbeStatic;
            if (first && (lightmapped || large)) flags |= StaticEditorFlags.ContributeGI;
            GameObjectUtility.SetStaticEditorFlags(host, flags);
            renderer.receiveGI = lightmapped ? ReceiveGI.Lightmaps : ReceiveGI.LightProbes;
            renderer.lightProbeUsage = LightProbeUsage.BlendProbes;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.BlendProbesAndSkybox;
            // Walls have one side; seen from behind they still have to stop the moon.
            renderer.shadowCastingMode = piece.structural && piece.group != "nền" ? ShadowCastingMode.TwoSided : ShadowCastingMode.On;
            if (piece.group == "nền" || piece.name.StartsWith("Debris", StringComparison.Ordinal) || piece.name.EndsWith("_Glass", StringComparison.Ordinal)) renderer.shadowCastingMode = ShadowCastingMode.Off;
            return renderer;
        }

        /// <summary>Screen height at which a level ends, from the distance in metres where its triangles stop being visible.</summary>
        private static float ScreenHeight(Piece piece, int level, int count)
        {
            float size = Mathf.Max(piece.Size.x, piece.Size.y, piece.Size.z);
            float[] distances = size > 3.5f ? new[] { 16f, 34f } : size > 1.5f ? new[] { 11f, 26f } : new[] { 6f, 15f };
            float distance = level < count - 1 ? distances[Mathf.Min(level, 1)] : Mathf.Clamp(size * 55f, 28f, 400f);
            const float tanHalfFov = 0.577f;
            return Mathf.Clamp(size * QualitySettings.lodBias / (2f * distance * tanHalfFov), 0.0005f, 0.95f - level * 0.05f);
        }

        /// <summary>Catches a wrong axis or unit before a whole level is built from it.</summary>
        private static void CheckBounds(Piece piece, MeshRenderer renderer)
        {
            Bounds bounds = renderer.bounds;
            for (int axis = 0; axis < 3; axis++)
                if (Mathf.Abs(bounds.min[axis] - piece.min[axis]) > BoundsTolerance || Mathf.Abs(bounds.max[axis] - piece.max[axis]) > BoundsTolerance)
                    throw new InvalidOperationException(piece.name + " is imported with bounds " + bounds.min + ".." + bounds.max + ", expected " +
                        string.Join(",", piece.min) + " .. " + string.Join(",", piece.max));
        }
    }
}
