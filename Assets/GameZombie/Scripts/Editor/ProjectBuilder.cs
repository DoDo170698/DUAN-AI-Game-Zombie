using System.IO;
using System.Linq;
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
            RenderBackdrops();
            EditorUtility.UnloadUnusedAssetsImmediate();
            PlayerBuilder.BuildWindows();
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

        private static void Try(System.Action render)
        {
            try { render(); }
            catch (System.Exception exception) { Debug.LogError("Pictures for the menus were not rendered: " + exception); }
        }
    }
}
