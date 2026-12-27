using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace GameZombie.Editor
{
    /// <summary>
    /// The night above every scene: moon, cloudy sky and haze. Lamps belong to the level art (EnvLevelLamps), the bake to
    /// EnvBake. The scene must be the active one: ambient and fog belong to it.
    /// </summary>
    public static class LightingBuilder
    {
        public const string Moon = "Moon";
        private static readonly Color Haze = new Color(0.115f, 0.15f, 0.205f);

        public static void Apply(Scene scene)
        {
            SceneManager.SetActiveScene(scene);
            // From behind the player's usual heading (north), so faces of zombies ahead catch light.
            var moon = new GameObject(Moon).AddComponent<Light>();
            moon.type = LightType.Directional;
            moon.color = new Color(0.62f, 0.75f, 1f);
            moon.intensity = 0.48f;
            moon.shadows = LightShadows.Soft;
            // Direct moonlight stays real time for the shadows of whoever moves; its bounce is baked.
            moon.lightmapBakeType = LightmapBakeType.Mixed;
            moon.transform.rotation = Quaternion.Euler(52f, -35f, 0f);
            moon.gameObject.AddComponent<UniversalAdditionalLightData>();
            RenderSettings.sun = moon;
            RenderSettings.skybox = EnvKit.Material(EnvMaterials.NightSky);
            RenderSettings.ambientMode = AmbientMode.Skybox;
            RenderSettings.ambientIntensity = 1.5f;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
            RenderSettings.reflectionIntensity = 1f;
            RenderSettings.fog = true;
            // Visibility at 25 m, the sight range of zombies, stays above 85 %.
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = Haze;
            RenderSettings.fogDensity = 0.0125f;
        }
    }
}
