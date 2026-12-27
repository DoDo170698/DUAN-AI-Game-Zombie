using System.Collections.Generic;
using System.Linq;
using GameZombie.Client;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;

namespace GameZombie.Tests
{
    public sealed class RainViewTests
    {
        /// <summary>A street at 0 m of 10 x 10 m with a roof over part of it.</summary>
        private static List<Vector3> Edges(float roof, int from, int to, int most = 1000)
        {
            const int size = 100;
            var heights = new ushort[size * size];
            for (int z = 0; z < size; z++)
                for (int x = 0; x < size; x++) heights[z * size + x] = Mathf.FloatToHalf(x >= from && x < to && z >= 30 && z < 70 ? roof : 0f);
            return RoofMap.Edges(heights, size, size, new Rect(-5f, 20f, 10f, 10f), most);
        }

        [Test]
        public void WaterRunsOffAllFourSidesOfAnAwning()
        {
            List<Vector3> edges = Edges(2.6f, 40, 60);
            Assert.That(edges.Count, Is.InRange(40, 90));
            // The roof is 2 x 4 m around (0, 25); every run falls just beside it.
            foreach (Vector3 at in edges)
            {
                Assert.AreEqual(2.6f, at.y, 0.01f);
                float outside = Mathf.Max(Mathf.Abs(at.x) - 1f, Mathf.Abs(at.z - 25f) - 2f);
                Assert.That(outside, Is.InRange(0f, 0.25f), at.ToString());
            }
            Assert.IsTrue(edges.Any(e => e.x < -1f) && edges.Any(e => e.x > 1f) && edges.Any(e => e.z < 23f) && edges.Any(e => e.z > 27f));
        }

        [Test]
        public void NothingRunsOffTablesWiresAndTallHouses()
        {
            Assert.IsEmpty(Edges(0.9f, 40, 60), "table");
            Assert.IsEmpty(Edges(12f, 40, 60), "house");
            Assert.IsEmpty(Edges(3f, 50, 51).Where(e => Mathf.Abs(e.z - 25f) < 1.9f), "wire");
        }

        [Test]
        public void TooManyRunsAreThinnedOutEverywhere()
        {
            List<Vector3> edges = Edges(2.6f, 40, 60, 20);
            Assert.AreEqual(20, edges.Count);
            Assert.IsTrue(edges.Any(e => e.z < 25f) && edges.Any(e => e.z > 25f));
        }

        /// <summary>The pass that measures the roofs covers the whole picture. While it had no light mode, URP drew it with the drops and all was white.</summary>
        [Test]
        public void OnlyTheDropsAreDrawnWithTheStreet()
        {
            Shader rain = Shader.Find("GameZombie/Rain");
            Assert.IsNotNull(rain);
            var mode = new ShaderTagId("LightMode");
            var modes = Enumerable.Range(0, rain.passCount).Select(pass => rain.FindPassTagValue(pass, mode).name).ToArray();
            CollectionAssert.AreEqual(new[] { "UniversalForward", "GzRoofs" }, modes);
        }

        [Test]
        public void LightningFlaresTwiceAndEnds()
        {
            int rises = 0;
            bool rising = false;
            for (float t = 0.005f; t < 0.55f; t += 0.005f)
            {
                bool now = RainView.Glow(t) > RainView.Glow(t - 0.005f) + 0.0001f;
                if (now && !rising) rises++;
                rising = now;
                Assert.That(RainView.Glow(t), Is.InRange(0f, 1.1f));
            }
            Assert.AreEqual(1, rises, "The first flash starts at once, one more follows.");
            Assert.Less(RainView.Glow(0.549f), 0.02f);
        }
    }
}
