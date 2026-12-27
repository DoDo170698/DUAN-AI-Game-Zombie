using System.Collections.Generic;
using System.Linq;
using GameZombie.Host;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;

namespace GameZombie.Tests
{
    /// <summary>The level a match gets from a scene with three places for every door.</summary>
    public class StageCompositionTests
    {
        private readonly List<GameObject> _made = new List<GameObject>();
        private LevelDefinition _level;

        private GameObject Make(string name)
        {
            var made = new GameObject(name);
            _made.Add(made);
            return made;
        }

        private DoorSpot[] Places(string name, float z, int gate) => Enumerable.Range(0, 3).Select(i =>
        {
            GameObject shut = Make(name + i);
            shut.SetActive(false);
            var at = new Vector3(20f * (i - 1), 1.5f, z);
            return new DoorSpot { Gate = new GateDef { Id = gate, Center = at, SwitchPosition = at + Vector3.back, Size = new Vector3(4f, 3f, 0.2f) }, Shut = shut, Route = new[] { new RouteNode { Position = new Vector3(at.x, 0f, z) } } };
        }).ToArray();

        [SetUp]
        public void SetUp()
        {
            _level = Make("Level").AddComponent<LevelDefinition>();
            _level.SurvivorSpawns = new SpawnPose[6];
            _level.Route = new[] { new RouteNode { Position = Vector3.forward } };
            _level.OutOfFirst = Places("a", 60f, 0);
            _level.IntoSecond = Places("b", 68f, -1);
            _level.OutOfSecond = Places("c", 128f, -1);
            _level.BreakerPosition = new Vector3(8f, 1.2f, 135f);
            _level.SafeDoor = new GateDef { Id = 1, SwitchPosition = new Vector3(1f, 1.2f, 136.4f), Center = new Vector3(0f, 1f, 136f), Size = new Vector3(2f, 2f, 0.2f) };
            _level.SafeRoom = new Bounds(new Vector3(0f, 1.5f, 142f), new Vector3(12f, 4f, 12f));
            _level.RoadCards = new[] { new Vector3(-3f, 1f, 141f), new Vector3(-3f, 1f, 143f) };
            _level.Gates = new[] { _level.OutOfFirst[1].Gate, _level.SafeDoor };
            _level.RegionAnchors = new[] { Vector3.zero, new Vector3(0f, 0f, 70f), new Vector3(0f, 0f, 142f) };
            _level.GatePanels = _level.Gates.Select((_, i) => Make("panel " + i).AddComponent<BoxCollider>().transform).ToArray();
            _level.GateBlockers = _level.Gates.Select((_, i) => (Collider)Make("blocker " + i).AddComponent<BoxCollider>()).ToArray();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject made in _made) Object.DestroyImmediate(made);
            _made.Clear();
        }

        [Test]
        public void EverySetOfDoorsMakesALevel()
        {
            for (int set = 0; set < 27; set++)
            {
                int a = set % 3, b = set / 3 % 3, c = set / 9;
                var doors = (byte)(a | b << 2 | c << 4);
                LevelData level = _level.ToLevelData(doors);
                var errors = new List<string>();
                LevelValidator.Validate(level, errors);
                Assert.IsEmpty(errors);
                Assert.AreEqual(20f * (a - 1), level.Gates[0].Center.x);
                CollectionAssert.AreEqual(new[] { 1f, 60f, 68f, 128f, 142f }, level.Route.Select(node => node.Position.z));
                CollectionAssert.AreEqual(new[] { a, b, c }, level.Route.Skip(1).Take(3).Select(node => Mathf.RoundToInt(node.Position.x / 20f) + 1));
                Assert.AreEqual((1, _level.BreakerPosition, true), (level.Exit.GateId, level.Exit.Breaker, level.Exit.Exists));
                GameObject[] shut = _level.ShutPlaces(doors);
                Assert.AreEqual(6, shut.Distinct().Count());
                Assert.IsFalse(shut.Contains(_level.OutOfFirst[a].Shut) || shut.Contains(_level.IntoSecond[b].Shut) || shut.Contains(_level.OutOfSecond[c].Shut));
            }
        }

        [Test]
        public void TheGateGoesToTheChosenPlaceAndOpensThere()
        {
            LevelData level = _level.ToLevelData(2);
            var gates = new GateWorld(_level, level.Gates, new NavMeshQuery());
            gates.Apply(new GateState { Id = 0, Mode = GateMode.Closed });
            Assert.AreEqual(new Vector3(20f, 1.5f, 60f), _level.GatePanels[0].position);
            Assert.AreEqual(new Vector3(20f, 1.5f, 60f), _level.GateBlockers[0].transform.position);
            var panel = _level.GatePanels[0].GetComponent<Collider>();
            Assert.IsTrue(panel.enabled);
            gates.Apply(new GateState { Id = 0, Mode = GateMode.Open, Progress = 1f });
            Assert.IsFalse(_level.GateBlockers[0].enabled, "at once, while the panel still slides");
            Assert.IsFalse(panel.enabled, "a match that is stepped without pictures must not wait for the slide");
            Assert.AreEqual(1.5f, _level.GatePanels[0].position.y);
            gates.Slide(GateWorld.SlideSeconds * 0.5f);
            Assert.AreEqual(3f, _level.GatePanels[0].position.y, 0.001f);
            gates.Slide(1f);
            Assert.AreEqual(new Vector3(20f, 4.5f, 60f), _level.GatePanels[0].position);
            gates.Apply(new GateState { Id = 0, Mode = GateMode.Closed });
            Assert.IsTrue(panel.enabled);
        }

        [Test]
        public void ALevelOfItsOwnStaysAsItWasBuilt()
        {
            _level.OutOfFirst = _level.IntoSecond = _level.OutOfSecond = new DoorSpot[0];
            LevelData level = _level.ToLevelData();
            Assert.AreEqual((1, 2, false, 0), (level.Route.Count, level.Gates.Count, level.Exit.Exists, _level.ShutPlaces(LevelDefinition.MiddleDoors).Length));
        }
    }
}
