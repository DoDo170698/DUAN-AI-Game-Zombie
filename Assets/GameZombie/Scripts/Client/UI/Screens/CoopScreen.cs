using System.Collections.Generic;
using System.Linq;
using GameZombie.Net;
using UnityEngine;
using UnityEngine.UIElements;

namespace GameZombie.Client
{
    /// <summary>coop-network/04-ui-spec.md section 2: open a room, pick one from the local network, or type an address.</summary>
    internal sealed class CoopScreen : GzScreen
    {
        private const float QuietSeconds = 4f;
        private const int LongestAddress = 24;

        private readonly GameShell _shell;
        private readonly RoomFinder _finder;
        private readonly RoomList _list;
        private readonly Label _searching, _emptyTitle, _emptyNote, _failed, _addressNote;
        private readonly GzTextField _name, _address;
        private readonly GzButton _join;
        private readonly VisualElement _warn;
        /// <summary>In the language this screen was made in: another one takes its place after the language has changed.</summary>
        private readonly string _noName = UiText.NoName;
        private float _searched;

        public CoopScreen(GameShell shell)
        {
            _shell = shell;
            Again = () => new CoopScreen(shell);
            _finder = new RoomFinder(shell.Rooms.RulesHash, shell.Rooms.Port, broadcasts: !shell.Automated);
            UiKit.KeepWidth(this);
            style.backgroundColor = Palette.Ink;
            if (shell.MenuBackdrop != null) Add(new Backdrop(shell.MenuBackdrop, column: false, still: true));
            UiKit.Plate(UiKit.At(UiKit.Block(this), left: 120f, top: 72f), "t-title", UiText.CoopTitle);

            UiKit.At(UiKit.Text(this, "t-label is-plated", UiText.RoomsHere), left: 840f, top: 180f);
            _searching = UiKit.At(UiKit.Text(this, "t-label is-second is-plated", UiText.Searching), top: 180f, right: 120f);
            _list = UiKit.At(new RoomList(room => shell.Rooms.Join(room.Address, UiText.RoomName(room.HostName))), left: 840f, top: 232f, width: 960f, height: 600f);
            Add(_list);
            VisualElement empty = UiKit.At(UiKit.Block(this), left: 900f, top: 460f, width: 840f);
            _emptyTitle = UiKit.Text(empty, "t-button is-center is-wrapped", UiText.NoRooms);
            _emptyNote = UiKit.Text(empty, "t-body is-second is-center is-wrapped", UiText.NoRoomsNote);

            // Below both ways into a room, for it holds for both.
            UiKit.At(UiKit.Text(this, "t-small is-second is-plated", UiText.AddressNote), left: 840f, top: 852f);

            VisualElement column = UiKit.At(UiKit.Block(this), left: 120f, top: 0f, width: 640f, height: 1000f);
            UiKit.At(UiKit.Text(column, "t-label is-plated", UiText.YourName), left: 0f, top: 172f);
            _name = Put(column, new GzTextField(UiText.Called(shell.Settings.Current.playerName), PlayerName.MaxLength, _noName, _ => { }, KeepName), 0f, 216f, 640f);
            _name.RegisterCallback<FocusOutEvent>(_ => KeepName());
            FirstFocus = UiKit.At(UiKit.Button(column, UiText.CreateRoom, Create, "is-primary", UiSound.Start), left: 0f, top: 300f, width: 640f);
            _failed = UiKit.At(UiKit.Text(column, "t-small is-second is-wrapped is-plated", UiText.FirewallNote), left: 0f, top: 388f, width: 640f);

            UiKit.At(UiKit.Text(column, "t-label is-plated", UiText.JoinByAddress), left: 0f, top: 512f);
            _address = Put(column, new GzTextField(shell.Settings.Current.lastAddress, LongestAddress, UiText.AddressExample, OnAddress, JoinAddress), 0f, 556f, 440f);
            _join = UiKit.At(UiKit.Button(column, UiText.Join, JoinAddress), left: 456f, top: 556f, width: 184f);
            _join.style.minWidth = 184f;
            VisualElement note = UiKit.At(UiKit.Block(column, "gz-row is-plated"), left: 0f, top: 632f, width: 640f);
            _warn = UiKit.Text(note, "t-title is-warn", "!");
            _warn.style.marginRight = 12f;
            _addressNote = UiKit.Text(note, "t-small is-second is-wrapped", "");
            _addressNote.style.flexShrink = 1f;
            GzButton back = UiKit.At(UiKit.Button(column, UiText.Back, shell.Menu.CloseTop, sound: UiSound.Back), left: 0f, top: 920f, width: 280f);
            back.style.marginBottom = 0f;
            OnAddress(_address.value);
            Refresh();
            schedule.Execute(Search).Every(50);
        }

        private static T Put<T>(VisualElement parent, T element, float left, float top, float width) where T : VisualElement
        {
            parent.Add(UiKit.At(element, left: left, top: top, width: width));
            return element;
        }

        public override bool TabLeavesLists => true;
        public override bool OnMove(int direction) => focusController?.focusedElement == _list && _list.Select(direction);

        public override void OnClosing()
        {
            _finder.Dispose();
            KeepName();
            _shell.Settings.Save();
        }

        private void Search(TimerState time)
        {
            // Behind another panel the list is not worth a packet.
            if (_shell.Menu.Top != this) return;
            float dt = time.deltaTime / 1000f;
            _searched += dt;
            if (_finder.Update(dt)) _list.Show(_finder.Rooms);
            Refresh();
        }

        private void Refresh()
        {
            bool found = _finder.Rooms.Count > 0, quiet = _searched > QuietSeconds;
            // One click only chooses a room, and the button beside the address does not belong to the list.
            UiKit.Show(_searching, found || !quiet);
            _searching.text = found ? UiText.HowToJoin : UiText.Searching;
            UiKit.Show(_emptyTitle.parent, !found && (quiet || _finder.NoNetwork));
            _emptyTitle.text = _finder.NoNetwork ? UiText.NoNetwork : UiText.NoRooms;
            UiKit.Show(_emptyNote, !_finder.NoNetwork);
        }

        private void KeepName()
        {
            string clean = PlayerName.Clean(_name.value);
            // Whoever leaves "Player" there has given no name, and the others read that in their own language.
            if (clean == _noName) clean = PlayerName.Default;
            _name.SetValueWithoutNotify(clean == PlayerName.Default ? _noName : clean);
            if (clean != _shell.Settings.Current.playerName) _shell.Settings.Edit(s => s.playerName = clean);
        }

        private void Create()
        {
            KeepName();
            _shell.Settings.Save();
            if (_shell.Rooms.Create()) return;
            _failed.text = UiText.CannotCreate;
            _failed.RemoveFromClassList("is-second");
            _failed.AddToClassList("is-warn");
        }

        private void OnAddress(string text)
        {
            _join.SetEnabled(!string.IsNullOrWhiteSpace(text));
            Note(wrong: false);
        }

        private void Note(bool wrong)
        {
            UiKit.Show(_warn, wrong);
            _addressNote.text = wrong ? UiText.BadAddress : UiText.OtherNetworkNote(_shell.Rooms.Port);
        }

        private void JoinAddress()
        {
            string address = _address.value.Trim();
            if (address.Length == 0) return;
            if (!UdpTransport.IsAddress(address))
            {
                Note(wrong: true);
                UiSoundEvent.Send(this, UiSound.Reject);
                return;
            }
            KeepName();
            _shell.Settings.Edit(s => s.lastAddress = address);
            _shell.Settings.Save();
            _shell.Rooms.Join(address, address);
        }

        /// <summary>One stop for the focus. Up and down choose, Enter and a double click join.</summary>
        private sealed class RoomList : VisualElement
        {
            private readonly System.Action<FoundRoom> _join;
            private readonly ScrollView _scroll = new ScrollView(ScrollViewMode.Vertical);
            private readonly List<(FoundRoom Room, VisualElement Row)> _rows = new List<(FoundRoom, VisualElement)>();
            private FoundRoom _chosen;

            public RoomList(System.Action<FoundRoom> join)
            {
                _join = join;
                focusable = true;
                AddToClassList("gz-control");
                AddToClassList("gz-list");
                _scroll.AddToClassList("gz-credits");
                _scroll.focusable = _scroll.verticalScroller.slider.focusable = false;
                _scroll.StretchToParentSize();
                Add(_scroll);
                RegisterCallback<NavigationSubmitEvent>(_ => Join());
                RegisterCallback<FocusEvent>(_ => Refresh());
                RegisterCallback<BlurEvent>(_ => Refresh());
            }

            public void Show(IReadOnlyList<FoundRoom> rooms)
            {
                if (!rooms.Contains(_chosen)) _chosen = null;
                _rows.Clear();
                _scroll.Clear();
                foreach (FoundRoom room in rooms)
                {
                    bool open = !room.Full && !room.OtherVersion;
                    string colour = open ? "" : " is-line";
                    VisualElement row = UiKit.Block(_scroll, "gz-row gz-list__row", picked: true);
                    Label name = UiKit.Text(row, "t-button gz-name" + colour, UiText.RoomName(room.HostName));
                    name.style.width = 540f;
                    UiKit.Text(row, "t-number" + colour, UiText.PeopleCount(room.People)).style.width = 100f;
                    UiKit.Text(row, "t-body" + (open ? " is-second" : colour),
                        room.OtherVersion ? UiText.OtherVersion : room.Full ? UiText.RoomFull : room.Fighting ? UiText.RoomFighting : UiText.RoomWaiting);
                    row.RegisterCallback<ClickEvent>(e =>
                    {
                        _chosen = room;
                        Refresh();
                        if (e.clickCount == 2) Join();
                    });
                    _rows.Add((room, row));
                }
                Refresh();
            }

            public bool Select(int direction)
            {
                int index = _rows.FindIndex(row => row.Room == _chosen) + direction;
                // From the ends of the list the arrows go on to the next control.
                if (index < 0 || index >= _rows.Count) return false;
                _chosen = _rows[index].Room;
                _scroll.ScrollTo(_rows[index].Row);
                Refresh();
                UiSoundEvent.Send(this, UiSound.Hover);
                return true;
            }

            private void Refresh()
            {
                bool focused = focusController?.focusedElement == this;
                if (focused && _chosen == null && _rows.Count > 0) _chosen = _rows[0].Room;
                foreach ((FoundRoom room, VisualElement row) in _rows) row.EnableInClassList("is-on", room == _chosen);
            }

            private void Join()
            {
                if (_chosen == null) return;
                if (_chosen.Full || _chosen.OtherVersion)
                {
                    UiSoundEvent.Send(this, UiSound.Reject);
                    return;
                }
                UiSoundEvent.Send(this, UiSound.Click);
                _join(_chosen);
            }
        }
    }
}
