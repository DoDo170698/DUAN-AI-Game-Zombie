using System;
using System.Collections.Generic;
using UnityEditor.Build;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.Rendering;

namespace GameZombie.Editor
{
    /// <summary>
    /// Baked light, probes, decals and four quality tiers together give the Lit shader 3840 pixel programs, hours of
    /// compiling. This drops the ones no scene of this game can ask for; URP has already dropped what no tier uses.
    /// A light cookie, a scene without fog or a lightmapped piece with levels of detail needs a change here first.
    /// </summary>
    internal sealed class EnvShaderVariants : IPreprocessShaders
    {
        private static readonly ShaderKeyword Cookies = new ShaderKeyword("_LIGHT_COOKIES"), Fog = new ShaderKeyword("FOG_EXP2"), Lightmap = new ShaderKeyword("LIGHTMAP_ON"),
            CrossFade = new ShaderKeyword("LOD_FADE_CROSSFADE"), Instancing = new ShaderKeyword("INSTANCING_ON"),
            Occlusion = new ShaderKeyword("_SCREEN_SPACE_OCCLUSION"), Cascades = new ShaderKeyword("_MAIN_LIGHT_SHADOWS_CASCADE"), LampShadows = new ShaderKeyword("_ADDITIONAL_LIGHT_SHADOWS");

        // After URP.
        public int callbackOrder => 100;

        public void OnProcessShader(Shader shader, ShaderSnippetData snippet, IList<ShaderCompilerData> data)
        {
            // URP lists the grass shaders of the Terrain among its resources, each as expensive as Lit. No scene has a Terrain.
            if (shader.name.StartsWith("Hidden/TerrainEngine/", StringComparison.Ordinal))
            {
                data.Clear();
                return;
            }
            bool lit = shader.name == "Universal Render Pipeline/Lit" || shader.name == "GameZombie/HandheldLit" || shader.name == "GameZombie/BodyLit" || shader.name == "GameZombie/ZombieLit" || shader.name == "GameZombie/Surface";
            if (snippet.passName != "ForwardLit" || !lit && shader.name != "Universal Render Pipeline/Particles/Simple Lit" && shader.name != "GameZombie/Puddle") return;
            int before = data.Count;
            for (int i = data.Count - 1; i >= 0; i--)
            {
                ShaderKeywordSet keys = data[i].shaderKeywordSet;
                // LightingBuilder.Apply switches fog on in every scene. Lightmapped walls are drawn by the GPU Resident Drawer.
                // Only Low has no ambient occlusion, and Low has one shadow cascade and no lamp shadows.
                bool noTier = lit && snippet.shaderType == ShaderType.Fragment && !keys.IsEnabled(Occlusion) && (keys.IsEnabled(Cascades) || keys.IsEnabled(LampShadows));
                if (noTier || keys.IsEnabled(Cookies) || !keys.IsEnabled(Fog) || lit && keys.IsEnabled(Lightmap) && (keys.IsEnabled(CrossFade) || keys.IsEnabled(Instancing))) data.RemoveAt(i);
            }
            if (before > 0) Debug.Log(shader.name + " " + snippet.shaderType + ": " + data.Count + " of " + before + " variants kept.");
        }
    }
}
