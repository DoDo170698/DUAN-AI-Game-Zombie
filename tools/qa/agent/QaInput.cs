using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GameZombie.Client;
using GameZombie.Sim;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UIElements;
using MouseButton = UnityEngine.InputSystem.LowLevel.MouseButton;

namespace GameZombie.Qa
{
    /// <summary>A virtual keyboard and mouse. The real ones and the user's other windows are never touched.</summary>
    public sealed partial class QaAgent
    {
        private readonly HashSet<Key> _keys = new HashSet<Key>();
        private Keyboard _keyboard;
        private Mouse _mouse;
        private bool _left, _right;
        private Vector2 _turn;
        private float _scroll;
        private NavMeshPath _path;

        private void PlugIn()
        {
            if (_keyboard != null) return;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            _keyboard = InputSystem.AddDevice<Keyboard>("QaKeyboard");
            _mouse = InputSystem.AddDevice<Mouse>("QaMouse");
            _path = new NavMeshPath();
#if QA_KEYS
            ChooseHands();
#endif
        }

#if !QA_KEYS
        private InputDevice[] Mine => new InputDevice[] { _keyboard, _mouse };
#endif

        private void OnDestroy()
        {
            Application.logMessageReceivedThreaded -= OnLog;
            Application.quitting -= Write;
            if (_keyboard != null) InputSystem.RemoveDevice(_keyboard);
            if (_mouse != null) InputSystem.RemoveDevice(_mouse);
#if QA_KEYS
            if (_pad != null && _pad.added) InputSystem.RemoveDevice(_pad);
#endif
        }

        /// <summary>A start without automation pauses whenever another window comes to the front. On this machine that is somebody else's work, not a player's wish.</summary>
        private bool _playsOn;
        private int _interruptions;

        private void Update()
        {
            if (_playsOn && Shell != null && !Shell.IsLoading && Shell.Menu.Top is PauseScreen)
            {
                Shell.Menu.CloseTop();
                _here["windows that came to the front"] = ++_interruptions;
            }
#if QA_VOICE
            WatchVoices();
#endif
#if QA_LANG || QA_KEYS
            ReadTheScreen();
#endif
            if (_keyboard == null) return;
#if QA_KEYS
            if (_hands == Hands.Other || _hands == Hands.Pad && _pad.added)
            {
                if (_hands == Hands.Other) SendOther();
                else SendPad();
                _turn = Vector2.zero;
                _want = null;
                _scroll = 0f;
                return;
            }
            _want = null;
#endif
            var keys = new KeyboardState();
            foreach (Key key in _keys) keys.Set(key, true);
            var mouse = new MouseState { delta = _turn, scroll = new Vector2(0f, _scroll) };
            if (_left) mouse = mouse.WithButton(MouseButton.Left);
            if (AimButton()) mouse = mouse.WithButton(MouseButton.Right);
#if QA_KEYS
            AddRaw(ref keys, ref mouse);
#endif
            InputSystem.QueueStateEvent(_keyboard, keys);
            InputSystem.QueueStateEvent(_mouse, mouse);
            _turn = Vector2.zero;
            _scroll = 0f;
        }

        /// <summary>
        /// A scenario says with _right whether it wants the gun at the eye. Since 0.6.1 a click changes that, so the button goes down only
        /// when the gun is not where it should be. With something to throw in the hand a click would drop that. What a scenario does with raw
        /// clicks stays as it is.
        /// </summary>
        private bool AimButton()
        {
#if QA_SIGHTCLICK
            if (Session != null && View != null && Shell != null && Shell.Menu.Count == 0 && Me.Life != LifeState.Dead)
            {
                _aims = _right || _aims && Session.SightsUp;
                return _aimClick = _aims && !_aimClick && !_keys.Contains(Key.G) && _right != Session.SightsUp;
            }
#endif
            return _right;
        }
#if QA_SIGHTCLICK
        private bool _aims, _aimClick;
#endif

        private void Hold(params Key[] keys)
        {
            _keys.Clear();
            foreach (Key key in keys) _keys.Add(key);
        }

        private void LetGo()
        {
            _keys.Clear();
            _left = _right = false;
        }

        private IEnumerator Tap(Key key, float seconds = 0.08f)
        {
            _keys.Add(key);
            yield return Seconds(seconds);
            _keys.Remove(key);
            yield return Frames(2);
        }

        /// <summary>One key press in a menu. UI Toolkit reads no keys while another window is in front, so it gets the event itself.</summary>
        private IEnumerator Press(Key key)
        {
            PlugIn();
            if (!Application.isFocused && key != Key.Escape && Shell.Menu.Top?.focusController?.focusedElement is VisualElement focused)
            {
                using (EventBase e = Navigation(key))
                {
                    e.target = focused;
                    focused.SendEvent(e);
                }
                yield return Seconds(0.2f);
                yield break;
            }
            yield return Tap(key, 0.06f);
            yield return Seconds(0.12f);
        }

        private static EventBase Navigation(Key key)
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

        // Looking and walking ---------------------------------------------------------------------

        /// <summary>Moves the mouse toward a direction; returns the degrees that are left.</summary>
        private float Steer(float yaw, float pitch)
        {
            SurvivorState self = Me;
            float dy = Mathf.DeltaAngle(self.Yaw + self.RecoilYaw, yaw), dp = pitch - self.Pitch - self.RecoilPitch;
#if QA_KEYS
            _want = new Vector2(dy, -dp);
#endif
            float most = 500f * Time.unscaledDeltaTime;
            _turn = new Vector2(Mathf.Clamp(dy * 0.4f, -most, most), -Mathf.Clamp(dp * 0.4f, -most, most)) / Session.DegreesPerPixel;
            return Mathf.Max(Mathf.Abs(dy), Mathf.Abs(dp));
        }

        private float SteerTo(Vector3 point)
        {
            Vector3 aim = point - SurvivorGeometry.EyePosition(Me, View.Config.Survivor);
            return Steer(Mathf.Atan2(aim.x, aim.z) * Mathf.Rad2Deg, -Mathf.Atan2(aim.y, new Vector2(aim.x, aim.z).magnitude) * Mathf.Rad2Deg);
        }

        private IEnumerator Face(float yaw, float pitch = 0f)
        {
            for (float until = Now + 3f; Steer(yaw, pitch) > 0.4f && Now < until;) yield return null;
            _turn = Vector2.zero;
#if QA_KEYS
            _want = null;
#endif
            yield return Frames(2);
        }

        private IEnumerator FacePoint(Vector3 point)
        {
            for (float until = Now + 3f; SteerTo(point) > 0.6f && Now < until;) yield return null;
            _turn = Vector2.zero;
#if QA_KEYS
            _want = null;
#endif
            yield return Frames(2);
        }

        private int GateMask()
        {
            int mask = NavMesh.AllAreas;
            for (int i = 0; i < View.GateCount; i++)
                if (View.Gate(i).Mode != GateMode.Open) mask &= ~(1 << NavMesh.GetAreaFromName("Gate" + (i + 1)));
            return mask;
        }

        /// <param name="mask">Where one may walk; nothing: wherever the gates of this moment let one through.</param>
        private bool HasPath(Vector3 from, Vector3 to, out float length, int mask = 0)
        {
            length = 0f;
            _path ??= new NavMeshPath();
            if (mask == 0) mask = GateMask();
            if (!NavMesh.SamplePosition(from, out NavMeshHit a, 2f, mask) || !NavMesh.SamplePosition(to, out NavMeshHit b, 2f, mask)) return false;
            if (!NavMesh.CalculatePath(a.position, b.position, mask, _path) || _path.status != NavMeshPathStatus.PathComplete) return false;
            Vector3[] corners = _path.corners;
            for (int i = 1; i < corners.Length; i++) length += Vector3.Distance(corners[i - 1], corners[i]);
            return true;
        }

        /// <summary>A walkable place near a point with as much room as possible, and the yaw with the longest free way.</summary>
        private bool FindRoom(Vector3 near, float radius, float wanted, out Vector3 spot, out float yaw)
        {
            spot = near;
            yaw = 0f;
            float best = -1f;
            int mask = GateMask();
            for (float x = -radius; x <= radius; x += 1f)
            {
                for (float z = -radius; z <= radius; z += 1f)
                {
                    if (!NavMesh.SamplePosition(near + new Vector3(x, 0f, z), out NavMeshHit hit, 0.5f, mask)) continue;
                    if (!HasPath(hit.position, near, out _)) continue;
                    for (int quarter = 0; quarter < 8; quarter++)
                    {
                        float a = quarter * 45f;
                        float ahead = Free(hit.position, a, wanted, mask);
                        float room = Mathf.Min(Free(hit.position, a + 90f, 4f, mask), Free(hit.position, a - 90f, 4f, mask), Free(hit.position, a + 180f, 4f, mask));
                        float score = ahead + room * 2f;
                        if (score <= best) continue;
                        best = score;
                        spot = hit.position;
                        yaw = a;
                    }
                }
            }
            return best > 0f;
        }

        private static float Free(Vector3 from, float yaw, float most, int mask)
        {
            Vector3 to = from + Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * most;
            return NavMesh.Raycast(from, to, out NavMeshHit hit, mask) ? hit.distance : most;
        }

        // What is on the screen -------------------------------------------------------------------

        private static bool Shown(VisualElement element)
        {
            for (VisualElement e = element; e != null; e = e.hierarchy.parent)
                if (e.resolvedStyle.display == DisplayStyle.None || e.resolvedStyle.visibility == Visibility.Hidden || e.resolvedStyle.opacity < 0.05f) return false;
            return element.panel != null;
        }

        private static List<Label> Labels(VisualElement root) =>
            root == null ? new List<Label>() : root.Query<Label>().ToList().Where(l => !string.IsNullOrEmpty(l.text) && Shown(l)).ToList();

        private List<string> HudTexts() => Labels(Session.Hud.Root).Select(l => l.text).ToList();
#if QA_ROGUE
        // A space that may not break is still a space.
        private bool HudSays(string text) => Labels(Session.Hud.Root).Any(l => Plain(l.text).IndexOf(Plain(text), StringComparison.Ordinal) >= 0);
#else
        private bool HudSays(string text) => Labels(Session.Hud.Root).Any(l => l.text.IndexOf(text, StringComparison.Ordinal) >= 0);
#endif

        /// <summary>Beside a picture: where its texts stand, how large and in which colour, so that tools/qa/contrast.py can measure how well they read.</summary>
        private static void WriteTexts(string picture)
        {
            var texts = new List<object>();
            foreach (UIDocument document in UnityEngine.Object.FindObjectsByType<UIDocument>())
            {
                VisualElement root = document.rootVisualElement;
                if (root?.panel == null) continue;
                float scale = Screen.width / Mathf.Max(1f, root.panel.visualTree.worldBound.width);
                foreach (Label label in Labels(root).Where(ScrolledIn))
                {
                    Rect ink = Ink(label);
                    float opacity = label.resolvedStyle.color.a;
                    for (VisualElement e = label; e != null; e = e.hierarchy.parent) opacity *= e.resolvedStyle.opacity;
                    texts.Add(new Map
                    {
                        ["text"] = label.text, ["at"] = new object[] { ink.x * scale, ink.y * scale, ink.width * scale, ink.height * scale }, ["size"] = label.resolvedStyle.fontSize * scale,
                        ["bold"] = label.resolvedStyle.unityFontStyleAndWeight == FontStyle.Bold || label.ClassListContains("is-bold"), ["color"] = "#" + ColorUtility.ToHtmlStringRGB(label.resolvedStyle.color),
                        ["opacity"] = opacity, ["off"] = !label.enabledInHierarchy, ["class"] = string.Join(" ", label.GetClasses())
                    });
                }
            }
            System.IO.File.WriteAllText(System.IO.Path.ChangeExtension(picture, ".texts.json"), Json.Write(new Map { ["width"] = Screen.width, ["height"] = Screen.height, ["texts"] = texts }));
        }

        /// <summary>Texts that do not fit their box, leave the window, lie on top of each other or use letters that the font does not have.</summary>
        private static List<object> TextProblems(VisualElement root)
        {
            var problems = new List<object>();
            List<Label> labels = Labels(root);
            foreach (Label label in labels)
                if (MissingLetters(label) is string missing) problems.Add(new Map { ["kind"] = "letters the font does not have", ["text"] = label.text, ["letters"] = missing });
            Rect window = root.panel.visualTree.worldBound;
            // What is scrolled away is cut off and lies on top of nothing. Scenarios scroll and look again.
            labels = labels.Where(ScrolledIn).ToList();
            foreach (Label label in labels)
            {
                Rect box = label.contentRect, world = label.worldBound;
                bool wraps = label.resolvedStyle.whiteSpace == WhiteSpace.Normal || label.resolvedStyle.whiteSpace == WhiteSpace.PreWrap;
                Vector2 want = wraps
                    ? label.MeasureTextSize(label.text, box.width, VisualElement.MeasureMode.AtMost, 0f, VisualElement.MeasureMode.Undefined)
                    : label.MeasureTextSize(label.text, 0f, VisualElement.MeasureMode.Undefined, 0f, VisualElement.MeasureMode.Undefined);
                if (want.x > box.width + 1.5f || wraps && want.y > box.height + 1.5f)
                    problems.Add(new Map { ["kind"] = "text larger than its box", ["text"] = label.text, ["wants"] = want, ["box"] = new Vector2(box.width, box.height) });
                if (world.xMin < window.xMin - 1f || world.yMin < window.yMin - 1f || world.xMax > window.xMax + 1f || world.yMax > window.yMax + 1f)
                    problems.Add(new Map { ["kind"] = "outside the window", ["text"] = label.text, ["at"] = world.ToString() });
            }
            for (int i = 0; i < labels.Count; i++)
            {
                for (int k = i + 1; k < labels.Count; k++)
                {
                    Rect a = Ink(labels[i]), b = Ink(labels[k]);
                    float x = Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin), y = Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin);
                    if (x > 3f && y > 5f)
                        problems.Add(new Map { ["kind"] = "texts overlap", ["text"] = labels[i].text, ["other"] = labels[k].text, ["by"] = new Vector2(x, y) });
                }
            }
#if QA_CARDS24
            // A label swallows a space at its edge, so a date and "(hôm nay)" stood glued together in 5.3.
            foreach (Label label in labels.Where(l => l.text.StartsWith(" ", StringComparison.Ordinal) || l.text.EndsWith(" ", StringComparison.Ordinal)))
                problems.Add(new Map { ["kind"] = "a space at the edge of a label is never drawn", ["text"] = label.text });
            foreach (IGrouping<VisualElement, Label> row in labels.GroupBy(l => l.parent).Where(g => g.Count() > 1))
            {
                List<(Label Label, Rect Ink)> beside = row.Select(l => (l, Ink(l))).OrderBy(t => t.Item2.xMin).ToList();
                for (int i = 0; i + 1 < beside.Count; i++)
                {
                    (Rect left, Rect right) = (beside[i].Ink, beside[i + 1].Ink);
                    float gap = right.xMin - left.xMax, level = Mathf.Min(left.yMax, right.yMax) - Mathf.Max(left.yMin, right.yMin);
                    if (gap > -3f && gap < 2.5f && level > 0.5f * Mathf.Min(left.height, right.height))
                        problems.Add(new Map { ["kind"] = "two texts touch", ["text"] = beside[i].Label.text, ["other"] = beside[i + 1].Label.text, ["gap"] = gap });
                }
            }
#endif
            // Cards are pictures, but they may lie on a text as well: seven of them are wider than the column they were made for.
            foreach (CardCell cell in root.Query<CardCell>().ToList().Where(c => Shown(c) && ScrolledIn(c)))
                foreach (Label label in labels.Where(l => !cell.Contains(l)))
                {
                    Rect a = cell.worldBound, b = Ink(label);
                    float x = Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin), y = Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin);
                    if (x > 1f && y > 5f) problems.Add(new Map { ["kind"] = "a card lies on a text", ["text"] = label.text, ["by"] = new Vector2(x, y) });
                }
            return problems;
        }

        private static bool ScrolledIn(VisualElement element)
        {
            ScrollView list = element.GetFirstAncestorOfType<ScrollView>();
            if (list == null) return true;
            Rect port = list.contentViewport.worldBound, box = element.worldBound;
            return box.yMin >= port.yMin - 1f && box.yMax <= port.yMax + 1f;
        }

        /// <summary>Null when the font of the label can draw all of its text.</summary>
        private static string MissingLetters(Label label)
        {
            FontDefinition font = label.resolvedStyle.unityFontDefinition;
            string text = label.text.Replace("\n", "").Replace("\u200B", "");
            if (font.fontAsset != null)
                return font.fontAsset.HasCharacters(text, out uint[] missing, true, true) || missing == null || missing.Length == 0 ? null : string.Join(" ", missing.Select(c => char.ConvertFromUtf32((int)c)));
            Font plain = font.font != null ? font.font : label.resolvedStyle.unityFont;
            if (plain == null) return "no font";
            string lost = new string(text.Where(c => !plain.HasCharacter(c)).ToArray());
            return lost.Length > 0 ? lost : null;
        }

        /// <summary>Roughly where the glyphs are, because a label is often wider than its text.</summary>
        private static Rect Ink(Label label)
        {
            // Without the padding: the text of a cell that begins 40 px behind its edge touches nothing before that edge.
            Rect world = label.LocalToWorld(label.contentRect);
            Vector2 size = label.MeasureTextSize(label.text, label.contentRect.width, VisualElement.MeasureMode.AtMost, 0f, VisualElement.MeasureMode.Undefined);
            float scale = label.contentRect.width > 0f ? world.width / label.contentRect.width : 1f;
            size *= scale;
            float left = world.xMin;
            TextAnchor anchor = label.resolvedStyle.unityTextAlign;
            if (anchor == TextAnchor.UpperRight || anchor == TextAnchor.MiddleRight || anchor == TextAnchor.LowerRight) left = world.xMax - size.x;
            else if (anchor == TextAnchor.UpperCenter || anchor == TextAnchor.MiddleCenter || anchor == TextAnchor.LowerCenter) left = world.center.x - size.x * 0.5f;
            // Line spacing leaves empty room above and below the letters.
            float height = Mathf.Min(size.y, world.height) * 0.7f;
            return new Rect(left, world.center.y - height * 0.5f, size.x, height);
        }
    }
}
