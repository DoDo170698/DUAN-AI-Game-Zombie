using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using GameZombie.Client;
using GameZombie.Host;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

namespace GameZombie.Editor
{
    /// <summary>
    /// Pictures and costs of what the renderer adds: mirror, air, wet ground. Unlike StageShots with what only a match has: puddles
    /// that mirror, the lamp on the gun, walkers, rain. GZ_SHOTS is the folder. GZ_LOOK are names of views with commas, all without it;
    /// after a name may stand +lamp, +walkers, +near for walkers at arm's length, +rain, and to choose by eye +road150 for asphalt of 150 % brightness, +air200 for twice the
    /// haze. GZ_TIER are quality levels with commas, each with a folder of its own.
    /// GZ_LAMP=1 is the lamp on the gun in every picture. GZ_TIME are the names of the looks to measure, or 1 for all.
    /// </summary>
    public static class RenderLook
    {
        private readonly struct View
        {
            public readonly string Scene, Name;
            public readonly Vector3 Eye, Target;
            public View(string scene, string name, Vector3 eye, Vector3 target) => (Scene, Name, Eye, Target) = (scene, name, eye, target);
        }

        private const string Alley = "Stage_P01_P02", Station = "Stage_P03";

        // The first four are those of StageShots, so that before and after are the same.
        private static readonly View[] Views =
        {
            new View(Alley, "branch-west", new Vector3(-6f, 1.65f, 6f), new Vector3(-20f, 1.5f, 6f)), new View(Alley, "alley-west", new Vector3(-3f, 1.65f, 48f), new Vector3(-20f, 1.6f, 49f)),
            new View(Alley, "fork", new Vector3(0f, 1.65f, 40f), new Vector3(0f, 1.8f, 58f)), new View(Alley, "second", new Vector3(0f, 1.65f, 69f), new Vector3(3f, 1.5f, 90f)),
            new View(Alley, "cross", new Vector3(-20f, 1.65f, 125f), new Vector3(10f, 1.6f, 125f)), new View(Alley, "joint-1", new Vector3(-19f, 1.65f, 64f), new Vector3(10f, 1.6f, 64.6f)),
            // Close to a wall and to the road, where a scan has to hold.
            new View(Alley, "near-wall", new Vector3(-9f, 1.65f, 6.4f), new Vector3(-11.5f, 1.2f, 8.6f)), new View(Alley, "near-road", new Vector3(-8f, 1.65f, 6f), new Vector3(-10.4f, 0f, 6f)),
            new View(Alley, "near-plaster", new Vector3(-9f, 1.65f, 49f), new Vector3(-11f, 1.1f, 51.4f))
        };

        public static void Shoot() => Shoot("");

        /// <summary>For a second look in the same Editor run, after something else has been built.</summary>
        public static void ShootAgain() => Shoot("-2");

        private static string[] List(string variable) => (Environment.GetEnvironmentVariable(variable) ?? "").Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries);

        private static void Shoot(string more)
        {
            string folder = (Environment.GetEnvironmentVariable("GZ_SHOTS") ?? throw new InvalidOperationException("Set GZ_SHOTS to a folder.")) + more;
            string[] looks = List("GZ_LOOK"), tiers = List("GZ_TIER");
            int before = QualitySettings.GetQualityLevel();
            foreach (string tier in tiers) if (Array.IndexOf(QualitySettings.names, tier) < 0) throw new InvalidOperationException("No quality level " + tier);
            try
            {
                foreach (string scene in new[] { Alley, Station })
                {
                    // Opening a level takes longer than all its pictures, so every tier is shot in one go.
                    if (looks.Length > 0 && !looks.Any(look => look.StartsWith("way-", StringComparison.Ordinal) ? scene == Station : Views.Any(view => view.Scene == scene && view.Name == Of(look)))) continue;
                    SceneKit.OpenForPicture(BuildPaths.Scenes + "/" + scene + ".unity");
                    View[] views = (scene == Station ? Way(scene) : Views.Where(view => view.Scene == scene)).ToArray();
                    var chosen = new List<(string Look, View View)>();
                    if (looks.Length == 0) foreach (View view in views) chosen.Add((view.Name, view));
                    foreach (string look in looks) foreach (View view in views) if (view.Name == Of(look)) chosen.Add((look, view));
                    Shoot(chosen, folder, tiers.Length > 0 ? tiers : new[] { "" });
                }
            }
            finally { QualitySettings.SetQualityLevel(before, true); }
        }

        /// <summary>The view of a look, without what is added to it.</summary>
        private static string Of(string look) => look.Split('+')[0];

        private static IEnumerable<View> Way(string scene)
        {
            var level = Object.FindAnyObjectByType<LevelDefinition>();
            Vector3[] way = new[] { level.SurvivorSpawns[0].Position }.Concat(level.Route.Select(node => node.Position)).ToArray();
            for (int i = 0; i + 1 < way.Length; i++) yield return new View(scene, "way-" + i, way[i] + Vector3.up * 1.65f, way[i + 1] + Vector3.up * 1.5f);
        }

        private static void Shoot(List<(string Look, View View)> chosen, string folder, string[] tiers)
        {
            Camera camera = Camera.main;
            camera.farClipPlane = 250f;
            foreach (Transform child in camera.transform) child.gameObject.SetActive(false);
            var target = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            camera.targetTexture = target;
            Physics.SyncTransforms();
            Puddles();
            Light lamp = Lamp(camera.transform);
            bool always = Environment.GetEnvironmentVariable("GZ_LAMP") == "1";
            string[] timed = List("GZ_TIME");
            RainView rain = null;
            // Rain comes last: once it falls it falls until the scene is closed.
            foreach (bool wet in new[] { false, true })
            foreach (string tier in tiers)
            {
                if (tier.Length > 0) QualitySettings.SetQualityLevel(Array.IndexOf(QualitySettings.names, tier), true);
                string place = Path.Combine(folder, tier);
                Directory.CreateDirectory(place);
                foreach ((string look, View view) in chosen.Where(one => one.Look.Contains("+rain") == wet))
                {
                    camera.transform.SetPositionAndRotation(view.Eye, Quaternion.LookRotation(view.Target - view.Eye));
                    lamp.enabled = always || look.Contains("+lamp");
                    GameObject[] known = camera.gameObject.scene.GetRootGameObjects();
                    // A level takes minutes to open: whatever fails here costs one picture, not the others.
                    try
                    {
                        if (wet) rain ??= Rain(camera, view.Eye);
                        if (look.Contains("+near")) KeyArt.Walkers(camera.transform, 2.4f, 3f, 3.8f, 5f, 6.5f);
                        else if (look.Contains("+walkers")) KeyArt.Walkers(camera.transform, 8f, 12f, 15f, 20f);
                    }
                    catch (Exception e) { Debug.LogException(e); }
                    Action again = Tune(look);
                    for (int i = 0; i < 40; i++) RenderPipeline.SubmitRenderRequest(camera, new RenderPipeline.StandardRequest { destination = target });
                    RenderTexture.active = target;
                    var picture = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
                    picture.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                    File.WriteAllBytes(Path.Combine(place, look + ".png"), picture.EncodeToPNG());
                    Object.DestroyImmediate(picture);
                    Debug.Log("Look " + tier + " " + look);
                    if (timed.Contains("1") || timed.Contains(look)) Measure(look, camera);
                    again?.Invoke();
                    foreach (GameObject root in camera.gameObject.scene.GetRootGameObjects().Except(known)) Object.DestroyImmediate(root);
                }
            }
            rain?.Release();
        }

        /// <summary>How many times as much a look wants of something: 1.5 for +road150. 1 if it says nothing.</summary>
        private static float Times(string look, string what)
        {
            int at = look.IndexOf("+" + what, StringComparison.Ordinal);
            return at < 0 ? 1f : int.Parse(look.Substring(at + 1 + what.Length).Split('+')[0]) / 100f;
        }

        /// <summary>Another tone of the asphalt, more haze, for one picture; what it returns takes that back.</summary>
        private static Action Tune(string look)
        {
            Action again = null;
            float road = Times(look, "road"), air = Times(look, "air");
            if (road != 1f)
                foreach (string name in new[] { "AsphaltWet", "AsphaltDamp" })
                {
                    Material material = EnvKit.Material(name);
                    Color before = material.GetColor("_BaseColor");
                    void Set(Color tone)
                    {
                        material.SetColor("_BaseColor", tone);
                        EditorUtility.ClearDirty(material);
                    }
                    Set((before.linear * road).gamma);
                    again += () => Set(before);
                }
            if (air != 1f)
                foreach (ScriptableRendererData renderer in ((UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline).rendererDataList)
                foreach (StreetAirFeature feature in renderer.rendererFeatures.OfType<StreetAirFeature>())
                {
                    float before = new SerializedObject(feature).FindProperty("_haze").floatValue;
                    void Set(float haze)
                    {
                        var serialized = new SerializedObject(feature);
                        serialized.FindProperty("_haze").floatValue = haze;
                        serialized.ApplyModifiedPropertiesWithoutUndo();
                        feature.Create();
                        EditorUtility.ClearDirty(feature);
                    }
                    Set(before * air);
                    again += () => Set(before);
                }
            return again;
        }

        /// <summary>
        /// "Mưa Lớn" at its height, as CombatVfx draws it. Once is enough: outside a match no frame ends, and what has been handed
        /// to the renderer stays until the scene is closed. The rain itself goes with the camera.
        /// </summary>
        private static RainView Rain(Camera camera, Vector3 eye)
        {
            Material Copy(string name) => new Material(BuildPaths.Load<Material>(WeaponAssetImport.Vfx + "/" + name + ".mat"));
            var rain = new RainView(new RainArt { Rain = Copy("M_Vfx_Rain"), WetGround = Copy("M_Vfx_WetGround") }, Object.FindAnyObjectByType<LevelDefinition>(), camera);
            AsyncGPUReadback.WaitAllRequests();
            rain.Jump();
            rain.Draw(eye, 1f, true, 5f);
            return rain;
        }

        /// <summary>What StreetLife says in a match when a puddle is in sight.</summary>
        private static void Puddles()
        {
            StreetMirrorFeature.PuddlesInSight = true;
        }

        /// <summary>As Flashlight has it, for a wall ten metres away.</summary>
        private static Light Lamp(Transform eyes)
        {
            Light light = new GameObject("Flashlight").AddComponent<Light>();
            light.transform.SetParent(eyes, false);
            light.transform.localPosition = new Vector3(0.1f, -0.08f, 0.3f);
            light.type = LightType.Spot;
            light.color = new Color(1f, 0.94f, 0.84f);
            light.spotAngle = 58f;
            light.innerSpotAngle = 14f;
            light.range = 25f;
            light.intensity = 60f;
            light.shadows = LightShadows.Soft;
            light.shadowNearPlane = 0.9f;
            light.gameObject.AddComponent<UniversalAdditionalLightData>().softShadowQuality = SoftShadowQuality.Low;
            return light;
        }

        /// <summary>
        /// Milliseconds of a frame in full HD with each feature on and off. The Editor cannot ask the graphics card for its times
        /// here, so many frames are drawn and waited for; the difference is what counts.
        /// </summary>
        private static void Measure(string name, Camera camera)
        {
            RenderTexture before = camera.targetTexture;
            var target = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            camera.targetTexture = target;
            var asset = (UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline;
            ScriptableRendererFeature[] features = asset.rendererDataList[0].rendererFeatures.Where(feature => feature != null && feature.isActive).ToArray();
            float Time()
            {
                // Other programs only ever make a frame longer: the shortest of many short turns is the nearest to the truth.
                Frames(camera, target, 10);
                float least = float.MaxValue;
                for (int turn = 0; turn < 16; turn++) least = Mathf.Min(least, Frames(camera, target, 8));
                return least;
            }
            float all = Time();
            string line = $"Cost {name} {QualitySettings.names[QualitySettings.GetQualityLevel()]}: all {all:0.00} ms";
            foreach (ScriptableRendererFeature feature in features)
            {
                feature.SetActive(false);
                float without = Time();
                feature.SetActive(true);
                line += $"; {feature.GetType().Name} {all - without:0.00}";
            }
            // The walls and grounds as URP would draw them, with the same pictures.
            Material[] walls = Object.FindObjectsByType<MeshRenderer>().SelectMany(renderer => renderer.sharedMaterials).Where(look => look != null && look.shader.name == "GameZombie/Surface").Distinct().ToArray();
            Shader own = walls.Length > 0 ? walls[0].shader : null, lit = Shader.Find("Universal Render Pipeline/Lit");
            foreach (Material wall in walls)
            {
                wall.shader = lit;
                wall.EnableKeyword("_NORMALMAP");
                wall.EnableKeyword("_METALLICSPECGLOSSMAP");
            }
            float plain = Time();
            foreach (Material wall in walls)
            {
                wall.shader = own;
                wall.shaderKeywords = new string[0];
                EditorUtility.ClearDirty(wall);
            }
            Debug.Log(line + $"; surfaces over Lit {all - plain:0.00}; again {Time():0.00}");
            camera.targetTexture = before;
            target.Release();
            Object.DestroyImmediate(target);
        }

        private static float Frames(Camera camera, RenderTexture target, int count)
        {
            Wait(target);
            var watch = Stopwatch.StartNew();
            for (int i = 0; i < count; i++) RenderPipeline.SubmitRenderRequest(camera, new RenderPipeline.StandardRequest { destination = target });
            Wait(target);
            return (float)watch.Elapsed.TotalMilliseconds / count;
        }

        private static void Wait(RenderTexture target)
        {
            RenderTexture.active = target;
            var pixel = new Texture2D(1, 1, TextureFormat.RGB24, false);
            pixel.ReadPixels(new Rect(0, 0, 1, 1), 0, 0);
            Object.DestroyImmediate(pixel);
            RenderTexture.active = null;
        }
    }
}
