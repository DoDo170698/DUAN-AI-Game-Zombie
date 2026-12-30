using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace GameZombie.Editor
{
    /// <summary>
    /// Renders still pictures of the built level without a player build, for looking at the art while it is made. Test figures
    /// 1.8 m tall stand where zombies would, to judge whether they can be seen. Folder: environment variable GZ_SHOTS.
    /// </summary>
    public static class EnvShots
    {
        private static readonly (string Name, Vector3 Eye, Vector3 Target)[] Views =
        {
            ("area-A", new Vector3(12.6f, 1.65f, 1.2f), new Vector3(5f, 1.8f, 13f)), ("area-B1", new Vector3(7f, 1.65f, 13f), new Vector3(7f, 1.7f, 34f)),
            ("area-B2", new Vector3(10f, 1.65f, 40f), new Vector3(28f, 1.6f, 40.2f)), ("area-B3", new Vector3(27.2f, 1.65f, 42.5f), new Vector3(26.9f, 1.8f, 60f)),
            ("area-A2", new Vector3(18f, 1.65f, 23f), new Vector3(10f, 1.3f, 30f)), ("area-C", new Vector3(27f, 1.65f, 61.5f), new Vector3(33f, 1.5f, 80f)),
            ("market-wide", new Vector3(7f, 1.65f, 62f), new Vector3(52f, 1.2f, 94f)), ("area-C-north", new Vector3(48f, 1.65f, 92f), new Vector3(20f, 1.6f, 72f)),
            ("area-D", new Vector3(29f, 1.65f, 97f), new Vector3(28f, 1.4f, 110f)), ("area-D2", new Vector3(46f, 1.65f, 97f), new Vector3(46f, 1.7f, 114f)),
            ("area-E", new Vector3(26f, 1.65f, 114.5f), new Vector3(46f, 1.6f, 115.5f)), ("holdout", new Vector3(18f, 1.65f, 122f), new Vector3(36f, 1.2f, 144f)),
            ("area-F-south", new Vector3(50f, 1.65f, 150f), new Vector3(30f, 2f, 122f)),
            ("area-A1", new Vector3(3.6f, 1.65f, 28.8f), new Vector3(-2f, 1.1f, 21f)), ("area-A3", new Vector3(30.8f, 1.65f, 45.5f), new Vector3(38f, 1.1f, 53f)),
            ("gate-2", new Vector3(30f, 1.65f, 113.5f), new Vector3(36f, 2.4f, 118f)), ("rescue-far", new Vector3(36f, 1.65f, 119.5f), new Vector3(36f, 1.7f, 144f)),
            ("radio-post", new Vector3(31f, 1.65f, 131f), new Vector3(24f, 1.3f, 136f)),
            ("gate-1-switch", new Vector3(26.5f, 1.65f, 57.2f), new Vector3(25.2f, 1.45f, 58f)), ("dark-corner", new Vector3(7f, 1.65f, 40f), new Vector3(0f, 1.65f, 40f))
        };

        /// <summary>One editor start for a whole look at a change: settings, content, light, pictures. GZ_BAKE=0 skips the light.</summary>
        public static void RebuildAndCapture()
        {
            RenderSetupBuilder.Build();
            ProjectBuilder.BuildAll();
            if (Environment.GetEnvironmentVariable("GZ_BAKE") != "0")
            {
                ProjectBuilder.BakeLighting();
                // Again, so that the pictures also show whether the light survives a rebuild of the gameplay objects.
                ProjectBuilder.BuildAll();
            }
            Capture();
        }

        public static void Capture()
        {
            string folder = Environment.GetEnvironmentVariable("GZ_SHOTS");
            if (string.IsNullOrEmpty(folder)) throw new InvalidOperationException("Set GZ_SHOTS to a folder.");
            Directory.CreateDirectory(folder);
            string only = Environment.GetEnvironmentVariable("GZ_SHOTS_ONLY") ?? "";
            SceneKit.OpenForPicture(BuildPaths.LevelScene);
            Camera camera = Camera.main;
            camera.farClipPlane = 200f;
            // The view model of the player hangs under the camera.
            foreach (Transform child in camera.transform) child.gameObject.SetActive(false);
            CheckSigns();
            // The match shows one lamp per switch; the scene file holds both.
            foreach (string lamp in new[] { "Lamp Open 1", "Lamp Open 2" }) GameObject.Find(lamp).SetActive(false);
            Mannequins();
            var target = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            camera.targetTexture = target;
            foreach ((string name, Vector3 eye, Vector3 look) in Views)
            {
                if (only.Length > 0 && Array.IndexOf(only.Split(','), name) < 0) continue;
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
            // Whoever opens the level next would get it with the test figures, and without its colliders.
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        /// <summary>
        /// Can every shop sign be read from the street? Rays from the eyes of a walker to 7 x 5 points of each sign, straight
        /// in front and from both sides. The scene is not saved, so the colliders for it are thrown away.
        /// </summary>
        private static void CheckSigns()
        {
            foreach (Collider collider in UnityEngine.Object.FindObjectsByType<Collider>(FindObjectsInactive.Exclude)) collider.enabled = false;
            Transform art = GameObject.Find(EnvBake.ArtRoot).transform;
            foreach (MeshRenderer renderer in art.GetComponentsInChildren<MeshRenderer>())
            {
                string kind = renderer.transform.parent.name;
                if (!renderer.enabled || renderer.name.StartsWith("Light Cone", StringComparison.Ordinal) || renderer.name.EndsWith("LOD1", StringComparison.Ordinal) ||
                    renderer.name.EndsWith("LOD2", StringComparison.Ordinal) || kind == "Ground") continue;
                renderer.gameObject.AddComponent<MeshCollider>().sharedMesh = renderer.GetComponent<MeshFilter>().sharedMesh;
            }
            Physics.SyncTransforms();
            int signs = 0, bad = 0;
            foreach (Transform sign in art.GetComponentsInChildren<Transform>())
            {
                if (!sign.name.StartsWith("Sign_", StringComparison.Ordinal) || sign.parent.name.StartsWith("Sign_", StringComparison.Ordinal)) continue;
                bool tall = sign.name.StartsWith("Sign_Tall", StringComparison.Ordinal);
                Bounds local = sign.GetComponentInChildren<MeshFilter>().sharedMesh.bounds;
                signs++;
                float best = 0f, front = 0f;
                string blocker = "";
                foreach (float turn in tall ? new[] { -1f, 1f } : new[] { 0f, -1f, 1f })
                {
                    // A tall sign shows its faces along the street, a wide one across it.
                    Vector3 middle = sign.TransformPoint(tall ? new Vector3(0f, 0f, local.center.z) : new Vector3(0f, 0f, local.max.z));
                    Vector3 out_ = sign.forward * (tall ? 2f : 5f) + sign.right * turn * (tall ? 6f : 3.5f);
                    out_.y = 0f;
                    float room = Physics.Raycast(middle + sign.forward * 0.1f, out_.normalized, out RaycastHit wall, out_.magnitude) && wall.distance > 1.5f ? wall.distance - 0.4f : out_.magnitude;
                    Vector3 eye = middle + out_.normalized * room;
                    eye.y = 1.65f;
                    int seen = 0;
                    for (int i = 0; i < 7; i++)
                    for (int j = 0; j < 5; j++)
                    {
                        float across = Mathf.Lerp(-0.92f, 0.92f, i / 6f), up = Mathf.Lerp(-0.85f, 0.85f, j / 4f);
                        Vector3 point = sign.TransformPoint(tall ? new Vector3(turn * (local.max.x + 0.02f), local.extents.y * up, local.center.z + local.extents.z * 0.8f * across)
                            : new Vector3(local.extents.x * across, local.center.y + local.extents.y * up * 0.9f, local.max.z + 0.02f));
                        bool hit = Physics.Linecast(eye, point, out RaycastHit block) && !block.transform.IsChildOf(sign);
                        if (!hit) seen++;
                        else blocker = block.transform.parent.name + "/" + block.transform.name;
                    }
                    float share = seen / 35f;
                    best = Mathf.Max(best, share);
                    if (turn == 0f) front = share;
                }
                bool readable = tall ? best > 0.95f : front > 0.95f || best > 0.99f;
                if (!readable) bad++;
                if (!readable || blocker != "") Debug.Log("Sign " + (readable ? "ok " : "HIDDEN ") + sign.name + " at " + sign.position + " in " + sign.parent.parent.name + ": front " + front.ToString("P0") + ", best " + best.ToString("P0") + ", blocker " + blocker);
            }
            Debug.Log("Signs checked: " + signs + ", hidden: " + bad);
            foreach (MeshCollider collider in art.GetComponentsInChildren<MeshCollider>()) UnityEngine.Object.DestroyImmediate(collider);
        }

        private static void Mannequins()
        {
            foreach (Vector3 foot in new[]
                     {
                         new Vector3(6.3f, 0f, 24f), new Vector3(7.8f, 0f, 33f), new Vector3(20f, 0f, 39.5f), new Vector3(26.2f, 0f, 52f), new Vector3(28f, 0f, 57f), new Vector3(28.6f, 0f, 72f),
                         new Vector3(35f, 0f, 79f), new Vector3(22f, 0f, 74f), new Vector3(28f, 0f, 107f), new Vector3(30f, 0f, 136f), new Vector3(40f, 0f, 141f), new Vector3(36f, 0f, 147f)
                     })
            {
                GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                body.transform.position = foot + Vector3.up * 0.9f;
                body.transform.localScale = new Vector3(0.45f, 0.9f, 0.45f);
                body.GetComponent<MeshRenderer>().sharedMaterial = ArtBuilder.Material("M_Wall");
            }
        }
    }
}
