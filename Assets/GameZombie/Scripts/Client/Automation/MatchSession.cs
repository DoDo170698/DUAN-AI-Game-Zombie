using System;
using System.Collections;
using System.IO;
using GameZombie.Host;
using GameZombie.Net;
using GameZombie.Sim;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace GameZombie.Client
{
    /// <summary>
    /// Starts a match in a level scene and connects the player to one survivor: input, camera, gun, HUD and sound. Every
    /// match gets a freshly loaded scene, so nothing is left over from the one before.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public sealed class MatchSession : MonoBehaviour
    {
        private const float ResultsDelay = 1f;

        [SerializeField] private MatchRunner _runner;
        [SerializeField] private InputActionAsset _actions;
        [SerializeField] private FirstPersonCamera _camera;
        [SerializeField] private WeaponViewModel _viewModel;
        [SerializeField] private CombatVfx _vfx;
        [SerializeField] private CombatHud _hud;
        [SerializeField] private GameFeelConfigAsset _feelAsset;
        [SerializeField] private GameShell _shellPrefab;
        [Tooltip("At mouse sensitivity 1.")]
        [SerializeField] private float _degreesPerPixel = 0.08f;

        private AutomationOptions _options;
        private GameShell _shell;
        private PlayerControls _controls;
        private HumanBrain _brain;
        private readonly CardBoardLogic _board = new CardBoardLogic();
        private readonly QuickWheelLogic _words = new QuickWheelLogic();
        private readonly SightLatch _sights = new SightLatch();
        private readonly AimAssist _assist = new AimAssist((from, to) => Physics.Linecast(from, to, GameLayers.WorldMask));
        private Spectator _spectator;
        private SurvivorView[] _bodies;
        private Flashlight _flashlight;
        private MatchLogger _logger;
        /// <summary>Films from outside or from a later moment on. Null in every match that is played.</summary>
        private FilmCamera _film;
        /// <summary>What the player has done in this match and not yet in his profile. Null when there is nothing to add any more.</summary>
        private MatchTally _tally;
        private int _seenThrough = -1;
        private float _endedFor;
        private bool _covered, _resultsShown;

        public MatchRunner Runner => _runner;
        public PlayerControls Controls => _controls;
        public float DegreesPerPixel => _degreesPerPixel * _shell.Settings.Current.mouseSensitivity;
        /// <summary>The survivor of a machine that plays by itself. A person may be any of the six.</summary>
        public const int PlayerId = 0;
        /// <summary>The survivor of this machine: the one the player chose, and the one he moves now.</summary>
        private int _seat = PlayerId, _playerId = PlayerId;
        private NetSession _net;
        private readonly Attendance _attendance = new Attendance();
        private WaitScreen _wait;
        private MatchAudio _audio;
        /// <summary>Null when the match is played alone.</summary>
        private RoomSession _room;
        internal GameShell Shell => _shell;
        internal CombatHud Hud => _hud;
        internal FirstPersonCamera Eyes => _camera;
        /// <summary>The player has clicked for the sights and not yet for none.</summary>
        internal bool SightsUp => _sights.Up;
        /// <summary>What this match is a stage of.</summary>
        internal RunStage Stage { get; private set; }
        internal bool CanPause => _runner.View != null && _runner.View.Match.Phase != MatchPhase.Ended;
        /// <summary>A person plays here, alive, while the match runs. Only then a microphone has a purpose for the match.</summary>
        internal bool CanTalk => _brain != null && CanPause && !(_net != null && _net.Waits) && _hud.PlayerId >= 0 && _runner.View.Survivor(_hud.PlayerId).Life != LifeState.Dead;

        private void Awake()
        {
            try
            {
                _options = AutomationOptions.FromCommandLine();
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                enabled = false;
                Application.Quit(1);
                return;
            }
            if (!_options.Perf && _options.View == null) return;
            enabled = false;
            // A view of this level runs here; every other name is looked up, or reported missing, in the performance scene.
            if (_options.View == null || PerfViewPoint.Find(_options.View) == null)
            {
                SceneManager.LoadScene("PerfHorde");
                return;
            }
            var view = gameObject.AddComponent<PerfHordeSession>();
            view.Configure(_runner, _camera.GetComponent<Camera>(), _hud);
            if (_options.FilmFolder != null) view.MatchStarted += SoundOfTheView;
        }

        /// <summary>Nobody is looked through: the camera stands outside of all six.</summary>
        private bool Flies => _film != null && _film.Flies;

        /// <summary>A film of a fixed view has the sound of the match, as heard by somebody who only watches.</summary>
        private void SoundOfTheView()
        {
            _audio = gameObject.AddComponent<MatchAudio>();
            _audio.Begin(_runner, _shellPrefab.Audio, _camera.transform, _feelAsset.Values, -1);
            _audio.NoMusic = _options.NoMusic;
            _audio.LetSpeak(_shellPrefab.Lines, _shellPrefab.SpeechRules);
        }

        private void Start()
        {
            _shell = GameShell.GetOrCreate(_shellPrefab, _options);
            _bodies = FindObjectsByType<SurvivorView>();
            _flashlight = gameObject.AddComponent<Flashlight>();
            _flashlight.Begin(_runner, _camera.transform);
            if (_options.CameraFile != null) _film = FilmCamera.Create(gameObject, _runner, _camera.GetComponent<Camera>(), _options);
            if (Flies) _flashlight.LightEverybody(_film.Script.Lamps, _film.Script.LampShadows);
            _room = _shell.Rooms.Session;
            if (_room != null) _net = gameObject.AddComponent<NetSession>();
            if (_room != null && !_room.IsHost)
            {
                StartCoroutine(JoinMatch());
                return;
            }
            if (!_options.AutoPlay) StartMatch();
            else if (!AutoPlayRun.GetOrCreate(_options).Play(_runner))
            {
                enabled = false;
                return;
            }
            if (_options.RidesAlong) Embody();
            if (_room != null) _net.Open(_runner, _room, _options, _brain);
            Present();
        }

        private IEnumerator JoinMatch()
        {
            Stage = _shell.Rooms.Stage;
            _net.Join(_runner, _room, _options, _shell.Rooms.Round, _shell.Rooms.Stage);
            // The level is there, the match is not: the host may still be loading. If the room breaks, it takes the panel away.
            while (_runner.View == null || _net.Waits)
            {
                Wait(true);
                yield return null;
            }
            Wait(false);
            _seat = _playerId = _room.Seat;
            if (_options.NetBench) _runner.SetBrain(_playerId, new WanderingShooter());
            else TakeControl();
            BeginTally(_net.BodyId >= 0 ? _net.BodyId : _playerId);
            Present();
            if (_shell.Rooms.CameLate) _hud.Announce(_shell.HasJobs ? UiText.YouAre(_playerId) : UiText.YouControl(_playerId));
        }

        /// <summary>The panel while the match stands still for somebody.</summary>
        private void Wait(bool waits)
        {
            if (waits && !_shell.IsLoading && _shell.Menu.Count == 0)
                _shell.Menu.Open(_wait = new WaitScreen(_room.IsHost ? UiText.WaitingForTeam : UiText.WaitingForHost, _room.IsHost ? UiText.CloseRoom : UiText.LeaveRoom, _shell.AbandonMatch));
            if (waits || _wait == null) return;
            if (_shell.Menu.Top == _wait) _shell.Menu.CloseTop();
            _wait = null;
        }

        /// <summary>The player gives up before the end.</summary>
        internal void StopMatch()
        {
            Leave();
            if (_net != null) _net.Close();
            _runner.AbortMatch();
        }

        /// <summary>From here on it counts what the player does. A machine that plays by itself has done nothing.</summary>
        /// <param name="body">The survivor he is in.</param>
        private void BeginTally(int body)
        {
            _shell.NoteStart(Stage);
            _shell.Moments.Begin(_runner.View, Stage, _shell.SecondsBefore);
            if (!_options.Automated) _tally = new MatchTally(_runner.View, Stage, _playerId, body);
        }

        /// <summary>What the player has done goes into his profile: at the end, and also when he goes before it.</summary>
        /// <returns>Special zombies the team has brought down the right way.</returns>
        private int Settle()
        {
            if (_tally == null) return 0;
            MatchTally tally = _tally;
            _tally = null;
            _shell.NoteEnd(tally.View.Match);
            if (_options.Plain) _shell.Profile.Edit(tally.AddTo);
            return tally.Countered;
        }

        /// <summary>He goes before the results, by the menu or with the window.</summary>
        private void Leave()
        {
            if (_tally != null && _runner.View != null) _shell.LeaveStage(_runner, Settle());
        }

        private void OnApplicationQuit() => Leave();

        /// <summary>Everything that shows and sounds the match, once there is one.</summary>
        private void Present()
        {
            bool watches = _brain == null && !_options.RidesAlong || Flies;
            _spectator = new Spectator(_playerId, watches);
            if (!_options.NoHud && !Flies) _hud.Follow(_playerId);
            _hud.Sounded += _shell.Sounds.Play;
            _hud.SpecialLearned += Learn;
            _audio = gameObject.AddComponent<MatchAudio>();
            _audio.Begin(_runner, _shell.Audio, _camera.transform, _feelAsset.Values, watches ? -1 : _playerId);
            _audio.NoMusic = _options.NoMusic;
            _hud.Speech = _audio.LetSpeak(_shell.Lines, _shell.SpeechRules);
            _runner.GameplayEventRaised += OnGameplayEvent;
            _shell.Attach(this);
            if (_room != null) _room.News += Tell;
            _shell.Settings.Changed += ApplySettings;
            ApplySettings();
            Cover();
            if (_options.Walkthrough && !_options.AutoPlay) gameObject.AddComponent<WalkthroughDriver>().Begin(this, _options);
            if (_film != null) _film.Record(_options.FilmFolder == null ? null : FilmFolder());
            else if (_options.FilmFolder != null) gameObject.AddComponent<FilmRecorder>().Begin(FilmFolder());
        }

        /// <summary>Every further match of a run gets a film of its own.</summary>
        private string FilmFolder()
        {
            int match = _options.AutoPlay ? AutoPlayRun.GetOrCreate(_options).Matches : 1;
            return match > 1 ? Path.Combine(_options.FilmFolder, "match-" + match) : _options.FilmFolder;
        }

        private void StartMatch()
        {
            if (_shell.Run.Carry == null && !BeginHere()) _shell.QuickMatch = true;
            RunCarry run = _shell.Run.Carry;
            // The room has been told already.
            Stage = _room == null ? _shell.StageToCome() : run != null ? _shell.Run.Stage : _shell.Rooms.Stage;
            // Later stages have no opening card; the one that was drawn waits for the next run.
            OpeningDraw opening = run == null || run.Stage == 0 ? _shell.TakeOpening() : new OpeningDraw { Seed = run.RunSeed };
            _seat = _playerId = _room != null ? _room.Seat : run != null ? run.Player : opening.Survivor;
            var setup = new MatchSetup { Seed = opening.Seed, Carry = run, LongWarnings = Stage.Variant.LongWarnings, HumanPrimary = _shell.Primary, HumanSurvivorId = _playerId, AutoPlay = _options.NetBench || _options.RidesAlong };
            // In a room everybody picks the first card at the start of the match, unless it is the one of his job.
            if (_room != null) setup.StartCards = _shell.Rooms.StartCards;
            if (_room == null && opening.Card != CardId.None)
            {
                setup.StartCards = new StartCard[RoomState.SeatCount];
                setup.StartCards[_playerId] = new StartCard { Card = opening.Card, RerollUsed = opening.Changed };
            }
            if (_options.NetBench) setup.Debug = new DebugOptions { HoldZombieCount = true, Invulnerable = true, InfiniteReserve = true };
            setup.Debug.OnlySpecial = _options.Special;
            setup.Debug.Gear = _options.Gear;
            _runner.StartMatch(setup);
            if (_options.NetBench) return;
            if (!_options.RidesAlong) TakeControl();
            BeginTally(_playerId);
            if (_options.LogPath != null) _logger = new MatchLogger(_runner, _options.LogPath);
        }

        /// <summary>Started in the Editor without the menu: the scene of a stage begins a run that is not kept.</summary>
        private bool BeginHere()
        {
            if (!_shell.OffersRuns || _room != null || !gameObject.scene.name.StartsWith("Stage_", StringComparison.Ordinal)) return false;
            _shell.Run.Saves = false;
            _shell.Run.Begin(_shell.Opening.Seed);
            return true;
        }

        private void TakeControl()
        {
            _controls ??= new PlayerControls(_actions, _shell.Devices.Keys);
            ref readonly SurvivorState self = ref _runner.View.Survivor(_playerId);
            _brain = new HumanBrain(self.Yaw, self.Pitch);
            _runner.SetBrain(_playerId, _brain);
            _hud.Board = _board;
            _hud.Words = _words;
            Embody();
        }

        private void Embody()
        {
            if (Flies) return;
            if (_brain != null && !_attendance.Away) _camera.Follow(_brain, _playerId);
            else _camera.Spectate(_playerId);
            _viewModel.Follow(_playerId);
            _vfx.Follow(_playerId);
            SeeThrough(_playerId);
        }

        /// <summary>
        /// The match has put the player into another body: a bot after he died, or his own again in the safe room.
        /// </summary>
        private void OnGameplayEvent(GameplayEvent e)
        {
            _tally?.OnEvent(e);
            _shell.Moments.OnEvent(e);
            // A guest hears from the host which body is his.
            if (e.Type == GameplayEventType.BodyTaken && e.ActorId == _seat && (_room == null || _room.IsHost)) GoOnAs(e.TargetId);
        }

        private void GoOnAs(int body)
        {
            if (_brain == null || body < 0 || body == _playerId) return;
            _playerId = body;
            ref readonly SurvivorState self = ref _runner.View.Survivor(_playerId);
            _brain.LookAlong(self.Yaw, self.Pitch);
            _controls.LetGo();
            _board.Close();
            _words.Cancel();
            _spectator = new Spectator(_playerId, false);
            if (!_options.NoHud && !Flies) _hud.Follow(_playerId);
            _hud.TakeBodyIn = -1;
            _audio.Follow(_playerId);
            Embody();
            // Whoever leaves the keyboard in the body of a bot gives it back and is dead again.
            if (self.Life != LifeState.Dead) _hud.Announce(UiText.YouControl(_playerId));
        }

        /// <summary>In a room a bot plays for whoever does nothing. The survivor stays the player's, and the first key gets it back.</summary>
        private void Attend(in PlayerInput input)
        {
            if (_room == null) return;
            bool wasAway = _attendance.Away;
            _attendance.Update(_room.Room.Seats[_room.Seat], !_covered && input.AnyKey, !_covered && input.Any || _brain.Voice != 0, _board.IsOpen, _shell.Menu.Contains<PauseScreen>(), FrameClock.Seconds);
            _hud.ShowAttendance(_attendance.Away, _attendance.WarnSeconds);
            if (_attendance.Away == wasAway) return;
            _board.Close();
            // The bot has looked elsewhere in the meantime.
            ref readonly SurvivorState self = ref _runner.View.Survivor(_playerId);
            _brain.LookAlong(self.Yaw, self.Pitch);
            Embody();
        }

        /// <summary>Music steps back for them, and no character talks at the same time as the person who plays him.</summary>
        private void LetPeopleSpeak()
        {
            TeamVoices team = _shell.Rooms.Voices == null ? null : _shell.Rooms.Voices.Team;
            int own = _shell.Voice.View.Sending ? 1 << _playerId : 0;
            _audio.GiveWayTo(team == null ? 0 : own | team.Near | team.Radio, team != null && team.IsHeard);
        }

        private void OfferBody(in PlayerInput input)
        {
            float left = _runner.TakeBodyIn(_playerId);
            _hud.TakeBodyIn = left < 0f ? -1 : Mathf.CeilToInt(left);
            if (left == 0f && (input.Pressed & CommandButtons.Interact) != 0) _brain.WantsBody = true;
        }

        private void ApplySettings()
        {
            GameSettings settings = _shell.Settings.Current;
            GameFeelConfig feel = _feelAsset.Values;
            _controls?.Bind(_shell.Devices.Keys);
            float flash = settings.reduceFlashes ? feel.reducedFlashScale : 1f;
            _camera.ShakeScale = settings.reduceCameraShake ? feel.reducedShakeScale : 1f;
            _hud.ReduceFlashes = settings.reduceFlashes;
            _hud.LearnedSpecials = settings.specialsLearned;
            _hud.Speech?.Apply(settings);
            if (settings.soundCaptions != (_hud.Captions != null)) _hud.Captions = _audio.Captions = settings.soundCaptions ? new SoundCaptions() : null;
            _vfx.FlashScale = flash;
            _vfx.ReduceGore = settings.reduceGore;
            _vfx.MotionBlur = settings.motionBlur && !settings.reduceCameraShake;
            _flashlight.On = settings.flashlight;
            _flashlight.Calm = settings.reduceFlashes;
            foreach (ZombieRenderer zombies in FindObjectsByType<ZombieRenderer>()) zombies.FlashScale = flash;
        }

        private void Update()
        {
            IMatchView view = _runner.View;
            // Joining takes a moment; the coroutine goes on when the first picture is there.
            if (view == null || _spectator == null) return;
            Cover();
            if (_net != null)
            {
                _hud.ShowLine(_net.Quality, _net.ReconnectSeconds);
                if (_room.IsHost) Wait(_net.Waits);
                GoOnAs(_net.BodyId);
                LetPeopleSpeak();
            }
            _shell.Moments.Watch();
            bool ended = view.Match.Phase == MatchPhase.Ended;
            PlayerInput input = default;
            if (_brain != null)
            {
                float aim = view.Survivor(_playerId).AdsProgress;
                input = _controls.Read(DegreesPerPixel * Mathf.Lerp(1f, FirstPersonCamera.AimedTurn(view.Config, view.Survivor(_playerId), _feelAsset.Values), aim), HowToTurn(view, aim), _board.IsOpen, _board.MayOpen);
                Attend(input);
                bool blocked = _covered || ended || _attendance.Away || view.Survivor(_playerId).Life == LifeState.Dead;
                if (_brain.Blocked != blocked) _brain.Blocked = blocked;
                ref readonly SurvivorState self = ref view.Survivor(_playerId);
                _sights.Update(ref input, self, view.Config.Weapons[(int)self.Held.Id], _brain.RaisesThrow, blocked, _room != null, FrameClock.Seconds);
                bool speaks = !blocked && view.Survivor(_playerId).Life == LifeState.Healthy && !_board.IsOpen && !(_board.MayOpen && input.BoardPressed);
                _brain.Say(_words.Update(input, speaks, view.Config.Survivor.quickWordRest, FrameClock.Seconds));
                input.Look = _words.Look(input);
                _brain.Sample(input);
                _viewModel.Raising = _vfx.Raising = _brain.RaisesThrow;
                if (_attendance.Shows) _brain.Touch();
                _board.Update(input, _hud.Staged ?? view, _playerId, !_covered && !ended && !_attendance.Away, FrameClock.Seconds);
                _brain.Choose(_board.Request, _board.RequestOffer);
                _brain.Voice = _shell.Voice.Speak(input.Talk, blocked);
            }
            if (_brain != null && !ended && view.Survivor(_playerId).Life == LifeState.Dead) OfferBody(_covered ? default : input);
            else if (_brain != null) _brain.WantsBody = false;
            // A staged picture may show the player dead while the real one is not.
            if (!_covered || _runner.Shared) Spectate(_hud.Staged ?? view, _covered ? default : input);
            if (ended && !_resultsShown) EndMatch(view);
        }

        private StickTurn HowToTurn(IMatchView view, float aim)
        {
            GameSettings settings = _shell.Settings.Current;
            // Nobody on the ground crouches, and when he gets up again he stands.
            if (view.Survivor(_playerId).Life != LifeState.Healthy) _controls.LetGo();
            Transform eyes = _camera.transform;
            return new StickTurn
            {
                Speed = settings.padSensitivity, Invert = settings.padInvertY, Aim = aim, Covered = _covered, Fades = _room != null, Dt = FrameClock.Seconds,
                Help = _assist.Update(view, eyes.position, eyes.forward, settings.aimAssist && !_covered && _controls.StickTurns, FrameClock.Seconds)
            };
        }

        /// <summary>
        /// An open panel stops the match and hides the HUD. With other players the match goes on, and behind the menu the
        /// player still sees what happens to them. Whoever pauses the runner for other reasons keeps it.
        /// </summary>
        private void Cover()
        {
            bool behind = _runner.Shared && _shell.Menu.Contains<PauseScreen>() && !_shell.Menu.Contains<SettingsScreen>();
            _hud.BehindMenu = behind;
            _hud.Visible = behind || !_shell.Covers;
            if (_covered == _shell.Covers) return;
            _covered = _shell.Covers;
            _runner.Paused = _covered;
        }

        /// <returns>True when the cards or the wheel of words were on the screen.</returns>
        internal bool CloseBoard()
        {
            bool open = _board.IsOpen || _words.IsOpen;
            _board.Close();
            _words.Cancel();
            return open;
        }

        /// <summary>The team has countered this kind once, so its hint never comes again.</summary>
        private void Learn(SpecialKind kind)
        {
            int bit = 1 << (int)kind;
            if ((_shell.Settings.Current.specialsLearned & bit) != 0) return;
            _shell.Settings.Edit(s => s.specialsLearned |= bit);
            _shell.Settings.Save();
        }

        /// <summary>What happens to the others in the room.</summary>
        private void Tell(RoomNews news) => _hud.Tell(UiText.News(news), news.Kind == RoomNewsKind.Joined || news.Kind == RoomNewsKind.CameBack || news.Kind == RoomNewsKind.Returned);

        private void Spectate(IMatchView view, in PlayerInput input)
        {
            if (Flies) return;
            int step = (input.Pressed & CommandButtons.Fire) != 0 ? 1 : (input.Pressed & CommandButtons.Aim) != 0 ? -1 : 0;
            _spectator.Update(view, FrameClock.Seconds, step);
            _hud.Watch(_spectator.WatchedId, _spectator.Active, _spectator.DeadFor);
            // Dead in the last stage, and back again in the safe room.
            if (!_spectator.Active && _options.RidesAlong && _seenThrough != _playerId) Embody();
            if (!_spectator.Active || _seenThrough == _spectator.WatchedId && _camera.Spectating) return;
            _camera.Spectate(_spectator.WatchedId);
            SeeThrough(_spectator.WatchedId);
        }

        /// <summary>No body around the camera, but its shadow stays.</summary>
        private void SeeThrough(int survivorId)
        {
            _seenThrough = survivorId;
            _flashlight.CarrierId = survivorId;
            foreach (SurvivorView body in _bodies) body.ShowShadowOnly(body.SurvivorId == survivorId);
        }

        private void EndMatch(IMatchView view)
        {
            // These two run the build on their own and take their pictures without a panel in front. A film shows the results.
            if (_options.AutoPlay || Flies || _options.Walkthrough && (_options.FilmFolder == null || view.Match.Result == MatchResult.StageCleared)) return;
            _endedFor += FrameClock.Seconds;
            // Somebody is on the way to another scene already.
            if (_endedFor < ResultsDelay || _shell.IsLoading) return;
            _resultsShown = true;
            int countered = Settle();
            // The host calls everybody into the next stage.
            if (view.Match.Result == MatchResult.StageCleared && _room != null && !_room.IsHost || _shell.GoOn(_runner, countered)) return;
            _shell.ShowResults(view, _playerId, Stage);
        }

        private void OnApplicationFocus(bool focused)
        {
            if (focused || _shell == null || _options.Automated) return;
            _board.Close();
            _shell.OpenPause();
        }

        private void OnDestroy()
        {
            if (_shell != null)
            {
                // The room has moved on, or is gone.
                Settle();
                _shell.Moments.End();
                _runner.GameplayEventRaised -= OnGameplayEvent;
                _shell.Detach(this);
                if (_room != null) _room.News -= Tell;
                _shell.Settings.Changed -= ApplySettings;
                _hud.Sounded -= _shell.Sounds.Play;
                _hud.SpecialLearned -= Learn;
            }
            _logger?.Dispose();
            _controls?.Dispose();
        }
    }
}
