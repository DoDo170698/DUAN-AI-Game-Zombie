using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace GameZombie.Editor
{
    /// <summary>
    /// Bakes lightmaps, probe volumes and reflections, and remembers from which inputs. Baked light hangs on the very objects
    /// it was made for, so a rebuild keeps the environment, the moon and the probes of a scene while its inputs are the same,
    /// and only makes the gameplay objects anew. The player build refuses stale light.
    /// </summary>
    public static class EnvBake
    {
        /// <summary>Root object of everything that takes part in the bake, except the moon and the probe data.</summary>
        public const string ArtRoot = "Environment";
        /// <summary>Name of objects that are there while the light is baked and at no other time.</summary>
        internal const string BakeOnly = "Bake Only";

        /// <summary>The scenes with baked light, each with the files of its own that decide how the light looks.</summary>
        private static readonly (string Path, string[] Sources)[] Baked =
        {
            (BuildPaths.LevelScene, new[] { "P01HemGap", "P02SanCho", "P03BenXe", "M1Links" }),
            (BuildPaths.PerfScene, new string[0]),
            (StageLayout.P01P02, new[] { "StageLayout", "StageTidy", "SignSight", "K01TiemTapHoa", "StageJoint", "P01HemGap", "P02SanCho" }),
            (StageLayout.P02P01, new[] { "StageLayout", "StageTidy", "SignSight", "AlleySign", "K01TiemTapHoa", "StageJoint", "P01HemGap", "P02SanCho" }),
            (StageLayout.P04P02, new[] { "StageLayout", "StageTidy", "SignSight", "K01TiemTapHoa", "StageJoint", "P04XomTro", "P02SanCho" }),
            (StageLayout.P01P05, new[] { "StageLayout", "StageTidy", "SignSight", "K01TiemTapHoa", "StageJoint", "P01HemGap", "P05PhoQuan" }),
            (StageLayout.P03, new[] { "StageLayout", "StageTidy", "SignSight", "K01TiemTapHoa", "P03DuongVao", "P03BenXe" })
        };

        /// <summary>Those and the stages that came later.</summary>
        private static (string Path, string[] Sources)[] Scenes => Baked.Concat(MoreStages.Baked).ToArray();

        // What every scene is made with. The boxes of a scene come in through its plan.
        private static readonly string[] SharedSources =
        {
            "LightingBuilder.cs", "LevelFurniture.cs", "Art/EnvKit.cs", "Art/EnvMaterials.cs", "Art/EnvLevelArt.cs", "Art/EnvLevelProps.cs", "Art/EnvLevelLamps.cs", "Art/EnvMeshes.cs",
            "Art/EnvBakeSettings.cs", "Art/Pieces/LevelPlan.cs"
        };

        [Serializable]
        private sealed class Record
        {
            public string inputs, plan;
            public string bakedAtUtc;
            public float seconds;
            public int lightmaps;
        }

        /// <summary>Opens a scene to be built: empty, or with the environment of the last build if its light can be kept.</summary>
        public static Scene Open(string path)
        {
            if (IsCurrent(path))
            {
                Scene old = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                if (Array.Exists(old.GetRootGameObjects(), root => root.name == ArtRoot))
                {
                    foreach (GameObject root in old.GetRootGameObjects())
                        if (!IsBaked(root)) UnityEngine.Object.DestroyImmediate(root);
                    return old;
                }
            }
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            LightingBuilder.Apply(scene);
            Forget(path);
            return scene;
        }

        /// <summary>Called when the collision boxes stand. If they moved since the bake, the old environment goes and must be built again.</summary>
        internal static bool Keeps(Transform boxes, string path, out GameObject art)
        {
            Scene scene = boxes.gameObject.scene;
            // Proof that a change to the code did not move a wall: compare with the plan in the record of the last bake.
            Debug.Log("Plan of " + path + ": " + Plan(boxes));
            art = Array.Find(scene.GetRootGameObjects(), root => root.name == ArtRoot);
            if (art == null) return false;
            if (Read(path).plan == Plan(boxes))
            {
                Debug.Log("Kept the baked environment of " + path);
                return true;
            }
            foreach (GameObject root in scene.GetRootGameObjects())
                if (IsBaked(root)) UnityEngine.Object.DestroyImmediate(root);
            Lightmapping.lightingDataAsset = null;
            LightingBuilder.Apply(scene);
            Forget(path);
            art = null;
            return false;
        }

        private static bool IsBaked(GameObject root) => root.name == ArtRoot || root.name == LightingBuilder.Moon || root.GetComponent<ProbeVolumePerSceneData>() != null;

        /// <summary>Marks the light of a scene as stale.</summary>
        private static void Forget(string path)
        {
            if (File.Exists(RecordPath(path))) File.WriteAllText(RecordPath(path), JsonUtility.ToJson(new Record { inputs = "stale" }, true));
        }

        /// <summary>Name, place and size of every collision box, the only thing the environment reads from the scene.</summary>
        private static string Plan(Transform boxes)
        {
            IEnumerable<string> lines = boxes.GetComponentsInChildren<BoxCollider>().Select(box => box.transform)
                .Select(box => box.parent.name + "/" + box.name + (box.position * 1000f).ToString("0") + (box.localScale * 1000f).ToString("0")).OrderBy(line => line, StringComparer.Ordinal);
            return Hash(string.Join("\n", lines));
        }

        private static Transform Boxes(Scene scene)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            GameObject world = Array.Find(roots, root => root.name == "World");
            return world != null ? world.transform : Array.Find(roots, root => root.name == "Level").transform.Find("Collision");
        }

        public static bool IsCurrent(string scenePath) => File.Exists(scenePath) && Read(scenePath)?.inputs == InputHash(scenePath);

        public static void RequireCurrent(IEnumerable<string> scenes)
        {
            foreach (string scene in scenes)
                if (Read(scene) != null && !IsCurrent(scene))
                    throw new InvalidOperationException("The baked light of " + scene + " belongs to an older version. Run ProjectBuilder.BuildAll, then ProjectBuilder.BakeLighting.");
        }

        [MenuItem("GameZombie/Bake Lighting")]
        public static void BakeAll()
        {
            // Nothing to bake, nothing to cache: a build after a change of code alone needs no second start of the Editor.
            string[] stale = Scenes.Select(scene => scene.Path).Where(scene => File.Exists(scene) && !IsCurrent(scene)).ToArray();
            if (stale.Length == 0) return;
            RequireLocalCache();
            foreach (string scene in stale) Bake(scene);
        }

        /// <summary>One scene, whether its light is stale or not.</summary>
        internal static void BakeOne(string scene)
        {
            RequireLocalCache();
            Bake(scene);
        }

        /// <summary>
        /// Unity keeps the light cache in the user's profile on drive C unless its preferences say otherwise, and it reads them
        /// only when the Editor starts. tools/bake-lighting.cmd therefore runs UseLocalCache, the bake and RestoreCache one after
        /// the other.
        /// </summary>
        public static void UseLocalCache()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(CacheBackup));
            if (!File.Exists(CacheBackup)) File.WriteAllText(CacheBackup, (EditorPrefs.GetBool(CustomPath) ? "1" : "0") + EditorPrefs.GetString(CacheFolder));
            Directory.CreateDirectory(LocalCache);
            EditorPrefs.SetBool(CustomPath, true);
            EditorPrefs.SetString(CacheFolder, LocalCache);
        }

        public static void RestoreCache()
        {
            if (!File.Exists(CacheBackup)) return;
            string old = File.ReadAllText(CacheBackup);
            EditorPrefs.SetBool(CustomPath, old[0] == '1');
            if (old.Length > 1) EditorPrefs.SetString(CacheFolder, old.Substring(1));
            else EditorPrefs.DeleteKey(CacheFolder);
            File.Delete(CacheBackup);
        }

        /// <summary>Throws unless this Editor really uses the project's own cache folder.</summary>
        public static void RequireLocalCache()
        {
            PropertyInfo property = typeof(Lightmapping).GetProperty("diskCachePath", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)
                ?? throw new InvalidOperationException("Lightmapping.diskCachePath is gone in this version of Unity; the cache folder cannot be checked.");
            string path = Path.GetFullPath((string)property.GetValue(null));
            Debug.Log("Light cache: " + path);
            if (!path.StartsWith(Path.GetFullPath("."), StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("The light cache is outside the project: " + path + ". Bake with tools/bake-lighting.cmd.");
        }

        private const string CustomPath = "GICacheEnableCustomPath", CacheFolder = "GICacheFolder", CacheBackup = ".cache/gi-preferences.txt";
        private static string LocalCache => Path.GetFullPath(".cache/gi").Replace('\\', '/');

        private static void Bake(string path)
        {
            Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            bool draft = Environment.GetEnvironmentVariable("GZ_BAKE_DRAFT") == "1";
            Lightmapping.lightingSettings = StageDark.Is(path) ? BlackoutLook.Settings(draft) : EnvBakeSettings.Settings(draft);
            EnvBakeSettings.PrepareProbes(path);
            EditorSceneManager.SaveScene(scene);
            DateTime start = DateTime.UtcNow;
            GameObject[] extras = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Transform>(true)).Where(t => t.name == BakeOnly).Select(t => t.gameObject).ToArray();
            foreach (GameObject extra in extras) extra.SetActive(true);
            bool done = Lightmapping.Bake();
            foreach (GameObject extra in extras) extra.SetActive(false);
            if (!done) throw new InvalidOperationException("Baking the light of " + path + " failed.");
            int maps = LightmapSettings.lightmaps.Length;
            if (maps == 0) throw new InvalidOperationException("The bake of " + path + " made no lightmap.");
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            var record = new Record { inputs = draft ? "draft" : InputHash(path), plan = Plan(Boxes(scene)), bakedAtUtc = start.ToString("s"), seconds = (float)(DateTime.UtcNow - start).TotalSeconds, lightmaps = maps };
            File.WriteAllText(RecordPath(path), JsonUtility.ToJson(record, true));
            AssetDatabase.ImportAsset(RecordPath(path));
            Debug.Log("Baked " + path + ": " + maps + " lightmaps in " + record.seconds.ToString("0") + " s, " + SystemInfo.graphicsDeviceName + ".");
        }

        private static string RecordPath(string scenePath) => scenePath.Replace(".unity", "_Lighting.json");
        private static Record Read(string scenePath) => File.Exists(RecordPath(scenePath)) ? JsonUtility.FromJson<Record>(File.ReadAllText(RecordPath(scenePath))) : null;

        private static string InputHash(string scenePath)
        {
            string[] own = Array.Find(Scenes, scene => scene.Path == scenePath).Sources ?? throw new ArgumentException(scenePath + " has no baked light.");
            var text = new StringBuilder();
            // Line ends differ between checkouts of the same text.
            foreach (string source in SharedSources.Concat(own.Select(name => "Art/Pieces/" + name + ".cs")))
                text.Append(File.ReadAllText(BuildPaths.Root + "/Scripts/Editor/" + source).Replace("\r\n", "\n"));
            text.Append(File.ReadAllText(EnvKit.Manifest).Replace("\r\n", "\n"));
            if (own.Contains(nameof(K01TiemTapHoa))) text.Append(File.ReadAllText(EnvKit.SetManifest("K01")).Replace("\r\n", "\n"));
            if (own.Contains(nameof(P04XomTro)) || own.Contains(nameof(P05PhoQuan)) || own.Contains(nameof(P06BaiGiuXe))) text.Append(File.ReadAllText(EnvKit.SetManifest("Street")).Replace("\r\n", "\n"));
            if (own.Contains(nameof(P07KaraokeNgoNho)) && File.Exists(KrKit.Manifest)) text.Append(File.ReadAllText(KrKit.Manifest).Replace("\r\n", "\n"));
            return Hash(text.ToString());
        }

        private static string Hash(string text)
        {
            using SHA256 sha = SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(text))).Replace("-", "").ToLowerInvariant();
        }
    }
}
