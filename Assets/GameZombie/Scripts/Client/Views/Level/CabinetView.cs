using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>
    /// One relief locker. Dark while its gate is shut, a green lamp while it waits, and once it was opened the doors swing out
    /// and its own light shows what is inside.
    /// </summary>
    public sealed class CabinetView : MonoBehaviour
    {
        private const float SwingSeconds = 0.75f, LeftAngle = 108f, RightAngle = -97f, WaitingIntensity = 0.45f, OpenIntensity = 0.75f;
        private static readonly Color WaitingColor = new Color(0.6f, 1f, 0.7f), OpenColor = new Color(1f, 0.78f, 0.5f);

        [SerializeField] private Transform _leftDoor, _rightDoor;
        [SerializeField] private Renderer _lamp;
        [SerializeField] private Material _lampOff, _lampOn;
        [Tooltip("In front of the lamp while the locker waits, inside it once it is open. Casts no shadow.")]
        [SerializeField] private Light _light;
        [SerializeField] private Vector3 _waitingLight, _openLight;

        private float _swing;
        private bool _known, _lit;

        /// <summary>Forgets the last match.</summary>
        public void ResetState() => _known = false;

        public void Show(GateMode gate, bool opened, float deltaTime)
        {
            float goal = opened ? 1f : 0f;
            bool waiting = !opened && gate == GateMode.Open, lit = waiting || opened;
            // Whoever joins later finds it the way it is, without the show.
            float swing = _known ? Mathf.MoveTowards(_swing, goal, deltaTime / SwingSeconds) : goal;
            if (_known && swing == _swing && lit == _lit && waiting == (_lamp.sharedMaterial == _lampOn)) return;
            _known = true;
            _lit = lit;
            _swing = swing;
            // Sticks for a moment, then runs into its hinge.
            float left = Ease(Mathf.Clamp01(swing * 1.25f)), right = Ease(Mathf.Clamp01(swing * 1.25f - 0.25f));
            _leftDoor.localRotation = Quaternion.Euler(0f, LeftAngle * left, 0f);
            _rightDoor.localRotation = Quaternion.Euler(0f, RightAngle * right, 0f);
            _lamp.sharedMaterial = waiting ? _lampOn : _lampOff;
            _light.enabled = lit;
            _light.color = opened ? OpenColor : WaitingColor;
            _light.intensity = opened ? OpenIntensity * swing : WaitingIntensity;
            _light.transform.localPosition = opened ? _openLight : _waitingLight;
        }

        private static float Ease(float t) => 1f - (1f - t) * (1f - t) * (1f - t) + 0.12f * Mathf.Sin(t * Mathf.PI) * t;
    }
}
