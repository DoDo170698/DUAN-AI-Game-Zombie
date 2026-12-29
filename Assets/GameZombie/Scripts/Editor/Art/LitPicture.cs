using UnityEditor;
using UnityEngine;

namespace GameZombie.Editor
{
    /// <summary>A picture that shines by itself: a room behind a pane. With the keywords of the shop signs, so it needs no shader variant of its own.</summary>
    internal static class LitPicture
    {
        internal static Material Material(string name, float shine)
        {
            Material glow = EnvKit.Material("StreetGlow"), lit = EnvKit.LoadOrCreate("M_Env_" + name, glow.shader.name);
            lit.CopyPropertiesFromMaterial(glow);
            var picture = BuildPaths.Load<Texture2D>(EnvKit.Surfaces + "T_Env_" + name + "_BC.png");
            lit.SetTexture("_BaseMap", picture);
            lit.SetTexture("_EmissionMap", picture);
            lit.SetColor("_BaseColor", Color.white * 0.25f);
            lit.SetColor("_EmissionColor", Color.white * shine);
            // Without one of the two flags of a lamp the shader switches the glow off again when the file is read. This one leaves the bake alone.
            lit.EnableKeyword("_EMISSION");
            lit.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            lit.enableInstancing = true;
            // Neutral ones: the relief of the shop signs has no business here.
            var mask = BuildPaths.Load<Texture2D>(EnvKit.Surfaces + "T_Env_DressPaper_MOS.png");
            lit.SetTexture("_BumpMap", BuildPaths.Load<Texture2D>(EnvKit.Surfaces + "T_Env_DressPaper_N.png"));
            lit.SetTexture("_MetallicGlossMap", mask);
            lit.SetTexture("_OcclusionMap", mask);
            EditorUtility.SetDirty(lit);
            return lit;
        }
    }
}
