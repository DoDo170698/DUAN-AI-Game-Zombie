using System;
using System.Collections;
using System.IO;
using GameZombie.Host;
using GameZombie.Net;
using GameZombie.Sim;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using Cursor = UnityEngine.Cursor;

namespace GameZombie.Client
{
    /// <summary>
    /// What outlives a scene: settings, menus, loading screen and interface sounds. One instance, created by the first
    /// session or menu that needs it.
    /// </summary>
    [DefaultExecutionOrder(-60)]
    public sealed class GameShell : MonoBehaviour
    {
        public const string MenuScene = "MainMenu", MatchScene = "Level_M1";

        [SerializeField] private UIDocument _document;
        [SerializeField] private InputActionAsset _actions;
        [SerializeField] private MatchConfigAsset _matchConfig;
        [SerializeField] private AudioLibrary _audio;
        [SerializeField] private TextAsset _credits;
        [Tooltip("What the characters say and when. Without them nobody speaks.")]
        [SerializeField] private VoiceBank _voiceBank;
        [SerializeField] private BarkConfigAsset _barks;
        [Tooltip("By Speaker: the survivors, the loudspeakers, the radio and Bầu Sô. Optional.")]
        [SerializeField] private Texture2D[] _portraits;
        [Tooltip("Pictures of the level behind the menu and the loading screen. Optional.")]
        [SerializeField] private Texture2D _menuBackdrop, _loadingBackdrop;
        [Tooltip("By RoutePiece: the place a stage of a run leads to, behind the loading screen. Optional.")]
        [SerializeField] private Texture2D[] _placePictures;

        private AutomationOptions _options;
        private InputAction _pause;
        private LoadingScreen _loadingScreen;
        private OnAirSign _onAir;
        private VisualElement _root;
        private MatchSession _session;
        private string _loadingTitle, _loadingNote;
        private RunStage _loadingStage;
        private AsyncOperation _arriving;
        private bool _loading, _lookedAway;
        private BrightnessVolume _brightness;
        private OpeningDraw _opening, _dailyOpening;
        private ulong _lastSeed, _seedBefore;
        private RunDirector _ownRun;
        /// <summary>The run that is on, and what the player had when it began.</summary>
        private RunStage _since;
        private uint _cardsThen;
        private bool _hardThen;
        private int _jobsThen;
        private int _stagesSeen;

        internal MenuStack Menu { get; private set; }
        internal SettingsStore Settings { get; private set; }
        internal PlayerDevices Devices { get; private set; }
        internal PadRumble Rumble { get; private set; }
        /// <summary>What the player reads. The command line decides until he chooses something himself.</summary>
        internal GameLanguage Language => _languageAsked ?? Settings.Current.language;
        private GameLanguage? _languageAsked;
        internal RoomFlow Rooms { get; private set; }
        internal UiAudio Sounds { get; private set; }
        internal AudioLibrary Audio => _audio;
        internal PlayerVoice Voice { get; private set; }
        internal VoiceBank Lines => _voiceBank;
        internal BarkConfig SpeechRules => _barks == null ? null : _barks.Values;
        /// <summary>What is being said in the match. Null without one.</summary>
        internal BarkVoices Speech => _session == null ? null : _session.Hud.Speech;
        internal TextAsset Credits => _credits;
        internal Texture2D MenuBackdrop => _menuBackdrop;
        internal BrightnessVolume Brightness => _brightness;
        internal MatchConfig Config { get; private set; }
        /// <summary>For what is drawn beside the screen with the same looks.</summary>
        internal PanelSettings Panel => _document.panelSettings;
        /// <summary>What the player has won, unlocked and scored. Only in memory when the game was started with any option.</summary>
        internal ProfileStore Profile { get; private set; }
        /// <summary>The run of the day and its points. Pictures set one that is waiting or lost.</summary>
        internal DailyRuns Daily { get; set; }
        /// <summary>What was worth telling in the run so far. Every machine finds it for itself.</summary>
        internal MomentLog Moments { get; } = new MomentLog();
        /// <summary>The clock of the machine. Pictures and tests set another one.</summary>
        internal Func<DateTime> UtcNow { get; set; } = () => DateTime.UtcNow;
        /// <summary>Seed and card of the match that comes next.</summary>
        internal OpeningDraw Opening
        {
            get
            {
                if (!PlaysDaily) return _opening ??= new OpeningDraw { Seed = NextSeed() };
                // The one there is may be of another day.
                if (_dailyOpening == null || _dailyOpening.Seed != Daily.Seed) _dailyOpening = new OpeningDraw { Seed = Daily.Seed, Survivor = HasJobs ? JobCards.SurvivorOf(DailyRun.JobOf(Daily.Seed)) : 0 };
                return _dailyOpening;
            }
        }
        /// <summary>Everybody starts with a card of his job.</summary>
        internal bool HasJobs => JobCards.AreOn(Config);
        /// <summary>The survivor the player chose last.</summary>
        internal int OwnJob => HasJobs ? Profile.Current.lastJob : 0;
        /// <summary>The survivor whose second card the run that is on has opened, or -1.</summary>
        internal int UnlockedJob { get { for (int id = 0; HasJobs && id < JobCards.Count; id++) if (Profile.Current.HasSecondCard(id) && (_jobsThen & 1 << id) == 0) return id; return -1; } }
        /// <summary>The same while the player chooses for the next run. Before the first one of the evening nothing is news.</summary>
        internal int NewJob => _since.Exists ? UnlockedJob : -1;
        /// <summary>The run of a player who is alone or the host of a room. A guest has none.</summary>
        internal RunDirector Run => PlaysDaily ? Daily.Run : _ownRun;
        /// <summary>There are runs to choose. Automated modes play single matches.</summary>
        internal bool OffersRuns => Config.Run.enabled && (!_options.Automated || StagesRuns);
        /// <summary>For the pictures of an automated run, which has none to play.</summary>
        internal bool StagesRuns { get; set; }
        /// <summary>The player wants a match on its own instead of a run.</summary>
        internal bool QuickMatch { get; set; }
        /// <summary>The next match is a stage of a run.</summary>
        internal bool PlaysRuns => OffersRuns && !QuickMatch;
        /// <summary>The next match, or the one that is on, belongs to the run of the day.</summary>
        internal bool PlaysDaily { get; private set; }
        /// <summary>What kind of night comes next. A match on its own and the run of the day are the same for everybody.</summary>
        internal RunVariant NextVariant => (PlaysRuns && !PlaysDaily ? new RunVariant((byte)Profile.Current.NextDifficulty, OwnCards) : RunVariant.Usual).With(LongWarnings);
        /// <summary>What whoever leads the match has asked for. It counts from the next match on, which may be the next stage of a run.</summary>
        internal bool LongWarnings => _options.LongWarnings || Settings.Current.longWarnings;
        /// <summary>The numbers of the next match.</summary>
        internal MatchConfig NextRules => NextVariant.Apply(Config);
        /// <summary>The cards of the player, one bit each.</summary>
        internal uint OwnCards => CardUnlocks.PoolOf(Config.Cards, Profile.Current.progress);
        /// <summary>Those he has not looked at yet.</summary>
        internal uint NewCards => OwnCards & ~Profile.Current.cardsSeen;
        /// <summary>What the player has got since the run began: cards, one bit each, and the hard nights.</summary>
        internal (uint Cards, bool Hard) Unlocked => (OwnCards & ~_cardsThen, !_hardThen && Profile.Current.MayPlay(RunVariant.Hard));
        internal bool IsLoading => _loading;
        internal bool Automated => _options.Automated;
        /// <summary>A level is on the screen, not the menu.</summary>
        internal bool InMatch => SceneManager.GetActiveScene().name != MenuScene;
        /// <summary>The match on the screen. Null without one.</summary>
        internal MatchSession Session => _session;
        /// <summary>The match must stand still while any panel is open, unless others play in it too.</summary>
        internal bool Covers => _loading || Menu.Count > 0;

        public static GameShell GetOrCreate(GameShell prefab, AutomationOptions options)
        {
            var shell = FindAnyObjectByType<GameShell>();
            if (shell != null) return shell;
            shell = Instantiate(prefab);
            shell.name = "Game Shell";
            DontDestroyOnLoad(shell.gameObject);
            shell.Begin(options);
            return shell;
        }

        private void Begin(AutomationOptions options)
        {
            _options = options;
            // Before anything else: everything on the screen reads its texts when it is made.
            Settings = new SettingsStore(options.Automated ? null : SettingsStore.DefaultPath);
            _languageAsked = options.Language;
            UiText.English = Language == GameLanguage.En;
            _loadingTitle = UiText.Loading;
            Config = _matchConfig.CreateMatchConfig();
            _root = _document.rootVisualElement;
            UiKit.Prepare(_root);
            Portrait.Pictures = _portraits;
            VisualElement layer = UiKit.Block(_root, "gz-screen");
            Menu = new MenuStack(layer) { PauseScreen = CreatePause };
            _loadingScreen = CreateLoading();
            _root.Add(_loadingScreen);
            UiKit.Show(_loadingScreen, false);
            _root.Add(_onAir = new OnAirSign());
            Sounds = new UiAudio(gameObject, _audio);
            _root.RegisterCallback<UiSoundEvent>(e => Sounds.Play(e.Sound));
            _pause = _actions.FindAction("Player/Pause", true).Clone();
            _pause.AddBinding("<Gamepad>/start");
            _pause.Enable();
            _brightness = gameObject.AddComponent<BrightnessVolume>();
            Devices = new PlayerDevices(Settings, options.Automated);
            Devices.Unplugged += OnUnplugged;
            Rumble = new PadRumble();
            _ownRun = new RunDirector(Config, options.Automated || options.Stage > 0 ? null : new RunSaveStore(FileBesideSettings("run.json"), ConfigHash.Of(Config, null), Config));
            Profile = new ProfileStore(options.Plain ? FileBesideSettings("profile.json") : null, CardUnlocks.PoolOf(Config.Cards, default));
            Daily = new DailyRuns(Profile, new RunDirector(Config, options.Plain ? new RunSaveStore(FileBesideSettings("run-daily.json"), ConfigHash.Of(Config, null), Config) : null), () => UtcNow());
            Voice = new PlayerVoice(Settings, CreateMicrophone(options), options.Voice, options.VoiceWav != null);
            if (options.Stage > 0) Run.BeginAt(Opening.Seed, options.Stage, Primary, options.Variant, options.Road);
            Settings.Changed += ApplySettings;
            ApplySettings();
            Rooms = new RoomFlow(this, options);
        }

        private static IMicrophone CreateMicrophone(AutomationOptions options)
        {
            if (options.VoiceWav == null) return options.Automated ? null : new SystemMicrophone();
            // Everybody says something else.
            int seed = 1;
            foreach (char letter in options.Name ?? "") seed = seed * 31 + letter;
            return new TestMicrophone(TestMicrophone.Load(options.VoiceWav, seed), () => VoiceClock.Now);
        }

        /// <summary>The shell has one of its own. Tests look at another.</summary>
        internal LoadingScreen CreateLoading() => new LoadingScreen(_loadingBackdrop, _placePictures);

        private static string FileBesideSettings(string name) => Path.Combine(SettingsStore.Folder, name);

        private void OnDestroy()
        {
            if (Settings == null) return;
            // A level that nobody lets in would keep every later one waiting.
            if (_arriving != null) _arriving.allowSceneActivation = true;
            Rooms.Leave();
            Settings.Changed -= ApplySettings;
            Settings.Save();
            Voice.Close();
            _pause.Dispose();
            Devices.Dispose();
            Rumble.Dispose();
            AudioListener.pause = false;
            AudioListener.volume = 1f;
        }

        /// <summary>The player has chosen a language. Everything on the screen changes at once.</summary>
        internal void Speak(GameLanguage language)
        {
            _languageAsked = null;
            Settings.Edit(s => s.language = language);
        }

        private void ApplyLanguage()
        {
            bool english = Language == GameLanguage.En;
            if (UiText.English == english) return;
            UiText.English = english;
            _loadingTitle = UiText.Loading;
            // While it is in front nobody can change anything.
            if (!_loading)
            {
                LoadingScreen old = _loadingScreen;
                _loadingScreen = CreateLoading();
                _root.Insert(_root.IndexOf(old), _loadingScreen);
                old.RemoveFromHierarchy();
                UiKit.Show(_loadingScreen, false);
            }
            // The HUD of a match sees it by itself.
            Menu.Reword();
        }

        private void ApplySettings()
        {
            ApplyLanguage();
            // Everybody in the lobby reads what the host has chosen.
            Rooms?.TellNext();
            float volume = Settings.Current.masterVolume / 100f;
            AudioListener.volume = volume * volume;
            _brightness.Set(Settings.Current.brightness);
            // The command line wins and an automated run keeps the default, so measurements stay comparable.
            if (_options.Automated || _options.Quality.HasValue) return;
            GraphicsTier tier = Settings.Current.qualityTier;
            if (GraphicsTierApplier.CurrentName != tier.ToString().ToLowerInvariant()) GraphicsTierApplier.Apply(tier);
        }

        // Match -----------------------------------------------------------------------------------

        internal void Attach(MatchSession session)
        {
            _session = session;
            session.Hud.Voice = Voice;
            session.Hud.Mates = Rooms.Voices == null ? null : Rooms.Voices.Team;
            session.Runner.GameplayEventRaised += OnGameplayEvent;
            Sounds.StopMusic();
        }

        internal void Detach(MatchSession session)
        {
            session.Runner.GameplayEventRaised -= OnGameplayEvent;
            if (_session == session) _session = null;
        }

        private void OnGameplayEvent(GameplayEvent e)
        {
            if (_session == null) return;
            int player = _session.Hud.PlayerId;
            if (e.Type == GameplayEventType.ShotFired && e.ActorId == player)
            {
                Voice.OwnShot();
                Rumble.Levels.Shot((WeaponId)e.Param);
            }
            else if (e.Type == GameplayEventType.SurvivorDamaged && e.TargetId == player) Rumble.Levels.Hurt(e.Amount);
            else if (e.Type == GameplayEventType.BossWave && player >= 0) Rumble.Levels.Stomp(Vector3.Distance(e.Position, _session.Runner.View.Survivor(player).Position));
            else if (e.Type == GameplayEventType.Exploded && player >= 0) Rumble.Levels.Blast(Vector3.Distance(e.Position, _session.Runner.View.Survivor(player).Position));
        }

        private GzScreen CreatePause() => CreatePause(null);

        private GzScreen CreatePause(string note) =>
            _session == null || _loading || !_session.CanPause ? null : new PauseScreen(this, note);

        /// <param name="note">Why it opens by itself, or null.</param>
        internal void OpenPause(string note = null)
        {
            if (Menu.Count > 0) return;
            GzScreen pause = CreatePause(note);
            if (pause != null) Menu.Open(pause);
        }

        /// <summary>The match waits for whoever plays alone. In a room it cannot, and his survivor stands still.</summary>
        private void OnUnplugged()
        {
            // A match that is still on its way waits as well, as it does when the window has lost the focus meanwhile.
            if (_loading) _lookedAway = true;
            if (_session == null || _loading) return;
            _session.Controls?.LetGo();
            if (_session.Runner.Shared) _session.Hud.Tell(UiText.PadUnplugged, false);
            else
            {
                _session.CloseBoard();
                OpenPause(UiText.PadUnplugged);
            }
        }

        internal void ShowResults(IMatchView view, int playerId, RunStage stage)
        {
            Menu.Clear();
            Menu.Open(new ResultsScreen(this, view, playerId, stage));
        }

        internal void AbandonMatch()
        {
            if (_session != null) _session.StopMatch();
            Rooms.Leave();
            ToMenu();
        }

        // Runs ------------------------------------------------------------------------------------

        /// <summary>What the player wants next: a run of his own, or one of the other two.</summary>
        internal void Choose(bool quick = false, bool daily = false) => (QuickMatch, PlaysDaily) = (quick, daily);

        /// <summary>A match begins. What the player has by now is no news at the end of its run.</summary>
        internal void NoteStart(RunStage stage)
        {
            bool goesOn = stage.Stage > 0 && _since.Exists && _since.Seed == stage.Seed;
            if (Run.Carry != null) SecondsBefore = Run.Carry.Elapsed;
            else if (stage.Stage == 0) (SecondsBefore, _stagesSeen) = (0d, 0);
            else if (!goesOn || _stagesSeen != stage.Stage) SecondsBefore = -1d;
            if (goesOn) return;
            _since = stage;
            (_cardsThen, _hardThen) = (OwnCards, Profile.Current.MayPlay(RunVariant.Hard));
            _jobsThen = 0;
            for (int id = 0; id < JobCards.Count; id++) if (Profile.Current.HasSecondCard(id)) _jobsThen |= 1 << id;
        }

        /// <summary>
        /// How long the stages behind the team have taken; below zero when this machine has not seen them all. A guest adds up what
        /// he has played: the host does not say it.
        /// </summary>
        internal double SecondsBefore { get; private set; }

        internal void NoteEnd(MatchState match)
        {
            if (Run.Carry != null || match.Result != MatchResult.StageCleared || SecondsBefore < 0d) return;
            SecondsBefore += match.Elapsed;
            _stagesSeen++;
        }

        /// <summary>The match of a stage is over.</summary>
        /// <param name="countered">Special zombies the team has brought down the right way in it.</param>
        /// <returns>False when the run is over too, and the results are next.</returns>
        internal bool GoOn(MatchRunner runner, int countered)
        {
            if (Run.Carry == null || !CloseStage(runner, countered)) return false;
            if (Rooms.Session != null) Rooms.GoOn();
            else LoadStage(Run.Stage);
            return true;
        }

        /// <returns>True when another stage follows.</returns>
        private bool CloseStage(MatchRunner runner, int countered)
        {
            // The points need what the team had brought into the stage.
            if (PlaysDaily) Daily.StageEnded(runner.View, countered);
            return Run.StageEnded(runner.View.Match.Result, runner.Carry);
        }

        /// <summary>
        /// The player goes before the results. A stage that is over already counts like any other; in the middle of one the run
        /// of the day ends here, and one of his own can go on from its beginning.
        /// </summary>
        internal void LeaveStage(MatchRunner runner, int countered)
        {
            if (Run.Carry == null) return;
            if (runner.View.Match.Phase == MatchPhase.Ended) CloseStage(runner, countered);
            else if (PlaysDaily) Daily.Leave(runner.View, countered);
        }

        /// <summary>What the match that begins now is a stage of. Only for whoever plays alone or leads a room.</summary>
        internal RunStage StageToCome()
        {
            if (Run.Carry == null) return RunStage.Alone(LongWarnings);
            Run.Carry.LongWarnings = LongWarnings;
            return Run.Stage;
        }

        /// <summary>The run of a room is not kept, and the one the host has kept for himself stays.</summary>
        internal void BeginRoomRun()
        {
            Run.Saves = false;
            Run.Begin(Opening.Seed, NextVariant, Rooms.Session.Seat);
        }

        internal void ContinueRun()
        {
            Choose();
            Run.Saves = true;
            if (!Run.Continue())
            {
                ShowMainMenu();
                return;
            }
            // "Play again" means the same kind of night, also when a room has had another one since.
            int difficulty = Run.Carry.Difficulty;
            if (Profile.Current.lastDifficulty != difficulty) Profile.Edit(profile => profile.lastDifficulty = difficulty);
            LoadStage(Run.Stage);
        }

        /// <returns>False when the kept run cannot go on. Its points are final then.</returns>
        internal bool ContinueDaily()
        {
            Choose(daily: true);
            if (!Daily.Continue()) return false;
            LoadStage(Run.Stage);
            return true;
        }

        /// <param name="note">What the loading screen says besides the way, or null.</param>
        internal void LoadStage(RunStage stage, string note = null)
        {
            (_loadingStage, _loadingNote) = (stage, note);
            Load(SceneOf(stage.Plan(Config.Run)));
        }

        /// <summary>Until all pieces are built, the first level stands in for every stage.</summary>
        internal static string SceneOf(in StagePlan plan)
        {
            string scene = RunDirector.SceneFor(plan);
            return Application.CanStreamedLevelBeLoaded(scene) ? scene : MatchScene;
        }

        /// <summary>What -gz-weapon puts in the hands. Without it the rules say with what a match begins.</summary>
        internal WeaponId Primary => _options.Weapon ?? WeaponId.Pistol;

        /// <summary>For the prefab: where a machine that plays alone begins.</summary>
        internal string FirstScene(AutomationOptions options)
        {
            if (options.Stage == 0 && !options.WholeRun) return MatchScene;
            var run = new RunDirector(_matchConfig.CreateMatchConfig(), null);
            run.BeginAt(options.Seed, Mathf.Max(1, options.Stage), WeaponId.Pistol, options.Variant, options.Road);
            return SceneOf(run.Plan);
        }

        // Scenes ----------------------------------------------------------------------------------

        internal void ShowMainMenu(bool loadFailed = false)
        {
            if (loadFailed) Rooms.Leave();
            Run.Leave();
            PlaysDaily = false;
            Daily.Check();
            if (loadFailed || !Rooms.ShowMenu())
            {
                Menu.Clear();
                Menu.Open(new MainMenuScreen(this, loadFailed));
            }
            Sounds.PlayMenuMusic();
        }

        /// <summary>From the menu. A run asks for the kind of night first.</summary>
        internal void PlayAs(bool quick)
        {
            Choose(quick);
            if (PlaysRuns) Play(() => Menu.Open(new DifficultyScreen(this)));
            else Play();
        }

        /// <summary>The same kind of match as the last time.</summary>
        internal void Play()
        {
            if (!PlaysDaily) Play(Open);
            // After midnight there is another run of the day, and it counts.
            else if (Daily.Day != Daily.Today) Menu.Open(new DailyScreen(this));
            else PlayDaily();
        }

        private void Play(Action open)
        {
            if (Rooms.Session != null)
            {
                Rooms.StartMatch();
                return;
            }
            if (PlaysRuns && Run.Kept(out _) != null) Menu.Open(new ConfirmDialog(UiText.NewRunAsk, UiText.NewRunNote, UiText.Stay, UiText.NewRun, Menu, open));
            else open();
        }

        /// <summary>The player has chosen how hard the night will be.</summary>
        internal void PlayNight(int difficulty)
        {
            Profile.Edit(profile => profile.lastDifficulty = difficulty);
            Open();
        }

        /// <summary>The run of today: for points the first time, then for practice.</summary>
        internal void PlayDaily()
        {
            Choose(daily: true);
            Daily.Choose();
            Open();
        }

        private void Open()
        {
            if (HasJobs) Menu.Open(new JobScreen(this));
            else if (Config.Roguelite.enabled) Menu.Open(new OpeningScreen(this));
            else LoadNext();
        }

        /// <summary>As this survivor, with the first or the second card of his job.</summary>
        internal void PlayAs(int survivor, bool second)
        {
            Opening.Survivor = survivor;
            PlayWith(JobCards.Card(Config, survivor, second));
        }

        internal void PlayWith(CardId card)
        {
            Opening.Card = card;
            LoadNext();
        }

        private void LoadNext()
        {
            if (!PlaysRuns)
            {
                Run.Leave();
                LoadMatch(UiText.Loading, null);
                return;
            }
            if (PlaysDaily) Daily.Begin(Opening.Survivor);
            else
            {
                Run.Saves = true;
                Run.Begin(Opening.Seed, NextVariant, Opening.Survivor);
            }
            LoadStage(Run.Stage);
        }

        /// <summary>The match begins now; the one after it gets other cards and other special zombies.</summary>
        internal OpeningDraw TakeOpening()
        {
            OpeningDraw opening = Opening;
            if (PlaysDaily) _dailyOpening = null;
            else
            {
                _opening = null;
                (_seedBefore, _lastSeed) = (_lastSeed, opening.Seed);
            }
            return opening;
        }

        private ulong NextSeed() => _options.HasSeed || _options.Stage > 0 && _options.Automated ? _options.Seed
            : RunVariety.NextSeed((ulong)DateTime.UtcNow.Ticks, _lastSeed, _seedBefore, OwnJob, NextRules);

        internal void LoadMatch(string title, string note)
        {
            (_loadingTitle, _loadingNote, _loadingStage) = (title, note, default);
            Load(MatchScene);
        }

        internal void ToMenu()
        {
            (_loadingTitle, _loadingNote, _loadingStage) = (UiText.Loading, null, default);
            Load(MenuScene);
        }

        private void Load(string scene)
        {
            if (_loading) return;
            if (!Application.CanStreamedLevelBeLoaded(scene))
            {
                Debug.LogError("Scene " + scene + " is not in the build.");
                ShowMainMenu(loadFailed: true);
                return;
            }
            StartCoroutine(LoadScene(scene));
        }

        private IEnumerator LoadScene(string scene)
        {
            _loading = true;
            _lookedAway = false;
            Menu.Clear();
            Sounds.StopMusic();
            float map = _loadingStage.Exists ? LoadingScreen.MapSeconds : 0f;
            if (_loadingStage.Exists) _loadingScreen.SayStage(_loadingStage, Config.Run, _loadingNote);
            else _loadingScreen.Say(_loadingTitle, _loadingNote);
            _loadingScreen.SetProgress(0f);
            UiKit.Show(_loadingScreen, true);
            // Let the loading screen reach the display before the frame that loads.
            yield return null;
            yield return null;
            _arriving = SceneManager.LoadSceneAsync(scene);
            // The next match begins with its scene, so the scene has to wait until the map has been seen.
            _arriving.allowSceneActivation = map <= 0f;
            while (!_arriving.isDone)
            {
                _loadingScreen.SetProgress(_arriving.progress);
                yield return null;
                // A frame that took long has shown nothing new for most of its time.
                map -= Mathf.Min(Time.unscaledDeltaTime, 0.1f);
                if (map <= 0f && !_arriving.allowSceneActivation) _arriving.allowSceneActivation = true;
            }
            _arriving = null;
            _loadingScreen.SetProgress(1f);
            // The new scene has drawn its first frame after this.
            yield return null;
            yield return null;
            UiKit.Show(_loadingScreen, false);
            _loading = false;
            Menu.KeepFocus();
            // The pause that was due while there was nothing to pause.
            if (_lookedAway && !_options.Automated) OpenPause();
        }

        private void OnApplicationFocus(bool focused)
        {
            if (_loading) _lookedAway = !focused;
            // Nobody stops the motors of a game that stands still in the background.
            if (!focused) Rumble?.Stop();
        }

        internal void Quit()
        {
            Settings.Save();
            Application.Quit();
        }

        private void Update()
        {
            Devices.Update(Time.unscaledDeltaTime);
            Rooms.Update(Time.unscaledDeltaTime);
            // The board of the cards is the uppermost thing there is, so one press only closes that.
            if (!_loading && _pause.WasPressedThisFrame() && !(_session != null && Menu.Count == 0 && _session.CloseBoard())) Menu.OnPausePressed();
            else if (!_loading && Menu.Count > 0 && Devices.BackPressed) Menu.OnPausePressed();
            if (!_loading)
            {
                Menu.Top?.OnFrame();
                Menu.KeepFocus();
            }
            AudioListener.pause = _session != null && !_session.Runner.Shared && Menu.Contains<PauseScreen>();
            Sounds.Update(FrameClock.Seconds, Rooms.Voices != null && Rooms.Voices.Team.IsHeard);
            if (!_options.Automated) LockCursor(_session != null && !Covers, Devices.UsesPad);
            bool shakes = Settings.Current.rumble && Devices.UsesPad && _session != null && !Covers && Application.isFocused;
            Rumble.Update(shakes ? Devices.Gamepad : null, Time.unscaledDeltaTime);
            Voice.Update(Time.unscaledDeltaTime, _session != null && _session.CanTalk, Menu.Count > 0 && Menu.Contains<SettingsScreen>(), Application.isFocused, Devices.Talks(Menu.Count > 0));
            // The HUD and the list of the players in the pause have a sign of their own.
            _onAir.Show(Voice.View.Sending && Covers && !Menu.Contains<PauseScreen>());
        }

        /// <param name="hidden">Nobody needs the pointer who has a gamepad in his hands.</param>
        private static void LockCursor(bool locked, bool hidden)
        {
            CursorLockMode wanted = locked ? CursorLockMode.Locked : CursorLockMode.None;
            if (Cursor.lockState != wanted) Cursor.lockState = wanted;
            hidden |= locked;
            if (Cursor.visible == hidden) Cursor.visible = !hidden;
        }
    }
}
