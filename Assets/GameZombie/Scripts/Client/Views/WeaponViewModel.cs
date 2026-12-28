using System;
using GameZombie.Host;
using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>
    /// The gun and hands of the player, a child of the camera. All movement is computed here from the state of the match:
    /// sway, steps, kick, sights, reload, switch, shove, sprint. It only illustrates; bullets come from the simulation.
    /// The whole view model is drawn small and close to the eye, which looks the same and keeps the barrel out of walls. It
    /// is also stretched across the screen by the same trick, which looks like a camera of its own with a narrower angle.
    /// </summary>
    public sealed class WeaponViewModel : MonoBehaviour
    {
        public const string MuzzleSocket = "Socket_Muzzle", EjectSocket = "Socket_Eject";
        /// <summary>07-graphics-plan.md section 4.1. With the near plane at 3 cm this shows everything beyond 9 cm.</summary>
        private const float Shrink = 0.35f;
        private const float PumpBack = 0.2f, PumpHold = 0.36f, PumpForward = 0.56f;
        /// <summary>The same as in FirstPersonCamera: the gun has to know how far the picture has climbed.</summary>
        private const float RecoilSharpness = 45f;
        /// <summary>For so long a blade that has met somebody stands still in him. A kill stops it for killFreezeSeconds.</summary>
        private const float BiteSeconds = 0.03f;
        private const float RaiseSeconds = 0.2f, TossSeconds = 0.42f, ScopeAim = 0.9f;
        /// <summary>The left hand with something to throw, in camera space: ready, drawn back, let go, gone.</summary>
        private static readonly Vector3 s_heldPlace = new Vector3(-0.17f, -0.135f, 0.42f), s_backPlace = new Vector3(-0.23f, 0.01f, 0.3f), s_letGo = new Vector3(-0.05f, 0.05f, 0.6f), s_gone = new Vector3(-0.22f, -0.42f, 0.42f);
        private static readonly Quaternion s_heldTurn = Quaternion.LookRotation(new Vector3(0.3f, 0.32f, 0.9f), new Vector3(0.22f, 0.95f, -0.25f)),
            s_backTurn = Quaternion.LookRotation(new Vector3(0.1f, 0.95f, 0.1f), new Vector3(0.3f, 0.2f, -0.93f)), s_goneTurn = Quaternion.LookRotation(new Vector3(0.15f, -0.45f, 0.88f), new Vector3(0.3f, 0.85f, 0.4f));
        internal static readonly BladeSwing.Arc CutArc = new BladeSwing.Arc(new Vector3(0.05f, -0.11f, 0.04f), 0.4f, 0.6f);

        [SerializeField] private MatchRunner _runner;
        [SerializeField] private GameFeelConfigAsset _feelAsset;
        [Tooltip("One model per WeaponId.")]
        [SerializeField] private GameObject[] _models;
        [Tooltip("What the left hand throws, and the silencers.")]
        [SerializeField] private LootArtAsset _loot;

        /// <summary>A damped spring: position, rotation in degrees.</summary>
        internal struct Spring
        {
            public Vector3 Value, Speed;

            public void Step(Vector3 target, float stiffness, float damping, float dt)
            {
                Speed += ((target - Value) * stiffness - Speed * damping) * dt;
                Value += Speed * dt;
            }
        }

        private GameFeelConfig _feel;
        private ViewModelRig[] _rigs;
        private Spring _kick, _turn, _lag, _jolt;
        private Quaternion _lastView = Quaternion.identity;
        private Camera _eye;
        private ViewModelPose _pose;
        private Vector2 _climb;
        private float _aim, _magnification = 1f;
        private Vector3 _leftoverPosition;
        private Quaternion _leftoverRotation;
        private float _leftover, _leftoverHand;
        private int _survivorId = -1, _shown = -1;
        private float _shove = 1f, _shoveSide = 1f, _lowered, _sprint, _steps, _stride, _landing, _freezeLeft, _freezeCooldown;
        private float _sinceShot = 10f, _slideLeft;
        private bool _casingDue, _emptyReload, _wasReloading, _wasGrounded = true;
        private BladeSwing _cut;
        private ShockTremor _shock;
        private Stagger _stagger;
        private GameObject[] _silencers;
        private Transform _inHand;
        private GearKind _inHandKind;
        private float _raise, _toss = 1f, _boltHand;
        private bool _wasRaised;

        /// <summary>The player holds the button for throwing.</summary>
        public bool Raising { get; set; }
        /// <summary>The eye is at a scope: there is no gun in the picture, only what the scope shows.</summary>
        public bool Scoped { get; private set; }

        public bool IsActive => _survivorId >= 0;
        public bool IsShown => _shown >= 0;
        /// <summary>Where the muzzle is in the world, as if the gun had its real size.</summary>
        public Vector3 MuzzlePosition => !IsShown ? transform.position : Scoped ? transform.position + transform.forward * 0.7f - transform.up * 0.09f : Unproject(_rigs[_shown].Muzzle.position);
        /// <summary>Where the muzzle is drawn: small and near.</summary>
        public Vector3 DrawnMuzzle => IsShown ? _rigs[_shown].Muzzle.position : transform.position;
        public Quaternion MuzzleRotation => IsShown ? _rigs[_shown].Muzzle.rotation : transform.rotation;
        public Vector3 EjectPosition => IsShown ? Unproject(_rigs[_shown].Eject.position) : transform.position;
        public Vector3 EjectDirection => IsShown ? _rigs[_shown].Eject.forward : transform.right;
        /// <summary>0 = at the hip, 1 = sights on the target.</summary>
        public float Aim => _aim;
        public Camera Eye => _eye;
        /// <summary>An empty case leaves the gun: at once for most guns, with the pump for a pump gun.</summary>
        public event Action<WeaponId> CaseEjected;

        public void Follow(int survivorId) => _survivorId = survivorId;

        // Along the same line of sight, at the distance where things of real size look as large as the gun does.
        private Vector3 Unproject(Vector3 drawn) => transform.position + (drawn - transform.position) / (Shrink * _magnification);

        private void Awake()
        {
            _feel = _feelAsset.Values;
            _eye = GetComponentInParent<Camera>();
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;
            transform.localScale = Vector3.one * Shrink;
            _rigs = new ViewModelRig[_models.Length];
            for (int i = 0; i < _models.Length; i++)
            {
                if (!_models[i].TryGetComponent(out _rigs[i])) throw new MissingReferenceException(_models[i].name + " has no " + nameof(ViewModelRig));
                _models[i].SetActive(false);
            }
        }

        private void OnEnable() => _runner.GameplayEventRaised += OnGameplayEvent;
        private void OnDisable() => _runner.GameplayEventRaised -= OnGameplayEvent;

        private void OnGameplayEvent(GameplayEvent e)
        {
            if (e.ActorId != _survivorId || !IsActive) return;
            switch (e.Type)
            {
                case GameplayEventType.ShotFired:
                    if (_rigs[e.Param].OneHanded) Cut(met: e.Amount > 0);
                    else Kick((WeaponId)e.Param);
                    break;
                case GameplayEventType.Shoved:
                    _shove = 0f;
                    _shoveSide = -_shoveSide;
                    break;
                case GameplayEventType.ReloadStarted: _emptyReload = e.Amount == 0; break;
                case GameplayEventType.ShockArc: _shock.Start(); break;
                case GameplayEventType.SurvivorThrown: _stagger.Throw(e.Direction, e.Value); break;
                case GameplayEventType.GearThrown when _toss >= 1f: _toss = 0f; break;
                case GameplayEventType.ZombieKilled when _freezeCooldown <= 0f:
                    _freezeLeft = _feel.killFreezeSeconds;
                    _freezeCooldown = _feel.killFreezeCooldown;
                    break;
            }
        }

        private void Kick(WeaponId weapon)
        {
            ViewModelRig rig = _rigs[(int)weapon];
            var chance = new Vector3(UnityEngine.Random.Range(-1f, 1f), UnityEngine.Random.Range(-1f, 1f), UnityEngine.Random.Range(-1f, 1f));
            Throw(rig, _feel.weaponKickback, _runner.View.Survivor(_survivorId).AdsProgress, chance, ref _kick, ref _turn);
            _sinceShot = 0f;
            if (!rig.PumpAction) _slideLeft = 1f;
            _casingDue = true;
        }

        private void Cut(bool met)
        {
            _cut.Start();
            _sinceShot = 0f;
            if (met) _freezeLeft = Mathf.Max(_freezeLeft, BiteSeconds);
        }

        /// <summary>
        /// The kick of one shot. Speeds, not offsets: the gun is thrown back and the spring brings it home, so every shot
        /// starts from where it is. Aimed, it comes straight back and hardly rises, because the target is right above it.
        /// </summary>
        internal static void Throw(ViewModelRig rig, float kickback, float aim, Vector3 chance, ref Spring kick, ref Spring turn)
        {
            float side = Mathf.Lerp(0.25f, 0.03f, aim), rise = Mathf.Lerp(0.28f, 0.01f, aim), back = Mathf.Lerp(1f, 0.45f, aim), tilt = Mathf.Lerp(1f, 0.16f, aim);
            kick.Speed += new Vector3(chance.x * side, rise, -back) * (kickback * rig.KickScale * 34f);
            turn.Speed += new Vector3(-1f, chance.y * 0.35f, chance.z * 0.8f) * (30f * tilt * rig.KickPitch);
        }

        internal static void StepKick(ref Spring kick, ref Spring turn, float dt)
        {
            kick.Step(Vector3.zero, 420f, 30f, dt);
            turn.Step(Vector3.zero, 380f, 24f, dt);
        }

        /// <summary>
        /// A shot throws the whole view up, and it takes up to a second to sink back. An aimed gun that went along would hide
        /// the target all that time, so it stays on the old mark while the picture moves. climb: pitch and yaw of the view.
        /// </summary>
        internal static Quaternion Stay(ViewModelRig rig, Vector2 climb, float aim, float magnification)
        {
            Vector2 back = Vector2.ClampMagnitude(climb, rig.SteadyDegrees) * (-aim / magnification);
            return Quaternion.Euler(back.x, back.y, 0f);
        }

        /// <summary>Draws a pose. The arms are bent at true proportions; only the finished picture is stretched.</summary>
        internal static void Draw(ViewModelRig rig, in ViewModelPose pose, Transform view, float magnification)
        {
            view.localScale = Vector3.one * Shrink;
            rig.Apply(pose, view);
            view.localScale = new Vector3(Shrink * magnification, Shrink * magnification, Shrink);
        }

        private void LateUpdate()
        {
            IMatchView view = _runner.View;
            if (view == null || !IsActive || _runner.Paused) return;
            ref readonly SurvivorState self = ref view.Survivor(_survivorId);
            _climb = Vector2.Lerp(_climb, new Vector2(self.RecoilPitch, self.RecoilYaw), 1f - Mathf.Exp(-RecoilSharpness * Time.deltaTime));
            _freezeCooldown -= Time.deltaTime;
            // A kill stops the gun for a moment, a blade when it gets there. The match itself never stops.
            if (_freezeLeft > 0f && !_cut.OnItsWay)
            {
                _freezeLeft -= Time.deltaTime;
                if (_shown >= 0) Place();
                return;
            }

            WeaponState weapon = self.Held;
            Show(self.Life == LifeState.Dead ? -1 : (int)weapon.Id);
            if (_shown < 0) return;
            Muffle(weapon.Silenced);
            float dt = Mathf.Min(Time.deltaTime, 0.1f);
            HoldThrowable(self, dt);
            Animate(self, weapon, view.Config.Weapons[(int)weapon.Id], view.Config.Survivor, dt);
            Scoped = _aim > ScopeAim && view.Config.Weapons[(int)weapon.Id].scopeFieldOfView > 0f && !self.Reloading;
            Place();
        }

        private void Place()
        {
            ViewModelRig rig = _rigs[_shown];
            _magnification = rig.Magnification(_eye.fieldOfView, _aim);
            Quaternion stay = Stay(rig, _climb, _aim, _magnification);
            ViewModelPose pose = _pose;
            pose.Position = stay * pose.Position;
            pose.Rotation = stay * pose.Rotation;
            // Before the eye there is the glass, not the gun.
            if (Scoped) pose.Position += Vector3.down * 4f;
            Draw(rig, pose, transform, _magnification);
        }

        /// <summary>Screws the silencer on, or shows a barrel without one.</summary>
        private void Muffle(bool silenced)
        {
            _silencers ??= new GameObject[_rigs.Length];
            GameObject silencer = _silencers[_shown];
            if (silencer == null)
            {
                if (!silenced || _loot == null) return;
                Transform loose = _loot.Loose(GearKind.Silencer, _rigs[_shown].Muzzle, gameObject.layer);
                if (loose == null) return;
                silencer = _silencers[_shown] = loose.gameObject;
                // Half of it lies behind its middle; its thread goes over the end of the barrel.
                loose.localPosition = Vector3.forward * 0.085f;
                loose.localRotation = Quaternion.identity;
                foreach (Renderer part in silencer.GetComponentsInChildren<Renderer>(true)) part.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            if (silencer.activeSelf != silenced) silencer.SetActive(silenced);
        }

        /// <summary>The left hand leaves the gun, shows what it is going to throw, and throws it when the button is let go.</summary>
        private void HoldThrowable(in SurvivorState self, float dt)
        {
            bool raised = Raising && self.Life == LifeState.Healthy && self.Throwables > 0 && self.Action == HoldAction.None && _toss >= 1f;
            if (raised && self.Throwable != _inHandKind || _inHand == null && raised)
            {
                if (_inHand != null) Destroy(_inHand.gameObject);
                _inHandKind = self.Throwable;
                _inHand = _loot != null ? _loot.Loose(_inHandKind, transform, gameObject.layer) : null;
                if (_inHand != null)
                    foreach (Renderer part in _inHand.GetComponentsInChildren<Renderer>(true)) part.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            // Letting go throws; another use of the hands only lowers it.
            if (_wasRaised && !raised && !Raising && self.Life == LifeState.Healthy && _raise > 0.05f) _toss = 0f;
            _wasRaised = raised;
            _raise = Mathf.MoveTowards(_raise, raised || _toss < 0.7f ? 1f : 0f, dt / RaiseSeconds);
            _toss = Mathf.Min(1f, _toss + dt / TossSeconds);
        }

        private void Raise(ViewModelRig rig, ref ViewModelPose pose)
        {
            bool shows = _raise > 0f && _inHand != null && (_toss >= 1f || _toss < 0.42f);
            if (_inHand != null && _inHand.gameObject.activeSelf != shows) _inHand.gameObject.SetActive(shows);
            if (_raise <= 0f) return;
            float raise = Ease(_raise), draw = Ease(Between(_toss, 0f, 0.2f)), swing = Ease(Between(_toss, 0.2f, 0.45f)), fall = Ease(Between(_toss, 0.45f, 0.85f));
            if (_toss >= 1f) draw = swing = fall = 0f;
            pose.LeftAway = raise;
            pose.LeftPlace = Vector3.Lerp(Vector3.Lerp(Vector3.Lerp(Vector3.Lerp(s_gone, s_heldPlace, raise), s_backPlace, draw), s_letGo, swing), s_gone, fall);
            pose.LeftTurn = Quaternion.Slerp(Quaternion.Slerp(s_heldTurn, s_backTurn, draw * (1f - swing)), s_goneTurn, swing);
            pose.Position += new Vector3(0.045f, -0.05f, -0.03f) * raise;
            pose.Rotation = Quaternion.Euler(7f * raise, 5f * raise, -7f * raise) * pose.Rotation;
            if (_inHand != null && !_inHand.IsChildOf(rig.transform)) rig.GiveLeft(_inHand);
        }

        private void Animate(in SurvivorState self, in WeaponState weapon, WeaponConfig config, SurvivorConfig body, float dt)
        {
            ViewModelRig rig = _rigs[_shown];
            _sinceShot += dt;
            float speed = new Vector2(self.Velocity.x, self.Velocity.z).magnitude;
            float aim = _aim = Ease(self.AdsProgress);
            bool busy = self.Action != HoldAction.None;
            bool sprinting = speed > (body.walkSpeed + body.sprintSpeed) * 0.5f && self.Grounded && !self.Reloading && !busy && _sinceShot > 0.35f;
            _sprint = Mathf.MoveTowards(_sprint, sprinting ? 1f : 0f, dt / (sprinting ? 0.22f : 0.12f));
            _lowered = Mathf.MoveTowards(_lowered, busy ? 1f : 0f, dt / 0.18f);
            _stride = Mathf.MoveTowards(_stride, self.Grounded ? Mathf.Clamp01(speed / body.walkSpeed) : 0f, dt / 0.15f);
            _steps += dt * speed * Mathf.Lerp(1.55f, 1.3f, _sprint);
            if (self.Grounded && !_wasGrounded) _jolt.Speed += new Vector3(0f, -0.5f, 0f);
            _wasGrounded = self.Grounded;

            Quaternion eyes = transform.parent.rotation;
            StepSprings(eyes, self.Grounded ? 0f : Mathf.Clamp(self.Velocity.y, -4f, 4f), dt);
            _shock.Step(dt);
            _stagger.Step(dt);

            float loose = 1f - 0.88f * aim, run = Ease(_sprint);
            Vector3 position = Vector3.Lerp(rig.HipPosition, rig.AimPosition, aim);
            Quaternion rotation = Quaternion.Slerp(rig.HipRotation, rig.AimRotation, aim);
            if (self.Crouching)
            {
                position += new Vector3(-0.012f, -0.008f, 0f) * (1f - aim);
                rotation *= Quaternion.Euler(0f, 0f, 5f * (1f - aim));
            }

            // Standing still the gun breathes; walking it swings once per two steps and dips on each.
            float t = Time.time, swing = Mathf.Sin(_steps), dip = -Mathf.Abs(Mathf.Cos(_steps));
            position += loose * new Vector3(Mathf.Sin(t * 0.9f) * 0.0016f, Mathf.Sin(t * 1.55f) * 0.0026f, 0f);
            rotation *= Quaternion.Euler(Mathf.Sin(t * 1.55f + 0.6f) * 0.28f * loose, Mathf.Sin(t * 0.7f) * 0.35f * loose, 0f);
            float step = _stride * loose * Mathf.Lerp(1f, 2.6f, run);
            position += step * new Vector3(swing * 0.0085f, (dip + 0.6f) * 0.0095f, 0f);
            rotation *= Quaternion.Euler(-(dip + 0.6f) * 0.7f * step, swing * 0.8f * step, -swing * 1.1f * step);

            position = Vector3.Lerp(position, rig.HipPosition + rig.RunShift, run) + (position - Vector3.Lerp(rig.HipPosition, rig.AimPosition, aim)) * run;
            rotation = Quaternion.Slerp(rotation, rotation * rig.RunTurn, run);

            ViewModelPose pose = ViewModelPose.At(position, rotation);
            if (rig.OneHanded)
            {
                _cut.Step(dt);
                Swing(rig, ref _cut, ref pose);
            }
            else
            {
                pose.Slide = Slide(rig, self, weapon, dt);
                pose.Trigger = Mathf.Clamp01(1f - _sinceShot / 0.12f);
                pose.Hammer = Mathf.Clamp01(1f - pose.Slide);
                pose.MagazineShown = rig.SingleShot ? weapon.Magazine > 0 || self.Reloading : !rig.ShellByShell;
                PullBolt(rig, ref pose);
                pose.LeftShift = rig.AimLeftShift * aim;
                Reload(rig, self, config, ref pose, dt);
            }
            Shove(ref pose, dt);
            Raise(rig, ref pose);

            // A drawn gun comes up from below; hands that open a gate or tie a bandage take it out of the picture.
            float equip = config.equipSeconds > 0f ? Ease(self.EquipLeft / config.equipSeconds) : 0f, low = Mathf.Max(equip, Ease(_lowered));
            pose.Position += new Vector3(0.03f, -0.34f, -0.05f) * low;
            pose.Rotation = Quaternion.Euler(38f * low, -12f * low, -14f * low) * pose.Rotation;

            float steady = Mathf.Lerp(1f, 0.35f, aim);
            Vector3 lag = _lag.Value * steady;
            pose.Position += _kick.Value + _jolt.Value * steady + new Vector3(lag.y * 0.0016f, lag.x * -0.0013f, 0f);
            pose.Rotation = Quaternion.Euler(-lag.x * 0.35f, lag.y * -0.45f, lag.y * -0.5f) * pose.Rotation * Quaternion.Euler(_turn.Value);
            _shock.Clench(ref pose, steady);
            _stagger.Fling(ref pose, self.Yaw, aim, 1f);
            _pose = pose;
        }

        internal static void Swing(ViewModelRig rig, ref BladeSwing cut, ref ViewModelPose pose)
        {
            pose.RightToElbow = rig.RightToElbow;
            cut.Apply(ref pose, CutArc);
        }

        private void StepSprings(Quaternion eyes, float fall, float dt)
        {
            Vector3 moved = (Quaternion.Inverse(_lastView) * eyes).eulerAngles;
            _lastView = eyes;
            var rate = new Vector3(Mathf.DeltaAngle(0f, moved.x), Mathf.DeltaAngle(0f, moved.y), 0f) / Mathf.Max(dt, 1e-4f);
            rate = Vector3.ClampMagnitude(rate * 0.045f, 9f);
            // Small steps keep stiff springs stable at a low frame rate.
            for (float left = dt; left > 0f; left -= 0.005f)
            {
                float h = Mathf.Min(left, 0.005f);
                StepKick(ref _kick, ref _turn, h);
                _lag.Step(rate, 130f, 19f, h);
                _jolt.Step(new Vector3(0f, -fall * 0.006f, 0f), 170f, 17f, h);
            }
        }

        private float Slide(ViewModelRig rig, in SurvivorState self, in WeaponState weapon, float dt)
        {
            if (rig.PumpAction)
            {
                if (_casingDue && _sinceShot > PumpBack + 0.06f) Eject(weapon.Id);
                return Pump(_sinceShot);
            }
            if (_casingDue) Eject(weapon.Id);
            _slideLeft = Mathf.MoveTowards(_slideLeft, 0f, dt / 0.07f);
            if (rig.SlideLocksOpen && weapon.Magazine == 0 && !self.Reloading) return 1f;
            return Mathf.Sin(_slideLeft * Mathf.PI * 0.5f);
        }

        /// <summary>After a shot the right hand goes to the bolt, pulls it with it, and comes back.</summary>
        private void PullBolt(ViewModelRig rig, ref ViewModelPose pose)
        {
            if (rig.BoltReach == Vector3.zero) return;
            _boltHand = BoltHand(_sinceShot);
            pose.RightShift = (rig.BoltReach + Vector3.back * (rig.SlideTravel * pose.Slide)) * _boltHand;
            pose.Trigger *= 1f - _boltHand;
            pose.Rotation *= Quaternion.Euler(-2f * _boltHand, 0f, 9f * _boltHand);
        }

        internal static float BoltHand(float sinceShot) => Ease(Between(sinceShot, 0.06f, PumpBack)) * (1f - Ease(Between(sinceShot, PumpForward, PumpForward + 0.16f)));

        internal static float Pump(float sinceShot) => Ease(Between(sinceShot, PumpBack, PumpBack + 0.1f)) * (1f - Ease(Between(sinceShot, PumpHold, PumpForward)));

        private void Eject(WeaponId weapon)
        {
            _casingDue = false;
            CaseEjected?.Invoke(weapon);
        }

        private void Reload(ViewModelRig rig, in SurvivorState self, WeaponConfig config, ref ViewModelPose pose, float dt)
        {
            bool started = self.Reloading && !_wasReloading;
            _wasReloading = self.Reloading;
            if (started) _casingDue = false;
            if (self.Reloading)
            {
                ViewModelPose before = pose;
                if (rig.ShellByShell) LoadShell(rig, self.ReloadLeft, config, ref pose);
                else ChangeMagazine(rig, 1f - self.ReloadLeft / config.reloadSeconds, _emptyReload, ref pose);
                pose.Position += rig.ReloadShift * ReloadCloseness(rig, self.ReloadLeft, config);
                _leftoverPosition = pose.Position - before.Position;
                _leftoverRotation = Quaternion.Inverse(before.Rotation) * pose.Rotation;
                _leftoverHand = pose.LeftOnMagazine;
                _leftover = 1f;
                return;
            }
            // A reload that ends with the gun still in front of the eyes gives it back instead of dropping it.
            if (_leftover <= 0f) return;
            _leftover = Mathf.MoveTowards(_leftover, 0f, dt / 0.22f);
            float rest = Ease(_leftover);
            pose.Position += _leftoverPosition * rest;
            pose.Rotation *= Quaternion.Slerp(Quaternion.identity, _leftoverRotation, rest);
            pose.LeftOnMagazine = _leftoverHand * rest;
        }

        /// <summary>How far the gun has come from the hip to the place where it is reloaded. left: SurvivorState.ReloadLeft.</summary>
        internal static float ReloadCloseness(ViewModelRig rig, float left, WeaponConfig config)
        {
            if (rig.ShellByShell) return Ease(1f - Mathf.Clamp01((left - config.reloadPerShellSeconds) / Mathf.Max(0.01f, config.reloadStartSeconds)));
            float t = 1f - left / config.reloadSeconds;
            return Ease(Between(t, 0f, 0.16f)) * (1f - Ease(Between(t, 0.82f, 1f)));
        }

        /// <summary>t runs from 0 to 1 over the reload. The rounds count when it ends, so the magazine is home before that.</summary>
        internal static void ChangeMagazine(ViewModelRig rig, float t, bool empty, ref ViewModelPose pose)
        {
            float tilt = Ease(Between(t, 0f, 0.14f)) * (1f - Ease(Between(t, 0.84f, 1f)));
            float gone = Ease(Between(t, 0.17f, 0.34f)) * (1f - Ease(Between(t, 0.42f, 0.62f)));
            float tug = Mathf.Sin(Between(t, 0.13f, 0.21f) * Mathf.PI), slap = Mathf.Sin(Between(t, 0.61f, 0.72f) * Mathf.PI);
            float rack = Mathf.Sin(Between(t, 0.78f, 0.9f) * Mathf.PI);
            // A cylinder only swings out, a box has to come all the way.
            float far = Mathf.Clamp01(rig.MagazineOut.magnitude / 0.25f);

            pose.Position += tilt * new Vector3(-0.035f, 0.035f, -0.02f) + new Vector3(0f, -0.012f * tug + 0.016f * slap, 0f);
            pose.Rotation *= Quaternion.Euler(-13f * tilt + 2.5f * tug - 3.5f * slap, -7f * tilt, -20f * tilt);
            pose.LeftOnMagazine = Ease(Between(t, 0.02f, 0.13f)) * (1f - Ease(Between(t, 0.7f, 0.84f)));
            pose.LeftOpen = Mathf.Sin(Between(t, 0.01f, 0.13f) * Mathf.PI) + Mathf.Sin(Between(t, 0.68f, 0.84f) * Mathf.PI);
            pose.MagazineOffset = rig.MagazineOut * gone + new Vector3(0f, -0.035f * far, 0f) * Ease(Between(gone, 0f, 0.15f));
            pose.MagazineTilt = Quaternion.Euler(-24f * gone * far, 0f, 14f * gone * far);
            if (!empty) return;
            if (rig.SlideLocksOpen) pose.Slide = 1f - Ease(Between(t, 0.74f, 0.78f));
            else
            {
                pose.Slide = rack;
                pose.Position += new Vector3(0f, 0f, -0.02f * rack);
                pose.Rotation *= Quaternion.Euler(0f, 0f, 8f * rack);
            }
        }

        /// <summary>left: seconds until the next shell counts.</summary>
        internal static void LoadShell(ViewModelRig rig, float left, WeaponConfig config, ref ViewModelPose pose)
        {
            float each = config.reloadPerShellSeconds, t = 1f - Mathf.Clamp01(left / each);
            float tilt = Ease(1f - Mathf.Clamp01((left - each) / Mathf.Max(0.01f, config.reloadStartSeconds)));
            float away = 1f - Ease(Between(t, 0.05f, 0.5f)), push = Ease(Between(t, 0.55f, 0.85f));
            pose.Position += tilt * new Vector3(-0.03f, 0.05f, -0.02f) + new Vector3(0f, 0.006f * push * (1f - Between(t, 0.85f, 1f)), 0f);
            pose.Rotation *= Quaternion.Euler(-10f * tilt, -8f * tilt, -34f * tilt);
            pose.LeftOnMagazine = tilt;
            pose.MagazineShown = t > 0.02f && t < 0.86f;
            pose.MagazineOffset = rig.MagazineOut * away + new Vector3(0f, 0.012f, 0.05f) * push;
            pose.MagazineTilt = Quaternion.Euler(18f * away, 0f, 0f);
            pose.LeftOpen = 0.6f * Between(t, 0.86f, 0.95f);
        }

        private void Shove(ref ViewModelPose pose, float dt)
        {
            if (_shove >= 1f) return;
            _shove = Mathf.Min(1f, _shove + dt / 0.42f);
            Push(ref pose, _shove, _shoveSide);
        }

        /// <summary>The gun goes across and into whatever is in front, then back. t runs from 0 to 1.</summary>
        internal static void Push(ref ViewModelPose pose, float t, float side)
        {
            float ready = Mathf.Sin(Between(t, 0f, 0.28f) * Mathf.PI * 0.5f) * (1f - Ease(Between(t, 0.4f, 1f)));
            float thrust = Ease(Between(t, 0.1f, 0.32f)) * (1f - Ease(Between(t, 0.4f, 0.95f)));
            pose.Position += new Vector3(-0.1f * ready, 0.035f * ready, 0.2f * thrust);
            pose.Rotation *= Quaternion.Euler(-8f * ready, (-52f + 10f * side) * ready, 22f * ready);
        }

        private void Show(int weapon)
        {
            if (weapon == _shown) return;
            if (_shown >= 0) _models[_shown].SetActive(false);
            _shown = weapon;
            _casingDue = false;
            _sinceShot = 10f;
            _leftover = 0f;
            _cut = default;
            Scoped = false;
            if (_inHand != null) _inHand.SetParent(transform, false);
            if (_shown >= 0) _models[_shown].SetActive(true);
        }

        internal static float Between(float t, float from, float to) => Mathf.Clamp01((t - from) / (to - from));
        internal static float Ease(float t) => Mathf.SmoothStep(0f, 1f, t);
    }
}
