using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GameZombie.Client;
using UnityEditor;
using UnityEngine;

namespace GameZombie.Editor
{
    /// <summary>One material per zombie body, and the baked bodies when they are missing or older than their sources.</summary>
    public static class ZombieArtBuilder
    {
        public const string Shaders = BuildPaths.Root + "/Art/Shaders/Zombie";

        public static void Build()
        {
            foreach (string body in ZombieAnimBaker.BodyNames) SaveMaterial(MaterialPath(body), ZombieAssetImport.Bodies + "/" + body + "/T_" + body + "_", true);
            SaveMaterial(ZombieHeadwearBuilder.MaterialPath, ZombieHeadwearBuilder.Folder + "/T_Zombie_Headwear_", false);
            if (File.Exists(ZombieHeadwearBuilder.CarriedMaps + "BC.png")) SaveMaterial(ZombieHeadwearBuilder.CarriedMaterialPath, ZombieHeadwearBuilder.CarriedMaps, false);
            string inputs = BakeInputs();
            if (!File.Exists(BakeRecord) || File.ReadAllText(BakeRecord) != inputs
                || ZombieAnimBaker.BodyNames.Any(body => AssetDatabase.LoadAssetAtPath<ZombieAnimationAsset>(ZombieAnimBaker.AssetPath(body)) == null))
            {
                ZombieAnimBaker.Bake();
                File.WriteAllText(BakeRecord, inputs);
                AssetDatabase.ImportAsset(BakeRecord);
            }
            foreach (string body in ZombieAnimBaker.BodyNames) DressUp(body);
            ZombieHeadwearBuilder.Build();
            ZombieSpecialBuilder.Build();
        }

        private const string BakeRecord = ZombieAssetImport.Bodies + "/Animations_Baked.txt";

        /// <summary>The code that bakes, the clips and the bodies. A change in any of them bakes again; counting clips missed new code.</summary>
        private static string BakeInputs()
        {
            var text = new System.Text.StringBuilder();
            foreach (string code in new[] { "ZombieAnimBaker", "ZombieStyles", "ZombieRig" }) text.Append(File.ReadAllText(BuildPaths.Root + "/Scripts/Editor/Art/" + code + ".cs").Replace("\r\n", "\n"));
            foreach (string path in Directory.GetFiles(ZombieAssetImport.Clips, "*.fbx").Concat(ZombieAnimBaker.BodyNames.Select(body => ZombieAssetImport.Bodies + "/" + body + "/MS_" + body + ".fbx"))
                         .Select(path => path.Replace('\\', '/')).OrderBy(path => path, StringComparer.Ordinal))
                text.Append(path).Append(AssetDatabase.GetAssetDependencyHash(path));
            return Hash128.Compute(text.ToString()).ToString();
        }

        // ---- Outfits ----

        /// <summary>The first outfit is T_[Body]_BC.png; T_[Body]_BC_B.png, _C and so on are the others, as many as there are without a gap.</summary>
        private static void DressUp(string body)
        {
            string folder = ZombieAssetImport.Bodies + "/" + body + "/", first = "T_" + body + "_BC", path = folder + "TA_" + body + "." + ZombieOutfitImporter.Extension;
            var sources = new List<string> { first + ".png" };
            for (char letter = 'B'; letter <= 'Z' && File.Exists(folder + first + "_" + letter + ".png"); letter++) sources.Add(first + "_" + letter + ".png");
            // From before ZombieAssetImport asked for it.
            foreach (string source in sources)
                if (!BuildPaths.Load<Texture2D>(folder + source).isReadable) AssetDatabase.ImportAsset(folder + source, ImportAssetOptions.ForceUpdate);
            string list = string.Join("\n", sources) + "\n";
            if (!File.Exists(path) || File.ReadAllText(path) != list) File.WriteAllText(path, list);
            AssetDatabase.ImportAsset(path);
            var outfits = BuildPaths.Load<Texture2DArray>(path);
            if (outfits.depth != sources.Count) throw new InvalidOperationException(path + " holds " + outfits.depth + " outfits, not " + sources.Count + ".");
            Debug.Log($"{body}: {sources.Count} outfits, {UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(outfits) / 1048576f:0.0} MB");
            var material = BuildPaths.Load<Material>(MaterialPath(body));
            material.SetTexture("_Outfits", outfits);
            material.EnableKeyword("_OUTFITS");
            // It is in the array already and must not come along a second time.
            material.SetTexture("_BaseMap", null);
            EditorUtility.SetDirty(material);
            var asset = BuildPaths.Load<ZombieAnimationAsset>(ZombieAnimBaker.AssetPath(body));
            asset.WriteOutfits(sources.Count);
            EditorUtility.SetDirty(asset);
        }

        public static string MaterialPath(string body) => ZombieAssetImport.Bodies + "/" + body + "/M_Zombie_" + body + ".mat";

        internal static Material SaveMaterial(string path, string maps, bool bleeds)
        {
            Shader shader = BuildPaths.Load<Shader>(Shaders + "/GZ_ZombieLit.shader");
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = shader;
            Texture2D Map(string suffix) => BuildPaths.Load<Texture2D>(maps + suffix + ".png");
            material.SetTexture("_BaseMap", Map("BC"));
            material.SetTexture("_BumpMap", Map("N"));
            material.SetTexture("_SurfaceMap", Map("MOS"));
            material.SetTexture("_IdMap", bleeds ? Map("ID") : null);
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return material;
        }
    }
}
