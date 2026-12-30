using System.Collections.Generic;
using System.Linq;
using GameZombie.Net;
using UnityEngine;
using UnityEngine.UIElements;

namespace GameZombie.Client
{
    /// <summary>coop-network/04-ui-spec.md section 2: on the left a room of one's own, on the right the ways into another one: its code, the list of the local network, an address.</summary>
    internal sealed class CoopScreen : GzScreen
    {
        private const float QuietSeconds = 4f;
        private const int LongestAddress = 24, LongestCode = 12;

        private readonly GameShell _shell;
        private readonly RoomFinder _finder;
        private readonly RoomList _list;
        private readonly Label _searching, _emptyTitle, _emptyNote, _failed;
        private readonly GzTextField _name, _address, _code;
        private readonly GzButton _join, _joinCode;
        private readonly EntryNote _codeNote, _addressNote;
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

            VisualElement column = UiKit.At(UiKit.Block(this), left: 120f, top: 0f, width: 640f, height: 900f);
            UiKit.At(UiKit.Text(column, "t-label is-plated", UiText.YourName), left: 0f, top: 172f);
            _name = Put(column, new GzTextField(UiText.Called(shell.Settings.Current.playerName), PlayerName.MaxLength, _noName, _ => { }, KeepName), 0f, 216f, 640f);
            _name.RegisterCallback<FocusOutEvent>(_ => KeepName());
            FirstFocus = UiKit.At(UiKit.Button(column, UiText.CreateRoom, Create, "is-primary", UiSound.Start), left: 0f, top: 300f, width: 640f);
            bool online = shell.Settings.Current.roomsOnline;
            Label far = null;
            Put(column, new GzToggle(online, on =>
            {
                shell.Settings.Edit(s => s.roomsOnline = on);
                far.text = UiText.FriendsAnywhereNote(on);
            }), 0f, 392f, 126f);
            UiKit.At(UiKit.Text(column, "t-body is-plated", UiText.FriendsAnywhere), left: 144f, top: 404f);
            far = UiKit.At(UiKit.Text(column, "t-small is-second is-wrapped is-plated", UiText.FriendsAnywhereNote(online)), left: 0f, top: 460f, width: 640f);
            _failed = UiKit.At(UiKit.Text(column, "t-small is-second is-wrapped is-plated", UiText.FirewallNote), left: 0f, top: 572f, width: 640f);

            VisualElement ways = UiKit.At(UiKit.Block(this), left: 840f, top: 0f, width: 960f, height: 1000f);
            UiKit.At(UiKit.Text(ways, "t-label is-plated", UiText.JoinByCode), left: 0f, top: 172f);
            _code = Put(ways, new GzTextField("", LongestCode, UiText.CodeExample, OnCode, JoinCode), 0f, 216f, 440f);
            Narrow(UiKit.At(UiKit.Button(ways, UiText.Paste, PasteCode), left: 456f, top: 216f), 160f);
            _joinCode = Narrow(UiKit.At(UiKit.Button(ways, UiText.Join, JoinCode), left: 632f, top: 216f), 184f);
            _codeNote = new EntryNote(ways, 288f, UiText.CodeNote);

            UiKit.At(UiKit.Text(ways, "t-label is-plated", UiText.RoomsHere), left: 0f, top: 352f);
            _searching = UiKit.At(UiKit.Text(ways, "t-label is-second is-plated", UiText.Searching), top: 352f, right: 0f);
            _list = Put(ways, new RoomList(room => shell.Rooms.Join(room.Address, UiText.RoomName(room.HostName))), 0f, 400f, 960f);
            _list.style.height = 344f;
            VisualElement empty = UiKit.At(UiKit.Block(ways), left: 60f, top: 500f, width: 840f);
            _emptyTitle = UiKit.Text(empty, "t-button is-center is-wrapped", UiText.NoRooms);
            _emptyNote = UiKit.Text(empty, "t-body is-second is-center is-wrapped", UiText.NoRoomsNote);

            UiKit.At(UiKit.Text(ways, "t-label is-plated", UiText.JoinByAddress), left: 0f, top: 772f);
            _address = Put(ways, new GzTextField(shell.Settings.Current.lastAddress, LongestAddress, UiText.AddressExample, OnAddress, JoinAddress), 0f, 816f, 440f);
            _join = Narrow(UiKit.At(UiKit.Button(ways, UiText.Join, JoinAddress), left: 456f, top: 816f), 184f);
            _addressNote = new EntryNote(ways, 888f, UiText.ByAddressNote);
            // Below all ways into a room, for it holds for each of them.
            UiKit.At(UiKit.Text(ways, "t-small is-second is-plated", UiText.AddressNote), left: 0f, top: 940f);

            GzButton back = UiKit.At(UiKit.Button(this, UiText.Back, shell.Menu.CloseTop, sound: UiSound.Back), left: 120f, top: 920f, width: 280f);
            back.style.marginBottom = 0f;
            OnCode("");
            OnAddress(_address.value);
            Refresh();
            schedule.Execute(Search).Every(50);
        }

        private static T Put<T>(VisualElement parent, T element, float left, float top, float width) where T : VisualElement
        {
            parent.Add(UiKit.At(element, left: left, top: top, width: width));
            return element;
        }

        private static GzButton Narrow(GzButton button, float width)
        {
            button.style.width = button.style.minWidth = width;
            return button;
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

        private void OnCode(string text)
        {
            _joinCode.SetEnabled(!string.IsNullOrWhiteSpace(text));
            _codeNote.Say(RoomCode.IsWrong(text) ? UiText.BadCode : null);
        }

        /// <summary>For those without a keyboard as well: a gamepad cannot type.</summary>
        private void PasteCode()
        {
            if (!RoomCode.TryFind(GUIUtility.systemCopyBuffer, out string code))
            {
                _codeNote.Say(UiText.NothingToPaste);
                UiSoundEvent.Send(this, UiSound.Reject);
                return;
            }
            _code.SetValueWithoutNotify(RoomCode.Show(code));
            OnCode(code);
            _joinCode.Focus();
        }

        private void JoinCode()
        {
            if (string.IsNullOrWhiteSpace(_code.value)) return;
            if (!RoomCode.TryRead(_code.value, out string code))
            {
                _codeNote.Say(UiText.BadCode);
                UiSoundEvent.Send(this, UiSound.Reject);
                return;
            }
            KeepName();
            _shell.Settings.Save();
            _shell.Rooms.Join(code, RoomCode.Show(code));
        }

        private void OnAddress(string text)
        {
            _join.SetEnabled(!string.IsNullOrWhiteSpace(text));
            _addressNote.Say(null);
        }

        private void JoinAddress()
        {
            string address = _address.value.Trim();
            if (address.Length == 0) return;
            if (!UdpTransport.IsAddress(address))
            {
                _addressNote.Say(UiText.BadAddress);
                UiSoundEvent.Send(this, UiSound.Reject);
                return;
            }
            KeepName();
            _shell.Settings.Edit(s => s.lastAddress = address);
            _shell.Settings.Save();
            _shell.Rooms.Join(address, address);
        }

        /// <summary>The small print below a field, and in its place what is wrong with the text.</summary>
        private sealed class EntryNote
        {
            private readonly VisualElement _warn;
            private readonly Label _text;
            private readonly string _usual;

            public EntryNote(VisualElement parent, float top, string usual)
            {
                _usual = usual;
                VisualElement note = UiKit.At(UiKit.Block(parent, "gz-row is-plated"), left: 0f, top: top);
                _warn = UiKit.Text(note, "t-label is-warn", "!");
                _warn.style.marginRight = 12f;
                _text = UiKit.Text(note, "t-small is-second");
            }

            /// <param name="wrong">Null when nothing is wrong.</param>
            public void Say(string wrong)
            {
                UiKit.Show(_warn, wrong != null);
                _text.text = wrong ?? _usual;
            }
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
