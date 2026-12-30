using System;
using System.IO;
using System.Reflection;
using GameZombie.Client;
using GameZombie.Host;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace GameZombie.Editor
{
    /// <summary>Pieces shared by every scene builder.</summary>
    internal static class SceneKit
    {
        private const int NotWalkable = 1;

        public static Transform Group(string name) => new GameObject(name).transform;

        /// <summary>A solid world box. An obstacle's top is not walkable, so nobody is sent up there.</summary>
        public static GameObject Box(Transform parent, string name, Vector3 center, Vector3 size, string material, bool obstacle = false)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.layer = GameLayers.World;
            box.isStatic = true;
            box.transform.SetParent(parent, false);
            box.transform.position = center;
            box.transform.localScale = size;
            box.GetComponent<MeshRenderer>().sharedMaterial = ArtBuilder.Material(material);
            if (!obstacle) return box;
            var modifier = box.AddComponent<NavMeshModifier>();
            modifier.overrideArea = true;
            modifier.area = NotWalkable;
            return box;
        }

        public static Camera MainCamera()
        {
            var camera = new GameObject("Main Camera") { tag = "MainCamera" }.AddComponent<Camera>();
            camera.gameObject.AddComponent<AudioListener>();
            camera.fieldOfView = 60f;
            camera.nearClipPlane = 0.03f;
            camera.farClipPlane = 200f;
            camera.gameObject.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = true;
            return camera;
        }

        /// <summary>The runner, its level and six survivor bodies.</summary>
        public static MatchRunner Match(LevelDefinition level)
        {
            var runner = new GameObject("Match").AddComponent<MatchRunner>();
            var prefab = BuildPaths.Load<GameObject>(PrefabBuilder.Survivor);
            var motors = new UnityEngine.Object[level.SurvivorSpawns.Length];
            for (int id = 0; id < motors.Length; id++)
            {
                var body = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                body.name = "Survivor " + id;
                body.transform.position = level.SurvivorSpawns[id].Position;
                motors[id] = body.GetComponent<CharacterMotor>();
                var view = body.GetComponent<SurvivorView>();
                BuildPaths.Assign(view, "_runner", runner);
                BuildPaths.AssignInt(view, "_survivorId", id);
            }
            BuildPaths.Assign(runner, "_configAsset", BuildPaths.Load<MatchConfigAsset>(ConfigBuilder.MatchAsset));
            BuildPaths.Assign(runner, "_level", level);
            BuildPaths.Assign(runner, "_motors", motors);
            return runner;
        }

        public static ZombieRenderer Zombies(MatchRunner runner, Camera camera)
        {
            var renderer = new GameObject("Zombies").AddComponent<ZombieRenderer>();
            BuildPaths.Assign(renderer, "_runner", runner);
            BuildPaths.Assign(renderer, "_camera", camera);
            BuildPaths.Assign(renderer, "_paletteShader", BuildPaths.Load<ComputeShader>(ZombieArtBuilder.Shaders + "/CS_ZombiePalette.compute"));
            BuildPaths.Assign(renderer, "_assets", Array.ConvertAll(ZombieAnimBaker.BodyNames, body => (UnityEngine.Object)BuildPaths.Load<ZombieAnimationAsset>(ZombieAnimBaker.AssetPath(body))));
            BuildPaths.Assign(renderer, "_materials", Array.ConvertAll(ZombieAnimBaker.BodyNames, body => (UnityEngine.Object)BuildPaths.Load<Material>(ZombieArtBuilder.MaterialPath(body))));
            BuildPaths.Assign(renderer, "_feelAsset", BuildPaths.Load<GameFeelConfigAsset>(ConfigBuilder.FeelAsset));
            return renderer;
        }

        public static CombatVfx Vfx(MatchRunner runner)
        {
            var vfx = new GameObject("Combat Vfx").AddComponent<CombatVfx>();
            BuildPaths.Assign(vfx, "_runner", runner);
            BuildPaths.Assign(vfx, "_feelAsset", BuildPaths.Load<GameFeelConfigAsset>(ConfigBuilder.FeelAsset));
            BuildPaths.Assign(vfx, "_zombies", UnityEngine.Object.FindAnyObjectByType<ZombieRenderer>());
            BuildPaths.Assign(vfx, "_loot", BuildPaths.Load<LootArtAsset>(LootArtBuilder.Asset));
            VfxArtBuilder.Assign(vfx);
            return vfx;
        }

        public static CombatHud Hud(MatchRunner runner, Camera camera)
        {
            var document = new GameObject("HUD").AddComponent<UIDocument>();
            document.panelSettings = HudPanel();
            var hud = document.gameObject.AddComponent<CombatHud>();
            BuildPaths.Assign(hud, "_runner", runner);
            BuildPaths.Assign(hud, "_camera", camera);
            BuildPaths.Assign(hud, "_feelAsset", BuildPaths.Load<GameFeelConfigAsset>(ConfigBuilder.FeelAsset));
            BuildPaths.Assign(hud, "_hudAsset", BuildPaths.Load<HudConfigAsset>(ConfigBuilder.HudAsset));
            return hud;
        }

        public static PanelSettings HudPanel()
        {
            const string path = BuildPaths.UI + "/PS_Hud.asset", theme = BuildPaths.UI + "/GameZombieTheme.tss";
            BuildPaths.EnsureFolder(BuildPaths.UI);
            if (!File.Exists(theme))
            {
                File.WriteAllText(theme, "@import url(\"unity-theme://default\");\n");
                AssetDatabase.ImportAsset(theme);
            }
            var panel = AssetDatabase.LoadAssetAtPath<PanelSettings>(path);
            if (panel == null)
            {
                panel = ScriptableObject.CreateInstance<PanelSettings>();
                AssetDatabase.CreateAsset(panel, path);
            }
            panel.themeStyleSheet = BuildPaths.Load<ThemeStyleSheet>(theme);
            panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panel.referenceResolution = new Vector2Int(1920, 1080);
            panel.match = 1f;
            EditorUtility.SetDirty(panel);
            return panel;
        }

        public static void BakeNavMesh(string scenePath)
        {
            var surface = new GameObject("NavMesh").AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.All;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.layerMask = GameLayers.WorldMask;
            Physics.SyncTransforms();
            surface.BuildNavMesh();
            if (surface.navMeshData == null) throw new InvalidOperationException("NavMesh bake produced nothing for " + scenePath);
            string path = scenePath.Replace(".unity", "_NavMesh.asset");
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(surface.navMeshData, path);
            EditorUtility.SetDirty(surface);
        }

        public static void RequireOnNavMesh(string what, Vector3 point)
        {
            if (!NavMesh.SamplePosition(point, out NavMeshHit hit, 0.5f, NavMesh.AllAreas))
                throw new InvalidOperationException(what + " at " + point + " is not on the NavMesh.");
        }

        /// <summary>
        /// Opens a scene that is rendered at once. The resident drawer of the pipeline lets go of the scene before only in the next frame of
        /// the editor, and until then the walls of that one would stand in the picture. So it starts afresh; Unity keeps the way there internal.
        /// </summary>
        public static void OpenForPicture(string path)
        {
            Type.GetType("UnityEngine.Rendering.GPUResidentDrawer, Unity.RenderPipelines.GPUDriven.Runtime")?
                .GetMethod("Reinitialize", BindingFlags.Static | BindingFlags.NonPublic, null, Type.EmptyTypes, null)?.Invoke(null, null);
            EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
        }

        public static void Save(Scene scene, string path)
        {
            if (!EditorSceneManager.SaveScene(scene, path)) throw new InvalidOperationException("Cannot save " + path);
        }
    }
}
