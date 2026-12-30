using System.Collections.Generic;
using System.Linq;
using GameZombie.Editor;
using GameZombie.Host;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace GameZombie.Tests
{
    /// <summary>The built stages of a run: every set of doors and every group of obstacles leaves a way to the end.</summary>
    [TestFixture("Stage_P01_P02"), TestFixture("Stage_P02_P01"), TestFixture("Stage_P04_P02"), TestFixture("Stage_P01_P05"), TestFixture("Stage_P06_P02"), TestFixture("Stage_P04_P06"), TestFixture("Stage_P05_P04"), TestFixture("Stage_P05_P01"), TestFixture("Stage_P02_P07"), TestFixture("Stage_P05_P07"), TestFixture("Stage_P03")]
    public class StageTests
    {
        private readonly string _scene;
        private LevelDefinition _level;

        public StageTests(string scene) => _scene = scene;

        private bool IsLast => _scene == "Stage_P03";

        [OneTimeSetUp]
        public void Open()
        {
            EditorSceneManager.OpenScene("Assets/GameZombie/Scenes/" + _scene + ".unity", OpenSceneMode.Single);
            _level = Object.FindAnyObjectByType<LevelDefinition>();
        }

        [OneTimeTearDown] public void Close() => EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        [Test]
        public void EveryWayThroughCanBeWalked()
        {
            List<string> problems = LevelRogueCheck.Stage(_level, out string lengths);
            Assert.IsEmpty(problems, lengths);
        }

        [Test]
        public void NothingWaitsAtTheStart() =>
            LevelRogueTests.NothingWaitsAtTheStart(_level, AssetDatabase.LoadAssetAtPath<MatchConfigAsset>(ConfigBuilder.MatchAsset).CreateMatchConfig());

        [Test]
        public void SignsCanBeReadAndNothingFloats() => Assert.IsEmpty(StageTidy.Problems(_level.transform));

        [Test]
        public void ThePicturesMovedAndTheBoxesDidNot()
        {
            foreach (LevelFurniture.Item item in MoreStages.For("Assets/GameZombie/Scenes/" + _scene + ".unity").Level.Furniture.Where(item => item.Piece == "Motorbike_Fallen"))
                Assert.IsTrue(_level.transform.Find("Collision").GetComponentsInChildren<BoxCollider>().Any(box => box.name == "Prop Motorbike_Fallen"
                    && Mathf.Abs(box.transform.position.x - item.Position.x) < 0.01f && Mathf.Abs(box.transform.position.z - item.Position.z) < 0.01f), "No box at " + item.Position);
        }

        [Test]
        public void ThreePlacesForEveryDoor()
        {
            DoorSpot[][] rows = { _level.OutOfFirst, _level.IntoSecond, _level.OutOfSecond };
            foreach (DoorSpot[] row in rows)
            {
                Assert.AreEqual(IsLast ? 0 : 3, row.Length);
                foreach (DoorSpot spot in row)
                {
                    Assert.IsFalse(spot.Shut.activeSelf, spot.Shut.name + " is on in the saved scene.");
                    Assert.IsNotEmpty(spot.Route);
                }
                for (int i = 1; i < row.Length; i++) Assert.Greater(row[i].Gate.Center.x, row[i - 1].Gate.Center.x, "West comes first.");
            }
            Assert.AreEqual(_level.Gates.Length, _level.GatePanels.Length);
            Assert.AreEqual(_level.Gates.Length + 1, _level.RegionAnchors.Length);
        }

        [Test]
        public void TheTeamStartsInTheSouthRoom()
        {
            Assert.AreEqual(6, _level.SurvivorSpawns.Length);
            Assert.IsTrue(_level.SurvivorSpawns.All(s => s.Position.z < 0f && s.Position.z > -12f && Mathf.Abs(s.Position.x) < 6f));
            if (IsLast) return;
            Assert.AreEqual(2, _level.RoadCards.Length);
            Assert.IsTrue(_level.RoadCards.All(_level.SafeRoom.Contains));
            Assert.IsTrue(_level.SurvivorSpawns.All(s => _level.SafeRoom.Contains(s.Position + Vector3.forward * 148f)), "The north room is the south room, 148 m on.");
        }
    }
}
