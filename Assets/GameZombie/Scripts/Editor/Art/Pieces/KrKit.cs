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
    /// The pieces that only the karaoke house has, Kr_...: makes the materials and prefabs of EnvKit_Karaoke.json under the names of the
    /// kit, and hands <see cref="KaraokeArt"/> the places and lamps that stand in the same file. tools/blender/karaoke_export.py writes
    /// it together with the meshes. EnvKit does not know about it on purpose: the light of every scene depends on that file.
    /// Safe to run again.
    /// </summary>
    public static class KrKit
    {
        internal const string Set = "Karaoke";
        private const string MaterialFolder = BuildPaths.Materials + "/Environment", PrefabFolder = EnvKit.Folder + "/Prefabs";

        // Written by JsonUtility.
#pragma warning disable 0649
        [Serializable]
        internal sealed class Thing
        {
            public string name, path;
            public bool structural;
            /// <summary>How fine the light on it is baked, against the walls of the kit.</summary>
            public float lightmap;
            public int[] triangles;
            public float[] min, max;
            public float Largest => Mathf.Max(max[0] - min[0], max[1] - min[1], max[2] - min[2]);
        }

        [Serializable]
        internal sealed class Spot
        {
            public string piece, zone;
            public float x, y, z, yaw, tilt, roll;
            public float[] scale;
            /// <summary>"KrLeatherBlack>KrLeatherPink": the slot and what is in it here.</summary>
            public string[] swap;
        }

        [Serializable]
        internal sealed class Lamp
        {
            public string kind, zone, colour;
            public float x, y, z, yaw, pitch, w, h, value, reach, angle;
            public bool live;
        }

        [Serializable]
        internal sealed class Mark
        {
            public string material, zone;
            public float x, y, z, yaw, pitch, turn, w, h;
        }

        [Serializable]
        internal sealed class Sheet
        {
            public EnvKit.MaterialEntry[] materials;
            public Thing[] pieces;
            public Spot[] places;
            public Lamp[] lamps;
            public Mark[] marks;
        }
#pragma warning restore 0649

        private static Sheet s_Sheet;
        private static DateTime s_Written;

        internal static string Manifest => EnvKit.SetManifest(Set);

        /// <summary>The list as it is on the disk now, or null.</summary>
        internal static Sheet Read()
        {
            if (!File.Exists(Manifest)) return s_Sheet = null;
            DateTime written = File.GetLastWriteTimeUtc(Manifest);
            if (s_Sheet == null || s_Written != written) (s_Sheet, s_Written) = (JsonUtility.FromJson<Sheet>(File.ReadAllText(Manifest)), written);
            return s_Sheet;
        }

        internal static bool Has(string piece) => AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath(piece)) != null;

        private static string PrefabPath(string piece) => PrefabFolder + "/PF_Env_" + piece + ".prefab";

        /// <summary>Before a stage with the house is built: makes the kit if a part of it is missing or older than its mesh.</summary>
        internal static void Offer()
        {
            if (Read()?.pieces.Any(IsOld) == true) Build();

            bool IsOld(Thing piece) => !File.Exists(PrefabPath(piece.name)) || File.GetLastWriteTimeUtc(PrefabPath(piece.name)) < File.GetLastWriteTimeUtc(piece.path);
        }

        [MenuItem("GameZombie/Build Karaoke Kit")]
        public static void Build()
        {
            Sheet sheet = Read();
            if (sheet == null)
            {
                Debug.LogWarning("Karaoke kit: " + Manifest + " is not there.");
                return;
            }
            BuildPaths.EnsureFolder(MaterialFolder);
            BuildPaths.EnsureFolder(PrefabFolder);
            foreach (EnvKit.MaterialEntry entry in sheet.materials) BuildMaterial(entry);
            AssetDatabase.SaveAssets();
            foreach (Thing piece in sheet.pieces) BuildPrefab(piece);
            AssetDatabase.SaveAssets();
            Debug.Log($"Karaoke kit built: {sheet.pieces.Length} prefabs, {sheet.materials.Length} materials.");
        }

        // The settings are those of EnvKit: no keyword that the kit does not have already, so no new shader variant.
        private static void BuildMaterial(EnvKit.MaterialEntry entry)
        {
            // Clear glass is the same as in the kit, which may have made it already.
            if (entry.kind == "glass" && AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "/" + entry.name + ".mat") != null) return;
            if (entry.kind == "decal")
            {
                Material decal = EnvKit.LoadOrCreate(entry.name, "Shader Graphs/Decal");
                decal.SetTexture("Base_Map", BuildPaths.Load<Texture2D>(EnvKit.Decals + entry.baseMap));
                decal.SetFloat("Normal_Blend", 0f);
                decal.enableInstancing = true;
                return;
            }
            Material material = EnvKit.LoadOrCreate(entry.name, "Universal Render Pipeline/Lit");
            material.enableInstancing = true;
            material.SetColor("_BaseColor", string.IsNullOrEmpty(entry.baseColor) ? Color.white : EnvKit.Parse(entry.baseColor));
            switch (entry.kind)
            {
                case "glow":
                    Shine(material, EnvKit.Parse(entry.emissionColor), entry.emissionIntensity);
                    return;
                case "screen":
                    material.SetFloat("_Smoothness", 0.82f);
                    material.SetTexture("_EmissionMap", Map(entry.emissionMap));
                    Shine(material, Color.white, entry.emissionIntensity);
                    return;
                case "glass":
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
            Texture2D mask = Map(entry.maskMap);
            material.SetTexture("_BaseMap", Map(entry.baseMap));
            material.SetTexture("_BumpMap", Map(entry.normalMap));
            material.EnableKeyword("_NORMALMAP");
            material.SetTexture("_MetallicGlossMap", mask);
            material.SetTexture("_OcclusionMap", mask);
            material.SetFloat("_Smoothness", 1f);
            material.SetFloat("_OcclusionStrength", 1f);
            material.EnableKeyword("_METALLICSPECGLOSSMAP");
            material.EnableKeyword("_OCCLUSIONMAP");
            if (!string.IsNullOrEmpty(entry.emissionMap))
            {
                material.SetTexture("_EmissionMap", Map(entry.emissionMap));
                Shine(material, Color.white, entry.emissionIntensity);
            }
            if (entry.alphaClip <= 0f) return;
            material.SetFloat("_AlphaClip", 1f);
            material.SetFloat("_Cutoff", entry.alphaClip);
            material.SetFloat("_Cull", (float)CullMode.Off);
            material.EnableKeyword("_ALPHATEST_ON");
            material.renderQueue = (int)RenderQueue.AlphaTest;
            material.SetOverrideTag("RenderType", "TransparentCutout");
        }

        /// <summary>
        /// Gives light to the eye and not to the bake: a tube of glass is far too thin for it, and next to every tube, screen and diode
        /// strip lies a lamp of <see cref="Sheet.lamps"/> that throws the same light without noise.
        /// </summary>
        private static void Shine(Material material, Color colour, float intensity)
        {
            EnvKit.Glow(material, colour, intensity);
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }

        private static Texture2D Map(string file) => BuildPaths.Load<Texture2D>(EnvKit.Surfaces + file);

        private static void BuildPrefab(Thing piece)
        {
            MeshRenderer[] levels = BuildPaths.Load<GameObject>(piece.path).GetComponentsInChildren<MeshRenderer>(true).OrderBy(r => r.name, StringComparer.Ordinal).ToArray();
            if (levels.Length != piece.triangles.Length) throw new InvalidOperationException($"{piece.name} has {levels.Length} detail levels, the list says {piece.triangles.Length}. Was the mesh imported again?");
            Bounds bounds = levels[0].bounds;
            for (int axis = 0; axis < 3; axis++)
                // A wrong axis or unit, not a rounded number.
                if (Mathf.Abs(bounds.min[axis] - piece.min[axis]) > 0.03f || Mathf.Abs(bounds.max[axis] - piece.max[axis]) > 0.03f)
                    throw new InvalidOperationException($"{piece.name} is imported from {bounds.min} to {bounds.max}, the list says {string.Join(" ", piece.min)} to {string.Join(" ", piece.max)}");

            var root = new GameObject("PF_Env_" + piece.name);
            try
            {
                if (piece.structural) Level(root.transform, "Mesh", levels[0], piece, true);
                else
                {
                    var group = root.AddComponent<LODGroup>();
                    var lods = new LOD[levels.Length];
                    for (int i = 0; i < levels.Length; i++) lods[i] = new LOD(ScreenHeight(piece.Largest, i, levels.Length), new Renderer[] { Level(root.transform, "LOD" + i, levels[i], piece, i == 0) });
                    group.fadeMode = LODFadeMode.CrossFade;
                    group.animateCrossFading = true;
                    group.SetLODs(lods);
                    group.RecalculateBounds();
                }
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath(piece.name));
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        private static MeshRenderer Level(Transform root, string name, MeshRenderer source, Thing piece, bool first)
        {
            var child = new GameObject(name);
            child.transform.SetParent(root, false);
            child.transform.SetLocalPositionAndRotation(source.transform.position, source.transform.rotation);
            child.transform.localScale = source.transform.lossyScale;
            child.AddComponent<MeshFilter>().sharedMesh = source.GetComponent<MeshFilter>().sharedMesh;
            var renderer = child.AddComponent<MeshRenderer>();
            // By name: the materials inside the mesh file are only stand-ins.
            renderer.sharedMaterials = source.sharedMaterials.Select(slot => BuildPaths.Load<Material>(MaterialFolder + "/" + (slot != null ? slot.name : "none") + ".mat")).ToArray();
            GameObjectUtility.SetStaticEditorFlags(child, StaticEditorFlags.ReflectionProbeStatic | (first && (piece.structural || piece.Largest > 0.9f) ? StaticEditorFlags.ContributeGI : 0));
            renderer.receiveGI = piece.structural ? ReceiveGI.Lightmaps : ReceiveGI.LightProbes;
            if (piece.structural) renderer.scaleInLightmap = piece.lightmap > 0f ? piece.lightmap : 1f;
            renderer.lightProbeUsage = LightProbeUsage.BlendProbes;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.BlendProbesAndSkybox;
            // A room has walls with one side; seen from behind they still have to stop the moon and the lamps next door.
            renderer.shadowCastingMode = piece.structural ? ShadowCastingMode.TwoSided : ShadowCastingMode.On;
            return renderer;
        }

        /// <summary>The same distances as in the kit.</summary>
        private static float ScreenHeight(float size, int level, int count)
        {
            float[] distances = size > 3.5f ? new[] { 16f, 34f } : size > 1.5f ? new[] { 11f, 26f } : new[] { 6f, 15f };
            float distance = level < count - 1 ? distances[Mathf.Min(level, 1)] : Mathf.Clamp(size * 55f, 28f, 400f);
            const float tanHalfFov = 0.577f, lodBias = 2f;
            return Mathf.Clamp(size * lodBias / (2f * distance * tanHalfFov), 0.0005f, 0.95f - level * 0.05f);
        }
    }
}
