using System;
using System.Linq;
using GameZombie.Client;
using GameZombie.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace GameZombie.Tests
{
    public class ZombieHeadwearTests
    {
        private const string Bodies = "Assets/GameZombie/Art/Characters/Zombies";

        [Test]
        public void SharesAreStableAndEveryBodyHasEveryPiece()
        {
            const int count = 100000;
            var seen = new int[Enum.GetValues(typeof(ZombieHeadwear)).Length];
            for (int i = 0; i < count; i++)
            {
                uint seed = ZombieAnimator.SeedOf(i % 150, (ushort)(i / 150));
                ZombieHeadwear worn = ZombieAnimator.HeadwearOf(seed);
                Assert.AreEqual(worn, ZombieAnimator.HeadwearOf(seed));
                seen[(int)worn]++;
            }
            float Share(params ZombieHeadwear[] items) => items.Sum(item => seen[(int)item]) * 100f / count;
            Assert.AreEqual(0f, Share(ZombieHeadwear.HelmetRed, ZombieHeadwear.HelmetBlue, ZombieHeadwear.HelmetBlack), "Helmets are for the special zombie.");
            Assert.AreEqual(12f, Share(ZombieHeadwear.NonLa), 0.7f);
            Assert.AreEqual(10f, Share(ZombieHeadwear.BucketHat), 0.7f);
            Assert.AreEqual(12f, Share(ZombieHeadwear.Mask), 0.7f);

            Assert.AreEqual(4, ZombieAnimBaker.BodyNames.Length);
            foreach (string body in ZombieAnimBaker.BodyNames)
            {
                var asset = AssetDatabase.LoadAssetAtPath<ZombieAnimationAsset>(ZombieAnimBaker.AssetPath(body));
                Assert.IsNotNull(asset.HeadwearMaterial, body);
                Assert.AreEqual(ZombieHeadwears.MeshNames.Length * ZombieHeadwears.LodCount, asset.Headwear.Length, body);
                Bounds skull = new Bounds(new Vector3(0f, 1.66f, 0f), new Vector3(0.7f, 0.5f, 0.7f));
                foreach (Mesh mesh in asset.Headwear)
                {
                    Assert.IsNotNull(mesh, body);
                    StringAssert.EndsWith(body + "_LOD" + Array.IndexOf(asset.Headwear, mesh) % ZombieHeadwears.LodCount, mesh.name);
                    // Rest pose in metres, so a wrong bind pose shows as a hat on the floor or a giant one.
                    Matrix4x4 bone = Rest(body);
                    foreach (Vector3 v in mesh.vertices) Assert.IsTrue(skull.Contains(bone.MultiplyPoint3x4(v)), mesh.name + " is not on the head: " + bone.MultiplyPoint3x4(v));
                }
            }
        }

        /// <summary>From the space of the body mesh to the standing body.</summary>
        private static Matrix4x4 Rest(string body)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(Bodies + "/" + body + "/MS_" + body + ".fbx");
            SkinnedMeshRenderer skin = model.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single(r => r.name.EndsWith("_LOD0"));
            int head = Array.FindIndex(skin.bones, bone => bone.name == "Bip01 Head");
            return skin.bones[head].localToWorldMatrix * skin.sharedMesh.bindposes[head];
        }
    }
}
