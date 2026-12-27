using System.IO;
using System.Linq;
using GameZombie.Client;
using GameZombie.Host;
using GameZombie.Sim;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace GameZombie.Editor
{
    /// <summary>The shell prefab that carries menus, settings and interface sound across scenes, and the scene that opens the menu.</summary>
    public static class MenuSceneBuilder
    {
        public const string Scene = BuildPaths.Scenes + "/MainMenu.unity";
        public const string Shell = BuildPaths.Prefabs + "/PF_GameShell.prefab";
        private const string InputActions = "Assets/InputSystem_Actions.inputactions";
        private const string Theme = BuildPaths.UI + "/GameZombieTheme.tss";
        /// <summary>In the names of files, by Speaker.</summary>
        private static readonly string[] Faces = { "Tam", "Hanh", "Khoa", "Bay", "Linh", "Vinh", "Ward", "Radio", "Showman" };
        /// <summary>Rendered from the baked level by KeyArt.</summary>
        public const string MenuBackdrop = BuildPaths.UI + "/Backdrops/T_Backdrop_Menu.png", LoadingBackdrop = BuildPaths.UI + "/Backdrops/T_Backdrop_Loading.png";

        /// <summary>The picture of a place, T_Loading_[piece]_[name].png of KeyArt. Null while there is none.</summary>
        internal static string PlacePicture(RoutePiece piece) =>
            Directory.Exists(KeyArt.Folder) ? Directory.GetFiles(KeyArt.Folder, "T_Loading_" + piece + "_*.png").FirstOrDefault()?.Replace('\\', '/') : null;

        /// <summary>Before the level, whose session refers to it.</summary>
        public static void BuildShell()
        {
            if (!File.Exists(Theme)) throw new FileNotFoundException("The interface theme is missing.", Theme);
            CreditsBuilder.Build();
            var root = new GameObject("PF_GameShell");
            var document = root.AddComponent<UIDocument>();
            document.panelSettings = SceneKit.HudPanel();
            document.sortingOrder = 10f;
            var shell = root.AddComponent<GameShell>();
            BuildPaths.Assign(shell, "_document", document);
            BuildPaths.Assign(shell, "_actions", BuildPaths.Load<InputActionAsset>(InputActions));
            BuildPaths.Assign(shell, "_matchConfig", BuildPaths.Load<MatchConfigAsset>(ConfigBuilder.MatchAsset));
            BuildPaths.Assign(shell, "_audio", BuildPaths.Load<AudioLibrary>(AudioBuilder.Library));
            BuildPaths.Assign(shell, "_voiceBank", BuildPaths.Load<VoiceBank>(VoiceBankBuilder.Bank));
            BuildPaths.Assign(shell, "_barks", BuildPaths.Load<BarkConfigAsset>(ConfigBuilder.BarkAsset));
            BuildPaths.Assign(shell, "_portraits", System.Array.ConvertAll(Faces, name => AssetDatabase.LoadAssetAtPath<Texture2D>(BuildPaths.UI + "/Portraits/T_Portrait_" + name + "_96.png")));
            BuildPaths.Assign(shell, "_credits", BuildPaths.Load<TextAsset>(CreditsBuilder.Output));
            // The pictures need baked light, so the very first build of the project goes without them.
            if (File.Exists(MenuBackdrop)) BuildPaths.Assign(shell, "_menuBackdrop", BuildPaths.Load<Texture2D>(MenuBackdrop));
            if (File.Exists(LoadingBackdrop)) BuildPaths.Assign(shell, "_loadingBackdrop", BuildPaths.Load<Texture2D>(LoadingBackdrop));
            string[] places = System.Array.ConvertAll((RoutePiece[])System.Enum.GetValues(typeof(RoutePiece)), PlacePicture);
            BuildPaths.Assign(shell, "_placePictures", System.Array.ConvertAll(places, path => path == null ? null : AssetDatabase.LoadAssetAtPath<Texture2D>(path)));
            BuildPaths.EnsureFolder(BuildPaths.Prefabs);
            PrefabUtility.SaveAsPrefabAsset(root, Shell);
            Object.DestroyImmediate(root);
        }

        public static void Build()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camera = new GameObject("Main Camera") { tag = "MainCamera" }.AddComponent<Camera>();
            camera.gameObject.AddComponent<AudioListener>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color32(0x0E, 0x14, 0x18, 0xFF);
            camera.cullingMask = 0;
            var session = new GameObject("Session").AddComponent<MainMenuSession>();
            BuildPaths.Assign(session, "_shellPrefab", BuildPaths.Load<GameObject>(Shell).GetComponent<GameShell>());
            SceneKit.Save(scene, Scene);
        }
    }
}
