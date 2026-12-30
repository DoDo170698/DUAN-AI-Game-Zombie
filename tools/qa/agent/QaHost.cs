#if QA_ONLINE
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using GameZombie.Client;
using GameZombie.Net;
using GameZombie.Sim;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace GameZombie.Qa
{
    /// <summary>
    /// Version 0.7: a room that outlives its host, and a room that is found by its code. Two starts of the game as in QaRoom.cs.
    /// "handing" and "inheriting" (qa.py host2) stay on this machine. "calling" and "typing" (qa.py code2) need the Internet, for they
    /// find each other as two friends do: with STUN and ntfy.sh.
    /// </summary>
    public sealed partial class QaAgent
    {
        /// <summary>Longer than a guest waits before he counts the host as lost, and as the next in line waits before he takes the room.</summary>
        private const int HangSeconds = 26;

        private RoomSession InRoom => Shell == null ? null : Shell.Rooms.Session;
        private bool InTheLobby => InRoom != null && InRoom.Seat >= 0 && !Shell.IsLoading && Shell.Menu.Top is LobbyScreen;
        private int People => Enumerable.Range(0, 6).Count(id => View.Survivor(id).IsHuman);

        /// <summary>From wherever this machine is into a match that runs, with the keys in our hands and nobody in danger.</summary>
        private IEnumerator IntoTheMatchOfTheRoom(MatchSession old, string what)
        {
            // Two windows take the focus from each other, and whoever loses it finds the menu open.
            _playsOn = true;
            yield return Until(() => Session != null && Session != old && View != null && !Shell.IsLoading && View.Match.Tick > 60 && !(Shell.Menu.Top is WaitScreen) && !(Shell.Menu.Top is LobbyScreen), LoadTimeout, what);
            _me = Session.Hud.PlayerId;
            Session.Controls.RestrictTo(Mine);
            Listen();
            if (Sim == null) yield break;
            _noZombies = true;
            Sim.Context.Debug.Invulnerable = true;
        }

        /// <summary>The host is gone: the loading screen says why, and then the stage begins once more with the player of this machine as the host.</summary>
        /// <param name="said">The host has said good-bye.</param>
        private IEnumerator TheStageOnceMore(string name, string host, bool said)
        {
            MatchSession before = Session;
            RunStage stage = Session.Stage;
            int seat = InRoom.Seat;
            float from = Now;
            yield return Until(() => Shell.IsLoading, said ? 5f : 40f, "the loading screen after " + host + " has gone");
            float noticed = Now - from;
            yield return Seconds(1.2f);
            List<string> says = Labels(Curtain).Select(l => Plain(l.text)).ToList();
            List<object> problems = TextProblems(Curtain);
            yield return Shot(name, 0f);
            string why = Plain((said ? UiText.LeftRoom(host) + ". " : "") + UiText.YouAreHost + UiText.FromTheStart(true));
            Check("HOST", name + ": the loading screen says that he is the host now and that the stage begins again, and it fits", says.Contains(why) && problems.Count == 0, new Map { ["says"] = says, ["wanted"] = why, ["problems"] = problems });
            yield return IntoTheMatchOfTheRoom(before, "the stage from its start");
            _here["seconds until " + name + " was on the way"] = noticed;
            _here["seconds until " + name + " was played"] = Now - from;
            Check("HOST", name + ": it is the same stage of the same run from its beginning, and he has the survivor he had",
                Session.Stage.Equals(stage) && InRoom.IsHost && InRoom.Seat == seat && _me == seat && View.Match.Elapsed < 20f && People == 1 && InRoom.Room.People == 1,
                new Map { ["stage"] = Session.Stage.Stage + " of " + Session.Stage.Seed, ["was"] = stage.Stage + " of " + stage.Seed, ["host"] = InRoom.IsHost, ["seat"] = InRoom.Seat, ["was in"] = seat, ["elapsed"] = View.Match.Elapsed, ["people"] = People });
        }

        /// <summary>The next host has written where he is: he may have had to take the next port.</summary>
        private IEnumerator JoinWhere(string signal, float timeout)
        {
            yield return Told(signal, timeout);
            yield return Seconds(0.2f);
            string address = File.ReadAllText(Signal(signal));
            Shell.Rooms.Join(address, address);
        }

        /// <summary>What a stage begins with, without what bots do in their first second: their health, medkits and magazines.</summary>
        private static string CardsAndStage(string team) => Regex.Replace(team, @" \d+ HP .*? cards ", " cards ").Replace(" person", "");

        /// <summary>Esc on the lobby or on the menu of a match, up to the question whether he really wants to go.</summary>
        private IEnumerator GoAway(string note, string picture)
        {
            Check("HOST", picture + ": a host who goes reads who will have the room, and the safe answer has the focus", Shell.Menu.Top is ConfirmDialog && MenuHas(note) && Focused() == UiText.Stay, new Map { ["wanted"] = Plain(note), ["says"] = MenuTexts(), ["focus"] = Focused() });
            yield return Judge(picture);
            yield return Press(Key.RightArrow);
            yield return Press(Key.Enter);
        }

        // On this machine -------------------------------------------------------------------------------------------------------------------------------------

        /// <summary>The first host. He leaves the lobby, comes back as a guest, inherits the room in the middle of a match and hangs in the end.</summary>
        private IEnumerator Handing()
        {
            yield return Until(() => InTheLobby, LoadTimeout, "the lobby");
            PlugIn();
            Check("CODE", "a room that nobody opened to friends elsewhere has no code and no door", InRoom.Code == null && InRoom.Door == null, InRoom.Code);
            Tell("started");
            yield return Until(() => InRoom.Host.Heir == GuestName, 300f, "a guest who can have the room");
            // What the guest needs to take over is on its way.
            yield return Seconds(2.5f);
            yield return Press(Key.Escape);
            yield return GoAway(UiText.LeavesRoomTo(GuestName), "host2-leave-lobby");
            Check("HOST", "then he is back where the rooms are", InRoom == null && Shell.Menu.Top is CoopScreen, Shell.Menu.Top?.GetType().Name);
            Tell("has left the lobby");

            yield return JoinWhere("the lobby is open again", 60f);
            yield return Until(() => InTheLobby, 30f, "the room he had before");
            yield return Seconds(0.5f);
            Check("HOST", "the old host comes into the same room as a guest", !InRoom.IsHost && InRoom.Room.HostName == GuestName && InRoom.Room.People == 2, new Map { ["host"] = InRoom.Room.HostName, ["people"] = InRoom.Room.People });
            yield return IntoTheMatchOfTheRoom(null, "the match of the new host");
            Tell("the old host plays");

            // The room comes back to him ------------------------------------------------------------------------------------------------------------
            yield return Told("has left the match", 120f);
            yield return TheStageOnceMore("host2-in-the-match", GuestName, said: true);
            Tell("took over", InRoom.Address);
            yield return Told("plays again", 200f);
            Check("HOST", "whoever comes back in the middle of the match plays along", People == 2 && InRoom.Room.People == 2, People);
            yield return Seconds(4f);

            // The whole program stands still, as it does when a machine is at its end. The guest hears nothing any more.
            uint tick = View.Match.Tick;
            Tell("hangs");
            Thread.Sleep(HangSeconds * 1000);
            float alone = -1f;
            yield return Try(() => InRoom.Room.People == 1, 20f, (ok, s) => alone = ok ? s : -1f);
            yield return Seconds(2f);
            Check("HOST", "whoever wakes up after " + HangSeconds + " s is alone in his room and can play on", alone >= 0f && InRoom.IsHost && View.Match.Tick > tick + 60 && View.Match.Phase != MatchPhase.Ended && Shell.Menu.Count == 0,
                new Map { ["alone after"] = alone, ["steps"] = (int)(View.Match.Tick - tick), ["menu"] = Shell.Menu.Top?.GetType().Name });
            yield return Told("plays on", 200f);
        }

        /// <summary>The guest. He gets the room in the lobby, starts a run, goes himself, comes back and gets the room once more when the host hangs.</summary>
        private IEnumerator Inheriting()
        {
            yield return Until(() => InTheLobby && InRoom.Client?.Will != null, LoadTimeout, "the lobby of the host");
            PlugIn();
            int seat = InRoom.Seat;
            yield return Told("has left the lobby", 300f);
            float heard = -1f;
            yield return Try(() => Shell.Menu.Top is MessageBox && MenuHas(UiText.YouAreHostTitle), 5f, (ok, s) => heard = ok ? s : -1f);
            Check("HOST", "the host leaves the lobby: his guest reads within a second that the room is his now", heard >= 0f && heard <= 1f, new Map { ["after"] = heard, ["menu"] = MenuTexts() });
            yield return Judge("host2-new-host");
            yield return Press(Key.Enter);
            Check("HOST", "behind it is the same lobby with the buttons of a host", InTheLobby && InRoom.IsHost && MenuHas(UiText.Start) && InRoom.Seat == seat && InRoom.Room.People == 1, new Map { ["seat"] = InRoom.Seat, ["was in"] = seat, ["menu"] = MenuTexts() });
            Tell("the lobby is open again", InRoom.Address);
            yield return Until(() => InRoom.Room.People == 2, 60f, "the old host as a guest");
            yield return Judge("host2-old-host-is-back");
            Shell.Rooms.StartMatch();
            yield return IntoTheMatchOfTheRoom(null, "the match");
            yield return Told("the old host plays", 200f);
            yield return Seconds(4f);

            // He goes as well ----------------------------------------------------------------------------------------------------------------------------
            _playsOn = false;
            if (!(Shell.Menu.Top is PauseScreen)) yield return Tap(Key.Escape, 0.06f);
            yield return Until(() => Shell.Menu.Top is PauseScreen, 5f, "the menu of the match");
            yield return Seconds(0.3f);
            yield return WalkTo(UiText.LeaveMatch);
            yield return Press(Key.Enter);
            yield return GoAway(UiText.LeavesMatchTo(HostName, true), "host2-leave-match");
            Tell("has left the match");
            yield return Until(() => !Shell.IsLoading && Shell.Menu.Top is MainMenuScreen, LoadTimeout, "the menu");
            yield return JoinWhere("took over", 200f);
            yield return IntoTheMatchOfTheRoom(null, "the match he has left");
            Check("HOST", "he comes back into the match of the next host", !InRoom.IsHost && InRoom.Room.HostName == HostName && InRoom.Client.Will != null, new Map { ["host"] = InRoom.Room.HostName });
            Tell("plays again");

            // Nobody says good-bye ---------------------------------------------------------------------------------------------------------------------------
            yield return Told("hangs", 60f);
            float lost = -1f;
            yield return Try(() => Shell.Menu.Top is WaitScreen && MenuHas(UiText.LostHost(HostName)), 20f, (ok, s) => lost = ok ? s : -1f);
            Check("HOST", "after ten seconds without a word he reads that the host is lost and that the room may be his", lost >= 7f && lost <= 13f && MenuHas(UiText.YouMayTakeOver), new Map { ["after"] = lost, ["menu"] = MenuTexts() });
            yield return Judge("host2-host-is-lost");
            // The old host still has the port of the room.
            yield return TheStageOnceMore("host2-after-silence", HostName, said: false);
            Tell("plays on");
        }

        // By code ------------------------------------------------------------------------------------------------------------------------------------------------

        /// <summary>The host of a room with a code. He hangs in the match, the room goes on without him, and he follows it.</summary>
        private IEnumerator Calling()
        {
            yield return Until(() => InTheLobby, LoadTimeout, "the lobby");
            PlugIn();
            (string code, int seat) = (InRoom.Code, InRoom.Seat);
            Check("CODE", "the lobby shows the code of the room and a button to copy it", code != null && MenuHas(RoomCode.Show(code)) && MenuHas(UiText.CopyCode), MenuTexts());
            float open = -1f;
            yield return Try(() => InRoom.Door.State == DoorState.Open, 40f, (ok, s) => open = ok ? s : -1f);
            yield return Seconds(0.3f);
            Check("CODE", "and says as soon as friends from elsewhere can come in", open >= 0f && MenuHas(UiText.Door(DoorState.Open, null)), new Map { ["open after"] = open, ["menu"] = MenuTexts() });
            yield return Judge("code2-lobby-host");
            Tell("started");
            yield return Until(() => InRoom.Room.People == 2, 400f, "the guest who types the code");
            yield return Told("looked round", 60f);
            Shell.Rooms.StartMatch();
            yield return IntoTheMatchOfTheRoom(null, "the match");
            yield return Told("plays", 200f);
            yield return Seconds(4f);

            MatchSession before = Session;
            Tell("hangs");
            Thread.Sleep(HangSeconds * 1000);
            float told = -1f;
            yield return Try(() => Shell.Menu.Top is MessageBox && MenuHas(UiText.RoomMoved), 150f, (ok, s) => told = ok ? s : -1f);
            Check("CODE", "whoever was away for " + HangSeconds + " s reads that the others have gone on with another host", told >= 0f, new Map { ["after"] = told, ["menu"] = MenuTexts() });
            yield return Judge("code2-room-has-moved");
            yield return Told("took over", 200f);
            yield return Press(Key.Enter);
            yield return IntoTheMatchOfTheRoom(before, "the match of the new host");
            Check("CODE", "one button leads him there, to the survivor he had", !InRoom.IsHost && _me == seat && InRoom.Room.HostName == GuestName && InRoom.CameBy == code, new Map { ["survivor"] = _me, ["was"] = seat, ["host"] = InRoom.Room.HostName, ["code"] = InRoom.CameBy });
            Tell("is back");
            yield return Told("done", 60f);
        }

        /// <summary>The guest, who starts the game without any address and knows only the code.</summary>
        private IEnumerator Typing()
        {
            string code = _args.Text("-qa-code");
            yield return TheMenu();
            Shell.Menu.Open(new CoopScreen(Shell));
            yield return Judge("code2-screen");

            // One sign off, as it happens. Nobody has a room there.
            char other = code[7] == 'Z' ? 'X' : 'Z';
            float gone = -1f;
            yield return TypeCode(code.Substring(0, 7) + other);
            Check("CODE", "while he waits he reads which room is being looked for", Shell.Menu.Top is WaitScreen && MenuHas(UiText.LookingForRoom(RoomCode.Show(code.Substring(0, 7) + other))), MenuTexts());
            yield return Judge("code2-looking");
            yield return Try(() => Shell.Menu.Top is MessageBox, 30f, (ok, s) => gone = ok ? s : -1f);
            Check("CODE", "a code that nobody has is answered within 20 s, in plain words", gone >= 0f && gone <= 20f && MenuHas(UiText.NoSuchRoom) && MenuHas(UiText.NoSuchRoomNote), new Map { ["after"] = gone, ["menu"] = MenuTexts() });
            yield return Judge("code2-no-such-room");
            yield return Press(Key.Escape);

            // The right one, in small letters and without the dash.
            float from = Now;
            yield return TypeCode(code.ToLowerInvariant());
            yield return Until(() => InTheLobby || Shell.Menu.Top is MessageBox, 40f, "the room with the code");
            _here["seconds from the code to the lobby"] = Now - from;
            Check("CODE", "the code leads into the lobby of the host", InTheLobby && InRoom.CameBy == code && InRoom.Room.HostName == HostName, new Map { ["after"] = Now - from, ["menu"] = MenuTexts() });
            yield return Until(() => InRoom.Client.Will != null && MenuHas(UiText.CodeToPassOn), 5f, "the code in the lobby of the guest");
            yield return Judge("code2-lobby-guest");
            Tell("looked round");
            int his = InRoom.Room.HostSeat;
            yield return IntoTheMatchOfTheRoom(null, "the match of the host");
            Tell("plays");

            yield return Told("hangs", 200f);
            yield return Until(() => Shell.Menu.Top is WaitScreen && MenuHas(UiText.LostHost(HostName)), 20f, "word that the host is lost");
            yield return Judge("code2-host-is-lost");
            yield return TheStageOnceMore("code2-new-host", HostName, said: false);
            float open = -1f;
            yield return Try(() => InRoom.Door != null && InRoom.Door.State == DoorState.Open, 40f, (ok, s) => open = ok ? s : -1f);
            Check("CODE", "the room is open again with the same code", InRoom.Code == code && open >= 0f, new Map { ["code"] = InRoom.Code, ["open after"] = open });
            Tell("took over");
            yield return Until(() => InRoom.Room.People == 2, 200f, "the old host");
            yield return Told("is back", 200f);
            Check("CODE", "the old host has the seat he had", InRoom.Room.Seats[his].Name == HostName && InRoom.Room.Seats[his].Holder == SeatHolder.Person && People == 2, InRoom.Room.Seats.Select(s => s.Holder + " " + s.Name).ToList());
            Tell("done");
        }

        /// <summary>Into the field for the code, and Enter on the button beside it. The clipboard belongs to whoever works on this machine.</summary>
        private IEnumerator TypeCode(string text)
        {
            var screen = (CoopScreen)Shell.Menu.Top;
            screen.Query<TextField>().AtIndex(1).value = text;
            yield return Frames(3);
            GzButton join = screen.Query<GzButton>().ToList().First(b => b.Title == UiText.Join);
            Check("CODE", "the button beside the field is ready, and nothing is wrong with the code", join.enabledInHierarchy && MenuHas(UiText.CodeNote), MenuTexts());
            join.Focus();
            yield return Press(Key.Enter);
        }
    }
}
#endif
