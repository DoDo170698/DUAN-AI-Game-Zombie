using GameZombie.Host;
using GameZombie.Sim;
using UnityEngine;
using UnityEngine.Rendering;

namespace GameZombie.Client
{
    /// <summary>Gives one survivor a body and moves it between simulation steps.</summary>
    public sealed class SurvivorView : MonoBehaviour
    {
        [SerializeField] private MatchRunner _runner;
        [SerializeField] private int _survivorId;
        [Tooltip("In the order of the survivor ids.")]
        [SerializeField] private SurvivorBody[] _bodies;

        private SurvivorBody _body;

        public int SurvivorId => _survivorId;
        public SurvivorBody Body => _body;

        /// <summary>Whoever the camera looks through keeps the shadow but has no body around the camera.</summary>
        public void ShowShadowOnly(bool shadowOnly = true)
        {
            ShadowCastingMode mode = shadowOnly ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On;
            foreach (Renderer part in _body.GetComponentsInChildren<Renderer>(true)) part.shadowCastingMode = mode;
        }

        private void Awake() => _body = Instantiate(_bodies[_survivorId], transform);
        private void OnEnable()
        {
            _runner.GameplayEventRaised += OnGameplayEvent;
            LampCasts.Enter(_body.transform);
        }

        private void OnDisable()
        {
            _runner.GameplayEventRaised -= OnGameplayEvent;
            LampCasts.Leave(_body.transform);
        }

        private void OnGameplayEvent(GameplayEvent e) => _body.OnGameplayEvent(e, _survivorId);

        private void LateUpdate()
        {
            IMatchView view = _runner.View;
            if (view == null) return;
            ref readonly SurvivorState survivor = ref view.Survivor(_survivorId);
            Vector3 position = Vector3.Lerp(survivor.PrevPosition, survivor.Position, _runner.InterpolationAlpha);
            _body.Animate(survivor, view.Config, position, _runner.Paused ? 0f : Mathf.Min(Time.deltaTime, 0.1f));
        }
    }
}
