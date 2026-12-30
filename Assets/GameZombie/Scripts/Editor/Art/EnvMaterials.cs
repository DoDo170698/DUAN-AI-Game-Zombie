using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace GameZombie.Editor
{
    /// <summary>Materials of the level art that are not part of the exported kit.</summary>
    internal static class EnvMaterials
    {
        public const string Interact = "Interact", ZoneRing = "ZoneRing", ConeSodium = "ConeSodium", ConeCold = "ConeCold", GlowCold = "GlowCold", NightSky = "NightSky",
            Puddle = "Puddle", PuddleFloor = "PuddleFloor", Wire = "WireBlack", Litter = "Litter", Paint = "PaintWorn", WindowWarm = "WindowWarm", WindowCold = "WindowCold", Tyre = "TyreMark", Blood = "DecalBlood", LampShut = "LampShut", LampOpen = "LampOpen";
        /// <summary>Reserved for things the player can use (06-art-direction.md section 1.2).</summary>
        private static readonly Color InteractColor = new Color32(0x7C, 0xFF, 0x9B, 0xFF);

        public static void BuildExtra()
        {
            Material interact = EnvKit.LoadOrCreate("M_Env_" + Interact, "Universal Render Pipeline/Lit");
            interact.SetColor("_BaseColor", new Color(0.05f, 0.1f, 0.06f));
            EnvKit.Glow(interact, InteractColor, 2.2f);
            interact.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;

            Material cold = EnvKit.LoadOrCreate("M_Env_" + GlowCold, "Universal Render Pipeline/Lit");
            cold.SetColor("_BaseColor", new Color(0.06f, 0.06f, 0.06f));
            EnvKit.Glow(cold, new Color32(0xCF, 0xE8, 0xDC, 0xFF), 7f);

            // Dry concrete turns white under the moon; after rain it is darker.
            EnvKit.Material("ConcreteFloor").SetColor("_BaseColor", new Color(0.82f, 0.81f, 0.79f));
            foreach (string cutout in new[] { Litter, Paint }) EnvKit.Cutout(cutout, cutout);
            EnvKit.Water(Puddle, Puddle);
            EnvKit.Material(Puddle).SetColor("_BaseColor", new Color(0.52f, 0.52f, 0.53f));
            EnvKit.Water(PuddleFloor, Puddle);
            EnvKit.Water(Tyre, Tyre);
            EnvKit.LoadOrCreate("M_Env_" + Wire, "Universal Render Pipeline/Lit").SetColor("_BaseColor", new Color(0.05f, 0.05f, 0.05f));
            EnvKit.Decal(Blood);
            Window(LampShut, new Color32(0xFF, 0x2A, 0x18, 0xFF), 3f);
            Window(LampOpen, new Color32(0x3C, 0xFF, 0x5A, 0xFF), 2.2f);
            Window(WindowWarm, new Color32(0xFF, 0xB8, 0x6B, 0xFF), 1.5f);
            Window(WindowCold, new Color32(0xB4, 0xD8, 0xD0, 0xFF), 1.0f);

            Cone(ConeSodium, new Color32(0xFF, 0xA6, 0x4D, 0xFF), 0.09f);
            Cone(ConeCold, new Color32(0xBF, 0xDD, 0xE6, 0xFF), 0.045f);
            Material ring = EnvKit.LoadOrCreate("M_Env_" + ZoneRing, "GameZombie/LightCone");
            ring.SetColor("_Color", InteractColor);
            ring.SetFloat("_Strength", 0.35f);
            ring.SetFloat("_FadeNear", 0.2f);
            ring.SetFloat("_Rim", 0f);

            Material sky = EnvKit.LoadOrCreate("M_Env_" + NightSky, "Skybox/Panoramic");
            sky.SetTexture("_MainTex", BuildPaths.Load<Texture2D>(EnvKit.Surfaces + "T_Env_NightSky_BC.png"));
            sky.SetFloat("_Exposure", 1.0f);
            sky.SetColor("_Tint", new Color(0.5f, 0.5f, 0.5f, 0.5f));
            EnvSurfaces.Build();
        }

        private static void Window(string name, Color color, float strength)
        {
            Material window = EnvKit.LoadOrCreate("M_Env_" + name, "Universal Render Pipeline/Lit");
            window.SetColor("_BaseColor", new Color(0.08f, 0.07f, 0.06f));
            EnvKit.Glow(window, color, strength);
        }

        private static void Cone(string name, Color color, float strength)
        {
            Material cone = EnvKit.LoadOrCreate("M_Env_" + name, "GameZombie/LightCone");
            cone.SetColor("_Color", color);
            cone.SetFloat("_Strength", strength);
            cone.SetFloat("_FadeNear", 2.5f);
            cone.SetFloat("_Rim", 1.6f);
        }
    }
}
