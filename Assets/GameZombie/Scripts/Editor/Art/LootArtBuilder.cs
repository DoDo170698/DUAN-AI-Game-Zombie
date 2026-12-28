using System;
using System.Collections.Generic;
using System.Linq;
using GameZombie.Client;
using GameZombie.Host;
using GameZombie.Sim;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace GameZombie.Editor
{
    /// <summary>
    /// What lies on the ground: every gun and blade on its side, the gear, and the striped mats under them. Also what flies: an
    /// arrow and a shell. One prefab each, and the asset that lists them for the views.
    /// </summary>
    public static class LootArtBuilder
    {
        public const string Asset = WeaponAssetImport.Weapons + "/ART_Loot.asset";
        private const string Prefabs = BuildPaths.Prefabs + "/Loot", Mats = WeaponAssetImport.Weapons + "/Loot_Mat/";
        /// <summary>Share of the screen height at which the next model takes over: for a gun of one metre about 6, 20 and 130 m.</summary>
        private static readonly float[] LodHeights = { 0.16f, 0.045f, 0.006f };
        /// <summary>Metres of tarpaulin that one picture shows.</summary>
        private const float ClothTile = 1.2f;

        private static IEnumerable<WeaponId> Weapons => (WeaponId[])Enum.GetValues(typeof(WeaponId));
        private static IEnumerable<GearKind> Gears => ((GearKind[])Enum.GetValues(typeof(GearKind))).Where(kind => kind != GearKind.None);

        /// <summary>The files of all of them are in the project.</summary>
        internal static bool IsComplete => Weapons.All(WeaponArtBuilder.HasModel) && Gears.All(kind => AssetDatabase.LoadAssetAtPath<GameObject>(GearModel(kind)) != null);

        public static void Build()
        {
            BuildPaths.EnsureFolder(Prefabs);
            var asset = AssetDatabase.LoadAssetAtPath<LootArtAsset>(Asset);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<LootArtAsset>();
                AssetDatabase.CreateAsset(asset, Asset);
            }
            asset._things = new GameObject[FindCode.Last + 1];
            foreach (WeaponId weapon in Weapons.Where(WeaponArtBuilder.HasModel))
            {
                string name = "Weapon_" + weapon, folder = WeaponAssetImport.Weapons + "/" + name + "/";
                // Limbs of a bow would stand up if it lay on its side.
                Quaternion turn = weapon == WeaponId.Crossbow ? Quaternion.identity : Quaternion.Euler(0f, 0f, 90f);
                asset._things[FindCode.Of(weapon)] = Thing("PF_Loot_" + weapon, BuildPaths.Load<GameObject>(folder + "MS_" + name + ".fbx"), WeaponArtBuilder.SaveMaterial(folder, name), turn);
            }
            foreach (GearKind kind in Gears)
            {
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(GearModel(kind));
                if (model != null) asset._things[FindCode.Of(kind)] = Thing("PF_Loot_" + kind, model, WeaponArtBuilder.SaveMaterial(GearFolder(kind), "Gear_" + SheetOf(kind)), Quaternion.identity);
            }
            asset._arrow = Part("PF_Loot_Arrow", WeaponId.Crossbow);
            asset._shell = Part("PF_Loot_Shell", WeaponId.Launcher);
            asset._mat = Mat("Mat", LootArtAsset.MostOnMat * LootArtAsset.EachOnMat, LootArtAsset.MatDepth, 48, 20);
            asset._smallMat = Mat("SmallMat", 0.62f, 1.12f, 12, 20);
            EditorUtility.SetDirty(asset);
        }

        // The three tins are one model with three sheets.
        private static string ModelOf(GearKind kind) => GearRules.IsRounds(kind) ? "AmmoTin" : kind.ToString();
        private static string SheetOf(GearKind kind) =>
            kind == GearKind.FireRounds ? "AmmoTinFire" : kind == GearKind.BlastRounds ? "AmmoTinBlast" : kind == GearKind.PierceRounds ? "AmmoTinPierce" : kind.ToString();
        private static string GearFolder(GearKind kind) => WeaponAssetImport.Weapons + "/Gear_" + ModelOf(kind) + "/";
        private static string GearModel(GearKind kind) => GearFolder(kind) + "MS_Gear_" + ModelOf(kind) + ".fbx";

        /// <summary>The root stands on the ground in the middle under it.</summary>
        private static GameObject Thing(string name, GameObject model, Material skin, Quaternion turn)
        {
            var root = new GameObject(name) { layer = GameLayers.Interactable };
            Transform visual = Child(root.transform, "Visual");
            Material glow = PickupArtBuilder.GlowMaterial();
            Bounds bounds = default;
            var lods = new List<LOD>();
            for (int level = 0; level < LodHeights.Length; level++)
            {
                string suffix = "_LOD" + level;
                Transform[] parts = model.transform.Cast<Transform>().Where(part => part.name.EndsWith(suffix) && part.GetComponent<MeshFilter>() != null && !part.name.StartsWith("Shell")).ToArray();
                if (parts.Length == 0) continue;
                Transform host = Child(visual, "LOD" + level);
                var shown = new List<Renderer>();
                foreach (Transform part in parts)
                {
                    Mesh mesh = part.GetComponent<MeshFilter>().sharedMesh;
                    shown.Add(Copy(host, part.name, part, mesh, skin));
                    // Far away the rim would be thinner than a pixel.
                    if (level < LodHeights.Length - 1) shown.Add(Copy(host, LootArtAsset.GlowName + " " + part.name, part, mesh, glow));
                }
                lods.Add(new LOD(LodHeights[level], shown.ToArray()));
            }
            visual.localRotation = turn;
            foreach (MeshRenderer part in visual.GetComponentsInChildren<MeshRenderer>())
                if (bounds.size == Vector3.zero) bounds = part.bounds;
                else bounds.Encapsulate(part.bounds);
            visual.localPosition = new Vector3(-bounds.center.x, -bounds.min.y, -bounds.center.z);
            if (lods.Count > 1)
            {
                // What takes over last stays until the thing is too small to see.
                lods[lods.Count - 1] = new LOD(LodHeights[LodHeights.Length - 1], lods[lods.Count - 1].renderers);
                var group = visual.gameObject.AddComponent<LODGroup>();
                group.SetLODs(lods.ToArray());
                group.RecalculateBounds();
            }
            return Save(root);
        }

        /// <summary>The arrow or shell of a weapon, by itself around its own middle.</summary>
        private static GameObject Part(string name, WeaponId weapon)
        {
            if (!WeaponArtBuilder.HasModel(weapon)) return null;
            string folder = WeaponAssetImport.Weapons + "/Weapon_" + weapon + "/";
            Transform part = BuildPaths.Load<GameObject>(folder + "MS_Weapon_" + weapon + ".fbx").transform.Cast<Transform>().First(node => node.name.StartsWith("Magazine_LOD1"));
            var root = new GameObject(name) { layer = GameLayers.Interactable };
            MeshRenderer body = Copy(root.transform, "Body", part, part.GetComponent<MeshFilter>().sharedMesh, WeaponArtBuilder.SaveMaterial(folder, "Weapon_" + weapon));
            body.transform.position -= body.bounds.center;
            return Save(root);
        }

        /// <summary>A striped tarpaulin as every market stall in the country has one, not quite flat.</summary>
        private static GameObject Mat(string name, float width, float depth, int across, int along)
        {
            string path = Mats + "MS_Loot_" + name + ".asset";
            var points = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            for (int z = 0; z <= along; z++)
            for (int x = 0; x <= across; x++)
            {
                float u = x / (float)across, v = z / (float)along, px = (u - 0.5f) * width, pz = (v - 0.5f) * depth;
                float folds = Mathf.PerlinNoise(px * 2.3f + 11f, pz * 6.1f + 3f) * 0.55f + Mathf.PerlinNoise(px * 7.7f + 5f, pz * 3.4f + 9f) * 0.45f;
                float rim = Mathf.Min(Mathf.Min(u, 1f - u) * width, Mathf.Min(v, 1f - v) * depth);
                // The corners and edges curl up a finger's breadth, and no edge is quite straight.
                float curl = Mathf.Clamp01(1f - rim / 0.09f) * Mathf.PerlinNoise(px * 3f + 31f, pz * 3f + 17f) * 0.02f;
                float wave = Mathf.Clamp01(1f - rim / 0.2f) * 0.018f;
                points.Add(new Vector3(px + (Mathf.PerlinNoise(pz * 4f, 2f) - 0.5f) * wave, 0.004f + Mathf.Pow(folds, 3f) * 0.016f + curl, pz + (Mathf.PerlinNoise(px * 4f, 8f) - 0.5f) * wave));
                uvs.Add(new Vector2(px, pz) / ClothTile);
                if (x == across || z == along) continue;
                int a = z * (across + 1) + x, b = a + across + 1;
                triangles.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
            }
            var mesh = new Mesh { name = "MS_Loot_" + name, vertices = points.ToArray(), uv = uvs.ToArray(), triangles = triangles.ToArray() };
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (old == null) AssetDatabase.CreateAsset(mesh, path);
            else
            {
                EditorUtility.CopySerialized(mesh, old);
                Object.DestroyImmediate(mesh);
                mesh = old;
            }
            var root = new GameObject("PF_Loot_" + name) { layer = GameLayers.Interactable };
            root.AddComponent<MeshFilter>().sharedMesh = mesh;
            var body = root.AddComponent<MeshRenderer>();
            Material cloth = WeaponArtBuilder.SaveMaterial(Mats, "Loot_Mat");
            cloth.SetFloat("_Cull", (float)CullMode.Off);
            body.sharedMaterial = cloth;
            body.shadowCastingMode = ShadowCastingMode.Off;
            return Save(root);
        }

        private static MeshRenderer Copy(Transform parent, string name, Transform pose, Mesh mesh, Material material)
        {
            Transform part = Child(parent, name);
            part.SetPositionAndRotation(pose.position, pose.rotation);
            part.localScale = pose.lossyScale;
            part.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = part.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            if (material.renderQueue >= (int)RenderQueue.Transparent) renderer.shadowCastingMode = ShadowCastingMode.Off;
            return renderer;
        }

        private static Transform Child(Transform parent, string name)
        {
            Transform child = new GameObject(name) { layer = parent.gameObject.layer }.transform;
            child.SetParent(parent, false);
            return child;
        }

        private static GameObject Save(GameObject root)
        {
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, Prefabs + "/" + root.name + ".prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }
    }
}
