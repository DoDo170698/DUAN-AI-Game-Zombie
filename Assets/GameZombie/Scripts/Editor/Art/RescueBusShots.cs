using System;
using System.IO;
using GameZombie.Client;
using GameZombie.Host;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GameZombie.Editor
{
    /// <summary>
    /// Pictures of the rescue coach in the finished levels, each at one moment of its way: nothing plays, so dust and haze are missing.
    /// For batch mode, but it needs a graphics device. GZ_SHOTS is the folder (default .tmp/shots/bus), GZ_STAGE one or more scene names
    /// with commas (default Stage_P03,Level_M1), GZ_QUALITY a tier from 0 to 3 (default High).
    /// </summary>
    public static class RescueBusShots
    {
        // Seconds before the stop, eye and target in metres from the middle of the rescue zone.
        private static readonly (string Name, float Left, Vector3 Eye, Vector3 Target)[] s_Views =
        {
            ("0-gate-shut", float.PositiveInfinity, new Vector3(-3f, 1.65f, 0f), new Vector3(-8.4f, 1.8f, 10f)),
            ("1-far", 1.7f, new Vector3(-3f, 1.65f, -13f), new Vector3(-8.4f, 2f, 10f)),
            ("2-coming", 1.1f, new Vector3(-6.9f, 0.6f, 4.4f), new Vector3(-9.8f, 1.5f, 11f)),
            ("3-standing", -3f, new Vector3(-4.6f, 1.65f, 3.4f), new Vector3(-9.2f, 1.6f, 11f)),
            ("4-from-the-zone", -3f, new Vector3(0f, 1.65f, 0f), new Vector3(-8.6f, 1.6f, 10f)),
            ("5-above", 2.2f, new Vector3(9f, 19f, -7f), new Vector3(-9f, 0f, 17f))
        };

        [MenuItem("GameZombie/Pictures of the Rescue Coach")]
        public static void Capture()
        {
            RescueBusBuilder.Build();
            string folder = Environment.GetEnvironmentVariable("GZ_SHOTS"), stages = Environment.GetEnvironmentVariable("GZ_STAGE");
            if (string.IsNullOrEmpty(folder)) folder = Path.Combine(Directory.GetCurrentDirectory(), ".tmp", "shots", "bus");
            int before = QualitySettings.GetQualityLevel();
            QualitySettings.SetQualityLevel(int.TryParse(Environment.GetEnvironmentVariable("GZ_QUALITY"), out int tier) ? tier : (int)GraphicsTier.High, true);
            try
            {
                foreach (string stage in (string.IsNullOrEmpty(stages) ? "Stage_P03,Level_M1" : stages).Split(',')) Capture(stage, Path.Combine(folder, stage));
            }
            finally { QualitySettings.SetQualityLevel(before, true); }
        }

        private static void Capture(string stage, string folder)
        {
            Directory.CreateDirectory(folder);
            EditorSceneManager.OpenScene(BuildPaths.Scenes + "/" + stage + ".unity", OpenSceneMode.Single);
            Vector3 zone = Object.FindAnyObjectByType<LevelDefinition>().RescueZoneCenter;
            foreach (SurvivorView view in Object.FindObjectsByType<SurvivorView>(FindObjectsInactive.Exclude)) view.gameObject.SetActive(false);
            if (!RescueBus.TakeWall(zone)) throw new InvalidOperationException(stage + " has no wall for the gate of the coach.");
            var bus = Object.Instantiate(BuildPaths.Load<GameObject>(RescueBusBuilder.Prefab), zone, Quaternion.identity).GetComponent<RescueBus>();
            Camera camera = Camera.main;
            foreach (Transform child in camera.transform) child.gameObject.SetActive(false);
            camera.farClipPlane = 250f;
            var target = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            camera.targetTexture = target;
            foreach ((string name, float left, Vector3 eye, Vector3 look) in s_Views)
            {
                bus.Show(left, false, 0f);
                StageShots.Shoot(camera, target, folder, name, zone + eye, zone + look);
            }
            camera.targetTexture = null;
            Object.DestroyImmediate(target);
        }
    }
}
