using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace GameZombie.Client
{
    /// <summary>Which key does what, and how the gamepad turns. Opened from the settings, and looks like them.</summary>
    internal sealed class ControlsScreen : GzScreen
    {
        private const float RowHeight = 68f;

        private readonly GameShell _shell;
        private readonly VisualElement _panel;
        private Label _news;

        public ControlsScreen(GameShell shell)
        {
            _shell = shell;
            _panel = UiKit.At(UiKit.Block(this, picked: true), top: 0f, right: 0f, bottom: 0f, width: 880f);
            _panel.style.backgroundColor = Palette.Surface;
            _panel.style.paddingLeft = _panel.style.paddingRight = 64f;
            _panel.style.paddingTop = 56f;
            _panel.style.paddingBottom = 32f;
            Fill();
        }

        public override void OnClosing() => _shell.Settings.Save();

        private void Fill()
        {
            _panel.Clear();
            FirstFocus = null;
            UiKit.Plate(_panel, "t-title", UiText.ControlSettings);
            ScrollView rows = SettingsScreen.Rows(_panel);
            // Whoever holds a gamepad does not have to pass twenty keys on the way to what is his.
            if (UiText.ForPad)
            {
                AddPad(rows);
                AddKeys(rows);
            }
            else
            {
                AddKeys(rows);
                AddPad(rows);
            }
            _news = UiKit.Text(_panel, "t-body is-warn is-wrapped");
            _news.style.minHeight = 58f;
            VisualElement buttons = UiKit.Block(_panel, "gz-row");
            buttons.style.justifyContent = Justify.SpaceBetween;
            UiKit.Button(buttons, UiText.ResetKeys, AskReset).style.width = 368f;
            UiKit.Button(buttons, UiText.Back, _shell.Menu.CloseTop, sound: UiSound.Back).style.width = 368f;
        }

        private static void Title(VisualElement rows, string title, string note)
        {
            UiKit.Text(rows, "t-label", title).style.marginTop = 12f;
            UiKit.Text(rows, "t-small is-second is-wrapped", note).style.marginBottom = 8f;
        }

        private void AddKeys(VisualElement rows)
        {
            Title(rows, UiText.KeysTitle, UiText.KeysNote);
            for (int i = 0; i < KeyMap.Count; i++)
            {
                var action = (KeyAction)i;
                var button = new GzButton("", () => _shell.Menu.Open(new KeyCapture(_shell, action, Told)), UiSound.Click);
                button.style.height = 52f;
                button.style.marginBottom = 0f;
                // The key itself, whatever the player holds right now.
                UiKit.Key(button.Face, () => UiText.KeySign(_shell.Devices.Keys[action]), 0f);
                SettingsScreen.Row(rows, UiText.ActionName(action), null, button).parent.style.minHeight = RowHeight;
                FirstFocus ??= button;
            }
        }

        private void AddPad(VisualElement rows)
        {
            Title(rows, UiText.PadTitle, UiText.PadNote);
            GameSettings now = _shell.Settings.Current;
            GzSlider speed = SettingsScreen.Row(rows, UiText.PadSpeed, null, new GzSlider(GameSettings.MinSensitivity, GameSettings.MaxSensitivity, 0.1f, now.padSensitivity,
                UiText.Decimal, value => _shell.Settings.Edit(s => s.padSensitivity = value), Save));
            FirstFocus ??= speed;
            SettingsScreen.Row(rows, UiText.PadInvert, UiText.PadInvertNote, Toggle(now.padInvertY, (s, on) => s.padInvertY = on));
            SettingsScreen.Row(rows, UiText.PadHelp, UiText.PadHelpNote, Toggle(now.aimAssist, (s, on) => s.aimAssist = on));
            SettingsScreen.Row(rows, UiText.Rumble, null, Toggle(now.rumble, (s, on) => s.rumble = on));
        }

        private GzToggle Toggle(bool on, Action<GameSettings, bool> set) => new GzToggle(on, value =>
        {
            _shell.Settings.Edit(s => set(s, value));
            Save();
        });

        private void Save()
        {
            if (!_shell.Settings.Save()) _news.text = UiText.SaveFailed;
        }

        /// <param name="other">The action that had to change places, or null.</param>
        private void Told(KeyAction action, KeyAction? other)
        {
            _news.text = other.HasValue ? UiText.KeysSwapped(action, other.Value) : UiText.KeyChanged(action);
            Save();
        }

        private void AskReset() => _shell.Menu.Open(new ConfirmDialog(UiText.ResetKeysAsk, null, UiText.Cancel, UiText.ResetYes, _shell.Menu, () =>
        {
            var fresh = new GameSettings();
            _shell.Settings.Edit(s => (s.keys, s.padSensitivity, s.padInvertY, s.aimAssist, s.rumble) = (fresh.keys, fresh.padSensitivity, fresh.padInvertY, fresh.aimAssist, fresh.rumble));
            Fill();
            Save();
            LastFocus = FirstFocus;
            FirstFocus.Focus();
        }));
    }

    /// <summary>
    /// Waits for one key or mouse button. Esc goes back without a change. It stays until that key is let go, so nothing below
    /// answers to it as well.
    /// </summary>
    internal sealed class KeyCapture : GzScreen
    {
        private readonly GameShell _shell;
        private readonly KeyAction _action;
        private readonly Action<KeyAction, KeyAction?> _done;
        private readonly Label _note;
        private readonly int _opened = Time.frameCount;
        private string _taken;

        public KeyCapture(GameShell shell, KeyAction action, Action<KeyAction, KeyAction?> done)
        {
            (_shell, _action, _done) = (shell, action, done);
            style.backgroundColor = Palette.Fade(Palette.Ink, 0.6f);
            style.alignItems = Align.Center;
            style.justifyContent = Justify.Center;
            VisualElement box = UiKit.Block(this, "gz-panel", picked: true);
            box.style.width = 760f;
            box.style.backgroundColor = Palette.Surface;
            box.style.paddingLeft = box.style.paddingRight = box.style.paddingTop = box.style.paddingBottom = 32f;
            UiKit.Text(box, "t-title is-wrapped", UiText.PressNewKey(action));
            _note = UiKit.Text(box, "t-body is-second is-wrapped", UiText.PressNewKeyNote(action));
            // Enter and the arrows go here, where they mean nothing to the interface.
            box.focusable = true;
            FirstFocus = box;
        }

        public override void OnFrame()
        {
            if (_taken != null)
            {
                if (!PlayerDevices.IsDown(_taken)) _shell.Menu.CloseTop();
                return;
            }
            // The press that opened it is still in this frame.
            if (Time.frameCount == _opened) return;
            string key = PlayerDevices.PressedKey();
            if (key != null) Take(key);
        }

        /// <summary>Also for tests, which have no keyboard.</summary>
        internal void Take(string key)
        {
            if (!KeyMap.MayBind(key))
            {
                _note.text = UiText.KeyIsTaken;
                _note.EnableInClassList("is-warn", true);
                return;
            }
            _taken = key;
            KeyMap keys = KeyMap.Parse(_shell.Settings.Current.keys);
            KeyAction? other = keys.Bind(_action, key);
            _shell.Settings.Edit(s => s.keys = keys.ToText());
            _done(_action, other);
        }
    }
}
