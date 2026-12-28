using GameZombie.Host;
using GameZombie.Sim;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace GameZombie.Client
{
    /// <summary>
    /// The player's eyes. Direction comes straight from the brain every frame, position is interpolated between steps.
    /// When spectating, the eyes are those of a teammate and turn with a little smoothing.
    /// Recoil belongs to the simulation; shake is decoration and never changes where bullets go.
    /// </summary>
    [DefaultExecutionOrder(-10)]
    public sealed class FirstPersonCamera : MonoBehaviour
    {
        private const float HeightSharpness = 14f;
        private const float RecoilSharpness = 45f;
        private const float SpectateSharpness = 12f;

        [SerializeField] private MatchRunner _runner;
        [SerializeField] private Camera _camera;
        [SerializeField] private GameFeelConfigAsset _feelAsset;

        private GameFeelConfig _feel;
        private HumanBrain _brain;
        private int _survivorId = -1;
        private float _yaw, _pitch;
        private float _eyeHeight, _downed, _grey, _shakeStrength, _shakeLeft, _shakeSeconds;
        private Vector2 _recoil;
        private Stagger _stagger;
        private VolumeProfile _profile;
        private ColorAdjustments _colors;

        /// <summary>"Giảm rung màn hình"; 1 leaves the shake as designed.</summary>
        public float ShakeScale { get; set; } = 1f;
        public bool Spectating => _survivorId >= 0 && _brain == null;

        public void Follow(HumanBrain brain, int survivorId)
        {
            _brain = brain;
            // Whoever comes back into a body that crouches or lies does not jump up first.
            if (_survivorId != survivorId) _eyeHeight = _runner.View.Config.Survivor.eyeHeight;
            _survivorId = survivorId;
        }

        /// <summary>Looks through the eyes of a teammate, never wider than what the spawn rules count as their view (BR-15).</summary>
        public void Spectate(int survivorId)
        {
            bool first = _survivorId < 0;
            _brain = null;
            _survivorId = survivorId;
            _shakeLeft = 0f;
            _stagger = default;
            ref readonly SurvivorState self = ref _runner.View.Survivor(survivorId);
            _yaw = self.Yaw;
            _pitch = self.Pitch;
            if (first) _eyeHeight = SurvivorGeometry.EyeHeight(self, _runner.View.Config.Survivor);
        }

        private void Awake()
        {
            _feel = _feelAsset.Values;
            _profile = ScriptableObject.CreateInstance<VolumeProfile>();
            _colors = _profile.Add<ColorAdjustments>();
            _colors.saturation.overrideState = true;
            var volume = gameObject.AddComponent<Volume>();
            volume.priority = 10f;
            volume.sharedProfile = _profile;
        }

        private void OnEnable() => _runner.GameplayEventRaised += OnGameplayEvent;
        private void OnDisable() => _runner.GameplayEventRaised -= OnGameplayEvent;
        private void OnDestroy()
        {
            Destroy(_colors);
            Destroy(_profile);
        }

        private void OnGameplayEvent(GameplayEvent e)
        {
            if (_brain == null) return;
            if (e.Type == GameplayEventType.ShotFired && e.ActorId == _survivorId) Shake(FireShake(((WeaponId)e.Param).Like()), _feel.fireShakeSeconds);
            else if (e.Type == GameplayEventType.Shoved && e.ActorId == _survivorId) Shake(_feel.shoveShake, _feel.fireShakeSeconds);
            else if (e.Type == GameplayEventType.SurvivorDamaged && e.TargetId == _survivorId) Shake(_feel.damageShake, _feel.damageShakeSeconds);
            else if (e.Type == GameplayEventType.ShockArc && e.ActorId == _survivorId) Shake(_feel.shockShake, ShockTremor.Seconds);
            else if (e.Type == GameplayEventType.SurvivorThrown && e.ActorId == _survivorId) _stagger.Throw(e.Direction, e.Value);
            else if (e.Type == GameplayEventType.Exploded)
            {
                float near = 1f - Vector3.Distance(e.Position, transform.position) / BlastReach;
                if (near > 0f) Shake(_feel.damageShake * 1.4f * near, BlastSeconds);
            }
        }

        private const float BlastReach = 24f, BlastSeconds = 0.5f;

        private float FireShake(WeaponId weapon) =>
            weapon == WeaponId.Pistol ? _feel.fireShakePistol : weapon == WeaponId.Rifle || weapon == WeaponId.Smg ? _feel.fireShakeRifle : weapon == WeaponId.Machete ? _feel.shoveShake : _feel.fireShakeShotgun;

        // Shakes replace each other instead of adding up; a weak one never hides a stronger one.
        private void Shake(float degrees, float seconds)
        {
            if (_shakeLeft > 0f && degrees < _shakeStrength * _shakeLeft / _shakeSeconds) return;
            _shakeStrength = degrees;
            _shakeLeft = _shakeSeconds = Mathf.Max(0.01f, seconds);
        }

        private void LateUpdate()
        {
            IMatchView view = _runner.View;
            if (view == null || _survivorId < 0) return;
            float dt = _runner.Paused ? 0f : Time.deltaTime;
            ref readonly SurvivorState self = ref view.Survivor(_survivorId);
            SurvivorConfig config = view.Config.Survivor;

            bool down = self.Life != LifeState.Healthy;
            _downed = Mathf.MoveTowards(_downed, down ? 1f : 0f, dt / _feel.downedCameraSeconds);
            _grey = Mathf.MoveTowards(_grey, down ? 1f : 0f, dt / (down ? _feel.downedCameraSeconds : _feel.revivedFadeSeconds));
            _colors.saturation.value = -_feel.downedDesaturation * _grey;
            _eyeHeight = Mathf.Lerp(_eyeHeight, SurvivorGeometry.EyeHeight(self, config), 1f - Mathf.Exp(-HeightSharpness * dt));
            _recoil = Vector2.Lerp(_recoil, new Vector2(self.RecoilPitch, self.RecoilYaw), 1f - Mathf.Exp(-RecoilSharpness * dt));

            if (_brain != null)
            {
                _yaw = _brain.Yaw;
                _pitch = _brain.Pitch;
            }
            else
            {
                // A bot aims in quick steps; showing them raw would shake the picture.
                float blend = 1f - Mathf.Exp(-SpectateSharpness * dt);
                _yaw = Mathf.LerpAngle(_yaw, self.Yaw, blend);
                _pitch = Mathf.LerpAngle(_pitch, self.Pitch, blend);
            }

            Vector3 feet = Vector3.Lerp(self.PrevPosition, self.Position, _runner.InterpolationAlpha);
            _stagger.Step(dt);
            float shaky = _feel.cameraShakeScale * ShakeScale;
            Vector3 shake = ShakeOffset(dt) + _stagger.Tilt(_yaw, _feel.thrownPitch, _feel.thrownRoll) * shaky;
            transform.SetPositionAndRotation(feet + Vector3.up * _eyeHeight + _stagger.EyeShift * shaky, Quaternion.Euler(
                _pitch + _recoil.x + shake.x, _yaw + _recoil.y + shake.y, _feel.downedRoll * Mathf.SmoothStep(0f, 1f, _downed) + shake.z));
            _camera.fieldOfView = Mathf.Lerp(config.baseFieldOfView, AimedFieldOfView(view.Config, self, _feel), Mathf.SmoothStep(0f, 1f, self.AdsProgress));
            LimitAspect(_brain != null ? view.Config.Tech.spawnViewAspect : SpectateAspect(view.Config));
        }

        /// <summary>A scope shows less of the street, and larger.</summary>
        internal static float AimedFieldOfView(MatchConfig config, in SurvivorState self, GameFeelConfig feel)
        {
            float scope = config.Weapons[(int)self.Held.Id].scopeFieldOfView;
            return scope > 0f ? scope : feel.adsFieldOfView;
        }

        /// <summary>How fast the view turns with the sights up, of its usual speed: with a scope as much slower as it shows things larger.</summary>
        internal static float AimedTurn(MatchConfig config, in SurvivorState self, GameFeelConfig feel) =>
            feel.adsSensitivityMultiplier * AimedFieldOfView(config, self, feel) / feel.adsFieldOfView;

        private static float SpectateAspect(MatchConfig config) =>
            Mathf.Tan(config.Director.botSpawnViewAngle * 0.5f * Mathf.Deg2Rad) / Mathf.Tan(config.Survivor.baseFieldOfView * 0.5f * Mathf.Deg2Rad);

        private Vector3 ShakeOffset(float dt)
        {
            if (_shakeLeft <= 0f) return Vector3.zero;
            float strength = _shakeStrength * _shakeLeft / _shakeSeconds * _feel.cameraShakeScale * ShakeScale;
            _shakeLeft -= dt;
            float t = Time.time * 40f;
            return new Vector3(Mathf.PerlinNoise(t, 0f) - 0.5f, Mathf.PerlinNoise(t, 7f) - 0.5f, Mathf.PerlinNoise(t, 13f) - 0.5f) * (2f * strength);
        }

        /// <summary>Zombies spawn just outside a view of this aspect, so a wider window gets bars instead of a wider view.</summary>
        private void LimitAspect(float widest)
        {
            float width = Mathf.Min(1f, widest * Screen.height / Mathf.Max(1, Screen.width));
            var wanted = new Rect((1f - width) * 0.5f, 0f, width, 1f);
            if (_camera.rect != wanted) _camera.rect = wanted;
        }
    }
}
