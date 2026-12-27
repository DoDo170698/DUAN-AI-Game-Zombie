using System.IO;
using UnityEditor;
using UnityEngine;

namespace GameZombie.Editor
{
    /// <summary>Import settings of the horde and the survivors, by folder and file name, so a fresh checkout imports the same way.</summary>
    internal sealed class ZombieAssetImport : AssetPostprocessor
    {
        public const string Bodies = BuildPaths.Root + "/Art/Characters/Zombies";
        public const string Survivors = BuildPaths.Root + "/Art/Characters/Survivors";
        public const string Clips = BuildPaths.Root + "/Art/Animations/Zombies";

        public override uint GetVersion() => 1;

        private bool IsBody => assetPath.StartsWith(Bodies + "/") || assetPath.StartsWith(Survivors + "/");

        private void OnPreprocessModel()
        {
            bool body = IsBody, clip = assetPath.StartsWith(Clips + "/");
            if (!body && !clip) return;
            var importer = (ModelImporter)assetImporter;
            // The build gets ZA_*.asset instead of the zombies; the survivors keep their skeleton.
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
            importer.optimizeGameObjects = false;
            importer.isReadable = body;
            importer.importAnimation = clip;
            importer.animationCompression = ModelImporterAnimationCompression.Off;
            importer.resampleCurves = true;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.importCameras = importer.importLights = importer.importBlendShapes = false;
            importer.meshCompression = ModelImporterMeshCompression.Off;
            importer.importTangents = body ? ModelImporterTangents.CalculateMikk : ModelImporterTangents.None;
            importer.maxBonesPerVertex = 4;
            importer.skinWeights = ModelImporterSkinWeights.Standard;
        }

        private void OnPreprocessTexture()
        {
            if (!IsBody) return;
            string name = Path.GetFileNameWithoutExtension(assetPath);
            var importer = (TextureImporter)assetImporter;
            bool normal = name.EndsWith("_N"), color = name.EndsWith("_BC") || name.Length > 5 && name.Substring(name.Length - 5, 4) == "_BC_";
            // ZombieArtBuilder stacks the outfits of the ordinary bodies; the game gets the stack instead of these.
            bool stacked = color && (name.StartsWith("T_Male_Adult_") || name.StartsWith("T_Female_Adult_"));
            // The shell of the mannequin opens in the order of this alpha channel.
            bool cracks = name == "T_Special_Mannequin_ID";
            // Which bulbs of the showman and his cart blink together, and which copper of the cable thief is live.
            bool groups = name == "T_Special_Showman_ID" || name == "T_Special_Showman_Cart_ID" || name == "T_Special_Cable_ID";
            importer.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            // A .meta with nothing but a GUID reads as a cube map.
            importer.textureShape = TextureImporterShape.Texture2D;
            importer.sRGBTexture = color || name.EndsWith("_E");
            importer.alphaSource = color || cracks || groups || name.EndsWith("_MOS") ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
            importer.mipmapEnabled = true;
            importer.streamingMipmaps = true;
            importer.mipMapsPreserveCoverage = color;
            importer.alphaTestReferenceValue = 0.4f;
            importer.anisoLevel = 4;
            // The ID map holds soft masks only.
            importer.maxTextureSize = !cracks && name.EndsWith("_ID") || name.EndsWith("_E") || name.EndsWith("_MOS") ? 1024 : 2048;
            importer.isReadable = stacked;
            TextureImporterPlatformSettings windows = importer.GetPlatformTextureSettings("Standalone");
            windows.overridden = true;
            windows.maxTextureSize = importer.maxTextureSize;
            windows.format = normal ? TextureImporterFormat.BC5 : TextureImporterFormat.BC7;
            importer.SetPlatformTextureSettings(windows);
        }
    }
}
