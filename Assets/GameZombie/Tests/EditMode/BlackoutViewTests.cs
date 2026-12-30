using System.Collections.Generic;
using System.Linq;
using GameZombie.Client;
using NUnit.Framework;
using UnityEngine;

namespace GameZombie.Tests
{
    /// <summary>What a scene without power shows and sounds like, as far as it can be reckoned without one.</summary>
    public sealed class BlackoutViewTests
    {
        private static readonly float s_Outer = Mathf.Cos(29f * Mathf.Deg2Rad), s_Inner = Mathf.Cos(7f * Mathf.Deg2Rad);

        [Test]
        public void EverybodySeesTheSameTransformer()
        {
            for (int stretch = 0; stretch < 30; stretch++)
            {
                FarTransformer.Blow mine = FarTransformer.In(77UL, stretch), yours = FarTransformer.In(77UL, stretch);
                Assert.AreEqual(mine.At, yours.At);
                Assert.AreEqual(mine.Way, yours.Way);
                Assert.AreEqual(1f, mine.Way.magnitude, 0.001f);
                Assert.AreEqual(stretch, FarTransformer.StretchAt(mine.At));
                Assert.AreEqual(stretch, FarTransformer.StretchAt(mine.HeardAt + FarTransformer.Seconds), "It is over before the next stretch begins.");
                Assert.That(mine.HeardAt - mine.At, Is.InRange(0.4f, 1.3f));
            }
        }

        [Test]
        public void TransformersComeNowAndThenFromEverywhere()
        {
            var ways = new List<Vector3>();
            for (ulong seed = 1; seed <= 20; seed++)
            {
                float before = float.NegativeInfinity;
                for (int stretch = 0; stretch < 20; stretch++)
                {
                    FarTransformer.Blow blow = FarTransformer.In(seed, stretch);
                    if (stretch > 0) Assert.That(blow.At - before, Is.InRange(24.9f, 85.1f));
                    before = blow.At;
                    ways.Add(blow.Way);
                }
            }
            foreach (Vector3 side in new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right })
                Assert.That(ways.Count(way => Vector3.Dot(way, side) > 0.7071f) / (float)ways.Count, Is.InRange(0.17f, 0.33f), side.ToString());
        }

        [Test]
        public void ATransformerFlaresTwiceAndEnds()
        {
            int rises = 0;
            bool rising = false;
            for (float t = 0.005f; t < FarTransformer.Seconds; t += 0.005f)
            {
                bool now = FarTransformer.Glow(t) > FarTransformer.Glow(t - 0.005f) + 0.0001f;
                if (now && !rising) rises++;
                rising = now;
                Assert.That(FarTransformer.Glow(t), Is.InRange(0f, 1.1f));
            }
            Assert.AreEqual(1, rises, "The first flash starts at once, one more follows.");
            Assert.Less(FarTransformer.Glow(FarTransformer.Seconds - 0.001f), 0.02f);
            Assert.AreEqual(0f, FarTransformer.Glow(-0.1f));
            Assert.AreEqual(0f, FarTransformer.Glow(2f));
        }

        [Test]
        public void TheBangIsHeardOnce()
        {
            FarTransformer.Blow blow = FarTransformer.In(5UL, 2);
            int heard = 0;
            float before = -1f;
            for (float now = 2f * FarTransformer.Stretch; now < 3f * FarTransformer.Stretch; now += 1f / 60f)
            {
                if (BlackoutAudio.IsHeard(before, now, blow)) heard++;
                before = now;
            }
            Assert.AreEqual(1, heard);
            Assert.IsFalse(BlackoutAudio.IsHeard(-1f, blow.HeardAt + 1f, blow), "Whoever joins a moment later has missed it.");
        }

        [Test]
        public void OnlyTheGeneratorStillHums()
        {
            LevelSound.Hum[] hums = new[] { AudioCue.AirCon, AudioCue.GeneratorHum, AudioCue.NeonBuzz, AudioCue.Fan }.Select(cue => new LevelSound.Hum { Cue = cue }).ToArray();
            Assert.AreEqual(new[] { AudioCue.GeneratorHum }, BlackoutAudio.WithoutPower(hums).Select(hum => hum.Cue).ToArray());
        }

        private static float Shine(Vector3 eyes, Vector3 look) => EyeShine.Strength(Vector3.zero, Vector3.forward, s_Outer, s_Inner, eyes, look);

        [Test]
        public void EyesShineInTheBeamOfWhoLooks()
        {
            Assert.AreEqual(1f, Shine(new Vector3(0f, 0f, 12f), Vector3.back), 0.001f, "in the middle, looking into the lamp");
            Assert.AreEqual(0f, Shine(new Vector3(0f, 0f, 12f), Vector3.forward), "from behind");
            Assert.AreEqual(0f, Shine(new Vector3(0f, 0f, 12f), Vector3.right), "from the side");
            Assert.That(Shine(new Vector3(2.5f, 0f, 12f), Vector3.back), Is.InRange(0.3f, 0.95f), "at the rim of the spot");
            Assert.AreEqual(0f, Shine(new Vector3(9f, 0f, 12f), Vector3.back), "beside the beam");
            Assert.AreEqual(0f, Shine(new Vector3(0f, 0f, 2f), Vector3.back), "so near one sees the eyes themselves");
            Assert.AreEqual(0f, Shine(new Vector3(0f, 0f, 32f), Vector3.back), "beyond the lamp");
            Assert.Greater(Shine(new Vector3(0f, 0f, 20f), Vector3.back), Shine(new Vector3(0f, 0f, 27f), Vector3.back));
        }
    }
}
