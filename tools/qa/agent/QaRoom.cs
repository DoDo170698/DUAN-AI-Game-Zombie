#if QA_RUN
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GameZombie.Client;
using GameZombie.Sim;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace GameZombie.Qa
{
    /// <summary>
    /// A run with a friend: two starts of the built game on this machine, a host ("hosting") and a guest ("visiting"), over UDP. They tell each
    /// other with empty files how far they are, because each can only judge its own screen (-qa-signal: beginning of the names).
    /// </summary>
    public sealed partial class QaAgent
    {
        /// <summary>The survivor of this machine. Zero everywhere but in the game of a guest.</summary>
        private int _me;

        private string Signal(string name) => _args.Text("-qa-signal") + "." + name;
        private void Tell(string name, string text = "") => File.WriteAllText(Signal(name), text);
        private IEnumerator Told(string name, float timeout) => Until(() => File.Exists(Signal(name)), timeout, "the other game to say \"" + name + "\"");

        private IEnumerator InTheRoom()
        {
            yield return Until(() => Shell != null && Shell.Rooms.Session != null, LoadTimeout, "the room");
            PlugIn();
            yield return Until(() => Session != null && !(Shell.Menu.Top is LobbyScreen), 900f, "the first stage of the room");
            bool waited = false;
            float from = Now;
            // Whoever is first sees why nothing moves yet.
            yield return Until(() =>
            {
                if (Shell.Menu.Top is WaitScreen) waited |= MenuSays(Plain(UiText.WaitingForTeam)) || MenuSays(Plain(UiText.WaitingForHost));
                return View != null && !Shell.IsLoading && View.Match.Tick > 60 && !(Shell.Menu.Top is WaitScreen);
            }, 400f, "the match to begin for both");
            _here["had to wait for the other one"] = waited;
            _here["seconds until it began"] = Now - from;
            _me = Session.Hud.PlayerId;
            _here["survivor of this machine"] = _me;
            Session.Controls.RestrictTo(Mine);
            // Two windows take the focus from each other, and whoever loses it finds the menu open.
            _playsOn = true;
            Listen();
            _events.Clear();
            Check("CT room", "the room plays the first stage of a run, in its scene, with two people and four bots", Session.Stage.Exists && Trip.Stage == 0 && Trip.StageCount == Stages &&
                SceneManager.GetActiveScene().name.StartsWith("Stage_", StringComparison.Ordinal) && Enumerable.Range(0, 6).Count(id => View.Survivor(id).IsHuman) == 2,
                new Map { ["scene"] = SceneManager.GetActiveScene().name, ["stage"] = Trip.Stage, ["people"] = Enumerable.Range(0, 6).Where(id => View.Survivor(id).IsHuman).ToList() });
        }

        /// <summary>What everybody has, to compare both machines.</summary>
        private string TeamText()
        {
            var parts = new List<string> { "stage " + Trip.Stage + " of " + Trip.Seed + " doors " + Trip.Plan.Doors + " mark " + Trip.Plan.Mark };
            for (int id = 0; id < 6; id++)
            {
                SurvivorState s = View.Survivor(id);
                parts.Add(id + ": " + s.Health + " HP " + s.Medkits + " kits " + s.Primary.Id + " " + s.Primary.Magazine + "/" + s.Primary.Reserve + " cards " + View.Cards.Hand(id).Owned + (s.IsHuman ? " person" : ""));
            }
#if QA_NEXT
            parts.Add(NightText());
#endif
            return string.Join("\n", parts);
        }

        private IEnumerator Hosting()
        {
#if QA_NEXT
            // Before the guest is there, and with him the match: an easy night for both.
            yield return Until(() => Shell != null && Shell.Rooms.Session != null, LoadTimeout, "the room");
            Shell.Profile.Edit(p => p.lastDifficulty = RunVariant.Easy);
            Shell.Rooms.TellNext();
#endif
            yield return InTheRoom();
            _noZombies = true;
            int guest = Enumerable.Range(1, 5).First(id => View.Survivor(id).IsHuman);
            for (int id = 1; id < 6; id++) if (id != guest) Runner.SetBrain(id, new ScriptBrain());
            yield return Told("guest is in", 120f);

            // The guest dies and goes on as a bot -----------------------------------------------------------------------------------
            int from = _events.Count;
            for (int i = 0; i < 400 && View.Survivor(guest).Life != LifeState.Dead; i++)
            {
                Hurt(guest, 1000);
                yield return null;
            }
            Check("CT room", "the guest is dead", View.Survivor(guest).Life == LifeState.Dead, View.Survivor(guest).Life);
            Tell("you are dead");
            yield return Told("body taken", 60f);
            int body = Enumerable.Range(0, 6).FirstOrDefault(id => id != guest && View.Survivor(id).IsHuman && id != 0);
            Check("CT room", "after E the guest plays on in the body of a bot", Count(GameplayEventType.BodyTaken, from) == 1 && body > 0 && View.Survivor(body).Life == LifeState.Healthy, new Map { ["events"] = Count(GameplayEventType.BodyTaken, from), ["body"] = body });

            // The breaker, the stand in real time, the door ----------------------------------------------------------------------------
            TheWayIsClear();
            if (Out.GateId > 0) OpenAtOnce(0);
            StandBeside(Out.Breaker, 1f, out Vector3 spot);
            Put(0, spot);
            yield return FacePoint(Out.Breaker);
            Hold(Key.E);
            yield return Until(() => View.Match.Phase == MatchPhase.Holdout, 10f, "the stand after the breaker");
            LetGo();
            Tell("stand");
            yield return Until(() => Count(GameplayEventType.SafeDoorOpened, from) > 0, View.Match.HoldoutSeconds + 20f, "the door of the safe room");
            yield return Until(() => View.Gate(Out.GateId).Mode == GateMode.Open, 10f, "the roller door to be up");
            for (int id = 1; id < 6; id++) if (View.Survivor(id).Life != LifeState.Dead) Put(id, InTheRoomOf(id));
            StandBeside(Out.Door, 0.9f, out spot, inside: true);
            Put(0, spot);
            yield return FacePoint(Out.Door);
            yield return Seconds(0.3f);
            Hold(Key.E);
            yield return Until(() => View.Match.Phase == MatchPhase.SafeRoom, 10f, "the door of the safe room to be shut");
            LetGo();
            // The room waits for the cards of everybody, and only their own brains take some.
            for (int id = 1; id < 6; id++) if (!View.Survivor(id).IsHuman) Runner.SetBrain(id, null);
            yield return Seconds(0.5f);
            int mine = Enumerable.Range(1, 5).Where(id => View.Survivor(id).IsHuman).DefaultIfEmpty(guest).First();
            Check("CT room", "in the safe room the guest is back in his own body", mine == guest && View.Survivor(guest).Life == LifeState.Healthy, new Map { ["guest"] = guest, ["now"] = mine, ["life"] = View.Survivor(guest).Life });

            // Both choose road B: the guest stands at that board already --------------------------------------------------------------------
            StandBeside(Out.RoadB, 1f, out spot, inside: true);
            Put(guest, spot);
            StandBeside((Out.RoadA + Out.RoadB) * 0.5f, 1.5f, out spot, inside: true);
            Put(0, spot);
            Tell("choose");
            yield return Told("road chosen", 60f);
            Check("CT room", "the host sees the vote of the guest", (Trip.Votes >> (guest * 2) & 3) != 0 || Trip.Road != 0, new Map { ["votes"] = Trip.Votes, ["road"] = Trip.Road, ["hud"] = HudTexts() });
            yield return FacePoint(Out.RoadB);
            yield return Seconds(0.2f);
            yield return Tap(Key.E);
            yield return Try(() => Trip.Road == 2, 3f, (ok, s) => Check("CT room", "two of two take the second road", ok, Trip.Road));
            yield return Shot("trip2-host-room");
            MatchSession old = Session;
            yield return TakeAllCards(() => Shell.IsLoading || Session != old);
            yield return NextStage(old);
            string team = TeamText();
            Tell("team", team);
            yield return Told("compared", 200f);
            Check("CT room", "the cards and things of both are what they left the safe room with, on both machines", File.ReadAllText(Signal("compared")) == "same", File.ReadAllText(Signal("compared")));
            yield return Shot("trip2-host-second-stage", 0.5f);

            // The host leaves ------------------------------------------------------------------------------------------------------------------
            Shell.AbandonMatch();
            Tell("host has left");
            yield return Until(() => !Shell.IsLoading && Shell.Menu.Top is MainMenuScreen, LoadTimeout, "the menu of the host");
            yield return Told("back in the menu", 300f);
        }

        /// <summary>Tab and 1 until the stage is over. Somebody else may still choose.</summary>
        private IEnumerator TakeAllCards(Func<bool> done)
        {
            for (float until = Now + 60f; Now < until && !done();)
            {
                if (View == null || View.Match.Phase == MatchPhase.Ended)
                {
                    yield return null;
                    continue;
                }
                bool own = View.Cards.Hand(_me).Turns > 0, team = View.Cards.Team.Offer.Number != 0;
                if (!own && !team)
                {
                    yield return null;
                    continue;
                }
                if (!Session.Hud.Context.BoardOpen) yield return Tap(Key.Tab, 0.06f);
                yield return Seconds(0.5f);
                if (done()) yield break;
                if (!own && Board.Page != BoardPage.Vote)
                {
                    _scroll = -120f;
                    yield return Seconds(0.3f);
                }
                yield return Tap(Key.Digit1);
                yield return Seconds(1.1f);
            }
        }

        private IEnumerator NextStage(MatchSession old)
        {
            yield return Until(() => Shell.IsLoading || Session != old && Session != null, 60f, "the way to the second stage");
            float from = Now;
            yield return Seconds(1.6f);
            bool map = Shell.IsLoading && Labels(Curtain).Any(l => Plain(l.text) == Plain(UiText.Stage(1, Stages)));
            yield return Shot("trip2-map", 0f);
            yield return Until(() => Session != null && Session != old && View != null && !Shell.IsLoading && View.Match.Tick > 60 && !(Shell.Menu.Top is WaitScreen), 200f, "the second stage");
            _here["seconds into the second stage"] = Now - from;
            _me = Session.Hud.PlayerId;
            Session.Controls.RestrictTo(Mine);
            // Two windows take the focus from each other, and whoever loses it finds the menu open.
            _playsOn = true;
            Listen();
            Check("CT room", "both see the map on the way and the second stage follows by itself", map && Trip.Stage == 1 && Session.Stage.Stage == 1, new Map { ["map"] = map, ["stage"] = Trip.Stage, ["scene"] = SceneManager.GetActiveScene().name });
            if (Sim != null)
            {
                _noZombies = true;
                for (int id = 1; id < 6; id++) if (!View.Survivor(id).IsHuman) Runner.SetBrain(id, new ScriptBrain());
            }
        }

        private IEnumerator Visiting()
        {
            yield return InTheRoom();
            Tell("guest is in");
            yield return Shot("trip2-guest-begins", 0.5f);

            // Dead, and on again as a bot ----------------------------------------------------------------------------------------------------------
            yield return Told("you are dead", 180f);
            float told = -1f, offered = -1f;
            yield return Try(() => Me.Life == LifeState.Dead, 3f, (ok, s) => told = ok ? s : -1f);
            yield return Try(() => HudSays(UiText.TakeBody), 40f, (ok, s) => offered = ok ? s : -1f);
            yield return Shot("trip2-guest-dead");
            Check("CT room", "whoever dies is told that E lets him go on as a bot", told >= 0f && offered >= 0f, new Map { ["dead after"] = told, ["offered after"] = offered, ["hud"] = HudTexts() });
            int before = Session.Hud.PlayerId;
            yield return Tap(Key.E, 0.2f);
            float back = -1f;
            yield return Try(() => Session.Hud.PlayerId != before && View.Survivor(Session.Hud.PlayerId).Life == LifeState.Healthy, 3f, (ok, s) => back = ok ? s : -1f);
            _me = Session.Hud.PlayerId;
            Check("CT room", "E puts him into the body of a bot at once, and the HUD says whom he plays", back >= 0f && HudSays(UiText.YouControl(_me)), new Map { ["after"] = back, ["now"] = _me, ["hud"] = HudTexts() });
            Vector3 stood = Me.Position;
            Hold(Key.W);
            yield return Seconds(1f);
            LetGo();
            Check("CT room", "in that body he can walk", Flat(stood, Me.Position) > 1f, Flat(stood, Me.Position));
            yield return Shot("trip2-guest-as-a-bot");
            Tell("body taken");

            // The stand and the safe room -----------------------------------------------------------------------------------------------------------------
            yield return Told("stand", 60f);
            yield return Try(() => HudTexts().Any(t => t.StartsWith(Word("Cửa mở sau", "Door opens in"), StringComparison.Ordinal)), 2f, (ok, s) => Check("CT room", "the guest sees the time until the door opens", ok, HudTexts()));
            yield return Told("choose", 200f);
            yield return Try(() => View.Match.Phase == MatchPhase.SafeRoom && Session.Hud.PlayerId == _seat(), 3f, (ok, s) => Check("CT room", "in the safe room the guest has his own body again", ok, new Map { ["body"] = Session.Hud.PlayerId, ["seat"] = _seat() }));
            _me = Session.Hud.PlayerId;
            yield return FacePoint(Out.RoadB);
            yield return Seconds(0.3f);
            bool prompt = HudTexts().Any(t => Plain(t) == Plain(UiText.Prompt(InteractKind.TakeRoad, 1, View)));
            yield return Shot("trip2-guest-boards");
            yield return Tap(Key.E, 0.15f);
            float voted = -1f;
            yield return Try(() => HudSays(UiText.RoadVotes(0, true)) || (Trip.Votes >> (_me * 2) & 3) == 2, 2f, (ok, s) => voted = ok ? s : -1f);
            Check("CT room", "the guest votes for a road with E and sees that it counts", prompt && voted >= 0f, new Map { ["prompt"] = prompt, ["after"] = voted, ["votes"] = Trip.Votes, ["hud"] = HudTexts() });
            Tell("road chosen");
            MatchSession old = Session;
            yield return TakeAllCards(() => Shell.IsLoading || Session != old);
            yield return NextStage(old);
            yield return Told("team", 200f);
            yield return Seconds(0.5f);
            string there = File.ReadAllText(Signal("team")), here = TeamText();
            Check("CT room", "the guest has the same team in the second stage as the host: health, medkits, ammunition, cards, doors, mark", here == there, new Map { ["host"] = there.Split('\n'), ["guest"] = here.Split('\n') });
            Tell("compared", here == there ? "same" : "host:\n" + there + "\nguest:\n" + here);

            yield return Told("host has left", 120f);
#if QA_ONLINE
            // The room goes on without him ----------------------------------------------------------------------------------------------------------------------
            yield return TheStageOnceMore("trip2-new-host", HostName, said: true);
            string again = TeamText();
            Check("HOST", "the second stage begins with the cards the team had, and with the same doors and mark", CardsAndStage(again) == CardsAndStage(here), new Map { ["before"] = here.Split('\n'), ["now"] = again.Split('\n') });
            yield return Seconds(3f);
            Shell.AbandonMatch();
            yield return Until(() => !Shell.IsLoading && Shell.Menu.Top is MainMenuScreen, LoadTimeout, "the menu of the guest");
#else
            // The room closes ------------------------------------------------------------------------------------------------------------------------------------
            float closed = -1f;
            yield return Try(() => Shell.Menu.Top is MessageBox && MenuSays(UiText.HostLeft), 3f, (ok, s) => closed = ok ? s : -1f);
            Check("CT room", "when the host leaves, the guest reads \"" + UiText.HostLeft + "\" within a second", closed >= 0f && closed <= 1f, new Map { ["after"] = closed, ["top"] = Shell.Menu.Top?.GetType().Name });
            yield return Shot("trip2-host-left", 0.3f);
            yield return Press(Key.Enter);
            yield return Until(() => !Shell.IsLoading && Shell.Menu.Top is MainMenuScreen || Shell.Menu.Top is CoopScreen, LoadTimeout, "the menu of the guest");
            Check("CT room", "from there Enter leads to the menu", true);
#endif
            Tell("back in the menu");
        }

        /// <summary>The survivor that belongs to this machine, whichever body it plays at the moment.</summary>
        private int _seat() => Shell.Rooms.Session == null ? _me : Shell.Rooms.Session.Seat;
    }
}
#endif
