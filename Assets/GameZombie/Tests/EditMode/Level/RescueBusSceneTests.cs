using System.Collections.Generic;
using System.Linq;
using GameZombie.Client;
using GameZombie.Editor;
using GameZombie.Host;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

namespace GameZombie.Tests
{
    /// <summary>The rescue coach in the two built levels it was made for: whoever moves the north wall of the station hears of it here.</summary>
    [TestFixture("Stage_P03"), TestFixture("Level_M1")]
    public class RescueBusSceneTests
    {
        private readonly string _scene;
        private Vector3 _zone;
        private GameObject _prefab;

        public RescueBusSceneTests(string scene) => _scene = scene;

        [SetUp]
        public void Open()
        {
            EditorSceneManager.OpenScene("Assets/GameZombie/Scenes/" + _scene + ".unity", OpenSceneMode.Single);
            _zone = Object.FindAnyObjectByType<LevelDefinition>().RescueZoneCenter;
            _prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RescueBusBuilder.Prefab);
            Physics.SyncTransforms();
        }

        [OneTimeTearDown] public void Close() => EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        [Test]
        public void TheGateTakesTwoPiecesOfTheWallAndLeavesItSolid()
        {
            int before = Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude).Length;
            Assert.IsTrue(RescueBus.TakeWall(_zone));
            Assert.Less(Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude).Length, before);
            for (float x = RescueBusTrack.GateWest + 0.3f; x < RescueBusTrack.GateEast; x += 0.4f)
            {
                Vector3 eye = _zone + new Vector3(x, 2.4f, 6f);
                Assert.IsTrue(Physics.Raycast(eye, Vector3.forward, out RaycastHit hit, 8f, GameLayers.WorldMask), "A hole in the wall at " + x);
                Assert.AreEqual(RescueBusTrack.Face, hit.point.z - _zone.z, 0.02f, "At " + x + ": " + hit.collider.name);
            }
        }

        [Test]
        public void NobodyCanWalkWhereItDrives()
        {
            Assert.IsTrue(NavMesh.SamplePosition(_zone, out _, 1f, NavMesh.AllAreas), "No floor to walk on in this scene.");
            for (float left = RescueBusTrack.Approach; left >= 0f; left -= 0.1f)
            {
                CoachPose pose = RescueBusTrack.Coming(left);
                for (float along = -RescueBusTrack.Tail; along <= RescueBusTrack.Nose; along += 1f)
                {
                    Vector3 point = _zone + pose.Position + RescueBusTrack.Heading(pose.Yaw) * along;
                    Assert.IsFalse(NavMesh.SamplePosition(point, out NavMeshHit hit, 0.3f, NavMesh.AllAreas), left + " s before the stop it drives over " + hit.position);
                    Assert.IsFalse(Physics.CheckSphere(point + Vector3.up * 1.6f, 1.2f, GameLayers.WorldMask) && along < RescueBusTrack.Nose - 1.5f, left + " s before the stop it hits something at " + point);
                }
            }
        }

        [Test]
        public void ItIsOnlyAPicture()
        {
            Assert.IsNotNull(_prefab, "Run GameZombie/Build All Content.");
            Assert.IsEmpty(_prefab.GetComponentsInChildren<Collider>(true));
            Assert.LessOrEqual(_prefab.GetComponentsInChildren<Light>(true).Length, 2);
            // A keyword that no other material has would mean new shader variants: half an hour more for every build.
            var known = new HashSet<string>(AssetDatabase.FindAssets("t:Material M_Env_", new[] { "Assets/GameZombie/Art/Materials/Environment" })
                .Select(id => AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(id))).Where(m => !m.name.StartsWith("M_Env_Coach")).Select(Keywords));
            foreach (Material material in _prefab.GetComponentsInChildren<MeshRenderer>(true).SelectMany(r => r.sharedMaterials).Distinct())
            {
                Assert.IsNotNull(material);
                Assert.IsTrue(known.Contains(Keywords(material)), material.name + ": " + Keywords(material));
            }
        }

        private static string Keywords(Material material) => material.shader.name + " " + string.Join(" ", material.shaderKeywords.OrderBy(k => k, System.StringComparer.Ordinal));
    }
}
