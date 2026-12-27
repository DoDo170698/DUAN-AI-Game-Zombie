using System;
using System.Collections.Generic;
using GameZombie.Host;
using UnityEngine;

namespace GameZombie.Editor
{
    /// <summary>How a palm lies on a gun, in the space of the gun: where, which way it faces, which way the knuckles point.</summary>
    internal struct Hold
    {
        public Vector3 Point, Palm, Knuckles;
        public Hold(Vector3 point, Vector3 palm, Vector3 knuckles) { Point = point; Palm = palm.normalized; Knuckles = knuckles.normalized; }
    }

    /// <summary>A hand of any skeleton that is laid on a gun at build time: its fingers close until they touch the colliders.</summary>
    internal sealed class HandPoser
    {
        private static int LayerMask => 1 << GameLayers.ViewModel;

        public readonly Transform Upper, Elbow, Forearm, Hand;
        /// <summary>Index finger first, thumb last, three joints each.</summary>
        public readonly Transform[][] Fingers;
        // Fingertips in the space of the last joint; the files have no bone there and its last axes point anywhere.
        private readonly Vector3[] _tips;
        // In the space of the hand.
        private readonly Vector3 _knuckles, _palm, _palmPoint;

        /// <summary>Directions and the middle of the palm are given in the world, for the pose the hand is in right now.</summary>
        public HandPoser(Transform upper, Transform elbow, Transform forearm, Transform hand, Transform[][] fingers, SkinnedMeshRenderer skin,
            Vector3 knuckles, Vector3 palm, Vector3 palmPoint)
        {
            Upper = upper;
            Elbow = elbow;
            Forearm = forearm;
            Hand = hand;
            Fingers = fingers;
            _tips = Array.ConvertAll(fingers, finger => Tip(skin, finger[2]));
            _knuckles = hand.InverseTransformDirection(knuckles);
            _palm = hand.InverseTransformDirection(palm);
            _palmPoint = hand.InverseTransformPoint(palmPoint) + _palm * 0.02f;
        }

        private static Vector3 Tip(SkinnedMeshRenderer skin, Transform joint)
        {
            Mesh mesh = skin.sharedMesh;
            int bone = Array.IndexOf(skin.bones, joint);
            BoneWeight[] weights = mesh.boneWeights;
            Vector3[] points = mesh.vertices;
            Vector3 sum = Vector3.zero;
            int count = 0;
            for (int i = 0; i < points.Length; i++)
                if (weights[i].boneIndex0 == bone && weights[i].weight0 > 0.7f)
                {
                    sum += mesh.bindposes[bone].MultiplyPoint3x4(points[i]);
                    count++;
                }
            if (count == 0) throw new InvalidOperationException("No skin on " + joint.name);
            // The middle of the last joint's skin lies halfway along it.
            return sum / count * 2f;
        }

        /// <summary>End of joint j of a finger in the world.</summary>
        private Vector3 End(int f, int j) => j < 2 ? Fingers[f][j + 1].position : Fingers[f][2].TransformPoint(_tips[f] * 0.85f);

        public Quaternion[] Rotations()
        {
            var all = new List<Quaternion>();
            foreach (Transform[] finger in Fingers)
                foreach (Transform joint in finger) all.Add(joint.localRotation);
            return all.ToArray();
        }

        public Transform[] Joints()
        {
            var all = new List<Transform>();
            foreach (Transform[] finger in Fingers) all.AddRange(finger);
            return all.ToArray();
        }

        /// <summary>Puts the palm on the gun.</summary>
        public void Place(in Hold hold)
        {
            Vector3 knuckles = Vector3.ProjectOnPlane(hold.Knuckles, hold.Palm).normalized;
            Quaternion rotation = Quaternion.LookRotation(knuckles, hold.Palm) * Quaternion.Inverse(Quaternion.LookRotation(_knuckles, _palm));
            Hand.SetPositionAndRotation(hold.Point - rotation * _palmPoint, rotation);
        }

        /// <summary>Every joint of the four fingers bent by the same share of a loose fist; the thumb keeps its rest pose.</summary>
        public void Relax(float share)
        {
            for (int f = 0; f < 4; f++) Bend(f, new Vector3(38f, 48f, 30f) * share);
        }

        private Vector3 Hinge() => Hand.TransformDirection(Vector3.Cross(_knuckles, _palm)).normalized;

        /// <summary>Sets the angle of each joint to the bone before it; zero is a straight finger.</summary>
        private void Bend(int f, Vector3 degrees)
        {
            Vector3 hinge = Hinge();
            Transform[] finger = Fingers[f];
            float before = 0f;
            for (int j = 0; j < 3; j++)
            {
                Vector3 straight = Vector3.ProjectOnPlane(Hand.TransformDirection(_knuckles), hinge), now = Vector3.ProjectOnPlane(End(f, j) - finger[j].position, hinge);
                before += degrees[j];
                finger[j].rotation = Quaternion.AngleAxis(before - Vector3.SignedAngle(straight, now, hinge), hinge) * finger[j].rotation;
            }
        }

        /// <summary>
        /// Closes the fingers from straight in small steps; a joint stops when anything beyond it touches the gun.
        /// thumbAlong: the ways the three bones of the thumb point in, for a thumb that lies along the gun instead of folding.
        /// </summary>
        public void Close(Vector3? index, Vector3[] thumbAlong = null)
        {
            Physics.SyncTransforms();
            Vector3 hinge = Hinge();
            for (int f = 0; f < 4; f++) Bend(f, Straight);
            // The hand backs off until the straight fingers lie on the surface instead of in it.
            for (int step = 0; step < 20 && Sunk(); step++) Hand.position -= Hand.TransformDirection(_palm) * 0.0015f;
            for (int f = 0; f < 4; f++)
            {
                if (f == 0 && index.HasValue)
                {
                    Bend(f, index.Value);
                    continue;
                }
                Curl(f, new[] { hinge, hinge, hinge }, new Vector3(82f, 95f, 62f), 0.0075f);
            }
            Transform[] thumb = Fingers[4];
            if (thumbAlong != null)
            {
                for (int j = 0; j < 3; j++) thumb[j].rotation = Quaternion.FromToRotation(End(4, j) - thumb[j].position, thumbAlong[j]) * thumb[j].rotation;
                // Both thumbs lie on the left side: turned away to the left until they only touch.
                for (int step = 0; step < 20 && Touches(4, 0, 0.0088f); step++) thumb[0].rotation = Quaternion.AngleAxis(-2f, Vector3.up) * thumb[0].rotation;
                return;
            }
            // The thumb folds across the palm instead of along the fingers, and first gets out of the gun.
            Vector3 fold = Hand.TransformDirection(_palm) + Hand.TransformDirection(_knuckles) * 0.35f;
            var hinges = new Vector3[3];
            for (int j = 0; j < 3; j++) hinges[j] = Vector3.Cross(End(4, j) - thumb[j].position, fold).normalized;
            for (int step = 0; step < 14 && Touches(4, 0, 0.0095f); step++) thumb[0].rotation = Quaternion.AngleAxis(-3f, hinges[0]) * thumb[0].rotation;
            Curl(4, hinges, new Vector3(40f, 32f, 32f), 0.0095f);
        }

        /// <summary>Balls along the fingers, for the other hand to close on. The caller removes them.</summary>
        public GameObject Solid()
        {
            var solid = new GameObject("Fingers") { layer = GameLayers.ViewModel };
            for (int f = 0; f < 5; f++)
                for (int j = 0; j < 3; j++)
                    for (int i = 0; i <= 4; i++)
                    {
                        var ball = solid.AddComponent<SphereCollider>();
                        ball.center = Vector3.Lerp(Fingers[f][j].position, End(f, j), i * 0.25f);
                        ball.radius = 0.0075f;
                    }
            return solid;
        }

        private static readonly Vector3 Straight = new Vector3(-8f, 6f, 6f);

        private bool Sunk()
        {
            for (int f = 0; f < 4; f++)
                if (Touches(f, 0, 0.0085f)) return true;
            return false;
        }

        private void Curl(int f, Vector3[] hinges, Vector3 most, float radius)
        {
            const float step = 2f;
            Transform[] finger = Fingers[f];
            var bent = Vector3.zero;
            var held = new bool[3];
            for (int turn = 0; turn < 60; turn++)
                for (int j = 0; j < 3; j++)
                {
                    if (held[j] || bent[j] >= most[j]) continue;
                    Quaternion before = finger[j].rotation;
                    finger[j].rotation = Quaternion.AngleAxis(step, hinges[j]) * before;
                    bent[j] += step;
                    if (!Touches(f, j, radius)) continue;
                    finger[j].rotation = before;
                    held[j] = true;
                }
        }

        private bool Touches(int f, int from, float radius)
        {
            for (int j = from; j < 3; j++)
            {
                Vector3 a = Fingers[f][j].position, b = End(f, j);
                // The root of the bending bone lies on the gun anyway.
                for (int i = j == from ? 2 : 1; i <= 4; i++)
                    if (Physics.CheckSphere(Vector3.Lerp(a, b, i * 0.25f), radius, LayerMask, QueryTriggerInteraction.Ignore)) return true;
            }
            return false;
        }
    }
}
