using GameZombie.Host;
using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>Hangs the switch box of a stage beside the gate that its seed chose.</summary>
    [DefaultExecutionOrder(-100)]
    public sealed class StageDoorsView : MonoBehaviour
    {
        [SerializeField] private MatchRunner _runner;
        [SerializeField] private LevelDefinition _level;
        [SerializeField] private Transform _switch;
        [Tooltip("Place of the back of the box and its yaw, one for each place of the gate, west to east.")]
        [SerializeField] private Vector4[] _switchPoses = new Vector4[0];

        [Tooltip("The roller door of the safe room. It rolls into its box instead of going up through the ceiling.")]
        [SerializeField] private Transform _roller;
        [SerializeField] private float _rollerHeight = 2.4f;

        private IMatchView _shown;
        private float _rollerFoot, _rollerScale;

        private void Awake()
        {
            if (_roller == null) return;
            _rollerFoot = _roller.position.y;
            _rollerScale = _roller.localScale.y;
        }

        /// <summary>The panel carries the leaf up; what is above the top of the door is rolled up already.</summary>
        private void LateUpdate()
        {
            if (_roller == null) return;
            Vector3 scale = _roller.localScale;
            scale.y = _rollerScale * Mathf.Clamp(1f - (_roller.position.y - _rollerFoot) / _rollerHeight, 0.03f, 1f);
            if (scale != _roller.localScale) _roller.localScale = scale;
        }

        private void Update()
        {
            IMatchView view = _runner.View;
            if (view == null || ReferenceEquals(view, _shown)) return;
            _shown = view;
            if (view.GateCount == 0) return;
            Vector3 center = view.Level.Gates[0].Center;
            for (int i = 0; i < _switchPoses.Length; i++)
            {
                if ((_level.OutOfFirst[i].Gate.Center - center).sqrMagnitude > 0.01f) continue;
                Vector4 pose = _switchPoses[i];
                _switch.SetPositionAndRotation(pose, Quaternion.Euler(0f, pose.w, 0f));
            }
        }
    }
}
