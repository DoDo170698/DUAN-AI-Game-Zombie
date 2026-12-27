using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace GameZombie.Client
{
    /// <summary>Digits reach no control of the interface, so a screen that wants them reads them itself, once a frame.</summary>
    internal static class DigitKeys
    {
        /// <returns>0 for the key 1 and so on, below zero while none of the first <paramref name="count"/> was pressed in this frame.</returns>
        public static int Pressed(int count)
        {
            Keyboard keys = Keyboard.current;
            for (int i = 0; keys != null && i < count; i++) if (keys[Key.Digit1 + i].wasPressedThisFrame || keys[Key.Numpad1 + i].wasPressedThisFrame) return i;
            return -1;
        }
    }

    /// <summary>A control that left and right change instead of moving the focus.</summary>
    internal interface IAdjustable { void Adjust(int direction); }

    /// <summary>Small builders shared by the HUD and the screens. Looks are in GameZombie.uss.</summary>
    internal static class UiKit
    {
        private const int CompactBelow = 900;
        /// <summary>In units of the panel, which is 1080 high at any size of the window.</summary>
        private const float NarrowBelow = 1700f, PanelHeight = 1080f;
        /// <summary>Of the windows for which the places of the screens are made: 16:9, and 4:3 in the rules for gz-narrow.</summary>
        private const float WideWindow = 1920f, NarrowWindow = 1440f;

        /// <summary>Prepares a document root: fonts, colours, the larger small print of low windows and the places of narrow ones.</summary>
        public static void Prepare(VisualElement root)
        {
            root.Clear();
            root.AddToClassList("gz-root");
            root.pickingMode = PickingMode.Ignore;
            Fit(root);
            // The panel scales with the window: from 1080p to 720p it keeps its size, so no layout event tells of the change.
            root.schedule.Execute(() => Fit(root)).Every(500);
        }

        /// <summary>By the panel, which may be a picture instead of the window. Until its first layout there is only the window to go by.</summary>
        internal static void Fit(VisualElement root)
        {
            Rect panel = root.layout;
            bool laidOut = panel.width > 0f && panel.height > 0f;
            root.EnableInClassList("gz-compact", (laidOut ? panel.height * root.scaledPixelsPerPoint : Screen.height) < CompactBelow);
            root.EnableInClassList("gz-narrow", (laidOut ? panel.width / panel.height : (float)Screen.width / Screen.height) * PanelHeight < NarrowBelow);
        }

        /// <summary>
        /// For a screen with places up to the right margin. In a window that is less wide than they are made for, such as 16:10, all
        /// of it becomes smaller instead of losing that side.
        /// </summary>
        /// <param name="hasNarrow">The style sheet has other places for it in gz-narrow windows.</param>
        public static void KeepWidth(VisualElement screen, bool hasNarrow = false)
        {
            float now = 1f;
            screen.style.transformOrigin = new TransformOrigin(0f, 0f);
            screen.RegisterCallback<GeometryChangedEvent>(_ =>
            {
                float window = screen.parent?.layout.width ?? 0f;
                float scale = Mathf.Min(1f, window / (hasNarrow && window < NarrowBelow ? NarrowWindow : WideWindow));
                if (!(scale > 0f) || scale == now) return;
                now = scale;
                screen.style.scale = new Scale(new Vector3(scale, scale, 1f));
                screen.style.width = screen.style.height = Length.Percent(100f / scale);
            });
        }

        /// <param name="parent">Null when it gets its place later.</param>
        public static Label Text(VisualElement parent, string classes, string text = "")
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore, enableRichText = false };
            foreach (string name in classes.Split(' ')) label.AddToClassList(name);
            parent?.Add(label);
            return label;
        }

        public static VisualElement Block(VisualElement parent, string classes = "", bool picked = false)
        {
            var block = new VisualElement { pickingMode = picked ? PickingMode.Position : PickingMode.Ignore };
            foreach (string name in classes.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)) block.AddToClassList(name);
            parent?.Add(block);
            return block;
        }

        /// <summary>Absolute position; negative values are left unset.</summary>
        public static T At<T>(T element, float left = -1f, float top = -1f, float right = -1f, float bottom = -1f, float width = -1f, float height = -1f)
            where T : VisualElement
        {
            IStyle style = element.style;
            style.position = Position.Absolute;
            if (left >= 0f) style.left = left;
            if (top >= 0f) style.top = top;
            if (right >= 0f) style.right = right;
            if (bottom >= 0f) style.bottom = bottom;
            if (width >= 0f) style.width = width;
            if (height >= 0f) style.height = height;
            return element;
        }

        /// <summary>A full-width row whose content is centred, for blocks that grow with their text.</summary>
        public static VisualElement CentredRow(VisualElement parent, float top)
        {
            VisualElement row = At(Block(parent), 0f, top, 0f);
            row.style.alignItems = Align.Center;
            return row;
        }

        public static KeySign Key(VisualElement parent, string key, float marginRight = 12f) => Key(parent, () => key, marginRight);

        /// <param name="read">What stands on it now. Null: nothing to press, only its place stays.</param>
        public static KeySign Key(VisualElement parent, Func<string> read, float marginRight = 12f)
        {
            var sign = new KeySign(read);
            sign.style.marginRight = marginRight;
            parent.Add(sign);
            return sign;
        }

        /// <summary>The blue enamel house number plate.</summary>
        public static Label Plate(VisualElement parent, string classes, string text = "")
        {
            VisualElement inner = Block(Block(parent, "gz-plate"), "gz-plate__inner");
            return Text(inner, classes, text);
        }

        public static GzButton Button(VisualElement parent, string text, Action clicked, string classes = "", UiSound sound = UiSound.Click)
        {
            var button = new GzButton(text, clicked, sound);
            if (classes.Length > 0) button.AddToClassList(classes);
            parent.Add(button);
            return button;
        }

        public static void Show(VisualElement element, bool visible)
        {
            DisplayStyle wanted = visible ? DisplayStyle.Flex : DisplayStyle.None;
            if (element.style.display != wanted) element.style.display = wanted;
        }

        /// <summary>Text and layout are only touched when what they show has changed.</summary>
        public static bool Changed<T>(ref T shown, T now) where T : IEquatable<T>
        {
            if (shown != null && shown.Equals(now)) return false;
            shown = now;
            return true;
        }

        /// <summary>The two key columns of section 6.2.</summary>
        public static VisualElement Controls(VisualElement parent)
        {
            VisualElement grid = Block(parent, "gz-panel");
            grid.style.flexDirection = FlexDirection.Row;
            grid.style.flexWrap = Wrap.Wrap;
            grid.style.width = 760f;
            grid.style.paddingTop = grid.style.paddingLeft = grid.style.paddingRight = 20f;
            grid.style.paddingBottom = 8f;
            FollowKeys(grid, () =>
            {
                grid.Clear();
                foreach ((string key, string does) in UiText.Controls)
                {
                    VisualElement cell = Block(grid, "gz-row");
                    // Two columns, but a long line takes a row of its own.
                    cell.style.minWidth = 360f;
                    cell.style.marginBottom = 12f;
                    Key(cell, key);
                    Text(cell, "t-small", does);
                }
            });
            return grid;
        }

        /// <summary>Does it now, and again whenever the keys of the player have other names, for as long as the element is on a panel.</summary>
        public static void FollowKeys(VisualElement element, Action refresh)
        {
            int shown = UiText.KeysVersion;
            refresh();
            void Again()
            {
                if (Changed(ref shown, UiText.KeysVersion)) refresh();
            }
            element.RegisterCallback<AttachToPanelEvent>(_ =>
            {
                UiText.KeysChanged += Again;
                Again();
            });
            element.RegisterCallback<DetachFromPanelEvent>(_ => UiText.KeysChanged -= Again);
        }
    }

    /// <summary>
    /// What stands on a key or a button, with a frame around it. The arrows, the cross of a gamepad and the shapes of a PlayStation one are
    /// drawn: no font here has them.
    /// </summary>
    internal sealed class KeySign : VisualElement
    {
        private const float Drawn = 22f;
        private static readonly Vector2[] Ways = { Vector2.down, Vector2.up, Vector2.left, Vector2.right };

        private readonly Func<string> _read;
        private readonly Label _text;
        private char _drawn;

        public KeySign(Func<string> read)
        {
            _read = read;
            pickingMode = PickingMode.Ignore;
            AddToClassList("gz-key");
            _text = UiKit.Text(this, "is-bold");
            generateVisualContent += Draw;
            UiKit.FollowKeys(this, Refresh);
        }

        public string Sign { get; private set; }

        public void Refresh()
        {
            string now = _read();
            if (now == Sign && now != null) return;
            Sign = now;
            style.visibility = now == null ? Visibility.Hidden : Visibility.Visible;
            _drawn = now != null && now.Length == 1 && IsDrawn(now[0]) ? now[0] : '\0';
            _text.text = _drawn == '\0' ? now ?? "" : "";
            MarkDirtyRepaint();
        }

        private static bool IsDrawn(char sign) => sign >= UiText.ArrowSign && sign < UiText.ArrowSign + Ways.Length || sign >= UiText.CrossSign && sign < UiText.ShapeSign + 4;

        private void Draw(MeshGenerationContext context)
        {
            if (_drawn == '\0') return;
            Vector2 center = contentRect.center;
            float half = Mathf.Min(Drawn, contentRect.height * 0.75f) * 0.5f, arm = half / 3f;
            Color ink = _text.resolvedStyle.color;
            Painter2D p = context.painter2D;
            if (_drawn >= UiText.ShapeSign)
            {
                Shape(p, _drawn - UiText.ShapeSign, center, half, ink);
                return;
            }
            bool cross = _drawn >= UiText.CrossSign;
            Vector2 way = Ways[_drawn - (cross ? UiText.CrossSign : UiText.ArrowSign)], side = new Vector2(way.y, way.x);
            if (cross)
            {
                // All of it, and on top the arm that is meant.
                Bar(p, center, way * half, side * arm, -1f, 1f, Palette.Fade(ink, 0.4f));
                Bar(p, center, side * half, way * arm, -1f, 1f, Palette.Fade(ink, 0.4f));
                Bar(p, center, way * half, side * arm, 1f / 3f, 1f, ink);
                return;
            }
            Bar(p, center, way * half, side * (arm * 0.5f), -1f, 0.2f, ink);
            p.fillColor = ink;
            p.BeginPath();
            p.MoveTo(center + way * half);
            p.LineTo(center + side * (half * 0.7f));
            p.LineTo(center - side * (half * 0.7f));
            p.ClosePath();
            p.Fill();
        }

        /// <summary>Cross, circle, square, triangle, all of them equally heavy to the eye.</summary>
        private static void Shape(Painter2D p, int shape, Vector2 center, float half, Color ink)
        {
            p.strokeColor = ink;
            p.lineWidth = half * 0.24f;
            p.lineJoin = LineJoin.Miter;
            p.BeginPath();
            if (shape == 0)
            {
                float arm = half * 0.78f;
                p.MoveTo(center + new Vector2(-arm, -arm));
                p.LineTo(center + new Vector2(arm, arm));
                p.MoveTo(center + new Vector2(arm, -arm));
                p.LineTo(center + new Vector2(-arm, arm));
            }
            else if (shape == 1) p.Arc(center, half * 0.88f, 0f, 360f);
            else
            {
                // The corners lie on a circle; the triangle stands a little lower, or it seems to hang.
                int corners = shape == 2 ? 4 : 3;
                float reach = half * (shape == 2 ? 1.08f : 1.06f);
                Vector2 middle = shape == 2 ? center : center + new Vector2(0f, half * 0.2f);
                for (int i = 0; i < corners; i++)
                {
                    float angle = (i * 360f / corners - (shape == 2 ? 45f : 90f)) * Mathf.Deg2Rad;
                    Vector2 at = middle + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * reach;
                    if (i == 0) p.MoveTo(at);
                    else p.LineTo(at);
                }
            }
            if (shape != 0) p.ClosePath();
            p.Stroke();
        }

        private static void Bar(Painter2D p, Vector2 center, Vector2 along, Vector2 across, float from, float to, Color color)
        {
            p.fillColor = color;
            p.BeginPath();
            p.MoveTo(center + along * from + across);
            p.LineTo(center + along * to + across);
            p.LineTo(center + along * to - across);
            p.LineTo(center + along * from - across);
            p.ClosePath();
            p.Fill();
        }
    }

    /// <summary>What the interface asks the audio to play.</summary>
    internal enum UiSound { None, Hover, Click, Back, Toggle, Start, VolumeTest, Reject, Notice, Danger, Objective, Tick }

    /// <summary>Bubbles from a control up to the shell, which owns the sounds.</summary>
    internal sealed class UiSoundEvent : EventBase<UiSoundEvent>
    {
        public UiSound Sound { get; private set; }

        public static void Send(VisualElement from, UiSound sound)
        {
            if (from.panel == null || sound == UiSound.None) return;
            using UiSoundEvent e = GetPooled();
            e.Sound = sound;
            e.bubbles = true;
            e.target = from;
            from.SendEvent(e);
        }
    }

    internal sealed class GzButton : Button
    {
        private readonly Label _title;
        public string Title { get => _title.text; set => _title.text = value; }
        /// <summary>For something beside the title.</summary>
        public VisualElement Face { get; }

        public GzButton(string text, Action clicked, UiSound sound)
        {
            AddToClassList("gz-control");
            AddToClassList("gz-button");
            Face = UiKit.Block(this, "gz-button__face");
            var mark = new GzIcon(Icon.Arrow, 20f);
            mark.Set(Icon.Arrow, Palette.Ink, angle: 90f);
            mark.AddToClassList("gz-button__mark");
            Face.Add(mark);
            _title = UiKit.Text(Face, "t-button", text);
            this.clicked += () =>
            {
                UiSoundEvent.Send(this, sound);
                clicked();
            };
        }
    }

    /// <summary>Choose one of a few. One stop for the focus; left and right change the choice.</summary>
    internal sealed class GzSegment : VisualElement, IAdjustable
    {
        private readonly List<VisualElement> _cells = new List<VisualElement>();
        private readonly Action<int> _chosen;
        private int _index;

        public GzSegment((string Title, string Detail)[] options, int index, Action<int> chosen, float gap = 16f)
        {
            _chosen = chosen;
            _index = index;
            focusable = true;
            AddToClassList("gz-control");
            AddToClassList("gz-segment");
            for (int i = 0; i < options.Length; i++)
            {
                int choice = i;
                VisualElement cell = UiKit.Block(this, "gz-segment__cell", picked: true);
                if (i > 0) cell.style.marginLeft = gap;
                VisualElement title = UiKit.Block(cell, "gz-row");
                var tick = new TickMark();
                title.Add(tick);
                _cells.Add(cell);
                UiKit.Text(title, "t-label", options[i].Title);
                if (options[i].Detail != null) UiKit.Text(cell, "t-small", options[i].Detail);
                cell.RegisterCallback<ClickEvent>(_ => Choose(choice));
            }
            Refresh();
        }

        public void Adjust(int direction) => Choose(Mathf.Clamp(_index + direction, 0, _cells.Count - 1));

        /// <summary>Asked before a choice is made. True leaves everything as it is.</summary>
        public Func<int, bool> Refuses { get; set; }

        private void Choose(int index)
        {
            if (index == _index || Refuses != null && Refuses(index)) return;
            _index = index;
            Refresh();
            UiSoundEvent.Send(this, UiSound.Toggle);
            _chosen(index);
        }

        private void Refresh()
        {
            for (int i = 0; i < _cells.Count; i++)
            {
                _cells[i].EnableInClassList("is-on", i == _index);
                UiKit.Show(_cells[i].Q<TickMark>(), i == _index);
            }
        }

        private sealed class TickMark : VisualElement
        {
            public TickMark()
            {
                AddToClassList("gz-tick");
                pickingMode = PickingMode.Ignore;
                generateVisualContent += context =>
                {
                    float unit = contentRect.width / 22f;
                    Painter2D p = context.painter2D;
                    p.strokeColor = Palette.Ink;
                    p.lineWidth = 3f * unit;
                    p.BeginPath();
                    p.MoveTo(new Vector2(3f, 12f) * unit);
                    p.LineTo(new Vector2(9f, 18f) * unit);
                    p.LineTo(new Vector2(20f, 5f) * unit);
                    p.Stroke();
                };
            }
        }
    }

    internal sealed class GzToggle : VisualElement, IAdjustable
    {
        private readonly Label _text;
        private readonly Action<bool> _changed;
        private bool _on;

        public GzToggle(bool on, Action<bool> changed)
        {
            _on = on;
            _changed = changed;
            focusable = true;
            AddToClassList("gz-control");
            AddToClassList("gz-toggle");
            VisualElement face = UiKit.Block(this, "gz-toggle__face");
            UiKit.Block(face, "gz-toggle__knob");
            _text = UiKit.Text(face, "t-small is-bold");
            RegisterCallback<ClickEvent>(_ => Set(!_on));
            RegisterCallback<NavigationSubmitEvent>(_ => Set(!_on));
            Refresh();
        }

        public void Adjust(int direction) => Set(direction > 0);

        private void Set(bool on)
        {
            if (on == _on) return;
            _on = on;
            Refresh();
            UiSoundEvent.Send(this, UiSound.Toggle);
            _changed(on);
        }

        private void Refresh()
        {
            EnableInClassList("is-on", _on);
            _text.text = _on ? UiText.On : UiText.Off;
        }
    }

    /// <summary>One line to type into. Enter does what the button beside it does.</summary>
    internal sealed class GzTextField : TextField
    {
        public GzTextField(string value, int maxLength, string example, Action<string> changed, Action entered)
        {
            AddToClassList("gz-control");
            AddToClassList("gz-field");
            this.maxLength = maxLength;
            textEdition.placeholder = example;
            SetValueWithoutNotify(value);
            if (this.Q<TextElement>() is TextElement text) text.enableRichText = false;
            this.RegisterValueChangedCallback(e => changed(e.newValue));
            RegisterCallback<KeyDownEvent>(e =>
            {
                if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter) entered?.Invoke();
            }, TrickleDown.TrickleDown);
            // The space bar is a letter here, not a button press.
            RegisterCallback<NavigationSubmitEvent>(e => e.StopPropagation(), TrickleDown.TrickleDown);
        }
    }

    /// <summary>Reports every step while dragging and once more, as released, when the value is final.</summary>
    internal sealed class GzSlider : VisualElement, IAdjustable
    {
        private const float TrackWidth = 360f, KnobSize = 28f;

        private readonly float _min, _max, _step;
        private readonly Func<float, string> _format;
        private readonly Action<float> _changed;
        private readonly Action _released;
        private readonly VisualElement _track, _fill, _knob;
        private readonly Label _text;
        private float _value;

        public GzSlider(float min, float max, float step, float value, Func<float, string> format, Action<float> changed, Action released)
        {
            (_min, _max, _step, _value, _format, _changed, _released) = (min, max, step, value, format, changed, released);
            focusable = true;
            AddToClassList("gz-control");
            AddToClassList("gz-slider");
            _track = UiKit.Block(this, "gz-slider__track", picked: true);
            UiKit.Block(_track, "gz-slider__rail");
            _fill = UiKit.Block(_track, "gz-slider__fill");
            _knob = UiKit.Block(_track, "gz-slider__knob");
            _text = UiKit.Text(this, "t-small is-bold gz-slider__value");
            _track.RegisterCallback<PointerDownEvent>(e =>
            {
                _track.CapturePointer(e.pointerId);
                Drag(e.localPosition.x);
            });
            _track.RegisterCallback<PointerMoveEvent>(e =>
            {
                if (_track.HasPointerCapture(e.pointerId)) Drag(e.localPosition.x);
            });
            _track.RegisterCallback<PointerUpEvent>(e =>
            {
                if (!_track.HasPointerCapture(e.pointerId)) return;
                _track.ReleasePointer(e.pointerId);
                _released();
            });
            Refresh();
        }

        public void Adjust(int direction)
        {
            if (Set(_value + direction * _step)) _released();
        }

        private void Drag(float x) => Set(Mathf.Lerp(_min, _max, Mathf.InverseLerp(KnobSize * 0.5f, TrackWidth - KnobSize * 0.5f, x)));

        private bool Set(float value)
        {
            value = Mathf.Clamp(Mathf.Round(value / _step) * _step, _min, _max);
            if (Mathf.Abs(value - _value) < _step * 0.5f) return false;
            _value = value;
            Refresh();
            _changed(value);
            return true;
        }

        private void Refresh()
        {
            float left = Mathf.InverseLerp(_min, _max, _value) * (TrackWidth - KnobSize);
            _knob.style.left = left;
            _fill.style.width = left + KnobSize * 0.5f;
            _text.text = _format(_value);
        }
    }

    /// <summary>A bar with an optional trail behind a falling value and an optional mark.</summary>
    internal sealed class GzBar : VisualElement
    {
        private const float TrailSeconds = 0.4f;

        private float _value, _trail, _mark = -1f;
        private Color _color = Palette.Text;

        public GzBar(float height)
        {
            style.height = height;
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
        }

        public void Set(float value, Color color, float dt = 0f, float mark = -1f)
        {
            value = Mathf.Clamp01(value);
            float trail = dt > 0f ? Mathf.Max(value, _trail - dt / TrailSeconds) : value;
            if (Mathf.Abs(value - _value) < 0.0005f && Mathf.Abs(trail - _trail) < 0.0005f && color == _color && mark == _mark) return;
            (_value, _trail, _color, _mark) = (value, trail, color, mark);
            MarkDirtyRepaint();
        }

        private void Draw(MeshGenerationContext context)
        {
            Painter2D p = context.painter2D;
            Fill(p, 0f, 1f, Palette.Fade(Palette.Line, 0.35f));
            if (_trail > _value) Fill(p, _value, _trail, Palette.Text2);
            Fill(p, 0f, _value, _color);
            if (_mark > 0f) Fill(p, _mark - 0.004f, _mark + 0.004f, Palette.Ink);
        }

        private void Fill(Painter2D p, float from, float to, Color color)
        {
            if (to <= from) return;
            Rect r = contentRect;
            p.fillColor = color;
            p.BeginPath();
            p.MoveTo(new Vector2(r.width * from, 0f));
            p.LineTo(new Vector2(r.width * to, 0f));
            p.LineTo(new Vector2(r.width * to, r.height));
            p.LineTo(new Vector2(r.width * from, r.height));
            p.ClosePath();
            p.Fill();
        }
    }
}
