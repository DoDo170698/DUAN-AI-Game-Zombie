using System;
using UnityEditor;
using UnityEngine;

namespace GameZombie.Editor
{
    /// <summary>Import settings of the environment kit, from the file name (07-rendering-plan.md section 5.3).</summary>
    public sealed class EnvAssetImport : AssetPostprocessor
    {
        private const string Mesh = EnvKit.Folder + "/", TexturePrefix = "T_Env_";

        public override uint GetVersion() => 1;

        private void OnPreprocessTexture()
        {
            string file = System.IO.Path.GetFileNameWithoutExtension(assetPath);
            if (!file.StartsWith(TexturePrefix, StringComparison.Ordinal)) return;
            var importer = (TextureImporter)assetImporter;
            bool normal = file.EndsWith("_N", StringComparison.Ordinal), mask = file.EndsWith("_MOS", StringComparison.Ordinal);
            bool sky = file.Contains("NightSky"), decal = file.Contains("_Decal");
            importer.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            // A .meta with nothing but a GUID reads as a cube map.
            importer.textureShape = TextureImporterShape.Texture2D;
            importer.sRGBTexture = !normal && !mask;
            importer.mipmapEnabled = !sky;
            importer.isReadable = false;
            importer.streamingMipmaps = !sky;
            importer.maxTextureSize = sky ? 4096 : 2048;
            importer.wrapMode = decal ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            importer.anisoLevel = file.Contains("Asphalt") || file.Contains("Concrete") || file.Contains("Floor") || file.Contains("Sidewalk") || file.Contains("DressGround") ? 8 : 4;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            // Keeps the grid of the air conditioner and the crate from vanishing in the distance.
            bool cutout = file == "T_Env_CrateOpen_BC" || file == "T_Env_Litter_BC" || file == "T_Env_AirconA_BC" || file == "T_Env_DressPaper_BC";
            importer.mipMapsPreserveCoverage = cutout;
            importer.alphaTestReferenceValue = 0.5f;
            TextureImporterPlatformSettings pc = importer.GetPlatformTextureSettings("Standalone");
            pc.overridden = true;
            pc.maxTextureSize = sky ? 4096 : 2048;
            pc.format = normal ? TextureImporterFormat.BC5 : TextureImporterFormat.BC7;
            pc.compressionQuality = 50;
            importer.SetPlatformTextureSettings(pc);
        }

        private const string MeatStall = Mesh + "Props/MS_Env_Stall_Meat.fbx";

        /// <summary>For a project that imported the stall before it got round meat. Shape and lightmap places stay the same.</summary>
        internal static void RoundMeat()
        {
            if (AssetImporter.GetAtPath(MeatStall) is ModelImporter importer && importer.importNormals != ModelImporterNormals.Calculate) AssetDatabase.ImportAsset(MeatStall, ImportAssetOptions.ForceUpdate);
        }

        private void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(Mesh, StringComparison.Ordinal)) return;
            var importer = (ModelImporter)assetImporter;
            importer.useFileScale = true;
            importer.globalScale = 1f;
            importer.importAnimation = false;
            importer.animationType = ModelImporterAnimationType.None;
            importer.importCameras = importer.importLights = importer.importBlendShapes = importer.importVisibility = false;
            importer.isReadable = false;
            importer.addCollider = false;
            importer.generateSecondaryUV = false;
            importer.importNormals = ModelImporterNormals.Import;
            if (assetPath == MeatStall)
            {
                // Its joints of meat have few faces and hard edges, and looked like cut stone. Boxes keep theirs of 90 degrees.
                importer.importNormals = ModelImporterNormals.Calculate;
                importer.normalSmoothingSource = ModelImporterNormalSmoothingSource.FromAngle;
                importer.normalSmoothingAngle = 72f;
            }
            importer.importTangents = ModelImporterTangents.CalculateMikk;
            importer.meshCompression = ModelImporterMeshCompression.Off;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            importer.materialLocation = ModelImporterMaterialLocation.InPrefab;
        }
    }
}
