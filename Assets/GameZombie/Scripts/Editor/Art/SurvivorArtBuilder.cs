using System;
using System.Collections.Generic;
using System.Linq;
using GameZombie.Client;
using GameZombie.Host;
using GameZombie.Sim;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GameZombie.Editor
{
    /// <summary>
    /// The bodies of the six survivors: skeleton, four levels of detail, three guns with the hands closed on them. A person
    /// whose files are not in the project yet is played by one who is there.
    /// </summary>
    internal static class SurvivorArtBuilder
    {
        private const string Folder = ZombieAssetImport.Survivors + "/";
        // By survivor id; the names are in UiText.
        private static readonly string[] People = { "Worker", "Nurse", "Doctor", "Guard", "Vendor", "Mechanic" };
        // Share of the screen height below which the next mesh is good enough; the last one ends at about 250 m.
        private static readonly float[] Heights = { 0.24f, 0.1f, 0.04f, 0.006f };

        public static string PrefabPath(string person) => BuildPaths.Prefabs + "/PF_Body_" + person + ".prefab";
        private static string ModelPath(string person) => Folder + "Survivor_" + person + "/MS_Survivor_" + person + ".fbx";
        public static string[] Present => People.Where(person => AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath(person)) != null).ToArray();

        /// <summary>One body per survivor id.</summary>
        public static SurvivorBody[] Build()
        {
            BuildPaths.EnsureFolder(BuildPaths.Prefabs);
            SurvivorMotionAsset clips = SurvivorMotionBaker.Bake();
            string[] present = Present;
            if (present.Length == 0) throw new InvalidOperationException("No survivor body in " + Folder);
            foreach (string person in present) BuildBody(person, clips);
            var bodies = new SurvivorBody[People.Length];
            for (int id = 0; id < bodies.Length; id++)
            {
                string person = Array.IndexOf(present, People[id]) >= 0 ? People[id] : present[id % present.Length];
                if (person != People[id]) Debug.LogWarning("Survivor " + People[id] + " is not in the project yet; " + person + " stands in.");
                bodies[id] = BuildPaths.Load<GameObject>(PrefabPath(person)).GetComponent<SurvivorBody>();
            }
            return bodies;
        }

        private static void BuildBody(string person, SurvivorMotionAsset clips)
        {
            GameObject root = Object.Instantiate(BuildPaths.Load<GameObject>(ModelPath(person)));
            root.name = "PF_Body_" + person;
            var rig = new ZombieRig(root, ZombieRig.Rocketbox);
            var body = root.AddComponent<SurvivorBody>();
            body._clips = clips;
            body._joints = rig.Joints;
            body._straight = rig.Straight;
            body._legLength = rig.LegLength;
            body._ankleHeight = rig.Position(BodyJoint.LeftFoot).y;
            body._toeHeight = rig.Position(BodyJoint.LeftToes).y;

            SkinnedMeshRenderer[] skins = root.GetComponentsInChildren<SkinnedMeshRenderer>(true).OrderBy(skin => skin.name, StringComparer.Ordinal).ToArray();
            if (skins.Length != Heights.Length) throw new InvalidOperationException(person + " has " + skins.Length + " meshes, not " + Heights.Length + ".");
            body._stow = SurvivorGear.Stow(person);
            // The second part of every mesh is what the survivor carries.
            Material[] materials = skins.Any(skin => skin.sharedMesh.subMeshCount > 1) ? new[] { SaveMaterial(person), SaveMaterial(person, "_Gear") } : new[] { SaveMaterial(person) };
            foreach (SkinnedMeshRenderer skin in skins)
            {
                skin.sharedMaterials = materials.Take(skin.sharedMesh.subMeshCount).ToArray();
                skin.rootBone = rig.Joints[0];
                // Nothing measures the skin at run time: the box holds every pose, also the fallen one.
                skin.localBounds = new Bounds(Vector3.zero, Vector3.one * 2.4f);
                skin.updateWhenOffscreen = false;
            }

            body._gunSpace = new GameObject("Guns").transform;
            body._gunSpace.SetParent(root.transform, false);
            Transform[] bones = root.GetComponentsInChildren<Transform>(true);
            HandPoser right = Hand(bones, skins[0], "R"), left = Hand(bones, skins[0], "L");
            Transform[] fingers = right.Joints().Concat(left.Joints()).ToArray();
            Quaternion[] rest = Array.ConvertAll(fingers, finger => finger.localRotation);
            Quaternion rightWrist = right.Hand.localRotation, leftWrist = left.Hand.localRotation;
            body._guns = new ViewModelRig[ConfigValidator.WeaponCount];
            for (int weapon = 0; weapon < body._guns.Length; weapon++)
            {
                body._guns[weapon] = WeaponArtBuilder.BuildBodyGun((WeaponId)weapon, right, left);
                for (int i = 0; i < fingers.Length; i++) fingers[i].localRotation = rest[i];
                right.Hand.localRotation = rightWrist;
                left.Hand.localRotation = leftWrist;
            }
            foreach (ViewModelRig gun in body._guns)
            {
                gun.transform.SetParent(body._gunSpace, false);
                gun.gameObject.SetActive(false);
            }

            Renderer[] steel = body._gunSpace.GetComponentsInChildren<Renderer>(true);
            // The importer makes one from the names of the meshes, but without the guns.
            if (!root.TryGetComponent(out LODGroup group)) group = root.AddComponent<LODGroup>();
            group.SetLODs(skins.Select((skin, i) => new LOD(Heights[i], steel.Prepend(skin).ToArray())).ToArray());
            group.localReferencePoint = new Vector3(0f, 0.9f, 0f);
            group.size = 1.8f;
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true)) child.gameObject.layer = GameLayers.Survivor;
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath(person));
            Object.DestroyImmediate(root);
        }

        private static HandPoser Hand(Transform[] bones, SkinnedMeshRenderer skin, string side)
        {
            Transform Bone(string name) => Array.Find(bones, bone => bone.name == name) ?? throw new InvalidOperationException(skin.name + " has no bone " + name);
            Transform Joint(string name) => Bone("Bip01 " + side + " " + name);
            Transform hand = Joint("Hand");
            // Finger0 is the thumb.
            Transform[][] fingers = Array.ConvertAll(new[] { 1, 2, 3, 4, 0 }, f => new[] { Joint("Finger" + f), Joint("Finger" + f + "1"), Joint("Finger" + f + "2") });
            Vector3 knuckles = (fingers[1][0].position - hand.position).normalized, across = fingers[0][0].position - fingers[3][0].position;
            Vector3 palm = Vector3.Cross(knuckles, across).normalized;
            // The arms hang a little out from the body, palms towards it.
            if (palm.x * hand.position.x > 0f) palm = -palm;
            return new HandPoser(Joint("UpperArm"), Joint("Forearm"), Joint("Forearm"), hand, fingers, skin, knuckles, palm, Bone("Socket_Weapon_" + side).position);
        }

        private static Material SaveMaterial(string person, string part = "")
        {
            string folder = Folder + "Survivor_" + person + "/", name = "Survivor_" + person + part, path = folder + "M_" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            var shader = BuildPaths.Load<Shader>("Assets/GameZombie/Art/Shaders/Weapons/GZ_BodyLit.shader");
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            // One from before had the shader of URP; the maps have the same names.
            if (material.shader != shader) material.shader = shader;
            string color = folder + "T_" + name + "_BC.png";
            var surface = BuildPaths.Load<Texture2D>(folder + "T_" + name + "_MOS.png");
            material.SetTexture("_BaseMap", BuildPaths.Load<Texture2D>(color));
            material.SetTexture("_BumpMap", BuildPaths.Load<Texture2D>(folder + "T_" + name + "_N.png"));
            material.SetTexture("_MetallicGlossMap", surface);
            material.SetTexture("_OcclusionMap", surface);
            material.SetFloat("_Smoothness", 1f);
            material.SetFloat("_OcclusionStrength", 1f);
            material.EnableKeyword("_NORMALMAP");
            material.EnableKeyword("_METALLICSPECGLOSSMAP");
            material.EnableKeyword("_OCCLUSIONMAP");
            // Only bodies with hair cards have holes in the colour map.
            if (((TextureImporter)AssetImporter.GetAtPath(color)).DoesSourceTextureHaveAlpha())
            {
                material.SetFloat("_AlphaClip", 1f);
                material.SetFloat("_Cutoff", 0.4f);
                material.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Off);
                material.EnableKeyword("_ALPHATEST_ON");
                material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
            }
            EditorUtility.SetDirty(material);
            return material;
        }
    }
}
