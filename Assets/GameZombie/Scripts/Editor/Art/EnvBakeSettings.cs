using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace GameZombie.Editor
{
    /// <summary>Quality of the baked light. An input of the bake: a change here makes every bake stale.</summary>
    internal static class EnvBakeSettings
    {
        /// <param name="draft">A rough bake in a few minutes, to look at a plan. It never counts as the light of a scene.</param>
        public static LightingSettings Settings(bool draft)
        {
            string path = BuildPaths.Root + "/Art/Volumes/" + (draft ? "LS_Draft" : "LS_Night") + ".lighting";
            var settings = AssetDatabase.LoadAssetAtPath<LightingSettings>(path);
            if (settings == null)
            {
                settings = new LightingSettings { name = draft ? "LS_Draft" : "LS_Night" };
                AssetDatabase.CreateAsset(settings, path);
            }
            settings.autoGenerate = false;
            settings.bakedGI = true;
            settings.realtimeGI = false;
            settings.mixedBakeMode = MixedLightingMode.IndirectOnly;
            settings.lightmapper = LightingSettings.Lightmapper.ProgressiveGPU;
            settings.sampling = LightingSettings.Sampling.Fixed;
            settings.directSampleCount = draft ? 16 : 32;
            settings.indirectSampleCount = draft ? 32 : 256;
            settings.environmentSampleCount = draft ? 16 : 128;
            settings.lightProbeSampleCountMultiplier = 2f;
            settings.maxBounces = draft ? 2 : 3;
            settings.lightmapResolution = draft ? 4f : 16f;
            settings.lightmapPadding = 2;
            settings.lightmapMaxSize = 2048;
            settings.lightmapCompression = LightmapCompression.HighQuality;
            settings.directionalityMode = LightmapsMode.CombinedDirectional;
            settings.ao = false;
            settings.filteringMode = LightingSettings.FilterMode.Auto;
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
            return settings;
        }

        public static void PrepareProbes(string scenePath)
        {
            string path = scenePath.Replace(".unity", "_Probes.asset"), guid = AssetDatabase.AssetPathToGUID(scenePath);
            var set = AssetDatabase.LoadAssetAtPath<ProbeVolumeBakingSet>(path);
            if (set == null)
            {
                set = ScriptableObject.CreateInstance<ProbeVolumeBakingSet>();
                MethodInfo defaults = typeof(ProbeVolumeBakingSet).GetMethod("SetDefaults", BindingFlags.NonPublic | BindingFlags.Instance)
                    ?? throw new InvalidOperationException("ProbeVolumeBakingSet.SetDefaults is gone in this version of the package.");
                defaults.Invoke(set, null);
                AssetDatabase.CreateAsset(set, path);
            }
            set.minDistanceBetweenProbes = 1f;
            set.simplificationLevels = 3;
            if (!set.sceneGUIDs.Contains(guid) && !set.TryAddScene(guid)) throw new InvalidOperationException(scenePath + " already belongs to another probe baking set.");
            EditorUtility.SetDirty(set);
            AssetDatabase.SaveAssets();
        }
    }
}
