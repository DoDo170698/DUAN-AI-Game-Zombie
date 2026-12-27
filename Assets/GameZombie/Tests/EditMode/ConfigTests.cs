using System;
using System.Collections.Generic;
using System.Linq;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;

namespace GameZombie.Tests
{
    public class ConfigTests
    {
        private static List<string> Errors(Action<MatchConfig> change)
        {
            var config = new MatchConfig();
            change(config);
            var errors = new List<string>();
            ConfigValidator.Validate(config, errors);
            return errors;
        }

        [Test] public void DesignDefaultsAreValid() => CollectionAssert.IsEmpty(Errors(c => { }));

        [Test]
        public void BrokenValuesAreReported()
        {
            var cases = new Dictionary<string, Action<MatchConfig>>
            {
                ["walkSpeed"] = c => c.Survivor.walkSpeed = 0f,
                ["gravity"] = c => c.Survivor.gravity = float.NaN,
                ["shoveCooldown"] = c => c.Survivor.shoveCooldown = -1f,
                ["hardMaxAlive"] = c => c.Director.hardMaxAlive = 151,
                ["botWarpAfterSeconds"] = c => c.Bot.botWarpAfterSeconds = 15f,
                ["chaseSpeedCap"] = c => c.Zombie.chaseSpeedCap = 6f,
                ["hordeWarningSeconds"] = c => c.Director.hordeReleaseSeconds = 13f,
                ["spawnDistance"] = c => c.Director.spawnMinDistance = 50f,
                ["Weapons"] = c => c.Weapons = new WeaponConfig[2],
                ["Tech"] = c => c.Tech = null,
                ["does not match"] = c => c.Weapons[1].id = WeaponId.Shotgun,
                ["Weapons[Rifle].recoilPitch"] = c => c.Weapons[1].recoilRecoverySpeed = 10f,
                ["Weapons[Shotgun].spreadBloom"] = c => c.Weapons[2].spreadBloomRecovery = 1.2f,
                ["variantWeights[1]"] = c => c.Zombie.variantWeights = new[] { 1f, -1f, 1f },
                ["difficultyCurve[0].maxAlive"] = c => c.Director.difficultyCurve = new[] { new DifficultyPoint(0f, 1f, 1f, 0f, 1f) },
                ["difficultyCurve is empty"] = c => c.Director.difficultyCurve = new DifficultyPoint[0]
            };
            foreach (KeyValuePair<string, Action<MatchConfig>> item in cases)
                Assert.IsTrue(Errors(item.Value).Any(e => e.Contains(item.Key)), item.Key);
        }

        [Test]
        public void LevelRulesAreChecked()
        {
            var cases = new Dictionary<string, Action<LevelData>>
            {
                ["RegionAnchors must hold 3"] = l => l.RegionAnchors = new Vector3[2],
                ["RegionAnchors must hold"] = l => l.RegionAnchors = null,
                ["RegionAnchors[1]"] = l => l.RegionAnchors = new[] { Vector3.zero, new Vector3(float.NaN, 0f, 0f), Vector3.zero },
                ["Gate 1 has id 0"] = l => l.Gates = new GateDef[2],
                ["Pickup 0 has id 5"] = l => l.Pickups = new[] { new PickupState { Id = 5 } },
                ["SurvivorSpawns"] = l => l.SurvivorSpawns = new SpawnPose[5]
            };
            var errors = new List<string>();
            LevelValidator.Validate(MatchFixture.CreateLevel(), errors);
            CollectionAssert.IsEmpty(errors);
            foreach (KeyValuePair<string, Action<LevelData>> item in cases)
            {
                LevelData level = MatchFixture.CreateLevel();
                item.Value(level);
                errors.Clear();
                LevelValidator.Validate(level, errors);
                Assert.IsTrue(errors.Any(e => e.Contains(item.Key)), item.Key);
            }
        }

        [Test]
        public void LevelWithoutGatesNeedsOneRegion()
        {
            LevelData level = MatchFixture.CreateLevel();
            level.Gates = new GateDef[0];
            level.RegionAnchors = new[] { Vector3.zero };
            var errors = new List<string>();
            LevelValidator.Validate(level, errors);
            CollectionAssert.IsEmpty(errors);
        }

        [Test]
        public void RandomIsReproducibleAndStreamsDiffer()
        {
            uint[] Draw(ulong seed, RandomStream stream, uint index)
            {
                var random = new SimRandom(seed, stream, index);
                return Enumerable.Range(0, 50).Select(_ => random.NextUInt()).ToArray();
            }
            uint[] reference = Draw(7, RandomStream.Bot, 1);
            CollectionAssert.AreEqual(reference, Draw(7, RandomStream.Bot, 1));
            CollectionAssert.AreNotEqual(reference, Draw(8, RandomStream.Bot, 1));
            CollectionAssert.AreNotEqual(reference, Draw(7, RandomStream.Weapon, 1));
            CollectionAssert.AreNotEqual(reference, Draw(7, RandomStream.Bot, 2));
        }

        [Test]
        public void RandomStaysInRangeAndIsEven()
        {
            var random = new SimRandom(3, RandomStream.Spawn);
            var buckets = new int[6];
            double sum = 0;
            for (int i = 0; i < 60000; i++)
            {
                buckets[random.Range(-2, 4) + 2]++;
                float value = random.Value01();
                Assert.IsTrue(value >= 0f && value < 1f);
                sum += value;
            }
            foreach (int bucket in buckets) Assert.That(bucket, Is.InRange(9500, 10500));
            Assert.AreEqual(0.5, sum / 60000, 0.01);
            Assert.AreEqual(4, random.Range(4, 4));
        }
    }
}
