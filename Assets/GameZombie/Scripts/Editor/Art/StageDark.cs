using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GameZombie.Host;
using GameZombie.Sim;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace GameZombie.Editor
{
    /// <summary>
    /// The scenes without power: one for every pair of <see cref="RunBlackout.Pairs"/>, beside its lit twin. Boxes, doors, ways and
    /// things come from the same code (<see cref="StageBuilder"/>); <see cref="BlackoutLook"/> takes the light away, and what is
    /// left is baked for each of them alone.
    /// </summary>
    public static class StageDark
    {
        private const string Folder = ".tmp/shots/dark";

        /// <summary>By scene.</summary>
        internal static Dictionary<string, RoutePair> Pairs => RunBlackout.Pairs.ToDictionary(SceneOf);

        internal static string SceneOf(RoutePair pair) =>
            BuildPaths.Scenes + "/" + RunDirector.SceneFor(new StagePlan { First = pair.First, Second = pair.Second, Mark = RouteMark.Blackout }) + ".unity";

        internal static bool Is(string scene) => Pairs.ContainsKey(scene);

        /// <summary>For <see cref="MoreStages.Baked"/>: what decides how the light of a dark scene looks, on top of the files of its pieces.</summary>
        internal static IEnumerable<string> Sources(string scene)
        {
            if (!Pairs.TryGetValue(scene, out RoutePair pair)) yield break;
            yield return nameof(BlackoutLook);
            if (pair.Equals(new RoutePair(RoutePiece.P02, RoutePiece.P01))) yield return nameof(AlleySign);
        }

        /// <summary>
        /// For <see cref="ConfigBuilder.OfferRuns"/>: a bit for every pair whose dark scene is in the build and has light. An old light is
        /// for the player build to refuse; with none at all the street would be black, and nobody would say so.
        /// </summary>
        internal static int Offered(IEnumerable<string> built) => Bits(built.Where(name => File.Exists(BuildPaths.Scenes + "/" + name + "_Lighting.json")).ToArray());

        internal static int Bits(ICollection<string> scenes)
        {
            int bits = 0;
            for (int i = 0; i < RunBlackout.Pairs.Count; i++)
            {
                string scene = Path.GetFileNameWithoutExtension(SceneOf(RunBlackout.Pairs[i]));
                if (scenes.Contains(scene)) bits |= 1 << i;
                else Debug.LogWarning("The road without power is not offered through " + RunBlackout.Pairs[i] + ": " + scene + " is not in the build, or it was never baked.");
            }
            return bits;
        }

        /// <summary>
        /// Second of two starts of the Editor. The first one is StageBuilder.BuildSome (or ProjectBuilder.BuildAll) and then
        /// EnvBake.UseLocalCache. Bakes the dark scenes whose light is stale, takes pictures of them and measures how dark they are
        /// (in .tmp/shots/dark or GZ_SHOTS), and puts the road on offer. What is baked stays, so it can be run again. GZ_BAKE_DRAFT=1
        /// is enough for a first look, but no player can be built with that.
        /// </summary>
        public static void Run()
        {
            var failed = new List<string>();
            void Try(string name, Action work)
            {
                double start = EditorApplication.timeSinceStartup;
                try
                {
                    work();
                    Debug.Log($"Dark stages: {name}, {EditorApplication.timeSinceStartup - start:0} s.");
                }
                catch (Exception e)
                {
                    failed.Add(name);
                    Debug.LogError($"Dark stages: {name} failed: {e}");
                }
                EditorUtility.UnloadUnusedAssetsImmediate();
            }

            string[] scenes = Pairs.Keys.ToArray(), missing = scenes.Where(scene => !File.Exists(scene)).ToArray();
            if (missing.Length > 0) throw new InvalidOperationException("Run StageBuilder.BuildSome first. There is no " + string.Join(", ", missing));
            try
            {
                foreach (string scene in scenes)
                    if (!EnvBake.IsCurrent(scene)) Try("light of " + scene, () => EnvBake.BakeOne(scene));
            }
            finally { EnvBake.RestoreCache(); }
            foreach (string scene in scenes) Try("pictures of " + scene, () => Look(scene));
            // BuildAll writes the whole list. Whoever built these scenes alone has not run it.
            EditorBuildSettings.scenes = EditorBuildSettings.scenes.Concat(scenes.Except(EditorBuildSettings.scenes.Select(old => old.path)).Select(scene => new EditorBuildSettingsScene(scene, true))).ToArray();
            ConfigBuilder.OfferRuns();
            AssetDatabase.SaveAssets();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            if (failed.Count > 0) throw new InvalidOperationException("Dark stages: failed, see above: " + string.Join("; ", failed));
        }

        /// <summary>The same pictures from the same places as of the lit twin, and then the walk.</summary>
        private static void Look(string scene)
        {
            string name = Path.GetFileNameWithoutExtension(scene), shots = Environment.GetEnvironmentVariable("GZ_SHOTS"), stage = Environment.GetEnvironmentVariable("GZ_STAGE");
            string folder = string.IsNullOrEmpty(shots) ? Folder : shots;
            // StageShots takes its orders from these. Whoever takes pictures later must find his own again.
            Environment.SetEnvironmentVariable("GZ_SHOTS", folder);
            Environment.SetEnvironmentVariable("GZ_STAGE", name);
            try { StageShots.Capture(); }
            finally
            {
                Environment.SetEnvironmentVariable("GZ_SHOTS", shots);
                Environment.SetEnvironmentVariable("GZ_STAGE", stage);
            }
            Walk(name, Path.Combine(folder, name));
        }

        // ---- Is it dark enough to be a blackout, and light enough to play?

        private const float Step = 8f, Far = 15f, Near = 9f, Eye = 1.65f;
        /// <summary>Steps of 255 on the finished picture: what stands out from its background, and what is black to a player.</summary>
        private const float StandsOut = 4f, Black = 3f;
        /// <summary>A third of a body is enough to know what it is, and half a picture may be shade.</summary>
        private const float Recognised = 0.33f, Shade = 0.5f;

        /// <summary>
        /// The way of one seed, without a flashlight: every few metres somebody of the size of a zombie stands as far off as one sees
        /// it on this road, or as far as the street is straight. He has to stand out from what is behind him, and what the player
        /// looks at must not be black. The pictures with him are kept.
        /// </summary>
        private static void Walk(string name, string folder)
        {
            var level = Object.FindAnyObjectByType<LevelDefinition>();
            Camera camera = Camera.main;
            RenderTexture target = camera.targetTexture;
            Vector3[] way = new[] { level.SurvivorSpawns[0].Position }.Concat(new[] { level.Route, level.OutOfFirst[1].Route, level.IntoSecond[2].Route, level.OutOfSecond[0].Route }.SelectMany(part => part.Select(node => node.Position))).ToArray();
            float length = 0f;
            for (int i = 1; i < way.Length; i++) length += Vector3.Distance(way[i - 1], way[i]);
            Vector3 At(float metre)
            {
                for (int i = 1; i < way.Length; i++)
                {
                    float part = Vector3.Distance(way[i - 1], way[i]);
                    if (metre <= part) return Vector3.Lerp(way[i - 1], way[i], part > 0f ? metre / part : 0f);
                    metre -= part;
                }
                return way[way.Length - 1];
            }

            var sheet = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            float[] Picture()
            {
                // As in StageShots: probe streaming and the temporal upscaler need several frames to settle.
                for (int i = 0; i < 24; i++) RenderPipeline.SubmitRenderRequest(camera, new RenderPipeline.StandardRequest { destination = target });
                RenderTexture.active = target;
                sheet.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                return Smooth(sheet.GetPixels32(), target.width, target.height);
            }

            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            Object.DestroyImmediate(body.GetComponent<Collider>());
            body.transform.localScale = new Vector3(0.5f, 0.86f, 0.5f);
            Material skin = new Material(Shader.Find("Universal Render Pipeline/Lit")), white = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            skin.SetColor("_BaseColor", new Color(0.17f, 0.15f, 0.13f));
            skin.SetFloat("_Smoothness", 0.25f);
            white.SetColor("_BaseColor", Color.white);
            var renderer = body.GetComponent<MeshRenderer>();
            int places = 0, hidden = 0, dark = 0;
            try
            {
                Physics.SyncTransforms();
                for (float metre = 0f; metre < length - Near; metre += Step)
                {
                    Vector3 eye = At(metre) + Vector3.up * Eye;
                    float off = Far;
                    while (off >= Near && (Vector3.Distance(At(metre), At(metre + off)) < Near || Physics.Linecast(eye, At(metre + off) + Vector3.up * 1.2f, GameLayers.WorldMask))) off -= 1f;
                    if (off < Near) continue;
                    Vector3 foot = At(metre + off);
                    camera.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(foot + Vector3.up * 1.2f - eye));
                    body.SetActive(false);
                    float[] without = Picture();
                    body.SetActive(true);
                    body.transform.position = foot + Vector3.up * 0.86f;
                    renderer.sharedMaterial = white;
                    float[] shape = Picture();
                    renderer.sharedMaterial = skin;
                    float[] with = Picture();
                    int all = 0, seen = 0, black = 0;
                    for (int i = 0; i < shape.Length; i++)
                    {
                        if (without[i] < Black) black++;
                        if (shape[i] - without[i] < 60f) continue;
                        all++;
                        if (Mathf.Abs(with[i] - without[i]) >= StandsOut) seen++;
                    }
                    // Behind a stall or a car.
                    if (all < 400) continue;
                    float shown = (float)seen / all, shade = (float)black / shape.Length;
                    places++;
                    if (shown < Recognised) hidden++;
                    if (shade > Shade) dark++;
                    File.WriteAllBytes(Path.Combine(folder, "walk-" + metre.ToString("000") + ".jpg"), sheet.EncodeToJPG(88));
                    Debug.Log($"Walk {name} at {metre:0} m, {eye.x:0.0} {eye.z:0.0}: somebody at {Vector3.Distance(eye, foot):0} m shows with {shown:P0} of him, {shade:P0} of the picture is black"
                              + (shown < Recognised || shade > Shade ? ". TOO DARK" : "."));
                }
            }
            finally
            {
                RenderTexture.active = null;
                foreach (Object made in new Object[] { body, skin, white, sheet }) Object.DestroyImmediate(made);
            }
            string sum = $"Walk {name}: {places} places, somebody is lost in the dark at {hidden}, the picture is mostly black at {dark}.";
            if (places == 0 || hidden + dark > 0) Debug.LogError(sum + " See Moonlight and Skylight in BlackoutLook, or hang one more lantern there.");
            else Debug.Log(sum);
        }

        /// <summary>Luminance, 0 to 255, each pixel the mean of the 3 x 3 around it: the film grain is not something one sees.</summary>
        private static float[] Smooth(Color32[] picture, int width, int height)
        {
            float[] raw = picture.Select(c => 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b).ToArray(), smooth = new float[raw.Length];
            for (int y = 1; y < height - 1; y++)
                for (int x = 1; x < width - 1; x++)
                {
                    float sum = 0f;
                    for (int dy = -1; dy <= 1; dy++)
                        for (int dx = -1; dx <= 1; dx++) sum += raw[(y + dy) * width + x + dx];
                    smooth[y * width + x] = sum / 9f;
                }
            return smooth;
        }
    }
}
