using System;
using System.Linq;
using GameZombie.Host;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.Rendering;

namespace GameZombie.Editor
{
    /// <summary>Layers, collision matrix, NavMesh areas and agent, player settings.</summary>
    public static class ProjectSetup
    {
        public const int Gate1Area = 3, Gate2Area = 4;

        public static void Apply()
        {
            SetLayers();
            SetCollisions();
            SetNavigation();
            // Both name folders on the player's disk, the second the window too. In the game the title comes from UiText.
            PlayerSettings.companyName = "DeadWayOut";
            PlayerSettings.productName = "Dead Way Out";
            PlayerSettings.bundleVersion = "0.6.0";
            PlayerSettings.runInBackground = true;
            PlayerSettings.enableFrameTimingStats = true;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
            // One API: every lit shader is compiled once instead of twice, and the frame budget was measured on DX12 (07, risk table).
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { GraphicsDeviceType.Direct3D12 });
            SetIcon();
            ApplyMac();
        }

        /// <summary>What only the macOS build reads. The other texts a Mac shows are written by tools/pack-mac.py.</summary>
        public static void ApplyMac()
        {
            // A Mac remembers the player's permissions by this name. Once a version is out it has to stay the same.
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Standalone, "io.github.dodo170698.gamezombie");
            // Every pixel of a Retina screen is four times the work, too much for the graphics in most Macs. macOS scales the picture up instead.
            PlayerSettings.macRetinaSupport = false;
            // Without a reason in it macOS ends the game at the first use of the microphone.
            PlayerSettings.macOS.microphoneUsageDescription = "Zombies hear you when you speak. Teammates hear you only if you switch that on in Settings.";
        }

        /// <summary>One drawing per size: the small ones are redrawn, not scaled, so that they stay readable in the taskbar.</summary>
        private static void SetIcon()
        {
            const string folder = BuildPaths.UI + "/Icon";
            if (!AssetDatabase.IsValidFolder(folder)) return;
            int[] sizes = PlayerSettings.GetIconSizes(NamedBuildTarget.Standalone, IconKind.Application);
            PlayerSettings.SetIcons(NamedBuildTarget.Standalone, sizes.Select(size => Icon(folder + "/T_AppIcon_" + size + ".png")).ToArray(), IconKind.Application);
        }

        private static Texture2D Icon(string path)
        {
            if (AssetImporter.GetAtPath(path) is not TextureImporter importer) return null;
            if (importer.mipmapEnabled || importer.textureCompression != TextureImporterCompression.Uncompressed)
            {
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        public static void SetSceneList(params string[] scenes) =>
            EditorBuildSettings.scenes = scenes.Select(path => new EditorBuildSettingsScene(path, true)).ToArray();

        private static void SetLayers()
        {
            SerializedObject tags = Open("ProjectSettings/TagManager.asset");
            SerializedProperty layers = tags.FindProperty("layers");
            layers.GetArrayElementAtIndex(GameLayers.World).stringValue = "World";
            layers.GetArrayElementAtIndex(GameLayers.Survivor).stringValue = "Survivor";
            layers.GetArrayElementAtIndex(GameLayers.Interactable).stringValue = "Interactable";
            layers.GetArrayElementAtIndex(GameLayers.ViewModel).stringValue = "ViewModel";
            layers.GetArrayElementAtIndex(GameLayers.GateBlocker).stringValue = "GateBlocker";
            tags.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetCollisions()
        {
            for (int a = GameLayers.World; a <= GameLayers.GateBlocker; a++)
            for (int b = 0; b <= a; b++)
            {
                bool collides = a == GameLayers.Survivor && b == GameLayers.World || a == GameLayers.GateBlocker && b == GameLayers.Survivor;
                Physics.IgnoreLayerCollision(a, b, !collides);
            }
            EditorUtility.SetDirty(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/DynamicsManager.asset")[0]);
        }

        private static void SetNavigation()
        {
            SerializedObject navigation = Open("ProjectSettings/NavMeshAreas.asset");
            SerializedProperty areas = navigation.FindProperty("areas");
            areas.GetArrayElementAtIndex(Gate1Area).FindPropertyRelative("name").stringValue = "Gate1";
            areas.GetArrayElementAtIndex(Gate2Area).FindPropertyRelative("name").stringValue = "Gate2";
            SerializedProperty agent = navigation.FindProperty("m_Settings").GetArrayElementAtIndex(0);
            agent.FindPropertyRelative("agentRadius").floatValue = 0.35f;
            agent.FindPropertyRelative("agentHeight").floatValue = 1.8f;
            agent.FindPropertyRelative("agentClimb").floatValue = 0.3f;
            navigation.ApplyModifiedPropertiesWithoutUndo();
        }

        private static SerializedObject Open(string path)
        {
            UnityEngine.Object asset = AssetDatabase.LoadAllAssetsAtPath(path).FirstOrDefault();
            return asset != null ? new SerializedObject(asset) : throw new InvalidOperationException("Cannot open " + path);
        }
    }
}
