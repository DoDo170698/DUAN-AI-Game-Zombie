using System.IO;
using UnityEditor;
using UnityEngine;

namespace GameZombie.Editor
{
    /// <summary>Import settings of guns, first-person arms and effect textures, by folder and file name.</summary>
    internal sealed class WeaponAssetImport : AssetPostprocessor
    {
        public const string Weapons = BuildPaths.Root + "/Art/Weapons";
        public const string Vfx = BuildPaths.Root + "/Art/Vfx";

        public override uint GetVersion() => 2;

        private void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(Weapons + "/")) return;
            var importer = (ModelImporter)assetImporter;
            bool arms = Path.GetFileName(assetPath).StartsWith("MS_Arms");
            importer.animationType = arms ? ModelImporterAnimationType.Generic : ModelImporterAnimationType.None;
            importer.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
            importer.optimizeGameObjects = false;
            importer.importAnimation = importer.importCameras = importer.importLights = importer.importBlendShapes = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.importTangents = ModelImporterTangents.CalculateMikk;
            importer.meshCompression = ModelImporterMeshCompression.Off;
            importer.preserveHierarchy = true;
            // The builder reads the skin of the fingers.
            importer.isReadable = arms;
        }

        private void OnPreprocessTexture()
        {
            bool weapon = assetPath.StartsWith(Weapons + "/");
            if (!weapon && !assetPath.StartsWith(Vfx + "/")) return;
            string name = Path.GetFileNameWithoutExtension(assetPath);
            var importer = (TextureImporter)assetImporter;
            bool normal = name.EndsWith("_N"), color = name.EndsWith("_BC");
            importer.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            importer.sRGBTexture = color;
            importer.alphaSource = normal ? TextureImporterAlphaSource.None : TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = !weapon && color;
            importer.wrapMode = weapon ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            importer.mipmapEnabled = true;
            importer.streamingMipmaps = weapon;
            importer.anisoLevel = 4;
            importer.maxTextureSize = 4096;
            importer.isReadable = false;
            TextureImporterPlatformSettings windows = importer.GetPlatformTextureSettings("Standalone");
            windows.overridden = true;
            windows.maxTextureSize = 4096;
            windows.format = normal ? TextureImporterFormat.BC5 : TextureImporterFormat.BC7;
            importer.SetPlatformTextureSettings(windows);
        }
    }
}
