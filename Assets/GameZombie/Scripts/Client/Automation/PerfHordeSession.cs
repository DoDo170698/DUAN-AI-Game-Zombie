using System;
using System.Collections;
using System.IO;
using GameZombie.Host;
using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>
    /// Runs one PerfViewPoint: six shooting survivors against a horde held at 150. With -gz-duration it measures
    /// everything after the warm-up, writes the report and quits with 0, or 1 when something was logged as an error.
    /// -gz-view without -gz-perf starts an ordinary match and only places the camera, for screenshots.
    /// </summary>
    // Before the runner, so everything read in Update still belongs to the frame that has just ended.
    [DefaultExecutionOrder(-100)]
    public sealed class PerfHordeSession : MonoBehaviour
    {
        /// <summary>The way to a moment that a picture waits for is shown faster, and given up after this many real seconds.</summary>
        private const float HurryUp = 6f, MomentTimeout = 120f, SettleSeconds = 2.5f;
        // Long frames count only up to this, so loading does not use up the warm-up.
        private const float MaxFrameSeconds = 0.1f;
        private const float CloseDistance = 10f;

        private static readonly Vector3 WidePosition = new Vector3(-23.5f, 7f, -16.5f);

        [SerializeField] private MatchRunner _runner;
        [SerializeField] private Camera _camera;
        private CombatHud _hud;

        private readonly Plane[] _planes = new Plane[6];
        private AutomationOptions _options;
        private PerfViewPoint _view;
        private PerformanceRecorder _recorder;
        private ZombieRenderer _bodies;
        private float _elapsed;
        private double _close, _inView, _corpses;
        private int _errors, _droppedAtStart, _killedAtStart, _shots, _frames, _teamInViewMin;
        private MatchPhase _phase;
        private bool _finished, _recording, _filming, _still, _phaseChanged;
        /// <summary>A FilmCamera moves the camera, and nobody is looked through.</summary>
        private bool _flies;
        private float _waited, _momentFor;
        private int _withBoss;
        private MatchPhase _seenPhase;

        /// <summary>The match of the view is there, no picture of it yet.</summary>
        internal event Action MatchStarted;

        /// <summary>For scenes whose builder does not place a session.</summary>
        public void Configure(MatchRunner runner, Camera view, CombatHud hud)
        {
            _hud = hud;
            _runner = runner;
            _camera = view;
        }

        private void OnEnable() => Application.logMessageReceived += OnLog;

        private void OnDisable()
        {
            Application.logMessageReceived -= OnLog;
            _recorder?.Dispose();
            _recorder = null;
        }

        private void OnLog(string message, string stackTrace, LogType type)
        {
            if (type != LogType.Log && type != LogType.Warning) _errors++;
        }

        private void Start()
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            AutomationOptions options = AutomationOptions.FromCommandLine();
            // No shell stands behind a view, and the shell is what listens to -gz-language elsewhere.
            if (options.Language.HasValue) UiText.English = options.Language == GameLanguage.En;
            string viewName = options.View ?? PerfViewPoint.Default;
            _view = PerfViewPoint.Find(viewName);
            if (_view == null)
            {
                Debug.LogError("There is no view named " + viewName + ".");
                return;
            }
            _options = options;
            _still = options.View != null && !options.Perf;
            bool waits = _still && _view.WaitFor != PerfMoment.None;
            if (!_still || waits) _view.ApplyTo(FindAnyObjectByType<LevelDefinition>());
            _runner.StartMatch(new MatchSetup
            {
                Seed = _options.Seed, HumanPrimary = WeaponId.Rifle, Carry = CarryOf(_options),
                Debug = waits ? new DebugOptions { Invulnerable = true } : _still ? default : new DebugOptions { Invulnerable = true, InfiniteReserve = true, HoldZombieCount = true }
            });
            MatchStarted?.Invoke();
            if (_options.CameraFile != null)
            {
                FilmCamera film = FilmCamera.Create(gameObject, _runner, _camera, _options, filmedByView: _options.FilmFolder != null);
                _flies = film != null && film.Flies;
                if (_flies)
                {
                    var lamps = gameObject.AddComponent<Flashlight>();
                    lamps.Begin(_runner, _camera.transform);
                    lamps.LightEverybody(film.Script.Lamps, film.Script.LampShadows);
                }
            }
            if (!_still)
                for (int id = 0; id < _runner.View.SurvivorCount; id++)
                    _runner.SetBrain(id, new PerfBrain(human: id == 0, callRescue: id == 0 && _view.CallRescue));
            if (waits)
            {
                _runner.SetBrain(0, new PerfBrain(human: true, callRescue: true));
                _runner.SpeedMultiplier = HurryUp;
            }
            _bodies = FindAnyObjectByType<ZombieRenderer>();
            _bodies.KeepCorpses = _view.KeepCorpses;
            if (_view.FirstPerson && !_still && !_flies)
                foreach (SurvivorView body in FindObjectsByType<SurvivorView>())
                    if (body.SurvivorId == 0) body.ShowShadowOnly();
            if (_view.FirstPerson && !_still && !_flies && FindAnyObjectByType<CombatVfx>() is CombatVfx effects) effects.BarehandedEyes = 0;
            // The player has it on by default, so it belongs to the measured load.
            if (_view.FirstPerson && !_still && !_flies) gameObject.AddComponent<Flashlight>().Begin(_runner, _camera.transform);
            if (_options.ShotsFolder != null) Directory.CreateDirectory(_options.ShotsFolder);
        }

        private RunCarry CarryOf(AutomationOptions options)
        {
            if (options.Stage == 0) return null;
            var run = new RunDirector(_runner.Place.Config, null);
            run.BeginAt(options.Seed, options.Stage, options.Weapon ?? WeaponId.Rifle, options.Variant, options.Road);
            return run.Carry;
        }

        /// <summary>Lets the match run up to the moment the picture is of. The bots do everything but the first call.</summary>
        /// <returns>True once the moment has come and settled.</returns>
        private bool ReachMoment()
        {
            if (_view.WaitFor == PerfMoment.None || _momentFor >= SettleSeconds) return true;
            IMatchView view = _runner.View;
            if (view.Match.Phase != _seenPhase)
            {
                _seenPhase = view.Match.Phase;
                if (_seenPhase == MatchPhase.Holdout) _runner.SetBrain(0, null);
                if (_seenPhase == MatchPhase.SafeRoom)
                {
                    _runner.SetBrain(0, new RoadLooker());
                    if (_hud != null) _hud.Follow(0);
                    foreach (SurvivorView body in FindObjectsByType<SurvivorView>()) if (body.SurvivorId == 0) body.ShowShadowOnly();
                }
            }
            bool here = _view.WaitFor == PerfMoment.SafeRoom ? _seenPhase == MatchPhase.SafeRoom : view.Boss.State.Act != BossAct.None;
            if (here)
            {
                _runner.SpeedMultiplier = 1f;
                // A film starts with the moment itself, a picture waits for it to settle.
                if (_options.FilmFolder != null) _momentFor = SettleSeconds;
                _momentFor += Mathf.Min(FrameClock.Seconds, MaxFrameSeconds);
                return false;
            }
            _waited += Mathf.Min(FrameClock.Seconds, MaxFrameSeconds);
            if (_waited <= MomentTimeout && _seenPhase != MatchPhase.Ended) return false;
            _finished = true;
            Debug.LogError("The moment of the view " + _view.ViewName + " never came: " + _seenPhase + ".");
            Application.Quit(1);
            return false;
        }

        private void Update()
        {
            if (_finished) return;
            // An error in Start would otherwise leave an automated run open forever.
            if (_options == null || _runner.View == null)
            {
                _finished = true;
                Application.Quit(1);
                return;
            }
            if (_still && !ReachMoment()) return;
            if (_options.FilmFolder != null && !_filming)
            {
                _filming = true;
                gameObject.AddComponent<FilmRecorder>().Begin(_options.FilmFolder);
            }
            FrameTimingManager.CaptureFrameTimings();
            _elapsed += Mathf.Min(FrameClock.Seconds, MaxFrameSeconds);
            if (_options.ShotsFolder != null) TakeShots();
            if (_options.Duration <= 0f) return;
            if (_still)
            {
                if (_elapsed < _options.Duration) return;
                _finished = true;
                Application.Quit(_errors == 0 ? 0 : 1);
                return;
            }

            IMatchView view = _runner.View;
            if (_recorder == null)
            {
                if (_elapsed < _view.WarmUpSeconds) return;
                _droppedAtStart = _runner.DroppedTicks;
                _killedAtStart = view.Match.ZombiesKilled;
                _phase = view.Match.Phase;
                _teamInViewMin = view.SurvivorCount;
                _recorder = new PerformanceRecorder();
                // Calibrating takes 40 ms; measuring starts with the next frame.
                StartCoroutine(BeginNextFrame());
                return;
            }
            if (!_recording) return;
            _recorder.AddFrame(Time.unscaledDeltaTime * 1000f, _runner.LastFrameSimMs, view.Match.Tick, view.Zombies);
            CountLoad(view);
            if (_elapsed >= _options.Duration) Finish();
        }

        private IEnumerator BeginNextFrame()
        {
            // Two frames: the long one ends, then one normal frame hides its aftermath.
            yield return null;
            yield return null;
            _recorder.Begin(_runner.View.Match.Tick);
            _recording = true;
        }

        /// <summary>What the camera really had in front of it, to prove the run was the intended one.</summary>
        private void CountLoad(IMatchView view)
        {
            _frames++;
            _phaseChanged |= view.Match.Phase != _phase;
            GeometryUtility.CalculateFrustumPlanes(_camera, _planes);
            Vector3 eye = _camera.transform.position;
            for (int slot = 0; slot < view.Zombies.Capacity; slot++)
            {
                ref readonly ZombieState zombie = ref view.Zombies.Get(slot);
                if (zombie.Mode == ZombieMode.Inactive) continue;
                if ((zombie.Position - eye).sqrMagnitude <= CloseDistance * CloseDistance) _close++;
                if (InView(zombie.Position)) _inView++;
            }
            int team = 0;
            for (int id = 0; id < view.SurvivorCount; id++)
                if (InView(view.Survivor(id).Position)) team++;
            _teamInViewMin = Mathf.Min(_teamInViewMin, team);
            ref readonly BossState boss = ref view.Boss.State;
            if (boss.Act != BossAct.None && InView(view.Zombies.Get(boss.Slot).Position)) _withBoss++;
            _corpses += _bodies.CorpseCount;
        }

        private bool InView(Vector3 feet)
        {
            foreach (Plane plane in _planes)
                if (plane.GetDistanceToPoint(feet + Vector3.up) < 0f) return false;
            return true;
        }

        private void LateUpdate()
        {
            if (_runner.View == null || _view == null) return;
            if (_options.PerfWide)
            {
                _camera.transform.SetPositionAndRotation(WidePosition, Quaternion.LookRotation(-WidePosition));
                return;
            }
            _camera.fieldOfView = _runner.View.Config.Survivor.baseFieldOfView;
            if (!_view.FirstPerson)
            {
                _camera.transform.SetPositionAndRotation(_view.transform.position, _view.transform.rotation);
                return;
            }
            ref readonly SurvivorState self = ref _runner.View.Survivor(0);
            Vector3 feet = Vector3.Lerp(self.PrevPosition, self.Position, _runner.InterpolationAlpha);
            Vector3 eye = feet + Vector3.up * SurvivorGeometry.EyeHeight(self, _runner.View.Config.Survivor);
            _camera.transform.SetPositionAndRotation(eye, Quaternion.Euler(self.Pitch + self.RecoilPitch, self.Yaw + self.RecoilYaw, 0f));
        }

        private void TakeShots()
        {
            // Only during the warm-up, so a screenshot never lands in the measurement.
            if (_shots >= 3 || _elapsed < (_still ? 0.5f : _view.WarmUpSeconds - 7f) + _shots * 2.5f) return;
            _shots++;
            ScreenCapture.CaptureScreenshot(Path.Combine(_options.ShotsFolder, _view.ViewName + "-" + GraphicsTierApplier.CurrentName + "-" + _shots + ".png"));
        }

        private void Finish()
        {
            _finished = true;
            PerformanceReport report = _recorder.Finish();
            report.view = _view.ViewName;
            report.droppedTicks = _runner.DroppedTicks - _droppedAtStart;
            report.zombiesKilled = _runner.View.Match.ZombiesKilled - _killedAtStart;
            report.zombiesWithin10mAvg = (float)(_close / _frames);
            report.zombiesInViewAvg = (float)(_inView / _frames);
            report.corpsesAvg = (float)(_corpses / _frames);
            report.bossInViewShare = (float)_withBoss / _frames;
            report.survivorsInViewMin = _teamInViewMin;
            report.matchPhase = _phaseChanged ? "changed" : _phase.ToString();
            report.wideCamera = _options.PerfWide;
            report.qualityTier = GraphicsTierApplier.CurrentName;
            report.renderScale = GraphicsTierApplier.RenderScale;
            report.errors = _errors;
            report.seed = _options.Seed;
            report.width = Screen.width;
            report.height = Screen.height;
            report.graphicsDevice = SystemInfo.graphicsDeviceName;
            report.graphicsApi = SystemInfo.graphicsDeviceType.ToString();
            report.processor = SystemInfo.processorType;
            report.invalidReason = InvalidReason(report);
            report.valid = report.invalidReason.Length == 0;
            string json = JsonUtility.ToJson(report, true);
            Debug.Log(json);
            if (_options.ReportPath != null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_options.ReportPath)) ?? throw new InvalidOperationException());
                File.WriteAllText(_options.ReportPath, json);
            }
            Application.Quit(_errors == 0 ? 0 : 1);
        }

        /// <summary>The rules of 03-architecture.md section 5. Empty means the run counts, whether it passed or not.</summary>
        private string InvalidReason(PerformanceReport report)
        {
            if (_options.PerfWide) return "wideCamera";
            if (report.minAliveZombies < (_view.Zombies > 0 ? _view.Zombies : _runner.View.Zombies.Capacity)) return "zombieCount";
            if (report.zombiesWithin10mAvg < _view.MinZombiesWithin10m) return "zombiesWithin10m";
            if (report.corpsesAvg < _view.MinCorpses) return "corpses";
            if (_view.TeamInView && (report.survivorsInViewMin < _runner.View.SurvivorCount || report.zombiesInViewAvg < 1f)) return "teamInView";
            if (_view.WaitFor == PerfMoment.Boss && report.bossInViewShare < 0.5f) return "bossInView";
            if (_view.CallRescue && report.matchPhase != nameof(MatchPhase.Holdout)) return "matchPhase";
            // A logged error fails the view, however busy the machine was.
            if (report.errors > 0 || Passes(report.avgFps, report.low1PercentFps)) return "";
            if (Passes(report.avgFpsNoExternal, report.low1PercentFpsNoExternal)) return "external";
            return PerformanceRecorder.IsQuiet(report) ? "" : "machineBusy";
        }

        private static bool Passes(float average, float low) => average >= 60f && low >= 45f;
    }
}
