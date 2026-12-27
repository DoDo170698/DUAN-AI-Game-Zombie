using System;
using GameZombie.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace GameZombie.Client
{
    /// <summary>
    /// The last group of the settings (coop-network/04-ui-spec.md section 1.1). Its rows are only there while the microphone is
    /// on, because only then may anything listen.
    /// </summary>
    internal sealed class MicrophoneSettings : VisualElement
    {
        private const int RefreshMilliseconds = 50;

        private readonly GameShell _shell;
        private readonly Action _save;
        private readonly VisualElement _rows;
        private readonly Label _privacy, _privacyMore;
        private GzSlider _threshold;
        private VisualElement _meter;
        private LevelBar _bar;
        private Label _loudness, _status;
        private GzButton _retry;
        private SteadyLoudness _steady;
        private string _loudnessShown, _statusShown;

        public MicrophoneSettings(GameShell shell, Action save)
        {
            _shell = shell;
            _save = save;
            Label title = UiKit.Text(this, "t-label", UiText.Microphone);
            title.style.marginTop = 28f;
            title.style.marginBottom = 8f;
            var mode = new GzSegment(Array.ConvertAll(UiText.MicModes, name => (name, (string)null)), (int)Now.micMode, choice =>
            {
                _shell.Settings.Edit(s => s.micMode = (MicMode)choice);
                _save();
                Fill();
            }, gap: 8f);
            mode.AddToClassList("is-short");
            mode.style.width = 508f;
            // One of the names is that of a key, and the screen where it is changed opens from here.
            UiKit.FollowKeys(mode, () =>
            {
                string[] modes = UiText.MicModes;
                int i = 0;
                mode.Query<Label>(className: "t-label").ForEach(name => name.text = modes[i++]);
            });
            FirstControl = SettingsScreen.Row(this, UiText.HearsMic, UiText.HearsMicNote, mode);
            _rows = UiKit.Block(this);
            // Always there: the player reads it before switching the microphone on.
            _privacy = UiKit.Text(this, "t-body gz-note");
            _privacy.style.marginTop = 16f;
            _privacyMore = UiKit.Text(this, "t-small is-second gz-note");
            _privacyMore.style.marginTop = 8f;
            Fill();
            schedule.Execute(Refresh).Every(RefreshMilliseconds);
        }

        public Focusable FirstControl { get; }
        private GameSettings Now => _shell.Settings.Current;

        /// <summary>What happens to the sound depends on whether the team may hear it.</summary>
        private void TellPrivacy()
        {
            _privacy.text = Now.voiceToTeam ? UiText.MicPrivacyTeam : UiText.MicPrivacy;
            _privacyMore.text = Now.voiceToTeam ? UiText.MicPrivacyTeamLine : UiText.MicPrivacyCoop;
        }

        private void Fill()
        {
            _rows.Clear();
            _threshold = null;
            _retry = null;
            _loudnessShown = _statusShown = null;
            TellPrivacy();
            if (Now.micMode == MicMode.Off) return;

            SettingsScreen.Row(_rows, UiText.TeamHears, UiText.TeamHearsNote, new GzToggle(Now.voiceToTeam, on =>
            {
                _shell.Settings.Edit(s => s.voiceToTeam = on);
                _save();
                TellPrivacy();
            }));
            string[] devices = _shell.Voice.Devices;
            var names = new string[devices.Length + 1];
            names[0] = UiText.MicDefaultDevice;
            devices.CopyTo(names, 1);
            SettingsScreen.Row(_rows, UiText.MicDevice, null, new GzChoice(names, Array.IndexOf(devices, Now.micDevice) + 1, index =>
            {
                _shell.Settings.Edit(s => s.micDevice = index == 0 ? "" : devices[index - 1]);
                _save();
            }));

            VisualElement column = SettingsScreen.Row(_rows, UiText.MicThreshold, UiText.MicThresholdNote, new VisualElement { pickingMode = PickingMode.Ignore });
            column.style.width = 480f;
            column.style.paddingTop = column.style.paddingBottom = 12f;
            _status = UiKit.Text(column, "t-small gz-note");
            _status.style.marginBottom = 8f;
            _meter = UiKit.Block(column, "gz-row");
            _meter.style.marginBottom = 4f;
            _meter.Add(_bar = new LevelBar { Mark = Now.micThreshold / 100f });
            _loudness = UiKit.Text(_meter, "t-small is-bold");
            _loudness.style.marginLeft = 12f;
            _threshold = new GzSlider(0f, 100f, 5f, Now.micThreshold, value => Mathf.RoundToInt(value).ToString(), value =>
            {
                _shell.Settings.Edit(s => s.micThreshold = Mathf.RoundToInt(value));
                _bar.Mark = value / 100f;
            }, _save);
            column.Add(_threshold);
            Refresh();
        }

        private void Refresh()
        {
            if (_threshold == null) return;
            VoiceView voice = _shell.Voice.View;
            string trouble = UiText.MicTrouble(voice.State), status = trouble ?? (voice.FellBack ? UiText.MicFellBack : "");
            if (UiKit.Changed(ref _statusShown, status))
            {
                _status.text = status;
                _status.EnableInClassList("is-danger-text", voice.Broken);
                UiKit.Show(_status, status.Length > 0);
                UiKit.Show(_meter, trouble == null);
                OfferRetry(voice.Broken);
            }
            _bar.Set(voice.Meter, voice.Heard > 0);
            string loudness = UiText.Loudness[(int)_steady.Next(VoiceScale.Step(_shell.Config.Survivor, voice.Heard), RefreshMilliseconds / 1000f)];
            if (UiKit.Changed(ref _loudnessShown, loudness)) _loudness.text = loudness;
        }

        private void OfferRetry(bool offer)
        {
            if (offer == (_retry != null)) return;
            if (offer)
            {
                _retry = UiKit.Button(_threshold.parent, UiText.MicRetry, () =>
                {
                    _shell.Voice.Retry();
                    // The list of devices may be a different one now.
                    Fill();
                    (_retry ?? (VisualElement)_threshold).Focus();
                });
                _retry.style.marginTop = 4f;
                _retry.style.alignSelf = Align.FlexStart;
                _retry.PlaceBehind(_threshold);
                return;
            }
            bool focused = _retry.focusController?.focusedElement == _retry;
            _retry.RemoveFromHierarchy();
            _retry = null;
            if (focused) _threshold.Focus();
        }

        /// <summary>The level right above the track of the slider and on the same scale: the mark stands over the middle of the knob.</summary>
        private sealed class LevelBar : VisualElement
        {
            private const float Width = 360f, Height = 12f, KnobRadius = 14f, MarkWidth = 4f;

            private readonly GzBar _bar = new GzBar(Height);
            private readonly VisualElement _mark;

            public LevelBar()
            {
                pickingMode = PickingMode.Ignore;
                style.width = Width;
                style.height = Height;
                // Border and padding of the slider below.
                style.marginLeft = 11f;
                style.flexShrink = 0f;
                Add(_bar);
                _mark = UiKit.At(UiKit.Block(this), top: 0f, width: MarkWidth);
                _mark.style.top = -5f;
                _mark.style.height = Height + 10f;
                _mark.style.backgroundColor = Palette.Warn;
            }

            public float Mark { set => _mark.style.left = Along(value) - MarkWidth * 0.5f; }

            public void Set(float level, bool heard) => _bar.Set(level > 0f ? Along(level) / Width : 0f, heard ? Palette.Text : Palette.Line);

            private static float Along(float value) => Mathf.Lerp(KnobRadius, Width - KnobRadius, value);
        }
    }

    /// <summary>One of a list that can be long: only the chosen one shows, left and right change it.</summary>
    internal sealed class GzChoice : VisualElement, IAdjustable
    {
        private readonly string[] _options;
        private readonly Action<int> _chosen;
        private readonly Label _text;
        private readonly GzIcon _back, _next;
        private int _index;

        public GzChoice(string[] options, int index, Action<int> chosen)
        {
            (_options, _index, _chosen) = (options, index, chosen);
            focusable = true;
            AddToClassList("gz-control");
            AddToClassList("gz-choice");
            VisualElement face = UiKit.Block(this, "gz-choice__face");
            _back = Side(face, -1);
            _text = UiKit.Text(face, "t-label gz-choice__text");
            _next = Side(face, 1);
            Refresh();
        }

        public void Adjust(int direction)
        {
            int index = Mathf.Clamp(_index + direction, 0, _options.Length - 1);
            if (index == _index) return;
            _index = index;
            Refresh();
            UiSoundEvent.Send(this, UiSound.Toggle);
            _chosen(index);
        }

        private GzIcon Side(VisualElement face, int direction)
        {
            VisualElement side = UiKit.Block(face, "gz-choice__side", picked: true);
            side.RegisterCallback<ClickEvent>(_ => Adjust(direction));
            var arrow = new GzIcon(Icon.Arrow, 20f);
            side.Add(arrow);
            return arrow;
        }

        private void Refresh()
        {
            _text.text = _options[_index];
            _back.Set(Icon.Arrow, _index > 0 ? Palette.Text : Palette.Fade(Palette.Line, 0.4f), angle: -90f);
            _next.Set(Icon.Arrow, _index < _options.Length - 1 ? Palette.Text : Palette.Fade(Palette.Line, 0.4f), angle: 90f);
        }
    }
}
