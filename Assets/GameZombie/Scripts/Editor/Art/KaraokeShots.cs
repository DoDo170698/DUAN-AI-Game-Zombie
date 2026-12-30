using System;
using System.IO;
using GameZombie.Host;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace GameZombie.Editor
{
    /// <summary>Still pictures of "Karaoke Ngõ Nhỏ" in the stages where it is the second piece. GZ_SHOTS is the folder, GZ_STAGE one or more scene names with commas.</summary>
    public static class KaraokeShots
    {
        private const float Second = StageLayout.SecondSouth;

        // Metres of the piece itself: middle door at x 0, south edge at z 0.
        private static readonly (string Name, Vector3 Eye, Vector3 Target)[] Views =
        {
            ("front", new Vector3(-7.5f, 1.65f, 1.6f), new Vector3(1.4f, 2.4f, 7f)), ("front-far", new Vector3(12f, 1.65f, 2f), new Vector3(-3f, 2.6f, 7f)), ("lobby", new Vector3(-7.2f, 1.65f, 7.9f), new Vector3(3.4f, 1.3f, 13.6f)),
            ("corridor-1", new Vector3(-3.6f, 1.65f, 15.6f), new Vector3(-3.6f, 1.45f, 30f)), ("corridor-2", new Vector3(-4.6f, 1.65f, 31.7f), new Vector3(12f, 1.45f, 31.6f)), ("corridor-3", new Vector3(3.7f, 1.65f, 34f), new Vector3(3.6f, 1.45f, 46f)),
            ("room-1", new Vector3(-5.8f, 1.65f, 15.6f), new Vector3(-10.6f, 1f, 20.8f)), ("room-2", new Vector3(-5.8f, 1.65f, 23.1f), new Vector3(-11f, 1f, 28.2f)), ("room-3", new Vector3(4.4f, 1.65f, 15.6f), new Vector3(-1f, 1f, 21f)),
            ("room-4", new Vector3(8.1f, 1.65f, 23.1f), new Vector3(0f, 1f, 29f)), ("room-5", new Vector3(1.4f, 1.65f, 33.9f), new Vector3(-4.6f, 1f, 38.6f)), ("room-6", new Vector3(1.4f, 1.65f, 40.2f), new Vector3(-4.6f, 1f, 45f)),
            ("room-7", new Vector3(5.9f, 1.65f, 33.9f), new Vector3(11.2f, 1f, 38.6f)), ("room-8", new Vector3(5.9f, 1.65f, 40.2f), new Vector3(11.2f, 1f, 45f)), ("store", new Vector3(-6f, 1.65f, 31f), new Vector3(-10.5f, 1.2f, 41f)),
            ("kitchen", new Vector3(-6f, 1.65f, 43.8f), new Vector3(-11f, 1f, 51.5f)), ("staff", new Vector3(10.3f, 1.65f, 15.6f), new Vector3(10.3f, 1.4f, 30f)), ("lobby-back", new Vector3(3f, 1.65f, 46.7f), new Vector3(-3f, 1.3f, 52f)),
            ("alley-back", new Vector3(-19f, 1.65f, 54.6f), new Vector3(8f, 1.7f, 57f))
        };

        /// <summary>The light of the scenes in GZ_STAGE where it is stale, with the pictures of each right after it. Needs EnvBake.UseLocalCache in an earlier start.</summary>
        public static void Run()
        {
            string stages = Environment.GetEnvironmentVariable("GZ_STAGE") ?? "Stage_P02_P07";
            try
            {
                foreach (string name in stages.Split(','))
                {
                    string scene = BuildPaths.Scenes + "/" + name + ".unity";
                    if (!EnvBake.IsCurrent(scene)) EnvBake.BakeOne(scene);
                    Environment.SetEnvironmentVariable("GZ_STAGE", name);
                    Capture();
                }
            }
            finally { Environment.SetEnvironmentVariable("GZ_STAGE", stages); }
        }

        public static void Capture()
        {
            string folder = Environment.GetEnvironmentVariable("GZ_SHOTS");
            if (string.IsNullOrEmpty(folder)) throw new InvalidOperationException("Set GZ_SHOTS to a folder.");
            foreach (string name in (Environment.GetEnvironmentVariable("GZ_STAGE") ?? "Stage_P02_P07").Split(','))
            {
                string own = Path.Combine(folder, name);
                Directory.CreateDirectory(own);
                SceneKit.OpenForPicture(BuildPaths.Scenes + "/" + name + ".unity");
                Camera camera = Camera.main;
                camera.farClipPlane = 250f;
                foreach (Transform child in camera.transform) child.gameObject.SetActive(false);
                var target = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                camera.targetTexture = target;
                foreach ((string view, Vector3 eye, Vector3 look) in Views) StageShots.Shoot(camera, target, own, "kr-" + view, eye + Vector3.forward * Second, look + Vector3.forward * Second);
            }
        }
    }
}
