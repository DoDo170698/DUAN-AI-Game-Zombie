using GameZombie.Client;
using NUnit.Framework;
using UnityEngine;

namespace GameZombie.Tests
{
    /// <summary>A blow is felt at once, cuts with the edge, and the hand is back before the next one can begin.</summary>
    public sealed class BladeSwingTests
    {
        /// <summary>At 100 blows a minute.</summary>
        private const float Between = 0.6f;

        private static readonly Vector3 Elbow = new Vector3(0.35f, -0.6f, -0.7f);

        private static ViewModelPose Rest()
        {
            ViewModelPose pose = ViewModelPose.At(new Vector3(0.22f, -0.2f, 0.42f), Quaternion.Euler(-55f, -20f, 12f));
            pose.RightToElbow = Elbow;
            return pose;
        }

        private static ViewModelPose Next(ref BladeSwing cut, float dt)
        {
            ViewModelPose pose = Rest();
            cut.Step(dt);
            cut.Apply(ref pose, WeaponViewModel.CutArc);
            return pose;
        }

        /// <summary>Degrees from straight ahead, seen from above; positive = the blade points to the right.</summary>
        private static float Bearing(in ViewModelPose pose)
        {
            Vector3 blade = pose.Rotation * Vector3.forward;
            return Mathf.Atan2(blade.x, blade.z) * Mathf.Rad2Deg;
        }

        [Test]
        public void EveryBlowIsOnItsMarkInTime([Values(30f, 60f, 144f)] float pictures)
        {
            var cut = new BladeSwing();
            float dt = 1f / pictures;
            Next(ref cut, dt);
            for (int blow = 0; blow < 4; blow++)
            {
                cut.Start();
                Assert.That(cut.OnItsWay);
                bool fromTheLeft = blow % 2 == 1;
                float met = -1f, last = fromTheLeft ? -180f : 180f;
                for (float t = dt; t < Between; t += dt)
                {
                    float bearing = Bearing(Next(ref cut, dt));
                    // The first pictures still show how the blade leaves its place.
                    if (met < 0f && t > 0.04f && (fromTheLeft ? last < 0f && bearing >= 0f || bearing > 0f : bearing <= 0f)) met = t;
                    last = bearing;
                }
                Assert.That(met, Is.InRange(0.04f, 0.081f + 0.5f * dt), "Blow " + blow);
                Assert.That(cut.OnItsWay, Is.False);
            }
        }

        [Test]
        public void TheEdgeGoesFirst([Values] bool back)
        {
            const float step = 0.002f, tip = 0.48f;
            for (float t = 0.02f; t < 0.14f; t += 0.01f)
            {
                BladeSwing.Cut(BladeSwing.CutPart(t), back, WeaponViewModel.CutArc, out Vector3 hand, out Quaternion blade, out _, out _);
                BladeSwing.Cut(BladeSwing.CutPart(t + step), back, WeaponViewModel.CutArc, out Vector3 nextHand, out Quaternion nextBlade, out _, out _);
                Vector3 way = nextHand + nextBlade * Vector3.forward * tip - hand - blade * Vector3.forward * tip;
                Assert.That(Vector3.Angle(way, blade * Vector3.down), Is.LessThan(25f), "t = " + t);
                Assert.That(way.x < 0f, Is.EqualTo(!back), "The first blow goes to the left, the second one to the right.");
            }
        }

        [Test]
        public void TheHandComesHomeWithoutJumps([Values(1, 2, 3)] int blows)
        {
            var cut = new BladeSwing();
            const float dt = 1f / 120f;
            ViewModelPose last = Next(ref cut, dt);
            for (int blow = 0; blow < blows; blow++)
            {
                cut.Start();
                for (float t = dt; t < (blow == blows - 1 ? 1.1f : Between); t += dt)
                {
                    ViewModelPose pose = Next(ref cut, dt);
                    Assert.That(Quaternion.Dot(pose.Rotation, pose.Rotation), Is.EqualTo(1f).Within(0.01f));
                    Assert.That(Vector3.Distance(pose.Position, last.Position), Is.LessThan(0.075f), "Blow " + blow + ", t = " + t);
                    Assert.That(Quaternion.Angle(pose.Rotation, last.Rotation), Is.LessThan(30f), "Blow " + blow + ", t = " + t);
                    Assert.That(pose.RightToElbow.magnitude, Is.InRange(0.5f, 1.2f), "The forearm would flip over. Blow " + blow + ", t = " + t);
                    last = pose;
                }
            }
            Assert.That(Vector3.Distance(last.Position, Rest().Position), Is.LessThan(1e-4f));
            Assert.That(Quaternion.Angle(last.Rotation, Rest().Rotation), Is.LessThan(0.1f));
            Assert.That(Vector3.Distance(last.RightToElbow, Elbow), Is.LessThan(1e-4f));
            Assert.That(cut.Side, Is.Zero);
        }

        [Test]
        public void ABlowAfterAPauseStartsOnTheRightAgain()
        {
            var cut = new BladeSwing();
            // Nobody has drawn the blade yet when the first blow is reported.
            cut.Start();
            for (int blow = 0; blow < 2; blow++)
            {
                float farthest = 0f;
                for (float t = 0.01f; t < 2f; t += 0.01f)
                {
                    ViewModelPose pose = Next(ref cut, 0.01f);
                    Assert.That(float.IsNaN(pose.Position.x) || float.IsNaN(pose.Rotation.x), Is.False);
                    if (t < 0.2f) farthest = Mathf.Min(farthest, Bearing(pose));
                }
                Assert.That(farthest, Is.LessThan(-40f), "Blow " + blow + " does not end on the left.");
                cut.Start();
            }
        }
    }
}
