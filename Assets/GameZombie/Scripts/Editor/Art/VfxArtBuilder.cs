using GameZombie.Client;
using GameZombie.Sim;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace GameZombie.Editor
{
    /// <summary>Materials and small meshes of the combat effects. Textures come from tools/vfx_textures.py.</summary>
    public static class VfxArtBuilder
    {
        private const string Folder = WeaponAssetImport.Vfx, Particles = "Universal Render Pipeline/Particles/";
        private const int FlashCount = CombatVfxArt.SideFlash + CombatVfxArt.FlashShapes;

        public static void Build()
        {
            BuildPaths.EnsureFolder(Folder);
            EnvAssetImport.RoundMeat();
            Particle("M_Vfx_Flash", Particles + "Unlit", "T_Vfx_Flash_BC", additive: true, softNear: 0f, softFar: 0f);
            Particle("M_Vfx_Glow", Particles + "Unlit", "T_Vfx_Streak_BC", additive: true, softNear: 0f, softFar: 0f, brightness: 3.5f);
            Particle("M_Vfx_Drop", Particles + "Simple Lit", "T_Vfx_Streak_BC", additive: false, softNear: 0f, softFar: 0f);
            // Not lit: a few centimetres from the muzzle light any smoke turns into white wool.
            Particle("M_Vfx_Smoke", Particles + "Unlit", "T_Vfx_Smoke_BC", additive: false, softNear: 0f, softFar: 0.35f);
            // Flames are puffs of smoke that glow.
            Particle("M_Vfx_Fire", Particles + "Unlit", "T_Vfx_Smoke_BC", additive: true, softNear: 0f, softFar: 0.3f, brightness: 1.9f);
            Particle("M_Vfx_Blood", Particles + "Simple Lit", "T_Vfx_Blood_BC", additive: false, softNear: 0f, softFar: 0.12f);

            Material decal = Load("M_Vfx_Decal", BuildPaths.Load<Shader>(BuildPaths.Root + "/Art/Shaders/Vfx/GZ_ImpactDecal.shader"));
            decal.SetTexture("_Marks", Picture("T_Vfx_Decals_MUL"));
            decal.enableInstancing = true;
            Load("M_Vfx_Rain", BuildPaths.Load<Shader>(BuildPaths.Root + "/Art/Shaders/Weather/GZ_Rain.shader"));
            Load("M_Vfx_WetGround", BuildPaths.Load<Shader>(BuildPaths.Root + "/Art/Shaders/Weather/GZ_WetGround.shader"));
            Load("M_Vfx_StreetLife", BuildPaths.Load<Shader>(BuildPaths.Root + "/Art/Shaders/Weather/GZ_StreetLife.shader"));
            Material puddle = Load("M_Vfx_PuddleMirror", BuildPaths.Load<Shader>(BuildPaths.Root + "/Art/Shaders/Weather/GZ_PuddleMirror.shader"));
            puddle.SetTexture("_BaseMap", EnvKit.Material(EnvMaterials.Puddle).GetTexture("_BaseMap"));
            Material beam = Load("M_Vfx_Beam", BuildPaths.Load<Shader>(BuildPaths.Root + "/Art/Environment/Shaders/GZ_LightCone.shader"));
            beam.SetColor("_Color", new Color(1f, 0.94f, 0.84f));
            beam.SetFloat("_FadeNear", 1.6f);
            Metal("M_Vfx_CaseBrass", new Color(0.78f, 0.56f, 0.25f), 1f, 0.62f);
            Metal("M_Vfx_CaseShell", new Color(0.42f, 0.03f, 0.025f), 0f, 0.45f);

            Save("MS_Vfx_CaseBrass", CaseMesh(0.0050f, 0.0046f, 0.0039f, 0.034f));
            Save("MS_Vfx_CaseShell", CaseMesh(0.0106f, 0.0097f, 0.0097f, 0.058f));
            for (int i = 0; i < FlashCount; i++) Save("MS_Vfx_Flash_" + i, FlashMesh(i));
        }

        internal static void Assign(CombatVfx vfx)
        {
            var serialized = new SerializedObject(vfx);
            void Set(string field, Object value) => serialized.FindProperty("_art." + field).objectReferenceValue = value;
            Set("Flash", Material("M_Vfx_Flash"));
            Set("Glow", Material("M_Vfx_Glow"));
            Set("Drop", Material("M_Vfx_Drop"));
            Set("Smoke", Material("M_Vfx_Smoke"));
            Set("Blood", Material("M_Vfx_Blood"));
            Set("Fire", Material("M_Vfx_Fire"));
            Set("Decal", Material("M_Vfx_Decal"));
            Set("Brass", Material("M_Vfx_CaseBrass"));
            Set("Shell", Material("M_Vfx_CaseShell"));
            Set("Rain.Rain", Material("M_Vfx_Rain"));
            Set("Rain.WetGround", Material("M_Vfx_WetGround"));
            Set("Street.Life", Material("M_Vfx_StreetLife"));
            Set("Street.Beam", Material("M_Vfx_Beam"));
            Set("Street.PuddleMirror", Material("M_Vfx_PuddleMirror"));
            Set("Coach", BuildPaths.Load<GameObject>(RescueBusBuilder.Prefab).GetComponent<RescueBus>());
            Set("Box", BuildPaths.Load<Mesh>(ArtBuilder.BoxMesh));
            Set("BrassCase", Shape("MS_Vfx_CaseBrass"));
            Set("ShellCase", Shape("MS_Vfx_CaseShell"));
            SerializedProperty flashes = serialized.FindProperty("_art.Flashes");
            flashes.arraySize = FlashCount;
            for (int i = 0; i < FlashCount; i++) flashes.GetArrayElementAtIndex(i).objectReferenceValue = Shape("MS_Vfx_Flash_" + i);
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Material Material(string name) => BuildPaths.Load<Material>(Folder + "/" + name + ".mat");
        private static Mesh Shape(string name) => BuildPaths.Load<Mesh>(Folder + "/" + name + ".asset");
        private static Texture2D Picture(string name) => BuildPaths.Load<Texture2D>(Folder + "/" + name + ".png");

        private static Material Load(string name, Shader shader)
        {
            string path = Folder + "/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = shader;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void Particle(string name, string shader, string texture, bool additive, float softNear, float softFar, float brightness = 1f)
        {
            Material material = Load(name, Shader.Find(shader));
            material.SetTexture("_BaseMap", Picture(texture));
            material.SetColor("_BaseColor", new Color(brightness, brightness, brightness, 1f));
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", additive ? 2f : 0f);
            material.SetFloat("_Cull", (float)CullMode.Off);
            material.SetFloat("_ZWrite", 0f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            material.SetFloat("_DstBlendAlpha", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            material.SetOverrideTag("RenderType", "Transparent");
            material.renderQueue = (int)RenderQueue.Transparent + (additive ? 20 : 0);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            if (material.HasProperty("_SpecularHighlights")) material.SetFloat("_SpecularHighlights", 0f);
            bool soft = softFar > softNear;
            material.SetFloat("_SoftParticlesEnabled", soft ? 1f : 0f);
            CoreUtils.SetKeyword(material, "_SOFTPARTICLES_ON", soft);
            if (soft) material.SetVector("_SoftParticleFadeParams", new Vector4(softNear, 1f / (softFar - softNear), 0f, 0f));
        }

        private static void Metal(string name, Color color, float metallic, float smoothness)
        {
            Material material = Load(name, Shader.Find("Universal Render Pipeline/Lit"));
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Smoothness", smoothness);
            material.enableInstancing = true;
        }

        private static void Save(string name, Mesh mesh)
        {
            string path = Folder + "/" + name + ".asset";
            mesh.name = name;
            var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (old == null)
            {
                AssetDatabase.CreateAsset(mesh, path);
                return;
            }
            EditorUtility.CopySerialized(mesh, old);
            Object.DestroyImmediate(mesh);
        }

        /// <summary>
        /// An empty case along Z, open at the front. It flies past close to the eyes: sixteen sides, a primer, a rim to pull it
        /// out by and a wall one can see. 192 triangles.
        /// </summary>
        private static Mesh CaseMesh(float rimRadius, float baseRadius, float mouthRadius, float length)
        {
            const int sides = 16;
            float back = length * -0.5f, front = length * 0.5f, primer = rimRadius * 0.42f, dent = rimRadius * 0.1f, rim = rimRadius * 0.28f;
            var points = new System.Collections.Generic.List<Vector3>();
            var triangles = new System.Collections.Generic.List<int>();
            // The outline runs from the middle of the base along the outside to the mouth and back inside. Rings are not shared
            // between two bands, so the edges between them stay sharp.
            void Band(float fromRadius, float from, float toRadius, float to)
            {
                int first = points.Count;
                for (int i = 0; i < sides; i++)
                {
                    float a = i * Mathf.PI * 2f / sides;
                    var way = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                    points.Add(way * fromRadius + Vector3.forward * from);
                    points.Add(way * toRadius + Vector3.forward * to);
                }
                for (int i = 0; i < sides; i++)
                {
                    int a = first + i * 2, b = first + (i + 1) % sides * 2;
                    if (fromRadius > 0f) triangles.AddRange(new[] { a, b, a + 1 });
                    if (toRadius > 0f) triangles.AddRange(new[] { b, b + 1, a + 1 });
                }
            }
            Band(0f, back + dent, primer, back + dent);
            Band(primer, back + dent, rimRadius, back);
            Band(rimRadius, back, rimRadius, back + rim);
            Band(rimRadius, back + rim, baseRadius, back + rim * 1.5f);
            Band(baseRadius, back + rim * 1.5f, mouthRadius, front);
            Band(mouthRadius, front, mouthRadius * 0.86f, front);
            Band(mouthRadius * 0.86f, front, 0f, back + length * 0.3f);
            var mesh = new Mesh { vertices = points.ToArray(), triangles = triangles.ToArray() };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// A star across the barrel and two crossed flames along it, one metre wide. The picture has 4 x 2 cells: two stars
        /// for each weapon in the order of WeaponId, then two flames. The last meshes are for aimed guns, which hide a star:
        /// two flames that leave the muzzle to the sides and rise a little.
        /// </summary>
        private static Mesh FlashMesh(int index)
        {
            var weapon = (WeaponId)(index / CombatVfxArt.FlashShapes);
            var points = new System.Collections.Generic.List<Vector3>();
            var uvs = new System.Collections.Generic.List<Vector2>();
            var triangles = new System.Collections.Generic.List<int>();
            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int cell)
            {
                int first = points.Count;
                points.AddRange(new[] { a, b, c, d });
                float u = cell % 4 * 0.25f, v = cell < 4 ? 0.5f : 0f;
                uvs.AddRange(new[] { new Vector2(u, v), new Vector2(u + 0.25f, v), new Vector2(u + 0.25f, v + 0.5f), new Vector2(u, v + 0.5f) });
                triangles.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
            }
            void Star(float half, float z, int cell) =>
                Quad(new Vector3(-half, -half, z), new Vector3(half, -half, z), new Vector3(half, half, z), new Vector3(-half, half, z), cell);
            void Jet(float side, int cell)
            {
                Vector3 At(float along, float up) => Quaternion.Euler(0f, 0f, side * 8f) * new Vector3(side * along, up, 0.02f);
                Quad(At(0.07f, -0.2f), At(0.5f, -0.2f), At(0.5f, 0.2f), At(0.07f, 0.2f), cell);
            }
            int shape = index % CombatVfxArt.FlashShapes;
            if (index >= CombatVfxArt.SideFlash)
            {
                Jet(1f, 6 + shape);
                Jet(-1f, 7 - shape);
                Star(0.14f, 0.02f, 4 + shape);
            }
            else
            {
                Star(0.5f, 0.04f, index);
                float wide = weapon == WeaponId.Shotgun ? 0.26f : 0.15f, reach = weapon == WeaponId.Pistol ? 0.5f : weapon == WeaponId.Rifle ? 1f : 0.85f;
                Quad(new Vector3(0f, -wide, 0f), new Vector3(0f, -wide, reach), new Vector3(0f, wide, reach), new Vector3(0f, wide, 0f), 6 + shape);
                Quad(new Vector3(-wide, 0f, 0f), new Vector3(-wide, 0f, reach), new Vector3(wide, 0f, reach), new Vector3(wide, 0f, 0f), 6 + shape);
            }
            var colors = new Color[points.Count];
            System.Array.Fill(colors, Color.white);
            var mesh = new Mesh { vertices = points.ToArray(), uv = uvs.ToArray(), triangles = triangles.ToArray(), colors = colors };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
