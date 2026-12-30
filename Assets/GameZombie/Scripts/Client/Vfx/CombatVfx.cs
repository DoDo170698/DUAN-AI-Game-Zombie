using System;
using System.Collections.Generic;
using GameZombie.Host;
using GameZombie.Sim;
using UnityEngine;
using UnityEngine.Rendering;
using Random = UnityEngine.Random;

namespace GameZombie.Client
{
    /// <summary>Materials and meshes of the combat effects, made by VfxArtBuilder.</summary>
    [Serializable]
    public sealed class CombatVfxArt
    {
        public Material Flash, Glow, Drop, Smoke, Blood, Decal, Brass, Shell, Fire;
        public Mesh Box, BrassCase, ShellCase;
        /// <summary>FlashShapes for each of the first three WeaponIds, one after the other; then, from SideFlash on, FlashShapes for any gun with the sights up.</summary>
        public Mesh[] Flashes;
        public const int FlashShapes = 2, SideFlash = 3 * FlashShapes;
        public RainArt Rain;
        public StreetArt Street;
        /// <summary>For the levels with a rescue.</summary>
        public RescueBus Coach;
    }

    /// <summary>
    /// Muzzle flashes, tracers, cases, impacts and blood. All of it comes from gameplay events, all of it from fixed pools
    /// that exist before the first shot (07-graphics-plan.md section 4.3), and none of it feeds back into the match.
    /// </summary>
    [DefaultExecutionOrder(10)]
    public sealed partial class CombatVfx : MonoBehaviour
    {
        private const int FlashCount = 6, LightCount = 2, TracerCount = 32, CaseCount = 40, BloodMarks = 64, BulletMarks = 96;
        /// <summary>The best tier keeps the traces of a fight so many times longer, and has so many times more of them.</summary>
        private const int UltraTraces = 3;
        private const int BloodMarksPerFrame = 3;
        private const float LampsAhead = 0.9f;
        private const float BloodReach = 3f;
        private const float CaseSight = 12f;
        private const float WidePicture = 16f / 9f;
        /// <summary>
        /// BrightestHit: light that each of the player's two lamps throws at most on the nearest thing a shot hits.
        /// BrightestSide: the same for walls beside the gun.
        /// </summary>
        private const float LampStrength = 5f, BeamStrength = 20f, BrightestHit = 1f, BrightestSide = 0.7f, NoHit = 100f, BeamAngle = 150f, BeamCore = 70f;

        private struct Tracer { public LineRenderer Line; public Vector3 From, To; public float Left; }
        private struct Flash { public Transform Root; public MeshFilter Shape; public MeshRenderer Body; public float Left, Size, Roll, Mirror; public int Owner; public WeaponId Weapon; }

        [SerializeField] private MatchRunner _runner;
        [SerializeField] private GameFeelConfigAsset _feelAsset;
        [Tooltip("Optional: the player's own gun.")]
        [SerializeField] private WeaponViewModel _viewModel;
        [Tooltip("Optional: the hit flash of zombies follows FlashScale.")]
        [SerializeField] private ZombieRenderer _zombies;
        [SerializeField] private CombatVfxArt _art;
        [Tooltip("What flies when somebody throws or shoots something one can see.")]
        [SerializeField] private LootArtAsset _loot;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private readonly Tracer[] _tracers = new Tracer[TracerCount];
        private readonly Flash[] _flashes = new Flash[FlashCount];
        private readonly Light[] _lights = new Light[LightCount];
        private readonly float[] _lightLeft = new float[LightCount];
        private Dictionary<Collider, SurfaceKind> _surfaces;
        /// <summary>Null in a level without a rescue.</summary>
        private RescueBus _coach;
        private SurvivorView[] _survivors;
        /// <summary>Shots of each survivor, so that two in a row never show the same flash.</summary>
        private int[] _shots;
        private Light _ownLamp, _ownBeam;
        private Vector3 _ownEye, _ownWay;
        private float _ownLightLeft, _ownFree, _ownLampMost, _ownBeamMost;
        private LampLimit.Post[] _posts = Array.Empty<LampLimit.Post>();
        private ImpactDecals _bloodMarks, _bulletMarks;
        private SpentCases _cases;
        private RainView _rain;
        /// <summary>Null where the street lamps burn.</summary>
        private BlackoutView _dark;
        private KaraokeView _karaoke;
        private StreetLife _street;
        private Transform _eyes;
        private MaterialPropertyBlock _flashColor;
        private GameFeelConfig _feel;
        private ParticleSystem _smoke, _drops, _mist, _sparks;
        private int _nextTracer, _nextFlash, _nextLight, _playerId = -1, _marksThisFrame;
        private float _flashScale = 1f;
        private bool _reduceGore;

        /// <summary>
        /// "Reduce flashes": below 1 the muzzle flash is smaller and dimmer and lights nothing, sparks are dimmer, and the
        /// flash of hit zombies is weaker. 1 = everything.
        /// </summary>
        public float FlashScale
        {
            get => _flashScale;
            set
            {
                _flashScale = Mathf.Clamp01(value);
                if (_zombies != null) _zombies.FlashScale = _flashScale;
                if (_street != null) _street.Calm = _flashScale < 1f;
            }
        }

        /// <summary>A hint of blur on whatever moves fast across the picture; from the tier High on.</summary>
        public bool MotionBlur
        {
            get => _street != null && _street.MotionBlur;
            set
            {
                if (_street != null) _street.MotionBlur = value;
            }
        }

        /// <summary>Less blood in the air and on the bodies, none on walls, a small stain under the dead.</summary>
        public bool ReduceGore
        {
            get => _reduceGore;
            set
            {
                _reduceGore = value;
                if (_zombies != null) _zombies.BloodScale = value ? 0.12f : 1f;
            }
        }

        /// <summary>
        /// The camera stands in the head of this survivor, and there is no gun in the picture that a flash could sit on.
        /// His shots light the street all the same.
        /// </summary>
        internal int BarehandedEyes { get; set; } = -1;

        /// <summary>Shots of this survivor start at the first-person gun.</summary>
        public void Follow(int survivorId) => _playerId = survivorId;

        /// <summary>False in a scene from before the present flashes: it must be built again.</summary>
        internal bool IsWired => _art?.Flashes != null && _art.Flashes.Length > CombatVfxArt.SideFlash && Array.TrueForAll(_art.Flashes, mesh => mesh != null);

        private void Awake()
        {
            if (!IsWired)
            {
                enabled = false;
                Debug.LogError(gameObject.scene.name + " is out of date and shows no combat effects: run GameZombie/Build All Content.", this);
                return;
            }
            _feel = _feelAsset.Values;
            // Null in a scene from before the street came to life.
            if (_art.Street?.Life != null) _street = StreetLife.Create(gameObject, _art.Street);
            if (_art.Coach != null) _coach = RescueBus.Create(_art.Coach, transform, _runner, _street);
            if (BlackoutView.IsDark(gameObject)) _dark = new BlackoutView(_art.Glow, _zombies);
            _flashColor = new MaterialPropertyBlock();
            for (int i = 0; i < TracerCount; i++) _tracers[i].Line = CreateTracer();
            for (int i = 0; i < FlashCount; i++) _flashes[i] = CreateFlash();
            for (int i = 0; i < LightCount; i++) _lights[i] = CreateLight();
            _ownLamp = CreateLight();
            _ownBeam = CreateLight();
            SetUpBeam(_ownBeam);
            _smoke = CreateParticles("Smoke", _art.Smoke, 150, -0.02f, 2, stretch: 0f, grow: 2.6f);
            _mist = CreateParticles("Blood Mist", _art.Blood, 48, 0.25f, 2, stretch: 0f, grow: 2.1f);
            _drops = CreateParticles("Drops", _art.Drop, 320, 1f, 1, stretch: 0.035f, grow: 1f);
            _sparks = CreateParticles("Sparks", _art.Glow, 96, 0.7f, 1, stretch: 0.03f, grow: 1f);
            if (_coach != null) _coach.Dust = CreateParticles("Dust", _art.Smoke, 48, 0f, 2, stretch: 0f, grow: 2.4f);
            int more = QualitySettings.GetQualityLevel() == (int)GraphicsTier.Ultra ? UltraTraces : 1;
            _bloodMarks = new ImpactDecals(BloodMarks * more, 30f * more, _art.Box, _art.Decal);
            _bulletMarks = new ImpactDecals(BulletMarks * more, 60f * more, _art.Box, _art.Decal);
            CreateSpecialPools();
            CreateGearPools();
            _cases = new SpentCases(CaseCount * more, _art.BrassCase, _art.Brass, _art.ShellCase, _art.Shell);
        }

        private void Start()
        {
            _surfaces = SurfaceTag.ReadLevel();
            _survivors = FindObjectsByType<SurvivorView>();
            Array.Sort(_survivors, (a, b) => a.SurvivorId.CompareTo(b.SurvivorId));
            _shots = new int[_survivors.Length];
            _posts = LampLimit.FindPosts();
        }

        private void OnEnable()
        {
            _runner.GameplayEventRaised += OnGameplayEvent;
            if (_viewModel != null) _viewModel.CaseEjected += ThrowCase;
        }

        /// <summary>Null in a dry stage, in a scene without a camera or from before the weather.</summary>
        internal RainView Rain => _rain;

        private void OnDestroy()
        {
            _rain?.Release();
            _dark?.Release();
        }

        private void OnDisable()
        {
            _runner.GameplayEventRaised -= OnGameplayEvent;
            if (_viewModel != null) _viewModel.CaseEjected -= ThrowCase;
        }

        private void OnGameplayEvent(GameplayEvent e)
        {
            switch (e.Type)
            {
                case GameplayEventType.ShotFired:
                    ShowFlash(e.ActorId, (WeaponId)e.Param, e.Direction, e.Silenced);
                    break;
                case GameplayEventType.BulletImpact:
                    DimOwnLight(e.ActorId, e.Position);
                    Impact(e);
                    break;
                case GameplayEventType.ZombieHit:
                    DimOwnLight(e.ActorId, e.Position);
                    if (HitShell(e)) break;
                    Bleed(e.Position, e.Direction, (HitZone)e.Param == HitZone.Head ? 1.35f : 1f, killed: false);
                    break;
                case GameplayEventType.ZombieKilled:
                    DimOwnLight(e.ActorId, e.Position);
                    Bleed(e.Position, e.Direction, (HitZone)e.Param == HitZone.Head ? 1.8f : 1.4f, killed: true);
                    break;
                case GameplayEventType.SpecialPartHit:
                case GameplayEventType.SpecialPartBroken:
                case GameplayEventType.ShockArc:
                case GameplayEventType.ShockBurst:
                case GameplayEventType.PorterSweep:
                    OnSpecialEvent(e);
                    break;
                default:
                    if (!OnGearEvent(e)) OnBossEvent(e);
                    break;
            }
        }

        private bool IsFirstPerson(int survivorId) => survivorId == _playerId && _viewModel != null && _viewModel.IsActive;

        private Vector3 Muzzle(int survivorId) =>
            IsFirstPerson(survivorId) ? _viewModel.MuzzlePosition : _survivors[survivorId].Body.Muzzle.position;

        // ------------------------------------------------------------------------------------------------ gun

        /// <param name="quiet">With a silencer there is no fire at the muzzle, only smoke.</param>
        private void ShowFlash(int survivorId, WeaponId gun, Vector3 direction, bool quiet)
        {
            // Whatever is not told apart here looks like the one it handles like. A string makes no fire at all.
            WeaponId weapon = gun.Like();
            if (weapon == WeaponId.Machete || gun == WeaponId.Crossbow) return;
            if (quiet)
            {
                Puff(survivorId, weapon, Muzzle(survivorId) + direction * 0.18f, direction);
                if (!IsFirstPerson(survivorId)) ThrowCase(survivorId, gun);
                return;
            }
            bool own = IsFirstPerson(survivorId), sights = own && _viewModel.Aim > 0.5f;
            Vector3 muzzle = Muzzle(survivorId);
            int shape = _shots[survivorId]++ % CombatVfxArt.FlashShapes;

            ref Flash flash = ref _flashes[_nextFlash];
            _nextFlash = (_nextFlash + 1) % FlashCount;
            flash.Owner = survivorId;
            flash.Weapon = weapon;
            flash.Left = _feel.muzzleFlashSeconds;
            flash.Size = Random.Range(0.85f, 1f) * Mathf.Lerp(0.6f, 1f, _flashScale);
            flash.Roll = sights ? Random.Range(-6f, 6f) : Random.Range(0f, 360f);
            flash.Mirror = Random.value < 0.5f ? -1f : 1f;
            flash.Shape.sharedMesh = _art.Flashes[(sights ? CombatVfxArt.SideFlash : (int)(weapon == WeaponId.Smg ? WeaponId.Rifle : weapon) * CombatVfxArt.FlashShapes) + shape];
            PlaceFlash(ref flash);
            flash.Body.enabled = survivorId != BarehandedEyes;

            if (_flashScale >= 1f && own)
            {
                _ownEye = _viewModel.Eye.transform.position;
                _ownWay = direction;
                _ownFree = NoHit;
                _ownLightLeft = _feel.muzzleFlashSeconds;
                Vector3 lamps = _ownEye + _ownWay * LampsAhead;
                Quaternion turn = Quaternion.LookRotation(_ownWay);
                _ownLampMost = LampLimit.Strongest(_ownEye, lamps, turn, 360f, 350f, BrightestSide, LampStrength);
                _ownBeamMost = LampLimit.Strongest(_ownEye, lamps, turn, BeamAngle, BeamCore, BrightestSide, BeamStrength);
                _ownLampMost = LampLimit.Bodies(_runner.View, survivorId, lamps, _ownWay, 360f, 350f, _ownLampMost);
                _ownBeamMost = LampLimit.Bodies(_runner.View, survivorId, lamps, _ownWay, BeamAngle, BeamCore, _ownBeamMost);
                _ownLampMost = LampLimit.Posts(_posts, lamps, _ownWay, 360f, 350f, _ownLampMost);
                _ownBeamMost = LampLimit.Posts(_posts, lamps, _ownWay, BeamAngle, BeamCore, _ownBeamMost);
                PlaceOwnLights(_ownLamp, _ownBeam, _ownEye, _ownWay, _ownFree, _ownLampMost, _ownBeamMost);
                _ownLamp.enabled = _ownBeam.enabled = true;
            }
            else if (_flashScale >= 1f)
            {
                Light light = _lights[_nextLight];
                _lightLeft[_nextLight] = _feel.muzzleFlashSeconds;
                _nextLight = (_nextLight + 1) % LightCount;
                light.transform.position = muzzle + direction * 0.12f + Vector3.up * 0.05f;
                light.intensity = LampLimit.Around(light.transform.position, BrightestSide, LampStrength);
                light.enabled = true;
            }

            if (!own) ThrowCase(survivorId, gun);
            Puff(survivorId, weapon, muzzle, direction);
        }

        private void Puff(int survivorId, WeaponId weapon, Vector3 muzzle, Vector3 direction)
        {
            if (survivorId == BarehandedEyes) return;
            bool own = IsFirstPerson(survivorId);
            // Thin wisps; in front of the player's own sights there is hardly any.
            Color grey = new Color(0.56f, 0.55f, 0.54f, own ? Mathf.Lerp(0.16f, 0.06f, _viewModel.Aim) : 0.22f);
            for (int i = weapon == WeaponId.Shotgun ? 3 : 1; i > 0; i--)
                Emit(_smoke, muzzle + direction * Random.Range(0.03f, 0.25f), direction * Random.Range(0.6f, 1.8f) + Random.insideUnitSphere * 0.25f + Vector3.up * 0.15f,
                    own ? 0.06f : 0.14f, Random.Range(0.4f, 0.9f), grey);
        }

        /// <summary>The flash stays on the moving muzzle and is already fading in its second frame.</summary>
        private void PlaceFlash(ref Flash flash)
        {
            float aim = 0f, width;
            Vector3 place;
            Quaternion barrel;
            if (IsFirstPerson(flash.Owner))
            {
                aim = _viewModel.Aim;
                (place, width) = OwnFlash(_viewModel.Eye, flash.Weapon, _viewModel.DrawnMuzzle, aim);
                barrel = _viewModel.MuzzleRotation;
            }
            else
            {
                Transform muzzle = _survivors[flash.Owner].Body.Muzzle;
                (place, barrel) = (muzzle.position, muzzle.rotation);
                width = flash.Weapon == WeaponId.Shotgun ? 0.36f : flash.Weapon == WeaponId.Rifle ? 0.26f : 0.18f;
            }
            flash.Root.SetPositionAndRotation(place, barrel * Quaternion.Euler(0f, 0f, flash.Roll));
            flash.Root.localScale = new Vector3(flash.Mirror, 1f, 1f) * (width * flash.Size);
            _flashColor.SetColor(BaseColorId, FlashColor(flash.Left / _feel.muzzleFlashSeconds, aim) * _flashScale);
            flash.Body.SetPropertyBlock(_flashColor);
        }

        /// <summary>Dimmer as it ages, and with the sights up, where glare would hide the target.</summary>
        internal static Color FlashColor(float left, float aim) => new Color(1f, 0.95f, 0.86f) * (Mathf.Lerp(0.8f, 3.2f, left) * Mathf.Lerp(1f, 0.6f, aim));

        /// <summary>
        /// The player's own flash is measured by the picture, not by the gun: its width is a share of a 16:9 picture, of which
        /// the flames fill a good half. With the sights up they leave the muzzle to both sides of the gun and stay below the
        /// line of sight, so that the target never disappears behind them. muzzle: where it is drawn.
        /// </summary>
        internal static (Vector3 Place, float Width) OwnFlash(Camera eye, WeaponId weapon, Vector3 muzzle, float aim)
        {
            Transform view = eye.transform;
            float height = 2f * Mathf.Tan(eye.fieldOfView * 0.5f * Mathf.Deg2Rad) * Vector3.Dot(muzzle - view.position, view.forward);
            float share = weapon == WeaponId.Shotgun ? Mathf.Lerp(0.2f, 0.22f, aim) : weapon == WeaponId.Rifle ? Mathf.Lerp(0.13f, 0.19f, aim) : Mathf.Lerp(0.11f, 0.16f, aim);
            // The rifle's muzzle lies deep enough below its tall front sight.
            float below = weapon == WeaponId.Shotgun ? 0.052f : weapon == WeaponId.Pistol ? 0.042f : 0f;
            return (muzzle - view.up * (height * below * aim), height * WidePicture * share);
        }

        /// <summary>
        /// Two lamps for the player's own shot: one for gun and hands, and a wide beam that starts ahead of the gun and shows
        /// the street. A single lamp strong enough for a wall at six metres would burn out the gun. Light falls off with the
        /// square of the distance, so a hit close by dims both, or a face in front of the muzzle would turn white.
        /// free: metres from the eye to the nearest thing the shot hit. The last two: what the walls beside the gun allow.
        /// </summary>
        internal static void PlaceOwnLights(Light lamp, Light beam, Vector3 eye, Vector3 way, float free, float lampMost = LampStrength, float beamMost = BeamStrength)
        {
            float ahead = Mathf.Min(LampsAhead, free * 0.5f), gap = free - ahead;
            lamp.transform.position = eye + way * ahead;
            beam.transform.SetPositionAndRotation(eye + way * ahead, Quaternion.LookRotation(way));
            lamp.intensity = Mathf.Min(lampMost, BrightestHit * gap * gap);
            beam.intensity = Mathf.Min(beamMost, BrightestHit * gap * gap);
        }

        private void DimOwnLight(int survivorId, Vector3 hit)
        {
            if (_ownLightLeft <= 0f || !IsFirstPerson(survivorId)) return;
            float free = Vector3.Distance(_ownEye, hit);
            if (free >= _ownFree) return;
            _ownFree = free;
            PlaceOwnLights(_ownLamp, _ownBeam, _ownEye, _ownWay, _ownFree, _ownLampMost, _ownBeamMost);
        }

        private void ThrowCase(WeaponId weapon)
        {
            if (!LeavesCase(weapon)) return;
            Vector3 side = _viewModel.EjectDirection;
            ref readonly SurvivorState self = ref _runner.View.Survivor(_playerId);
            Vector3 speed = side * Random.Range(1.7f, 2.6f) + Vector3.up * Random.Range(0.7f, 1.3f) - _viewModel.transform.forward * Random.Range(0f, 0.5f) + self.Velocity;
            _cases.Throw(_viewModel.EjectPosition, speed, _viewModel.MuzzleRotation, weapon.Like() == WeaponId.Shotgun);
        }

        /// <summary>A cylinder keeps them, a shell falls out when the next goes in, and the others have none.</summary>
        private static bool LeavesCase(WeaponId weapon) =>
            weapon.Like() != WeaponId.Machete && weapon != WeaponId.Crossbow && weapon != WeaponId.Launcher && weapon != WeaponId.Revolver;

        private void ThrowCase(int survivorId, WeaponId weapon)
        {
            if (!LeavesCase(weapon)) return;
            Transform eject = _survivors[survivorId].Body.Eject;
            Camera eye = Camera.main;
            if (eye == null || (eject.position - eye.transform.position).sqrMagnitude > CaseSight * CaseSight) return;
            Vector3 speed = eject.forward * Random.Range(1.7f, 2.6f) + Vector3.up * Random.Range(0.7f, 1.3f) + _runner.View.Survivor(survivorId).Velocity;
            _cases.Throw(eject.position, speed, eject.rotation, weapon.Like() == WeaponId.Shotgun);
        }

        private void ShowTracer(Vector3 from, Vector3 to, RoundKind rounds = RoundKind.Plain)
        {
            ref Tracer tracer = ref _tracers[_nextTracer];
            _nextTracer = (_nextTracer + 1) % TracerCount;
            tracer.From = from;
            tracer.To = to;
            tracer.Left = _feel.tracerSeconds;
            PlaceTracer(ref tracer);
            tracer.Line.startColor = tracer.Line.endColor = TracerColor(rounds);
            tracer.Line.enabled = true;
        }

        /// <summary>A short streak that runs from the muzzle to the target while the tracer lives.</summary>
        private void PlaceTracer(ref Tracer tracer)
        {
            float t = 1f - tracer.Left / _feel.tracerSeconds;
            tracer.Line.SetPosition(0, Vector3.Lerp(tracer.From, tracer.To, Mathf.Clamp01(t * 1.1f - 0.1f)));
            tracer.Line.SetPosition(1, Vector3.Lerp(tracer.From, tracer.To, Mathf.Clamp01(t * 1.1f + 0.28f)));
        }

        // --------------------------------------------------------------------------------------------- impacts

        private void HitWorld(Vector3 point, Vector3 normal, WeaponId weapon)
        {
            var kind = SurfaceKind.Concrete;
            if (Physics.Raycast(point + normal * 0.05f, -normal, out RaycastHit hit, 0.12f, GameLayers.WorldMask)) _surfaces.TryGetValue(hit.collider, out kind);
            if (_coach != null && _coach.Covers(point)) kind = SurfaceKind.Metal;
            bool pellet = weapon.Like() == WeaponId.Shotgun;
            float size = (kind == SurfaceKind.Concrete ? 0.19f : kind == SurfaceKind.Metal ? 0.085f : kind == SurfaceKind.Wood ? 0.13f : 0.12f) * Random.Range(0.8f, 1.2f) * (pellet ? 0.75f : 1f);
            Vector3 right = kind == SurfaceKind.Wood ? Vector3.Cross(normal, Vector3.up) : Random.onUnitSphere;
            _bulletMarks.Add(point, normal, right, size, 8 + (int)kind * 2 + Random.Range(0, 2), 1f, 0f);

            Color dust = kind == SurfaceKind.Wood ? new Color(0.46f, 0.36f, 0.25f, 0.4f) : kind == SurfaceKind.Metal ? new Color(0.4f, 0.4f, 0.42f, 0.22f) : new Color(0.58f, 0.55f, 0.5f, 0.42f);
            for (int i = pellet ? 1 : 2; i > 0; i--)
                Emit(_smoke, point + normal * 0.03f, (normal + Random.insideUnitSphere * 0.4f) * Random.Range(0.3f, 1.3f), Random.Range(0.09f, 0.18f), Random.Range(0.35f, 0.8f), dust);
            if (kind == SurfaceKind.Metal)
            {
                Color hot = new Color(1f, 0.72f, 0.34f, 1f) * Mathf.Lerp(0.5f, 1f, _flashScale);
                for (int i = pellet ? 3 : 7; i > 0; i--)
                    Emit(_sparks, point, (normal + Random.insideUnitSphere * 0.9f) * Random.Range(1.5f, 6f), Random.Range(0.006f, 0.012f), Random.Range(0.12f, 0.35f), hot);
                return;
            }
            Color chip = kind == SurfaceKind.Wood ? new Color(0.36f, 0.25f, 0.15f, 1f) : new Color(0.4f, 0.38f, 0.35f, 1f);
            for (int i = pellet ? 2 : 5; i > 0; i--)
                Emit(_drops, point, (normal + Random.insideUnitSphere * 0.8f) * Random.Range(0.8f, 3.4f), Random.Range(0.008f, 0.022f), Random.Range(0.3f, 0.6f), chip);
        }

        // ----------------------------------------------------------------------------------------------- blood

        private void Bleed(Vector3 point, Vector3 direction, float amount, bool killed)
        {
            if (_reduceGore) amount *= 0.4f;
            // Towards the shooter a small burst, away from him most of it.
            Emit(_mist, point - direction * 0.06f, -direction * 0.5f + Random.insideUnitSphere * 0.3f, 0.17f * amount, Random.Range(0.22f, 0.32f), new Color(0.36f, 0.022f, 0.018f, 0.85f));
            Emit(_mist, point + direction * 0.22f, direction * 1.6f + Random.insideUnitSphere * 0.4f, 0.24f * amount, Random.Range(0.28f, 0.42f), new Color(0.3f, 0.018f, 0.015f, 0.8f));
            Color drop = new Color(0.3f, 0.012f, 0.01f, 1f);
            for (int i = Mathf.RoundToInt((killed ? 14 : 9) * amount); i > 0; i--)
            {
                bool back = i % 3 == 0;
                Vector3 way = (back ? -direction : direction) + Random.insideUnitSphere * 0.75f + Vector3.up * 0.25f;
                Emit(_drops, point, way * Random.Range(0.8f, back ? 2f : 4.2f), Random.Range(0.008f, 0.024f), Random.Range(0.3f, 0.7f), drop);
            }

            if (_marksThisFrame >= BloodMarksPerFrame || _reduceGore && !killed) return;
            _marksThisFrame++;
            Vector3 spray = (direction + Random.insideUnitSphere * 0.22f).normalized;
            if (!_reduceGore && Physics.Raycast(point, spray, out RaycastHit wall, BloodReach, GameLayers.WorldMask))
                Stain(wall, spray, Random.Range(0.45f, 0.8f) * Mathf.Sqrt(amount), 0f);
            Vector3 below = point + new Vector3(direction.x, 0f, direction.z) * Random.Range(0.25f, 0.9f);
            if ((killed || Random.value < 0.4f) && Physics.Raycast(below, Vector3.down, out RaycastHit floor, 2.5f, GameLayers.WorldMask))
                Stain(floor, direction, killed ? Random.Range(0.95f, 1.45f) * (_reduceGore ? 0.45f : 1f) : Random.Range(0.35f, 0.6f), killed ? 2.2f : 0f);
        }

        /// <summary>Seen from the front a splash is round, at a flat angle the drops run in the direction of the shot.</summary>
        private void Stain(in RaycastHit hit, Vector3 direction, float size, float growSeconds)
        {
            bool flat = Mathf.Abs(Vector3.Dot(hit.normal, direction)) < 0.6f;
            _bloodMarks.Add(hit.point, hit.normal, flat ? direction : Random.onUnitSphere, size, (flat ? 4 : 0) + Random.Range(0, 4), Random.Range(0.82f, 1f), growSeconds);
        }

        private static void Emit(ParticleSystem system, Vector3 point, Vector3 velocity, float size, float seconds, Color color) =>
            system.Emit(new ParticleSystem.EmitParams
            {
                position = point, velocity = velocity, startSize = size, startLifetime = seconds, startColor = color, rotation = Random.Range(0f, 360f)
            }, 1);

        // ------------------------------------------------------------------------------------------- per frame

        private void LateUpdate()
        {
            if (_runner.View == null) return;
            _marksThisFrame = 0;
            float dt = _runner.Paused ? 0f : Time.deltaTime;
            // A slow frame can be longer than the whole flash, which must still be seen in one frame.
            float flashStep = Mathf.Min(dt, 0.6f * _feel.muzzleFlashSeconds);
            for (int i = 0; i < TracerCount; i++)
            {
                if (_tracers[i].Left <= 0f) continue;
                _tracers[i].Left -= dt;
                if (_tracers[i].Left <= 0f) _tracers[i].Line.enabled = false;
                else PlaceTracer(ref _tracers[i]);
            }
            for (int i = 0; i < FlashCount; i++)
            {
                if (_flashes[i].Left <= 0f) continue;
                _flashes[i].Left -= flashStep;
                if (_flashes[i].Left <= 0f) _flashes[i].Body.enabled = false;
                else PlaceFlash(ref _flashes[i]);
            }
            for (int i = 0; i < LightCount; i++)
            {
                if (_lightLeft[i] <= 0f) continue;
                _lightLeft[i] -= flashStep;
                _lights[i].enabled = _lightLeft[i] > 0f;
            }
            if (_ownLightLeft > 0f)
            {
                _ownLightLeft -= flashStep;
                _ownLamp.enabled = _ownBeam.enabled = _ownLightLeft > 0f;
            }
            DrawSpecialEffects(dt);
            DrawGear(dt);
            _bulletMarks.Draw(dt);
            _bloodMarks.Draw(dt);
            _cases.Draw(dt);
            _dark?.Draw(_runner.View, _flashScale < 1f);
            // Rain and the lamps of the karaoke ask where the player is; without a camera nobody looks.
            if (_eyes == null && Camera.main != null) _eyes = Camera.main.transform;
            if (_eyes == null) return;
            _rain?.Draw(_eyes.position, _runner.View.Rain, _flashScale < 1f, dt);
            if (_runner.View.Karaoke.Count > 0) (_karaoke ??= new KaraokeView(transform, _runner.View.Karaoke.Count)).Draw(_runner.View, _eyes.position, _flashScale < 1f);
        }

        /// <summary>
        /// A stage is rainy from its first step on or never, and a dry one has nothing of the rain at all. Not in LateUpdate:
        /// the rain looks at the roofs from above, and by then the zombies of this frame would be in that picture.
        /// </summary>
        private void Update()
        {
            float rain = _runner.View?.Rain ?? 0f;
            if (rain > 0f == (_rain != null) || _art.Rain?.Rain == null) return;
            _rain?.Release();
            _rain = null;
            Camera eyes = Camera.main;
            if (rain <= 0f || eyes == null) return;
            _eyes = eyes.transform;
            _rain = new RainView(_art.Rain, FindAnyObjectByType<LevelDefinition>(), eyes);
            // Whoever joins later finds the street wet.
            if (rain >= 1f) _rain.Jump();
        }

        // ---------------------------------------------------------------------------------------------- pools

        private LineRenderer CreateTracer()
        {
            var line = new GameObject("Tracer").AddComponent<LineRenderer>();
            line.transform.SetParent(transform, false);
            line.sharedMaterial = _art.Glow;
            line.positionCount = 2;
            line.startWidth = 0.006f;
            line.endWidth = 0.016f;
            line.startColor = line.endColor = new Color(1f, 0.82f, 0.5f, 0.55f);
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.motionVectorGenerationMode = MotionVectorGenerationMode.Camera;
            line.enabled = false;
            return line;
        }

        private Flash CreateFlash()
        {
            var root = new GameObject("Muzzle Flash");
            root.transform.SetParent(transform, false);
            var shape = root.AddComponent<MeshFilter>();
            shape.sharedMesh = _art.Flashes[0];
            var body = root.AddComponent<MeshRenderer>();
            body.sharedMaterial = _art.Flash;
            body.shadowCastingMode = ShadowCastingMode.Off;
            body.receiveShadows = false;
            body.motionVectorGenerationMode = MotionVectorGenerationMode.Camera;
            body.enabled = false;
            return new Flash { Root = root.transform, Shape = shape, Body = body };
        }

        private Light CreateLight()
        {
            var light = new GameObject("Muzzle Light").AddComponent<Light>();
            light.transform.SetParent(transform, false);
            SetUp(light);
            light.enabled = false;
            return light;
        }

        internal static void SetUp(Light light)
        {
            light.type = LightType.Point;
            light.color = new Color(1f, 0.72f, 0.4f);
            light.range = 9f;
            light.intensity = LampStrength;
            light.shadows = LightShadows.None;
        }

        internal static void SetUpBeam(Light light)
        {
            SetUp(light);
            light.type = LightType.Spot;
            light.spotAngle = BeamAngle;
            light.innerSpotAngle = BeamCore;
            light.range = 14f;
            light.intensity = BeamStrength;
        }

        /// <param name="tiles">Pictures per side of the texture; each particle keeps one of them.</param>
        /// <param name="stretch">Above zero the particle is drawn along its way by this many seconds.</param>
        private ParticleSystem CreateParticles(string label, Material material, int max, float gravity, int tiles, float stretch, float grow)
        {
            var host = new GameObject(label);
            host.transform.SetParent(transform, false);
            var system = host.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = system.main;
            main.loop = true;
            main.maxParticles = max;
            main.gravityModifier = gravity;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            ParticleSystem.EmissionModule emission = system.emission;
            emission.enabled = false;
            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = false;
            if (tiles > 1)
            {
                ParticleSystem.TextureSheetAnimationModule sheet = system.textureSheetAnimation;
                sheet.enabled = true;
                sheet.numTilesX = sheet.numTilesY = tiles;
                sheet.frameOverTime = 0f;
                sheet.startFrame = new ParticleSystem.MinMaxCurve(0f, 1f - 1f / (tiles * tiles * 4f));
            }
            if (grow > 1f)
            {
                ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;
                size.enabled = true;
                size.size = new ParticleSystem.MinMaxCurve(grow, new AnimationCurve(new Keyframe(0f, 1f / grow, 0f, 2.2f), new Keyframe(1f, 1f)));
                ParticleSystem.LimitVelocityOverLifetimeModule drag = system.limitVelocityOverLifetime;
                drag.enabled = true;
                drag.limit = 100f;
                drag.drag = 3.5f;
            }
            ParticleSystem.ColorOverLifetimeModule color = system.colorOverLifetime;
            color.enabled = true;
            var fade = new Gradient();
            // Smoke is not lit by the lamps: it starts in the light of the flash and drifts off as a dull grey of the night.
            bool smoke = material == _art.Smoke;
            fade.SetKeys(new[]
                {
                    new GradientColorKey(smoke ? new Color(1f, 0.86f, 0.7f) : Color.white, 0f),
                    new GradientColorKey(smoke ? new Color(0.62f, 0.62f, 0.64f) : Color.white, 0.2f),
                    new GradientColorKey(smoke ? new Color(0.55f, 0.57f, 0.61f) : Color.white, 1f)
                },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(grow > 1f ? 0.7f : 1f, 0.4f), new GradientAlphaKey(0f, 1f) });
            color.color = fade;
            var body = host.GetComponent<ParticleSystemRenderer>();
            body.sharedMaterial = material;
            body.shadowCastingMode = ShadowCastingMode.Off;
            body.receiveShadows = false;
            body.motionVectorGenerationMode = MotionVectorGenerationMode.Camera;
            body.maxParticleSize = 2f;
            if (stretch > 0f)
            {
                body.renderMode = ParticleSystemRenderMode.Stretch;
                body.velocityScale = stretch;
                body.lengthScale = 1.4f;
            }
            return system;
        }
    }
}
