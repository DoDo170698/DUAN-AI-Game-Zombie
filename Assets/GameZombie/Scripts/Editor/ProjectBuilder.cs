using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace GameZombie.Editor
{
    /// <summary>Rebuilds every generated asset and scene. Safe to run again; see 03-architecture.md section 4.</summary>
    public static class ProjectBuilder
    {
        [MenuItem("GameZombie/Build All Content")]
        public static void BuildAll()
        {
            ProjectSetup.Apply();
            RenderSetupBuilder.Build();
            ConfigBuilder.CreateMissing();
            ArtBuilder.Build();
            ZombieArtBuilder.Build();
            VfxArtBuilder.Build();
            EnvKit.Build();
            HqKit.Build();
            KrKit.Build();
            RescueBusBuilder.Build();
            PrefabBuilder.Build();
            AudioBuilder.Build();
            VoiceBankBuilder.Build();
            MenuSceneBuilder.BuildShell();
            // Both keep the baked light as long as nothing it depends on has changed (EnvBake).
            PerfSceneBuilder.Build();
            LevelBuilder.Build();
            LevelRogueBuilder.Build();
            StageBuilder.Build();
            MenuSceneBuilder.Build();
            ProjectSetup.SetSceneList(new[] { MenuSceneBuilder.Scene, BuildPaths.LevelScene, BuildPaths.PerfScene }.Concat(StageBuilder.Scenes).ToArray());
            ConfigBuilder.OfferRuns();
            ConfigBuilder.OfferFinds();
            AssetDatabase.SaveAssets();
            Debug.Log("GameZombie content built.");
        }

        /// <summary>Bakes the light of every scene that was rebuilt. Needs a graphics device: do not pass -nographics.</summary>
        public static void BakeLighting() => EnvBake.BakeAll();

        /// <summary>First of the two Editor starts of tools/full-build.cmd. Unity reads the folder of its light cache only at start.</summary>
        public static void FullBuildContent()
        {
            BuildAll();
            EnvBake.UseLocalCache();
        }

        /// <summary>Second start: bakes what is stale, gives the user's cache preference back and builds the player.</summary>
        public static void FullBuildPlayer()
        {
            try { EnvBake.BakeAll(); }
            finally { EnvBake.RestoreCache(); }
            // The road without power waits for the light of its scenes.
            ConfigBuilder.OfferRuns();
            RenderBackdrops();
            EditorUtility.UnloadUnusedAssetsImmediate();
            PlayerBuilder.BuildWindows();
        }

        /// <summary>Several entry points in one start of the editor: GZ_RUN holds them with commas, "RescueBusBuilder.Build,StageBuilder.BuildSome".</summary>
        public static void RunSeveral()
        {
            foreach (string name in (Environment.GetEnvironmentVariable("GZ_RUN") ?? "").Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                int dot = name.LastIndexOf('.');
                MethodInfo method = Type.GetType(nameof(GameZombie) + "." + nameof(Editor) + "." + name.Substring(0, Math.Max(0, dot)))?.GetMethod(name.Substring(dot + 1), Type.EmptyTypes);
                if (method == null || !method.IsStatic) throw new ArgumentException("No such entry point: " + name);
                Debug.Log("RunSeveral: " + name);
                method.Invoke(null, null);
            }
        }

        /// <summary>The menus and the loading screen show the baked levels, so their pictures come after the light. A failure keeps the old pictures.</summary>
        private static void RenderBackdrops()
        {
            int before = Pictures();
            Try(() => { if (KeyArt.IsStale()) KeyArt.Build(); });
            // Looks for itself which of the five are older than their light.
            Try(KeyArt.BuildStages);
            // The shell keeps those that were only rendered again.
            if (Pictures() != before) Try(() =>
            {
                MenuSceneBuilder.BuildShell();
                AssetDatabase.SaveAssets();
            });
        }

        private static int Pictures() => Directory.Exists(KeyArt.Folder) ? Directory.GetFiles(KeyArt.Folder, "*.png").Length : 0;

        private static void Try(Action render)
        {
            try { render(); }
            catch (Exception exception) { Debug.LogError("Pictures for the menus were not rendered: " + exception); }
        }
    }
}
