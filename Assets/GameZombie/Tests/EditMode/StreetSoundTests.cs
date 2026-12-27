using System.Linq;
using GameZombie.Client;
using GameZombie.Editor;
using NUnit.Framework;
using UnityEngine;

namespace GameZombie.Tests
{
    /// <summary>Steps by ground, beds by area. Nothing here needs a scene.</summary>
    public class StreetSoundTests
    {
        private static readonly SoundMap Map = new SoundMap
        {
            Areas = new[]
            {
                new SoundMap.Area { Place = Rect.MinMaxRect(0f, 0f, 10f, 10f), Ground = GroundKind.Concrete, Bed = AudioCue.AlleyNight },
                new SoundMap.Area { Place = Rect.MinMaxRect(10f, 0f, 20f, 10f), Ground = GroundKind.Tile, Bed = AudioCue.InteriorDark }
            },
            Puddles = new[] { new SoundMap.Puddle { Middle = new Vector2(5f, 5f), HalfSize = new Vector2(2f, 0.5f), Yaw = 90f } }
        };

        [Test]
        public void StepsFollowTheGround()
        {
            Assert.AreEqual(GroundKind.Concrete, Map.GroundAt(new Vector2(1f, 1f)));
            Assert.AreEqual(GroundKind.Tile, Map.GroundAt(new Vector2(15f, 5f)));
            Assert.AreEqual(GroundKind.Water, Map.GroundAt(new Vector2(5f, 5f)));
            Assert.AreEqual(GroundKind.Concrete, Map.GroundAt(new Vector2(50f, 50f)), "outside everything");
        }

        [Test]
        public void ATurnedPuddleLiesAlongItsOwnAxis()
        {
            Assert.AreEqual(GroundKind.Water, Map.GroundAt(new Vector2(5f, 6.5f)));
            Assert.AreEqual(GroundKind.Concrete, Map.GroundAt(new Vector2(6.5f, 5f)));
        }

        [Test]
        public void PuddlesAreReadFromTheirPicture()
        {
            // As EnvMeshes.Patches writes them: near left, far left, far right, near right.
            float cos = Mathf.Cos(30f * Mathf.Deg2Rad), sin = Mathf.Sin(30f * Mathf.Deg2Rad);
            Vector3 Turn(float x, float z) => new Vector3(x * cos + z * sin, 0f, z * cos - x * sin);
            var middle = new Vector3(7f, 0.01f, -3f);
            Vector3[] corners = { middle + Turn(-2f, -1f), middle + Turn(-2f, 1f), middle + Turn(2f, 1f), middle + Turn(2f, -1f) };
            SoundMap.Puddle puddle = LevelSoundBuilder.Puddles(corners).Single();
            Vector3 along = middle + Turn(1.4f, 0f), across = middle + Turn(0f, 0.9f);
            Assert.IsTrue(puddle.Contains(new Vector2(along.x, along.z)));
            Assert.IsFalse(puddle.Contains(new Vector2(across.x, across.z)));
        }

        [Test]
        public void EveryAreaOfEveryStageHasItsBed()
        {
            foreach (string scene in StageBuilder.Scenes.Append(BuildPaths.LevelScene)) CheckBeds(scene);
        }

        private static void CheckBeds(string scene)
        {
            LevelPlan plan = scene == BuildPaths.LevelScene ? LevelBuilder.PlanM1() : MoreStages.For(scene).Level;
            var map = new SoundMap { Areas = LevelSoundBuilder.Areas(plan) };
            Assert.AreEqual(plan.Zones.Count, map.Areas.Length);
            foreach (Zone zone in plan.Zones)
            {
                var middle = new Vector2(zone.Center.x, zone.Center.z);
                Assert.AreEqual(zone.Indoors ? GroundKind.Tile : GroundKind.Concrete, map.GroundAt(middle), scene + " " + zone.Name);
                Assert.AreEqual(zone.Indoors, map.BedAt(middle) == AudioCue.InteriorDark, scene + " " + zone.Name);
            }
            AudioCue[] outside = map.Areas.Select(a => a.Bed).Distinct().ToArray();
            Assert.AreEqual(plan.Pieces.Any(p => p.Piece is P02SanCho), outside.Contains(AudioCue.MarketNight));
            Assert.AreEqual(plan.Pieces.Any(p => p.Piece is P04XomTro), outside.Contains(AudioCue.BoardingNight));
            Assert.AreEqual(plan.Pieces.Any(p => p.Piece is P05PhoQuan), outside.Contains(AudioCue.FoodStreetNight));
            Assert.AreEqual(plan.Pieces.Any(p => p.Piece is P03BenXe), outside.Contains(AudioCue.StationNight));
        }

        [Test]
        public void ChangingAreasNeverJumpsAndHardlyDips()
        {
            var fade = new BedFade(3, 1.5f);
            var before = new float[3];
            const float dt = 1f / 60f;
            // To and fro over a border, sometimes in the middle of a change.
            for (int frame = 0; frame < 1200; frame++)
            {
                fade.Update(frame < 200 ? 0 : frame < 240 ? 1 : frame < 270 ? 0 : frame < 600 ? 2 : 1, 1f, dt);
                float power = 0f;
                for (int bed = 0; bed < 3; bed++)
                {
                    float volume = fade.Volume(bed);
                    Assert.LessOrEqual(Mathf.Abs(volume - before[bed]), 0.02f, "a jump at frame " + frame);
                    before[bed] = volume;
                    power += volume * volume;
                }
                // Off to a third area in the middle of a change, it may sink by 3 dB for a moment.
                if (frame > 100) Assert.That(power, Is.InRange(frame < 270 ? 0.98f : 0.49f, 1.3f), "frame " + frame);
            }
            Assert.AreEqual(1f, before[1], 1e-3f);
            Assert.AreEqual(0f, before[0]);
        }
    }
}
