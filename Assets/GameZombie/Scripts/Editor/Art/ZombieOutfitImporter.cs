using System;
using System.IO;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace GameZombie.Editor
{
    /// <summary>
    /// All outfits of a body in one texture array, so that a horde in different clothes is still one batch. The file holds only
    /// the names of the pictures, one a line and next to it; the pixels stay in Library, made again when a picture changes.
    /// </summary>
    [ScriptedImporter(1, Extension)]
    internal sealed class ZombieOutfitImporter : ScriptedImporter
    {
        public const string Extension = "outfits";

        public override void OnImportAsset(AssetImportContext ctx)
        {
            string[] names = File.ReadAllText(ctx.assetPath).Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            string folder = Path.GetDirectoryName(ctx.assetPath).Replace('\\', '/') + "/";
            Texture2DArray all = null;
            for (int layer = 0; layer < names.Length; layer++)
            {
                ctx.DependsOnArtifact(folder + names[layer]);
                var one = AssetDatabase.LoadAssetAtPath<Texture2D>(folder + names[layer]);
                if (one == null || !one.isReadable)
                {
                    ctx.LogImportError(names[layer] + (one == null ? " is missing." : " is not readable: import it again."));
                    return;
                }
                if (all == null) all = new Texture2DArray(one.width, one.height, names.Length, one.format, one.mipmapCount, false) { anisoLevel = one.anisoLevel, filterMode = one.filterMode, wrapMode = one.wrapMode };
                if (one.width != all.width || one.height != all.height || one.format != all.format || one.mipmapCount != all.mipmapCount)
                {
                    ctx.LogImportError($"{names[layer]} is {one.width} x {one.height} {one.format}, not like the first outfit.");
                    return;
                }
                for (int mip = 0; mip < one.mipmapCount; mip++) all.SetPixelData(one.GetPixelData<byte>(mip), mip, layer);
            }
            if (all == null) return;
            all.Apply(false, false);
            all.name = Path.GetFileNameWithoutExtension(ctx.assetPath);
            // The game needs it on the graphics card only.
            var serialized = new SerializedObject(all);
            serialized.FindProperty("m_IsReadable").boolValue = false;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            ctx.AddObjectToAsset("outfits", all);
            ctx.SetMainObject(all);
        }
    }
}
