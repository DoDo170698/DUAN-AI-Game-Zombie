using System;
using System.Collections.Generic;
using UnityEngine;
using Joint = GameZombie.Client.BodyJoint;

namespace GameZombie.Editor
{
    /// <summary>One frame of a body, independent of whose skeleton it came from.</summary>
    internal sealed class RigPose
    {
        /// <summary>Metres, in units of the leg length of the skeleton it was read from.</summary>
        public Vector3 Hips;
        /// <summary>World rotation of each joint away from the common T-pose.</summary>
        public readonly Quaternion[] Turns = new Quaternion[(int)Joint.Count];

        public static RigPose Mix(RigPose a, RigPose b, float t)
        {
            var result = new RigPose { Hips = Vector3.Lerp(a.Hips, b.Hips, t) };
            for (int i = 0; i < result.Turns.Length; i++) result.Turns[i] = Quaternion.Slerp(a.Turns[i], b.Turns[i], t);
            return result;
        }

        public void TurnAround(Quaternion yaw)
        {
            Hips = yaw * Hips;
            for (int i = 0; i < Turns.Length; i++) Turns[i] = yaw * Turns[i];
        }
    }

    /// <summary>
    /// A skeleton in the scene with its joints named and its rest pose straightened to a T, the way Unity's Humanoid does
    /// it, but without muscle limits and without an import step that a batch run cannot check.
    /// </summary>
    internal sealed class ZombieRig
    {
        // In the order of Joint.
        public static readonly string[] Rocketbox = Expand("Bip01 ", "Pelvis,Spine,Spine1,Spine2,Neck,Head",
            "L Clavicle,L UpperArm,L Forearm,L Hand,R Clavicle,R UpperArm,R Forearm,R Hand",
            "L Thigh,L Calf,L Foot,L Toe0,R Thigh,R Calf,R Foot,R Toe0");
        public static readonly string[] Pxltiger = Expand("Base Human", "Pelvis_01,Spine1_06,Spine2_00,Ribcage_07,Neck_08,Head_09",
            "LArmCollarbone_033,LArmUpperarm_034,LArmForearm_035,LArmPalm_036,RArmCollarbone_015,RArmUpperarm_016,RArmForearm_017,RArmPalm_018",
            "LLegThigh_051,LLegCalf_052,LLegFoot_053,LLegDigit11_054,RThigh_02,RCalf_03,RFoot_04,RDigit11_05");
        public static readonly string[] Style100 = Expand("", "Hips,Spine,Spine2,Spine3,Neck,Head",
            "LeftShoulder,LeftArm,LeftForeArm,LeftHand,RightShoulder,RightArm,RightForeArm,RightHand",
            "LeftUpLeg,LeftLeg,LeftFoot,LeftToeBase,RightUpLeg,RightLeg,RightFoot,RightToeBase");
        public static readonly string[] Quaternius = Expand("", "pelvis,spine_01,spine_02,spine_03,neck_01,Head",
            "clavicle_l,upperarm_l,lowerarm_l,hand_l,clavicle_r,upperarm_r,lowerarm_r,hand_r",
            "thigh_l,calf_l,foot_l,ball_l,thigh_r,calf_r,foot_r,ball_r");

        public readonly GameObject Root;
        public readonly Transform[] Joints = new Transform[(int)Joint.Count];
        /// <summary>World rotations of the straightened rest pose.</summary>
        private readonly Quaternion[] _straight = new Quaternion[(int)Joint.Count];
        public Quaternion[] Straight => _straight;
        public readonly float LegLength;

        private static string[] Expand(string prefix, params string[] lists) =>
            Array.ConvertAll(string.Join(",", lists).Split(','), name => prefix + name);

        /// <summary>The object must stand at the origin, freshly instantiated.</summary>
        public ZombieRig(GameObject root, string[] names)
        {
            Root = root;
            var all = new Dictionary<string, Transform>();
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) all[t.name] = t;
            for (int i = 0; i < Joints.Length; i++)
                Joints[i] = all.TryGetValue(names[i], out Transform t) ? t : throw new InvalidOperationException(root.name + " has no bone " + names[i]);
            if (names == Style100)
            {
                // The files hold the first frame instead of a rest pose. Without rotations the skeleton stands in a T,
                // except for the arms, whose bones run along +Y.
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) t.localRotation = Quaternion.identity;
                Joints[(int)Joint.LeftShoulder].localRotation = Quaternion.Euler(0f, 0f, 90f);
                Joints[(int)Joint.RightShoulder].localRotation = Quaternion.Euler(0f, 0f, -90f);
            }
            // The Quaternius file looks along -Z.
            if (Position(Joint.LeftUpperArm).x > Position(Joint.RightUpperArm).x) root.transform.rotation = Quaternion.Euler(0f, 180f, 0f) * root.transform.rotation;
            for (int i = 0; i < Joints.Length; i++) _straight[i] = Joints[i].rotation;
            Straighten(Joint.LeftUpperArm, Vector3.left);
            Straighten(Joint.RightUpperArm, Vector3.right);
            Straighten(Joint.LeftUpperLeg, Vector3.down);
            Straighten(Joint.RightUpperLeg, Vector3.down);
            LegLength = Length(Joint.LeftUpperLeg) + Length(Joint.LeftLowerLeg);
        }

        public Vector3 Position(Joint joint) => Joints[(int)joint].position;

        private float Length(Joint joint) => Vector3.Distance(Position(joint), Position(joint + 1));

        // Upper bone, lower bone, then the hand or foot. The end keeps its rest angle to the lower bone; a foot stays flat.
        private void Straighten(Joint upper, Vector3 direction)
        {
            var toUpper = Quaternion.FromToRotation(Position(upper + 1) - Position(upper), direction);
            var toLower = Quaternion.FromToRotation(Position(upper + 2) - Position(upper + 1), direction);
            _straight[(int)upper] = toUpper * _straight[(int)upper];
            _straight[(int)upper + 1] = toLower * _straight[(int)upper + 1];
            if (direction != Vector3.down) _straight[(int)upper + 2] = toLower * _straight[(int)upper + 2];
        }

        public RigPose Read()
        {
            var pose = new RigPose { Hips = Joints[0].position / LegLength };
            for (int i = 0; i < Joints.Length; i++) pose.Turns[i] = Joints[i].rotation * Quaternion.Inverse(_straight[i]);
            return pose;
        }

        public void Apply(RigPose pose)
        {
            Joints[0].position = pose.Hips * LegLength;
            // Parents come before children in Joint.
            for (int i = 0; i < Joints.Length; i++) Joints[i].rotation = pose.Turns[i] * _straight[i];
        }
    }
}
