using System;
using System.IO;
using System.Linq;
using GameZombie.Host;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace GameZombie.Editor
{
    /// <summary>
    /// Still pictures of the stages of a run. Two Editor starts, because the folder of the light cache is read at start:
    /// Prepare, then BakeAndCapture. GZ_SHOTS is the folder, GZ_STAGE one or more scene names with commas (default Stage_P01_P02), and
    /// GZ_BAKE_DRAFT=1 bakes roughly in a few minutes.
    /// </summary>
    public static class StageShots
    {
        private static string[] Names => (Environment.GetEnvironmentVariable("GZ_STAGE") ?? "Stage_P01_P02").Split(',');

        // Names, eye and target in the metres of a stage. The room views are taken in both rooms, 148 m apart.
        private static readonly (string Name, Vector3 Eye, Vector3 Target)[] Room =
        {
            ("counter", new Vector3(1.6f, 1.65f, -9.6f), new Vector3(-3.4f, 1.2f, -5.4f)), ("sofa", new Vector3(-1.6f, 1.65f, -10.4f), new Vector3(5f, 1.1f, -6f)),
            ("door", new Vector3(0.4f, 1.65f, -10.6f), new Vector3(0f, 1.5f, 0f))
        };

        private static readonly (string Name, Vector3 Eye, Vector3 Target)[] Streets =
        {
            ("start", new Vector3(0f, 1.65f, 0.8f), new Vector3(0f, 1.6f, 14f)), ("branch-west", new Vector3(-6f, 1.65f, 6f), new Vector3(-20f, 1.5f, 6f)),
            ("fork", new Vector3(0f, 1.65f, 40f), new Vector3(0f, 1.8f, 58f)), ("alley-west", new Vector3(-3f, 1.65f, 48f), new Vector3(-20f, 1.6f, 49f)),
            ("joint-1", new Vector3(-19f, 1.65f, 64f), new Vector3(10f, 1.6f, 64.6f)), ("joint-1-north", new Vector3(3f, 1.65f, 61.5f), new Vector3(9f, 2.8f, 68f)),
            ("second", new Vector3(0f, 1.65f, 69f), new Vector3(3f, 1.5f, 90f)), ("cross", new Vector3(-20f, 1.65f, 125f), new Vector3(10f, 1.6f, 125f)),
            ("joint-2", new Vector3(-19f, 1.65f, 131f), new Vector3(2f, 1.8f, 134.6f)), ("safe-front", new Vector3(3.6f, 1.65f, 129.4f), new Vector3(-0.8f, 2f, 136f)),
            ("above", new Vector3(-30f, 46f, 40f), new Vector3(6f, 0f, 92f))
        };

        /// <summary>What StageTidy and the lamps were made for, each in the scene where it was wrong. An empty scene name means all of them.</summary>
        private static readonly (string Scene, string Name, Vector3 Eye, Vector3 Target)[] Close =
        {
            ("", "close-fallen", new Vector3(3.4f, 1.65f, 64.4f), new Vector3(6.4f, 0.3f, 67f)), ("", "close-safe-sign", new Vector3(0f, 1.65f, 130f), new Vector3(0f, 3.2f, 136f)),
            ("Stage_P02_P01", "close-kitchen", new Vector3(0.6f, 1.65f, 52.6f), new Vector3(-5.4f, 1f, 49.6f)), ("Stage_P01_P02", "close-kitchen", new Vector3(0.6f, 1.65f, 120.6f), new Vector3(-5.4f, 1f, 117.6f)),
            ("Stage_P04_P02", "close-kitchen", new Vector3(0.6f, 1.65f, 120.6f), new Vector3(-5.4f, 1f, 117.6f)), ("Stage_P02_P01", "close-signs", new Vector3(-19f, 1.65f, 63.4f), new Vector3(-10f, 2.8f, 61.4f)),
            ("Stage_P01_P02", "market-west", new Vector3(0f, 1.65f, 87f), new Vector3(-18f, 1.4f, 88f)), ("Stage_P01_P02", "market-north", new Vector3(0f, 1.65f, 87f), new Vector3(1f, 1.4f, 112f)),
            ("Stage_P01_P02", "market-east", new Vector3(0f, 1.65f, 87f), new Vector3(18f, 1.4f, 88f)), ("Stage_P01_P02", "yard-east", new Vector3(0f, 1.65f, 4f), new Vector3(18f, 1.4f, 6f)),
            ("Stage_P01_P05", "close-balcony", new Vector3(-1f, 1.65f, 69.4f), new Vector3(0.6f, 2.4f, 76f)), ("Stage_P01_P05", "close-signs", new Vector3(-6f, 1.65f, 6f), new Vector3(-20f, 2.4f, 6.6f))
        };

        public static void Prepare()
        {
            ConfigBuilder.CreateMissing();
            EnvKit.Build();
            RescueBusBuilder.Build();
            PerfSceneBuilder.Build();
            LevelBuilder.Build();
            LevelRogueBuilder.Build();
            StageBuilder.Build();
            EnvBake.UseLocalCache();
        }

        public static void BakeAndCapture()
        {
            try
            {
                foreach (string name in Names)
                {
                    EnvBake.BakeOne(BuildPaths.Scenes + "/" + name + ".unity");
                    CaptureOne(name);
                }
                // The scenes that nobody asked for, if their light is out of date.
                if (Environment.GetEnvironmentVariable("GZ_BAKE_DRAFT") != "1") EnvBake.BakeAll();
            }
            finally { EnvBake.RestoreCache(); }
        }

        public static void Capture()
        {
            foreach (string name in Names) CaptureOne(name);
        }

        private static void CaptureOne(string name)
        {
            string folder = Environment.GetEnvironmentVariable("GZ_SHOTS");
            if (string.IsNullOrEmpty(folder)) throw new InvalidOperationException("Set GZ_SHOTS to a folder.");
            // Level_M1 has pictures of its own.
            if (name.StartsWith("Stage_", StringComparison.Ordinal)) Capture(BuildPaths.Scenes + "/" + name + ".unity", Path.Combine(folder, name));
        }

        private static void Capture(string scene, string folder)
        {
            Directory.CreateDirectory(folder);
            SceneKit.OpenForPicture(scene);
            var level = UnityEngine.Object.FindAnyObjectByType<LevelDefinition>();
            // The doors of one seed, so that nobody looks through an open wall: out by the middle, in by the east, out by the west.
            Shut(level.OutOfFirst, 1);
            Shut(level.IntoSecond, 2);
            Shut(level.OutOfSecond, 0);
            GameObject lamp = GameObject.Find("Lamp Open 1");
            if (lamp != null) lamp.SetActive(false);
            Camera camera = Camera.main;
            camera.farClipPlane = 250f;
            foreach (Transform child in camera.transform) child.gameObject.SetActive(false);
            var target = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            camera.targetTexture = target;
            foreach ((string name, Vector3 eye, Vector3 look) in Room)
            {
                Shoot(camera, target, folder, "room-south-" + name, eye, look);
                if (level.OutOfFirst.Length > 0) Shoot(camera, target, folder, "room-north-" + name, eye + Vector3.forward * StageLayout.Length, look + Vector3.forward * StageLayout.Length);
            }
            if (level.OutOfFirst.Length > 0)
            {
                foreach ((string name, Vector3 eye, Vector3 look) in Streets) Shoot(camera, target, folder, name, eye, look);
                foreach ((string only, string name, Vector3 eye, Vector3 look) in Close)
                    if (only == "" || Path.GetFileNameWithoutExtension(scene) == only) Shoot(camera, target, folder, name, eye, look);
            }
            else
            {
                Vector3[] way = new[] { level.SurvivorSpawns[0].Position }.Concat(level.Route.Select(node => node.Position)).ToArray();
                for (int i = 0; i + 1 < way.Length; i++) Shoot(camera, target, folder, "way-" + i, way[i] + Vector3.up * 1.65f, way[i + 1] + Vector3.up * 1.5f);
            }
        }

        private static void Shut(DoorSpot[] spots, int open)
        {
            for (int i = 0; i < spots.Length; i++) spots[i].Shut.SetActive(i != open);
        }

        internal static void Shoot(Camera camera, RenderTexture target, string folder, string name, Vector3 eye, Vector3 look)
        {
            camera.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(look - eye));
            // Probe streaming and the temporal upscaler need several frames to settle.
            for (int i = 0; i < 24; i++) RenderPipeline.SubmitRenderRequest(camera, new RenderPipeline.StandardRequest { destination = target });
            RenderTexture.active = target;
            var picture = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            picture.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), picture.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(picture);
            Debug.Log("Shot " + name);
        }
    }
}
