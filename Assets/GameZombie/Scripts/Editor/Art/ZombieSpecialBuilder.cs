using System;
using System.Collections.Generic;
using System.Linq;
using GameZombie.Client;
using UnityEditor;
using UnityEngine;
using Joint = GameZombie.Client.BodyJoint;

namespace GameZombie.Editor
{
    /// <summary>
    /// Bodies of the special zombies. Each is an ordinary body with other meshes on the same skeleton, so it borrows the baked
    /// clips; only the mannequin has rows of its own, the four poses in which it stands among the real ones.
    /// </summary>
    internal static class ZombieSpecialBuilder
    {
        public const string ArtPath = ZombieAssetImport.Bodies + "/SpecialZombies.asset";
        private const float MaxBindError = 1e-3f;

        // In the order of SpecialBody.
        private static readonly (string Kind, string Suffix, string Base)[] Bodies =
        {
            ("Helmet", "", "Male_Adult_05"), ("Helmet", "_Bare", "Male_Adult_05"), ("Speaker", "", "Male_Adult_01"), ("Speaker", "_Broken", "Male_Adult_01"),
            ("Mannequin", "", "Female_Adult_01"), ("Showman", "", ZombieAnimBaker.OwnBody), ("Guard", "", ZombieAnimBaker.OwnBody), ("Guard", "_Whistle", ZombieAnimBaker.OwnBody),
            ("Cable", "", ZombieAnimBaker.CableBody), ("Porter", "", ZombieAnimBaker.PorterBody)
        };

        /// <summary>
        /// How the real mannequins stand: MannequinSpot.Pose is the index. From special_mannequin.json, where a turn is around an
        /// axis of the world of Blender, in this order.
        /// </summary>
        internal static readonly (Joint Joint, char Axis, float Degrees)[][] Stands =
        {
            new[] { (Joint.LeftUpperArm, 'Y', 40f), (Joint.RightUpperArm, 'Y', -16f), (Joint.RightLowerArm, 'Y', 96f), (Joint.RightLowerArm, 'Z', 14f), (Joint.LeftLowerArm, 'X', -14f), (Joint.Head, 'Z', -12f), (Joint.LeftUpperLeg, 'Y', -4f) },
            new[] { (Joint.LeftUpperArm, 'Y', 30f), (Joint.LeftUpperArm, 'X', -14f), (Joint.LeftLowerArm, 'X', -78f), (Joint.RightUpperArm, 'Y', -40f), (Joint.RightLowerArm, 'X', -10f), (Joint.Head, 'Z', 16f), (Joint.RightUpperLeg, 'X', -9f), (Joint.RightLowerLeg, 'X', 10f) },
            new[] { (Joint.LeftUpperArm, 'Y', 8f), (Joint.LeftLowerArm, 'Y', -34f), (Joint.LeftLowerArm, 'X', -20f), (Joint.RightUpperArm, 'Y', -36f), (Joint.RightLowerArm, 'X', -34f), (Joint.Head, 'X', 8f), (Joint.Spine, 'Z', 6f) },
            new[] { (Joint.LeftUpperArm, 'Y', 38f), (Joint.RightUpperArm, 'Y', -38f), (Joint.LeftUpperArm, 'X', 10f), (Joint.RightUpperArm, 'X', 12f), (Joint.LeftLowerArm, 'X', -20f), (Joint.RightLowerArm, 'X', -20f), (Joint.Head, 'Z', 4f), (Joint.LeftUpperLeg, 'X', -7f), (Joint.LeftLowerLeg, 'X', 6f) }
        };

        private static string Folder(string kind) => ZombieAssetImport.Bodies + "/Special_" + kind;
        internal static string AssetPath(SpecialBody body) => Folder(Bodies[(int)body].Kind) + "/ZA_Special_" + Bodies[(int)body].Kind + Bodies[(int)body].Suffix + ".asset";
        internal static string ModelPath(SpecialBody body) => Folder(Bodies[(int)body].Kind) + "/MS_Special_" + Bodies[(int)body].Kind + Bodies[(int)body].Suffix + ".fbx";

        public static void Build()
        {
            var assets = new ZombieAnimationAsset[Bodies.Length];
            var materials = new Material[Bodies.Length];
            for (int i = 0; i < Bodies.Length; i++)
            {
                assets[i] = Body((SpecialBody)i);
                materials[i] = BodyMaterial(Bodies[i].Kind);
            }
            string helmet = Folder("Helmet");
            Mesh[] loose = AssetDatabase.LoadAllAssetsAtPath(helmet + "/MS_Special_Helmet_Drop.fbx").OfType<Mesh>().OrderBy(m => m.name, StringComparer.Ordinal).ToArray();
            if (loose.Length != 3) throw new InvalidOperationException("The loose helmet has " + loose.Length + " meshes, not 3.");

            var art = AssetDatabase.LoadAssetAtPath<SpecialZombieArt>(ArtPath);
            if (art == null)
            {
                art = ScriptableObject.CreateInstance<SpecialZombieArt>();
                AssetDatabase.CreateAsset(art, ArtPath);
            }
            art.Write(assets, materials, loose, LooseMaterial(helmet + "/M_Special_Helmet_Drop.mat", helmet + "/T_Special_Helmet_"), GroundMaterial("ContactShadow"), GroundMaterial("StunWave"));
            art.WriteBoss(Boss(art));
            art.WriteProps(GroundMaterial("Arc"), Porter(art), Decoy(art), LooseMaterial(Folder("Showman") + "/M_Special_Decoy.mat", Folder("Showman") + "/T_Special_Showman_Cart_"));
            EditorUtility.SetDirty(art);
            var first = BuildPaths.Load<ZombieAnimationAsset>(ZombieAnimBaker.AssetPath(ZombieAnimBaker.BodyNames[0]));
            first.WriteSpecials(art);
            EditorUtility.SetDirty(first);
            AssetDatabase.SaveAssets();
        }

        private static ZombieAnimationAsset Body(SpecialBody body)
        {
            string name = Bodies[(int)body].Kind + Bodies[(int)body].Suffix, baseName = Bodies[(int)body].Base;
            var motions = BuildPaths.Load<ZombieAnimationAsset>(ZombieAnimBaker.AssetPath(baseName));
            Dictionary<string, Matrix4x4> bind = BindPoses(ZombieAssetImport.Bodies + "/" + baseName + "/MS_" + baseName + ".fbx");
            SkinnedMeshRenderer[] skins = Skins(ModelPath(body));
            if (skins.Length != 4) throw new InvalidOperationException(name + " has " + skins.Length + " LOD meshes, not 4.");

            string path = AssetPath(body);
            var asset = AssetDatabase.LoadAssetAtPath<ZombieAnimationAsset>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<ZombieAnimationAsset>();
                AssetDatabase.CreateAsset(asset, path);
            }
            var lods = new Mesh[skins.Length];
            for (int i = 0; i < lods.Length; i++)
            {
                Mesh mesh = skins[i].sharedMesh;
                Matrix4x4[] poses = mesh.bindposes;
                var boneOf = new int[poses.Length];
                Matrix4x4 toBody = Matrix4x4.identity;
                for (int b = 0; b < boneOf.Length; b++)
                {
                    string bone = skins[i].bones[b].name;
                    boneOf[b] = Array.IndexOf(motions.BoneNames, bone);
                    if (boneOf[b] < 0) throw new InvalidOperationException($"{name}: {baseName} has no bone {bone}.");
                    // The same for all bones, or the skeleton rests differently and the clips would tear the mesh.
                    Matrix4x4 own = bind[bone].inverse * poses[b];
                    if (b == 0) toBody = own;
                    else if (Error(toBody, own) > MaxBindError) throw new InvalidOperationException($"{name}: {bone} rests {Error(toBody, own):0.0000} away from {baseName}.");
                }
                lods[i] = ZombieAnimBaker.SaveMesh(asset, "MS_Special_" + name + "_LOD" + i, mesh, boneOf, toBody);
            }
            asset.WriteSpecial(lods, motions, body == SpecialBody.Mannequin ? StandingRows(ModelPath(body), motions, bind) : Array.Empty<Vector4>());
            EditorUtility.SetDirty(asset);
            Debug.Log($"Special {name}: LOD triangles {string.Join("/", lods.Select(m => m.triangles.Length / 3))}, {asset.FrameCount} poses, clips of {baseName}");
            return asset;
        }

        private static SkinnedMeshRenderer[] Skins(string path) =>
            BuildPaths.Load<GameObject>(path).GetComponentsInChildren<SkinnedMeshRenderer>(true).OrderBy(r => r.name, StringComparer.Ordinal).ToArray();

        private static Dictionary<string, Matrix4x4> BindPoses(string path)
        {
            var bind = new Dictionary<string, Matrix4x4>();
            foreach (SkinnedMeshRenderer skin in Skins(path))
                for (int i = 0; i < skin.bones.Length; i++) bind.TryAdd(skin.bones[i].name, skin.sharedMesh.bindposes[i]);
            return bind;
        }

        /// <summary>Furthest that a point of a standing body moves between the two.</summary>
        private static float Error(Matrix4x4 a, Matrix4x4 b)
        {
            float worst = 0f;
            foreach (Vector3 point in new[] { Vector3.zero, new Vector3(0.7f, 1.4f, 0f), new Vector3(-0.7f, 1.4f, 0f), new Vector3(0f, 1.8f, 0.2f) })
                worst = Mathf.Max(worst, Vector3.Distance(a.MultiplyPoint3x4(point), b.MultiplyPoint3x4(point)));
            return worst;
        }

        private static Vector4[] StandingRows(string path, ZombieAnimationAsset motions, Dictionary<string, Matrix4x4> bind)
        {
            var rows = new List<Vector4>();
            foreach ((Joint, char, float)[] stand in Stands)
            {
                GameObject instance = UnityEngine.Object.Instantiate(BuildPaths.Load<GameObject>(path));
                try
                {
                    var rig = new ZombieRig(instance, ZombieRig.Rocketbox);
                    foreach ((Joint joint, char axis, float degrees) in stand) Turn(rig.Joints[(int)joint], axis, degrees);
                    // The real ones were put on the floor by their lowest point, too.
                    SkinnedMeshRenderer skin = instance.GetComponentsInChildren<SkinnedMeshRenderer>(true).OrderBy(r => r.name, StringComparer.Ordinal).ElementAt(1);
                    var shape = new Mesh();
                    skin.quality = SkinQuality.Bone4;
                    skin.BakeMesh(shape, true);
                    Matrix4x4 toWorld = skin.transform.localToWorldMatrix;
                    float lowest = shape.vertices.Min(v => toWorld.MultiplyPoint3x4(v).y);
                    UnityEngine.Object.DestroyImmediate(shape);
                    Dictionary<string, Transform> bones = instance.GetComponentsInChildren<Transform>(true).GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.First());
                    foreach (string bone in motions.BoneNames)
                    {
                        Matrix4x4 m = Matrix4x4.Translate(Vector3.down * lowest) * bones[bone].localToWorldMatrix * bind[bone];
                        rows.Add(m.GetRow(0));
                        rows.Add(m.GetRow(1));
                        rows.Add(m.GetRow(2));
                    }
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(instance);
                }
            }
            return rows.ToArray();
        }

        /// <summary>Blender looks along -Y with Z up and is right-handed: its X is our -X, its Y our -Z, and every turn changes its sign.</summary>
        private static void Turn(Transform bone, char axis, float degrees)
        {
            Vector3 around = axis == 'X' ? Vector3.right : axis == 'Y' ? Vector3.forward : Vector3.down;
            bone.rotation = Quaternion.AngleAxis(degrees, around) * bone.rotation;
        }

        private static Material BodyMaterial(string kind)
        {
            string maps = Folder(kind) + "/T_Special_" + kind + "_";
            Material material = ZombieArtBuilder.SaveMaterial(Folder(kind) + "/M_Special_" + kind + ".mat", maps, true);
            material.SetFloat("_Special", 1f);
            material.EnableKeyword("_SPECIAL");
            bool live = kind == "Cable", lamps = kind == "Speaker" || kind == "Showman" || kind == "Guard" || live, shell = kind == "Mannequin";
            material.SetTexture("_EmissionMap", lamps ? BuildPaths.Load<Texture2D>(maps + "E.png") : null);
            material.SetFloat("_EmissionStrength", lamps ? 2.2f : 0f);
            material.SetFloat("_CrackScale", shell ? 1f : 0f);
            material.SetFloat("_LampGroups", kind == "Showman" || live ? 1f : 0f);
            // The cart glows behind him: his hat and shoulders have a warm edge from every side. The cable thief has the edge of his own current.
            material.SetFloat("_RimStrength", kind == "Showman" ? 1.3f : live ? 0.5f : 0.12f);
            material.SetColor("_RimColor", kind == "Showman" ? new Color(1f, 0.6f, 0.28f) : live ? CableArcs.Cold : new Color(0.55f, 0.72f, 1f));
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material GroundMaterial(string name, string shader = null)
        {
            string path = ZombieAssetImport.Bodies + "/M_" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader != null ? Shader.Find(shader) : BuildPaths.Load<Shader>(ZombieArtBuilder.Shaders + "/GZ_" + name + ".shader"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return material;
        }

        // ---- The porter and the decoy ----

        private static PorterArt Porter(SpecialZombieArt owner)
        {
            string folder = Folder("Porter"), stem = "MS_Special_Porter_";
            var goods = new Mesh[PorterArt.Names.Length * PorterArt.Lods];
            for (int i = 0; i < PorterArt.Names.Length; i++)
            {
                MeshFilter[] levels = Levels(folder + "/" + stem + PorterArt.Names[i] + ".fbx", PorterArt.Lods);
                for (int lod = 0; lod < PorterArt.Lods; lod++)
                    goods[i * PorterArt.Lods + lod] = Together(owner, stem + PorterArt.Names[i] + "_LOD" + lod, new CombineInstance { mesh = levels[lod].sharedMesh, transform = levels[lod].transform.localToWorldMatrix });
                // Hung up and thrown by numbers that belong to this size, see SpecialLayout and LooseGoods.
                float size = goods[i * PorterArt.Lods].bounds.size.magnitude, least = i < (int)Good.Pole ? 0.04f : 0.8f, most = i < (int)Good.Pole ? 0.6f : 2.6f;
                if (size < least || size > most) throw new InvalidOperationException($"{PorterArt.Names[i]} is {size:0.000} m large, not {least:0.00} to {most:0.00}.");
            }
            Debug.Log("Special Porter load: LOD triangles " + string.Join(", ", PorterArt.Names.Select((name, i) => name + " " + string.Join("/", goods.Skip(i * PorterArt.Lods).Take(PorterArt.Lods).Select(m => m.triangles.Length / 3)))));
            return new PorterArt { Goods = goods, Material = LooseMaterial(folder + "/M_Special_Porter_Props.mat", folder + "/T_Special_Porter_Props_") };
        }

        /// <summary>The small speaker of the showman, stood on end, on two of his wheels.</summary>
        private static Mesh[] Decoy(SpecialZombieArt owner)
        {
            const float size = 0.9f, wheel = 0.32f, floor = 0.08f;
            string stem = Folder("Showman") + "/MS_Special_Showman_Cart_";
            MeshFilter[] box = Levels(stem + "Speaker_C.fbx", BossArt.CartLods), wheels = Levels(stem + "Wheel.fbx", BossArt.CartLods);
            Vector3 half = BossLayout.BoxOf(0).extents * size;
            // It lies on its long side with its zero in the middle of that.
            Matrix4x4 stand = Matrix4x4.TRS(new Vector3(half.y, floor + half.x, 0f), Quaternion.Euler(0f, 0f, 90f), Vector3.one * size);
            var lods = new Mesh[BossArt.CartLods];
            for (int lod = 0; lod < lods.Length; lod++)
            {
                CombineInstance Wheel(float side) => new CombineInstance
                {
                    mesh = wheels[lod].sharedMesh,
                    transform = Matrix4x4.TRS(new Vector3(side * (half.y - 0.02f), BossLayout.WheelRadius * wheel, -half.z + 0.03f), Quaternion.identity, Vector3.one * wheel) * wheels[lod].transform.localToWorldMatrix
                };
                lods[lod] = Together(owner, "MS_Decoy_LOD" + lod, new CombineInstance { mesh = box[lod].sharedMesh, transform = stand * box[lod].transform.localToWorldMatrix }, Wheel(-1f), Wheel(1f));
            }
            return lods;
        }

        private static MeshFilter[] Levels(string path, int count)
        {
            MeshFilter[] levels = BuildPaths.Load<GameObject>(path).GetComponentsInChildren<MeshFilter>(true).OrderBy(f => f.name, StringComparer.Ordinal).ToArray();
            return levels.Length == count ? levels : throw new InvalidOperationException($"{path} has {levels.Length} meshes, not {count}.");
        }

        /// <summary>One mesh in metres, whatever the scale and the turn of the files it comes from.</summary>
        private static Mesh Together(SpecialZombieArt owner, string name, params CombineInstance[] parts)
        {
            Mesh all = PartOf(owner, name);
            all.CombineMeshes(parts, true, true);
            all.RecalculateBounds();
            all.UploadMeshData(false);
            EditorUtility.SetDirty(all);
            return all;
        }

        // ---- The last stand ----

        private static BossArt Boss(SpecialZombieArt owner)
        {
            string folder = Folder("Showman");
            Material cart = ZombieArtBuilder.SaveMaterial(folder + "/M_Special_Showman_Cart.mat", folder + "/T_Special_Showman_Cart_", true);
            cart.SetFloat("_Special", 1f);
            cart.EnableKeyword("_SPECIAL");
            cart.SetTexture("_EmissionMap", BuildPaths.Load<Texture2D>(folder + "/T_Special_Showman_Cart_E.png"));
            cart.SetFloat("_EmissionStrength", 2.2f);
            cart.SetFloat("_CrackScale", 0f);
            cart.SetFloat("_LampGroups", 1f);
            EditorUtility.SetDirty(cart);

            Material cable = GroundMaterial("BossCable", "Universal Render Pipeline/Lit");
            cable.SetColor("_BaseColor", new Color(0.02f, 0.02f, 0.022f));
            cable.SetFloat("_Smoothness", 0.35f);
            Material beam = GroundMaterial("BossBeam", "GameZombie/LightCone");
            beam.SetColor("_Color", new Color(1f, 0.95f, 0.84f));
            beam.SetFloat("_Strength", 0.085f);

            var meshes = new Mesh[(BossLayout.Speakers + 1) * BossArt.CartLods];
            for (int broken = 0; broken <= BossLayout.Speakers; broken++)
                for (int lod = 0; lod < BossArt.CartLods; lod++) meshes[broken * BossArt.CartLods + lod] = Cart(owner, folder, broken, lod);
            Debug.Log("Special Showman cart: LOD triangles " + string.Join("/", meshes.Select(m => m.triangles.Length / 3)));
            return new BossArt { Cart = meshes, CartMaterial = cart, Beam = Beam(owner), BeamMaterial = beam, Fan = GroundMaterial("BossFan"), Circle = GroundMaterial("StageCircle"), Cable = cable };
        }

        /// <summary>All parts in one mesh, each vertex on the one bone that moves its part.</summary>
        private static Mesh Cart(SpecialZombieArt owner, string folder, int broken, int lod)
        {
            var parts = new List<CombineInstance>();
            void Add(string part, int bone)
            {
                MeshFilter[] levels = BuildPaths.Load<GameObject>(folder + "/MS_Special_Showman_Cart_" + part + ".fbx").GetComponentsInChildren<MeshFilter>(true).OrderBy(f => f.name, StringComparer.Ordinal).ToArray();
                if (levels.Length != BossArt.CartLods) throw new InvalidOperationException($"Cart part {part} has {levels.Length} meshes, not {BossArt.CartLods}.");
                MeshFilter filter = levels[lod];
                Mesh mesh = UnityEngine.Object.Instantiate(filter.sharedMesh);
                mesh.SetUVs(2, Enumerable.Repeat(new Vector4(bone, 0f, 0f, 0f), mesh.vertexCount).ToArray());
                mesh.SetUVs(3, Enumerable.Repeat(new Vector4(1f, 0f, 0f, 0f), mesh.vertexCount).ToArray());
                parts.Add(new CombineInstance { mesh = mesh, transform = filter.transform.localToWorldMatrix });
            }
            Add("Base", BossLayout.BodyBone);
            for (int i = 0; i < BossLayout.Wheels; i++) Add("Wheel", BossLayout.FirstWheel + i);
            for (int i = 0; i < BossLayout.Speakers; i++) Add("Speaker_" + BossLayout.SpeakerNames[i] + (i < broken ? "_Broken" : ""), BossLayout.FirstSpeaker + i);

            Mesh all = PartOf(owner, "MS_Boss_Cart_" + broken + "_LOD" + lod);
            all.CombineMeshes(parts.ToArray(), true, true);
            all.bounds = new Bounds(new Vector3(0f, 2f, 0f), new Vector3(6f, 5f, 6f));
            all.UploadMeshData(false);
            EditorUtility.SetDirty(all);
            foreach (CombineInstance part in parts) UnityEngine.Object.DestroyImmediate(part.mesh);
            return all;
        }

        private static Mesh PartOf(SpecialZombieArt owner, string name)
        {
            Mesh mesh = AssetDatabase.LoadAllAssetsAtPath(ArtPath).OfType<Mesh>().FirstOrDefault(m => m.name == name);
            if (mesh == null)
            {
                mesh = new Mesh { name = name };
                AssetDatabase.AddObjectToAsset(mesh, owner);
            }
            mesh.Clear();
            return mesh;
        }

        /// <summary>For the shader LightCone: from the lamp at the origin one metre down, brightness in the alpha of the vertices.</summary>
        private static Mesh Beam(SpecialZombieArt owner)
        {
            const int sides = 24, rings = 6;
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var colors = new List<Color>();
            var triangles = new List<int>();
            for (int ring = 0; ring <= rings; ring++)
                for (int side = 0; side <= sides; side++)
                {
                    float t = ring / (float)rings, angle = side * 2f * Mathf.PI / sides, radius = Mathf.Lerp(0.03f, 1f, t);
                    var way = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                    vertices.Add(way * radius + Vector3.down * t);
                    normals.Add(way);
                    colors.Add(new Color(1f, 1f, 1f, Mathf.Pow(1f - t, 1.4f)));
                    if (ring == rings || side == sides) continue;
                    int a = ring * (sides + 1) + side, b = a + sides + 1;
                    triangles.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
                }
            Mesh mesh = PartOf(owner, "Boss Beam");
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        private static Material LooseMaterial(string path, string maps)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetTexture("_BaseMap", BuildPaths.Load<Texture2D>(maps + "BC.png"));
            material.SetTexture("_BumpMap", BuildPaths.Load<Texture2D>(maps + "N.png"));
            material.SetTexture("_MetallicGlossMap", BuildPaths.Load<Texture2D>(maps + "MOS.png"));
            material.SetTexture("_OcclusionMap", BuildPaths.Load<Texture2D>(maps + "MOS.png"));
            material.SetFloat("_Smoothness", 1f);
            // Open at the bottom, so the inside is seen. The same for what is woven or thin.
            material.SetFloat("_Cull", 0f);
            material.EnableKeyword("_NORMALMAP");
            material.EnableKeyword("_METALLICSPECGLOSSMAP");
            material.EnableKeyword("_OCCLUSIONMAP");
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return material;
        }
    }
}
