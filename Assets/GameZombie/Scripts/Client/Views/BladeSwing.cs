using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>
    /// How a blade cuts, for the hands of the player and for the bodies of the others. The match wounds the zombies in the
    /// moment a blow begins, so nobody draws back first: the blade leaves from where it is and points straight ahead after
    /// Meets. The first blow falls from the right to the left and the hand waits there; the next one comes back from there,
    /// and if there is none the hand returns. Space: x right, y up, z ahead. The sharp edge of a blade is its -Y.
    /// </summary>
    internal struct BladeSwing
    {
        /// <summary>How far an arm goes along with the blade.</summary>
        public readonly struct Arc
        {
            /// <summary>What the hand swings around, in the space of the pose, and how far away from it the hand is.</summary>
            public readonly Vector3 Centre;
            public readonly float Reach;
            /// <summary>The part of the turn that the arm makes; the wrist adds the rest.</summary>
            public readonly float Share;

            public Arc(Vector3 centre, float reach, float share)
            {
                Centre = centre;
                Reach = reach;
                Share = share;
            }
        }

        /// <summary>One cut: a plane, the way through it and the right arm that goes with it.</summary>
        private struct Stroke
        {
            /// <summary>The way to the right in the plane of the cut.</summary>
            public Vector3 Right;
            /// <summary>Degrees from straight ahead, positive = to the right.</summary>
            public float From, To;
            /// <summary>Degrees the arm is ahead of the blade, which is dragged along.</summary>
            public float Lead;
            /// <summary>Metres this cut passes below the other one: the back of the hand hides more than the palm.</summary>
            public float Lower;
            /// <summary>From the wrist to the elbow at the start, on the mark and at the end.</summary>
            public Vector3 ElbowFrom, ElbowMeets, ElbowTo;
        }

        /// <summary>Seconds until the blade is on its mark.</summary>
        public const float Meets = 0.065f;
        private const float CutSeconds = 0.18f, LeaveSeconds = 0.05f, FullTurn = 64f;
        /// <summary>The wrist lifts the blade out of the plane of the arm: a blade that points straight at somebody is hard to see.</summary>
        private const float Lift = 0.55f;
        /// <summary>The first blow goes over into the guard on the left between these seconds and is home between those.</summary>
        private const float GuardFrom = 0.13f, GuardTo = 0.38f, WaitsUntil = 0.66f, HomeAgain = 1f;
        private const float BackHomeFrom = 0.15f, BackHomeAgain = 0.5f;

        private static readonly Stroke First = new Stroke
        {
            Right = new Vector3(0.9f, 0.436f, 0f), From = 58f, To = -64f, Lead = -10f,
            ElbowFrom = new Vector3(0.35f, -0.6f, -0.7f), ElbowMeets = new Vector3(0.7f, -0.3f, -0.65f), ElbowTo = new Vector3(0.92f, -0.3f, 0f)
        };

        private static readonly Stroke Back = new Stroke
        {
            Right = new Vector3(0.92f, -0.392f, 0f), From = -58f, To = 48f, Lead = 26f, Lower = 0.05f,
            ElbowFrom = new Vector3(0.6f, -0.4f, -0.7f), ElbowMeets = new Vector3(-0.35f, -0.75f, -0.5f), ElbowTo = new Vector3(-0.85f, -0.55f, -0.15f)
        };

        private float _since, _side, _fromSide;
        private bool _running, _back, _known, _leaves;
        private Vector3 _position, _fromPosition, _elbow, _fromElbow;
        private Quaternion _rotation, _fromRotation;

        /// <summary>1 = the hand is as far on the right as a cut goes, -1 = across the chest on the left.</summary>
        public float Side => _side;
        /// <summary>A blow has begun, but the blade is not on its mark yet.</summary>
        public bool OnItsWay => _running && _since < Meets;

        public void Start()
        {
            _back = _running && !_back && _since < WaitsUntil + 0.1f;
            _leaves = _known;
            _fromPosition = _position;
            _fromRotation = _rotation;
            _fromElbow = _elbow;
            _fromSide = _side;
            _since = 0f;
            _running = true;
        }

        public void Step(float dt)
        {
            if (_running) _since += dt;
        }

        /// <summary>pose: how the blade is held without a blow.</summary>
        public void Apply(ref ViewModelPose pose, in Arc arc)
        {
            float side = 0f;
            if (_running)
            {
                Cut(CutPart(_since), _back, arc, out Vector3 hand, out Quaternion blade, out Vector3 elbow, out side);
                if (_leaves)
                {
                    float left = WeaponViewModel.Ease(WeaponViewModel.Between(_since, 0f, LeaveSeconds));
                    hand = Vector3.Lerp(_fromPosition, hand, left);
                    blade = Quaternion.Slerp(_fromRotation, blade, left);
                    elbow = Vector3.Lerp(_fromElbow, elbow, left);
                    side = Mathf.Lerp(_fromSide, side, left);
                }
                float home;
                if (_back) home = WeaponViewModel.Between(_since, BackHomeFrom, BackHomeAgain);
                else
                {
                    float guard = WeaponViewModel.Ease(WeaponViewModel.Between(_since, GuardFrom, GuardTo));
                    hand = Vector3.Lerp(hand, arc.Centre + new Vector3(-0.2f, -0.07f, 0.36f), guard);
                    blade = Quaternion.Slerp(blade, Quaternion.LookRotation(new Vector3(-0.3f, 0.75f, 0.58f), new Vector3(-0.45f, 0.4f, -0.8f)), guard);
                    elbow = Vector3.Lerp(elbow, Back.ElbowFrom, guard);
                    side = Mathf.Lerp(side, -0.8f, guard);
                    home = WeaponViewModel.Between(_since, WaitsUntil, HomeAgain);
                }
                _running = home < 1f;
                home = WeaponViewModel.Ease(home);
                // On its way back the blade sinks out of the picture and comes up again on the right.
                pose.Position = Vector3.Lerp(hand, pose.Position, home) + Vector3.down * ((_back ? 0.06f : 0.24f) * Mathf.Sin(home * Mathf.PI));
                pose.Rotation = Quaternion.Slerp(blade, pose.Rotation, home);
                pose.RightToElbow = Vector3.Lerp(elbow, pose.RightToElbow, home);
                side *= 1f - home;
            }
            _position = pose.Position;
            _rotation = pose.Rotation;
            _elbow = pose.RightToElbow;
            _side = side;
            _known = true;
        }

        /// <summary>From 0 to 1: gathers speed, is fastest where the blade meets its mark and runs out softly.</summary>
        internal static float CutPart(float since)
        {
            float t = Mathf.Clamp01(since / CutSeconds), rest = 1f - t * Mathf.Sqrt(t);
            return 1f - rest * rest * rest;
        }

        /// <summary>One moment of a cut. The edge always goes first.</summary>
        internal static void Cut(float part, bool back, in Arc arc, out Vector3 hand, out Quaternion blade, out Vector3 elbow, out float side)
        {
            ref readonly Stroke stroke = ref back ? ref Back : ref First;
            Vector3 ahead = Vector3.forward * Mathf.Sqrt(1f - Lift * Lift) + Vector3.Cross(Vector3.forward, stroke.Right) * Lift;
            float degrees = Mathf.Lerp(stroke.From, stroke.To, part), turn = degrees * Mathf.Deg2Rad;
            Vector3 toTheRight = stroke.Right * Mathf.Cos(turn) - ahead * Mathf.Sin(turn);
            blade = Quaternion.LookRotation(stroke.Right * Mathf.Sin(turn) + ahead * Mathf.Cos(turn), back ? -toTheRight : toTheRight);
            float arm = (degrees + stroke.Lead) * arc.Share * Mathf.Deg2Rad;
            hand = arc.Centre + (stroke.Right * Mathf.Sin(arm) + Vector3.forward * Mathf.Cos(arm)) * arc.Reach + Vector3.down * stroke.Lower;
            elbow = Vector3.Lerp(Vector3.Lerp(stroke.ElbowFrom, stroke.ElbowMeets, part), Vector3.Lerp(stroke.ElbowMeets, stroke.ElbowTo, part), part);
            side = degrees / FullTurn;
        }
    }
}
