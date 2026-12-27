using System;
using System.Linq;
using GameZombie.Client;
using UnityEditor;
using UnityEngine;

namespace GameZombie.Editor
{
    /// <summary>
    /// Puts the hats and masks into ZA_[Body].asset, in the space of the body's own mesh, so they follow the head bone of the
    /// palette and need neither a skeleton nor a scene reference of their own.
    /// </summary>
    internal static class ZombieHeadwearBuilder
    {
        public const string Folder = ZombieAssetImport.Bodies + "/Headwear";
        public const string MaterialPath = Folder + "/M_Zombie_Headwear.mat";
        private const string HeadBone = "Bip01 Head";

        public static void Build()
        {
            Material material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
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
                    (Mesh source, Matrix4x4 bind) = Skin(Folder + "/" + name + ".fbx", lod);
                    meshes[i] = Save(asset, name + lod, source, bodyBind.inverse * bind, bone);
                }
                asset.WriteHeadwear(meshes, material);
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

        private static Mesh Save(ZombieAnimationAsset owner, string name, Mesh source, Matrix4x4 toBody, int bone)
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
            mesh.SetUVs(2, Enumerable.Repeat(new Vector4(bone, 0f, 0f, 0f), vertices.Length).ToArray());
            mesh.SetUVs(3, Enumerable.Repeat(new Vector4(1f, 0f, 0f, 0f), vertices.Length).ToArray());
            mesh.triangles = source.triangles;
            mesh.bounds = new Bounds(new Vector3(0f, 0.9f, 0f), new Vector3(3f, 2.4f, 3f));
            mesh.UploadMeshData(false);
            EditorUtility.SetDirty(mesh);
            return mesh;
        }
    }
}
