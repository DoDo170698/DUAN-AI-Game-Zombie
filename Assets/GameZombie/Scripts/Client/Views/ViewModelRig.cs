using System;
using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>What a gun and the hands on it look like at one moment. Positions are metres in the space of the gun.</summary>
    public struct ViewModelPose
    {
        /// <summary>Of the grip, in camera space.</summary>
        public Vector3 Position;
        public Quaternion Rotation;
        /// <summary>Bolt, slide or pump, 0 = forward, 1 = all the way back.</summary>
        public float Slide;
        public float Trigger, Hammer;
        public Vector3 MagazineOffset;
        public Quaternion MagazineTilt;
        public bool MagazineShown;
        /// <summary>Left hand: 0 = on the gun, 1 = on the magazine or shell.</summary>
        public float LeftOnMagazine;
        /// <summary>1 = fingers off whatever the left hand holds.</summary>
        public float LeftOpen;
        /// <summary>Moves the left hand off its hold, in the space of the gun.</summary>
        public Vector3 LeftShift;
        /// <summary>1 = the hand is on the gun, 0 = the arm stays as the body holds it. Bodies seen from outside only.</summary>
        public float RightHold, LeftHold;
        /// <summary>From the right wrist to the elbow, in camera space; zero = as the model wants it. First person only.</summary>
        public Vector3 RightToElbow;
        /// <summary>Moves the right hand off its hold, in the space of the gun: to the bolt and back.</summary>
        public Vector3 RightShift;
        /// <summary>1 = the left hand is somewhere else altogether, with something to throw: where, and turned with the knuckles
        /// along +Z and the thumb along +Y, both in camera space. First person only.</summary>
        public float LeftAway;
        public Vector3 LeftPlace;
        public Quaternion LeftTurn;

        public static ViewModelPose At(Vector3 position, Quaternion rotation) => new ViewModelPose
            { Position = position, Rotation = rotation, MagazineTilt = Quaternion.identity, MagazineShown = true, RightHold = 1f, LeftHold = 1f };
    }

    /// <summary>
    /// One gun and the two arms that hold it: moving parts, sockets, and two-bone arms that follow the gun. Built by
    /// WeaponArtBuilder. In first person it has arms of its own, whose shoulders belong to the camera (WeaponViewModel); on
    /// a survivor's body it borrows the arms of that body (SurvivorBody). A blade has no moving parts and leaves the left
    /// hand alone.
    /// </summary>
    public sealed class ViewModelRig : MonoBehaviour
    {
        [Serializable]
        public sealed class Arm
        {
            public Transform Upper, Elbow, Forearm, Hand;
            /// <summary>Where the wrist is when this hand holds the gun, a child of the part it holds.</summary>
            public Transform Grip;
            /// <summary>Finger joints with their rotation on the gun, on the magazine and let go.</summary>
            public Transform[] Fingers;
            public Quaternion[] Closed, OnMagazine, Open;
            [Tooltip("First person only, directions in camera space: from the wrist to the elbow and on to the shoulder.")]
            public Vector3 ToElbow, ToShoulder;
            [NonSerialized] public Vector3 UpperPosition;
            [NonSerialized] public Quaternion UpperRotation, ElbowRotation, ForearmRotation;
            [NonSerialized] public float UpperLength, LowerLength;
            /// <summary>From the bone of the hand to a frame with the knuckles along +Z and the thumb along +Y.</summary>
            [NonSerialized] public Quaternion Frame;
        }

        [SerializeField] internal Transform _muzzle, _eject, _slide, _trigger, _hammer, _magazine, _magazineGrip;
        [Tooltip("First person only: the arms model.")]
        [SerializeField] internal Transform _arms;
        [SerializeField] internal Arm _left, _right;
        [Tooltip("Metres the slide, bolt or pump travels back.")]
        [SerializeField] internal float _slideTravel;
        [SerializeField] internal float _triggerDegrees, _hammerDegrees;
        [Header("Camera space")]
        [SerializeField] internal Vector3 _hipPosition, _hipEuler;
        [Tooltip("Puts the rear notch and the tip of the front post on the middle of the screen.")]
        [SerializeField] internal Vector3 _aimPosition, _aimEuler;
        [Tooltip("Added to the hip pose while the gun is reloaded: nearer to the eyes, where the hands can be seen.")]
        [SerializeField] internal Vector3 _reloadShift;
        [Tooltip("Added to the hip pose while the player runs, metres and degrees: muzzle up and across the chest.")]
        [SerializeField] internal Vector3 _runShift = new Vector3(-0.06f, -0.075f, -0.02f), _runTurn = new Vector3(-12f, -36f, 14f);
        [Tooltip("Aimed, the left hand sinks by this much in the space of the gun, out of the line of sight. The gun hides the gap.")]
        [SerializeField] internal Vector3 _aimLeftShift;
        [Tooltip("Vertical angle the gun is drawn with. The world keeps the angle of the camera.")]
        [SerializeField] internal float _hipFieldOfView = 60f, _aimFieldOfView = 48f;
        [Header("Feel")]
        [SerializeField] internal float _kickScale = 1f, _kickPitch = 3f;
        [Tooltip("Aimed, the gun stays on its mark while a shot throws the view up to this many degrees off it.")]
        [SerializeField] internal float _steadyDegrees = 1f;
        [Tooltip("The magazine drops out by this much; a tube gun moves one shell instead.")]
        [SerializeField] internal Vector3 _magazineOut = new Vector3(-0.1f, -0.4f, -0.05f);
        [SerializeField] internal bool _shellByShell, _slideLocksOpen, _pumpAction;
        [Tooltip("A blade: only the right hand holds it, there is no magazine, and a shot is a blow (BladeSwing).")]
        [SerializeField] internal bool _oneHanded;
        [Tooltip("The right hand leaves the grip by this much to pull the bolt after each shot. Zero for a gun that needs no hand for it.")]
        [SerializeField] internal Vector3 _boltReach;
        [Tooltip("The slide is the string of a crossbow: drawn it is a V, and sliding it forward folds it flat.")]
        [SerializeField] internal bool _slideFolds;
        [Tooltip("One round at a time: what the magazine part shows is gone while the gun is empty.")]
        [SerializeField] internal bool _singleShot;

        private const float MostPull = 0.07f;
        /// <summary>What a fist holds, in the frame of the hand.</summary>
        private static readonly Vector3 s_inFist = new Vector3(0.036f, 0.004f, 0.082f);

        private Vector3 _slideRest, _magazineRest;
        private Quaternion _triggerRest, _hammerRest, _magazineRestRotation;
        private bool _ready;

        public Transform Muzzle => _muzzle;
        public Transform Eject => _eject;
        public Vector3 HipPosition => _hipPosition;
        public Quaternion HipRotation => Quaternion.Euler(_hipEuler);
        public Vector3 AimPosition => _aimPosition;
        public Quaternion AimRotation => Quaternion.Euler(_aimEuler);
        public Vector3 ReloadShift => _reloadShift;
        public Vector3 RunShift => _runShift;
        public Quaternion RunTurn => Quaternion.Euler(_runTurn);
        public Vector3 AimLeftShift => _aimLeftShift;
        public float KickScale => _kickScale;
        public float KickPitch => _kickPitch;
        public float SteadyDegrees => _steadyDegrees;
        public Vector3 MagazineOut => _magazineOut;
        public bool ShellByShell => _shellByShell;
        public bool SlideLocksOpen => _slideLocksOpen;
        public bool PumpAction => _pumpAction;
        public bool OneHanded => _oneHanded;
        public bool SingleShot => _singleShot;
        public float SlideTravel => _slideTravel;
        public Vector3 BoltReach => _boltReach;

        /// <summary>Puts something small into the left hand, its own +Y along the thumb.</summary>
        public void GiveLeft(Transform thing)
        {
            Prepare();
            Quaternion frame = _left.Hand.rotation * _left.Frame;
            thing.SetParent(_left.Hand, true);
            thing.SetPositionAndRotation(_left.Hand.position + frame * s_inFist * transform.lossyScale.x, frame);
            thing.localScale = Vector3.one;
        }
        public Vector3 RightToElbow => _right.ToElbow;

        /// <summary>How many times larger than the world a camera with this vertical angle draws the gun. aim: 0 = hip, 1 = sights.</summary>
        public float Magnification(float cameraFieldOfView, float aim) =>
            Mathf.Tan(cameraFieldOfView * 0.5f * Mathf.Deg2Rad) / Mathf.Tan(Mathf.Lerp(_hipFieldOfView, _aimFieldOfView, aim) * 0.5f * Mathf.Deg2Rad);

        /// <summary>view: the transform whose space the pose is in: the camera's, or the one around the neck of a body.</summary>
        public void Apply(in ViewModelPose pose, Transform view, bool moveGun = true)
        {
            Prepare();
            if (moveGun) transform.SetPositionAndRotation(view.TransformPoint(pose.Position), view.rotation * pose.Rotation);
            MoveParts(pose);

            if (_arms != null)
            {
                _arms.SetPositionAndRotation(view.position, view.rotation);
                Restore(_left);
                Restore(_right);
            }
            Reach(_right, _right.Grip.position + transform.TransformVector(pose.RightShift), _right.Grip.rotation, -1f, view.rotation, pose.RightHold, pose.RightToElbow == Vector3.zero ? _right.ToElbow : pose.RightToElbow);
            if (_oneHanded)
            {
                if (_arms != null)
                {
                    _left.Upper.localScale = pose.LeftAway > 0f ? Vector3.one : Vector3.zero;
                    if (pose.LeftAway > 0f)
                        Reach(_left, view.TransformPoint(pose.LeftPlace), view.rotation * pose.LeftTurn * Quaternion.Inverse(_left.Frame), 1f, view.rotation, 1f, _left.ToElbow);
                }
                for (int i = 0; i < _left.Fingers.Length; i++) _left.Fingers[i].localRotation = _left.Open[i];
            }
            else if (pose.LeftAway > 0f)
            {
                float away = pose.LeftAway;
                Reach(_left, Vector3.Lerp(_left.Grip.position, view.TransformPoint(pose.LeftPlace), away),
                    Quaternion.Slerp(_left.Grip.rotation, view.rotation * pose.LeftTurn * Quaternion.Inverse(_left.Frame), away), 1f, view.rotation, 1f, _left.ToElbow);
                for (int i = 0; i < _left.Fingers.Length; i++) _left.Fingers[i].localRotation = Quaternion.Slerp(_left.Closed[i], _left.OnMagazine[i], away);
            }
            else
            {
                Reach(_left, Vector3.Lerp(_left.Grip.position + transform.TransformVector(pose.LeftShift), _magazineGrip.position, pose.LeftOnMagazine),
                    Quaternion.Slerp(_left.Grip.rotation, _magazineGrip.rotation, pose.LeftOnMagazine), 1f, view.rotation, pose.LeftHold, _left.ToElbow);
                for (int i = 0; i < _left.Fingers.Length; i++)
                    _left.Fingers[i].localRotation = Quaternion.Slerp(
                        Quaternion.Slerp(_left.Closed[i], _left.OnMagazine[i], pose.LeftOnMagazine), _left.Open[i], Mathf.Max(pose.LeftOpen, 1f - pose.LeftHold));
            }
            if (_arms != null) return;
            for (int i = 0; i < _right.Fingers.Length; i++)
                _right.Fingers[i].localRotation = Quaternion.Slerp(_right.Open[i], _right.Closed[i], pose.RightHold);
        }

        /// <summary>All parts where they are when nobody touches the gun.</summary>
        internal void Rest()
        {
            Prepare();
            ViewModelPose pose = ViewModelPose.At(Vector3.zero, Quaternion.identity);
            pose.MagazineShown = !_shellByShell;
            MoveParts(pose);
        }

        private void MoveParts(in ViewModelPose pose)
        {
            if (_slide != null) _slide.localPosition = _slideRest + Vector3.back * (_slideTravel * pose.Slide);
            if (_slideFolds) _slide.localScale = new Vector3(1f, 1f, 1f - 0.96f * pose.Slide);
            if (_trigger != null) _trigger.localRotation = _triggerRest * Quaternion.Euler(_triggerDegrees * pose.Trigger, 0f, 0f);
            if (_hammer != null) _hammer.localRotation = _hammerRest * Quaternion.Euler(_hammerDegrees * pose.Hammer, 0f, 0f);
            if (_magazine == null) return;
            _magazine.localPosition = _magazineRest + pose.MagazineOffset;
            _magazine.localRotation = _magazineRestRotation * pose.MagazineTilt;
            if (_magazine.gameObject.activeSelf != pose.MagazineShown) _magazine.gameObject.SetActive(pose.MagazineShown);
        }

        private void Prepare()
        {
            if (_ready) return;
            _ready = true;
            if (_slide != null) _slideRest = _slide.localPosition;
            if (_trigger != null) _triggerRest = _trigger.localRotation;
            if (_hammer != null) _hammerRest = _hammer.localRotation;
            if (_magazine != null)
            {
                _magazineRest = _magazine.localPosition;
                _magazineRestRotation = _magazine.localRotation;
            }
            Remember(_left);
            Remember(_right);
        }

        private void Remember(Arm arm)
        {
            float scale = transform.lossyScale.x;
            // The left arm of a blade is saved without a size.
            Vector3 size = arm.Upper.localScale;
            arm.Upper.localScale = Vector3.one;
            arm.UpperPosition = arm.Upper.localPosition;
            arm.UpperRotation = arm.Upper.localRotation;
            arm.ElbowRotation = arm.Elbow.localRotation;
            arm.ForearmRotation = arm.Forearm.localRotation;
            arm.UpperLength = Vector3.Distance(arm.Upper.position, arm.Elbow.position) / scale;
            arm.LowerLength = Vector3.Distance(arm.Elbow.position, arm.Hand.position) / scale;
            arm.Frame = Quaternion.identity;
            if (arm.Fingers.Length >= 15)
            {
                // The middle finger and the thumb say how the hand lies.
                Vector3 ahead = arm.Fingers[3].position - arm.Hand.position, thumb = arm.Fingers[12].position - arm.Hand.position;
                if (Vector3.Cross(ahead, thumb).sqrMagnitude > 1e-12f) arm.Frame = Quaternion.Inverse(arm.Hand.rotation) * Quaternion.LookRotation(ahead, thumb);
            }
            arm.Upper.localScale = size;
        }

        private static void Restore(Arm arm)
        {
            arm.Upper.localPosition = arm.UpperPosition;
            arm.Upper.localRotation = arm.UpperRotation;
            arm.Elbow.localRotation = arm.ElbowRotation;
            arm.Forearm.localRotation = arm.ForearmRotation;
        }

        /// <summary>
        /// Two-bone reach. On a body the elbow hangs down and out, and a target too far away pulls the shoulder a little; the
        /// hand then slides back along the gun. In first person nobody sees the shoulder, so it goes wherever the forearm
        /// comes into the picture from the side the art wants.
        /// </summary>
        private void Reach(Arm arm, Vector3 wrist, Quaternion hand, float outward, Quaternion body, float weight, Vector3 toElbow)
        {
            if (weight <= 0f) return;
            float scale = transform.lossyScale.x, a = arm.UpperLength * scale, b = arm.LowerLength * scale;
            Quaternion upperBefore = arm.Upper.rotation, elbowBefore = arm.Elbow.rotation, handBefore = arm.Hand.rotation;

            Vector3 shoulder, elbow;
            if (_arms != null)
            {
                elbow = wrist + body * toElbow.normalized * b;
                shoulder = elbow + body * arm.ToShoulder.normalized * a;
                arm.Upper.position = shoulder;
            }
            else
            {
                shoulder = arm.Upper.position;
                Vector3 way = wrist - shoulder;
                float distance = way.magnitude, longest = (a + b) * 0.985f;
                way /= Mathf.Max(distance, 1e-5f);
                if (distance > longest)
                {
                    float pull = Mathf.Min(distance - longest, MostPull);
                    shoulder += way * pull;
                    arm.Upper.position = shoulder;
                    wrist = SlideBack(wrist, shoulder, longest);
                    way = wrist - shoulder;
                    distance = way.magnitude;
                    way /= distance;
                }
                distance = Mathf.Max(distance, Mathf.Abs(a - b) * 1.05f);
                Vector3 pole = Vector3.ProjectOnPlane(body * new Vector3(-0.55f * outward, -1f, -0.1f), way).normalized;
                float along = (a * a - b * b + distance * distance) / (2f * distance);
                elbow = shoulder + way * along + pole * Mathf.Sqrt(Mathf.Max(0f, a * a - along * along));
            }

            arm.Upper.rotation = Quaternion.FromToRotation(arm.Elbow.position - shoulder, elbow - shoulder) * arm.Upper.rotation;
            arm.Elbow.rotation = Quaternion.FromToRotation(arm.Hand.position - arm.Elbow.position, wrist - arm.Elbow.position) * arm.Elbow.rotation;

            // Half of the wrist's roll goes into the forearm, as in a real arm.
            Vector3 axis = (wrist - elbow).normalized;
            Quaternion turn = hand * Quaternion.Inverse(arm.Hand.rotation);
            float roll = 2f * Mathf.Atan2(turn.x * axis.x + turn.y * axis.y + turn.z * axis.z, turn.w) * Mathf.Rad2Deg;
            arm.Forearm.rotation = Quaternion.AngleAxis(Mathf.DeltaAngle(0f, roll) * 0.55f, axis) * arm.Forearm.rotation;
            arm.Hand.SetPositionAndRotation(wrist, hand);
            if (weight >= 1f) return;
            arm.Upper.rotation = Quaternion.Slerp(upperBefore, arm.Upper.rotation, weight);
            arm.Elbow.rotation = Quaternion.Slerp(elbowBefore, arm.Elbow.rotation, weight);
            arm.Hand.rotation = Quaternion.Slerp(handBefore, hand, weight);
        }

        /// <summary>The nearest point behind the wrist, along the barrel, that the arm can reach.</summary>
        private Vector3 SlideBack(Vector3 wrist, Vector3 shoulder, float reach)
        {
            Vector3 back = -transform.forward, from = wrist - shoulder;
            float half = Vector3.Dot(from, back), rest = half * half - from.sqrMagnitude + reach * reach;
            return rest >= 0f ? wrist + back * Mathf.Max(0f, -half - Mathf.Sqrt(rest)) : shoulder + from.normalized * reach;
        }
    }
}
