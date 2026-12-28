using GameZombie.Client;
using NUnit.Framework;
using UnityEngine;

namespace GameZombie.Tests
{
    public sealed class LampLimitTests
    {
        private static float Limit(Vector3 foot) =>
            LampLimit.Posts(new[] { new LampLimit.Post { Foot = foot, Height = 2.4f } }, new Vector3(0f, 1.6f, 0f), Vector3.forward, 58f, 14f, 150f);

        [Test]
        public void APostWithoutABoxDimsTheLampOnlyWhileItStandsInTheBeam()
        {
            Assert.AreEqual(1.4f * 1.5f * 1.5f, Limit(new Vector3(0f, 0f, 1.5f)), 0.01f, "straight ahead");
            Assert.Greater(Limit(new Vector3(0.5f, 0f, 1.5f)), Limit(new Vector3(0f, 0f, 1.5f)), "off the middle");
            Assert.AreEqual(150f, Limit(new Vector3(0f, 0f, 13f)), "far away");
            Assert.AreEqual(150f, Limit(new Vector3(1.5f, 0f, 0.5f)), "beside the beam");
            Assert.AreEqual(150f, Limit(new Vector3(0f, 0f, -1.5f)), "behind");
            Assert.AreEqual(1.4f * 0.3f * 0.3f, Limit(new Vector3(0f, 0f, 0.3f)), 0.01f, "at the shoulder it is no brighter than farther off");
        }
    }
}
