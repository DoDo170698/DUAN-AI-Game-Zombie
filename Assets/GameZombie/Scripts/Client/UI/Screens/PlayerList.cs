using GameZombie.Net;
using UnityEngine;
using UnityEngine.UIElements;

namespace GameZombie.Client
{
    /// <summary>
    /// Who plays in the room, in the menu of a match. The host can ask somebody to leave; nobody else sees the buttons. A row
    /// belongs to a seat and only comes and goes, so the focus stays where it is while things change.
    /// </summary>
    internal sealed class PlayerList : VisualElement
    {
        private sealed class Row { public VisualElement Box; public Label Name, Tag, Host; public GzButton SendAway; public VoiceSwitch Voice; }

        private const float RowHeight = 56f;

        private readonly GzScreen _screen;
        private readonly RoomSession _room;
        private readonly Row[] _rows = new Row[RoomState.SeatCount];

        public PlayerList(GzScreen screen, GameShell shell, RoomSession room)
        {
            _screen = screen;
            _room = room;
            pickingMode = PickingMode.Ignore;
            Label title = UiKit.Text(this, "t-label is-plated", UiText.Players);
            title.style.alignSelf = Align.FlexStart;
            title.style.marginBottom = 8f;
            VisualElement panel = UiKit.Block(this, "gz-panel");
            for (int seat = 0; seat < _rows.Length; seat++)
            {
                Row row = _rows[seat] = new Row { Box = UiKit.Block(panel, "gz-row") };
                row.Box.style.height = RowHeight;
                row.Box.style.paddingLeft = 16f;
                row.Box.style.paddingRight = 4f;
                row.Name = UiKit.Text(row.Box, "t-body is-bold gz-name");
                row.Tag = UiKit.Text(row.Box, "t-small gz-tag");
                row.Tag.style.marginLeft = 10f;
                row.Tag.style.flexShrink = 0f;
                VisualElement gap = UiKit.Block(row.Box);
                gap.style.flexGrow = 1f;
                row.Voice = new VoiceSwitch(shell, room, seat);
                if (seat == room.Room.HostSeat)
                {
                    row.Host = UiKit.Text(row.Box, "t-small is-second", UiText.RoomHost);
                    row.Host.style.marginLeft = 10f;
                    row.Host.style.marginRight = 12f;
                    row.Host.style.flexShrink = 0f;
                }
                row.Box.Add(row.Voice.Button);
                if (seat != room.Room.HostSeat && room.IsHost) row.Box.Add(row.SendAway = SendAwayButton(shell, room, seat));
            }
            Label note = UiKit.Text(this, "t-small is-second is-plated is-wrapped", UiText.MuteNote);
            note.style.alignSelf = Align.FlexStart;
            note.style.marginTop = 8f;
        }

        /// <summary>Once per frame: who speaks.</summary>
        public void ShowVoices()
        {
            foreach (Row row in _rows) row.Voice.Refresh();
        }

        public void Refresh()
        {
            RoomState room = _room.Room;
            bool others = false;
            for (int id = 0; id < _rows.Length; id++)
            {
                Row row = _rows[id];
                RoomSeat seat = room.Seats[id];
                bool person = seat.Holder != SeatHolder.Bot;
                others |= person && id != _room.Seat;
                if (!person && row.SendAway != null) _screen.Release(row.SendAway);
                if (!person) _screen.Release(row.Voice.Button);
                UiKit.Show(row.Box, person);
                if (!person) continue;
                row.Name.text = UiText.Called(seat.Name) + (id == _room.Seat ? UiText.You : "");
                bool leaving = UiText.IsLeaving(id);
                TeamPanel.Tag(row.Tag, leaving);
                UiKit.Show(row.Tag, leaving || UiText.IsBot(id));
            }
            // Alone there is nobody to list.
            UiKit.Show(this, others);
        }

        /// <summary>For the host, beside a guest. It asks first, and the question names whoever has the seat at that moment.</summary>
        public static GzButton SendAwayButton(GameShell shell, RoomSession room, int seat)
        {
            var button = new GzButton(UiText.SendAway, () => Ask(shell, room, seat), UiSound.Click);
            button.style.minWidth = 0f;
            button.style.width = 132f;
            button.Face.style.paddingLeft = button.Face.style.paddingRight = 16f;
            button.style.height = 48f;
            button.style.marginLeft = 12f;
            button.style.marginBottom = 0f;
            return button;
        }

        private static void Ask(GameShell shell, RoomSession room, int seat)
        {
            string name = room.Room.Seats[seat].Name;
            if (name == null) return;
            string note = (room.Room.Phase == RoomPhase.Match ? UiText.BotTakesOver : "") + UiText.BackAfterwards;
            shell.Menu.Open(new ConfirmDialog(UiText.SendAwayAsk(name), note, UiText.Cancel, UiText.SendAway, shell.Menu, () => room.Host.SendAway(name)));
        }
    }
}
