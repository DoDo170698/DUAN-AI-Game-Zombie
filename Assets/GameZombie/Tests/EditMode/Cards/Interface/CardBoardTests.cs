using GameZombie.Client;
using GameZombie.Sim;
using NUnit.Framework;

namespace GameZombie.Tests
{
    /// <summary>The board with the cards, from the keys to what is asked of the match (roguelite-run/04-ui-spec.md section 2.3).</summary>
    public class CardBoardTests
    {
        private const float Frame = 0.05f;

        private sealed class Table
        {
            public readonly MatchFixture Match;
            public readonly HudStage Stage;
            public readonly CardBoardLogic Board = new CardBoardLogic();
            public bool Allowed = true;

            public Table(System.Action<MatchFixture> change = null)
            {
                Match = CardKit.Calm(change: change);
                Stage = new HudStage(Match.Sim);
                Stage.Hands[0].RerollsLeft = 1;
            }

            public void Step(bool held = true, bool pressed = false, int number = 0, int page = 0, bool change = false, float dt = Frame) =>
                Board.Update(new PlayerInput { BoardHeld = held, BoardPressed = pressed, CardNumber = number, TurnPage = page, ChangeCards = change }, Stage, 0, Allowed, dt);

            public void PressTab() => Step(pressed: true);

            /// <summary>One press on a gamepad. The board was tapped open: nobody holds View and the cross with the same thumb.</summary>
            public void Pad(int step = 0, bool take = false, bool change = false, bool close = false, int page = 0) =>
                Board.Update(new PlayerInput { CardStep = step, TakeCard = take, ChangeCards = change, CloseBoard = close, TurnPage = page }, Stage, 0, Allowed, Frame);

            /// <summary>Down and up again at once.</summary>
            public void TapTab()
            {
                PressTab();
                Step(held: false);
            }

            public void Wait(float seconds, bool held = true)
            {
                for (float t = 0f; t < seconds - 0.001f; t += Frame) Step(held);
            }

            /// <summary>The match gives the card and deals the next offer, or none.</summary>
            public void Answer(CardId taken, bool another = false)
            {
                byte number = (byte)(Stage.Hands[0].Offer.Number + 1);
                Stage.Give(0, taken);
                Stage.Hands[0].Turns = 0;
                Stage.Hands[0].Offer = default;
                if (another) Stage.Offer(0, CardId.C08, CardId.C12, CardId.C13, number: number);
            }
        }

        private static Table WithOwn()
        {
            var t = new Table();
            t.Stage.Offer(0, CardId.C01, CardId.C14, CardId.C07);
            return t;
        }

        [Test]
        public void HoldingTheKeyShowsTheCardsOnlyWhileItIsDown()
        {
            Table t = WithOwn();
            t.PressTab();
            Assert.IsTrue(t.Board.IsOpen, "In the frame of the press.");
            t.Wait(2f);
            Assert.IsTrue(t.Board.IsOpen);
            t.Step(held: false);
            Assert.IsFalse(t.Board.IsOpen);
        }

        [Test]
        public void AShortPressLeavesThemOpenUntilTheNextOne()
        {
            Table t = WithOwn();
            t.PressTab();
            t.Step();
            t.Step(held: false);
            t.Wait(5f, held: false);
            Assert.IsTrue(t.Board.IsOpen);
            t.PressTab();
            Assert.IsFalse(t.Board.IsOpen);
            t.Wait(0.5f);
            Assert.IsFalse(t.Board.IsOpen, "Still the same press.");
            t.TapTab();
            t.Board.Close();
            t.Wait(0.5f, held: false);
            Assert.IsFalse(t.Board.IsOpen, "Esc.");
        }

        [Test]
        public void TheOwnCardsComeFirstThenTheVoteThenWhatEverybodyHas()
        {
            Table t = WithOwn();
            t.Stage.OfferTeam(CardId.D1, CardId.D2, CardId.D5);
            t.PressTab();
            Assert.AreEqual((BoardPage.Own, CardId.C01), (t.Board.Page, t.Board.Offer.A));
            t = new Table();
            t.Stage.OfferTeam(CardId.D1, CardId.D2, CardId.D5);
            t.PressTab();
            Assert.AreEqual((BoardPage.Vote, CardId.D1), (t.Board.Page, t.Board.Offer.A));
            t = new Table();
            t.PressTab();
            Assert.AreEqual(BoardPage.Team, t.Board.Page);
        }

        [Test]
        public void TheWheelGoesThroughThePagesThatHaveSomething()
        {
            Table t = WithOwn();
            t.PressTab();
            BoardPage Turn(int step)
            {
                t.Step(page: step);
                BoardPage page = t.Board.Page;
                t.Step(page: step);
                Assert.AreEqual(page, t.Board.Page, "One notch of a wheel can last several frames.");
                t.Wait(0.2f);
                return page;
            }
            Assert.AreEqual(BoardPage.Team, Turn(1), "There is no vote.");
            Assert.AreEqual(BoardPage.Own, Turn(1));
            t.Stage.OfferTeam(CardId.D1, CardId.D2, CardId.D5);
            Assert.AreEqual(BoardPage.Vote, Turn(1));
            Assert.AreEqual(BoardPage.Team, Turn(1));
            Assert.AreEqual(BoardPage.Vote, Turn(-1));
            Assert.AreEqual(BoardPage.Own, Turn(-1));
            Assert.AreEqual(BoardPage.Team, Turn(-1));
        }

        [Test]
        public void ANumberAsksForTheCardUntilTheMatchHasAnswered()
        {
            Table t = WithOwn();
            t.PressTab();
            t.Step(number: 2);
            Assert.AreEqual((CardAction.Take2, 1), (t.Board.Request, (int)t.Board.RequestOffer));
            Assert.AreEqual(1, t.Board.Waiting);
            t.Step(number: 3);
            t.Step(change: true);
            Assert.AreEqual(CardAction.Take2, t.Board.Request, "One thing at a time.");

            t.Answer(CardId.C14, another: true);
            t.Step(number: 1);
            Assert.AreEqual(CardAction.None, t.Board.Request);
            Assert.AreEqual((1, CardId.C14), (t.Board.Taken, t.Board.Offer.B), "The taken card stays for a moment.");
            t.Wait(CardBoardLogic.TakenSeconds - 2f * Frame);
            t.Step(number: 1);
            Assert.AreEqual((1, CardAction.None), (t.Board.Taken, t.Board.Request), "A quick second press must not take a card nobody has read.");
            t.Wait(2f * Frame);
            Assert.AreEqual((CardBoardLogic.NoCard, CardId.C08), (t.Board.Taken, t.Board.Offer.A));
            t.Step(number: 1);
            Assert.AreEqual((CardAction.Take1, 2), (t.Board.Request, (int)t.Board.RequestOffer));
        }

        [Test]
        public void AGamepadGoesToACardAndTakesIt()
        {
            Table t = WithOwn();
            t.TapTab();
            Assert.AreEqual((true, 0), (t.Board.IsOpen, t.Board.Chosen));
            t.Pad(step: -1);
            Assert.AreEqual(0, t.Board.Chosen, "At the end it stays.");
            t.Pad(step: 1);
            t.Pad(step: 1);
            t.Pad(step: 1);
            Assert.AreEqual(2, t.Board.Chosen);
            t.Pad(step: -1);
            Assert.AreEqual(CardAction.None, t.Board.Request, "Going there takes nothing.");
            t.Pad(take: true);
            Assert.AreEqual((CardAction.Take2, 1), (t.Board.Request, t.Board.Waiting));
            t.Answer(CardId.C14, another: true);
            t.Pad();
            t.Wait(CardBoardLogic.TakenSeconds + 0.1f, held: false);
            Assert.AreEqual((true, 0), (t.Board.IsOpen, t.Board.Chosen), "The next three begin at the first.");
            t.Pad(change: true);
            Assert.AreEqual(CardAction.Reroll, t.Board.Request);
            t.Pad(close: true);
            Assert.IsFalse(t.Board.IsOpen);
        }

        [Test]
        public void AGamepadPassesAnEmptyPlaceAndTurnsThePages()
        {
            var t = new Table();
            t.Stage.Offer(0, CardId.C01, CardId.None, CardId.C07);
            t.Stage.OfferTeam(CardId.D1, CardId.D2, CardId.D5);
            t.TapTab();
            t.Pad(step: 1);
            Assert.AreEqual(2, t.Board.Chosen);
            t.Pad(page: 1);
            Assert.AreEqual((BoardPage.Vote, 0), (t.Board.Page, t.Board.Chosen));
            t.Pad(step: 1);
            t.Pad(take: true);
            Assert.AreEqual(CardAction.Vote2, t.Board.Request);
            t.Pad(close: true);
            Assert.AreEqual((false, CardAction.Vote2), (t.Board.IsOpen, t.Board.Request), "The vote is on its way.");
            t = new Table();
            t.Pad(close: true);
            Assert.IsFalse(t.Board.IsOpen, "B does not open anything.");
        }

        [Test]
        public void LettingGoRightAfterThePickDoesNotLoseIt()
        {
            Table t = WithOwn();
            t.PressTab();
            t.Wait(0.3f);
            t.Step(number: 1);
            t.Step(held: false);
            Assert.IsFalse(t.Board.IsOpen);
            Assert.AreEqual(CardAction.Take1, t.Board.Request);
            t.Answer(CardId.C01);
            t.Step(held: false);
            Assert.AreEqual(CardAction.None, t.Board.Request);
            Assert.IsFalse(t.Board.IsOpen);
        }

        [Test]
        public void ARefusalOrNoAnswerPutsTheCardBack()
        {
            Table t = WithOwn();
            t.PressTab();
            t.Step(number: 1);
            t.Board.Rejected();
            t.Step();
            Assert.AreEqual((CardAction.None, CardBoardLogic.NoCard), (t.Board.Request, t.Board.Waiting));
            t.Step(number: 1);
            t.Wait(2.5f);
            Assert.AreEqual(CardAction.Take1, t.Board.Request);
            t.Wait(0.6f);
            Assert.AreEqual(CardAction.None, t.Board.Request);
            t.Step(number: 1);
            t.Stage.Down(0, 40f);
            t.Step();
            Assert.AreEqual((CardAction.None, false), (t.Board.Request, t.Board.IsOpen), "On the ground.");
        }

        [Test]
        public void ThreeOtherCardsCanBeAskedForOnce()
        {
            Table t = WithOwn();
            t.PressTab();
            t.Step(change: true);
            Assert.AreEqual((CardAction.Reroll, CardBoardLogic.OtherCards), (t.Board.Request, t.Board.Waiting));
            t.Stage.Offer(0, CardId.C08, CardId.C12, CardId.C15, number: 2);
            t.Stage.Hands[0].RerollsLeft = 0;
            t.Step();
            Assert.AreEqual((CardAction.None, CardBoardLogic.NoCard, CardId.C08), (t.Board.Request, t.Board.Taken, t.Board.Offer.A), "New cards show at once.");
            t.Step(change: true);
            Assert.AreEqual(CardAction.None, t.Board.Request);
            t.Stage.Hands[0].RerollsLeft = 1;
            t.Stage.Hands[0].Offer = default;
            t.Stage.OfferTeam(CardId.D1, CardId.D2, CardId.D5);
            t.Step();
            t.Step(change: true);
            Assert.AreEqual((BoardPage.Vote, CardAction.None), (t.Board.Page, t.Board.Request), "The cards of the team cannot be changed.");
        }

        [Test]
        public void AVoteCanBeChangedUntilItCloses()
        {
            var t = new Table();
            t.Stage.Survivors[1].IsHuman = true;
            t.Stage.OfferTeam(CardId.D1, CardId.D2, CardId.D5);
            t.PressTab();
            t.Step(number: 1);
            Assert.AreEqual((CardAction.Vote1, 0), (t.Board.Request, t.Board.Waiting));
            t.Stage.Vote(0, 0);
            t.Step(number: 1);
            Assert.AreEqual(CardAction.None, t.Board.Request, "Voted already.");
            t.Step(number: 3);
            Assert.AreEqual(CardAction.Vote3, t.Board.Request);
            t.Stage.Vote(0, 2);
            t.Wait(3f);
            Assert.IsTrue(t.Board.IsOpen && t.Board.Page == BoardPage.Vote, "Held open, the vote can be followed.");
            t.Stage.Give(0, CardId.D1);
            t.Stage.TeamCards.Offer = default;
            t.Step();
            Assert.AreEqual(0, t.Board.Taken, "What the team got, not what the player wanted.");
            t.Wait(CardBoardLogic.TakenSeconds);
            Assert.AreEqual(BoardPage.Team, t.Board.Page);
        }

        [Test]
        public void AnEmptyPlaceAndTheLastPageHaveNothingToTake()
        {
            var t = new Table();
            t.Stage.Offer(0, CardId.C12, CardId.C13, CardId.None);
            t.PressTab();
            t.Step(number: 3);
            Assert.AreEqual(CardAction.None, t.Board.Request);
            t.Step(page: 1);
            Assert.AreEqual(BoardPage.Team, t.Board.Page);
            t.Step(number: 1);
            Assert.AreEqual(CardAction.None, t.Board.Request);
        }

        [Test]
        public void ABoardThatWasTappedOpenGivesTheKeysBackWhenItsWorkIsDone()
        {
            Table t = WithOwn();
            t.TapTab();
            t.Step(held: false, number: 1);
            t.Answer(CardId.C01);
            t.Step(held: false);
            Assert.AreEqual((true, 0), (t.Board.IsOpen, t.Board.Taken));
            t.Wait(CardBoardLogic.TakenSeconds + Frame, held: false);
            Assert.IsFalse(t.Board.IsOpen);

            t = WithOwn();
            t.Stage.OfferTeam(CardId.D1, CardId.D2, CardId.D5);
            t.Stage.Survivors[1].IsHuman = true;
            t.TapTab();
            t.Step(held: false, number: 1);
            t.Answer(CardId.C01);
            t.Wait(CardBoardLogic.TakenSeconds + 2f * Frame, held: false);
            Assert.AreEqual((true, BoardPage.Vote), (t.Board.IsOpen, t.Board.Page), "The vote is still open.");
            t.Step(held: false, number: 2);
            t.Stage.Vote(0, 1);
            t.Wait(0.6f, held: false);
            Assert.IsTrue(t.Board.IsOpen, "Time to see the vote arrive.");
            t.Wait(0.4f, held: false);
            Assert.IsFalse(t.Board.IsOpen);

            t = WithOwn();
            t.PressTab();
            t.Step(number: 1);
            t.Answer(CardId.C01);
            t.Wait(3f);
            Assert.AreEqual((true, BoardPage.Team), (t.Board.IsOpen, t.Board.Page), "Whoever holds the key decides.");
            var looking = new Table();
            looking.TapTab();
            looking.Wait(5f, held: false);
            Assert.IsTrue(looking.Board.IsOpen, "Opened to read, not to pick.");
        }

        [Test]
        public void NobodyPicksOnTheGroundAndTheDeadOnlyLook()
        {
            Table t = WithOwn();
            t.PressTab();
            t.Stage.Down(0, 40f);
            t.Step();
            Assert.AreEqual((false, false), (t.Board.IsOpen, t.Board.MayOpen));
            t.PressTab();
            Assert.IsFalse(t.Board.IsOpen);
            t.Stage.Survivors[0].Life = LifeState.Dead;
            t.PressTab();
            Assert.AreEqual((true, BoardPage.Team), (t.Board.IsOpen, t.Board.Page));
            t.Step(page: 1);
            t.Step(number: 1);
            Assert.AreEqual((BoardPage.Team, CardAction.None), (t.Board.Page, t.Board.Request));
        }

        [Test]
        public void AMenuInFrontClosesItAndWithoutTheRogueliteItNeverOpens()
        {
            Table t = WithOwn();
            t.PressTab();
            t.Allowed = false;
            t.Step();
            Assert.IsFalse(t.Board.IsOpen);
            t.PressTab();
            Assert.IsFalse(t.Board.IsOpen || t.Board.MayOpen);
            var off = new Table(f => f.Config.Roguelite.enabled = false);
            off.PressTab();
            Assert.IsFalse(off.Board.IsOpen || off.Board.MayOpen);
        }

        // From the keys to the match ---------------------------------------------------------------

        /// <summary>A player at the keys of a real match.</summary>
        private sealed class Player
        {
            public readonly MatchFixture Match;
            public readonly CardBoardLogic Board = new CardBoardLogic();
            private readonly HumanBrain _brain = new HumanBrain(0f, 0f);
            private readonly int _ticks, _frames;
            private int _frame, _read;

            /// <param name="ticks">Steps of the match in so many frames.</param>
            public Player(int ticks, int frames, System.Action<MatchFixture> change = null)
            {
                (_ticks, _frames) = (ticks, frames);
                Match = CardKit.Match(change: change);
                Match.Sim.SetBrain(0, _brain);
            }

            public uint Owned => Match.Hand(0).Owned;

            public void Frame(PlayerInput keys)
            {
                _brain.Sample(keys);
                Board.Update(keys, Match.Sim, 0, true, SimTime.TickSeconds * _ticks / _frames);
                _brain.Choose(Board.Request, Board.RequestOffer);
                if (++_frame % _frames != 0) return;
                Match.Ticks(_ticks);
                for (; _read < Match.Log.Count; _read++)
                    if (Match.Log[_read].Type == GameplayEventType.CommandRejected && Match.Log[_read].Param == (byte)RejectReason.CardGone) Board.Rejected();
            }

            /// <summary>Holds Tab, and one more key for a moment.</summary>
            public void Pick(int number = 0, bool change = false)
            {
                Frame(new PlayerInput { BoardHeld = true, BoardPressed = !Board.IsOpen });
                Frame(new PlayerInput { BoardHeld = true, CardNumber = number, ChangeCards = change });
                Wait(0.1f);
            }

            public void Wait(float seconds, bool held = true)
            {
                int frames = UnityEngine.Mathf.CeilToInt(seconds * SimTime.TicksPerSecond * _frames / _ticks);
                for (int i = 0; i < frames; i++) Frame(new PlayerInput { BoardHeld = held });
            }
        }

        [TestCase(1, 1)]
        [TestCase(5, 1)]
        [TestCase(1, 4)]
        public void FromTheKeysToTheHandAtAnyFrameRate(int ticks, int frames)
        {
            var player = new Player(ticks, frames);
            MatchFixture match = player.Match;
            player.Wait(0.2f, held: false);
            CardOffer first = match.Hand(0).Offer;
            player.Pick(change: true);
            CardOffer changed = match.Hand(0).Offer;
            Assert.AreNotEqual(first.Number, changed.Number);
            Assert.AreEqual(0, match.Hand(0).RerollsLeft);
            player.Pick(number: 2);
            Assert.AreEqual(CardKit.Bit(changed.B), player.Owned, "Exactly the card at that place.");
            Assert.AreEqual((0, 1), ((int)match.Hand(0).Turns, player.Board.Taken));

            match.OpenCabinet(0);
            match.OpenCabinet(1);
            player.Wait(1f);
            Assert.AreEqual((BoardPage.Own, 2), (player.Board.Page, (int)match.Hand(0).Turns));
            CardOffer second = match.Hand(0).Offer;
            player.Pick(number: 1);
            Assert.IsTrue(match.Owns(0, second.A));
            player.Pick(number: 1);
            Assert.AreEqual(1, match.Hand(0).Turns, "The key came while the taken card was still on show.");
            player.Wait(0.6f);
            CardOffer third = match.Hand(0).Offer;
            player.Pick(number: 3);
            Assert.AreEqual(CardKit.Bit(changed.B) | CardKit.Bit(second.A) | CardKit.Bit(third.C), player.Owned);

            // One player alone votes for the whole team, and the vote is over at once.
            player.Wait(0.6f);
            Assert.AreEqual(BoardPage.Vote, player.Board.Page);
            CardOffer team = match.TeamCards().Offer;
            player.Pick(number: 3);
            Assert.AreEqual(CardKit.Bit(team.C), match.TeamCards().Owned);
            Assert.AreEqual(0, match.Rejections(RejectReason.CardGone) + match.Rejections(RejectReason.WrongState));
        }

        private sealed class Room : IRunView
        {
            public RunViewState Now = new RunViewState { VoteLeft = -1f, SafeLeft = -1f };
            public ref readonly RunViewState State => ref Now;
        }

        [Test]
        public void TheCardsOpenOnceWhenTheRoadIsTaken()
        {
            (Table, Room) Begin(bool own, bool team)
            {
                var t = new Table();
                var room = new Room();
                t.Stage.Run = room;
                t.Stage.Now.Phase = MatchPhase.SafeRoom;
                if (own) t.Stage.Offer(0, CardId.C01, CardId.C14, CardId.C07);
                if (team) t.Stage.OfferTeam(CardId.D1, CardId.D2, CardId.D5);
                t.Step(held: false);
                Assert.IsFalse(t.Board.IsOpen, "The road comes first.");
                return (t, room);
            }
            (Table t, Room room) = Begin(own: true, team: true);
            room.Now.Road = 1;
            t.Step(held: false);
            Assert.AreEqual((true, BoardPage.Own), (t.Board.IsOpen, t.Board.Page));
            t.Wait(5f, held: false);
            Assert.IsTrue(t.Board.IsOpen, "It waits for the player.");
            t.TapTab();
            t.Wait(5f, held: false);
            Assert.IsFalse(t.Board.IsOpen, "Once.");

            (t, room) = Begin(own: true, team: true);
            room.Now.Road = 1;
            t.Step(held: false);
            t.Step(held: false, number: 1);
            t.Step(held: false, change: true);
            Assert.AreEqual((true, CardAction.None), (t.Board.IsOpen, t.Board.Request), "Pressed for the gun, not for the card.");
            t.Wait(CardBoardLogic.SettleSeconds, held: false);
            t.Step(held: false, number: 1);
            Assert.AreEqual(CardAction.Take1, t.Board.Request);

            (t, room) = Begin(own: false, team: true);
            room.Now.Road = 2;
            t.Step(held: false);
            Assert.AreEqual((true, BoardPage.Vote), (t.Board.IsOpen, t.Board.Page));
            t.Stage.TeamCards.Turns = 0;
            t.Stage.TeamCards.Offer = default;
            t.Wait(1f, held: false);
            Assert.IsFalse(t.Board.IsOpen, "Nothing is left to pick.");

            (t, room) = Begin(own: false, team: false);
            room.Now.Road = 1;
            t.Step(held: false);
            Assert.IsFalse(t.Board.IsOpen, "There was nothing to pick.");

            (t, room) = Begin(own: true, team: true);
            t.Allowed = false;
            room.Now.Road = 1;
            t.Step(held: false);
            t.Allowed = true;
            t.Step(held: false);
            Assert.IsFalse(t.Board.IsOpen, "Not under a menu, and not after it.");

            (t, room) = Begin(own: true, team: true);
            t.PressTab();
            room.Now.Road = 1;
            t.Wait(1f);
            t.Step(held: false);
            Assert.IsFalse(t.Board.IsOpen, "Held open by the player, it closes with the key.");
        }

        [Test]
        public void TheGoalOfTheSafeRoomNamesTheKeyAndTheMissingCards()
        {
            var t = new Table();
            t.Stage.Run = new Room { Now = new RunViewState { StageCount = 4, Road = 1, VoteLeft = -1f, SafeLeft = -1f } };
            t.Stage.Now.Phase = MatchPhase.SafeRoom;
            t.Stage.Offer(0, CardId.C01, CardId.C14, CardId.C07);
            t.Stage.OfferTeam(CardId.D1, CardId.D2, CardId.D5);
            var tracker = new ObjectiveTracker();
            string Words(string key) => UiText.Objective(tracker.Evaluate(t.Stage, 0), key);
            Assert.AreEqual("Tab: chọn thẻ của bạn", Words("Tab"));
            t.Stage.Hands[0].Turns = 0;
            Assert.AreEqual("F1: bầu thẻ của đội", Words("F1"));
            t.Stage.Vote(0, 1);
            Assert.AreEqual("Chờ cả đội chọn thẻ", Words("Tab"));
            Assert.IsTrue(CardRowPanel.WordsStay(t.Stage, 100f));
            t.Stage.Now.Phase = MatchPhase.Advancing;
            Assert.AreEqual((true, false), (CardRowPanel.WordsStay(t.Stage, 29f), CardRowPanel.WordsStay(t.Stage, 31f)));
        }

        [Test]
        public void BetweenTwoWishesThereIsAStepWithoutOne()
        {
            var match = new MatchFixture();
            var brain = new HumanBrain(0f, 0f);
            (CardAction, int) Think()
            {
                SurvivorCommand command = brain.Think(new BrainContext(match.Sim, 0, SimTime.TickSeconds));
                return (command.Card, command.CardOffer);
            }
            brain.Choose(CardAction.Vote1, 3);
            Assert.AreEqual((CardAction.Vote1, 3), Think());
            Assert.AreEqual((CardAction.Vote1, 3), Think(), "Until the next call.");
            // Answered and asked again before the next step: the match must see that it is a new wish.
            brain.Choose(CardAction.None, 0);
            brain.Choose(CardAction.Vote1, 3);
            Assert.AreEqual((CardAction.None, 0), Think());
            Assert.AreEqual((CardAction.Vote1, 3), Think());
            brain.Blocked = true;
            brain.Choose(CardAction.Vote2, 3);
            Assert.AreEqual((CardAction.None, 0), Think());
        }
    }
}
