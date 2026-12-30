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

        /// <summary>
        /// The widest side of a picture, by what the screen shows of it. Three long guns with much surface keep theirs in colour; nobody sees
        /// where shape and gloss are only half as fine; and what lies in the hand for a second or on the ground is small.
        /// Whoever changes this imports those pictures again: a new version of this class would do it with every picture of the project.
        /// </summary>
        internal static int Largest(string name)
        {
            bool Is(params string[] things) => System.Array.Exists(things, thing => name.StartsWith("T_" + thing + "_", System.StringComparison.Ordinal));
            bool gloss = name.EndsWith("_MOS"), shape = name.EndsWith("_N");
            if (Is("Weapon_Rifle", "Weapon_Shotgun", "Weapon_Sniper")) return gloss || shape ? 2048 : 4096;
            if (Is("Weapon_Lmg", "Weapon_Sawed", "Weapon_Pistol", "Weapon_Smg", "Weapon_Carbine")) return 2048;
            return gloss || name.StartsWith("T_Gear_", System.StringComparison.Ordinal) || name.StartsWith("T_Loot_", System.StringComparison.Ordinal) ? 1024 : 2048;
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
            importer.maxTextureSize = weapon ? Largest(name) : 4096;
            importer.isReadable = false;
            TextureImporterPlatformSettings windows = importer.GetPlatformTextureSettings("Standalone");
            windows.overridden = true;
            windows.maxTextureSize = importer.maxTextureSize;
            windows.format = normal ? TextureImporterFormat.BC5 : TextureImporterFormat.BC7;
            importer.SetPlatformTextureSettings(windows);
        }
    }
}
