using System;
using System.Linq;
using System.Net.Sockets;
using GameZombie.Host;
using GameZombie.Net;
using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>
    /// Playing with friends, from the menu to the last match of a room. It compares what the room says with what this
    /// machine shows and loads what is missing, so a change that was heard late is made up for by itself.
    /// </summary>
    internal sealed partial class RoomFlow
    {
        private const int NoRound = -1;

        private readonly GameShell _shell;
        private readonly AutomationOptions _options;
        /// <summary>The match whose level is loaded here.</summary>
        private int _round = NoRound;
        /// <summary>What that match is a stage of.</summary>
        public RunStage Stage { get; private set; }
        public byte Round => (byte)_round;
        private string _address, _title;
        private ulong _ticket;
        /// <summary>The room whose host has sent the player away, and the ticket it knows. Another room in between does not open it again.</summary>
        private (string Address, ulong Ticket) _shut;
        private bool _begun, _hasCompany;
        /// <summary>What the player has to know as soon as the menu is there.</summary>
        private Action _message;

        public RoomFlow(GameShell shell, AutomationOptions options)
        {
            _shell = shell;
            _options = options;
        }

        /// <summary>Null when the player is in no room.</summary>
        public RoomSession Session { get; private set; }
        /// <summary>The voices of the others there. Null when the player is in no room.</summary>
        public RoomVoices Voices { get; private set; }
        public int Port => _options.Port;
        /// <summary>The player took over a bot in the middle of a match.</summary>
        public bool CameLate { get; private set; }
        private string PlayerName => _options.Name ?? _shell.Settings.Current.playerName;
        private bool WantsSecond => _shell.HasJobs && _shell.Profile.Current.lastSecond && _shell.Profile.Current.HasSecondCard(_shell.OwnJob);
        /// <summary>For the first stage of the match the host has just called. Null without jobs.</summary>
        public StartCard[] StartCards { get; private set; }
        public ulong RulesHash => ConfigHash.Of(_shell.Config, null);

        // What the player asks for ------------------------------------------------------------------

        /// <summary>False when the port is taken.</summary>
        public bool Create(bool localNetwork = true)
        {
            Leave();
            try
            {
                Begin(RoomSession.Open(_shell.Config, _options, localNetwork, PlayerName, _shell.OwnJob, WantsSecond, localNetwork && MayGoOnline ? _options.OnlineCode ?? RoomCode.New() : null));
            }
            catch (SocketException error)
            {
                Debug.LogWarning("Cannot open a room at port " + _options.Port + ": " + error.Message);
                return false;
            }
            ShowLobby();
            return true;
        }

        /// <param name="address">Of the host, or the code of his room.</param>
        /// <param name="title">Name of the room, or its address.</param>
        public void Join(string address, string title)
        {
            Leave();
            // Four numbers may be spelled with the signs of a code.
            if (!UdpTransport.IsAddress(address) && RoomCode.TryRead(address, out string code))
            {
                JoinByCode(code);
                return;
            }
            // Whoever was there a moment ago gets the same survivor back.
            if (!UdpTransport.IsSameAddress(address, _address)) _ticket = UdpTransport.IsSameAddress(address, _shut.Address) ? _shut.Ticket : 0ul;
            _address = address;
            _title = title;
            _shell.Menu.Open(new WaitScreen(UiText.Entering(title), UiText.Cancel, Cancel));
            try
            {
                Begin(RoomSession.Join(_shell.Config, _options, address, PlayerName, _ticket, isHard: !MayGoOnline));
                // Whoever comes back gets the survivor he had.
                if (_shell.HasJobs && _ticket == 0ul) Session.Choose(_shell.OwnJob, WantsSecond);
            }
            catch (Exception error) when (error is SocketException || error is ArgumentException)
            {
                Debug.LogWarning("Cannot join " + address + ": " + error.Message);
                Fail(UiText.CannotConnect, UiText.CannotConnectNote, again: true);
            }
        }

        private void Cancel()
        {
            Leave();
            if (_shell.InMatch) _shell.ToMenu();
            else _shell.Menu.CloseTop();
        }

        /// <summary>Host: the next match for everybody, from the lobby or from the results.</summary>
        public void StartMatch()
        {
            if (Session == null || !Session.IsHost || _shell.IsLoading) return;
            if (_shell.PlaysRuns) _shell.BeginRoomRun();
            else _shell.Run.Leave();
            Call();
        }

        /// <summary>Host: what he wants to play next, for everybody in the lobby to read.</summary>
        public void TellNext()
        {
            if (Session != null && Session.IsHost) Session.Host.SetNext(_shell.PlaysRuns, _shell.NextVariant);
        }

        /// <summary>Host: the next stage of the run for everybody.</summary>
        public void GoOn() => Call();

        private void Call()
        {
            RunStage stage = _shell.StageToCome();
            // What the next host would need to begin this match once more.
            Session.Host.StartMatch(stage, stage.Exists ? 0ul : _shell.Opening.Seed, RunSaveStore.Pack(_shell.Run.Carry, RulesHash));
            // A bot has the first card: the second is a prize for people.
            StartCards = !_shell.HasJobs ? null : Array.ConvertAll(Enumerable.Range(0, RoomState.SeatCount).ToArray(),
                id => new StartCard { Card = JobCards.Card(_shell.Config, id, Session.Room.Seats[id].SecondCard) });
            Enter(UiText.Loading, null);
        }

        private void Enter(string title, string note)
        {
            _round = Session.Room.Round;
            Stage = Session.Room.Run;
            string change = TakeChange();
            // Only who comes late has a note: he has not seen the lobby.
            if (Stage.Exists) _shell.LoadStage(Stage, change ?? (note == null ? null : UiText.NightOfHost(Stage.Variant.Difficulty)));
            else _shell.LoadMatch(title, change ?? note);
        }

        /// <summary>Host: everybody back to the lobby.</summary>
        public void ReturnToLobby()
        {
            if (Session == null || !Session.IsHost || _shell.IsLoading) return;
            Session.Host.ReturnToLobby();
            _round = NoRound;
            _shell.ToMenu();
        }

        /// <summary>Closes the room or leaves it, without a word.</summary>
        public void Leave()
        {
            _round = NoRound;
            TakeChange();
            UiText.Room = null;
            StopLooking();
            if (Session == null) return;
            if (Session.Client != null) _ticket = Session.Client.Ticket;
            // Whoever takes the room over knows him by this ticket.
            else if (Session.Code != null) (_address, _title, _ticket) = (Session.Code, RoomCode.Show(Session.Code), Session.Host.OwnTicket);
            Hush();
            Session.Dispose();
            Session = null;
        }

        // What happens ------------------------------------------------------------------------------

        private void Begin(RoomSession session)
        {
            _shell.Choose();
            Session = session;
            UiText.Room = session.Room;
            Voices = RoomVoices.Open(_shell, session, _options.VoiceLog);
            // The client replaces its room with every packet.
            session.Changed += () =>
            {
                UiText.Room = session.Room;
                Introduce();
            };
            Introduce();
        }

        /// <summary>The player speaks to the room as long as somebody else is there. With bots alone the microphone has nobody to listen for.</summary>
        private void Introduce()
        {
            bool company = Session.Room.People > 1;
            if (company == _hasCompany) return;
            _hasCompany = company;
            _shell.Voice.SpeakTo(company ? Voices.Say : (HandleVoice)null);
            // Everybody gone at once: it may have been the line of this machine, and then they have another host by now.
            if (!company && Session.Door != null) Session.Door.AskWhoIsHost();
        }

        /// <summary>From here on nothing the microphone hears goes anywhere, and nobody is heard.</summary>
        private void Hush()
        {
            _hasCompany = false;
            _shell.Voice.SpeakTo(null);
            if (Voices != null) Voices.Close();
            Voices = null;
        }

        public void Update(float dt)
        {
            if (Looks(dt) || Session == null) return;
            Session.Update(dt);
            if (Session == null || _shell.IsLoading) return;
            if (Session.IsHost)
            {
                if (IsReplaced()) return;
                if (_options.Players > 0 && Session.Room.Phase == RoomPhase.Lobby && Session.Room.People >= _options.Players) StartMatch();
                return;
            }
            RoomClient client = Session.Client;
            switch (client.State)
            {
                case RoomClientState.Refused: Refuse(client.RejectCode); break;
                case RoomClientState.Closed: HostLeft(); break;
                case RoomClientState.Lost: Lost(client.Seat >= 0); break;
                // A match that is over already has nothing to refuse any more.
                case RoomClientState.Inside when client.Match != null && client.Match.State == ClientState.Rejected && _round == client.Room.Round: Refuse(client.Match.RejectCode); break;
                case RoomClientState.Inside: Follow(client); break;
                case RoomClientState.Entering when Session.NeedsCode: Fail(UiText.NeedsCode, UiText.NeedsCodeNote); break;
            }
        }

        private void Follow(RoomClient client)
        {
            // Another survivor than before needs a new start as well.
            if (client.Match != null && client.Match.State == ClientState.Lost) _round = NoRound;
            if (client.Room.Phase == RoomPhase.Lobby)
            {
                _round = NoRound;
                if (_shell.InMatch) _shell.ToMenu();
                else if (!_shell.Menu.Contains<LobbyScreen>()) ShowLobby();
                return;
            }
            if (_round == client.Room.Round) return;
            bool late = CameLate = _round == NoRound && !_shell.Menu.Contains<LobbyScreen>() && !BeginsOver(client.Room);
            if (!client.Room.Run.IsValid(_shell.Config))
            {
                Refuse(RejectCode.Config);
                return;
            }
            Enter(late ? UiText.EnteringMatch : UiText.Loading, late ? UiText.EnteringMatchNote : null);
        }

        private void Refuse(RejectCode code)
        {
            switch (code)
            {
                case RejectCode.Version: Fail(UiText.OtherVersion, UiText.OtherVersionNote); break;
                case RejectCode.Config: Fail(UiText.OtherConfig, UiText.OtherConfigNote); break;
                case RejectCode.MatchOver: Fail(UiText.MatchOver, UiText.MatchOverNote, again: true); break;
                case RejectCode.SentAway:
                    Fail(UiText.SentAway, UiText.SentAwayNote);
                    _shut = (_address, _ticket);
                    break;
                default: Fail(UiText.RoomFull, UiText.RoomFullNote); break;
            }
        }

        private void HostLeft()
        {
            if (AwaitNextHost(hostLeft: true)) return;
            if (!_shell.InMatch)
            {
                Fail(UiText.RoomClosed, null);
                return;
            }
            Leave();
            if (Quits(UiText.HostLeft)) return;
            // Who already reads the results keeps them.
            bool ended = _shell.Menu.Contains<ResultsScreen>();
            if (!ended) _shell.Menu.Clear();
            _shell.Menu.Open(new MessageBox(_shell.Menu, UiText.HostLeft, ended ? null : UiText.HostLeftNote, (UiText.ToMenu, _shell.ToMenu)));
        }

        private void Lost(bool wasInside)
        {
            if (!wasInside)
            {
                if (!KeepsResults()) Fail(UiText.CannotConnect, UiText.CannotConnectNote, again: true);
                return;
            }
            if (!AwaitNextHost(hostLeft: false)) LoseLine(UiText.LineLost, null, UiText.LineLostNote);
        }

        /// <param name="inMenu">The rest of the news outside of a match, and <paramref name="inMatch"/> in one.</param>
        private void LoseLine(string title, string inMenu, string inMatch)
        {
            if (!_shell.InMatch)
            {
                Fail(title, inMenu, again: true);
                return;
            }
            Leave();
            if (Quits(title)) return;
            _shell.Menu.Clear();
            _shell.Menu.Open(new MessageBox(_shell.Menu, title, inMatch, (UiText.Rejoin, () => Join(_address, _title)), (UiText.ToMenu, _shell.ToMenu)));
        }

        /// <summary>Back to the list of rooms, with the reason in front.</summary>
        private void Fail(string title, string note, bool again = false)
        {
            Leave();
            if (Quits(title)) return;
            _message = () => _shell.Menu.Open(again
                ? new MessageBox(_shell.Menu, title, note, (UiText.TryAgain, () => Join(_address, _title)), (UiText.Close, null))
                : new MessageBox(_shell.Menu, title, note, (UiText.Close, null)));
            if (_shell.InMatch) _shell.ToMenu();
            else ShowMenu();
        }

        /// <summary>Nobody sits in front of a measurement.</summary>
        private bool Quits(string reason)
        {
            if (!_options.NetBench) return false;
            Debug.LogError("The room is gone: " + reason);
            Application.Quit(1);
            return true;
        }

        // Screens -----------------------------------------------------------------------------------

        /// <summary>The menu scene is there. False when there is nothing to show but the main menu.</summary>
        public bool ShowMenu()
        {
            if (!_begun && (_options.Host || _options.Join != null))
            {
                _begun = true;
                _shell.Menu.Clear();
                _shell.Menu.Open(new MainMenuScreen(_shell, false));
                _shell.Menu.Open(new CoopScreen(_shell));
                if (_options.Join != null) Join(_options.Join, _options.Join);
                else if (!Create(_options.LocalNetwork) && !Quits(UiText.CannotCreate))
                    _shell.Menu.Open(new MessageBox(_shell.Menu, UiText.CannotCreateTitle, UiText.CannotCreate, (UiText.Close, null)));
                return true;
            }
            if (Session == null && _message == null) return false;
            _shell.Menu.Clear();
            _shell.Menu.Open(new MainMenuScreen(_shell, false));
            _shell.Menu.Open(new CoopScreen(_shell));
            Action message = _message;
            _message = null;
            if (Session != null && Session.Seat >= 0 && _after == null) _shell.Menu.Open(new LobbyScreen(_shell));
            message?.Invoke();
            return true;
        }

        private void ShowLobby()
        {
            while (_shell.Menu.Top is WaitScreen) _shell.Menu.CloseTop();
            if (!_shell.Menu.Contains<LobbyScreen>()) _shell.Menu.Open(new LobbyScreen(_shell));
        }
    }
}
