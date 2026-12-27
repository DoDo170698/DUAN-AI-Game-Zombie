using System.Collections.Generic;
using UnityEngine;
using Joint = GameZombie.Client.BodyJoint;

namespace GameZombie.Editor
{
    /// <summary>
    /// How the five tempers of the horde hold themselves when they stand, walk and hurry, and what all of them do within reach of
    /// their prey. The legs stay as they were recorded, so no foot slides; everything above the hips is set here. "phase" runs from 0
    /// to 1 through the loop, so every movement has to fit into it a whole number of times.
    /// </summary>
    internal static class ZombieStyles
    {
        /// <summary>Share of the upper arm in the length from shoulder to wrist, and of the thigh from hip to ankle.</summary>
        private const float UpperArm = 0.53f, UpperLeg = 0.52f;

        // ---- Tools ----

        private static float Wave(float phase, int times, float shift = 0f) => Mathf.Sin((phase * times + shift) * 2f * Mathf.PI);

        /// <summary>0 to 1 and back, once in the loop: up in the first quarter of "length", down in the rest.</summary>
        private static float Pulse(float phase, float at, float length)
        {
            float x = Mathf.Repeat(phase - at, 1f) / length;
            return x >= 1f ? 0f : Mathf.SmoothStep(0f, 1f, x < 0.25f ? x * 4f : (1f - x) / 0.75f);
        }

        /// <summary>Through these values without a halt, for what happens once: a phase and its value, the next phase and its value.</summary>
        private static float Along(float phase, params float[] keys) => Along(phase, keys, 2, 1);

        /// <summary>The same for the place of a hand: a phase and its three values.</summary>
        private static Vector3 Path(float phase, params float[] keys) => new Vector3(Along(phase, keys, 4, 1), Along(phase, keys, 4, 2), Along(phase, keys, 4, 3));

        private static float Along(float phase, float[] keys, int width, int which)
        {
            int count = keys.Length / width, at = 0;
            while (at < count - 2 && phase > keys[(at + 1) * width]) at++;
            float Value(int i) => keys[i * width + which];
            float Slope(int i) => i == 0 || i == count - 1 ? 0f : (Value(i + 1) - Value(i - 1)) / (keys[(i + 1) * width] - keys[(i - 1) * width]);
            float from = keys[at * width], length = keys[(at + 1) * width] - from, t = Mathf.Clamp01((phase - from) / length), t2 = t * t, t3 = t2 * t;
            return Value(at) * (2f * t3 - 3f * t2 + 1f) + Slope(at) * length * (t3 - 2f * t2 + t) + Value(at + 1) * (3f * t2 - 2f * t3) + Slope(at + 1) * length * (t3 - t2);
        }

        /// <summary>How far the left foot is ahead, -1 to 1: the beat of the step.</summary>
        private static float Beat(RigPose pose) =>
            Mathf.Clamp(((pose.Turns[(int)Joint.LeftUpperLeg] * Vector3.down).z - (pose.Turns[(int)Joint.RightUpperLeg] * Vector3.down).z) * 1.6f, -1f, 1f);

        /// <summary>Moves the hips, in lengths of the leg, and bends the knees so that both feet stay where they stand.</summary>
        private static void Shift(RigPose pose, float aside, float down, float ahead)
        {
            var by = new Vector3(aside, -down, ahead);
            pose.Hips += by;
            for (var joint = Joint.LeftUpperLeg; joint <= Joint.RightUpperLeg; joint += Joint.RightUpperLeg - Joint.LeftUpperLeg)
            {
                Quaternion thigh = pose.Turns[(int)joint], shin = pose.Turns[(int)joint + 1];
                Vector3 ankle = thigh * Vector3.down * UpperLeg + shin * Vector3.down * (1f - UpperLeg) - by, way = ankle.normalized, knee = thigh * Vector3.forward;
                const float lower = 1f - UpperLeg;
                float far = Mathf.Min(ankle.magnitude, 0.998f), cos = Mathf.Clamp((UpperLeg * UpperLeg + far * far - lower * lower) / (2f * UpperLeg * far), -1f, 1f);
                Vector3 up = way * cos + (knee - way * Vector3.Dot(knee, way)).normalized * Mathf.Sqrt(1f - cos * cos);
                pose.Turns[(int)joint] = Quaternion.FromToRotation(thigh * Vector3.down, up) * thigh;
                pose.Turns[(int)joint + 1] = Quaternion.FromToRotation(shin * Vector3.down, way * far - up * UpperLeg) * shin;
            }
        }

        /// <summary>
        /// Bends the back a little more with every joint. Positive: forward, to the right, towards the left shoulder. Of what the
        /// recorded trunk did itself only "keep" is left.
        /// </summary>
        private static void Trunk(RigPose pose, float pitch, float yaw, float roll, float keep = 1f)
        {
            Quaternion turn = Quaternion.Euler(pitch, yaw, roll);
            for (var joint = Joint.Spine; joint <= Joint.RightHand; joint++)
            {
                float share = joint == Joint.Spine ? 0.4f : joint == Joint.Chest ? 0.72f : 1f;
                Quaternion was = Quaternion.Slerp(pose.Turns[(int)Joint.Hips], pose.Turns[(int)joint], keep);
                pose.Turns[(int)joint] = Quaternion.Slerp(Quaternion.identity, turn, share) * was;
            }
        }

        /// <summary>The face, seen from the world and not from the chest: whoever hunts looks at his prey however he bends.</summary>
        private static void Head(RigPose pose, float pitch, float yaw, float roll)
        {
            Quaternion head = Quaternion.Euler(pitch, yaw, roll);
            pose.Turns[(int)Joint.Neck] = Quaternion.Slerp(pose.Turns[(int)Joint.UpperChest], head, 0.45f);
            pose.Turns[(int)Joint.Head] = head;
        }

        private static void Shoulder(RigPose pose, bool left, float up, float ahead)
        {
            Joint joint = left ? Joint.LeftShoulder : Joint.RightShoulder;
            pose.Turns[(int)joint] = Quaternion.Euler(0f, left ? ahead : -ahead, left ? -up : up) * pose.Turns[(int)joint];
        }

        /// <summary>
        /// Puts a hand to a place beside its shoulder. x: outwards, y: up, z: ahead, in lengths of the arm. The elbow bends like a
        /// hinge and points along "elbow" (same axes). palm: 0 looks inwards, 90 down or back. droop: the wrist hangs by so much.
        /// </summary>
        private static void Hand(RigPose pose, bool left, Vector3 at, float palm, float droop, Vector3? elbow = null)
        {
            float side = left ? -1f : 1f;
            Vector3 Own(Vector3 v) => new Vector3(v.x * side, v.y, v.z);
            Vector3 way = Own(at), hint = Own(elbow ?? new Vector3(0.35f, -1f, -0.5f));
            float far = Mathf.Clamp(way.magnitude, 0.3f, 0.985f);
            way = way.normalized;
            hint = (hint - way * Vector3.Dot(hint, way)).normalized;
            const float lower = 1f - UpperArm;
            float cos = Mathf.Clamp((UpperArm * UpperArm + far * far - lower * lower) / (2f * UpperArm * far), -1f, 1f);
            Vector3 up = way * cos + hint * Mathf.Sqrt(1f - cos * cos), low = (way * far - up * UpperArm).normalized;
            Vector3 hinge = Vector3.Cross(up, low).normalized, straight = Own(Vector3.right);
            Quaternion rest = Quaternion.Inverse(Quaternion.LookRotation(straight, Vector3.Cross(straight, Vector3.forward)));
            Joint joint = left ? Joint.LeftUpperArm : Joint.RightUpperArm;
            pose.Turns[(int)joint] = Quaternion.LookRotation(up, hinge) * rest;
            Quaternion fore = Quaternion.LookRotation(low, hinge) * rest, hand = Quaternion.AngleAxis(palm * side, low) * fore;
            pose.Turns[(int)joint + 1] = Quaternion.AngleAxis(palm * side * 0.45f, low) * fore;
            pose.Turns[(int)joint + 2] = Quaternion.AngleAxis(droop, Vector3.Cross(low, hand * Vector3.down)) * hand;
        }

        /// <summary>Left and right change places.</summary>
        public static void Mirror(RigPose pose)
        {
            pose.Hips.x = -pose.Hips.x;
            for (int i = 0; i < pose.Turns.Length; i++) pose.Turns[i] = Flip(pose.Turns[i]);
            Swap(Joint.LeftShoulder, Joint.RightShoulder, 4);
            Swap(Joint.LeftUpperLeg, Joint.RightUpperLeg, 4);

            void Swap(Joint left, Joint right, int count)
            {
                for (int i = 0; i < count; i++)
                    (pose.Turns[(int)left + i], pose.Turns[(int)right + i]) = (pose.Turns[(int)right + i], pose.Turns[(int)left + i]);
            }
        }

        private static Quaternion Flip(Quaternion turn) => new Quaternion(turn.x, -turn.y, -turn.z, turn.w);

        /// <summary>The loop so many times over, with fewer frames a second: standing about needs no thirty.</summary>
        public static List<RigPose> Resample(List<RigPose> loop, int times, float from, float to)
        {
            int count = Mathf.RoundToInt(loop.Count * times * to / from);
            var frames = new List<RigPose>(count);
            for (int i = 0; i < count; i++)
            {
                float at = i * (float)loop.Count * times / count;
                int low = Mathf.FloorToInt(at);
                frames.Add(RigPose.Mix(loop[low % loop.Count], loop[(low + 1) % loop.Count], at - low));
            }
            return frames;
        }

        // ---- Standing about ----

        /// <summary>The old picture of a zombie, but the hands meet ahead of him instead of spreading.</summary>
        public static void StandArms(RigPose pose, float phase)
        {
            float slow = Wave(phase, 1), late = Wave(phase, 2, 0.3f);
            Trunk(pose, 6f + 2f * late, 3f * slow, 2.5f * slow);
            Head(pose, 5f + 3f * slow, 5f * late, 11f + 3f * slow);
            Hand(pose, true, new Vector3(-0.12f, -0.02f + 0.05f * slow, 0.93f), 80f, 32f + 8f * late);
            Hand(pose, false, new Vector3(-0.17f, -0.24f + 0.06f * late, 0.84f), 70f, 42f - 8f * slow);
        }

        /// <summary>One shoulder far down, everything hangs.</summary>
        public static void StandSlack(RigPose pose, float phase)
        {
            float slow = Wave(phase, 1), lag = Wave(phase, 1, -0.12f), breath = Wave(phase, 3);
            Shift(pose, 0.05f + 0.025f * slow, 0.02f, 0.02f);
            Trunk(pose, 13f + breath, 5f * lag, 9f + 3.5f * slow);
            Shoulder(pose, true, -12f, 6f);
            Shoulder(pose, false, 5f + breath, 2f);
            Head(pose, 24f + 3f * lag, 6f * slow - 6f, 15f + 6f * lag);
            Hand(pose, true, new Vector3(0.1f - 0.05f * lag, -0.97f, 0.12f + 0.03f * slow), 75f, 8f);
            Hand(pose, false, new Vector3(0.3f + 0.05f * lag, -0.9f, 0.04f), 55f, 14f);
        }

        /// <summary>Folded over, arms dangling, swinging from side to side.</summary>
        public static void StandBent(RigPose pose, float phase)
        {
            float slow = Wave(phase, 1), lag = Wave(phase, 1, -0.14f), quick = Wave(phase, 3, 0.2f);
            Shift(pose, 0.05f * lag, 0.045f, -0.09f);
            Trunk(pose, 38f + 2f * quick, 11f * slow, 4f * slow);
            Head(pose, 9f + 4f * quick, 9f * lag, 13f * lag);
            Hand(pose, true, new Vector3(0.1f - 0.16f * lag, -0.93f, 0.2f + 0.07f * slow), 60f, 6f);
            Hand(pose, false, new Vector3(0.1f + 0.16f * lag, -0.93f, 0.17f - 0.07f * slow), 70f, 6f);
        }

        /// <summary>One arm gropes for something that is not there, the other is dead.</summary>
        public static void StandReach(RigPose pose, float phase)
        {
            float slow = Wave(phase, 1), grope = Wave(phase, 2, 0.15f), fingers = Wave(phase, 5);
            Shift(pose, -0.03f - 0.015f * slow, 0.025f, 0.03f + 0.015f * grope);
            Trunk(pose, 10f + 2f * grope, 18f + 4f * slow, -4f + 2f * slow);
            Shoulder(pose, true, 4f, 12f);
            Head(pose, 3f, 6f * slow - 2f, -15f + 4f * grope);
            Hand(pose, true, new Vector3(0.03f + 0.12f * slow, -0.2f + 0.11f * grope, 0.88f), 72f, 26f + 12f * fingers);
            Hand(pose, false, new Vector3(0.16f, -0.93f, -0.16f - 0.03f * slow), 40f, 10f);
        }

        /// <summary>Head on the shoulder, a claw before the chest; something runs through him now and then.</summary>
        public static void StandTwitch(RigPose pose, float phase)
        {
            float slow = Wave(phase, 1, 0.3f), shiver = Wave(phase, 17),
                jerk = Pulse(phase, 0.2f, 0.09f) + 0.7f * Pulse(phase, 0.3f, 0.08f) - Pulse(phase, 0.71f, 0.1f);
            Shift(pose, -0.04f + 0.015f * slow, 0.025f, 0f);
            Trunk(pose, 9f + 3f * Mathf.Abs(jerk), -10f - 7f * jerk, -6f + 2f * slow - 2f * jerk);
            Shoulder(pose, false, 12f + 5f * jerk, 8f);
            Head(pose, 1f + 5f * jerk, 9f + 13f * jerk, 31f + 13f * jerk + 2f * slow);
            Hand(pose, false, new Vector3(-0.12f, -0.38f + 0.07f * jerk, 0.44f + 0.05f * jerk), 45f + 4f * shiver, 62f + 5f * shiver, new Vector3(0.9f, -0.7f, -0.3f));
            Hand(pose, true, new Vector3(0.27f, -0.92f, -0.06f + 0.09f * jerk), 95f, 12f + 3f * shiver);
        }

        // ---- Walking and hurrying ----

        public static void WalkArms(RigPose pose, float phase)
        {
            float beat = Beat(pose);
            Trunk(pose, 3f, 5f * beat, -2f * beat);
            Head(pose, 6f, -2f * beat, 9f - 3f * beat);
            Hand(pose, true, new Vector3(-0.1f, -0.06f - 0.05f * beat, 0.9f), 80f, 34f);
            Hand(pose, false, new Vector3(-0.16f, -0.26f + 0.06f * beat, 0.84f), 70f, 44f);
        }

        /// <summary>Drags himself along behind the lower shoulder.</summary>
        public static void WalkSlack(RigPose pose, float phase)
        {
            float beat = Beat(pose);
            Trunk(pose, 11f, 5f * beat, 7f + 4f * beat);
            Shoulder(pose, true, -10f, 6f);
            Head(pose, 20f, 3f * beat - 4f, 17f - 6f * beat);
            Hand(pose, true, new Vector3(0.16f, -0.95f, 0.12f - 0.12f * beat), 75f, 8f);
            Hand(pose, false, new Vector3(0.24f, -0.91f, 0.02f + 0.16f * beat), 55f, 14f);
        }

        public static void WalkBent(RigPose pose, float phase)
        {
            float beat = Beat(pose);
            Trunk(pose, 33f, 10f * beat, -4f * beat);
            Head(pose, 4f, -4f * beat, 12f * beat);
            Hand(pose, true, new Vector3(0.1f, -0.9f, 0.3f - 0.24f * beat), 60f, 6f);
            Hand(pose, false, new Vector3(0.12f, -0.9f, 0.26f + 0.24f * beat), 70f, 6f);
        }

        public static void WalkReach(RigPose pose, float phase)
        {
            float beat = Beat(pose);
            Trunk(pose, 7f, 15f + 5f * beat, -4f);
            Shoulder(pose, true, 5f, 12f);
            Head(pose, 3f, -3f, -14f + 4f * beat);
            Hand(pose, true, new Vector3(0.04f, -0.1f + 0.1f * beat, 0.92f), 76f, 26f - 10f * beat);
            Hand(pose, false, new Vector3(0.25f, -0.92f, -0.08f + 0.12f * beat), 40f, 10f);
        }

        /// <summary>Every step throws him; head on the shoulder, a claw before the chest.</summary>
        public static void WalkTwitch(RigPose pose, float phase)
        {
            float beat = Beat(pose), jerk = Pulse(phase, 0.35f, 0.22f);
            Trunk(pose, 8f, -7f - 8f * beat, 6f * beat - 3f);
            Shoulder(pose, false, 12f, 8f);
            Head(pose, 2f + 5f * jerk, 8f + 9f * jerk, 27f - 7f * beat + 9f * jerk);
            Hand(pose, false, new Vector3(-0.1f, -0.4f + 0.05f * beat, 0.45f), 45f, 60f, new Vector3(0.9f, -0.7f, -0.3f));
            Hand(pose, true, new Vector3(0.2f, -0.93f, 0.02f - 0.2f * beat), 90f, 14f);
        }

        public static void HurryArms(RigPose pose, float phase)
        {
            float beat = Beat(pose);
            Trunk(pose, 2f, 6f * beat, -3f * beat, 0.8f);
            Head(pose, 2f, -2f * beat, 8f - 5f * beat);
            Hand(pose, true, new Vector3(-0.1f, 0f - 0.1f * beat, 0.9f), 82f, 28f);
            Hand(pose, false, new Vector3(-0.15f, -0.16f + 0.1f * beat, 0.86f), 74f, 36f);
        }

        public static void HurrySlack(RigPose pose, float phase)
        {
            float beat = Beat(pose);
            Trunk(pose, 4f, 8f * beat, 6f + 5f * beat, 0.8f);
            Shoulder(pose, true, -10f, 4f);
            Head(pose, 13f, 2f * beat, 16f - 8f * beat);
            Hand(pose, true, new Vector3(0.14f, -0.93f, 0.08f - 0.26f * beat), 75f, 10f);
            Hand(pose, false, new Vector3(0.29f, -0.87f, 0.02f + 0.3f * beat), 55f, 16f);
        }

        /// <summary>Low, one hand clawing at the ground ahead, the other trailing.</summary>
        public static void HurryBent(RigPose pose, float phase)
        {
            float beat = Beat(pose);
            Trunk(pose, 21f, -6f + 9f * beat, -4f * beat, 0.8f);
            Head(pose, -4f, -4f * beat, 9f + 4f * beat);
            Hand(pose, true, new Vector3(0.06f, -0.56f + 0.06f * beat, 0.6f - 0.22f * beat), 62f, 34f);
            Hand(pose, false, new Vector3(0.28f, -0.82f, -0.34f + 0.14f * beat), 80f, 10f);
        }

        public static void HurryReach(RigPose pose, float phase)
        {
            float beat = Beat(pose);
            Trunk(pose, 4f, 16f + 6f * beat, -4f, 0.8f);
            Shoulder(pose, true, 6f, 14f);
            Head(pose, 0f, -3f, -12f + 5f * beat);
            Hand(pose, true, new Vector3(0.02f, 0.02f + 0.1f * beat, 0.95f), 78f, 18f - 14f * beat);
            Hand(pose, false, new Vector3(0.24f, -0.88f, -0.12f + 0.24f * beat), 45f, 12f);
        }

        /// <summary>Thrown from one foot to the other, a claw before the chest, the other arm flung about.</summary>
        public static void HurryReel(RigPose pose, float phase)
        {
            float beat = Beat(pose);
            Trunk(pose, 5f, -7f - 9f * beat, 8f * beat - 3f, 0.8f);
            Shoulder(pose, false, 11f, 8f);
            Head(pose, 2f, 7f, 25f - 11f * beat);
            Hand(pose, true, new Vector3(0.24f - 0.08f * beat, -0.82f, 0.1f - 0.42f * beat), 80f, 24f, new Vector3(0.7f, -0.6f, -0.6f));
            Hand(pose, false, new Vector3(-0.04f, -0.36f + 0.08f * beat, 0.5f + 0.08f * beat), 48f, 54f, new Vector3(0.8f, -0.8f, -0.3f));
        }

        // ---- Within reach of the prey, waiting for the next blow ----

        /// <summary>One shoulder pushed forward and the arm after it, snatching; the other hand claws before the chest.</summary>
        public static void CrowdReach(RigPose pose, float phase)
        {
            float lunge = Pulse(phase, 0.1f, 0.3f) + 0.8f * Pulse(phase, 0.55f, 0.28f), slow = Wave(phase, 1), claw = Wave(phase, 4, 0.2f);
            Shift(pose, -0.02f, 0.03f + 0.02f * lunge, 0.02f + 0.05f * lunge);
            Trunk(pose, 17f + 6f * lunge, 22f + 5f * lunge, -5f + 2f * slow);
            Shoulder(pose, true, 16f + 4f * lunge, 16f + 8f * lunge);
            Shoulder(pose, false, 14f, 10f);
            Head(pose, -6f - 5f * lunge, -4f, -14f + 5f * slow);
            Hand(pose, true, new Vector3(0.08f + 0.07f * slow, -0.12f + 0.07f * claw, 0.76f + 0.2f * lunge), 78f, 34f - 30f * lunge);
            Hand(pose, false, new Vector3(-0.06f, -0.48f + 0.07f * claw, 0.46f - 0.08f * lunge), 55f, 48f + 12f * claw, new Vector3(0.9f, -0.7f, -0.4f));
        }

        /// <summary>One hand paws at the prey from above, the other gropes for it lower down.</summary>
        public static void CrowdClaw(RigPose pose, float phase)
        {
            float paw = Pulse(phase, 0.04f, 0.3f) + 0.85f * Pulse(phase, 0.38f, 0.26f) + Pulse(phase, 0.7f, 0.28f), slow = Wave(phase, 1, 0.4f);
            Shift(pose, 0.02f, 0.03f + 0.015f * paw, 0.01f + 0.04f * paw);
            Trunk(pose, 15f + 6f * paw, -12f - 8f * paw, 7f - 5f * paw);
            Shoulder(pose, false, 20f - 6f * paw, 12f + 8f * paw);
            Shoulder(pose, true, 12f, 10f);
            Head(pose, -7f + 3f * paw, 5f, 15f - 6f * paw + 3f * slow);
            Hand(pose, false, new Vector3(0.16f - 0.12f * paw, 0.3f - 0.4f * paw, 0.52f + 0.32f * paw), 85f, 20f + 26f * paw, new Vector3(1f, -0.35f, -0.2f));
            Hand(pose, true, new Vector3(0.05f + 0.08f * slow, -0.6f, 0.62f), 60f, 26f);
        }

        /// <summary>Shoulder and teeth first, hands low.</summary>
        public static void CrowdPush(RigPose pose, float phase)
        {
            float snap = Pulse(phase, 0.16f, 0.12f) + 0.8f * Pulse(phase, 0.27f, 0.12f) + Pulse(phase, 0.68f, 0.14f), slow = Wave(phase, 1), press = Wave(phase, 2, 0.1f);
            Shift(pose, 0.03f * slow, 0.05f, -0.05f + 0.02f * press + 0.03f * snap);
            Trunk(pose, 33f + 2f * press + 3f * snap, -24f + 5f * slow, 5f + 4f * slow);
            Shoulder(pose, false, 18f, 18f);
            Shoulder(pose, true, 12f, 0f);
            Head(pose, -9f - 7f * snap, 6f + 6f * slow, 13f * slow + 4f);
            Hand(pose, false, new Vector3(0.04f, -0.62f + 0.06f * press, 0.5f + 0.08f * press), 50f, 34f);
            Hand(pose, true, new Vector3(0.24f, -0.8f, -0.02f - 0.08f * slow), 80f, 30f, new Vector3(0.8f, -0.2f, -0.9f));
        }

        /// <summary>Both hands for the throat, first one, then the other.</summary>
        public static void CrowdGrab(RigPose pose, float phase)
        {
            float first = Pulse(phase, 0.08f, 0.34f), second = Pulse(phase, 0.5f, 0.34f), slow = Wave(phase, 1);
            Shift(pose, 0.02f * slow, 0.03f, 0.02f + 0.03f * (first + second));
            Trunk(pose, 18f + 4f * (first + second), 9f * (first - second), 3f * slow);
            Shoulder(pose, true, 14f, 10f + 8f * first);
            Shoulder(pose, false, 14f, 10f + 8f * second);
            Head(pose, -7f, -3f * slow, 6f + 9f * slow);
            Hand(pose, true, new Vector3(-0.02f, -0.02f + 0.06f * slow, 0.7f + 0.24f * first), 62f, 34f - 22f * first, new Vector3(0.6f, -1f, -0.4f));
            Hand(pose, false, new Vector3(-0.08f, -0.26f - 0.05f * slow, 0.66f + 0.26f * second), 52f, 36f - 20f * second, new Vector3(0.7f, -1f, -0.4f));
        }

        // ---- Pushed, once through ----

        /// <summary>The chest is thrown back and the arms stay behind, then he folds over what he just got and comes up again.</summary>
        public static void StaggerBack(RigPose pose, float phase)
        {
            Shift(pose, Along(phase, 0f, 0f, 0.3f, 0.05f, 0.6f, -0.03f, 1f, 0f), Along(phase, 0f, 0.02f, 0.2f, 0.045f, 0.55f, 0.05f, 1f, 0.02f), Along(phase, 0f, 0.02f, 0.14f, 0.07f, 0.5f, -0.05f, 1f, 0f));
            Trunk(pose, Along(phase, 0f, -10f, 0.13f, -23f, 0.32f, -9f, 0.55f, 19f, 0.75f, 20f, 1f, 8f), Along(phase, 0f, 0f, 0.16f, -12f, 0.42f, 10f, 0.72f, -6f, 1f, 0f), Along(phase, 0f, 0f, 0.22f, 8f, 0.48f, -9f, 0.76f, 5f, 1f, 0f));
            Shoulder(pose, true, 8f, Along(phase, 0f, 6f, 0.15f, 18f, 0.6f, 0f, 1f, 4f));
            Shoulder(pose, false, 6f, Along(phase, 0f, 6f, 0.2f, 16f, 0.6f, 0f, 1f, 4f));
            // First the chin on the chest, then the head goes over.
            Head(pose, Along(phase, 0f, 14f, 0.1f, 27f, 0.29f, -16f, 0.52f, 14f, 0.75f, 27f, 1f, 10f), Along(phase, 0f, 0f, 0.3f, -8f, 0.6f, 7f, 1f, 0f), Along(phase, 0f, 4f, 0.32f, -15f, 0.62f, 12f, 1f, 8f));
            Hand(pose, true, Path(phase, 0f, 0.2f, -0.45f, 0.55f, 0.13f, 0.2f, -0.02f, 0.88f, 0.36f, 0.72f, -0.12f, 0.36f, 0.62f, 0.34f, -0.82f, 0.2f, 0.82f, 0.12f, -0.9f, 0.26f, 1f, 0.16f, -0.93f, 0.1f), 60f, 30f);
            Hand(pose, false, Path(phase, 0f, 0.25f, -0.5f, 0.45f, 0.17f, 0.3f, -0.2f, 0.82f, 0.42f, 0.8f, -0.32f, 0.12f, 0.68f, 0.3f, -0.85f, 0.12f, 0.86f, 0.1f, -0.9f, 0.3f, 1f, 0.2f, -0.92f, 0.12f), 60f, 26f);
        }

        /// <summary>The left shoulder is thrown back and spins him half round, one arm flying out behind, the other across the chest.</summary>
        public static void StaggerSpin(RigPose pose, float phase)
        {
            Shift(pose, Along(phase, 0f, 0f, 0.25f, 0.06f, 0.6f, -0.04f, 1f, 0f), Along(phase, 0f, 0.02f, 0.25f, 0.05f, 0.6f, 0.05f, 1f, 0.02f), Along(phase, 0f, 0f, 0.15f, 0.04f, 0.55f, -0.04f, 1f, 0f));
            Trunk(pose, Along(phase, 0f, -3f, 0.13f, -9f, 0.36f, 8f, 0.64f, 21f, 0.8f, 18f, 1f, 8f), Along(phase, 0f, -14f, 0.14f, -47f, 0.36f, -36f, 0.64f, 13f, 0.82f, 7f, 1f, 0f), Along(phase, 0f, 0f, 0.16f, 11f, 0.45f, -7f, 0.74f, 6f, 1f, 0f));
            Shoulder(pose, true, 10f, Along(phase, 0f, -6f, 0.15f, -20f, 0.6f, 4f, 1f, 4f));
            Shoulder(pose, false, 8f, Along(phase, 0f, 6f, 0.2f, 18f, 0.6f, 2f, 1f, 4f));
            // The head comes round later than the chest and goes too far.
            Head(pose, Along(phase, 0f, 6f, 0.3f, 8f, 0.62f, 27f, 1f, 9f), Along(phase, 0f, 0f, 0.09f, 6f, 0.3f, -46f, 0.58f, -14f, 0.78f, 9f, 1f, 0f), Along(phase, 0f, 0f, 0.3f, 17f, 0.62f, -10f, 1f, 7f));
            Hand(pose, true, Path(phase, 0f, 0.35f, -0.7f, -0.1f, 0.14f, 0.62f, -0.3f, -0.55f, 0.34f, 0.8f, -0.18f, -0.4f, 0.62f, 0.4f, -0.8f, 0.24f, 0.82f, 0.12f, -0.9f, 0.24f, 1f, 0.18f, -0.93f, 0.08f), 70f, 28f);
            Hand(pose, false, Path(phase, 0f, 0.1f, -0.55f, 0.45f, 0.16f, -0.38f, -0.26f, 0.7f, 0.38f, -0.2f, -0.42f, 0.62f, 0.64f, 0.5f, -0.72f, -0.06f, 0.84f, 0.2f, -0.9f, 0.06f, 1f, 0.18f, -0.93f, 0.1f), 60f, 30f);
        }

        /// <summary>Both hands up, then all of him after them. Before the hands arrive nothing may reach further than when they do.</summary>
        public static void Lunge(RigPose pose, float phase)
        {
            Shift(pose, 0f, Along(phase, 0f, 0.02f, 0.26f, 0.05f, 0.42f, 0.04f, 0.6f, 0.05f, 1f, 0.02f), Along(phase, 0f, 0f, 0.24f, -0.08f, 0.42f, 0.11f, 0.58f, 0.08f, 1f, 0f));
            Trunk(pose, Along(phase, 0f, 8f, 0.24f, -11f, 0.42f, 27f, 0.6f, 24f, 1f, 9f), Along(phase, 0f, 0f, 0.24f, 7f, 0.42f, -4f, 1f, 0f), Along(phase, 0f, 0f, 0.42f, 4f, 1f, 0f), 0.4f);
            Shoulder(pose, true, 14f, Along(phase, 0f, 4f, 0.24f, -8f, 0.42f, 24f, 1f, 6f));
            Shoulder(pose, false, 14f, Along(phase, 0f, 4f, 0.24f, -8f, 0.42f, 22f, 1f, 6f));
            Head(pose, Along(phase, 0f, 2f, 0.24f, 6f, 0.42f, -10f, 0.7f, 0f, 1f, 5f), 0f, Along(phase, 0f, 8f, 0.42f, -9f, 1f, 8f));
            Hand(pose, true, Path(phase, 0f, 0.12f, -0.4f, 0.55f, 0.22f, 0.42f, 0.42f, 0.22f, 0.42f, -0.02f, 0.06f, 0.97f, 0.56f, -0.1f, -0.16f, 0.86f, 0.76f, 0.02f, -0.6f, 0.6f, 1f, 0.1f, -0.6f, 0.45f), Along(phase, 0f, 60f, 0.42f, 84f, 1f, 60f), Along(phase, 0f, 30f, 0.24f, -14f, 0.42f, 6f, 0.56f, 44f, 1f, 32f), new Vector3(1f, -0.5f, -0.3f));
            Hand(pose, false, Path(phase, 0f, 0.12f, -0.5f, 0.5f, 0.24f, 0.48f, 0.3f, 0.2f, 0.42f, -0.06f, -0.1f, 0.95f, 0.56f, -0.12f, -0.28f, 0.84f, 0.76f, 0.04f, -0.66f, 0.55f, 1f, 0.12f, -0.62f, 0.42f), Along(phase, 0f, 60f, 0.42f, 80f, 1f, 60f), Along(phase, 0f, 30f, 0.24f, -12f, 0.42f, 8f, 0.56f, 46f, 1f, 32f), new Vector3(1f, -0.5f, -0.3f));
        }

        // ---- Waiting for a turn: round the prey, which is always at the left ----

        /// <summary>Chest and face turned to the prey, one hand after it.</summary>
        public static void ProwlReach(RigPose pose, float phase)
        {
            float beat = Beat(pose);
            Trunk(pose, 9f, -42f + 6f * beat, -4f, 0.8f);
            Shoulder(pose, true, 12f, 0f);
            Head(pose, -2f, -76f + 3f * beat, 10f - 3f * beat);
            Hand(pose, true, new Vector3(0.84f, -0.12f + 0.06f * beat, 0.32f), 78f, 24f);
            Hand(pose, false, new Vector3(-0.16f, -0.52f, 0.46f - 0.08f * beat), 50f, 40f, new Vector3(0.9f, -0.7f, -0.3f));
        }

        /// <summary>Stooped, both hands low and ready.</summary>
        public static void ProwlLow(RigPose pose, float phase)
        {
            float beat = Beat(pose);
            Trunk(pose, 22f, -34f + 8f * beat, 3f * beat, 0.7f);
            Shoulder(pose, true, 10f, 6f);
            Shoulder(pose, false, 14f, 6f);
            Head(pose, -6f, -73f, -8f + 5f * beat);
            Hand(pose, true, new Vector3(0.42f, -0.64f - 0.05f * beat, 0.42f - 0.16f * beat), 60f, 34f);
            Hand(pose, false, new Vector3(0f, -0.6f, 0.6f + 0.18f * beat), 58f, 30f);
        }

        /// <summary>Only the head turns, and it never lets go; the arms fly along.</summary>
        public static void ProwlStare(RigPose pose, float phase)
        {
            float beat = Beat(pose);
            Trunk(pose, 4f, -27f + 9f * beat, 4f + 6f * beat, 0.7f);
            Shoulder(pose, true, 12f, 0f);
            Shoulder(pose, false, -6f, 0f);
            Head(pose, 5f, -78f, 21f - 6f * beat);
            Hand(pose, true, new Vector3(0.24f, -0.9f, 0.04f - 0.24f * beat), 75f, 12f);
            Hand(pose, false, new Vector3(0.26f, -0.88f, 0.06f + 0.26f * beat), 60f, 16f);
        }

        /// <summary>Goes round the prey sideways, one hand always after it.</summary>
        public static void Circle(RigPose pose, float phase)
        {
            float slow = Wave(phase, 1), claw = Wave(phase, 2, 0.2f);
            Trunk(pose, 9f, 16f + 4f * slow, 0f, 0.7f);
            Shoulder(pose, true, 6f, 12f);
            Head(pose, 0f, -4f, -10f + 5f * slow);
            Hand(pose, true, new Vector3(0.06f, -0.14f + 0.08f * claw, 0.84f), 76f, 28f + 10f * claw);
            Hand(pose, false, new Vector3(0.02f, -0.62f, 0.4f + 0.07f * claw), 55f, 42f, new Vector3(0.9f, -0.7f, -0.4f));
        }
    }
}
