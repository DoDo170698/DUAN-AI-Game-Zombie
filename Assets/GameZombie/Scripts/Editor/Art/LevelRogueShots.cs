using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GameZombie.Client;
using GameZombie.Host;
using GameZombie.Sim;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace GameZombie.Editor
{
    /// <summary>Pictures of what LevelRogueBuilder adds, and a list of props it runs into. Folder: environment variable GZ_SHOTS.</summary>
    public static class LevelRogueShots
    {
        /// <summary>One editor start: content without a light bake, then the pictures.</summary>
        public static void BuildAndCapture()
        {
            ProjectBuilder.BuildAll();
            Capture();
        }

        /// <summary>Only the level, when nothing else has changed.</summary>
        public static void LevelAndCapture()
        {
            LevelBuilder.Build();
            LevelRogueBuilder.Build();
            Capture();
        }

        public static void Capture()
        {
            string folder = Environment.GetEnvironmentVariable("GZ_SHOTS");
            if (string.IsNullOrEmpty(folder)) throw new InvalidOperationException("Set GZ_SHOTS to a folder.");
            Directory.CreateDirectory(folder);
            EditorSceneManager.OpenScene(BuildPaths.LevelScene, OpenSceneMode.Single);
            var level = UnityEngine.Object.FindAnyObjectByType<LevelDefinition>();
            Transform root = level.ObstacleGroups[0].transform.parent, lockers = root.Find("Lockers"), mannequins = root.Find("Mannequins");
            Camera camera = Camera.main;
            foreach (Transform child in camera.transform) child.gameObject.SetActive(false);
            foreach (Transform child in mannequins) child.gameObject.SetActive(true);
            foreach (Transform child in lockers) child.gameObject.SetActive(true);
            foreach (Transform child in UnityEngine.Object.FindAnyObjectByType<LevelObjectsView>().transform) child.gameObject.SetActive(true);
            foreach (string lamp in new[] { "Lamp Closed 1", "Lamp Closed 2" }) GameObject.Find(lamp).SetActive(false);
            foreach (Transform gate in level.GatePanels) gate.position += Vector3.up * 3.05f;
            foreach (GameObject group in level.ObstacleGroups) group.SetActive(true);
            foreach (string clash in Clashes(root)) Debug.Log("Rogue clash " + clash);
            foreach (GameObject group in level.ObstacleGroups) group.SetActive(false);

            for (int id = level.Pickups.Length - 8; id < level.Pickups.Length; id++) Debug.Log("Rogue pickup " + id + " " + level.Pickups[id].Kind + " " + level.Pickups[id].Position);
            for (int group = -1; group < level.ObstacleGroups.Length; group++) Debug.Log("Rogue route " + group + ": " + LevelRogueCheck.RouteLength(level, group).ToString("0.0") + " m");

            var target = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            camera.targetTexture = target;
            void Shot(string name, Vector3 eye, Vector3 look, float fov = 60f)
            {
                camera.fieldOfView = fov;
                camera.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(look - eye));
                for (int i = 0; i < 20; i++) RenderPipeline.SubmitRenderRequest(camera, new RenderPipeline.StandardRequest { destination = target });
                RenderTexture.active = target;
                var picture = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
                picture.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                File.WriteAllBytes(Path.Combine(folder, name + ".png"), picture.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(picture);
            }
            void Doors(GateMode gate, bool opened)
            {
                foreach (CabinetView view in lockers.GetComponentsInChildren<CabinetView>())
                {
                    view.ResetState();
                    view.Show(gate == GateMode.Open, opened, 1f);
                }
            }

            Vector3 first = lockers.GetChild(0).position, second = lockers.GetChild(1).position;
            Doors(GateMode.Closed, false);
            Shot("locker-shut", first + new Vector3(-0.6f, 1.6f, 2.3f), first + Vector3.up);
            Doors(GateMode.Open, false);
            Shot("locker-waiting", first + new Vector3(-0.6f, 1.6f, 2.3f), first + Vector3.up);
            Shot("locker-15m", first + new Vector3(-2f, 1.65f, 14.8f), first + Vector3.up);
            Shot("locker2-15m", second + new Vector3(-3f, 1.65f, 14.5f), second + Vector3.up);
            Doors(GateMode.Open, true);
            Shot("locker-open", first + new Vector3(-0.5f, 1.6f, 2f), first + Vector3.up);
            Shot("locker2-open", second + new Vector3(-1.4f, 1.6f, 2.8f), second + Vector3.up);

            for (int i = 0; i < level.MannequinSpots.Length; i++)
            {
                Vector3 foot = level.MannequinSpots[i].Position, ahead = Quaternion.Euler(0f, level.MannequinSpots[i].Yaw + 25f, 0f) * Vector3.forward;
                Shot("mannequin-" + i, foot + ahead * 3.2f + Vector3.up * 1.6f, foot + Vector3.up * 1f, 50f);
            }
            for (int id = level.Pickups.Length - 8; id < level.Pickups.Length; id++)
            {
                Vector3 at = level.Pickups[id].Position, open = LevelRogueCheck.NearestGround(at) - LevelRogueBuilder.Flat(at);
                Shot("pickup-" + id, at + open.normalized * 1.6f + Vector3.up * 0.8f, at, 50f);
            }
            var views = new (int Group, string Name, Vector3 Eye, Vector3 Look)[]
            {
                (0, "alley", new Vector3(6.4f, 1.65f, 24f), new Vector3(7.6f, 1f, 32f)), (0, "market", new Vector3(28.4f, 1.65f, 72f), new Vector3(27.6f, 1.2f, 82f)),
                (0, "west", new Vector3(21.5f, 1.65f, 74.5f), new Vector3(22f, 1f, 82f)), (0, "station", new Vector3(36f, 1.65f, 121f), new Vector3(29.5f, 1f, 131f)),
                (1, "alley", new Vector3(6.6f, 1.65f, 15.5f), new Vector3(7.8f, 1f, 23f)), (1, "corner", new Vector3(13f, 1.65f, 40.4f), new Vector3(24f, 1f, 39.5f)),
                (1, "market", new Vector3(28.6f, 1.65f, 66f), new Vector3(29.5f, 1.1f, 75f)), (1, "station", new Vector3(36f, 1.65f, 121f), new Vector3(30f, 1f, 131f)),
                (2, "alley", new Vector3(6.4f, 1.65f, 25.5f), new Vector3(7.6f, 0.8f, 33f)), (2, "corner", new Vector3(14f, 1.65f, 40.4f), new Vector3(24f, 1f, 39.5f)),
                (2, "market", new Vector3(27f, 1.65f, 61f), new Vector3(28.4f, 1f, 69f)), (2, "north", new Vector3(28.4f, 1.65f, 80f), new Vector3(28f, 1f, 90f)),
                (2, "back-alley", new Vector3(46.5f, 1.65f, 91f), new Vector3(46f, 1.2f, 100f)), (2, "station", new Vector3(36f, 1.65f, 121f), new Vector3(29.5f, 1f, 131f))
            };
            Doors(GateMode.Open, false);
            root.Find("Arena").gameObject.SetActive(true);
            foreach (CircleDef circle in level.Circles)
            {
                Vector3 hand = LevelRogueBuilder.Flat(circle.SwitchPosition), outward = (hand - circle.Center).normalized, aside = Vector3.Cross(Vector3.up, outward);
                Shot("ring-" + circle.Id, circle.Center + outward * 9.5f + aside * 4f + Vector3.up * 1.7f, circle.Center + Vector3.up);
                Shot("ring-switch-" + circle.Id, hand + outward * 1.1f + aside * 0.4f + Vector3.up * 1.65f, hand - outward * 0.2f + Vector3.up * 1.1f);
            }
            Shot("arena", new Vector3(36f, 1.7f, 151f), new Vector3(33f, 1.4f, 126f), 75f);
            foreach ((int group, string name, Vector3 eye, Vector3 look) in views)
            {
                for (int i = 0; i < level.ObstacleGroups.Length; i++) level.ObstacleGroups[i].SetActive(i == group);
                Shot("group" + group + "-" + name, eye, look);
            }
        }

        /// <summary>Props without a box that something new stands in.</summary>
        private static IEnumerable<string> Clashes(Transform root)
        {
            Bounds Shrunk(Renderer r) => new Bounds(r.bounds.center, r.bounds.size * 0.8f);
            List<(string Name, Bounds Bounds)> old = GameObject.Find(EnvBake.ArtRoot).GetComponentsInChildren<MeshRenderer>()
                .Where(r => r.enabled && r.bounds.min.y < 1.5f && r.bounds.max.y > 0.12f && r.bounds.size.magnitude < 5f && !r.name.StartsWith("Light", StringComparison.Ordinal) && !r.name.EndsWith("LOD1", StringComparison.Ordinal) && !r.name.EndsWith("LOD2", StringComparison.Ordinal))
                .Select(r => (r.transform.parent.name + "/" + r.name, Shrunk(r))).ToList();
            foreach (Collider mine in root.GetComponentsInChildren<Collider>())
                foreach ((string name, Bounds bounds) in old)
                    if (mine.bounds.Intersects(bounds)) yield return mine.transform.parent.name + "/" + mine.name + " " + mine.transform.position + " with " + name + " " + bounds.center;
        }
    }
}
