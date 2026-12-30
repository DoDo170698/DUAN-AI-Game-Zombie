using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using GameZombie.Client;
using GameZombie.Host;
using GameZombie.Sim;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GameZombie.Qa
{
    /// <summary>
    /// Entry point, named in RuntimeInitializeOnLoads.json of the QA copy of the build. tools/qa/qa.py compiles this folder
    /// and injects it; the assemblies of the game are not touched. Does nothing without -qa.
    /// </summary>
    public static class QaBoot
    {
        public static void Start()
        {
            var args = new QaArgs(Environment.GetCommandLineArgs());
            if (args.Text("-qa") == null) return;
            var home = new GameObject("QA Agent");
            UnityEngine.Object.DontDestroyOnLoad(home);
            // A tour that already exists keeps the real one from starting, while the game still treats the run as automated:
            // no settings file, no locked cursor and no pause when the window loses focus.
            if (args.Has("-gz-uitour")) home.AddComponent<UiTour>();
            // Switches and numbers that this build does not have yet, before the first menu is made. The assets are loaded with every scene.
            if (args.Text("-qa-set") is string changes)
            {
                void Set()
                {
                    foreach (MatchConfigAsset asset in Resources.FindObjectsOfTypeAll<MatchConfigAsset>()) Changes.Apply(asset.CreateMatchConfig(), changes);
                }
                Set();
                UnityEngine.SceneManagement.SceneManager.sceneLoaded += (scene, mode) => Set();
            }
            home.AddComponent<QaAgent>().Begin(args);
        }
    }

    public sealed class QaArgs
    {
        private readonly string[] _args;
        public QaArgs(string[] args) => _args = args;
        public bool Has(string name) => Array.IndexOf(_args, name) >= 0;
        public string Text(string name, string fallback = null)
        {
            int index = Array.IndexOf(_args, name);
            return index >= 0 && index + 1 < _args.Length ? _args[index + 1] : fallback;
        }
        public float Number(string name, float fallback) =>
            Text(name) is string text ? float.Parse(text, CultureInfo.InvariantCulture) : fallback;
        public int Whole(string name, int fallback) => Mathf.RoundToInt(Number(name, fallback));
    }

    /// <summary>A brain driven by a delegate. Without one it stands still.</summary>
    internal sealed class ScriptBrain : ISurvivorBrain
    {
        public delegate SurvivorCommand Script(in BrainContext ctx);
        private readonly Script _script;
        public ScriptBrain(Script script = null, bool human = false) { _script = script; IsHuman = human; }
        public bool IsHuman { get; }
        public void OnAttached(int survivorId) { }
        public void OnDetached() { }
        public SurvivorCommand Think(in BrainContext ctx)
        {
            if (_script != null) return _script(ctx);
            SurvivorState self = ctx.View.Survivor(ctx.SelfId);
            return new SurvivorCommand { Yaw = self.Yaw, Pitch = self.Pitch };
        }
    }

    /// <summary>
    /// Runs scenarios one after the other in one start of the game, collects checks and errors, writes a report and quits.
    /// A scenario that breaks is one failed check; the next one begins with a newly loaded level. Exit code 0 = every check
    /// passed and no error was logged.
    /// </summary>
    public sealed partial class QaAgent : MonoBehaviour
    {
        private const float LoadTimeout = 300f;

        private readonly Map _report = new Map();
        private readonly List<object> _checks = new List<object>(), _errors = new List<object>();
        /// <summary>What the running scenario adds to the report.</summary>
        private Map _here;
        private string _scenario;
        private QaArgs _args;
        private string _out, _shots;
        private MatchSession _session;
        private GameShell _shell;
        private int _errorCount, _failed, _passed;
        private float _started, _limit;
        private bool _finished;

        private MatchSession Session => _session != null ? _session : _session = FindAnyObjectByType<MatchSession>();
        private GameShell Shell => _shell != null ? _shell : _shell = FindAnyObjectByType<GameShell>();
#if QA_NEXT
        private MatchRunner _slid;

        private MatchRunner Runner
        {
            get
            {
                MatchRunner runner = Session.Runner;
                if (runner != null && runner != _slid) (_slid = runner).TickCompleted += () => SlideByHand(runner);
                return runner;
            }
        }

        private static float _gatesWere;
        private static int _slides;

        /// <summary>Since 5.1 the leaf of a gate is moved once a frame and only while the match is not paused, and in 5.1 itself the leaf is solid.
        /// Fast forward steps a paused match, so without this the first gate of a stage never opens for a body. Many steps in one frame also
        /// need the physics to be told where the leaf is now.</summary>
        private static void SlideByHand(MatchRunner runner)
        {
            if (!runner.Paused || !(runner.Simulation?.Context.GateWorld is GateWorld gates)) return;
            float now = 0f;
            foreach (GateState gate in runner.Simulation.Context.Gates) now = now * 3f + gate.Progress;
            if (now != _gatesWere) _slides = 40;
            _gatesWere = now;
            if (_slides <= 0) return;
            _slides--;
            gates.Slide(SimTime.TickSeconds);
            Physics.SyncTransforms();
        }
#else
        private MatchRunner Runner => Session.Runner;
#endif
        private IMatchView View => Session.Runner.View;
        private MatchSimulation Sim => Session.Runner.Simulation;
#if !QA_RUN
        private int _me;
#endif
        private SurvivorState Me => View.Survivor(_me);
        private static float Now => Time.realtimeSinceStartup;

        public void Begin(QaArgs args)
        {
            _args = args;
            _out = args.Text("-qa-out");
            _shots = Application.isBatchMode ? null : args.Text("-qa-shots");
            _started = Now;
            if (_shots != null) Directory.CreateDirectory(_shots);
            Application.logMessageReceivedThreaded += OnLog;
            Application.quitting += Write;
            _report["screen"] = Screen.width + "x" + Screen.height;
            _report["quality"] = GraphicsTierApplier.CurrentName;
            _report["secondsToStart"] = Now;
            _report["inFront"] = Application.isFocused;
            StartCoroutine(Suite(args.Text("-qa").Split(',')));
        }

        private IEnumerator Suite(string[] names)
        {
            var sections = new Map();
            _report["scenarios"] = sections;
            bool all = true;
            foreach (string name in names)
            {
                _scenario = name;
                sections[name] = _here = new Map();
                float from = Now;
                int errors = _errorCount, passed = _passed, failed = _failed;
                _limit = from + _args.Number("-qa-limit", 900f);
                bool completed = false;
#if QA_LANG || QA_KEYS
                int words = _wrongWords.Count;
#endif
                yield return Contain(() => Scenario(name), ok => completed = ok);
                LetGo();
#if QA_LANG || QA_KEYS
                WordsOfTheScenario(words);
#endif
                all &= completed;
                _here["completed"] = completed;
                _here["seconds"] = Now - from;
                _here["errors"] = _errorCount - errors;
                _here["passed"] = _passed - passed;
                _here["failed"] = _failed - failed;
                Write();
            }
            _report["completed"] = all;
            Finish();
        }

        private IEnumerator Scenario(string name)
        {
            switch (name)
            {
                case "player": return LikeAPlayer();
                case "stored": return StoredSettings();
                case "replay": return Replay();
                case "leak": return Leak();
                case "list": return Checklist();
                case "controls": return Controls();
                case "ends": return Endings();
                case "revive": return ReviveTrials();
                case "idle": return IdleAtSwitches();
                case "toggles": return Toggles();
                case "areas": return Areas();
                case "cast": return Cast();
                case "glare": return Glare();
                case "crowd": return CrowdedSwitches();
                case "spots": return Spots();
                case "dim": return Dimming();
                case "safe": return SafePlaces();
#if QA_TESTS
                case "tests": return PlayModeTests();
#endif
#if QA_ROGUE
                case "cards": return CardRulesInTheGame();
                case "opening": return OpeningCards();
                case "board": return CardBoardKeys();
                case "cabinet": return CabinetWithTheKey();
                case "layouts": return Layouts();
                case "plain": return PlainMatch();
                case "speciallooks": return SpecialLooks();
                case "specialsounds": return SpecialSounds();
                case "hordecalls": return HordeDrawCalls();
#endif
#if QA_RUN
                case "trip": return TripFromTheMenu();
                case "tripagain": return TripAfterARestart();
                case "config": return ShippedConfig();
                case "trips": return Trips();
                case "stages": return StagesOfARun();
                case "boss": return BossInTheGame();
                case "bosssound": return BossSounds();
                case "views": return Views();
                case "best": return BestPictures();
                case "reach": return HandsAtTheMuzzle();
                case "bestroom": return BestRoom();
#if QA_BEHIND
                case "behind": return CallWithDebts();
#endif
                case "barks": return Barking();
                case "hosting": return Hosting();
                case "visiting": return Visiting();
#endif
#if QA_NEXT
                case "nights": return NightsFromTheMenu();
                case "nightsagain": return NightsAfterARestart();
                case "daily": return DailyFromTheMenu();
                case "dailyagain": return DailyAfterTheCrash();
                case "dailygoeson": return DailyGoesOn();
                case "profile": return OddProfiles();
                case "rain": return RainOnTheWay();
                case "rainlook": return RainAtAGlance();
                case "panels": return PanelsInTextures();
                case "picture": return PictureTakenApart();
                case "lamp": return LampAfterATurn();
                case "rainspeed": return RainSpeed();
                case "waiting": return WaitingInTheAlley();
                case "guns": return FoundGuns();
                case "arsenal": return Arsenal();
                case "alone": return AloneInTheSafeRoom();
                case "keeping": return Keeping();
                case "leaving": return Leaving();
                case "robbed": return Robbed();
                case "mean": return Mean();
                case "turnedaway": return TurnedAway();
                case "refusing": return Refusing();
#endif
#if QA_ONLINE
                case "handing": return Handing();
                case "inheriting": return Inheriting();
                case "calling": return Calling();
                case "typing": return Typing();
#endif
#if QA_LANG
                case "tongue": return Tongue();
                case "tonguestart": return TongueAtTheStart();
#endif
#if QA_KEYS
                case "rebind": return Rebind();
                case "rebindagain": return RebindAfterARestart();
                case "pad": return PadTrials();
                case "padmenus": return MenusWithThePad();
                case "rows": return EveryRow();
#endif
#if QA_VOICE
                case "speaking": return Speaking();
                case "hearing": return Hearing();
#endif
#if QA_CABLE && QA_CARDS24
                case "looks54": return CableAndPorterLooks();
                case "sounds54": return CableAndPorterSounds();
                case "cards54": return NewCardsOnTheHud();
                case "team54": return TeamCardsAtTheStand();
#endif
#if QA_POSES && QA_CABLE && QA_CARDS24
                case "poses": return PosesOfTheHorde();
#endif
#if QA_JOBS
                case "jobs": return Jobs();
                case "jobsrun": return JobsInARun();
                case "jobsfiles": return JobsInTheFile();
#endif
#if QA_WORDS && QA_CAPTIONS && QA_MOMENTS && QA_KEYS && QA_LANG && QA_JOBS
                case "words": return QuickWordsInTheGame();
                case "captions": return SoundCaptionsInTheGame();
                case "warnings": return LongerWarningsInTheGame();
                case "moments": return MomentsInTheGame();
#endif
#if QA_PAIRS && QA_BUS && QA_FLINCH && QA_POSES
                case "jam": return JammedRoads();
                case "streets": return StreetsFullOfZombies();
                case "dress": return DressedStreets();
                case "bus": return RescueCoachComes();
                case "flinch": return FlinchesOnFilm();
#endif
                case "screens": return Screens();
                case "hud": return HudPoses();
                case "credits": return CreditsList();
                case "options": return Options();
                case "fuzz": return Fuzz();
                case "sound": return Sound();
                case "sights": return Sights();
#if QA_SIGHTCLICK
                case "click": return SightClick();
#endif
                case "aimed": return Aimed();
                case "film": return Film();
                case "rules": return Rules();
                case "bots": return Bots();
                case "monitor": return MonitorOnly();
                case "beside": return Beside();
                default: throw new ArgumentException("Unknown scenario " + name);
            }
        }

        /// <summary>Steps nested coroutines itself, because an exception inside a normal one would leave the game running forever.</summary>
        private IEnumerator Contain(Func<IEnumerator> begin, Action<bool> result)
        {
            var stack = new Stack<IEnumerator>();
            bool started = false;
            while (!started || stack.Count > 0)
            {
                object current;
                try
                {
                    if (!started)
                    {
                        stack.Push(begin());
                        started = true;
                    }
                    if (Now > _limit) throw new TimeoutException("The scenario takes too long. " + Describe());
                    if (!stack.Peek().MoveNext())
                    {
                        stack.Pop();
                        continue;
                    }
                    current = stack.Peek().Current;
                }
                catch (Exception error)
                {
                    Check("agent", "the scenario runs to its end", false, error.ToString());
                    result(false);
                    yield break;
                }
                if (current is IEnumerator inner)
                {
                    stack.Push(inner);
                    continue;
                }
                yield return current;
            }
            result(true);
        }

        private void OnLog(string message, string stackTrace, LogType type)
        {
            if (type == LogType.Log || type == LogType.Warning) return;
            lock (_errors)
            {
                _errorCount++;
                if (_errors.Count < 30) _errors.Add(type + ": " + message + "\n" + stackTrace);
            }
        }

        private void Check(string criterion, string what, bool ok, object evidence = null)
        {
            if (ok) _passed++;
            else _failed++;
            _checks.Add(new Map { ["scenario"] = _scenario, ["ac"] = criterion, ["what"] = what, ["ok"] = ok, ["evidence"] = evidence });
            Debug.Log("QA " + (ok ? "pass" : "FAIL") + " [" + criterion + "] " + what + (evidence != null ? " | " + Json.Write(evidence).Trim() : ""));
            Write();
        }

        private void Write()
        {
            if (_out == null) return;
            lock (_errors)
            {
                _report["seconds"] = Now - _started;
                _report["passed"] = _passed;
                _report["failed"] = _failed;
                _report["errors"] = _errorCount;
                _report["errorMessages"] = _errors.ToArray();
                _report["checks"] = _checks;
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_out)));
                File.WriteAllText(_out, Json.Write(_report), new UTF8Encoding(false));
            }
        }

        private void Finish()
        {
            if (_finished) return;
            _finished = true;
            Write();
            Application.Quit(_failed == 0 && _errorCount == 0 ? 0 : 1);
        }

        // Waiting ---------------------------------------------------------------------------------

        private static IEnumerator Seconds(float seconds)
        {
            for (float until = Now + seconds; Now < until;) yield return null;
        }

        private static IEnumerator Frames(int count)
        {
            for (int i = 0; i < count; i++) yield return null;
        }

        /// <summary>Steps of the match, and at least as many frames. At hundreds of frames a second a few frames are less than one step.</summary>
        private IEnumerator Steps(int count)
        {
            uint until = View.Match.Tick + (uint)count;
            for (int frames = 0; frames < count || View.Match.Tick < until && !Runner.Paused; frames++) yield return null;
        }

        private IEnumerator Until(Func<bool> done, float timeout, string what)
        {
            for (float until = Now + timeout; !done();)
            {
                if (Now > until) throw new TimeoutException("Waited " + timeout + " s for: " + what + ". " + Describe());
                yield return null;
            }
        }

        private string Describe()
        {
            if (Session == null || View == null) return "No match. Menu: " + Shell?.Menu?.Top;
            SurvivorState s = Me;
            bool focus = InteractionQuery.FindFocus(View, 0, out InteractKind kind, out int target);
            return "Tick " + View.Match.Tick + (Runner.Paused ? " paused" : "") + ", phase " + View.Match.Phase + ", at " + s.Position + " yaw " + s.Yaw + " pitch " + s.Pitch + ", " + s.Life + " " + s.Health +
                   ", action " + s.Action + " " + s.ActionProgress +
                   // A guest has no simulation: it runs on the machine of the host.
                   (Sim == null ? "" : ", command " + Sim.Context.Runtime[0].Command.Buttons + " " + Sim.Context.Runtime[0].Command.InteractKind + ", consumed " + Sim.Context.Runtime[0].InteractPress.Consumed) +
                   ", focus " + (focus ? kind + " " + target : "none") + ", menu " + Shell.Menu.Top + ", fps " + (1f / Time.smoothDeltaTime).ToString("0") + ", dropped steps " + Runner.DroppedTicks;
        }

        /// <summary>Frames that the last Try needed. One or two long frames are a slow machine, many short ones a slow screen.</summary>
        private static int _frames;

        /// <summary>Like Until, but giving up is a result.</summary>
        private static IEnumerator Try(Func<bool> done, float timeout, Action<bool, float> result)
        {
            float from = Now;
            _frames = 0;
            while (!done())
            {
                if (Now - from > timeout && _frames > 5)
                {
                    result(false, Now - from);
                    yield break;
                }
                yield return null;
                _frames++;
            }
            result(true, Now - from);
        }

        /// <summary>AC-25: 0.2 seconds from the change to the screen.</summary>
        private void Quick(string what, float seconds) =>
            Check("AC-25", what + " is on the HUD within 0.2 s", seconds >= 0f && seconds <= 0.2f, new Map { ["milliseconds"] = seconds * 1000f, ["frames"] = _frames });

        /// <summary>For pictures of the level. The game itself decides in every frame whether the HUD is shown, so it only becomes invisible.</summary>
        private void HideHud() => Session.Hud.Root.style.opacity = 0f;

        private IEnumerator Shot(string name, float wait = 0.15f)
        {
            if (_shots == null) yield break;
            if (wait > 0f) yield return Seconds(wait);
            string path = Path.Combine(_shots, name + ".png");
            if (File.Exists(path)) File.Delete(path);
            ScreenCapture.CaptureScreenshot(path);
            WriteTexts(path);
            // The picture is taken at the end of this frame.
            yield return null;
            yield return null;
        }

        // The match -------------------------------------------------------------------------------

        private readonly List<GameplayEvent> _events = new List<GameplayEvent>();
        private MatchRunner _listening;
        private bool _noZombies;
        /// <summary>Zombies of a scenario, which stay while all others are swept away.</summary>
        private readonly HashSet<(ushort Slot, ushort Generation)> _mine = new HashSet<(ushort, ushort)>();

        /// <summary>Loads the level again, the way "Chơi" does, and returns before the first step of the match.</summary>
        private IEnumerator Reload()
        {
            yield return Until(() => Shell != null && !Shell.IsLoading, LoadTimeout, "the game");
            MatchSession old = Session;
            LoadLevel();
            yield return NewSession(old);
        }

        /// <summary>What "Chơi" leads to in the end, without the choice of a first card.</summary>
        private void LoadLevel()
        {
#if QA_JOBS
            // -qa-job 0 to 5: as this survivor, the way the screen of the jobs does it.
            if (_args.Has("-qa-job") && Shell.HasJobs)
            {
                Shell.PlayAs(_args.Whole("-qa-job", 0), _args.Has("-qa-second"));
                return;
            }
#endif
#if QA_ROGUE
            Shell.PlayWith(CardId.None);
#else
            Shell.Play();
#endif
        }

        /// <summary>Enter on "Chơi" or "Chơi lại" the way a player does it, which means one of three cards as well where a match has cards.</summary>
        private IEnumerator PressPlay()
        {
            yield return Press(Key.Enter);
            yield return TakeFirstCard();
        }

        /// <summary>The screen between the menu and a match: one of three cards, or since build 5.5 a job and one of its two.</summary>
        private bool AtTheStartingCards =>
#if QA_JOBS
            Shell.Menu.Top is JobScreen ||
#endif
#if QA_ROGUE
            Shell.Menu.Top is OpeningScreen;
#else
            false;
#endif

        private IEnumerator TakeFirstCard()
        {
#if QA_ROGUE
            if (!AtTheStartingCards) yield break;
            // The screen ignores what comes in its first quarter of a second.
            yield return Seconds(0.3f);
            yield return Tap(Key.Digit1);
#else
            yield break;
#endif
        }

        private IEnumerator NewSession(MatchSession old)
        {
            yield return Until(() => Session != null && Session != old && View != null, LoadTimeout, "the level");
            // Since build 5.5 the player may be any of the six: the one of his job.
            _me = typeof(MatchSession).GetField("_playerId", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(Session) is int seat ? seat : 0;
        }

        /// <summary>The obstacles of a match need a frame or two to cut the NavMesh. Nobody may step it by hand before.</summary>
        private IEnumerator Ready()
        {
#if QA_ROGUE
            MatchRunner runner = Runner;
            // Whoever follows the match of somebody else has nothing to prepare.
            if (runner.Simulation == null) yield break;
            yield return Until(() => runner.Prepared, 10f, "the obstacles to cut the NavMesh");
#else
            yield break;
#endif
        }

        /// <summary>Whether the match has put this item out. Without the roguelite rules it puts out all of them.</summary>
        private bool PutOut(int item)
        {
#if QA_ROGUE
            return Sim.Context.Layout.PickupActive[item];
#else
            return true;
#endif
        }

        /// <summary>Zombies that a match has from its first step on.</summary>
        private int AtTheStart()
        {
            int count = View.Config.Director.initialWanderers;
#if QA_ROGUE
            count += Sim.Context.Layout.LiveMannequins.Length;
#endif
#if QA_RUN
            count += Sim.Context.Layout.LiveGuards.Length;
#endif
            return count;
        }

        /// <summary>-qa-seed: the match in which a scenario looks at the level. The seed decides which obstacles stand there.</summary>
        private ulong AskedSeed => ulong.Parse(_args.Text("-qa-seed", "1"), CultureInfo.InvariantCulture);

        /// <summary>A new level with a seed that is the same in every run, with keyboard and mouse in our hands.</summary>
        private IEnumerator Fresh(ulong seed, bool quietBots = false, bool noZombies = false)
        {
            yield return Reload();
            yield return Adopt(seed, quietBots, noZombies);
        }

        /// <summary>Call before the first step, while the loading screen still covers the match.</summary>
        private IEnumerator Adopt(ulong seed, bool quietBots, bool noZombies)
        {
            var brain = (ISurvivorBrain)typeof(MatchSession).GetField("_brain", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(Session);
            Runner.StartMatch(new MatchSetup { Seed = seed, HumanPrimary = _gun, HumanSurvivorId = _me });
            Runner.SetBrain(_me, brain);
            PlugIn();
            Session.Controls.RestrictTo(Mine);
            Listen();
            _noZombies = noZombies;
            if (quietBots) QuietBots();
            yield return Until(() => !Shell.IsLoading, LoadTimeout, "the loading screen to go");
            yield return Ready();
            yield return Frames(3);
        }

        /// <summary>Lets match time pass without waiting for it, a second of match per frame.</summary>
        private IEnumerator Advance(float seconds, Func<bool> stop = null, int stepsPerFrame = 60)
        {
            yield return Ready();
            bool paused = Runner.Paused;
            Runner.Paused = true;
            uint until = View.Match.Tick + SimTime.ToTicks(seconds);
            while (View.Match.Tick < until && View.Match.Phase != MatchPhase.Ended && (stop == null || !stop()))
            {
                Runner.StepTicks((int)Math.Min(stepsPerFrame, until - View.Match.Tick));
                yield return null;
            }
            Runner.Paused = paused;
        }

        private void Listen()
        {
            if (_listening == Runner) return;
            _listening = Runner;
            _events.Clear();
            Runner.GameplayEventRaised += e => _events.Add(e);
            Runner.TickCompleted += SweepZombies;
        }

        private void QuietBots()
        {
            for (int id = 0; id < View.SurvivorCount; id++) if (id != _me) Runner.SetBrain(id, new ScriptBrain());
        }

        private void WakeBots()
        {
            for (int id = 0; id < View.SurvivorCount; id++) if (id != _me) Runner.SetBrain(id, null);
        }

        private void SweepZombies()
        {
            if (!_noZombies || Sim == null) return;
            IZombieHordeCombat horde = Sim.Context.Horde;
            for (int slot = 0; slot < horde.Capacity; slot++)
            {
                ZombieState zombie = horde.Get(slot);
                if (zombie.Mode != ZombieMode.Inactive && !_mine.Contains(((ushort)slot, zombie.Generation)) && !IsTheBoss(slot)) horde.Despawn(new ZombieHandle((ushort)slot, zombie.Generation));
            }
        }

        /// <summary>Whoever takes the body of the boss away has beaten him.</summary>
        private bool IsTheBoss(int slot)
        {
#if QA_RUN
            return View.Boss.State.Act != BossAct.None && View.Boss.State.Slot == slot;
#else
            return false;
#endif
        }

        private void Put(int id, Vector3 feet)
        {
            SimContext ctx = Sim.Context;
            ctx.Motors[id].Teleport(feet);
            ctx.Survivors[id].Position = ctx.Survivors[id].PrevPosition = feet;
            ctx.Survivors[id].Velocity = Vector3.zero;
        }

        private void Hurt(int id, int amount) =>
            Sim.Damage.DamageSurvivor(id, new DamageInfo { Source = DamageSource.Debug, SourceId = -1, Amount = amount });

        /// <summary>Back to how a match begins, for the next trial.</summary>
        private void Restore(int id)
        {
            ref SurvivorState s = ref Sim.Context.Survivors[id];
            s.Life = LifeState.Healthy;
            s.Health = View.Config.Survivor.maxHealth;
            s.Medkits = View.Config.Survivor.startMedkits;
            s.BleedoutLeft = s.InvulnerableLeft = 0f;
            s.ReviverId = -1;
            s.Action = HoldAction.None;
            s.ActionProgress = 0f;
            s.Active = WeaponSlot.Primary;
            s.Reloading = false;
            s.Primary.Magazine = View.Config.Weapons[(int)s.Primary.Id].magazineSize;
            s.Primary.Reserve = View.Config.Weapons[(int)s.Primary.Id].reserveStart;
            s.Stats.TimesDowned = 0;
        }

        private static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

        /// <summary>Seconds of match between two events, exact to the step.</summary>
        private static float Between(in GameplayEvent a, in GameplayEvent b) => (b.Tick - a.Tick) * SimTime.TickSeconds;

        private bool First(GameplayEventType type, int from, out GameplayEvent found, Func<GameplayEvent, bool> match = null)
        {
            found = default;
            for (int i = from; i < _events.Count; i++)
            {
                if (_events[i].Type != type || match != null && !match(_events[i])) continue;
                found = _events[i];
                return true;
            }
            return false;
        }

        private int Count(GameplayEventType type, int from = 0, Func<GameplayEvent, bool> match = null)
        {
            int count = 0;
            for (int i = from; i < _events.Count; i++) if (_events[i].Type == type && (match == null || match(_events[i]))) count++;
            return count;
        }
    }
}
