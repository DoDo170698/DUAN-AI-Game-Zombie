using System.Net.Sockets;
using GameZombie.Host;
using GameZombie.Net;
using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>
    /// The two ways to a room that nobody has an address of: by its code, and to the next host when the old one is gone. Whoever
    /// finds nobody then takes the room over himself, and the match begins once more from its start.
    /// </summary>
    internal sealed partial class RoomFlow
    {
        /// <summary>By code: the line that will lead there, and whoever looks for the way.</summary>
        private UdpTransport _way;
        private OnlineGuest _search;
        /// <summary>The host is gone. As long as this is set, Session is the room as it was, without a line.</summary>
        private Succession _after;
        private RoomSearch _next;
        private WaitScreen _wait;
        /// <summary>The match that was on when the last host went.</summary>
        private int _lostRound = NoRound;
        /// <summary>For the next loading screen: why the match begins once more.</summary>
        private string _change;
        /// <summary>The room whose host knows that it has gone on without him.</summary>
        private RoomSession _replaced;

        /// <summary>The player wants friends from anywhere in his rooms. A game that was started with other options has to ask for it in so many words.</summary>
        private bool MayGoOnline => _options.Online || _options.Plain && _shell.Settings.Current.roomsOnline;

        /// <summary>The match is over for everybody, whether its results are on the screen already or not. After a cleared stage the next one is due.</summary>
        private bool HasEnded
        {
            get
            {
                if (_shell.Menu.Contains<ResultsScreen>()) return true;
                IMatchView view = _shell.Session == null ? null : _shell.Session.Runner.View;
                return view != null && view.Match.Phase == MatchPhase.Ended && view.Match.Result != MatchResult.StageCleared;
            }
        }

        // By code ----------------------------------------------------------------------------------

        private void JoinByCode(string code)
        {
            string title = RoomCode.Show(code);
            if (code != _address) _ticket = code == _shut.Address ? _shut.Ticket : 0ul;
            (_address, _title) = (code, title);
            _shell.Menu.Open(_wait = new WaitScreen(UiText.LookingForRoom(title), UiText.Cancel, Cancel));
            try
            {
                _way = UdpTransport.Search();
                _search = new OnlineGuest(_way, code);
            }
            catch (SocketException error)
            {
                Debug.LogWarning("Cannot look for a room: " + error.Message);
                Fail(UiText.NoInternet, UiText.NoInternetNote, again: true);
            }
        }

        /// <returns>True while there is no line to a room.</returns>
        private bool Looks(float dt)
        {
            if (_search != null) Search(dt);
            else if (_after != null) Succeed(dt);
            else return false;
            return true;
        }

        private void Search(float dt)
        {
            _way.Poll(dt);
            _search.Update(dt);
            if (_search.State == SearchState.Failed) Debug.Log("No room by this code (" + _search.Trouble + "): " + _search.Report + ".");
            switch (_search.State)
            {
                case SearchState.Connecting: _wait.Note = UiText.RoomFound; break;
                case SearchState.Found:
                    var way = new WayIn { Line = _way, Key = _search.LineKey, Code = _search.Code, IsHard = _search.IsHard };
                    _way = null;
                    StopLooking();
                    Begin(RoomSession.Enter(_shell.Config, _options, way, PlayerName, _ticket));
                    // Whoever comes back gets the survivor he had.
                    if (_shell.HasJobs && _ticket == 0ul) Session.Choose(_shell.OwnJob, WantsSecond);
                    break;
                case SearchState.Failed when _search.Trouble == SearchTrouble.NoWay: Fail(UiText.NoWay, UiText.NoWayNote, again: true); break;
                case SearchState.Failed when _search.Trouble == SearchTrouble.NoRoom: Fail(UiText.NoSuchRoom, UiText.NoSuchRoomNote, again: true); break;
                case SearchState.Failed: Fail(UiText.NoInternet, UiText.NoInternetNote, again: true); break;
            }
        }

        /// <summary>What has been found belongs to whoever took it.</summary>
        private void StopLooking()
        {
            _search?.Dispose();
            _way?.Dispose();
            // The search for the next host goes with it.
            _after?.Dispose();
            (_search, _way, _after, _next) = (null, null, null, null);
        }

        // The next host ----------------------------------------------------------------------------

        /// <summary>The host is gone, or the line to him. Everybody who was in the room looks for its next host.</summary>
        /// <returns>False when that leads nowhere: this one has left nothing behind, or nobody could be found.</returns>
        private bool AwaitNextHost(bool hostLeft)
        {
            RoomClient client = Session.Client;
            RoomWill will = client.Will;
            if (will == null || client.Seat < 0 || will.Code == null && !Session.IsNear || _options.NetBench) return false;
            Hush();
            Session.Dispose();
            _after = new Succession(will, client.Room, client.Seat, hostLeft);
            Debug.Log("The host is gone (" + (hostLeft ? "good-bye" : "silence") + "). Looking for the next one.");
            if (_after.IsMineAtOnce)
            {
                TakeOver();
                return true;
            }
            _next = new RoomSearch(_after, RulesHash, _options.Port, Session.Address, Session.IsNear, !Session.IsOnThisMachine, ReachesFar(will));
            _after.LookWith(_next);
            // Who reads the results goes on reading: until the next match nothing is missing.
            _wait = null;
            if (HasEnded) return true;
            string old = _after.Last.HostName;
            _wait = new WaitScreen(hostLeft ? UiText.LeftRoom(old) : UiText.LostHost(old), UiText.LeaveRoom, Cancel) { Note = NextHostNote };
            if (_shell.InMatch)
            {
                _shell.Menu.Clear();
                _shell.Menu.Open(_wait);
                return true;
            }
            WaitScreen wait = _wait;
            _message = () => _shell.Menu.Open(wait);
            ShowMenu();
            return true;
        }

        /// <summary>The room has a code, and this player came with it or wants to use one.</summary>
        private bool ReachesFar(RoomWill will) => will.Code != null && (Session.CameBy != null || MayGoOnline);

        private string NextHostNote => _after.HeirSeat == _after.Seat ? UiText.YouMayTakeOver : UiText.HeirTakesOver(_after.Last.Seats[_after.HeirSeat].Name);

        /// <summary>For the results of a guest, who has nothing else to do.</summary>
        public string WaitsFor =>
            _after != null && _after.HeirSeat != _after.Seat ? NextHostNote : _after != null || Session == null || Session.Seat < 0 ? UiText.WaitingForHost : UiText.WaitingForHostNamed(Session.Room.HostName);

        private void Succeed(float dt)
        {
            if (_shell.IsLoading) return;
            switch (_after.Update(dt))
            {
                case SuccessionStep.Found: FollowNextHost(); break;
                case SuccessionStep.Mine: TakeOver(); break;
                case SuccessionStep.Lost: GiveUp(_after.HasNoWay); break;
                default: if (_wait != null) _wait.Note = NextHostNote; break;
            }
        }

        private void GiveUp(bool noWay)
        {
            Debug.Log(noWay ? "There is a new host, and no way leads to him." : "No next host was found.");
            StopLooking();
            if (KeepsResults()) return;
            if (noWay) LoseLine(UiText.NoWay, UiText.NoWayNote, UiText.NoWayNote);
            else LoseLine(UiText.LineLost, null, UiText.LineLostNote);
        }

        /// <summary>Who reads the results keeps them. The rest of the evening is up to him alone.</summary>
        private bool KeepsResults()
        {
            if (!_shell.Menu.Contains<ResultsScreen>()) return false;
            Leave();
            _shell.Menu.Reword();
            return true;
        }

        /// <summary>Back into the same room, on the line to its new host. Or to the old one, if only the line was broken.</summary>
        private void FollowNextHost()
        {
            RoomClient old = Session.Client;
            RoomSeat seat = _after.Last.Seats[_after.Seat];
            var way = new WayIn { Line = _next.Line, Key = _next.LineKey, Code = Session.CameBy, Address = _next.Address, IsHard = _next.IsHard || !ReachesFar(_after.Will) };
            int own = _after.Seat;
            _ticket = old.Ticket;
            if (way.Code == null && way.Address != null) (_address, _title) = (way.Address, way.Address);
            if (!HasEnded) (_lostRound, _round) = (_round, NoRound);
            StopLooking();
            Begin(RoomSession.Enter(_shell.Config, _options, way, PlayerName, _ticket));
            Session.Client.Ready = old.Ready;
            Session.Choose(own, seat.SecondCard);
            if (_wait != null) _wait.Note = UiText.BackToRoom;
        }

        /// <summary>True for the first match of a new host: everybody is there from its start, so nobody is late.</summary>
        private bool BeginsOver(RoomState room)
        {
            if (_lostRound == NoRound || room.Round == _lostRound) return false;
            _change = UiText.NewHost(room.HostName) + UiText.FromTheStart(room.Run.Exists);
            return true;
        }

        private string TakeChange()
        {
            string change = _change;
            (_change, _lostRound) = (null, NoRound);
            return change;
        }

        /// <summary>Nobody else has the room, so this player opens it again: the same code, the same seats and the same match from its start.</summary>
        private void TakeOver()
        {
            Succession after = _after;
            RoomSession before = Session, session;
            RoomState last = after.Last;
            bool ended = HasEnded, fights = last.Phase == RoomPhase.Match && !ended;
            string code = ReachesFar(after.Will) ? after.Will.Code : null;
            try
            {
                session = RoomSession.TakeOver(_shell.Config, _options, after, before, !before.IsOnThisMachine || code != null, code);
            }
            catch (SocketException error)
            {
                Debug.LogWarning("Cannot open the room again: " + error.Message);
                GiveUp(noWay: false);
                return;
            }
            StopLooking();
            Debug.Log("This machine has the room now, as host number " + (session.Host.Reign + 1) + ".");
            Begin(session);
            RunCarry carry = fights && last.Run.Exists ? CarryOf(after) : null;
            _shell.QuickMatch = last.Phase == RoomPhase.Match ? !last.Run.Exists : !last.NextIsRun;
            if (fights && (carry != null || !last.Run.Exists))
            {
                if (carry != null) _shell.Run.TakeOver(carry);
                else
                {
                    _shell.Run.Leave();
                    _shell.Opening.Seed = after.Will.Seed;
                }
                _change = (after.HostLeft ? UiText.LeftRoom(last.HostName) + ". " : "") + UiText.YouAreHost + UiText.FromTheStart(carry != null);
                Call();
                return;
            }
            var news = new MessageBox(_shell.Menu, UiText.YouAreHostTitle, fights ? UiText.RunCannotGoOn : UiText.YouAreHostNote, (UiText.Ok, null));
            TellNext();
            if (ended)
            {
                // The buttons of a host come in the place of the words that he waits for one.
                session.Host.IsOver = true;
                _shell.Menu.Reword();
                if (_shell.Menu.Contains<ResultsScreen>()) _shell.Menu.Open(news);
                return;
            }
            if (fights) session.Host.ReturnToLobby();
            _round = NoRound;
            _message = () => _shell.Menu.Open(news);
            if (_shell.InMatch) _shell.ToMenu();
            else ShowMenu();
        }

        /// <summary>The run as it was when the stage began. Null when it cannot go on.</summary>
        private RunCarry CarryOf(Succession after)
        {
            RunStage stage = after.Last.Run;
            if (!stage.IsValid(_shell.Config)) return null;
            RunCarry carry = stage.Stage == 0 ? RunCarry.Begin(stage.Seed, stage.Variant) : RunSaveStore.Unpack(after.Will.Run, RulesHash, _shell.Config);
            // Right after the last door the will may still be about the stage before it. That is better than nothing.
            if (carry == null || carry.RunSeed != stage.Seed) return null;
            carry.Player = (byte)after.Seat;
            return carry;
        }

        /// <summary>Host: the line of this machine was away for so long that the others have gone on with somebody else. Only for one who is alone now.</summary>
        /// <returns>True when the player has just been told.</returns>
        private bool IsReplaced()
        {
            if (Session.Door == null || !Session.Door.IsReplaced || Session == _replaced || Session.Room.People > 1) return false;
            _replaced = Session;
            string code = Session.Code;
            _shell.Menu.Open(new MessageBox(_shell.Menu, UiText.RoomMoved, UiText.RoomMovedNote, (UiText.GoToNewHost, () =>
            {
                if (_shell.Session != null) _shell.Session.StopMatch();
                Join(code, RoomCode.Show(code));
            }), (UiText.StayHere, null)));
            return true;
        }
    }
}
