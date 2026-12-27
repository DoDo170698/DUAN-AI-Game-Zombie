using System.Linq;
using GameZombie.Client;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace GameZombie.Tests
{
    /// <summary>The first-person prefabs keep the promises that code and budgets rely on.</summary>
    public sealed class ViewModelTests
    {
        private const string Folder = "Assets/GameZombie/Prefabs/PF_ViewModel_";

        [TestCase("Pistol")]
        [TestCase("Rifle")]
        [TestCase("Shotgun")]
        [TestCase("Smg")]
        [TestCase("Machete")]
        public void GunHasSocketsHandsAndStaysInBudget(string weapon)
        {
            var view = new GameObject("View").transform;
            GameObject gun = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Folder + weapon + ".prefab"), view);
            try
            {
                Assert.That(gun.transform.Find(WeaponViewModel.MuzzleSocket), Is.Not.Null);
                Assert.That(gun.transform.Find(WeaponViewModel.EjectSocket), Is.Not.Null);
                Assert.That(gun.GetComponentsInChildren<Renderer>(true).All(r => r.shadowCastingMode == ShadowCastingMode.Off));
                Assert.That(gun.GetComponentsInChildren<Collider>(true), Is.Empty);

                long triangles = gun.GetComponentsInChildren<MeshFilter>(true).Sum(f => Triangles(f.sharedMesh))
                                 + gun.GetComponentsInChildren<SkinnedMeshRenderer>(true).Sum(s => Triangles(s.sharedMesh));
                Assert.That(triangles, Is.InRange(9000, 45000));

                var rig = gun.GetComponent<ViewModelRig>();
                rig.Apply(ViewModelPose.At(rig.AimPosition, rig.AimRotation), view);
                if (!rig.OneHanded)
                {
                    Assert.That(Mathf.Abs(rig.Muzzle.position.x), Is.LessThan(0.01f), "An aimed barrel lies under the middle of the screen.");
                    Assert.That(rig.Muzzle.position.y, Is.InRange(-0.08f, 0f), "An aimed barrel lies just below the line of sight.");
                }
                foreach (Transform bone in gun.GetComponentsInChildren<Transform>())
                    Assert.That(float.IsNaN(bone.position.x) || float.IsNaN(bone.rotation.x), Is.False, bone.name);
            }
            finally
            {
                Object.DestroyImmediate(view.gameObject);
            }
        }

        private static long Triangles(Mesh mesh)
        {
            long count = 0;
            for (int i = 0; i < mesh.subMeshCount; i++) count += mesh.GetIndexCount(i) / 3;
            return count;
        }
    }
}
