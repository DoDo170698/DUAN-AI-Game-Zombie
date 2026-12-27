using System.Linq;
using GameZombie.Net;
using GameZombie.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace GameZombie.Client
{
    /// <summary>coop-network/04-ui-spec.md section 3: the six seats, and on the right what the player decides.</summary>
    internal sealed class LobbyScreen : GzScreen
    {
        private const float NewsSeconds = 4f, CopiedSeconds = 2f, BetweenNotes = 10f;
        private const string Note = "t-small is-second is-plated";

        /// <summary>By seat, for the host. The rows are made anew whenever something changes; these stay the same, and with them the focus.</summary>
        private readonly GzButton[] _sendAway = new GzButton[RoomState.SeatCount];
        private readonly VoiceSwitch[] _voices = new VoiceSwitch[RoomState.SeatCount];
        private readonly GameShell _shell;
        private readonly RoomSession _room;
        private readonly VisualElement _rows;
        private readonly Label _title, _news, _above;
        private readonly GzButton _go, _copy;
        private readonly NightPart _night;
        private IVisualElementScheduledItem _newsEnd;

        public LobbyScreen(GameShell shell)
        {
            _shell = shell;
            _room = shell.Rooms.Session;
            Again = () => new LobbyScreen(shell);
            UiKit.KeepWidth(this);
            style.backgroundColor = Palette.Ink;
            if (shell.MenuBackdrop != null) Add(new Backdrop(shell.MenuBackdrop, column: false, still: true));
            _title = UiKit.Plate(UiKit.At(UiKit.Block(this), left: 120f, top: 72f), "t-title");
            // The lit sign of the picture hangs right behind the first rows.
            _rows = UiKit.At(UiKit.Block(this, "gz-panel is-solid"), left: 120f, top: 176f, width: 1130f);
            // One below the other: whatever does not apply leaves no hole, and none of them reaches the line with the news.
            VisualElement notes = UiKit.At(UiKit.Block(this), left: 120f, top: 716f);
            notes.style.alignItems = Align.FlexStart;
            UiKit.Text(notes, Note, UiText.MuteNote);
            _news = UiKit.At(UiKit.Text(this, "t-body is-plated"), left: 120f, top: 860f);
            UiKit.Show(_news, false);

            VisualElement side = UiKit.At(UiKit.Block(this), left: 1290f, top: 0f, width: 510f, height: 1000f);
            _above = UiKit.At(UiKit.Text(side, "t-body is-plated"), left: 0f, top: 860f);
            _go = UiKit.At(UiKit.Button(side, "", Go, "is-primary", _room.IsHost ? UiSound.Start : UiSound.Toggle), left: 0f, top: 908f, width: 510f);
            FirstFocus = _go;
            UiKit.At(UiKit.Text(side, "t-label is-plated", UiText.PrimaryWeapon), left: 0f, top: 320f);
            var weapon = new GzSegment(new[] { (UiText.Weapon(WeaponId.Rifle), (string)null), (UiText.Weapon(WeaponId.Shotgun), null) }, _room.Weapon == WeaponId.Shotgun ? 1 : 0, choice =>
            {
                _room.Weapon = choice == 1 ? WeaponId.Shotgun : WeaponId.Rifle;
                shell.Settings.Edit(s => s.primaryWeapon = choice == 1 ? WeaponId.Shotgun : WeaponId.Rifle);
                shell.Settings.Save();
            });
            side.Add(UiKit.At(weapon, left: 0f, top: 364f, width: 510f, height: 112f));
            if (_room.IsHost && shell.OffersRuns)
            {
                UiKit.At(UiKit.Text(side, "t-label is-plated", UiText.LobbyMode), left: 0f, top: 500f);
                var mode = new GzSegment(new[] { (UiText.RunMode, (string)null), (UiText.SingleMode, null) }, shell.QuickMatch ? 1 : 0, choice =>
                {
                    shell.QuickMatch = choice == 1;
                    Decide();
                });
                side.Add(UiKit.At(mode, left: 0f, top: 544f, width: 510f, height: 112f));
            }
            _night = new NightPart(notes, side, shell, _room.IsHost, Decide);
            if (_room.Address != null)
            {
                UiKit.At(UiKit.Text(side, "t-label is-plated", _room.Address), left: 0f, top: 170f);
                _copy = UiKit.At(UiKit.Button(side, UiText.CopyAddress, Copy), left: 0f, top: 214f, width: 510f);
                if (_room.IsHost) UiKit.At(UiKit.Text(side, "t-small is-second is-plated", UiText.SameNetworkOnly), left: 0f, top: 275f);
            }
            UiKit.At(UiKit.Button(this, UiText.LeaveRoom, Leave, sound: UiSound.Back), left: 120f, top: 920f, width: 280f);
            if (shell.HasJobs) UiKit.At(UiKit.Button(this, UiText.ChangeJob, () => shell.Menu.Open(new JobScreen(shell))), left: 424f, top: 920f, width: 360f);
            _room.Changed += Refresh;
            _room.News += Tell;
            Decide();
            Refresh();
        }

        /// <summary>The host has chosen what comes next; everybody in the room sees it.</summary>
        private void Decide()
        {
            if (!_room.IsHost) return;
            _shell.Rooms.TellNext();
            _night?.Refresh(_room.Room);
        }

        public override void OnClosing()
        {
            _room.Changed -= Refresh;
            _room.News -= Tell;
        }

        public override void OnFrame()
        {
            foreach (VoiceSwitch voice in _voices) voice?.Refresh();
        }

        private void Refresh()
        {
            RoomState room = _room.Room;
            _title.text = UiText.RoomName(room.HostName).ToUpperInvariant();
            _night.Refresh(room);
            _rows.Clear();
            for (int id = 0; id < RoomState.SeatCount; id++)
            {
                RoomSeat seat = room.Seats[id];
                bool bot = seat.Holder == SeatHolder.Bot;
                VisualElement row = UiKit.Block(_rows, "gz-row gz-seat");
                row.style.borderLeftColor = id == _room.Seat ? Palette.Text : Color.clear;
                UiKit.Text(row, "t-number is-second", (id + 1).ToString()).style.width = _shell.HasJobs ? 34f : 40f;
                if (_shell.HasJobs)
                {
                    var face = new Portrait(72f);
                    face.Set(id);
                    face.style.marginRight = 12f;
                    row.Add(face);
                }
                VisualElement who = UiKit.Block(row);
                who.style.width = _shell.HasJobs ? 301f : 320f;
                UiKit.Text(who, "t-button gz-name", bot ? UiText.Character(id) : UiText.Called(seat.Name) + (id == _room.Seat ? UiText.You : ""));
                if (_shell.HasJobs) UiKit.Text(who, "t-small is-second gz-name", UiText.JobAndCard(id, JobCards.Card(_shell.Config, id, seat.SecondCard)));
                VisualElement role = UiKit.Block(row, "gz-row");
                role.style.width = _shell.HasJobs ? 148f : 150f;
                if (bot) UiKit.Text(role, "t-small gz-tag", UiText.Bot);
                else if (id == room.HostSeat) UiKit.Text(role, "t-body is-second", UiText.RoomHost);
                UiKit.Text(row, "t-body", UiText.Weapon(seat.Weapon)).style.width = _shell.HasJobs ? 171f : 184f;
                bool tells = !bot && id != room.HostSeat;
                UiKit.Text(row, tells && seat.Ready ? "t-body is-bold" : "t-body is-second", !tells ? "" : seat.Ready ? "✓ " + UiText.IsReady : UiText.NotReadyYet).style.flexGrow = 1f;
                VoiceSwitch voice = _voices[id] ??= new VoiceSwitch(_shell, _room, id);
                if (bot) Release(voice.Button);
                else row.Add(voice.Button);
                // The host may change his seat, so any of them can have had the button before.
                bool guest = !bot && id != room.HostSeat;
                if (!_room.IsHost || !guest && _sendAway[id] == null) continue;
                _sendAway[id] ??= PlayerList.SendAwayButton(_shell, _room, id);
                if (!guest) Release(_sendAway[id]);
                else row.Add(_sendAway[id]);
            }
            if (_room.IsHost)
            {
                _go.Title = UiText.Start;
                _above.text = UiText.BotsFill;
                UiKit.Show(_above, room.People < RoomState.SeatCount);
                return;
            }
            bool ready = _room.Client.Ready;
            _go.Title = ready ? UiText.NotReady : UiText.Ready;
            _above.text = UiText.WaitingForStart;
            UiKit.Show(_above, ready);
        }

        private void Tell(RoomNews news)
        {
            if (news.Kind != RoomNewsKind.Joined && news.Kind != RoomNewsKind.Left && news.Kind != RoomNewsKind.Difficulty && news.Kind != RoomNewsKind.Moved) return;
            _news.text = news.Kind == RoomNewsKind.Joined ? UiText.Entered(news.Name) : news.Kind == RoomNewsKind.Left ? UiText.LeftRoom(news.Name) : UiText.News(news);
            UiKit.Show(_news, true);
            UiSoundEvent.Send(this, UiSound.Notice);
            _newsEnd?.Pause();
            _newsEnd = schedule.Execute(() => UiKit.Show(_news, false));
            _newsEnd.ExecuteLater((long)(NewsSeconds * 1000f));
        }

        private void Go()
        {
            if (!_room.IsHost)
            {
                _room.Client.Ready = !_room.Client.Ready;
                Refresh();
                return;
            }
            int waiting = _room.Room.Seats.Count(seat => seat.Holder == SeatHolder.Person && !seat.Ready);
            if (waiting == 0) _shell.Rooms.StartMatch();
            else _shell.Menu.Open(new ConfirmDialog(UiText.StartAnyway(waiting), null, UiText.WaitMore, UiText.Start, _shell.Menu, _shell.Rooms.StartMatch, danger: false));
        }

        private void Copy()
        {
            GUIUtility.systemCopyBuffer = _room.Address;
            _copy.Title = UiText.Copied;
            schedule.Execute(() => _copy.Title = UiText.CopyAddress).ExecuteLater((long)(CopiedSeconds * 1000f));
        }

        public override bool OnEscape()
        {
            UiSoundEvent.Send(this, UiSound.Back);
            Leave();
            return true;
        }

        private void Leave()
        {
            if (!_room.IsHost || _room.Room.People < 2) Close();
            else _shell.Menu.Open(new ConfirmDialog(UiText.CloseRoomAsk, UiText.CloseRoomNote, UiText.Stay, UiText.CloseRoom, _shell.Menu, Close));
        }

        private void Close()
        {
            _shell.Rooms.Leave();
            _shell.Menu.CloseTop();
        }

        /// <summary>How hard the run of the room will be. The host chooses, everybody reads what it means.</summary>
        private sealed class NightPart
        {
            private const long LockedNoteMs = 4000;

            private readonly GameShell _shell;
            private readonly VisualElement _all;
            private readonly GzSegment _choice;
            private readonly Label _name, _note, _cards, _warnings;
            private int _difficulty;

            /// <param name="notes">Where the small print of the room stands.</param>
            /// <param name="decided">The host has chosen another one.</param>
            public NightPart(VisualElement notes, VisualElement side, GameShell shell, bool host, System.Action decided)
            {
                _shell = shell;
                _all = UiKit.At(UiKit.Block(side), left: 0f, top: 672f, width: 510f);
                _name = UiKit.Text(_all, "t-label is-plated", UiText.Difficulty);
                _name.style.alignSelf = Align.FlexStart;
                if (host)
                {
                    _choice = new GzSegment(System.Array.ConvertAll(UiText.Nights, night => (night, (string)null)), shell.Profile.Current.NextDifficulty, choice =>
                    {
                        shell.Profile.Edit(profile => profile.lastDifficulty = choice);
                        decided();
                    }, 8f) { Refuses = IsLocked };
                    _choice.AddToClassList("is-nights");
                    _all.Add(UiKit.At(_choice, left: 0f, top: 44f, width: 510f));
                }
                _note = UiKit.At(UiKit.Text(_all, "t-small is-second is-plated is-wrapped"), left: 0f, top: host ? 108f : 44f, width: 510f);
                _cards = UiKit.Text(notes, Note, UiText.CardsOfHost);
                _warnings = UiKit.Text(notes, Note, UiText.LongWarningsOn);
                _cards.style.marginTop = _warnings.style.marginTop = BetweenNotes;
            }

            /// <summary>Says for a while what has to be done for it.</summary>
            private bool IsLocked(int difficulty)
            {
                if (_shell.Profile.Current.MayPlay(difficulty)) return false;
                _note.text = UiText.HardLocked;
                UiSoundEvent.Send(_choice, UiSound.Reject);
                _all.schedule.Execute(Explain).ExecuteLater(LockedNoteMs);
                return true;
            }

            /// <summary>Each sentence on a line of its own: the column is narrow.</summary>
            private void Explain() => _note.text = UiText.NightNote(_difficulty, _shell.Config.Run).Replace(". ", ".\n");

            public void Refresh(RoomState room)
            {
                UiKit.Show(_all, room.NextIsRun);
                UiKit.Show(_cards, room.NextIsRun);
                UiKit.Show(_warnings, room.Next.LongWarnings);
                _choice?.SetEnabled(room.NextIsRun);
                if (!room.NextIsRun) return;
                _difficulty = room.Next.Difficulty;
                if (_choice == null) _name.text = UiText.NightIs(_difficulty);
                Explain();
            }
        }
    }
}
