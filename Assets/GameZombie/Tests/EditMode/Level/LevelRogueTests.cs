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
    /// <summary>RT-10 on the built scene: whatever the seed picks, Level_M1 can be finished.</summary>
    public class LevelRogueTests
    {
        private LevelDefinition _level;
        private MatchConfig _config;

        [OneTimeSetUp]
        public void Open()
        {
            EditorSceneManager.OpenScene("Assets/GameZombie/Scenes/Level_M1.unity", OpenSceneMode.Single);
            _level = Object.FindAnyObjectByType<LevelDefinition>();
            _config = AssetDatabase.LoadAssetAtPath<MatchConfigAsset>(ConfigBuilder.MatchAsset).CreateMatchConfig();
        }

        [OneTimeTearDown] public void Close() => EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        [TestCase(0), TestCase(1), TestCase(2)]
        public void EveryGroupOfObstaclesLeavesAWay(int group) => Assert.IsEmpty(LevelRogueCheck.Problems(_level, group));

        [TestCase(-1), TestCase(0), TestCase(1), TestCase(2)]
        public void TheLastFightHasItsPlace(int group) => Assert.IsEmpty(LevelRogueCheck.Arena(_level, group));

        [Test]
        public void EveryGroupChangesTheWay()
        {
            float plain = LevelRogueCheck.RouteLength(_level, -1);
            float[] lengths = Enumerable.Range(0, _level.ObstacleGroups.Length).Select(g => LevelRogueCheck.RouteLength(_level, g)).ToArray();
            foreach (float length in lengths) Assert.Greater(length, plain + 2f, "Plain: " + plain + ", with obstacles: " + string.Join(", ", lengths));
        }

        [Test]
        public void ThePlainLevelComesFirstAndEverythingNewIsOff()
        {
            Assert.AreEqual(3, _level.ObstacleGroups.Length);
            Assert.IsTrue(_level.ObstacleGroups.All(g => !g.activeSelf));
            Transform root = _level.ObstacleGroups[0].transform.parent;
            foreach (string kind in new[] { "Mannequins", "Lockers", "Drops" })
                foreach (Transform child in root.Find(kind)) Assert.IsFalse(child.gameObject.activeSelf, child.name);
            Assert.IsFalse(root.Find("Arena").gameObject.activeSelf);

            int old = _config.Rescue.mapMedkits + _config.Rescue.mapAmmoBoxes;
            for (int i = 0; i < _level.Pickups.Length; i++)
            {
                Assert.AreEqual(i, _level.Pickups[i].Id);
                if (i >= old) Assert.Greater(_level.Pickups[i].Position.y, 0.3f, "New pickup " + i + " lies on something.");
            }
            LevelData level = _level.ToLevelData();
            _config.Roguelite.enabled = false;
            MatchLayout layout = MatchLayout.Choose(7, level, _config);
            _config.Roguelite.enabled = true;
            Assert.AreEqual(-1, layout.ObstacleGroup);
            // What is found on the way has a switch of its own.
            Assert.IsTrue(Enumerable.Range(0, level.FirstFind).All(i => layout.PickupActive[i] == i < old));
        }

        [Test]
        public void NothingWaitsAtTheStart() => NothingWaitsAtTheStart(_level, _config);

        /// <summary>Special zombies that are there from the first moment: mannequins keep their distance, and a guard has a place to begin at that nobody can look at.</summary>
        internal static void NothingWaitsAtTheStart(LevelDefinition scene, MatchConfig config)
        {
            LevelData level = scene.ToLevelData();
            float Distance(Vector3 place) => level.SurvivorSpawns.Min(s => Vector3.Distance(s.Position, place));
            for (ulong seed = 1; seed <= 200; seed++)
            {
                byte[] alive = MatchLayout.Choose(seed, level, config).LiveMannequins;
                Assert.AreEqual(Mathf.Min(SpecialPlan.Choose(seed, config).Mannequins, level.MannequinSpots.Count), alive.Length, "Seed " + seed);
                foreach (byte spot in alive) Assert.GreaterOrEqual(Distance(level.MannequinSpots[spot].Position), config.Director.spawnMinDistance, "Seed " + seed + ", mannequin " + spot);
            }
            Physics.SyncTransforms();
            bool Hidden(Vector3 place) => level.SurvivorSpawns.All(s =>
            {
                Vector3 eye = s.Position + Vector3.up * config.Survivor.eyeHeight, side = Vector3.Cross(Vector3.up, place - eye).normalized * 0.3f;
                return new[] { 0.1f, 1.1f, 1.4f, 1.65f }.All(height => Enumerable.Range(-1, 3).All(shoulder =>
                    Physics.Linecast(eye, place + Vector3.up * height + side * shoulder, GameLayers.WorldMask, QueryTriggerInteraction.Ignore)));
            });
            bool MayBegin(Vector3 place) => Distance(place) >= config.Director.spawnMinDistance && Hidden(place);
            // A market lies open all the way; there he comes out of a hiding place of the others.
            foreach (GuardPath round in level.GuardPaths)
                Assert.IsTrue(new[] { round.A, round.B, round.C }.Any(MayBegin) || level.ZombieSpawns.Any(p => MayBegin(p.Position)), "The round from " + round.A + " has no place to begin at.");
        }

        [Test]
        public void EverySeedHasEnoughItemsInEveryArea()
        {
            LevelData level = _level.ToLevelData();
            var errors = new List<string>();
            LevelValidator.Validate(level, errors);
            Assert.IsEmpty(errors);
            Assert.GreaterOrEqual(level.MannequinSpots.Count, 6);
            for (ulong seed = 1; seed <= 200; seed++)
            {
                MatchLayout layout = MatchLayout.Choose(seed, level, _config);
                List<PickupState> active = level.Pickups.Where(p => layout.PickupActive[p.Id] && p.Id < level.FirstFind).ToList();
                Assert.AreEqual(_config.Rescue.mapMedkits, active.Count(p => p.Kind == PickupKind.Medkit), "Seed " + seed);
                Assert.AreEqual(_config.Rescue.mapAmmoBoxes, active.Count(p => p.Kind == PickupKind.AmmoBox), "Seed " + seed);
                for (int region = 0; region <= level.Gates.Count; region++)
                {
                    IEnumerable<PickupState> here = active.Where(p => MatchLayout.RegionOf(level, p.Position) == region);
                    Assert.IsTrue(here.Any(p => p.Kind == PickupKind.Medkit), "Seed " + seed + ", area " + region + " has no medkit.");
                    Assert.IsTrue(here.Any(p => p.Kind == PickupKind.AmmoBox), "Seed " + seed + ", area " + region + " has no ammunition.");
                }
                Assert.That(layout.ObstacleGroup, Is.InRange(0, 2));
            }
        }
    }
}
