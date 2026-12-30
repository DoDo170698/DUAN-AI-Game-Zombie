using System;
using System.Linq;
using GameZombie.Client;
using UnityEditor;
using UnityEngine;

namespace GameZombie.Editor
{
    /// <summary>
    /// Puts the hats and masks into ZA_[Body].asset, in the space of the body's own mesh, so they follow the head bone of the
    /// palette and need neither a skeleton nor a scene reference of their own. The bags and aprons go the same way with up to three
    /// bones per vertex; one whose files are not in the project is left out.
    /// </summary>
    internal static class ZombieHeadwearBuilder
    {
        public const string Folder = ZombieAssetImport.Bodies + "/Headwear";
        public const string MaterialPath = Folder + "/M_Zombie_Headwear.mat";
        public const string CarriedMaterialPath = Folder + "/M_Zombie_Carried.mat", CarriedMaps = Folder + "/T_Zombie_Carried_";
        private const string HeadBone = "Bip01 Head";

        public static void Build()
        {
            Material material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath), carried = AssetDatabase.LoadAssetAtPath<Material>(CarriedMaterialPath);
            foreach (string body in ZombieAnimBaker.BodyNames)
            {
                var asset = BuildPaths.Load<ZombieAnimationAsset>(ZombieAnimBaker.AssetPath(body));
                int bone = Array.IndexOf(asset.BoneNames, HeadBone);
                if (bone < 0) throw new InvalidOperationException(body + " has no " + HeadBone + ".");
                (Mesh _, Matrix4x4 bodyBind) = Skin(ZombieAssetImport.Bodies + "/" + body + "/MS_" + body + ".fbx", "_LOD0");
                var meshes = new Mesh[ZombieHeadwears.MeshNames.Length * ZombieHeadwears.LodCount];
                for (int i = 0; i < meshes.Length; i++)
                {
                    string name = "MS_Headwear_" + ZombieHeadwears.MeshNames[i / ZombieHeadwears.LodCount] + "_" + body, lod = "_LOD" + i % ZombieHeadwears.LodCount;
                    bool onHead = i / ZombieHeadwears.LodCount < ZombieHeadwears.HeadPieces;
                    if (!onHead && AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "/" + name + ".fbx") == null)
                    {
                        if (lod == "_LOD0") Debug.LogWarning(name + ".fbx is not in the project; no zombie carries it.");
                        continue;
                    }
                    (Mesh source, Matrix4x4 bind) = Skin(Folder + "/" + name + ".fbx", lod);
                    meshes[i] = Save(asset, name + lod, source, bodyBind.inverse * bind, bone, onHead ? null : BonesOf(Folder + "/" + name + ".fbx", lod, asset.BoneNames));
                }
                asset.WriteHeadwear(meshes, material, carried);
                EditorUtility.SetDirty(asset);
            }
            AssetDatabase.SaveAssets();
        }

        private static (Mesh Mesh, Matrix4x4 HeadBind) Skin(string path, string ending)
        {
            SkinnedMeshRenderer skin = BuildPaths.Load<GameObject>(path).GetComponentsInChildren<SkinnedMeshRenderer>(true).Single(r => r.name.EndsWith(ending));
            int head = Array.FindIndex(skin.bones, bone => bone.name == HeadBone);
            return (skin.sharedMesh, skin.sharedMesh.bindposes[head]);
        }

        /// <summary>Place in the palette of every bone the piece is skinned to.</summary>
        private static int[] BonesOf(string path, string ending, string[] palette)
        {
            SkinnedMeshRenderer skin = BuildPaths.Load<GameObject>(path).GetComponentsInChildren<SkinnedMeshRenderer>(true).Single(r => r.name.EndsWith(ending));
            return Array.ConvertAll(skin.bones, bone => Array.IndexOf(palette, bone.name));
        }

        /// <summary>places: for a piece that bends with the body, see <see cref="BonesOf"/>; otherwise all of it hangs on `bone`.</summary>
        private static Mesh Save(ZombieAnimationAsset owner, string name, Mesh source, Matrix4x4 toBody, int bone, int[] places)
        {
            Mesh mesh = AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GetAssetPath(owner)).OfType<Mesh>().FirstOrDefault(m => m.name == name);
            if (mesh == null)
            {
                mesh = new Mesh { name = name };
                AssetDatabase.AddObjectToAsset(mesh, owner);
            }
            mesh.Clear();
            Vector3[] vertices = source.vertices;
            mesh.vertices = Array.ConvertAll(vertices, toBody.MultiplyPoint3x4);
            mesh.normals = Array.ConvertAll(source.normals, n => toBody.MultiplyVector(n).normalized);
            mesh.tangents = Array.ConvertAll(source.tangents, t => { Vector3 d = toBody.MultiplyVector(t).normalized; return new Vector4(d.x, d.y, d.z, t.w); });
            mesh.uv = source.uv;
            var bones = new Vector4[vertices.Length];
            var weights = new Vector4[vertices.Length];
            BoneWeight[] skin = places != null ? source.boneWeights : null;
            for (int i = 0; i < bones.Length; i++)
            {
                bones[i] = new Vector4(bone, 0f, 0f, 0f);
                weights[i] = new Vector4(1f, 0f, 0f, 0f);
                if (skin == null) continue;
                BoneWeight w = skin[i];
                if (w.weight3 > 0f || places[w.boneIndex0] < 0 || places[w.boneIndex1] < 0 || places[w.boneIndex2] < 0) throw new InvalidOperationException(name + " hangs on more than three bones or on one the zombies do not have.");
                float sum = w.weight0 + w.weight1 + w.weight2;
                // The second place stays free, ZombieRenderer needs it.
                bones[i] = new Vector4(places[w.boneIndex0], 0f, places[w.boneIndex1], places[w.boneIndex2]);
                weights[i] = new Vector4(w.weight0 / sum, 0f, w.weight1 / sum, w.weight2 / sum);
            }
            mesh.SetUVs(2, bones);
            mesh.SetUVs(3, weights);
            mesh.triangles = source.triangles;
            mesh.bounds = new Bounds(new Vector3(0f, 0.9f, 0f), new Vector3(3f, 2.4f, 3f));
            mesh.UploadMeshData(false);
            EditorUtility.SetDirty(mesh);
            return mesh;
        }
    }
}
