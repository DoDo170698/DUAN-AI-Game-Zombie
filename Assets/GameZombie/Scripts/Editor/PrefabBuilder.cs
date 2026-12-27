using GameZombie.Client;
using GameZombie.Host;
using GameZombie.Sim;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEngine;

namespace GameZombie.Editor
{
    /// <summary>Everything visible sits in a child named Visual, so art can replace it; code finds sockets by name.</summary>
    public static class PrefabBuilder
    {
        public const string Survivor = BuildPaths.Prefabs + "/PF_Survivor.prefab";
        public const string Gate = BuildPaths.Prefabs + "/PF_Gate.prefab";
        public const string Medkit = BuildPaths.Prefabs + "/PF_Pickup_Medkit.prefab";
        public const string AmmoBox = BuildPaths.Prefabs + "/PF_Pickup_Ammo.prefab";
        /// <summary>In the order of WeaponId.</summary>
        public static readonly string[] ViewModels =
        {
            BuildPaths.Prefabs + "/PF_ViewModel_Pistol.prefab", BuildPaths.Prefabs + "/PF_ViewModel_Rifle.prefab",
            BuildPaths.Prefabs + "/PF_ViewModel_Shotgun.prefab", BuildPaths.Prefabs + "/PF_ViewModel_Smg.prefab", BuildPaths.Prefabs + "/PF_ViewModel_Machete.prefab"
        };
        /// <summary>Width and height of PF_Gate; a wider gate is scaled.</summary>
        public static readonly Vector2 GateSize = new Vector2(4f, 3f);

        public static void Build()
        {
            BuildPaths.EnsureFolder(BuildPaths.Prefabs);
            BuildSurvivor();
            BuildGate();
            PickupArtBuilder.Build("Medkit", Medkit);
            PickupArtBuilder.Build("Ammo", AmmoBox);
            for (int i = 0; i < ViewModels.Length; i++) WeaponArtBuilder.BuildViewModel((WeaponId)i, ViewModels[i]);
        }

        private static void BuildSurvivor()
        {
            var root = new GameObject("PF_Survivor") { layer = GameLayers.Survivor };
            root.AddComponent<CharacterController>();
            root.AddComponent<CharacterMotor>();
            var view = root.AddComponent<SurvivorView>();
            BuildPaths.Assign(view, "_bodies", SurvivorArtBuilder.Build());
            Save(root, Survivor);
        }

        private static void BuildGate()
        {
            var root = new GameObject("PF_Gate") { layer = GameLayers.World };
            root.AddComponent<BoxCollider>().size = new Vector3(GateSize.x, GateSize.y, 0.2f);
            // The ground under a gate is baked; whether it may be crossed is decided by the NavMesh area.
            root.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
            Transform visual = Child(root.transform, "Visual", Vector3.zero);
            Part(visual, "Panel", Vector3.zero, new Vector3(GateSize.x, GateSize.y, 0.12f), "M_Gate");
            for (int i = 0; i < 6; i++)
                Part(visual, "Rib", new Vector3(0f, -1.25f + i * 0.5f, 0f), new Vector3(GateSize.x, 0.08f, 0.2f), "M_Gun");
            Save(root, Gate);
        }

        private static Transform Child(Transform parent, string name, Vector3 position)
        {
            Transform child = new GameObject(name) { layer = parent.gameObject.layer }.transform;
            child.SetParent(parent, false);
            child.localPosition = position;
            return child;
        }

        private static void Part(Transform parent, string name, Vector3 center, Vector3 size, string material)
        {
            GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = name;
            part.layer = parent.gameObject.layer;
            Object.DestroyImmediate(part.GetComponent<Collider>());
            part.transform.SetParent(parent, false);
            part.transform.localPosition = center;
            part.transform.localScale = size;
            part.GetComponent<MeshRenderer>().sharedMaterial = ArtBuilder.Material(material);
        }

        private static void Save(GameObject root, string path)
        {
            PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
        }
    }
}
