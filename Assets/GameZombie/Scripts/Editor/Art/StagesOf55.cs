using System;
using System.IO;
using System.Linq;
using GameZombie.Host;
using GameZombie.Sim;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace GameZombie.Editor
{
    /// <summary>
    /// Everything that comes after FullBuildContent and before the tests, with one start of the Editor: the light of the stages that
    /// have none yet, pictures of them and of the coach, the loading pictures, the shell that shows those, and the sets of AllShots. Can be run again:
    /// what is baked stays. Needs a graphics device, and the light cache inside the project (FullBuildContent sees to that).
    /// GZ_QUICK=1, after a change of what stands in the streets: every stage from all sides, without the coach and the sets of AllShots.
    /// </summary>
    public static class StagesOf55
    {
        private const string Folder = ".tmp/shots/stages55";

        // In the metres of the piece.
        private static readonly (string Name, Vector3 Eye, Vector3 Target)[] Parking =
        {
            ("p06-sign", new Vector3(-6.5f, 1.65f, 1.4f), new Vector3(-6.5f, 2.6f, 8f)), ("p06-first-row", new Vector3(3.2f, 1.65f, 10.4f), new Vector3(-0.6f, 1.1f, 33f)),
            ("p06-lane-1", new Vector3(-10f, 1.65f, 16.2f), new Vector3(9f, 1.1f, 23f)), ("p06-roof", new Vector3(8f, 1.65f, 28.5f), new Vector3(-8f, 1.6f, 38f)),
            ("p06-over-the-rows", new Vector3(5f, 1.65f, 48f), new Vector3(-4f, 0.9f, 28f)), ("p06-above", new Vector3(-26f, 34f, -6f), new Vector3(0f, 0f, 32f))
        };

        private static int s_Failed;

        public static void Run()
        {
            s_Failed = 0;
            bool quick = Environment.GetEnvironmentVariable("GZ_QUICK") == "1";
            string[] stages = RunPairs.All.Select(MoreStages.SceneOf).ToArray(), fresh = MoreStages.Baked.Select(stage => stage.Path).ToArray();
            string[] missing = stages.Where(path => !File.Exists(path)).ToArray();
            if (missing.Length > 0) throw new InvalidOperationException("Run ProjectBuilder.FullBuildContent first. There is no " + string.Join(", ", missing));
            try
            {
                foreach (string path in fresh)
                {
                    if (!EnvBake.IsCurrent(path)) Try("light of " + path, () => EnvBake.BakeOne(path));
                    Try("pictures of " + path, () => Look(path, true));
                }
                Try("the rest of the light", EnvBake.BakeAll);
            }
            finally { EnvBake.RestoreCache(); }
            // The old stages only have the vehicles of the jam to show, in the light of the probes.
            foreach (string path in stages.Except(fresh)) Try((quick ? "pictures of " : "the jam in ") + path, () => Look(path, quick));
            if (!quick) Try("the rescue coach", RescueBusShots.Capture);
            Try("backdrops", () => { if (KeyArt.IsStale()) KeyArt.Build(); });
            Try("loading pictures", KeyArt.BuildStages);
            Try("shell", () =>
            {
                MenuSceneBuilder.BuildShell();
                ConfigBuilder.OfferRuns();
                AssetDatabase.SaveAssets();
            });
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Debug.Log("Stages of 5.5: " + s_Failed + " failed.");
            // Leaves the Editor with code 3 when a set of its own fails.
            if (!quick) AllShots.Run();
            if (s_Failed > 0) throw new InvalidOperationException("Stages of 5.5: " + s_Failed + " failed, see above.");
        }

        private static void Try(string name, Action work)
        {
            double start = EditorApplication.timeSinceStartup;
            try
            {
                work();
                Debug.Log($"Stages of 5.5: {name}, {EditorApplication.timeSinceStartup - start:0} s.");
            }
            catch (Exception e)
            {
                s_Failed++;
                Debug.LogError($"Stages of 5.5: {name} failed: {e}");
            }
            EditorUtility.UnloadUnusedAssetsImmediate();
        }

        private static void Look(string path, bool whole)
        {
            string name = Path.GetFileNameWithoutExtension(path), folder = Path.Combine(Folder, name);
            // StageShots takes its orders from these. Whoever takes pictures later must not find them.
            Environment.SetEnvironmentVariable("GZ_SHOTS", Folder);
            Environment.SetEnvironmentVariable("GZ_STAGE", name);
            try { if (whole) StageShots.Capture(); }
            finally
            {
                Environment.SetEnvironmentVariable("GZ_SHOTS", null);
                Environment.SetEnvironmentVariable("GZ_STAGE", null);
            }
            if (!whole) EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            Directory.CreateDirectory(folder);
            Camera camera = Camera.main;
            foreach (Transform child in camera.transform) child.gameObject.SetActive(false);
            RenderTexture target = camera.targetTexture;
            if (target == null) camera.targetTexture = target = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            if (whole)
                foreach ((ILevelPiece piece, Vector3 shift) in MoreStages.For(path).Level.Pieces)
                    if (piece is P06BaiGiuXe)
                        foreach ((string view, Vector3 eye, Vector3 look) in Parking) StageShots.Shoot(camera, target, folder, view, eye + shift, look + shift);
            GameObject jam = UnityEngine.Object.FindAnyObjectByType<LevelDefinition>().Jam;
            if (jam == null) throw new InvalidOperationException("No jam in " + path + ". Build the stages again.");
            jam.SetActive(true);
            Physics.SyncTransforms();
            int number = 0;
            foreach (Transform vehicle in jam.transform)
            {
                Vector3 at = vehicle.position, over = at + Vector3.up * 3.4f;
                // From the first side that is free: five metres off, or eight for the coach.
                foreach (int yaw in new[] { 200, 160, 110, 250, 20, 340, 70, 290 })
                {
                    Vector3 eye = at + Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * (vehicle.name.Contains("Coach") ? 8f : 5f) + Vector3.up * 1.65f;
                    if (Physics.CheckSphere(eye, 0.3f, GameLayers.WorldMask) || Physics.Linecast(eye, over, GameLayers.WorldMask)) continue;
                    StageShots.Shoot(camera, target, folder, "jam-" + number, eye, at + Vector3.up * 0.9f);
                    break;
                }
                number++;
            }
        }
    }
}
