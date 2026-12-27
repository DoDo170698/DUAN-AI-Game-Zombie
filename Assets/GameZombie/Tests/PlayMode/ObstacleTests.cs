using System.Collections;
using System.Collections.Generic;
using GameZombie.Host;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.TestTools;

namespace GameZombie.Tests
{
    /// <summary>RT-10: the obstacles of a match stand in the way of paths before its first step. Needs no scene.</summary>
    public class ObstacleTests
    {
        private static readonly Vector3 Place = new Vector3(3000f, 0f, 0f);
        private readonly List<GameObject> _groups = new List<GameObject>();
        private readonly Vector3[] _corners = new Vector3[16];
        private NavMeshDataInstance _instance;

        [SetUp]
        public void Build()
        {
            var floor = new NavMeshBuildSource { shape = NavMeshBuildSourceShape.Box, size = new Vector3(12f, 1f, 30f), transform = Matrix4x4.Translate(Place + Vector3.down * 0.5f) };
            NavMeshData data = NavMeshBuilder.BuildNavMeshData(NavMesh.GetSettingsByIndex(0), new List<NavMeshBuildSource> { floor },
                new Bounds(Place, new Vector3(20f, 10f, 40f)), Vector3.zero, Quaternion.identity);
            _instance = NavMesh.AddNavMeshData(data);
            // Each set leaves a way on the other side.
            foreach (float side in new[] { -2f, 2f })
            {
                var group = new GameObject("Obstacles " + side);
                group.SetActive(false);
                var box = new GameObject("Crate", typeof(BoxCollider), typeof(NavMeshObstacle));
                box.transform.SetParent(group.transform);
                box.transform.position = Place + new Vector3(side, 1f, 0f);
                box.GetComponent<BoxCollider>().size = box.GetComponent<NavMeshObstacle>().size = new Vector3(8f, 2f, 1f);
                _groups.Add(group);
            }
        }

        [TearDown]
        public void Remove()
        {
            _instance.Remove();
            foreach (GameObject group in _groups) Object.Destroy(group);
            _groups.Clear();
        }

        /// <summary>Where the way from one end of the floor to the other crosses the middle.</summary>
        private float Crossing(NavMeshQuery nav)
        {
            Assert.IsTrue(nav.TryPath(Place + Vector3.back * 10f, Place + Vector3.forward * 10f, _corners, out int count, out bool complete) && complete);
            for (int i = 1; i < count; i++)
                if (_corners[i - 1].z <= Place.z && _corners[i].z >= Place.z)
                    return Mathf.Lerp(_corners[i - 1].x, _corners[i].x, Mathf.InverseLerp(_corners[i - 1].z, _corners[i].z, Place.z)) - Place.x;
            return float.NaN;
        }

        [UnityTest]
        public IEnumerator RT10_OnlyTheChosenSetStandsAndCutsTheNavMeshBeforeTheMatchRuns()
        {
            var nav = new NavMeshQuery();
            var world = new ObstacleWorld(_groups.ToArray());
            for (int chosen = 0; chosen < 2; chosen++)
            {
                world.Show(chosen);
                Assert.AreEqual((chosen == 0, chosen == 1), (_groups[0].activeSelf, _groups[1].activeSelf));
                yield return UntilReady(world);
                float crossing = Crossing(nav);
                Assert.That(crossing, chosen == 0 ? Is.InRange(2f, 6f) : Is.InRange(-6f, -2f));
            }
            world.Show(-1);
            Assert.IsFalse(_groups[0].activeSelf || _groups[1].activeSelf);
            yield return UntilReady(world);
            Assert.That(Crossing(nav), Is.InRange(-0.1f, 0.1f), "The holes close again.");
        }

        private static IEnumerator UntilReady(ObstacleWorld world)
        {
            for (int frames = 0; !world.Ready(); frames++)
            {
                Assert.Less(frames, 30, "Holes come and go within a few frames.");
                yield return null;
            }
        }
    }
}
