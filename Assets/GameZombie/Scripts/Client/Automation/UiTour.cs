using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using GameZombie.Sim;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UIElements;

namespace GameZombie.Client
{
    [Serializable]
    public sealed class UiTourReport
    {
        public bool completed;
        public int errors, matches, focusLosses, pressesWithoutFocus;
        public float seconds;
        public List<string> passed = new List<string>(), failed = new List<string>(), errorMessages = new List<string>();
        public List<string> results = new List<string>();
    }

    /// <summary>
    /// Walks through the whole game with a virtual keyboard: menu, settings, match, pause, abandon, match to the end,
    /// results, replay, menu (-gz-uitour). Takes a picture of every screen and of every HUD state in 04-ui-spec.md section 7
    /// and, with names that begin with R and Q, of what roguelite-run/04-ui-spec.md adds; those with K show the gamepad.
    /// </summary>
    public sealed partial class UiTour : MonoBehaviour
    {
        private const float MatchSpeed = 6f, MatchTimeout = 400f;

        private readonly UiTourReport _report = new UiTourReport();
        private GameShell _shell;
        private AutomationOptions _options;
        private Keyboard _keyboard;
        private Mouse _mouse;
        private InputSettings.BackgroundBehavior _background;
        private float _started;
        private MatchSession _botSession;
        private bool _botPlays;
        private ulong _eventHash;

        internal static UiTour GetOrCreate(GameShell shell, AutomationOptions options)
        {
            var tour = FindAnyObjectByType<UiTour>();
            if (tour != null) return tour;
            tour = new GameObject("UI Tour").AddComponent<UiTour>();
            DontDestroyOnLoad(tour.gameObject);
            tour.Begin(shell, options);
            return tour;
        }

        private void Begin(GameShell shell, AutomationOptions options)
        {
            _shell = shell;
            _options = options;
            _started = Time.realtimeSinceStartup;
            _background = InputSystem.settings.backgroundBehavior;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            _keyboard = InputSystem.AddDevice<Keyboard>("TourKeyboard");
            _mouse = InputSystem.AddDevice<Mouse>("TourMouse");
            Application.logMessageReceived += OnLog;
            if (options.ShotsFolder != null) Directory.CreateDirectory(options.ShotsFolder);
            StartCoroutine(Run());
        }

        private void OnDestroy()
        {
            Application.logMessageReceived -= OnLog;
            if (_keyboard == null) return;
            InputSystem.RemoveDevice(_keyboard);
            InputSystem.RemoveDevice(_mouse);
            InputSystem.settings.backgroundBehavior = _background;
        }

        /// <summary>
        /// Gives the player's survivor to its bot before the first step, while the loading screen still holds the match.
        /// Some moments later the match would depend on how long the scene took to load.
        /// </summary>
        private void LateUpdate()
        {
            if (!_botPlays || !_shell.IsLoading) return;
            MatchSession session = Session;
            if (session == null || session == _botSession || session.Runner.View == null || session.Runner.View.Match.Tick > 0) return;
            _botSession = session;
            _eventHash = 14695981039346656037ul;
            session.Runner.GameplayEventRaised += Hash;
            session.Runner.SetBrain(MatchSession.PlayerId, null);
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused) _report.focusLosses++;
            Debug.Log("UI tour: window focus " + focused + " after " + (_report.passed.Count + _report.failed.Count) + " checks");
        }

        private void OnLog(string message, string stackTrace, LogType type)
        {
            if (type == LogType.Log || type == LogType.Warning) return;
            _report.errors++;
            if (_report.errorMessages.Count < 20) _report.errorMessages.Add(message);
        }

        private IEnumerator Run()
        {
            yield return Menu();
            yield return Wait(() => Session != null && !_shell.IsLoading, 60f, "the match starts");
            yield return Seconds(1.5f);
            Check(Session.Runner.View.Survivor(0).Primary.Id == WeaponId.Shotgun, "the match uses the weapon chosen in the menu");
            Check(Session.Runner.View.Cards.Hand(0).Owned == 1u << (int)_openingCard, "the match begins with the card chosen before");
            yield return Shot("H-01-start");
            yield return BoardKeys();
            yield return Pause();
            yield return Stage();
            yield return PadAndKeys();
            yield return WordsAndSounds();
            yield return Abandon();
            Check(_shell.Menu.Top is MainMenuScreen, "abandoning leads to the menu");
            yield return Replay();
            _botPlays = true;
            yield return Play();
            for (int round = 0; round < 3; round++) yield return Match(round);
            yield return Press(Key.RightArrow);
            yield return Press(Key.Enter);
            yield return Wait(() => _shell.Menu.Top is MainMenuScreen && !_shell.IsLoading, 60f, "the results lead back to the menu");
            yield return Shot("S-01-menu-again");
            _report.completed = _report.failed.Count == 0;
            Finish();
        }

        private static MatchSession Session => FindAnyObjectByType<MatchSession>();

        private IEnumerator Menu()
        {
            yield return Seconds(1f);
            Check(_shell.Menu.Top is MainMenuScreen, "the game opens with the menu");
            yield return Shot("S-01-menu");
            yield return Press(Key.UpArrow);
            yield return Press(Key.RightArrow);
            Check(_shell.Settings.Current.primaryWeapon == WeaponId.Shotgun, "right arrow chooses the shotgun");
            yield return Shot("S-01-menu-shotgun");
            for (int i = 0; i < 4; i++) yield return Press(Key.DownArrow);
            yield return Press(Key.Enter);
            Check(_shell.Menu.Top is SettingsScreen, "enter opens the settings");
            yield return Press(Key.LeftArrow);
            Check(Mathf.Approximately(_shell.Settings.Current.mouseSensitivity, 0.9f), "left arrow lowers the sensitivity");
            yield return Shot("S-02-settings-from-menu");
            yield return Press(Key.RightArrow);
            yield return Press(Key.Escape);
            Check(_shell.Menu.Count == 1, "Esc goes from the settings back to the menu");
            yield return Press(Key.DownArrow);
            yield return Press(Key.Enter);
            Check(_shell.Menu.Top is CreditsScreen, "enter opens the credits");
            yield return Shot("S-04-credits");
            yield return Press(Key.End);
            yield return Shot("S-04-credits-end");
            yield return Press(Key.Escape);
            Check(_shell.Menu.Count == 1, "Esc goes from the credits back to the menu");
            for (int i = 0; i < 4; i++) yield return Press(Key.UpArrow);
            yield return Press(Key.Enter);
            yield return Opening();
            yield return null;
            yield return Shot("S-08-loading", wait: false);
        }

        private IEnumerator Pause()
        {
            yield return Press(Key.Escape);
            Check(_shell.Menu.Top is PauseScreen && Session.Runner.Paused, "Esc pauses the match");
            yield return Shot("S-05-pause");
            yield return Press(Key.DownArrow);
            yield return Press(Key.Enter);
            for (int i = 0; i < 4; i++) yield return Press(Key.DownArrow);
            yield return Press(Key.Enter);
            Check(!_shell.Settings.Current.subtitles, "enter switches the subtitles off");
            yield return Press(Key.Enter);
            for (int i = 0; i < 5; i++) yield return Press(Key.DownArrow);
            yield return Press(Key.Enter);
            Check(_shell.Settings.Current.reduceFlashes, "enter switches a toggle");
            yield return Shot("S-02-settings-from-pause");
            yield return Press(Key.Enter);
            for (int i = 0; i < 4; i++) yield return Press(Key.DownArrow);
            yield return Shot("S-02-brightness");
            for (int i = 0; i < 3; i++) yield return Press(Key.DownArrow);
            yield return Microphone();
            yield return Press(Key.DownArrow);
            yield return Press(Key.Enter);
            Check(_shell.Menu.Top is ConfirmDialog, "resetting asks first");
            yield return Shot("S-02-reset");
            yield return Press(Key.Escape);
            Check(_shell.Menu.Count == 2, "Esc closes only the question");
            yield return Press(Key.Escape);
            Check(_shell.Menu.Count == 1, "Esc closes only the settings");
            yield return Press(Key.Escape);
            Check(_shell.Menu.Count == 0 && !Session.Runner.Paused, "Esc resumes the match");
        }

        /// <summary>The group of the microphone in every state, with levels made up here: a tour never listens to the room.</summary>
        private IEnumerator Microphone()
        {
            PlayerVoice voice = _shell.Voice;
            yield return Shot("S-02-mic-off");
            yield return Press(Key.RightArrow);
            Check(_shell.Settings.Current.micMode == MicMode.Hold, "right arrow switches the microphone to the key");
            yield return Press(Key.DownArrow);
            yield return Press(Key.Enter);
            Check(_shell.Settings.Current.voiceToTeam, "enter lets the team hear the player");
            yield return Shot("S-02-mic-team");
            yield return Press(Key.Enter);
            yield return Press(Key.UpArrow);
            foreach ((string name, float meter, byte heard) in new (string, float, byte)[] { ("silent", 0.18f, 0), ("whisper", 0.43f, 54), ("talk", 0.71f, 172), ("shout", 0.92f, 255) })
            {
                voice.Staged = new VoiceView { Mode = MicMode.Hold, State = MicState.Listening, Meter = meter, Heard = heard };
                yield return Seconds(0.4f);
                yield return Shot("S-02-mic-" + name);
            }
            foreach (MicState state in new[] { MicState.Opening, MicState.NoDevice, MicState.NoSignal, MicState.Failed })
            {
                voice.Staged = new VoiceView { Mode = MicMode.Hold, State = state };
                yield return Seconds(0.2f);
                yield return Shot("S-02-mic-" + state);
            }
            yield return Press(Key.RightArrow);
            Check(_shell.Settings.Current.micMode == MicMode.Open, "right arrow opens the microphone for good");
            voice.Staged = new VoiceView { Mode = MicMode.Open, State = MicState.Listening, FellBack = true, Meter = 0.6f, Heard = 120 };
            yield return Seconds(0.4f);
            yield return Shot("S-02-mic-unplugged");
            voice.Staged = null;
            for (int i = 0; i < 2; i++) yield return Press(Key.LeftArrow);
            Check(_shell.Settings.Current.micMode == MicMode.Off, "left arrow switches the microphone off");
        }

        private IEnumerator Abandon()
        {
            yield return Press(Key.Escape);
            for (int i = 0; i < 2; i++) yield return Press(Key.DownArrow);
            yield return Press(Key.Enter);
            yield return Shot("S-05-abandon");
            yield return Press(Key.RightArrow);
            yield return Press(Key.Enter);
            yield return Wait(() => _shell.Menu.Top is MainMenuScreen && !_shell.IsLoading, 60f, "the menu returns");
        }

        /// <summary>The player's survivor is played by its bot, so the match ends by the real rules.</summary>
        private IEnumerator Match(int round)
        {
            yield return Wait(() => !_shell.IsLoading && Session != null && Session == _botSession, 60f, "match " + round + " starts");
            yield return Seconds(0.3f);
            IMatchView view = Session.Runner.View;
            bool fresh = view.Match.Elapsed < 5f && view.Match.ZombiesKilled == 0;
            for (int i = 0; i < view.SurvivorCount; i++)
            {
                SurvivorState s = view.Survivor(i);
                fresh &= s.Life == LifeState.Healthy && s.Health == view.Config.Survivor.maxHealth && s.Stats.Kills == 0 && s.Medkits == view.Config.Survivor.startMedkits;
            }
            Check(fresh, "AC-02 match " + round + " starts from the beginning");
            _report.matches++;
            Session.Runner.SpeedMultiplier = MatchSpeed;
            bool holdout = false, spectating = false;
            float deadAt = -1f;
            for (float t = 0f; !_shell.Menu.Contains<ResultsScreen>(); t += Time.unscaledDeltaTime)
            {
                if (t > MatchTimeout)
                {
                    Check(false, "match " + round + " ends");
                    break;
                }
                view = Session.Runner.View;
                if (view.Match.Phase == MatchPhase.Holdout && !holdout)
                {
                    holdout = true;
                    yield return Shot("play-" + round + "-holdout");
                }
                if (deadAt < 0f && view.Survivor(MatchSession.PlayerId).Life == LifeState.Dead) deadAt = Time.unscaledTime;
                if (deadAt >= 0f && !spectating && Session.Hud.Context.Spectating)
                {
                    spectating = true;
                    Check(Time.unscaledTime - deadAt <= 3f, "AC-24 match " + round + " watches a teammate within 3 s");
                    yield return Shot("play-" + round + "-spectating");
                }
                yield return null;
            }
            Check(view.Match.Phase == MatchPhase.Ended, "match " + round + " has a result");
            _report.results.Add(view.Match.Result + " " + view.Match.Reason + " " + view.Match.Elapsed.ToString("0") + " s, kills " + view.Match.ZombiesKilled + ", events " + _eventHash.ToString("x16"));
            if (_options.HasSeed && round > 0) Check(_report.results[round] == _report.results[0], "match " + round + " repeats match 0");
            yield return Seconds(1f);
            yield return Shot("S-06-results-" + round + "-" + view.Match.Result);
            int before = _shell.Menu.Count;
            yield return Press(Key.Escape);
            Check(_shell.Menu.Count == before, "Esc does nothing on the results");
            if (round == 0)
            {
                yield return Press(Key.DownArrow);
                yield return Shot("R-09-results-first-row");
                yield return Press(Key.UpArrow);
            }
            if (round < 2) yield return Play();
        }

        private void Hash(GameplayEvent e)
        {
            void Add(int value) => _eventHash = unchecked((_eventHash ^ (uint)value) * 1099511628211ul);
            Add((int)e.Type);
            Add((int)e.Tick);
            Add(e.ActorId);
            Add(e.TargetId);
            Add(e.Amount);
            Add(BitConverter.SingleToInt32Bits(e.Value));
            Add(BitConverter.SingleToInt32Bits(e.Position.x));
            Add(BitConverter.SingleToInt32Bits(e.Position.z));
        }

        // HUD states --------------------------------------------------------------------------------

        private IEnumerator Stage()
        {
            MatchSession session = Session;
            session.Runner.Paused = true;
            IMatchView real = session.Runner.View;
            CombatHud hud = session.Hud;
            HudStage Fresh() => new HudStage(real);
            GameplayEvent Event(GameplayEventType type, int actor, int target) => new GameplayEvent { Type = type, ActorId = actor, TargetId = target };

            foreach (int health in new[] { 60, 45, 29 })
            {
                HudStage s = Fresh();
                s.Survivors[0].Health = health;
                s.Survivors[0].Medkits = health == 29 ? 0 : 1;
                yield return Pose(hud, s, "H-02-health-" + health);
            }
            {
                HudStage s = Fresh();
                s.Survivors[0].Primary.Magazine = 2;
                yield return Pose(hud, s, "H-03-low-magazine");
                s = Fresh();
                s.Survivors[0].Primary = new WeaponState { Id = WeaponId.Rifle, Magazine = 4, Reserve = 120 };
                s.Survivors[0].Reloading = true;
                s.Survivors[0].ReloadLeft = 0.9f;
                yield return Pose(hud, s, "H-03-reloading");
                s = Fresh();
                s.Survivors[0].Primary.Magazine = s.Survivors[0].Primary.Reserve = 0;
                yield return Pose(hud, s, "H-03-empty");
                s = Fresh();
                s.Survivors[0].Active = WeaponSlot.Pistol;
                yield return Pose(hud, s, "H-03-pistol");
            }
            foreach ((string name, VoiceView voice) in new[]
            {
                ("key", new VoiceView { Mode = MicMode.Hold }), ("key-held", new VoiceView { Mode = MicMode.Hold, KeyHeld = true }),
                ("open", new VoiceView { Mode = MicMode.Open }), ("whisper", new VoiceView { Mode = MicMode.Open, Level = 54 }),
                ("talk", new VoiceView { Mode = MicMode.Hold, KeyHeld = true, Level = 172 }), ("shout", new VoiceView { Mode = MicMode.Open, Level = 255 }),
                ("team", new VoiceView { Mode = MicMode.Hold, ToTeam = true }), ("team-hears", new VoiceView { Mode = MicMode.Hold, KeyHeld = true, Level = 172, ToTeam = true, Sending = true }),
                ("heard", new VoiceView { Mode = MicMode.Open, Level = 255 }), ("broken", new VoiceView { Mode = MicMode.Open, State = MicState.NoDevice })
            })
            {
                VoiceView shown = voice;
                shown.InMatch = true;
                if (!shown.Broken) shown.State = MicState.Listening;
                _shell.Voice.Staged = shown;
                if (name == "heard")
                {
                    GameplayEvent alerted = Event(GameplayEventType.ZombieAlerted, 0, 0);
                    alerted.Param = (byte)NoiseKind.Voice;
                    hud.OnGameplayEvent(alerted);
                    // The one flash, then what stays of it.
                    yield return null;
                    yield return Shot("H-14-voice-heard-flash", wait: false);
                }
                yield return Pose(hud, Fresh(), "H-14-voice-" + name);
                if (name == "heard") yield return Seconds(2f);
            }
            yield return Seconds(4f);
            yield return Shot("H-14-voice-still-broken");
            _shell.Voice.Staged = null;
            {
                HudStage s = Fresh();
                s.Survivors[1].Health = 55;
                s.Survivors[2].Health = 18;
                s.Down(3, 41f);
                s.Down(4, 25f, 1, 0.6f);
                s.Survivors[5].Life = LifeState.Dead;
                yield return Pose(hud, s, "H-05-team");
                hud.StagedMates = (1 << 1 | 1 << 3, 1 << 5);
                yield return Pose(hud, s, "H-05-team-speaks");
                hud.StagedMates = null;
                hud.OnGameplayEvent(Event(GameplayEventType.SurvivorDowned, -1, 3));
                hud.OnGameplayEvent(Event(GameplayEventType.SurvivorDied, -1, 5));
                hud.OnGameplayEvent(Event(GameplayEventType.SurvivorRevived, 1, 2));
                hud.OnGameplayEvent(Event(GameplayEventType.HealStarted, 2, 0));
                GameplayEvent horde = Event(GameplayEventType.HordeWarning, -1, 0);
                horde.Param = 1;
                horde.Position = real.Survivor(0).Position + Vector3.right * 30f;
                hud.OnGameplayEvent(horde);
                yield return Pose(hud, s, "H-15-notices-and-horde");
            }
            {
                HudStage s = Fresh();
                Transform eyes = session.Eyes.transform;
                Vector3 feet = real.Survivor(0).Position;
                s.Place(1, feet + eyes.forward * 6f);
                s.Down(1, 50f);
                s.Place(2, feet - eyes.forward * 7f);
                s.Down(2, 50f);
                s.Place(3, feet + eyes.right * 9f);
                s.Down(3, 50f, 4, 0.4f);
                yield return Pose(hud, s, "H-06-downed-around");
            }
            {
                HudStage s = Fresh();
                s.Place(0, real.Level.Gates[0].SwitchPosition + new Vector3(0.8f, -1.2f, -0.6f));
                Vector3 aim = real.Level.Gates[0].SwitchPosition - (s.Survivors[0].Position + Vector3.up * 1.6f);
                s.Survivors[0].Yaw = Mathf.Atan2(aim.x, aim.z) * Mathf.Rad2Deg;
                yield return Pose(hud, s, "H-07-gate-prompt");
                s.Survivors[0].Action = HoldAction.OpenGate;
                s.Survivors[0].ActionProgress = 0.45f;
                yield return Pose(hud, s, "H-07-gate-holding");
                s = Fresh();
                GameplayEvent reject = Event(GameplayEventType.CommandRejected, 0, 0);
                reject.Param = (byte)RejectReason.NoMedkit;
                hud.OnGameplayEvent(reject);
                yield return Pose(hud, s, "H-08-rejected");
                s.Gates[0].Mode = GateMode.Opening;
                s.Gates[0].Progress = 0.4f;
                yield return Pose(hud, s, "H-09-gate-opening");
            }
            foreach (float left in new[] { 150f, 5f })
            {
                HudStage s = Fresh();
                s.OpenGates();
                s.Now.Phase = MatchPhase.Holdout;
                s.Now.HoldoutSeconds = 150f;
                s.Now.PhaseTimeLeft = left;
                yield return Pose(hud, s, "H-10-holdout-" + left);
            }
            foreach (bool inside in new[] { false, true })
            {
                HudStage s = Fresh();
                s.OpenGates();
                s.Now.Phase = MatchPhase.Boarding;
                s.Now.PhaseTimeLeft = inside ? 9f : 28f;
                if (inside) s.Place(0, real.Level.RescueZoneCenter);
                s.Place(1, real.Level.RescueZoneCenter + Vector3.right);
                s.Place(2, real.Level.RescueZoneCenter + Vector3.left);
                s.Down(2, 30f);
                s.Survivors[5].Life = LifeState.Dead;
                yield return Pose(hud, s, "H-18-boarding-" + (inside ? "inside" : "outside"));
            }
            foreach ((string name, bool kill, bool head) in new[] { ("body", false, false), ("head", false, true), ("kill", true, false), ("kill-head", true, true) })
            {
                hud.Staged = Fresh();
                yield return Seconds(0.3f);
                GameplayEvent hit = Event(kill ? GameplayEventType.ZombieKilled : GameplayEventType.ZombieHit, 0, 0);
                hit.Param = (byte)(head ? HitZone.Head : HitZone.Body);
                hud.OnGameplayEvent(hit);
                yield return Shot("H-11-" + name, wait: false);
                yield return Seconds(0.3f);
            }
            hud.Staged = Fresh();
            foreach (Vector3 from in new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right })
            {
                GameplayEvent hurt = Event(GameplayEventType.SurvivorDamaged, 0, 0);
                hurt.Direction = from;
                hurt.Amount = 10;
                hud.OnGameplayEvent(hurt);
            }
            yield return Shot("H-12-hit-from-four-sides", wait: false);
            yield return Seconds(0.6f);
            hud.OnGameplayEvent(Event(GameplayEventType.ShockArc, 0, 0));
            yield return Shot("H-12-shock", wait: false);
            foreach ((string name, float bleedout, int reviver) in new[] { ("waiting", 48f, -1), ("last-seconds", 7f, -1), ("revived", 30f, 2) })
            {
                HudStage s = Fresh();
                s.Down(0, bleedout, reviver, 0.5f);
                yield return Pose(hud, s, "H-13-" + name);
            }
            {
                HudStage s = Fresh();
                s.Survivors[0].Life = LifeState.Dead;
                hud.Staged = s;
                yield return Seconds(0.8f);
                yield return Shot("H-14-dead", wait: false);
                yield return Wait(() => hud.Context.Spectating, 3f, "AC-24 the camera changes within 3 s");
                yield return Seconds(0.8f);
                yield return Shot("H-14-spectating");
                _shell.Voice.Staged = new VoiceView { Mode = MicMode.Hold, State = MicState.Listening, ToTeam = true };
                yield return Shot("H-14-voice-radio");
                _shell.Voice.Staged = new VoiceView { Mode = MicMode.Hold, State = MicState.Listening, KeyHeld = true, ToTeam = true, Sending = true };
                yield return Shot("H-14-voice-on-radio");
                _shell.Voice.Staged = null;
            }
            yield return StageCards(session);
            yield return StageSpecials(session);
            yield return StageGuardAndMarks(session);
            yield return StageBoss(session);
            yield return StageSpeech(session);
            yield return StageResults(session);
            hud.Staged = null;
            session.Runner.Paused = false;
        }

        private IEnumerator Pose(CombatHud hud, HudStage stage, string name)
        {
            hud.Staged = stage;
            yield return Seconds(0.4f);
            yield return Shot(name);
        }

        // Tools -------------------------------------------------------------------------------------

        private IEnumerator Press(Key key)
        {
            // UI Toolkit reads no keys while another window is in front, so hand it the event that the key would become.
            if (!Application.isFocused && key != Key.Escape && _shell.Menu.Top?.focusController?.focusedElement is VisualElement focused)
            {
                _report.pressesWithoutFocus++;
                using (EventBase e = NavigationEvent(key))
                {
                    e.target = focused;
                    focused.SendEvent(e);
                }
                yield return Seconds(0.18f);
                yield break;
            }
            yield return Tap(key);
        }

        /// <summary>The key itself, for everything that is not a control of the interface.</summary>
        private IEnumerator Tap(Key key)
        {
            yield return Hold(0.06f, key);
            yield return Hold(0.12f);
        }

        /// <summary>These keys and no others are down for so long, and stay down until the next call.</summary>
        private IEnumerator Hold(float seconds, params Key[] keys)
        {
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(keys));
            yield return Seconds(seconds);
        }

        private IEnumerator TurnWheelDown()
        {
            InputSystem.QueueStateEvent(_mouse, new MouseState { scroll = new Vector2(0f, -120f) });
            yield return null;
            InputSystem.QueueStateEvent(_mouse, new MouseState());
            yield return Seconds(0.2f);
        }

        private static EventBase NavigationEvent(Key key)
        {
            switch (key)
            {
                case Key.UpArrow: return NavigationMoveEvent.GetPooled(NavigationMoveEvent.Direction.Up);
                case Key.DownArrow: return NavigationMoveEvent.GetPooled(NavigationMoveEvent.Direction.Down);
                case Key.LeftArrow: return NavigationMoveEvent.GetPooled(NavigationMoveEvent.Direction.Left);
                case Key.RightArrow: return NavigationMoveEvent.GetPooled(NavigationMoveEvent.Direction.Right);
                default: return NavigationSubmitEvent.GetPooled();
            }
        }

        private static IEnumerator Seconds(float seconds)
        {
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime) yield return null;
        }

        private IEnumerator Wait(Func<bool> done, float timeout, string what)
        {
            for (float t = 0f; !done(); t += Time.unscaledDeltaTime)
            {
                if (t > timeout)
                {
                    Check(false, what);
                    Finish();
                    yield break;
                }
                yield return null;
            }
            Check(true, what);
        }

        private IEnumerator Shot(string name, bool wait = true)
        {
            if (_options.ShotsFolder == null) yield break;
            if (wait) yield return Seconds(0.15f);
            ScreenCapture.CaptureScreenshot(Path.Combine(_options.ShotsFolder, name + ".png"));
            // The picture is taken at the end of this frame.
            yield return null;
            yield return null;
        }

        private void Check(bool ok, string what)
        {
            (ok ? _report.passed : _report.failed).Add(what);
            if (!ok) Debug.LogWarning("UI tour: failed: " + what);
        }

        private void Finish()
        {
            StopAllCoroutines();
            _report.seconds = Time.realtimeSinceStartup - _started;
            string json = JsonUtility.ToJson(_report, true);
            Debug.Log(json);
            if (_options.ReportPath != null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_options.ReportPath)));
                File.WriteAllText(_options.ReportPath, json);
            }
            Application.Quit(_report.completed && _report.errors == 0 ? 0 : 1);
        }
    }
}
