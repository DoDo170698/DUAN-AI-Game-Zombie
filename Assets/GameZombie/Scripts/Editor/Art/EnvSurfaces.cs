using UnityEditor;
using UnityEngine;

namespace GameZombie.Editor
{
    /// <summary>
    /// The walls and grounds of the kit as GZ_Surface draws them: a coat of paint or tar at the true size of its scan, and what
    /// shows where the coat is gone. Pictures from tools/blender/surface_scans.py. Changes no mesh and no scene.
    /// </summary>
    internal static class EnvSurfaces
    {
        private const string Lit = "GameZombie/Surface";

        private sealed class Look
        {
            /// <summary>Of the material, and of its pictures unless they have names of their own.</summary>
            public string Name, Colour, Relief;
            /// <summary>Metres of the scan; 0 leaves it on the mesh as the kit has it.</summary>
            public float Size;
            /// <summary>No bricks or joints in it, so it may be shifted from patch to patch.</summary>
            public bool Plain = true;
            public string Under;
            public float UnderSize = 1.85f;
            /// <summary>What the render under a painted coat is painted with.</summary>
            public Color Paint = Color.white;
            /// <summary>Share, more at the foot, ragged, metres thick.</summary>
            public Vector4 Fallen;
            /// <summary>Broad stains, water run down, hair cracks.</summary>
            public Vector4 Stain = new Vector4(0.30f, 0.62f, 0.5f);
            /// <summary>Metres high, dark, moss.</summary>
            public Vector4 Foot = new Vector4(0.42f, 0.7f, 0.85f);
            /// <summary>Share, smoothness, darker, pools.</summary>
            public Vector4 Damp = new Vector4(-1f, 0.75f, 0.35f);
            /// <summary>Oil, filled trenches, grain, metres of the grain.</summary>
            public Vector4 Road = new Vector4(0f, 0f, 0.4f, 0.22f);
            public float Smoothness = 1f, Relieved = 1f;
            /// <summary>Of the coat, where its picture alone would come out unlike the wall it replaces.</summary>
            public Color Tint = Color.white;
        }

        // The share is a height in the noise, whose middle is 0.5 and which hardly ever leaves 0.2 to 0.8.
        private static readonly Look[] Looks =
        {
            new Look { Name = "PlasterOchre", Relief = "Plaster", Size = 2f, Under = "PlasterBroken", Paint = Dye("#B59A68"), Fallen = new Vector4(0.36f, 0.10f, 0.012f, 0.004f) },
            new Look { Name = "PlasterTeal", Size = 2f, Under = "PlasterBroken", Paint = Dye("#7F998C"), Fallen = new Vector4(0.37f, 0.10f, 0.012f, 0.004f) },
            new Look { Name = "PlasterCream", Size = 3f, Under = "PlasterBroken", Paint = Dye("#B8B09C"), Fallen = new Vector4(0.33f, 0.10f, 0.012f, 0.004f), Stain = new Vector4(0.28f, 0.5f, 0.6f) },
            new Look { Name = "PlasterCement", Size = 2f, Under = "PlasterBroken", Paint = Dye("#6E685C"), Fallen = new Vector4(0.29f, 0.08f, 0.012f, 0.003f), Stain = new Vector4(0.34f, 0.7f, 0.35f), Tint = EnvKit.Parse("#F6F2EC") },
            new Look { Name = "PlasterMossy", Size = 1f, Under = "PlasterBroken", Paint = Dye("#5F5B4F"), Fallen = new Vector4(0.33f, 0.08f, 0.014f, 0.004f), Stain = new Vector4(0.36f, 0.7f, 0.3f), Foot = new Vector4(0.6f, 0.7f, 0f),
                // Most of it is ceilings: grey mould there, green moss only at the foot of the walls, which has the picture without this tint.
                Tint = new Color(1.03f, 0.985f, 1.095f) },
            // The other way round: here render still sticks to the bricks.
            new Look { Name = "BrickExposed", Size = 3f, Plain = false, Under = "PlasterCement", UnderSize = 2f, Fallen = new Vector4(0.37f, 0.02f, 0.016f, -0.010f), Stain = new Vector4(0.36f, 0.55f, 0f), Relieved = 1.15f, Tint = EnvKit.Parse("#EFF5F2") },
            new Look { Name = "ConcreteRaw", Size = 2f, Stain = new Vector4(0.24f, 0.5f, 0.3f), Foot = new Vector4(0.3f, 0.45f, 0.45f), Tint = new Color(1.02f, 1.02f, 1.02f) },
            new Look { Name = "AsphaltWet", Size = 4.04f, Stain = new Vector4(0.34f, 0f, 0f), Damp = new Vector4(0.50f, 0.85f, 0.40f, 1f), Road = new Vector4(0.8f, 0.34f, 0.85f, 0.62f), Tint = EnvKit.Parse("#AAAAAA") },
            new Look { Name = "AsphaltDamp", Size = 3f, Stain = new Vector4(0.34f, 0f, 0f), Damp = new Vector4(0.44f, 0.83f, 0.36f, 0.8f), Road = new Vector4(0.6f, 0.26f, 0.85f, 0.62f), Tint = EnvKit.Parse("#A4A4A4") },
            new Look { Name = "ConcreteFloor", Size = 4f, Plain = false, Stain = new Vector4(0.30f, 0f, 0f), Damp = new Vector4(0.44f, 0.76f, 0.28f, 0.7f), Road = new Vector4(0.5f, 0f, 0.45f, 0.35f), Tint = EnvKit.Parse("#E4DBD4") },
            new Look { Name = "Sidewalk", Plain = false, Stain = new Vector4(0.20f, 0f, 0f), Damp = new Vector4(0.34f, 0.76f, 0.20f, 0.6f), Road = new Vector4(0.3f, 0f, 0.35f, 0.35f), Tint = new Color(1.04f, 1.04f, 1.04f) },
            new Look { Name = "TileWhite", Plain = false, Stain = new Vector4(0.16f, 0.35f, 0f), Foot = new Vector4(0.3f, 0.45f, 0.25f), Damp = new Vector4(0.30f, 0.88f, 0.12f, 0f), Road = new Vector4(0f, 0f, 0f, 0.35f) },
            new Look { Name = "FloorPattern", Plain = false, Stain = new Vector4(0.18f, 0f, 0f), Damp = new Vector4(0.36f, 0.84f, 0.06f, 0f), Road = new Vector4(0f, 0f, 0f, 0.35f) }
        };

        [MenuItem("GameZombie/Build Walls And Grounds")]
        public static void Build()
        {
            foreach (Look look in Looks) Make(look);
            foreach (string puddle in new[] { EnvMaterials.Puddle, EnvMaterials.PuddleFloor }) Fill(puddle);
            AssetDatabase.SaveAssets();
        }

        /// <summary>The grey of the render in T_Env_PlasterBroken is 0.70; painted over, it should come out as the colour itself.</summary>
        private static Color Dye(string paint)
        {
            Color colour = EnvKit.Parse(paint).linear;
            float grey = new Color(0.70f, 0.70f, 0.70f).linear.r;
            return new Color(Mathf.Min(1f, colour.r / grey), Mathf.Min(1f, colour.g / grey), Mathf.Min(1f, colour.b / grey)).gamma;
        }

        private static void Make(Look look)
        {
            Material material = EnvKit.LoadOrCreate("M_Env_" + look.Name, Lit);
            string relief = look.Relief ?? look.Name;
            material.enableInstancing = true;
            material.SetTexture("_BaseMap", Picture((look.Colour ?? look.Name) + "_BC"));
            material.SetTexture("_BumpMap", Picture(relief + "_N"));
            material.SetTexture("_MetallicGlossMap", Picture(relief + "_MOS"));
            material.SetTexture("_UnderMap", look.Under == null ? null : Picture(look.Under + "_BC"));
            material.SetTexture("_UnderNormal", look.Under == null ? null : Picture(look.Under + "_N"));
            material.SetTexture("_UnderMask", look.Under == null ? null : Picture(look.Under + "_MOS"));
            material.SetTexture("_MossMap", Picture("PlasterMossy_BC"));
            material.SetTexture("_MossNormal", Picture("PlasterMossy_N"));
            material.SetTexture("_NoiseMap", Picture("SurfaceNoise_MOS"));
            material.SetTexture("_GrainMap", Picture("SurfaceGrain_MOS"));
            material.SetTexture("_OcclusionMap", null);
            material.SetColor("_UnderColor", look.Paint);
            material.SetVector("_Tiles", new Vector4(look.Size > 0f ? look.Size : 1f, look.UnderSize, 1f, look.Road.w));
            material.SetFloat("_World", look.Size > 0f ? 1f : 0f);
            material.SetFloat("_Shift", look.Plain ? 1f : 0f);
            material.SetVector("_Fallen", look.Under == null ? new Vector4(-1f, 0f, 0.01f, 0f) : look.Fallen);
            material.SetVector("_Stain", look.Stain);
            material.SetVector("_Foot", look.Foot);
            material.SetVector("_Damp", look.Damp);
            material.SetVector("_Road", look.Road);
            material.SetFloat("_Smoothness", look.Smoothness);
            material.SetFloat("_BumpScale", look.Relieved);
            // Half of it: the lightmap and the screen have shade of their own.
            material.SetFloat("_OcclusionStrength", 0.5f);
            material.SetColor("_BaseColor", look.Tint);
            // Left over from URP Lit; GZ_Surface has none.
            material.shaderKeywords = new string[0];
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            EditorUtility.SetDirty(material);
        }

        /// <summary>The still water in the street: the shapes of the kit, but as a mirror and not as grey paint.</summary>
        private static void Fill(string puddle)
        {
            Material material = EnvKit.LoadOrCreate("M_Env_" + puddle, "GameZombie/Puddle");
            material.SetTexture("_BaseMap", Picture("Puddle_BC"));
            material.SetTexture("_NoiseMap", Picture("SurfaceNoise_MOS"));
            foreach (string unused in new[] { "_BumpMap", "_MetallicGlossMap", "_OcclusionMap", "_MainTex" }) if (material.HasProperty(unused)) material.SetTexture(unused, null);
            material.SetColor("_BaseColor", Color.white);
            // Clear enough that a puddle in the shade is water and not a hole.
            material.SetVector("_Clear", new Vector4(0.55f, 0.75f));
            material.shaderKeywords = new string[0];
            material.SetOverrideTag("RenderType", "");
            material.renderQueue = -1;
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
        }

        private static Texture2D Picture(string name) => BuildPaths.Load<Texture2D>(EnvKit.Surfaces + "T_Env_" + name + ".png");
    }
}
