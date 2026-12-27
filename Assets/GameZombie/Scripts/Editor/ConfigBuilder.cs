using System;
using System.Collections.Generic;
using System.Linq;
using GameZombie.Client;
using GameZombie.Host;
using GameZombie.Sim;
using UnityEditor;
using UnityEngine;

namespace GameZombie.Editor
{
    /// <summary>Creates the CFG_* assets. Existing ones hold tuned values and are only overwritten by ResetToDesign.</summary>
    public static class ConfigBuilder
    {
        public const string MatchAsset = BuildPaths.Config + "/CFG_Match.asset";
        public const string FeelAsset = BuildPaths.Config + "/CFG_GameFeel.asset";
        public const string HudAsset = BuildPaths.Config + "/CFG_Hud.asset";
        public const string BarkAsset = BuildPaths.Config + "/CFG_Barks.asset";

        public static void CreateMissing() => Build(overwrite: false);

        [MenuItem("GameZombie/Reset Config To Design")]
        public static void ResetToDesign() => Build(overwrite: true);

        private static void Build(bool overwrite)
        {
            BuildPaths.EnsureFolder(BuildPaths.Config);
            MatchConfigAsset match = Save("CFG_Match", ScriptableObject.CreateInstance<MatchConfigAsset>(), false);
            BuildPaths.Assign(match, "_survivor", Save<SurvivorConfigAsset>("CFG_Survivor", overwrite));
            BuildPaths.Assign(match, "_pistol", Save("CFG_Weapon_Pistol", WeaponConfigAsset.CreateDefault(WeaponId.Pistol), overwrite));
            BuildPaths.Assign(match, "_rifle", Save("CFG_Weapon_Rifle", WeaponConfigAsset.CreateDefault(WeaponId.Rifle), overwrite));
            BuildPaths.Assign(match, "_shotgun", Save("CFG_Weapon_Shotgun", WeaponConfigAsset.CreateDefault(WeaponId.Shotgun), overwrite));
            BuildPaths.Assign(match, "_smg", Save("CFG_Weapon_Smg", WeaponConfigAsset.CreateDefault(WeaponId.Smg), overwrite));
            BuildPaths.Assign(match, "_machete", Save("CFG_Weapon_Machete", WeaponConfigAsset.CreateDefault(WeaponId.Machete), overwrite));
            BuildPaths.Assign(match, "_zombie", Save<ZombieConfigAsset>("CFG_Zombie_Common", overwrite));
            BuildPaths.Assign(match, "_director", Save<DirectorConfigAsset>("CFG_Director", overwrite));
            BuildPaths.Assign(match, "_holdout", Save<HoldoutConfigAsset>("CFG_Holdout", overwrite));
            BuildPaths.Assign(match, "_bot", Save<BotConfigAsset>("CFG_Bot", overwrite));
            BuildPaths.Assign(match, "_rescue", Save<RescueConfigAsset>("CFG_Rescue", overwrite));
            BuildPaths.Assign(match, "_tech", Save<TechConfigAsset>("CFG_Tech", overwrite));
            BuildPaths.Assign(match, "_roguelite", Save<RogueliteConfigAsset>("CFG_Roguelite", overwrite));
            BuildPaths.Assign(match, "_cards", Save<CardConfigAsset>("CFG_Cards", overwrite));
            BuildPaths.Assign(match, "_specials", Save<SpecialConfigAsset>("CFG_Specials", overwrite));
            BuildPaths.Assign(match, "_boss", Save<BossConfigAsset>("CFG_Boss", overwrite));
            BuildPaths.Assign(match, "_run", Save<RunConfigAsset>("CFG_Run", overwrite));
            Save<GameFeelConfigAsset>("CFG_GameFeel", overwrite);
            Save<HudConfigAsset>("CFG_Hud", overwrite);
            Save<BarkConfigAsset>("CFG_Barks", overwrite);
            OfferRuns();
            OfferGuns();
            AssetDatabase.SaveAssets();

            var errors = new List<string>();
            ConfigValidator.Validate(match.CreateMatchConfig(), errors);
            if (errors.Count > 0) throw new InvalidOperationException("Invalid config assets:\n" + string.Join("\n", errors));
        }

        /// <summary>Runs are on as soon as every scene they can lead to is in the build. Call it after the list of scenes has changed.</summary>
        public static void OfferRuns()
        {
            var asset = AssetDatabase.LoadAssetAtPath<RunConfigAsset>(BuildPaths.Config + "/CFG_Run.asset");
            var serialized = new SerializedObject(asset);
            string[] built = EditorBuildSettings.scenes.Where(s => s.enabled && System.IO.File.Exists(s.path)).Select(s => System.IO.Path.GetFileNameWithoutExtension(s.path)).ToArray();
            // Without all of the new stages the run is the one from before there were any.
            string[] later = RunPairs.All.Select(MoreStages.SceneOf).Select(System.IO.Path.GetFileNameWithoutExtension).Except(built).ToArray();
            if (later.Length > 0) Debug.LogWarning("Runs lead through the first pairs only. Not in the build: " + string.Join(", ", later));
            serialized.FindProperty("_values").FindPropertyRelative("<morePairs>k__BackingField").boolValue = later.Length == 0;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            string[] missing = MissingScenes(asset.Values, built);
            if (missing.Length > 0) Debug.LogWarning("Runs are off, the menu offers single matches only. Not in the build: " + string.Join(", ", missing));
            serialized.FindProperty("_values").FindPropertyRelative("<enabled>k__BackingField").boolValue = missing.Length == 0;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Guns lie about as soon as both have a model.</summary>
        public static void OfferGuns()
        {
            var serialized = new SerializedObject(AssetDatabase.LoadAssetAtPath<RogueliteConfigAsset>(BuildPaths.Config + "/CFG_Roguelite.asset"));
            serialized.FindProperty("_values").FindPropertyRelative("<foundGuns>k__BackingField").boolValue = WeaponArtBuilder.HasModel(WeaponId.Smg) && WeaponArtBuilder.HasModel(WeaponId.Machete);
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Scenes of any road of a run that are not among those given.</summary>
        public static string[] MissingScenes(RunConfig run, IEnumerable<string> built)
        {
            var needed = new HashSet<string>();
            if (run.morePairs)
            {
                foreach (RoutePair pair in RunPairs.All.Append(RoutePair.Boss)) needed.Add(RunDirector.SceneFor(new StagePlan { First = pair.First, Second = pair.Second }));
                needed.ExceptWith(built);
                return needed.OrderBy(name => name, StringComparer.Ordinal).ToArray();
            }
            // The pieces depend on the roads alone, not on the seed.
            for (int stage = 0; stage < run.stages.Count; stage++)
                for (int choices = 0; choices < 1 << stage; choices++) needed.Add(RunDirector.SceneFor(RunPlanner.Stage(1, stage, (byte)choices, run)));
            needed.ExceptWith(built);
            return needed.OrderBy(name => name, StringComparer.Ordinal).ToArray();
        }

        private static T Save<T>(string name, bool overwrite) where T : ScriptableObject =>
            Save(name, ScriptableObject.CreateInstance<T>(), overwrite);

        private static T Save<T>(string name, T fresh, bool overwrite) where T : ScriptableObject
        {
            string path = BuildPaths.Config + "/" + name + ".asset";
            T existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(fresh, path);
                return fresh;
            }
            if (overwrite)
            {
                fresh.name = existing.name;
                EditorUtility.CopySerialized(fresh, existing);
                EditorUtility.SetDirty(existing);
            }
            UnityEngine.Object.DestroyImmediate(fresh);
            return existing;
        }
    }
}
