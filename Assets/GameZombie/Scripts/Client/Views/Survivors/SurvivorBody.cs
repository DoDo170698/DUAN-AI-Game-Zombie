using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>
    /// A survivor seen from outside: skeleton, one gun of each kind and the hands on them. Built by SurvivorArtBuilder, driven by
    /// SurvivorView. The object keeps its rotation; every bone is turned in the world.
    /// </summary>
    public sealed class SurvivorBody : MonoBehaviour
    {
        [SerializeField] internal SurvivorMotionAsset _clips;
        [Tooltip("In the order of BodyJoint.")]
        [SerializeField] internal Transform[] _joints;
        [Tooltip("World rotation of each joint in a T-pose that looks along +Z.")]
        [SerializeField] internal Quaternion[] _straight;
        [Tooltip("Hip to ankle, and the ankle and the toe joint above the ground when the foot stands flat.")]
        [SerializeField] internal float _legLength, _ankleHeight, _toeHeight;
        [Tooltip("In the order of WeaponId.")]
        [SerializeField] internal ViewModelRig[] _guns;
        [SerializeField] internal Transform _gunSpace;
        [Tooltip("Where a gun hangs across the back, seen from the chest joint: behind whatever this survivor carries there.")]
        [SerializeField] internal Vector3 _stow = new Vector3(0.07f, 0.02f, -0.115f);

        private SurvivorAnimator _animator;
        private Vector3[] _restPositions;
        private int _held;

        /// <summary>Where shots leave the gun in the hands.</summary>
        public Transform Muzzle => _guns[_held].Muzzle;
        public Transform Eject => _guns[_held].Eject;
        /// <summary>A gun is in the hands and not on the back.</summary>
        public bool Armed => _animator.Armed;
        public Transform Joint(BodyJoint joint) => _joints[(int)joint];

        private void Awake() => Prepare();

        private void Prepare()
        {
            if (_animator != null) return;
            _animator = new SurvivorAnimator(_clips, _legLength);
            _restPositions = System.Array.ConvertAll(_joints, joint => joint.localPosition);
            foreach (ViewModelRig gun in _guns) gun.gameObject.SetActive(false);
        }

        public void OnGameplayEvent(in GameplayEvent e, int survivorId)
        {
            Prepare();
            if (e.Type == GameplayEventType.SurvivorDamaged)
            {
                if (e.TargetId == survivorId && e.Amount > 0) _animator.Hit();
                return;
            }
            if (e.ActorId != survivorId) return;
            switch (e.Type)
            {
                case GameplayEventType.ShotFired: _animator.Fire(_guns[e.Param]); break;
                case GameplayEventType.Shoved: _animator.Shove(); break;
                case GameplayEventType.ReloadStarted: _animator.StartReload(e.Amount == 0); break;
                case GameplayEventType.ShockArc: _animator.Shock(); break;
                case GameplayEventType.SurvivorThrown: _animator.Throw(e.Direction, e.Value); break;
                case GameplayEventType.GearThrown: _animator.Toss(); break;
            }
        }

        public void Animate(in SurvivorState s, MatchConfig config, Vector3 position, float dt)
        {
            Prepare();
            WeaponId held = s.Held.Id;
            _held = (int)held;
            _animator.Step(s, config, _guns[_held], dt);
            transform.SetPositionAndRotation(position, Quaternion.identity);
            Apply(_animator.Pose, position);

            bool stowedPrimary = !_animator.Lying && s.Life != LifeState.Dead && (!_animator.Armed || held != s.Primary.Id);
            for (int i = 0; i < _guns.Length; i++)
            {
                bool inHands = _animator.Armed && i == _held, onBack = !inHands && stowedPrimary && i == (int)s.Primary.Id;
                GameObject gun = _guns[i].gameObject;
                if (gun.activeSelf != (inHands || onBack)) gun.SetActive(inHands || onBack);
                if (onBack) Stow(_guns[i]);
            }
            _gunSpace.SetPositionAndRotation(Joint(BodyJoint.Neck).position, _animator.GunRotation);
            // Also with empty hands: the hold weights open the fingers.
            _guns[_held].Apply(_animator.Gun, _gunSpace, moveGun: _animator.Armed);
        }

        private void Apply(SurvivorPose pose, Vector3 ground)
        {
            // The hands and shoulders may have been moved to the gun in the last frame.
            for (int i = 1; i < _joints.Length; i++) _joints[i].localPosition = _restPositions[i];
            _joints[0].position = ground + pose.Hips * _legLength;
            for (int i = 0; i < _joints.Length; i++) _joints[i].rotation = pose.Turns[i] * _straight[i];

            // The clips come from another body, so what touches the ground is measured on this one.
            float lowest = Mathf.Min(FootHeight(pose, BodyJoint.LeftFoot), FootHeight(pose, BodyJoint.RightFoot));
            if (_animator.Lying || Joint(BodyJoint.Hips).position.y < ground.y + _legLength * 0.6f)
            {
                lowest = Mathf.Min(lowest, Joint(BodyJoint.Hips).position.y - 0.11f, Joint(BodyJoint.UpperChest).position.y - 0.12f);
                lowest = Mathf.Min(lowest, Joint(BodyJoint.Head).position.y - 0.07f, Joint(BodyJoint.LeftLowerLeg).position.y - 0.055f);
                lowest = Mathf.Min(lowest, Joint(BodyJoint.RightLowerLeg).position.y - 0.055f, Joint(BodyJoint.LeftHand).position.y - 0.03f);
            }
            float gap = lowest - ground.y;
            _joints[0].position += Vector3.up * (_animator.Lift - (gap > 0f ? gap * _animator.Grounded : gap));
        }

        private float FootHeight(SurvivorPose pose, BodyJoint foot)
        {
            float heel = (Joint(foot).position + pose[foot] * new Vector3(0f, -_ankleHeight, -0.04f)).y;
            float toe = (Joint(foot + 1).position + pose[foot + 1] * new Vector3(0f, -_toeHeight, 0.05f)).y;
            return Mathf.Min(heel, toe);
        }

        /// <summary>Muzzle down across the back, flat against it.</summary>
        private void Stow(ViewModelRig gun)
        {
            Transform chest = Joint(BodyJoint.UpperChest);
            Quaternion turn = chest.rotation * Quaternion.Inverse(_straight[(int)BodyJoint.UpperChest]);
            gun.Rest();
            gun.transform.SetPositionAndRotation(chest.position + turn * _stow,
                turn * Quaternion.LookRotation(new Vector3(-0.42f, -0.9f, 0f), new Vector3(0.9f, -0.42f, 0f)));
        }
    }
}
