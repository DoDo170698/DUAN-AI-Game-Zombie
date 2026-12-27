using System.Linq;
using GameZombie.Client;
using GameZombie.Editor;
using NUnit.Framework;
using UnityEngine;

namespace GameZombie.Tests
{
    /// <summary>What the rain falls on above the listener, and when it thunders. Nothing here needs a scene.</summary>
    public class RainSoundTests
    {
        private static Bounds Box(float x0, float z0, float x1, float z1)
        {
            var box = new Bounds();
            box.SetMinMax(new Vector3(x0, 2.5f, z0), new Vector3(x1, 3f, z1));
            return box;
        }

        private static readonly SoundMap Map = new SoundMap
        {
            Areas = new[] { new SoundMap.Area { Place = Rect.MinMaxRect(20f, 0f, 30f, 10f), Ground = GroundKind.Tile, Bed = AudioCue.InteriorDark } },
            Covers = LevelSoundBuilder.Covers(new[]
            {
                ("Awning_Tarp_3m (1)", Box(0f, 0f, 4f, 2f)), ("Roof_Tin_4m", Box(3f, 0f, 7f, 4f)), ("Wall_Plain_4m", Box(10f, 0f, 14f, 1f)),
                ("St_Parasol", Box(12f, 5f, 14f, 7f)), ("Awning_Tin_3m", Box(19f, 0f, 22f, 2f))
            })
        };

        [TestCase(1f, 1f, Shelter.Tarp)]
        [TestCase(6f, 3f, Shelter.Tin)]
        [TestCase(3.5f, 1f, Shelter.Tin, TestName = "TinDrownsTarp")]
        [TestCase(12f, 0.5f, Shelter.Open, TestName = "AWallIsNoRoof")]
        [TestCase(13f, 6f, Shelter.Tarp)]
        [TestCase(21f, 1f, Shelter.Inside, TestName = "TheRoomComesBeforeItsAwning")]
        [TestCase(50f, 50f, Shelter.Open)]
        public void WhatIsOverheadIsHeard(float x, float z, Shelter expected) => Assert.AreEqual(expected, Map.ShelterAt(new Vector2(x, z)));

        [Test]
        public void EverySecondTinRoofHasASpoutAtItsCorner()
        {
            Vector3 spout = LevelSoundBuilder.Spouts(Map.Covers).Single();
            Assert.AreEqual(7f, spout.x, 1e-4f);
            Assert.AreEqual(4f, spout.z, 1e-4f);
            Assert.Less(spout.y, 1f, "water is heard where it lands");
        }

        [Test]
        public void WaterFallsFromTheNearestEdge()
        {
            Rect roof = Rect.MinMaxRect(0f, 0f, 4f, 6f);
            foreach (Vector3 ear in new[] { new Vector3(0.5f, 1.6f, 3f), new Vector3(3.8f, 1.6f, 3f), new Vector3(2f, 1.6f, 5.9f), new Vector3(-3f, 1.6f, 2f), new Vector3(9f, 1.6f, 9f) })
            {
                Vector3 at = RainAudio.EaveNear(roof, ear);
                bool edge = at.x == roof.xMin || at.x == roof.xMax || at.z == roof.yMin || at.z == roof.yMax;
                Assert.IsTrue(edge, ear + " gives " + at);
                float least = float.MaxValue;
                for (float t = 0f; t <= 1f; t += 0.01f)
                    foreach (Vector2 p in new[] { new Vector2(4f * t, 0f), new Vector2(4f * t, 6f), new Vector2(0f, 6f * t), new Vector2(4f, 6f * t) })
                        least = Mathf.Min(least, Vector2.Distance(p, new Vector2(ear.x, ear.z)));
                Assert.AreEqual(least, Vector2.Distance(new Vector2(at.x, at.z), new Vector2(ear.x, ear.z)), 0.05f, ear.ToString());
            }
        }

        [Test]
        public void DistantThunderIsLateAndSoft()
        {
            Assert.Greater(RainAudio.ThunderLevel(2f), RainAudio.ThunderLevel(4f));
            Assert.Greater(RainAudio.ThunderLevel(4f), RainAudio.ThunderLevel(6f));
            Assert.Greater(RainAudio.ThunderLevel(6f), 0.6f, "without a flash it is softer than all of them");
        }

        [Test]
        public void RainGrowsFromSilence()
        {
            Assert.AreEqual(0f, RainAudio.Loudness(0f));
            Assert.AreEqual(1f, RainAudio.Loudness(1f), 1e-5f);
            for (float rain = 0f; rain < 1f; rain += 0.05f) Assert.Greater(RainAudio.Loudness(rain + 0.05f), RainAudio.Loudness(rain));
        }

        [Test]
        public void WhatWarnsIsNeverDrowned()
        {
            foreach (AudioCue cue in new[]
                     {
                         AudioCue.ZombieAttack, AudioCue.HordeHowl, AudioCue.HelmetBreath, AudioCue.KeoKeoMusic, AudioCue.KeoKeoScreech, AudioCue.MannequinStep,
                         AudioCue.MannequinWindup, AudioCue.GuardWhistle, AudioCue.GuardStep, AudioCue.ShowmanWaveWindup, AudioCue.Whistle, AudioCue.RadioCall
                     })
                Assert.IsFalse(AudioPool.Drowns(cue), cue.ToString());
            Assert.IsTrue(AudioPool.Drowns(AudioCue.ZombieIdle));
            Assert.IsTrue(AudioPool.Drowns(AudioCue.CrowdNear));
        }
    }
}
