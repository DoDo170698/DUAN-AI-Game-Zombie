using GameZombie.Net;
using UnityEngine;
using UnityEngine.UIElements;

namespace GameZombie.Client
{
    /// <summary>Section 4.3. With other players the match goes on behind it (coop-network/04-ui-spec.md section 4).</summary>
    internal sealed class PauseScreen : GzScreen
    {
        /// <summary>Null when the match is played alone.</summary>
        private readonly RoomSession _room;
        private readonly Label _goesOn;
        private readonly PlayerList _players;
        private readonly Color _shade;

        /// <param name="why">Said when it has opened by itself. In a room something else stands there.</param>
        public PauseScreen(GameShell shell, string why = null)
        {
            Again = () => new PauseScreen(shell);
            RoomSession room = _room = shell.Rooms.Session;
            _shade = Palette.Fade(Palette.Ink, room == null ? 0.72f : 0.55f);
            ShowScene(false);
            VisualElement column = UiKit.At(UiKit.Block(this), left: 120f, top: 180f, width: 480f);
            UiKit.Plate(column, "t-title", room == null ? UiText.Paused : UiText.SharedMenu);
            if (room != null || why != null) _goesOn = UiKit.At(UiKit.Text(column, "t-body is-warn is-plated", why ?? ""), left: 0f, top: 78f);
            VisualElement buttons = UiKit.Block(column);
            buttons.style.marginTop = 48f;
            FirstFocus = UiKit.Button(buttons, UiText.Resume, shell.Menu.CloseTop, "is-primary");
            UiKit.Button(buttons, UiText.Settings, () => shell.Menu.Open(new SettingsScreen(shell, clear => shell.Menu.Find<PauseScreen>()?.ShowScene(clear))));
            bool run = room == null && shell.Run.Carry != null;
            (string leave, string ask, string note) = run ? (UiText.LeaveRun, UiText.LeaveRunAsk, shell.PlaysDaily ? shell.Daily.Practice ? UiText.LeavePracticeNote : UiText.LeaveDailyNote : shell.Run.Kept(out _) != null ? UiText.LeaveRunKept : UiText.LeaveRunLost) : room == null ? (UiText.Abandon, UiText.AbandonAsk, UiText.AbandonNote)
                : (UiText.LeaveMatch, UiText.LeaveMatchAsk, UiText.LeaveMatchNote);
            UiKit.Button(buttons, leave, () =>
            {
                // Others may have come or gone since the menu was opened.
                if (room != null && room.IsHost) (leave, ask, note) = room.Host.Heir is string heir ? (UiText.LeaveMatch, UiText.LeaveMatchAsk, UiText.LeavesMatchTo(heir, room.Room.Run.Exists)) : (UiText.EndMatch, UiText.EndMatchAsk, UiText.EndMatchNote);
                shell.Menu.Open(new ConfirmDialog(ask, note, UiText.Stay, leave, shell.Menu, shell.AbandonMatch));
            }, "is-danger");
            VisualElement keys = UiKit.Controls(this);
            UiKit.At(keys, right: 80f, top: 180f);
            if (room == null) return;
            Add(_players = UiKit.At(new PlayerList(this, shell, room), left: 120f, top: 560f, width: 480f));
            room.Changed += Refresh;
            Refresh();
        }

        /// <param name="clear">Without the shade.</param>
        private void ShowScene(bool clear) => style.backgroundColor = clear ? Color.clear : _shade;

        public override void OnClosing()
        {
            if (_room != null) _room.Changed -= Refresh;
        }

        public override void OnFrame() => _players?.ShowVoices();

        private void Refresh()
        {
            RoomSeat own = _room.Room.Seats[_room.Seat];
            _goesOn.text = own.Holder == SeatHolder.Idle ? UiText.BotBehindMenu : own.Leaving ? UiText.BotSoonBehindMenu : UiText.MatchGoesOn;
            _players.Refresh();
        }
    }
}
