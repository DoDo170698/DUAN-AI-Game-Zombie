using System;
using System.IO;
using GameZombie.Host;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace GameZombie.Editor
{
    /// <summary>
    /// The first-aid box and the ammo box: import settings, materials and prefabs, with a faint rim in the colour reserved for
    /// things to use, so that they are found in the dark.
    /// </summary>
    internal sealed class PickupArtBuilder : AssetPostprocessor
    {
        private const string Folder = BuildPaths.Root + "/Art/Pickups/", Glow = Folder + "M_Pickup_Glow.mat";
        // Share of the screen height at which the next model takes over: about 3, 11 and 80 m for a box of 0.4 m.
        private static readonly float[] LodHeights = { 0.12f, 0.032f, 0.0045f };

        public override uint GetVersion() => 1;

        public static void Build(string item, string path)
        {
            var root = new GameObject(Path.GetFileNameWithoutExtension(path)) { layer = GameLayers.Interactable };
            var visual = new GameObject("Visual") { layer = root.layer };
            visual.transform.SetParent(root.transform, false);
            Material skin = Skin(item), glow = GlowMaterial();
            var model = BuildPaths.Load<GameObject>(Folder + "MS_Pickup_" + item + ".fbx");
            var lods = new LOD[LodHeights.Length];
            for (int i = 0; i < lods.Length; i++)
            {
                Transform source = model.transform.Find("MS_Pickup_" + item + "_LOD" + i) ?? throw new InvalidOperationException(model.name + " has no LOD" + i);
                Mesh mesh = source.GetComponent<MeshFilter>().sharedMesh;
                MeshRenderer body = Part(visual.transform, "LOD" + i, source, mesh, skin);
                // Far away the rim would be thinner than a pixel.
                lods[i] = new LOD(LodHeights[i], i == lods.Length - 1 ? new Renderer[] { body } : new Renderer[] { body, Part(visual.transform, "Glow" + i, source, mesh, glow) });
            }
            var group = visual.AddComponent<LODGroup>();
            group.SetLODs(lods);
            group.RecalculateBounds();
            PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
        }

        private static MeshRenderer Part(Transform parent, string name, Transform pose, Mesh mesh, Material material)
        {
            var part = new GameObject(name) { layer = parent.gameObject.layer };
            part.transform.SetParent(parent, false);
            part.transform.SetPositionAndRotation(pose.position, pose.rotation);
            part.transform.localScale = pose.lossyScale;
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = part.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            if (material.renderQueue >= (int)RenderQueue.Transparent) renderer.shadowCastingMode = ShadowCastingMode.Off;
            return renderer;
        }

        private static Material Skin(string item)
        {
            Material material = LoadOrCreate(Folder + "M_Pickup_" + item + ".mat", "Universal Render Pipeline/Lit");
            var surface = BuildPaths.Load<Texture2D>(Folder + "T_Pickup_" + item + "_MOS.png");
            material.SetTexture("_BaseMap", BuildPaths.Load<Texture2D>(Folder + "T_Pickup_" + item + "_BC.png"));
            material.SetTexture("_BumpMap", BuildPaths.Load<Texture2D>(Folder + "T_Pickup_" + item + "_N.png"));
            // Metal in R, occlusion in G, smoothness in A.
            material.SetTexture("_MetallicGlossMap", surface);
            material.SetTexture("_OcclusionMap", surface);
            material.SetFloat("_Smoothness", 1f);
            material.EnableKeyword("_NORMALMAP");
            material.EnableKeyword("_METALLICSPECGLOSSMAP");
            material.EnableKeyword("_OCCLUSIONMAP");
            EditorUtility.SetDirty(material);
            return material;
        }

        internal static Material GlowMaterial()
        {
            Material material = LoadOrCreate(Glow, "GameZombie/Pickup Glow");
            // The shader squares the colour. Brighter than this, a box of ammunition looks as if it were made of green light.
            material.SetColor("_Color", new Color32(0xB3, 0xFF, 0xC7, 0xFF));
            material.SetFloat("_Rim", 0.26f);
            material.SetFloat("_Band", 0.24f);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material LoadOrCreate(string path, string shader)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;
            material = new Material(Shader.Find(shader) ?? throw new InvalidOperationException("No shader " + shader));
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(Folder, StringComparison.Ordinal)) return;
            var importer = (ModelImporter)assetImporter;
            importer.animationType = ModelImporterAnimationType.None;
            importer.importAnimation = importer.importCameras = importer.importLights = importer.importBlendShapes = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.importTangents = ModelImporterTangents.CalculateMikk;
            importer.meshCompression = ModelImporterMeshCompression.Off;
            importer.preserveHierarchy = true;
            importer.isReadable = false;
        }

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Folder, StringComparison.Ordinal)) return;
            string name = Path.GetFileNameWithoutExtension(assetPath);
            var importer = (TextureImporter)assetImporter;
            bool normal = name.EndsWith("_N", StringComparison.Ordinal);
            importer.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            importer.sRGBTexture = name.EndsWith("_BC", StringComparison.Ordinal);
            importer.mipmapEnabled = importer.streamingMipmaps = true;
            importer.anisoLevel = 4;
            importer.isReadable = false;
            TextureImporterPlatformSettings windows = importer.GetPlatformTextureSettings("Standalone");
            windows.overridden = true;
            windows.maxTextureSize = 1024;
            windows.format = normal ? TextureImporterFormat.BC5 : TextureImporterFormat.BC7;
            importer.SetPlatformTextureSettings(windows);
        }
    }
}
