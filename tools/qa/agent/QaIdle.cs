#if QA_NEXT
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GameZombie.Client;
using GameZombie.Net;
using GameZombie.Sim;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace GameZombie.Qa
{
    /// <summary>
    /// Build 5.1 in a room: somebody comes late into a hard night with cards the host has not got, leaves the keyboard, holds nobody up,
    /// comes back, and is sent away in the end. Two starts of the game as in QaRoom.cs: "keeping" is the host, "leaving" the guest.
    /// </summary>
    public sealed partial class QaAgent
    {
        private const string HostName = "May 1", GuestName = "May 2";

        private RoomState TheRoom => Shell.Rooms.Session.Room;

        /// <summary>What has to be the same on both machines: the numbers of the night and the cards of the host (RP-05, RP-14).</summary>
        private string NightText() => "night " + Session.Stage.Variant.Difficulty + ", cards " + CardsIn(Session.Stage.Variant.CardPool) + ", rules " + ConfigHash.Of(View.Config, null).ToString("x16");

        private void CompareTheNight(string name, string when)
        {
            string there = File.ReadAllText(Signal(name)), here = NightText();
            Check("RP-05", when + " the guest plays with the same numbers as the host", there == here, new Map { ["host"] = there, ["guest"] = here });
        }

        // The host -----------------------------------------------------------------------------------------------------------------------------

        private IEnumerator Keeping()
        {
            yield return Until(() => Shell != null && Shell.Rooms.Session != null && Shell.Menu.Top is LobbyScreen, LoadTimeout, "the lobby");
            PlugIn();
            // Eleven cards, and the hard nights are open.
            Shell.Profile.Edit(p => { p.wins[RunVariant.Normal] = 1; p.lastDifficulty = RunVariant.Hard; });
            Shell.Rooms.TellNext();
            yield return Seconds(0.6f);
            Check("replay UI", "the host chooses the night in the lobby and reads that his cards are used", MenuHas(UiText.CardsOfHost) && UiText.Nights.All(MenuHas), MenuTexts());
            yield return Judge("room-lobby-host");
            MatchSession old = Session;
            yield return Press(Key.Enter);
            yield return Until(() => Session != null && Session != old && View != null && !Shell.IsLoading && View.Match.Tick > 60, LoadTimeout, "the first stage");
            Session.Controls.RestrictTo(Mine);
            _playsOn = true;
            Listen();
            _noZombies = true;
            Sim.Context.Debug.Invulnerable = true;
            Check("RP-05", "the host plays a hard night with his eleven cards", Session.Stage.Variant.Difficulty == RunVariant.Hard && CardOffersOf(Session.Stage.Variant.CardPool) == 11, NightText());
            Tell("night", NightText());
            Tell("started");

            // Somebody comes in the middle of it ------------------------------------------------------------------------------------------------
            yield return Told("guest is in", 240f);
            int guest = Enumerable.Range(1, 5).First(id => View.Survivor(id).IsHuman);
            _here["seat of the guest"] = guest;
            for (int id = 1; id < 6; id++) if (id != guest) Runner.SetBrain(id, new ScriptBrain());

            // One for him to shoot. The bot that may play for him later finds nobody any more.
            FindRoom(View.Level.Route[Mathf.Min(1, View.Level.Route.Count - 1)].Position, 10f, 16f, out _room, out _roomYaw);
            Put(guest, _room);
            NewZombie(Ahead(5f), _roomYaw + 180f, 0);
            Tell("shoot");
            yield return Told("has shot", 60f);
            NoZombies();

            // He leaves the keyboard ---------------------------------------------------------------------------------------------------------------------
            Put(0, Ahead(3f, 1f));
            _here["news"] = new List<string>();
            yield return Told("hands off", 30f);
            float from = Now, leaving = -1f, gone = -1f;
            bool tagged = false, told = false;
            for (float until = Now + 26f; Now < until && !(gone >= 0f && told && Now - from > gone + 1.5f);)
            {
                RoomSeat seat = TheRoom.Seats[guest];
                if (leaving < 0f && seat.Leaving) leaving = Now - from;
                if (gone < 0f && seat.Holder == SeatHolder.Idle) gone = Now - from;
                if (leaving >= 0f && !tagged && HudSays(UiText.LeavingTag))
                {
                    tagged = true;
                    yield return Shot("room-leaving-tag", 0.1f);
                }
                told |= HudSays(UiText.WentIdle(GuestName));
                yield return null;
            }
            yield return Shot("room-idle-host", 0f);
            Check("idle", "15 s without a touch: the team sees \"" + UiText.LeavingTag + "\"; 20 s: a bot plays and the team reads it", leaving >= 14.5f && leaving <= 16f && gone >= 19.5f && gone <= 21f && tagged && told,
                new Map { ["leaving after"] = leaving, ["bot after"] = gone, ["tag"] = tagged, ["news"] = told, ["hud"] = HudTexts() });
            // The bot walks after the team.
            Vector3 stood = View.Survivor(guest).Position;
            Vector3 next = View.Level.Route[Mathf.Min(2, View.Level.Route.Count - 1)].Position;
            if (NavMeshSpot(next, out Vector3 far)) Put(0, far);
            float walked = 0f;
            for (float until = Now + 12f; Now < until && walked < 3f;)
            {
                walked = Mathf.Max(walked, Flat(stood, View.Survivor(guest).Position));
                yield return null;
            }
            Check("idle", "the bot plays for him: it follows the team", walked >= 3f && View.Survivor(guest).IsHuman == false, new Map { ["metres"] = walked, ["person"] = View.Survivor(guest).IsHuman });
            Tell("come back");
            float returned = -1f;
            yield return Try(() => TheRoom.Seats[guest].Holder == SeatHolder.Person, 30f, (ok, s) => returned = ok ? s : -1f);
            yield return Try(() => HudSays(UiText.Returned(GuestName)), 2f, (ok, s) => Check("idle", "a key brings him back, and the team reads that as well", returned >= 0f && ok, HudTexts()));

            // He holds nobody up at the door of the safe room ----------------------------------------------------------------------------------------------
            yield return Told("hands off again", 60f);
            from = Now;
            if (Out.GateId > 0) OpenAtOnce(0);
            StandBeside(Out.Breaker, 1f, out Vector3 spot);
            Put(0, spot);
            TheWayIsClear();
            int since = _events.Count;
            yield return FacePoint(Out.Breaker);
            Hold(Key.E);
            yield return Until(() => View.Match.Phase == MatchPhase.Holdout, 10f, "the stand after the breaker");
            LetGo();
            // The end of the stand, a few seconds from now. He is asked about in vain in the meantime.
            yield return Until(() => Count(GameplayEventType.SafeDoorOpened, since) > 0, View.Match.HoldoutSeconds + 20f, "the door of the safe room");
            yield return Until(() => View.Gate(Out.GateId).Mode == GateMode.Open, 10f, "the roller door to be up");
            for (int id = 0; id < 6; id++) Put(id, id == guest ? OutsideTheRoom() : InTheRoomOf(id));
            bool idle = TheRoom.Seats[guest].Holder == SeatHolder.Idle;
            float inside = -1f;
            yield return Try(() => View.Run.State.Outside == 0, 30f, (ok, s) => inside = ok ? s : -1f);
            Check("idle", "whoever does nothing outside is brought in by his bot, so the door can be shut", idle && inside >= 0f && inside <= 20f, new Map { ["a bot plays for him"] = idle, ["inside after"] = inside });
            StandBeside(Out.Door, 0.9f, out spot, inside: true);
            Put(0, spot);
            yield return FacePoint(Out.Door);
            yield return Seconds(0.2f);
            Hold(Key.E);
            yield return Until(() => View.Match.Phase == MatchPhase.SafeRoom, 10f, "the door of the safe room to be shut");
            LetGo();
            for (int id = 1; id < 6; id++) if (id != guest) Runner.SetBrain(id, null);
            float shut = Now;
            yield return Seconds(0.5f);
            StandBeside(Out.RoadA, 1f, out spot, inside: true);
            Put(0, spot);
            yield return FacePoint(Out.RoadA);
            yield return Seconds(0.2f);
            yield return Tap(Key.E);
            old = Session;
            yield return TakeAllCards(() => Shell.IsLoading || Session != old || View.Match.Phase == MatchPhase.Ended);
            float over = -1f;
            yield return Try(() => Shell.IsLoading || Session != old || View.Match.Phase == MatchPhase.Ended, 60f, (ok, s) => over = ok ? Now - shut : -1f);
            Check("idle", "nor does he in the safe room: road and cards are chosen without him", over >= 0f && over <= 45f, new Map { ["seconds in the safe room"] = over });
            yield return NextStage(old);
            Sim.Context.Debug.Invulnerable = true;
            Tell("night 2", NightText());
            Check("idle", "the next stage does not wait for him either", TheRoom.Seats[guest].Holder == SeatHolder.Idle || TheRoom.Seats[guest].Holder == SeatHolder.Person, TheRoom.Seats[guest].Holder);
            yield return Told("compared", 120f);

            // And out ---------------------------------------------------------------------------------------------------------------------------------------------
            _playsOn = false;
            yield return Tap(Key.Escape, 0.06f);
            yield return Until(() => Shell.Menu.Top is PauseScreen, 5f, "the menu of the match");
            yield return Seconds(0.3f);
            Check("send away", "the menu of the host lists the players and offers to send the guest away", MenuHas(UiText.Players) && MenuHas(GuestName) && MenuHas(UiText.SendAway), MenuTexts());
            yield return Judge("room-menu-host");
            for (int i = 0; i < 12 && Plain(Focused()) != UiText.SendAway; i++) yield return Press(i % 4 < 3 ? Key.DownArrow : Key.RightArrow);
            bool reached = Plain(Focused()) == UiText.SendAway;
            Check("send away", "the keyboard reaches \"Mời ra\"", reached, Focused());
            if (!reached) Shell.Menu.Top.Query<GzButton>().ToList().First(b => b.Title == UiText.SendAway).Focus();
            yield return Frames(2);
            yield return Press(Key.Enter);
            Check("send away", "it asks first, and the safe answer has the focus", Shell.Menu.Top is ConfirmDialog && MenuHas(UiText.SendAwayAsk(GuestName)) && Focused() == UiText.Cancel, MenuTexts());
            yield return Judge("room-send-away");
            yield return Press(Key.RightArrow);
            yield return Press(Key.Enter);
            float free = -1f;
            yield return Try(() => TheRoom.Seats[guest].Holder == SeatHolder.Bot, 3f, (ok, s) => free = ok ? s : -1f);
            Check("send away", "at once a bot has the seat, and the match goes on", free >= 0f && free <= 1f && View.Match.Phase != MatchPhase.Ended, new Map { ["after"] = free });
            Tell("sent away");
            yield return Told("refused", 90f);
            yield return Seconds(1f);
            Check("send away", "he does not get in again", TheRoom.Seats.Skip(1).All(s => s.Holder == SeatHolder.Bot), TheRoom.Seats.Select(s => s.Holder + " " + s.Name).ToList());
        }

        private static bool NavMeshSpot(Vector3 wanted, out Vector3 spot)
        {
            bool found = UnityEngine.AI.NavMesh.SamplePosition(wanted, out UnityEngine.AI.NavMeshHit hit, 3f, UnityEngine.AI.NavMesh.AllAreas);
            spot = hit.position;
            return found;
        }

        // The guest ------------------------------------------------------------------------------------------------------------------------------------------------

        private IEnumerator Leaving()
        {
            yield return Until(() => Shell != null && Shell.Profile != null, LoadTimeout, "the game");
            // Every card there is: more than the host has.
            Shell.Profile.Edit(p => p.progress = Done(150));
            yield return Until(() => Shell.Rooms.Session != null, LoadTimeout, "the room");
            PlugIn();
            yield return Until(() => Session != null && View != null && !Shell.IsLoading && View.Match.Tick > 60 && !(Shell.Menu.Top is WaitScreen) && !(Shell.Menu.Top is LobbyScreen), 200f, "the match of the host");
            _me = Session.Hud.PlayerId;
            Session.Controls.RestrictTo(Mine);
            _playsOn = true;
            Listen();
            Check("CT room", "whoever comes late plays in the body of a bot", _me > 0 && View.Survivor(_me).IsHuman && Shell.Rooms.CameLate, _me);
            CompareTheNight("night", "in the middle of the match");
            uint pool = Session.Stage.Variant.CardPool;
            Check("RP-14", "he has all " + AllCards + " cards, but in this room those of the host count: none of " + string.Join(", ", ClosedAtFirst) + " is offered", CardOffersOf(Shell.OwnCards) == AllCards && CardOffersOf(pool) == 11 && ClosedAtFirst.All(c => !Has(pool, c)),
                new Map { ["own"] = CardsIn(Shell.OwnCards), ["here"] = CardsIn(pool) });
            ChallengeProgress before = Shell.Profile.Current.progress;
            Tell("guest is in");

            yield return Told("shoot", 60f);
            yield return Seconds(0.5f);
            int kills = Me.Stats.Kills, heads = Me.Stats.Headshots;
            for (float until = Now + 25f; Now < until && Me.Stats.Kills == kills;)
            {
                Vector3? head = NearestHead();
                if (head == null)
                {
                    yield return null;
                    continue;
                }
                _left = SteerTo(head.Value) < 0.5f && Mathf.Repeat(Now, 0.4f) < 0.1f;
                yield return null;
            }
            _left = false;
            _turn = Vector2.zero;
            _here["shot"] = new Map { ["kills"] = Me.Stats.Kills - kills, ["heads"] = Me.Stats.Headshots - heads };
            Tell("has shot");

            // The mouse alone keeps him there, and does not bring him back ---------------------------------------------------------------------------------
            yield return Seconds(1f);
            for (float until = Now + 17f; Now < until;)
            {
                yield return Nudge();
                yield return Seconds(1.8f);
                if (HudSays(UiText.StillThere)) break;
            }
            Check("idle", "whoever only looks around is there", !HudSays(UiText.StillThere), HudTexts());

            LetGo();
            _turn = Vector2.zero;
            Tell("hands off");
            float from = Now, asked = -1f, gone = -1f;
            var counted = new List<string>();
            for (float until = Now + 25f; Now < until && gone < 0f;)
            {
                if (asked < 0f && HudSays(UiText.StillThere)) asked = Now - from;
                foreach (string text in HudTexts().Where(t => t.StartsWith(Word("BOT sẽ chơi thay sau", "A BOT takes over in"), StringComparison.Ordinal))) if (!counted.Contains(text)) counted.Add(text);
                if (counted.Count == 3) yield return Shot("room-still-there", 0f);
                if (HudSays(UiText.BotPlaysForYou)) gone = Now - from;
                yield return null;
            }
            yield return Shot("room-bot-plays", 0.5f);
            List<object> problems = TextProblems(Session.Hud.Root);
            Check("idle", "he is asked after 15 s with the seconds going down, and after 20 s reads that a bot plays for him and how to come back", asked >= 14.5f && asked <= 17f && counted.Count >= 4 && gone >= 19.5f && gone <= 21.5f && HudSays(UiText.AnyKeyToReturn),
                new Map { ["asked after"] = asked, ["bot after"] = gone, ["said"] = counted, ["hud"] = HudTexts() });
            Check("AC-24", "every text of it fits", problems.Count == 0, problems);
            yield return Told("come back", 60f);
            yield return Nudge();
            yield return Seconds(1f);
            Check("idle", "a nudge of the mouse does not take him back", HudSays(UiText.BotPlaysForYou), HudTexts());
            int shots = _events.Count;
            float back = -1f;
            Hold(Key.S);
            yield return Try(() => !HudSays(UiText.BotPlaysForYou) && !HudSays(UiText.StillThere), 3f, (ok, s) => back = ok ? s : -1f);
            Vector3 stood = Me.Position;
            yield return Seconds(1.2f);
            float walked = Flat(stood, Me.Position);
            LetGo();
            Check("idle", "a key does, at once, and the survivor obeys again", back >= 0f && back <= 0.2f && walked > 0.8f && Count(GameplayEventType.ShotFired, shots, e => e.ActorId == _me) == 0, new Map { ["after"] = back, ["metres in 1.2 s"] = walked });

            // Away for good, through the safe room into the next stage --------------------------------------------------------------------------------------------
            yield return Seconds(1f);
            Tell("hands off again");
            MatchSession old = Session;
            yield return Until(() => Session != old && Session != null && View != null && !Shell.IsLoading && View.Match.Tick > 60, 400f, "the second stage, without a touch");
            _me = Session.Hud.PlayerId;
            Session.Controls.RestrictTo(Mine);
            _playsOn = true;
            Listen();
            yield return Shot("room-second-stage-idle", 0.5f);
            bool still = HudSays(UiText.BotPlaysForYou);
            yield return Told("night 2", 120f);
            CompareTheNight("night 2", "in the next stage");
            yield return Tap(Key.F, 0.1f);
            yield return Try(() => !HudSays(UiText.BotPlaysForYou), 2f, (ok, s) => Check("idle", "in the next stage the bot still plays, until he presses a key", still && ok, new Map { ["still a bot"] = still, ["after"] = s }));
            Tell("compared", "same");

            // Sent away ------------------------------------------------------------------------------------------------------------------------------------------------
            string address = _args.Text("-gz-join");
            yield return Told("sent away", 120f);
            yield return Until(() => !Shell.IsLoading && Shell.Menu.Top is MessageBox, 60f, "word that he has been sent away");
            Check("send away", "he reads who has done it and when he can come back", MenuHas(UiText.SentAway) && MenuHas(UiText.SentAwayNote), MenuTexts());
            yield return Judge("room-sent-away");
            ChallengeProgress now = Shell.Profile.Current.progress;
            Check("RP-14", "what he did in the room counts for his own challenges", now.CloseKills == before.CloseKills + 1, new Map { ["before"] = before.Headshots + "/" + before.CloseKills, ["now"] = now.Headshots + "/" + now.CloseKills, ["shot"] = _here["shot"] });
            yield return Press(Key.Enter);
            yield return Seconds(0.5f);
            Shell.Rooms.Join(address, address);
            yield return Until(() => Shell.Menu.Top is MessageBox, 30f, "the answer to another try");
            Check("send away", "another try is refused with the same words", MenuHas(UiText.SentAway), MenuTexts());
            Tell("refused");
        }

        /// <summary>A hand that moves the mouse a little.</summary>
        private IEnumerator Nudge()
        {
            for (float until = Now + 0.2f; Now < until;)
            {
                _turn = new Vector2(6f, 0f);
                yield return null;
            }
        }

        private Vector3? NearestHead()
        {
            float least = 30f;
            Vector3? head = null;
            for (int slot = 0; slot < View.Zombies.Capacity; slot++)
            {
                ZombieState zombie = View.Zombies.Get(slot);
                if (zombie.Mode == ZombieMode.Inactive || Flat(zombie.Position, Me.Position) >= least) continue;
                least = Flat(zombie.Position, Me.Position);
                head = zombie.Position + Vector3.up * 1.62f;
            }
            return head;
        }
    }
}
#endif
