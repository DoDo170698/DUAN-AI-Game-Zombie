using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GameZombie.Client;
using GameZombie.Host;
using GameZombie.Net;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace GameZombie.Tests
{
    /// <summary>Who leaves the keyboard for a while, and who is asked to leave.</summary>
    public partial class CoopFlowTests
    {
        private ITransport _line;

        /// <summary>Sealed, like every line to a host.</summary>
        private static ITransport LineTo(string address) => new SealedLine(UdpTransport.Join(address), false);

        private RoomSeat Seat(int id) => _shell.Rooms.Session.Room.Seats[id];
        private List<GzButton> Buttons(string title) => _shell.Menu.Top.Query<GzButton>().ToList().Where(b => b.Title == title && InterfaceFlowTests.Visible(b)).ToList();
        private bool MenuSays(string text) => Says(_shell.Menu.Top, text);
        private bool HudSays(string text) => Says(Match.Hud.Root, text);
        private static bool Says(VisualElement root, string text) => root.Query<Label>().ToList().Any(l => l.text.Contains(text) && InterfaceFlowTests.Visible(l));

        /// <summary>A room of this machine with Mai in the lobby.</summary>
        private IEnumerator OpenRoom()
        {
            _shell.Menu.Open(new CoopScreen(_shell));
            yield return null;
            Assert.IsTrue(_shell.Rooms.Create(localNetwork: false));
            _guest = new RoomClient(_line = LineTo(_shell.Rooms.Session.Address), _shell.Rooms.RulesHash, "Mai");
            yield return Until(() => _shell.Rooms.Session.Room.People == 2, "the guest comes in", 5f);
            yield return null;
        }

        /// <summary>The match of that room. Mai watches it, so nobody waits for her. She gives no commands at all, and that is not the same as being asleep.</summary>
        private IEnumerator StartMatch()
        {
            _shell.Rooms.StartMatch();
            yield return Until(() => !_shell.IsLoading && Match != null && Match.Runner.View != null && _guest.Room.Phase == RoomPhase.Match, "the match starts");
            MatchPlace place = Match.Runner.Place;
            _guest.Match = new NetClient(place.Config, place.Level, (packet, length) => _line.Send(0, packet, length), _guest.Ticket, round: _guest.Room.Round, stage: _guest.Room.Run);
            yield return Until(() => !Match.Runner.Held && Match.Runner.View.Match.Tick > 0u && _shell.Menu.Count == 0, "the match runs", 10f);
        }

        /// <summary>Nobody touches the keys of this machine during a test run.</summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator ABotPlaysForTheHostUntilTheMenuCloses()
        {
            yield return OpenRoom();
            yield return StartMatch();
            IMatchView view = Match.Runner.View;
            Match.Runner.SpeedMultiplier = 6f;
            yield return Until(() => HudSays(UiText.StillThere), "the player is asked", 10f);
            // The clock of the match stands still for the picture.
            Match.Runner.SpeedMultiplier = 0f;
            Assert.AreEqual((true, true), (Seat(0).Leaving, view.Survivor(0).IsHuman));
            yield return InterfaceFlowTests.Picture(_shell, "coop-still-there");
            Match.Runner.SpeedMultiplier = 6f;
            yield return Until(() => HudSays(UiText.BotPlaysForYou), "a bot takes over", 10f);
            Match.Runner.SpeedMultiplier = 1f;
            Assert.AreEqual((SeatHolder.Idle, false), (Seat(0).Holder, view.Survivor(0).IsHuman));
            Assert.IsFalse(HudSays(UiText.StillThere));
            yield return InterfaceFlowTests.Picture(_shell, "coop-bot-plays");

            _shell.OpenPause();
            uint tick = view.Match.Tick;
            yield return Until(() => view.Match.Tick > tick + 20u, "the match goes on behind the menu", 5f);
            Assert.IsTrue(MenuSays(UiText.BotBehindMenu));
            Assert.IsFalse(HudSays(UiText.BotPlaysForYou), "Once is enough.");
            Assert.IsFalse(view.Survivor(0).IsHuman, "Who opens the menu does not play.");
            _shell.Menu.CloseTop();
            yield return Until(() => view.Survivor(0).IsHuman && Seat(0).Holder == SeatHolder.Person, "the player is back", 2f);
            yield return null;
            Assert.IsFalse(HudSays(UiText.BotPlaysForYou) || HudSays(UiText.StillThere));
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator TheHostAsksSomebodyToLeave()
        {
            yield return OpenRoom();
            GzButton button = Buttons(UiText.SendAway).Single();
            button.Focus();
            _guest.Choose(1, secondCard: true);
            yield return Until(() => Seat(1).SecondCard, "the guest takes the other card", 5f);
            yield return null;
            yield return null;
            Assert.AreSame(button, Buttons(UiText.SendAway).Single());
            Assert.AreSame(button, button.focusController.focusedElement, "The rows were made anew, and the keyboard keeps its place.");
            yield return InterfaceFlowTests.Picture(_shell, "coop-lobby-host");

            yield return StartMatch();
            _shell.OpenPause();
            yield return null;
            Assert.IsTrue(MenuSays(UiText.Players) && MenuSays("Mai"));
            yield return InterfaceFlowTests.Picture(_shell, "coop-menu-host");
            button = Buttons(UiText.SendAway).Single();
            button.Focus();
            InterfaceFlowTests.Submit(button);
            yield return null;
            Assert.IsInstanceOf<ConfirmDialog>(_shell.Menu.Top);
            Assert.IsTrue(MenuSays(UiText.SendAwayAsk("Mai")) && MenuSays(UiText.BackAfterwards));
            yield return InterfaceFlowTests.Picture(_shell, "coop-send-away");
            Assert.AreEqual(2, _shell.Rooms.Session.Room.People);
            InterfaceFlowTests.Submit(Buttons(UiText.SendAway).Single());
            yield return Until(() => _guest.State == RoomClientState.Refused, "the guest is told", 2f);
            Assert.AreEqual((RejectCode.SentAway, SeatHolder.Bot, 1), (_guest.RejectCode, Seat(1).Holder, _shell.Rooms.Session.Room.People));
            yield return null;
            yield return null;
            Assert.IsInstanceOf<PauseScreen>(_shell.Menu.Top);
            Assert.IsFalse(MenuSays(UiText.Players), "Alone there is nobody to list.");
            Assert.IsEmpty(Buttons(UiText.SendAway));
            Assert.AreSame(_shell.Menu.Top.FirstFocus, _shell.Menu.Top.focusController.focusedElement, "The button is gone, the keyboard is not lost.");
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator AGuestHasNoSuchButtonAndLearnsWhyHeIsOut()
        {
            using var host = new RoomHost(new SealedLine(UdpTransport.Host(0, out int port), true), _shell.Rooms.RulesHash, "Lan");
            bool After(bool done)
            {
                host.Update(Time.unscaledDeltaTime);
                return done;
            }
            _shell.Menu.Open(new CoopScreen(_shell));
            _shell.Rooms.Join("127.0.0.1:" + port, "Lan");
            yield return Until(() => After(_shell.Menu.Top is LobbyScreen), "the lobby", 5f);
            yield return null;
            Assert.AreEqual(2, host.State.People);
            Assert.IsTrue(MenuSays("Lan"));
            Assert.IsEmpty(Buttons(UiText.SendAway));
            _shell.Menu.Open(new PauseScreen(_shell));
            yield return null;
            Assert.IsTrue(MenuSays(UiText.Players) && MenuSays("Lan"), "The menu of a match lists the same people.");
            Assert.IsEmpty(Buttons(UiText.SendAway));
            yield return InterfaceFlowTests.Picture(_shell, "coop-menu-guest");
            _shell.Menu.CloseTop();

            Assert.IsTrue(host.SendAway(host.State.Seats[1].Name));
            for (int visit = 0; visit < 3; visit++)
            {
                yield return Until(() => After(_shell.Menu.Top is MessageBox), "the reason", 5f);
                yield return null;
                Assert.IsTrue(MenuSays(UiText.SentAway) && MenuSays(UiText.SentAwayNote));
                Assert.AreEqual((true, 1), (_shell.Rooms.Session == null, host.State.People));
                if (visit == 0) yield return InterfaceFlowTests.Picture(_shell, "coop-sent-away");
                Assert.IsTrue(_shell.Menu.OnPausePressed());
                Assert.IsInstanceOf<CoopScreen>(_shell.Menu.Top);
                // Knocking again does not help, and neither does another room in between.
                if (visit == 1) _shell.Rooms.Join("127.0.0.1:27999", "x");
                if (visit < 2) _shell.Rooms.Join("127.0.0.1:" + port, "Lan");
            }
        }
    }
}
