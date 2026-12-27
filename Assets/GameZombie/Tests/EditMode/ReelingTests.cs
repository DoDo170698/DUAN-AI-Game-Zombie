using GameZombie.Client;
using NUnit.Framework;
using UnityEngine;

namespace GameZombie.Tests
{
    /// <summary>
    /// A shock and a blow that throws the player are felt at once and soon over. They never flash more often than is safe to look
    /// at, and never tip the view so far that bullets go somewhere else than the picture says.
    /// </summary>
    public sealed class ReelingTests
    {
        private const float Dark = 0.5f;
        private readonly GameFeelConfig _feel = new GameFeelConfig();

        [Test]
        public void TheLampGoesOutThreeTimesInASecondAtMost([Values(0.1f, 0.3f, 0.7f, 1f, 1.4f, 5f)] float between)
        {
            const float dt = 1f / 300f;
            var shock = new ShockTremor();
            var outs = new System.Collections.Generic.List<float>();
            float next = 0f, last = 1f;
            for (float t = 0f; t < 6f; t += dt)
            {
                if (t >= next)
                {
                    shock.Start();
                    next += between;
                }
                float lamp = shock.Lamp(calm: false);
                Assert.That(lamp, Is.InRange(0f, 1f));
                if (lamp < Dark && last >= Dark) outs.Add(t);
                last = lamp;
                shock.Step(dt);
            }
            Assert.That(outs.Count, Is.GreaterThanOrEqualTo(3), "Nobody would see that the lamp has failed.");
            for (int i = 3; i < outs.Count; i++) Assert.That(outs[i] - outs[i - 3], Is.GreaterThan(1f), "The lamp goes out at " + outs[i - 3] + " s and three more times until " + outs[i] + " s.");
        }

        [Test]
        public void WithLessFlashesTheLampSinksOnceAndNeverGoesOut()
        {
            float last = 1f;
            int turns = 0;
            bool falls = true;
            for (float t = 0f; t < 1f; t += 0.005f)
            {
                float lamp = ShockTremor.Lamp(t, calm: true);
                Assert.That(lamp, Is.InRange(0.55f, 1f));
                Assert.That(Mathf.Abs(lamp - last), Is.LessThan(0.03f), "t = " + t);
                if (lamp > last + 1e-4f && falls) (falls, turns) = (false, turns + 1);
                if (lamp < last - 1e-4f && !falls) (falls, turns) = (true, turns + 1);
                last = lamp;
            }
            Assert.That(turns, Is.EqualTo(1));
            Assert.That(last, Is.EqualTo(1f));
        }

        private static ViewModelPose Rest() => ViewModelPose.At(new Vector3(0.2f, -0.18f, 0.4f), Quaternion.identity);
        private static float Turned(in ViewModelPose pose) => Vector3.Angle(pose.Rotation * Vector3.forward, Vector3.forward);

        [Test]
        public void AShockShakesTheHandsAndIsOver([Values(30f, 60f, 144f)] float pictures)
        {
            var shock = new ShockTremor();
            shock.Start();
            float farthest = 0f, dt = 1f / pictures;
            for (float t = dt; t < 1f; t += dt)
            {
                shock.Step(dt);
                ViewModelPose pose = Rest();
                shock.Clench(ref pose, 1f);
                float off = Vector3.Distance(pose.Position, Rest().Position);
                Assert.That(off, Is.LessThan(0.055f));
                Assert.That(Turned(pose), Is.LessThan(15f));
                if (t >= ShockTremor.Seconds) Assert.That(off + Turned(pose), Is.EqualTo(0f).Within(1e-3f), "The hands still shake after " + t + " s.");
                if (t < 0.15f) farthest = Mathf.Max(farthest, off);
            }
            Assert.That(farthest, Is.GreaterThan(0.02f), "Nobody would see it.");
            Assert.That(shock.Running, Is.False);
        }

        private static readonly Vector3[] Ways = { Vector3.forward, Vector3.back, Vector3.left, Vector3.right, new Vector3(-0.6f, 0f, -0.8f) };

        [Test]
        public void HeTipsOverTheWayHeFliesAndStandsAgain([Values(0, 1, 2, 3, 4)] int way, [Values(30f, 60f, 144f)] float pictures)
        {
            var stagger = new Stagger();
            stagger.Throw(Ways[way], 3f);
            float dt = 1f / pictures, farthest = 0f;
            bool flew = false, knelt = false;
            for (float t = dt; t < 2.5f; t += dt)
            {
                stagger.Step(dt);
                float along = Vector3.Dot(stagger.Lean, Ways[way]);
                if (t < 0.3f) farthest = Mathf.Max(farthest, along);
                if (t > 0.1f && t < 0.25f) flew |= stagger.Airborne > 0.95f;
                knelt |= stagger.Caught > 0.9f;
                Assert.That(stagger.Lean.magnitude, Is.LessThan(1.15f));
                Assert.That(stagger.EyeShift.magnitude, Is.LessThan(0.2f), "The eyes could get into a wall.");
                if (t > 1.2f) Assert.That(stagger.Lean.magnitude, Is.LessThan(0.08f), "He still sways after " + t + " s.");
            }
            Assert.That(farthest, Is.InRange(0.85f, 1.1f));
            Assert.That(flew && knelt);
            Assert.That(stagger.Running, Is.False);
            Assert.That(stagger.Lean, Is.EqualTo(Vector3.zero));
        }

        [Test]
        public void TheMiddleOfThePictureStaysWhereBulletsGo([Values(0, 1, 2, 3, 4)] int way, [Values(-150f, 0f, 70f)] float yaw)
        {
            var stagger = new Stagger();
            stagger.Throw(Ways[way], 3f);
            float roll = 0f, pitch = 0f;
            for (float t = 0f; t < 2f; t += 1f / 120f)
            {
                stagger.Step(1f / 120f);
                Vector3 tilt = stagger.Tilt(yaw, _feel.thrownPitch, _feel.thrownRoll);
                Assert.That(tilt.y, Is.Zero);
                pitch = Mathf.Max(pitch, Mathf.Abs(tilt.x));
                roll = Mathf.Max(roll, Mathf.Abs(tilt.z));
            }
            Assert.That(pitch, Is.LessThan(3.3f), "A bullet would miss what the player sees by more than a head at eight metres.");
            Assert.That(roll, Is.InRange(3f, 9.5f), "Whichever way he flies, the horizon sways.");
        }

        [Test]
        public void ThrownToTheRightThePictureTipsToTheRight()
        {
            var stagger = new Stagger();
            stagger.Throw(Vector3.right, 3f);
            stagger.Step(0.14f);
            Assert.That(stagger.Tilt(0f, 3f, 8f).z, Is.LessThan(-7f), "The head falls to the right, so the picture turns against the clock.");
            Assert.That(stagger.Tilt(180f, 3f, 8f).z, Is.GreaterThan(7f), "Looking the other way, that is his left.");
            Assert.That(stagger.Tilt(90f, 3f, 8f).x, Is.GreaterThan(2.5f), "Thrown ahead he looks down.");
        }

        [Test]
        public void TheArmsStayBehindFlyOnAndComeBackWithoutJumps([Values(0f, 1f)] float aim, [Values(0, 1, 2, 3, 4)] int way)
        {
            const float dt = 1f / 120f;
            var stagger = new Stagger();
            stagger.Throw(Ways[way], 3f);
            Vector3 last = Rest().Position;
            float behind = 0f, ahead = 0f, highest = -1f;
            for (float t = dt; t < 2.2f; t += dt)
            {
                stagger.Step(dt);
                ViewModelPose pose = Rest();
                stagger.Fling(ref pose, 0f, aim, 1f);
                Vector3 off = pose.Position - Rest().Position;
                float along = Vector3.Dot(off, Ways[way]);
                if (t < 0.3f) behind = Mathf.Min(behind, along);
                else ahead = Mathf.Max(ahead, along);
                highest = Mathf.Max(highest, off.y);
                Assert.That(off.magnitude, Is.LessThan(0.12f));
                Assert.That(Vector3.Distance(pose.Position, last), Is.LessThan(0.02f), "t = " + t);
                Assert.That(Turned(pose), Is.LessThan(20f));
                Assert.That(pose.LeftOpen, Is.InRange(0f, 1f));
                if (t > 1.75f) Assert.That(off.magnitude + Turned(pose) + pose.LeftOpen, Is.EqualTo(0f).Within(1e-3f));
                last = pose.Position;
            }
            // Thrown ahead the arms stay behind towards his own eyes, so they go only half as far.
            Assert.That(behind, Is.LessThan((aim > 0f ? -0.03f : -0.05f) * (way == 0 ? 0.5f : 1f)));
            if (way == 0) Assert.That(behind, Is.GreaterThan(-0.04f), "The gun would get too near to the eyes.");
            Assert.That(ahead, Is.GreaterThan(0.01f));
            if (aim > 0f) Assert.That(highest, Is.LessThan(0.03f), "An aimed gun would rise into the middle of the view.");
        }

        [Test]
        public void NothingHappensToWhoeverIsLeftAlone()
        {
            var stagger = new Stagger();
            var shock = new ShockTremor();
            stagger.Throw(Vector3.up, 3f);
            for (int i = 0; i < 10; i++)
            {
                stagger.Step(0.1f);
                shock.Step(0.1f);
            }
            ViewModelPose pose = Rest();
            stagger.Fling(ref pose, 30f, 0f, 1f);
            shock.Clench(ref pose, 1f);
            Assert.That(pose.Position, Is.EqualTo(Rest().Position));
            Assert.That((stagger.Running, shock.Running), Is.EqualTo((false, false)));
            Assert.That(shock.Lamp(false), Is.EqualTo(1f));
        }
    }
}
