using System;
using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>The joints every humanoid skeleton of the game has. Parents come before their children.</summary>
    public enum BodyJoint
    {
        Hips, Spine, Chest, UpperChest, Neck, Head,
        LeftShoulder, LeftUpperArm, LeftLowerArm, LeftHand, RightShoulder, RightUpperArm, RightLowerArm, RightHand,
        LeftUpperLeg, LeftLowerLeg, LeftFoot, LeftToes, RightUpperLeg, RightLowerLeg, RightFoot, RightToes, Count
    }

    public enum SurvivorMotion { Idle, Walk, Jog, Sprint, CrouchIdle, CrouchWalk, Air, Aim, Kneel, Fall, Hit, Count }

    /// <summary>One moment of a body, independent of whose skeleton shows it.</summary>
    public sealed class SurvivorPose
    {
        public const int JointCount = (int)BodyJoint.Count;

        /// <summary>In leg lengths, from the point on the ground under the body.</summary>
        public Vector3 Hips;
        /// <summary>World rotation of each joint away from a T-pose that looks along +Z.</summary>
        public readonly Quaternion[] Turns = new Quaternion[JointCount];

        public Quaternion this[BodyJoint joint]
        {
            get => Turns[(int)joint];
            set => Turns[(int)joint] = value;
        }

        public void TurnAround(Quaternion yaw)
        {
            Hips = yaw * Hips;
            for (int i = 0; i < JointCount; i++) Turns[i] = yaw * Turns[i];
        }

        public void Blend(SurvivorPose other, float weight)
        {
            if (weight <= 0f) return;
            Hips = Vector3.Lerp(Hips, other.Hips, weight);
            for (int i = 0; i < JointCount; i++) Turns[i] = Quaternion.Slerp(Turns[i], other.Turns[i], weight);
        }
    }

    [Serializable]
    public struct SurvivorClip
    {
        public string Name;
        public int Start, Count;
        public bool Loop;
        public float Seconds;
        /// <summary>Leg lengths that one round of a walk covers; 0 for everything else.</summary>
        public float Stride;
    }

    /// <summary>The clips of the survivors as joint turns, so one copy serves six bodies of different size. Baked by SurvivorMotionBaker.</summary>
    public sealed class SurvivorMotionAsset : ScriptableObject
    {
        [SerializeField] private SurvivorClip[] _clips;
        [SerializeField, HideInInspector] private Vector3[] _hips;
        [SerializeField, HideInInspector] private Quaternion[] _turns;

        public ref readonly SurvivorClip Clip(SurvivorMotion motion) => ref _clips[(int)motion];

        internal void Write(SurvivorClip[] clips, Vector3[] hips, Quaternion[] turns)
        {
            _clips = clips;
            _hips = hips;
            _turns = turns;
        }

        public void Sample(SurvivorMotion motion, float seconds, SurvivorPose into)
        {
            ref readonly SurvivorClip clip = ref _clips[(int)motion];
            float at = clip.Loop ? Mathf.Repeat(seconds / clip.Seconds, 1f) * clip.Count : Mathf.Clamp01(seconds / clip.Seconds) * (clip.Count - 1);
            int a = Mathf.Min((int)at, clip.Count - 1), b = clip.Loop ? (a + 1) % clip.Count : Mathf.Min(a + 1, clip.Count - 1);
            float t = at - a;
            a += clip.Start;
            b += clip.Start;
            into.Hips = Vector3.Lerp(_hips[a], _hips[b], t);
            a *= SurvivorPose.JointCount;
            b *= SurvivorPose.JointCount;
            for (int i = 0; i < SurvivorPose.JointCount; i++) into.Turns[i] = Quaternion.Slerp(_turns[a + i], _turns[b + i], t);
        }
    }
}
