using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace GameZombie.Client
{
    /// <summary>Section 4.2.</summary>
    internal sealed class SettingsScreen : GzScreen
    {
        private const float RowHeight = 84f;

        private readonly GameShell _shell;
        private readonly VisualElement _panel;
        private readonly Action<bool> _showScene;
        private Label _failed;
        private Focusable _microphone, _language;

        /// <param name="showScene">Takes the shade off the match while the brightness is set; null when no match is behind.</param>
        /// <param name="atMicrophone">Opens at its last group.</param>
        public SettingsScreen(GameShell shell, Action<bool> showScene = null, bool atMicrophone = false)
        {
            _shell = shell;
            _showScene = showScene;
            _panel = UiKit.At(UiKit.Block(this, picked: true), top: 0f, right: 0f, bottom: 0f, width: 880f);
            _panel.style.backgroundColor = Palette.Surface;
            _panel.style.paddingLeft = _panel.style.paddingRight = 64f;
            _panel.style.paddingTop = 56f;
            _panel.style.paddingBottom = 32f;
            Fill();
            if (atMicrophone) FirstFocus = _microphone;
        }

        public override void OnClosing()
        {
            _showScene?.Invoke(false);
            _shell.Settings.Save();
        }

        private void Fill()
        {
            _panel.Clear();
            GameSettings now = _shell.Settings.Current;
            VisualElement head = UiKit.Block(_panel, "gz-row");
            head.style.justifyContent = Justify.SpaceBetween;
            UiKit.Plate(head, "t-title", UiText.Settings);
            // Above the rows, so it is on the way up from where the focus begins.
            UiKit.Button(head, UiText.ControlSettings, () => _shell.Menu.Open(new ControlsScreen(_shell))).style.marginBottom = 0f;
            ScrollView rows = Rows(_panel);
            // Above all others, for whoever cannot read them. Nobody changes it by accident: the focus begins below it.
            var language = new GzSegment(Array.ConvertAll(UiText.LanguageNames, name => (name, (string)null)), (int)_shell.Language, choice =>
            {
                _shell.Speak((GameLanguage)choice);
                Fill();
                Save();
                _language.Focus();
            }, gap: 8f);
            language.style.width = 388f;
            _language = Row(rows, UiText.Language, UiText.LanguageNote, language);
            FirstFocus = Row(rows, UiText.Sensitivity, null, new GzSlider(GameSettings.MinSensitivity, GameSettings.MaxSensitivity, 0.1f,
                now.mouseSensitivity, UiText.Decimal, value => _shell.Settings.Edit(s => s.mouseSensitivity = value), Save));
            Row(rows, UiText.Volume, null, new GzSlider(0f, 100f, 5f, now.masterVolume, value => Mathf.RoundToInt(value) + "%",
                value => _shell.Settings.Edit(s => s.masterVolume = Mathf.RoundToInt(value)), () =>
                {
                    Save();
                    UiSoundEvent.Send(_panel, UiSound.VolumeTest);
                }));
            Row(rows, UiText.Speech, UiText.SpeechNote, new GzSlider(0f, 100f, 5f, now.speechVolume, value => Mathf.RoundToInt(value) + "%",
                value => _shell.Settings.Edit(s => s.speechVolume = Mathf.RoundToInt(value)), Save));
            Row(rows, UiText.MateVoices, UiText.MateVoicesNote, new GzSlider(0f, 100f, 5f, now.voiceVolume, value => Mathf.RoundToInt(value) + "%",
                value => _shell.Settings.Edit(s => s.voiceVolume = Mathf.RoundToInt(value)), Save));
            Row(rows, UiText.Subtitles, null, Toggle(now.subtitles, (s, on) => s.subtitles = on));
            Row(rows, UiText.SoundCaptions, UiText.SoundCaptionsNote, Toggle(now.soundCaptions, (s, on) => s.soundCaptions = on));
            var talk = new GzSegment(Array.ConvertAll(UiText.TeamTalks, name => (name, (string)null)), (int)now.teamTalk, choice =>
            {
                _shell.Settings.Edit(s => s.teamTalk = (TeamTalk)choice);
                Save();
            }, gap: 8f);
            // The longest name has to stand in full beside its tick.
            talk.AddToClassList("is-narrow");
            Row(rows, UiText.TeamTalk, UiText.TeamTalkNote, talk).style.width = 548f;
            Row(rows, UiText.OwnTalk, UiText.OwnTalkNote, Toggle(now.ownTalk, (s, on) => s.ownTalk = on));
            Row(rows, UiText.LongWarnings, UiText.LongWarningsNote, Toggle(now.longWarnings, (s, on) => s.longWarnings = on));
            Row(rows, UiText.ReduceFlashes, UiText.ReduceFlashesNote, Toggle(now.reduceFlashes, (s, on) => s.reduceFlashes = on));
            Row(rows, UiText.ReduceShake, UiText.ReduceShakeNote, Toggle(now.reduceCameraShake, (s, on) => s.reduceCameraShake = on));
            var tier = new GzSegment(Array.ConvertAll(UiText.Tiers, name => (name, (string)null)), (int)now.qualityTier, choice =>
            {
                _shell.Settings.Edit(s => s.qualityTier = (GraphicsTier)choice);
                Save();
            }, gap: 8f);
            tier.AddToClassList("is-narrow");
            Row(rows, UiText.GraphicsQuality, null, tier);
            Row(rows, UiText.MotionBlur, UiText.MotionBlurNote, Toggle(now.motionBlur, (s, on) => s.motionBlur = on));
            GzSlider brightness = Row(rows, UiText.Brightness, _showScene == null ? UiText.BrightnessNote : null, new GzSlider(0f, 100f, 5f, now.brightness,
                value => Mathf.RoundToInt(value).ToString(), value => _shell.Settings.Edit(s => s.brightness = Mathf.RoundToInt(value)), Save));
            // It names a key, and the player may take up a gamepad while he reads.
            if (_showScene == null && brightness.parent.Q<Label>(NoteName) is Label scene) UiKit.FollowKeys(scene, () => scene.text = UiText.BrightnessNote);
            brightness.RegisterCallback<FocusEvent>(_ => _showScene?.Invoke(true));
            brightness.RegisterCallback<BlurEvent>(_ => _showScene?.Invoke(false));
            Row(rows, UiText.Flashlight, null, Toggle(now.flashlight, (s, on) => s.flashlight = on));
            Row(rows, UiText.ReduceGore, UiText.ReduceGoreNote, Toggle(now.reduceGore, (s, on) => s.reduceGore = on));
            var microphone = new MicrophoneSettings(_shell, Save);
            // It grows and shrinks under the focus.
            microphone.RegisterCallback<GeometryChangedEvent>(_ => rows.schedule.Execute(() =>
            {
                if (focusController?.focusedElement is VisualElement focused && microphone.Contains(focused)) Reveal(rows, focused);
            }));
            rows.Add(microphone);
            _microphone = microphone.FirstControl;
            VisualElement buttons = UiKit.Block(_panel, "gz-row");
            buttons.style.justifyContent = Justify.SpaceBetween;
            GzButton reset = UiKit.Button(buttons, UiText.ResetDefaults, AskReset);
            reset.style.width = UiKit.Button(buttons, UiText.Back, _shell.Menu.CloseTop, sound: UiSound.Back).style.width = 368f;
            _failed = UiKit.Text(_panel, "t-label is-danger-text", UiText.SaveFailed);
            UiKit.Show(_failed, false);
        }

        /// <summary>The list between the title and the buttons, however long it is.</summary>
        internal static ScrollView Rows(VisualElement panel)
        {
            var rows = new ScrollView(ScrollViewMode.Vertical)
            {
                focusable = false, verticalScrollerVisibility = ScrollerVisibility.AlwaysVisible, mouseWheelScrollSize = RowHeight
            };
            rows.AddToClassList("gz-scroll");
            rows.verticalScroller.slider.focusable = false;
            // Takes what the title and the buttons leave, however long the rows are.
            rows.style.flexGrow = 1f;
            rows.style.flexBasis = 0f;
            rows.style.marginTop = 24f;
            rows.style.marginBottom = 24f;
            // The bar stands in the margin of the panel, so the rows keep their width.
            rows.style.marginRight = -40f;
            rows.contentContainer.style.paddingRight = 24f;
            rows.RegisterCallback<FocusInEvent>(e => Reveal(rows, e.target as VisualElement));
            panel.Add(rows);
            return rows;
        }

        private GzToggle Toggle(bool on, Action<GameSettings, bool> set) => new GzToggle(on, value =>
        {
            _shell.Settings.Edit(s => set(s, value));
            Save();
        });

        /// <summary>
        /// The focus of the keyboard never leaves the picture. A row comes with its title and notes, the microphone with what
        /// it does to privacy.
        /// </summary>
        private static void Reveal(ScrollView rows, VisualElement control)
        {
            // Whoever clicks sees the place already, and it must not slide away from under the pointer.
            if (Mouse.current != null && Mouse.current.leftButton.isPressed) return;
            VisualElement row = control;
            while (row != null && !row.ClassListContains("gz-setting")) row = row.parent;
            if (row != null) rows.ScrollTo(row.GetFirstAncestorOfType<MicrophoneSettings>() ?? row);
        }

        internal static T Row<T>(VisualElement parent, string title, string note, T control) where T : VisualElement
        {
            VisualElement row = UiKit.Block(parent, "gz-setting");
            VisualElement texts = UiKit.Block(row, "gz-setting__texts");
            UiKit.Text(texts, "t-button", title);
            if (note != null) UiKit.Text(texts, "t-small is-second", note).name = NoteName;
            row.Add(control);
            return control;
        }

        private const string NoteName = "note";

        private void Save() => UiKit.Show(_failed, !_shell.Settings.Save());

        private void AskReset() => _shell.Menu.Open(new ConfirmDialog(UiText.ResetAsk, UiText.ResetKeepsKeys, UiText.Cancel, UiText.ResetYes, _shell.Menu, () =>
        {
            _shell.Settings.Reset();
            Fill();
            Save();
            LastFocus = FirstFocus;
        }));
    }

    /// <summary>One question, the harmless answer first and focused. Esc means the harmless answer.</summary>
    internal sealed class ConfirmDialog : GzScreen
    {
        public ConfirmDialog(string question, string note, string stay, string go, MenuStack menu, Action confirmed, bool danger = true)
        {
            style.backgroundColor = new Color(Palette.Ink.r, Palette.Ink.g, Palette.Ink.b, 0.6f);
            style.alignItems = Align.Center;
            style.justifyContent = Justify.Center;
            VisualElement box = UiKit.Block(this, picked: true);
            box.style.width = 700f;
            box.style.backgroundColor = Palette.Surface;
            box.style.borderTopLeftRadius = box.style.borderTopRightRadius = box.style.borderBottomLeftRadius = box.style.borderBottomRightRadius = 8f;
            box.style.paddingLeft = box.style.paddingRight = box.style.paddingTop = 32f;
            box.style.paddingBottom = 16f;
            UiKit.Text(box, "t-title is-wrapped", question);
            if (note != null) UiKit.Text(box, "t-body is-second is-wrapped", note);
            VisualElement row = UiKit.Block(box, "gz-row");
            row.style.marginTop = 32f;
            row.style.justifyContent = Justify.SpaceBetween;
            FirstFocus = UiKit.Button(row, stay, menu.CloseTop, sound: UiSound.Back);
            UiKit.Button(row, go, () =>
            {
                menu.CloseTop();
                confirmed();
            }, danger ? "is-danger" : "");
        }
    }
}
