#if QA_KEYS
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GameZombie.Client;
using GameZombie.Host;
using GameZombie.Net;
using GameZombie.Sim;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UIElements;

namespace GameZombie.Qa
{
    /// <summary>
    /// Build 5.3, what only a gamepad has: signs that follow the device in the hand, the speed of the sticks at any number of pictures, the
    /// help for aiming and where it ends, motors that stand still again, a button that crouches, and a plug that is pulled. Playing with it
    /// is the work of the other scenarios with -qa-hands pad: controls, revive, board, cabinet, trip.
    /// </summary>
    public sealed partial class QaAgent
    {
        private IEnumerator PadTrials()
        {
            yield return Fresh(1, quietBots: true, noZombies: true);
            FindRoom(View.Level.Route[Mathf.Min(1, View.Level.Route.Count - 1)].Position, 12f, 12f, out Vector3 room, out float yaw);
            Put(_me, room);
            yield return Face(yaw);
            yield return Signs();
            yield return Sticks(room, yaw);
            yield return Helped(room, yaw);
            yield return Latches(room, yaw);
            yield return Shaking();
            yield return Pulled();
        }

        // Signs ---------------------------------------------------------------------------------------------------------------

        /// <summary>The prompt at a switch says E or X, depending on what the player used last, and does not flicker.</summary>
        private IEnumerator Signs()
        {
            StandBeside(View.Level.Gates[0].SwitchPosition, 1f, out Vector3 spot);
            Put(_me, spot);
            yield return FacePoint(View.Level.Gates[0].SwitchPosition);
            yield return Seconds(0.3f);
            string Sign() => Session.Hud.Root.Query<KeySign>().ToList().Where(s => Shown(s) && (s.Sign == "E" || s.Sign == "X")).Select(s => s.Sign).FirstOrDefault();
            string keyboard = Sign();
            TakeThePad();
            Click(GamepadButton.LeftShoulder);
            float after = -1f;
            yield return Try(() => Sign() == "X", 1f, (ok, s) => after = ok ? s : -1f);
            Check("PAD signs", "the prompt at a switch says E, and X once a button of the gamepad was pressed", keyboard == "E" && after >= 0f, new Map { ["with the keyboard"] = keyboard, ["with the gamepad after"] = after });
            Quick("the sign for the gamepad", after);
            yield return Shot("pad-prompt");
            List<object> problems = TextProblems(Session.Hud.Root);
            Check("AC-24", "the HUD with the signs of a gamepad: every text fits and overlaps nothing", problems.Count == 0, problems);

            // A hand that brushes the mouse.
            _hands = Hands.Usual;
            for (int i = 0; i < 6; i++)
            {
                _turn = new Vector2(4f, 0f);
                yield return Seconds(0.12f);
            }
            bool brushed = UiText.ForPad;
            for (int i = 0; i < 8; i++)
            {
                _turn = new Vector2(30f, 0f);
                yield return null;
            }
            yield return Try(() => !UiText.ForPad, 0.6f, (ok, s) => after = ok ? s : -1f);
            Check("PAD signs", "a mouse that is only brushed changes nothing, one that is used does", brushed && after >= 0f, new Map { ["still the gamepad after a nudge"] = brushed, ["the keyboard after"] = after });

            // Both at once: at most two and a half changes a second.
            int changes = 0;
            bool pad = UiText.ForPad;
            for (float until = Now + 3f; Now < until;)
            {
                InputSystem.QueueStateEvent(_pad, new GamepadState { leftStick = new Vector2(0f, 1f) });
                _turn = new Vector2(25f, 0f);
                yield return null;
                if (UiText.ForPad != pad) (pad, changes) = (UiText.ForPad, changes + 1);
            }
            InputSystem.QueueStateEvent(_pad, new GamepadState());
            Check("PAD signs", "with both in use at once the signs do not flicker", changes <= 8, changes + " changes in 3 s");

            // A worn stick does not come back to its middle.
            yield return Seconds(0.6f);
            bool before = UiText.ForPad;
            float yaw = Me.Yaw;
            for (float until = Now + 1.5f; Now < until;)
            {
                InputSystem.QueueStateEvent(_pad, new GamepadState { rightStick = new Vector2(0.16f, 0f), leftStick = new Vector2(0f, 0.16f) });
                yield return null;
            }
            InputSystem.QueueStateEvent(_pad, new GamepadState());
            Check("PAD signs", "a gamepad with a worn stick on the desk neither turns the view nor changes the signs", UiText.ForPad == before && Mathf.Abs(Mathf.DeltaAngle(yaw, Me.Yaw)) < 0.01f, Mathf.DeltaAngle(yaw, Me.Yaw));
        }

        // Sticks --------------------------------------------------------------------------------------------------------------

        /// <summary>Degrees per second while a stick is held, without the first moment.</summary>
        private IEnumerator Turning(Vector2 stick, float skip, float seconds, Action<Vector2, float> result)
        {
            _rightStick = stick;
            yield return Seconds(skip);
            float yaw = 0f, pitch = 0f, t = Now, lastYaw = Me.Yaw, lastPitch = Me.Pitch;
            int pictures = 0;
            while (Now < t + seconds)
            {
                yield return null;
                pictures++;
                yaw += Mathf.DeltaAngle(lastYaw, Me.Yaw);
                pitch += Me.Pitch - lastPitch;
                (lastYaw, lastPitch) = (Me.Yaw, Me.Pitch);
            }
            float took = Now - t;
            _rightStick = Vector2.zero;
            yield return Seconds(0.2f);
            _rightStick = null;
            result(new Vector2(yaw, -pitch) / took, pictures / took);
        }

        private IEnumerator Sticks(Vector3 room, float yaw)
        {
            TakeThePad();
            Put(_me, room);
            yield return Face(yaw);
            int rate = Application.targetFrameRate, sync = QualitySettings.vSyncCount;
            QualitySettings.vSyncCount = 0;
            var half = new Map();
            var speeds = new List<float>();
            Vector2 turned = default;
            float fps = 0f;
            foreach (int pictures in new[] { 30, 60, 144 })
            {
                Application.targetFrameRate = pictures;
                yield return Seconds(0.3f);
                yield return Turning(Raw(new Vector2(0.7f, 0f)), 0.1f, 1f, (v, f) => (turned, fps) = (v, f));
                half[pictures + " wanted, " + fps.ToString("0") + " reached"] = turned.x;
                speeds.Add(turned.x);
            }
            float wanted = StickLook.Shape(new Vector2(0.7f, 0f)).x * StickLook.YawSpeed;
            Check("PAD sticks", "the same way of the stick turns as fast at 30 as at 144 pictures", speeds.Max() - speeds.Min() < wanted * 0.05f && Mathf.Abs(speeds.Average() - wanted) < wanted * 0.05f, new Map { ["degrees a second"] = half, ["wanted"] = wanted });
            Application.targetFrameRate = rate;
            QualitySettings.vSyncCount = sync;

            var seen = new Map();
            yield return Turning(new Vector2(1f, 0f), 0.6f, 0.6f, (v, f) => turned = v);
            float full = turned.x;
            seen["all the way out"] = full;
            yield return Turning(Raw(new Vector2(0.25f, 0f)), 0.1f, 0.8f, (v, f) => turned = v);
            float small = turned.x;
            seen["a quarter of the way"] = small;
            Shell.Settings.Edit(s => s.padSensitivity = 2f);
            yield return Turning(Raw(new Vector2(0.7f, 0f)), 0.1f, 0.8f, (v, f) => turned = v);
            float fast = turned.x;
            seen["at speed 2"] = fast;
            Shell.Settings.Edit(s => s.padSensitivity = 1f);
            _right = true;
            yield return Seconds(0.8f);
            yield return Turning(Raw(new Vector2(0.7f, 0f)), 0.1f, 0.8f, (v, f) => turned = v);
            float aimed = turned.x;
            seen["over the sights"] = aimed;
            _right = false;
            yield return Seconds(0.6f);
            yield return Face(yaw);
            yield return Turning(Raw(new Vector2(0f, 0.7f)), 0.05f, 0.25f, (v, f) => turned = v);
            float up = turned.y;
            yield return Face(yaw);
            Shell.Settings.Edit(s => s.padInvertY = true);
            yield return Turning(Raw(new Vector2(0f, 0.7f)), 0.05f, 0.25f, (v, f) => turned = v);
            float down = turned.y;
            Shell.Settings.Edit(s => s.padInvertY = false);
            seen["up"] = up;
            seen["up, inverted"] = down;
            Check("PAD sticks", "all the way out turns fastest, a little is slow, the setting doubles it, over the sights it is slower, up looks up unless it is inverted",
                Mathf.Abs(full - (StickLook.YawSpeed + StickLook.YawExtra)) < 20f && small < 15f && small > 0f && Mathf.Abs(fast / wanted - 2f) < 0.12f && Mathf.Abs(aimed / wanted - StickLook.AimScale) < 0.06f && up > 10f && down < -10f, seen);
            yield return Face(yaw);
        }

        // Help for aiming -----------------------------------------------------------------------------------------------------

        /// <summary>The crosshair is drawn over a standing zombie at a constant push; how fast does it go beside him and on him?</summary>
        private IEnumerator Sweep(Vector3 room, float metres, bool mouse, Action<float, float> result)
        {
            NoZombies();
            Vector3 ahead = Ahead_(room, metres);
            ZombieHandle dummy = Zombie(ahead, YawTo(room, ahead));
            yield return Frames(3);
            float at = YawTo(Me.Position, Seen(dummy).Position), eyes = 2f;
            _hands = mouse ? Hands.Usual : Hands.Pad;
            yield return Face(at - 14f, eyes);
            float beside = 0f, on = 0f, tBeside = 0f, tOn = 0f, last = Me.Yaw;
            for (float until = Now + 3f; Now < until && Mathf.DeltaAngle(at, Me.Yaw) < 13f;)
            {
                if (mouse) _turn = new Vector2(20f * Time.unscaledDeltaTime / Session.DegreesPerPixel, 0f);
                else _rightStick = Raw(new Vector2(0.5f, 0f));
                yield return null;
                at = YawTo(Me.Position, Seen(dummy).Position);
                float off = Mathf.Abs(Mathf.DeltaAngle(at, Me.Yaw)), step = Mathf.DeltaAngle(last, Me.Yaw);
                last = Me.Yaw;
                float body = Mathf.Atan2(0.4f, metres) * Mathf.Rad2Deg;
                if (off < body * 0.6f) (on, tOn) = (on + step, tOn + Time.unscaledDeltaTime);
                else if (off > body + 4f) (beside, tBeside) = (beside + step, tBeside + Time.unscaledDeltaTime);
            }
            _rightStick = Vector2.zero;
            yield return Frames(3);
            _rightStick = null;
            _hands = Hands.Pad;
            result(tBeside > 0f ? beside / tBeside : 0f, tOn > 0f ? on / tOn : 0f);
        }

        private Vector3 Ahead_(Vector3 room, float metres)
        {
            Vector3 wanted = room + Quaternion.Euler(0f, _roomYaw, 0f) * Vector3.forward * metres;
            return UnityEngine.AI.NavMesh.SamplePosition(wanted, out UnityEngine.AI.NavMeshHit hit, 1f, UnityEngine.AI.NavMesh.AllAreas) ? hit.position : wanted;
        }

        private IEnumerator Helped(Vector3 room, float yaw)
        {
            _roomYaw = yaw;
            TakeThePad();
            Put(_me, room);
            var seen = new Map();
            float beside = 0f, on = 0f;
            float Ratio() => beside > 0f ? on / beside : -1f;
            yield return Sweep(room, 8f, false, (b, o) => (beside, on) = (b, o));
            float helped = Ratio();
            seen["stick, help on"] = new Vector2(beside, on);
            Shell.Settings.Edit(s => s.aimAssist = false);
            yield return Sweep(room, 8f, false, (b, o) => (beside, on) = (b, o));
            float alone = Ratio();
            seen["stick, help off"] = new Vector2(beside, on);
            Shell.Settings.Edit(s => s.aimAssist = true);
            yield return Sweep(room, 8f, true, (b, o) => (beside, on) = (b, o));
            float mouse = Ratio();
            seen["mouse"] = new Vector2(beside, on);
            Check("PAD help", "the crosshair goes slower over a zombie with the stick, not with the help switched off and never with the mouse",
                helped > 0.4f && helped < 0.75f && Mathf.Abs(alone - 1f) < 0.08f && Mathf.Abs(mouse - 1f) < 0.08f, seen);

            // It never turns by itself, whatever walks past.
            NoZombies();
            yield return Face(yaw, 2f);
            _rightStick = Vector2.zero;
            yield return Seconds(0.3f);
            float before = Me.Yaw, pitch = Me.Pitch;
            foreach (float aside in new[] { -1f, -0.4f, 0f, 0.4f, 1f })
            {
                NoZombies();
                Zombie(Ahead_(room, 7f) + Quaternion.Euler(0f, yaw, 0f) * Vector3.right * aside, yaw);
                yield return Seconds(0.25f);
            }
            Check("PAD help", "a stick at rest never moves by itself while a zombie passes the crosshair", Me.Yaw == before && Me.Pitch == pitch, new Vector2(Mathf.DeltaAngle(before, Me.Yaw), Me.Pitch - pitch));
            _rightStick = null;
            NoZombies();
        }

        // Buttons that stay down ------------------------------------------------------------------------------------------------

        private bool Runs => Sim.Context.Runtime[_me].Sprinting;

        private IEnumerator Latches(Vector3 room, float yaw)
        {
            TakeThePad();
            Put(_me, room);
            yield return Face(yaw);
            Click(GamepadButton.East);
            yield return Seconds(0.6f);
            bool down = Me.Crouching;
            yield return Seconds(1f);
            bool stays = Me.Crouching;
            float floor = Me.Position.y, top = floor;
            Click(GamepadButton.South);
            for (float until = Now + 0.8f; Now < until;)
            {
                top = Mathf.Max(top, Me.Position.y);
                yield return null;
            }
            bool up = !Me.Crouching;
            Check("PAD buttons", "B crouches until something ends it, and A then only gets up", down && stays && up && top < floor + 0.1f, new Map { ["down"] = down, ["stays"] = stays, ["up"] = up, ["jumped"] = top - floor });
            Click(GamepadButton.South);
            top = floor;
            for (float until = Now + 0.8f; Now < until;)
            {
                top = Mathf.Max(top, Me.Position.y);
                yield return null;
            }
            Check("PAD buttons", "the next A jumps", top > floor + 0.5f, top - floor);

            // One press of the stick runs until the thumb lets go.
            Put(_me, room);
            yield return Face(yaw);
            _leftStick = new Vector2(0f, 1f);
            yield return Seconds(0.3f);
            Click(GamepadButton.LeftStick);
            yield return Seconds(0.5f);
            bool runs = Runs;
            yield return Seconds(0.3f);
            runs &= Runs;
            _leftStick = new Vector2(0f, 0.1f);
            yield return Seconds(0.3f);
            _leftStick = new Vector2(0f, 1f);
            yield return Seconds(0.4f);
            bool walks = !Runs;
            _leftStick = null;
            yield return Seconds(0.3f);
            Check("PAD buttons", "pressing the stick runs until it is let go; the next step is a walk", runs && walks, new Map { ["ran"] = runs, ["walks"] = walks });
        }

        // Motors ----------------------------------------------------------------------------------------------------------------

        private IEnumerator Shaking()
        {
            TakeThePad();
            Click(GamepadButton.RightStick);
            yield return Seconds(0.5f);
            _here["in front"] = Application.isFocused;
            // In the background the motors stand still on purpose, so this can only be tried in front.
            if (!Application.isFocused)
            {
                _here["motors"] = "not tried, another window was in front";
                yield break;
            }
            Vector2 Sent() => Shell.Rumble.Sent;
            IEnumerator Strongest(Action begin, float seconds, Action<Vector2, float> result)
            {
                begin();
                Vector2 most = Vector2.zero;
                for (float until = Now + seconds; Now < until;)
                {
                    most = Vector2.Max(most, Sent());
                    yield return null;
                }
                LetGo();
                float from = Now, still = -1f;
                while (Now < from + 2f && still < 0f)
                {
                    if (Sent() == Vector2.zero) still = Now - from;
                    yield return null;
                }
                result(most, still);
            }
            Vector2 shot = default, hurt = default, off = default;
            float shotStill = 0f, hurtStill = 0f, unused = 0f;
            Restore(_me);
            yield return Strongest(() => _left = true, 0.4f, (m, s) => (shot, shotStill) = (m, s));
            yield return Strongest(() => Hurt(_me, 30), 0.4f, (m, s) => (hurt, hurtStill) = (m, s));
            Restore(_me);
            Check("PAD motors", "a shot shakes the light motor, a blow the heavy one, and both stand still again within half a second", shot.y > 0.3f && hurt.x > 0.5f && shotStill >= 0f && shotStill < 0.5f && hurtStill >= 0f && hurtStill < 0.5f,
                new Map { ["shot"] = shot, ["still after"] = shotStill, ["blow"] = hurt, ["still after a blow"] = hurtStill });
            // Pause in the middle of it.
            _left = true;
            yield return Seconds(0.25f);
            yield return Tap(Key.Escape, 0.06f);
            _left = false;
            yield return Frames(2);
            bool paused = Shell.Menu.Top is PauseScreen, silent = Sent() == Vector2.zero;
            yield return Tap(Key.Escape, 0.06f);
            yield return Seconds(0.3f);
            Shell.Settings.Edit(s => s.rumble = false);
            yield return Strongest(() => _left = true, 0.4f, (m, s) => (off, unused) = (m, s));
            Shell.Settings.Edit(s => s.rumble = true);
            TakeTheKeyboard();
            yield return Tap(Key.F);
            yield return Seconds(0.6f);
            Vector2 keys = default;
            yield return Strongest(() => _left = true, 0.4f, (m, s) => (keys, unused) = (m, s));
            Check("PAD motors", "they stop at once in the pause, and do not move when switched off or while the player uses the keyboard", paused && silent && off == Vector2.zero && keys == Vector2.zero,
                new Map { ["paused"] = paused, ["silent"] = silent, ["switched off"] = off, ["keyboard"] = keys });
        }

        // The plug ----------------------------------------------------------------------------------------------------------------

        private IEnumerator Pulled()
        {
            TakeThePad();
            Click(GamepadButton.RightStick);
            yield return Seconds(0.5f);
            Hold(Key.W);
            yield return Seconds(0.3f);
            LetGo();
            InputSystem.RemoveDevice(_pad);
            float after = -1f;
            yield return Try(() => Shell.Menu.Top is PauseScreen && Runner.Paused, 1f, (ok, s) => after = ok ? s : -1f);
            Check("PAD plug", "pulling the plug of the gamepad in his hands pauses the match of somebody who plays alone, and says why", after >= 0f && MenuSays(Plain(UiText.PadUnplugged)), new Map { ["after"] = after, ["says"] = Shell.Menu.Count > 0 ? MenuTexts() : null });
            _hands = Hands.Usual;
            yield return Judge("pad-pulled");
            Vector3 stood = Me.Position;
            yield return Seconds(0.5f);
            Check("PAD plug", "and nobody walks on with the stick of a gamepad that is gone", Flat(stood, Me.Position) < 0.01f && !UiText.ForPad);
            _pad = InputSystem.AddDevice<Gamepad>("QaPad");
            Session.Controls.RestrictTo(Mine);
            _hands = Hands.Pad;
            yield return Tap(Key.Escape, 0.06f);
            yield return Seconds(0.4f);
            int from = _events.Count;
            _left = true;
            yield return Seconds(0.3f);
            LetGo();
            yield return Seconds(0.2f);
            Check("PAD plug", "plugged in again it plays on", Shell.Menu.Count == 0 && !Runner.Paused && Count(GameplayEventType.ShotFired, from, e => e.ActorId == _me) > 0, Shell.Menu.Count);
            // Somebody at the keyboard does not care.
            TakeTheKeyboard();
            yield return Tap(Key.F);
            yield return Seconds(0.6f);
            InputSystem.RemoveDevice(_pad);
            yield return Seconds(0.5f);
            Check("PAD plug", "a gamepad that is unplugged while the player uses the keyboard changes nothing", Shell.Menu.Count == 0 && !Runner.Paused);
            _pad = null;
        }

        // Menus -------------------------------------------------------------------------------------------------------------------

        /// <summary>From the first focus of a page, with up, down, left and right alone, every control can be reached and is in the picture; B goes back one level.</summary>
        private IEnumerator Reach(string name)
        {
            yield return Seconds(0.5f);
            VisualElement page = Shell.Menu.Top;
            var start = (Shell.Menu.Top.focusController?.focusedElement ?? Shell.Menu.Top.FirstFocus) as VisualElement;
            List<VisualElement> controls = page.Query(className: "gz-control").ToList().Where(c => Shown(c) && c.enabledInHierarchy && c.focusable).ToList();
            var reached = new HashSet<VisualElement>();
            var queue = new Queue<VisualElement>();
            var hidden = new List<string>();
            if (start != null) { queue.Enqueue(start); reached.Add(start); }
            string Name(VisualElement e) => string.Join(" ", Labels(e.ClassListContains("gz-setting") ? e : e.parent != null && e.parent.ClassListContains("gz-setting") ? e.parent : e).Select(l => l.text).Take(3)) + " (" + e.GetType().Name + ")";
            while (queue.Count > 0 && reached.Count < 80)
            {
                VisualElement from = queue.Dequeue();
                foreach (Key key in new[] { Key.DownArrow, Key.UpArrow, Key.RightArrow, Key.LeftArrow })
                {
                    // Left and right change a slider instead of moving; trying them there would change the settings.
                    if ((key == Key.RightArrow || key == Key.LeftArrow) && from is IAdjustable) continue;
                    from.Focus();
                    using (EventBase e = Navigation(key))
                    {
                        e.target = from;
                        from.SendEvent(e);
                    }
                    yield return Frames(2);
                    if (Shell.Menu.Top != page || !(page.focusController.focusedElement is VisualElement to) || !reached.Add(to)) continue;
                    queue.Enqueue(to);
                    Rect box = to.worldBound, window = page.panel.visualTree.worldBound;
                    ScrollView list = to.GetFirstAncestorOfType<ScrollView>();
                    Rect port = list != null ? list.contentViewport.worldBound : window;
                    if (box.yMin < port.yMin - 2f || box.yMax > port.yMax + 2f || box.xMin < window.xMin - 2f || box.xMax > window.xMax + 2f) hidden.Add(Name(to));
                }
            }
            string[] lost = controls.Where(c => !reached.Contains(c) && !reached.Any(r => c.Contains(r) || r.Contains(c))).Select(Name).ToArray();
            Check("PAD menus", name + ": the cross of a gamepad reaches all " + controls.Count + " controls, and each is in the picture", start != null && lost.Length == 0 && hidden.Count == 0, new Map { ["out of reach"] = lost, ["out of the picture"] = hidden, ["reached"] = reached.Count });
            start?.Focus();
        }

        private IEnumerator MenusWithThePad()
        {
            yield return AtMenu();
            TakeThePad();
            Click(GamepadButton.LeftShoulder);
            yield return Seconds(0.5f);
            Check("PAD menus", "a button of the gamepad is enough for the menus to show its signs", UiText.ForPad);
            var pages = new (string Name, Func<GzScreen> Open)[]
            {
                ("settings", () => new SettingsScreen(Shell)), ("keys", () => new ControlsScreen(Shell)), ("co-op", () => new CoopScreen(Shell)),
                ("reset", () => new ConfirmDialog(UiText.ResetAsk, null, UiText.Cancel, UiText.ResetYes, Shell.Menu, () => { }))
            };
            yield return Reach("main menu");
            yield return Judge("pad-menu");
            foreach ((string name, Func<GzScreen> open) in pages)
            {
                Shell.Menu.Open(open());
                yield return Reach(name);
                yield return Judge("pad-" + name);
                yield return Tap(Key.Escape, 0.06f);
                yield return Seconds(0.25f);
                Check("PAD menus", name + ": B goes back exactly one level", Shell.Menu.Top is MainMenuScreen && Shell.Menu.Count == 1, Shell.Menu.Top?.GetType().Name);
                while (Shell.Menu.Count > 1) Shell.Menu.CloseTop();
            }
            // The way into a run: night, cards.
            yield return WalkTo(UiText.Run(Stages));
            yield return Press(Key.Enter);
            yield return Seconds(0.4f);
            if (Shell.Menu.Top is DifficultyScreen)
            {
                yield return Reach("night");
                yield return Judge("pad-night");
                yield return Press(Key.Enter);
                yield return Seconds(0.5f);
            }
            if (Shell.Menu.Top is OpeningScreen)
            {
                yield return Reach("three cards");
                yield return Judge("pad-cards");
                string three = string.Join("|", MenuTexts());
                yield return Tap(Key.R, 0.06f);
                yield return Seconds(0.5f);
                Check("PAD menus", "X gives three other cards", string.Join("|", MenuTexts()) != three, MenuTexts());
                yield return Tap(Key.Escape, 0.06f);
                yield return Seconds(0.3f);
            }
            while (Shell.Menu.Count > 1) Shell.Menu.CloseTop();
            yield return Fresh(1, quietBots: true, noZombies: true);
            TakeThePad();
            Click(GamepadButton.LeftShoulder);
            yield return Seconds(0.4f);
            yield return Tap(Key.Escape, 0.06f);
            yield return Seconds(0.3f);
            Check("PAD menus", "the Menu button pauses", Shell.Menu.Top is PauseScreen && Runner.Paused);
            yield return Reach("pause");
            yield return JudgeAtAllSizes("pad-pause");
            _clicks.Clear();
            Click(GamepadButton.Start);
            yield return Seconds(0.4f);
            Check("PAD menus", "and leads back into the match", Shell.Menu.Count == 0 && !Runner.Paused);
        }
    }
}
#endif
