using GameZombie.Net;
using UnityEngine.UIElements;

namespace GameZombie.Client
{
    /// <summary>The others in the room hear the player right now, while a menu or the loading screen stands in front of the HUD.</summary>
    internal sealed class OnAirSign : VisualElement
    {
        private readonly Label _text;

        public OnAirSign()
        {
            UiKit.At(this, left: 48f, top: 24f, height: 40f);
            pickingMode = PickingMode.Ignore;
            AddToClassList("gz-panel");
            AddToClassList("gz-row");
            style.paddingLeft = 10f;
            style.paddingRight = 14f;
            var icon = new GzIcon(Icon.Mic, 24f);
            icon.Set(Icon.Mic, Palette.Action, progress: 2f / 3f);
            Add(icon);
            _text = UiKit.Text(this, "t-small is-bold");
            _text.style.marginLeft = 14f;
            Show(false);
        }

        public void Show(bool visible)
        {
            // It outlives a change of the language.
            if (visible) _text.text = UiText.OnAir;
            UiKit.Show(this, visible);
        }
    }

    /// <summary>
    /// The small button beside a person in the lists of the room. Beside somebody else it shows when he speaks and switches his
    /// voice off, on this machine only. Beside the player it shows whether he lets the others hear him, and leads to the settings.
    /// </summary>
    internal sealed class VoiceSwitch
    {
        private enum Look { None, Silent, Speaks, Off }

        private readonly GameShell _shell;
        private readonly RoomSession _room;
        private readonly int _seat;
        private readonly GzIcon _icon = new GzIcon(Icon.Mic, 26f);
        private Look _shown;

        public VoiceSwitch(GameShell shell, RoomSession room, int seat)
        {
            (_shell, _room, _seat) = (shell, room, seat);
            Button = new GzButton("", Press, UiSound.Toggle);
            Button.style.minWidth = 0f;
            Button.style.width = 60f;
            Button.style.height = 48f;
            Button.style.marginLeft = 12f;
            Button.style.marginBottom = 0f;
            Button.Face.style.paddingLeft = Button.Face.style.paddingRight = 0f;
            // The waves of the microphone need some room on the right.
            _icon.style.marginRight = 8f;
            Button.Face.Add(_icon);
        }

        public GzButton Button { get; }
        private TeamVoices Team => _shell.Rooms.Voices == null ? null : _shell.Rooms.Voices.Team;

        /// <summary>Once per frame while it can be seen.</summary>
        public void Refresh()
        {
            Look look;
            if (_seat == _room.Seat)
            {
                VoiceView own = _shell.Voice.View;
                look = !own.ToTeam && !_shell.Settings.Current.voiceToTeam || own.Broken ? Look.Off : own.Sending ? Look.Speaks : Look.Silent;
            }
            else look = Team == null ? Look.Silent : Team.IsMuted(_seat) ? Look.Off : Team.IsTalking(_seat) ? Look.Speaks : Look.Silent;
            if (look == _shown) return;
            _shown = look;
            _icon.Set(Icon.Mic, look == Look.Speaks ? Palette.Action : look == Look.Off ? Palette.Line : Palette.Text2, progress: look == Look.Speaks ? 2f / 3f : 0f, crossed: look == Look.Off);
        }

        private void Press()
        {
            if (_seat == _room.Seat) _shell.Menu.Open(new SettingsScreen(_shell, atMicrophone: true));
            else Team?.Mute(_seat, !Team.IsMuted(_seat));
            Refresh();
        }
    }
}
