#if QA_NEXT
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GameZombie.Client;
using GameZombie.Sim;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace GameZombie.Qa
{
    /// <summary>
    /// What build 5 left a player alone with: in the safe room nothing told him of his cards and of the vote of the team (L-26), and
    /// nothing showed which of the three speakers was open (L-25).
    /// </summary>
    public sealed partial class QaAgent
    {
        private bool BoardIsOpen => Session.Hud.Context.BoardOpen;

        private IEnumerator AloneInTheSafeRoom()
        {
            yield return Until(() => Shell != null && !Shell.IsLoading, LoadTimeout, "the game");
            RogueliteConfig rules = Shell.Config.Roguelite;
            yield return PlayStage(RunShortcut.To(1, 0, WeaponId.Rifle, Shell.Config, RunVariant.Usual), 1, quietBots: true, noZombies: true, safe: true);
            yield return IntoTheSafeRoom();
            yield return Seconds(0.6f);
            Check("safe room", "before the road is taken the cards stay closed and the goal asks for a road", !BoardIsOpen && HudSays(UiText.Objective(Goal.PickRoad)), HudTexts());

            StandBeside(Out.RoadA, 1f, out Vector3 spot, inside: true);
            Put(_me, spot);
            yield return FacePoint(Out.RoadA);
            yield return Seconds(0.2f);
            yield return Tap(Key.E);
            yield return Until(() => Trip.Road == 1, 3f, "the road");
            float opened = -1f;
            yield return Try(() => BoardIsOpen, 1f, (ok, s) => opened = ok ? s : -1f);
            Check("safe room", "with the road the cards open by themselves, at the own page", opened >= 0f && opened <= 0.2f && Board.Page == BoardPage.Own, new Map { ["after"] = opened, ["page"] = Board.Page });
            // Whoever was about to change his gun in this moment.
            uint cards = View.Cards.Hand(_me).Owned;
            byte before = View.Cards.Hand(_me).Offer.Number;
            yield return Tap(Key.Digit1, 0.06f);
            yield return Tap(Key.R, 0.06f);
            yield return Seconds(0.2f);
            Check("safe room", "1 and R in the moment in which the cards open by themselves take and change nothing", View.Cards.Hand(_me).Owned == cards && View.Cards.Hand(_me).Offer.Number == before && BoardIsOpen,
                new Map { ["cards"] = CardsIn(View.Cards.Hand(_me).Owned), ["offer"] = new Vector2(before, View.Cards.Hand(_me).Offer.Number), ["open"] = BoardIsOpen });
            yield return Shot("safe-cards-by-themselves", 0.3f);
            Fits("the cards that opened by themselves");

            yield return Tap(Key.Tab, 0.06f);
            yield return Seconds(3f);
            string own = UiText.Objective(Goal.PickCards, "Tab"), team = UiText.Objective(Goal.PickTeamCard, "Tab");
            Check("safe room", "closed with Tab they stay closed, and the goal names the key and what is missing", !BoardIsOpen && HudSays(own), HudTexts());
            yield return Shot("safe-goal-own-cards");
            Fits("the goal of the own cards");

            // Nobody hurries him with his own cards.
            byte offer = View.Cards.Team.Offer.Number;
            bool counted = false;
            yield return Advance(rules.aloneVoteSeconds + 30f, () => counted |= View.Cards.Team.VoteLeft >= 0f);
            yield return Frames(3);
            Check("safe room", "his own cards are never hurried", View.Match.Phase == MatchPhase.SafeRoom && !counted && View.Cards.Hand(_me).Turns > 0 && View.Cards.Team.Offer.Number == offer, new Map { ["phase"] = View.Match.Phase, ["a clock"] = counted, ["own turns"] = View.Cards.Hand(_me).Turns });

            for (int i = 0; i < 6 && View.Cards.Hand(_me).Turns > 0; i++)
            {
                if (!BoardIsOpen) yield return Tap(Key.Tab, 0.06f);
                yield return Seconds(0.5f);
                yield return Tap(Key.Digit1);
                yield return Until(() => Board.Request == CardAction.None, 3f, "the answer to the card");
                yield return Seconds(0.7f);
            }
            float from = Now;
            yield return Seconds(0.3f);
            Check("safe room", "after his last own card the open board goes on to the card of the team", View.Cards.Hand(_me).Turns == 0 && BoardIsOpen && Board.Page == BoardPage.Vote, new Map { ["own turns"] = View.Cards.Hand(_me).Turns, ["open"] = BoardIsOpen, ["page"] = Board.Page });
            yield return Shot("safe-cards-of-the-team");
            if (BoardIsOpen) yield return Tap(Key.Tab, 0.06f);
            yield return Seconds(0.4f);
            Check("safe room", "closed, the goal names the key and the card of the team", !BoardIsOpen && HudSays(team), HudTexts());

            // He does nothing more. The clock begins when his last own card is taken.
            float shown = -1f, over = -1f;
            uint had = View.Cards.Team.Owned;
            int first = 0;
            for (float until = Now + rules.aloneVoteSeconds + 10f; Now < until && over < 0f;)
            {
                string clock = HudTexts().FirstOrDefault(t => t.StartsWith(Word("Chốt thẻ đội sau", "Team card is set in"), StringComparison.Ordinal));
                if (clock != null && shown < 0f)
                {
                    shown = Now - from;
                    int.TryParse(new string(clock.Where(char.IsDigit).ToArray()), out first);
                    yield return Shot("safe-team-clock", 0f);
                    Fits("the clock of the team card");
                }
                if (Shell.IsLoading || View == null || View.Match.Phase == MatchPhase.Ended) over = Now - from;
                yield return null;
            }
            float warned = rules.aloneVoteSeconds - rules.aloneVoteWarnSeconds;
            Check("safe room", "alone and without a vote he is out after " + rules.aloneVoteSeconds + " s, with a clock for the last " + rules.aloneVoteWarnSeconds + " s", shown >= warned - 2f && shown <= warned + 2f && first >= rules.aloneVoteWarnSeconds - 1f && over >= rules.aloneVoteSeconds - 2f && over <= rules.aloneVoteSeconds + 3f,
                new Map { ["clock after"] = shown, ["from"] = first, ["over after"] = over });
            RunCarry carry = Shell.Run.Carry;
            Check("safe room", "and the team has its card all the same", carry != null && CardOffersOf(carry.TeamCards & ~had) == 1, carry == null ? "no run" : CardsIn(carry.TeamCards));
            yield return Until(() => !Shell.IsLoading, LoadTimeout, "the next stage");
            yield return ToTheMenu();
        }

        private void Fits(string what)
        {
            List<object> problems = TextProblems(Session.Hud.Root);
            Check("AC-24", what + ": every text fits, stays in the window and overlaps nothing", problems.Count == 0, problems);
        }

        /// <summary>Everybody inside, the door shut, the bots with their own brains again. No zombie is in the way.</summary>
        private IEnumerator IntoTheSafeRoom()
        {
            if (Out.GateId > 0) OpenAtOnce(0);
            StandBeside(Out.Breaker, 1f, out Vector3 spot);
            Put(_me, spot);
            yield return FacePoint(Out.Breaker);
            int from = _events.Count;
            Hold(Key.E);
            yield return Until(() => View.Match.Phase == MatchPhase.Holdout, 10f, "the stand after the breaker");
            LetGo();
            yield return Advance(View.Match.HoldoutSeconds + 5f, () => Count(GameplayEventType.SafeDoorOpened, from) > 0);
            yield return Until(() => View.Gate(Out.GateId).Mode == GateMode.Open, 10f, "the roller door to be up");
            for (int id = 0; id < View.SurvivorCount; id++) Put(id, InTheRoomOf(id));
            StandBeside(Out.Door, 0.9f, out spot, inside: true);
            Put(_me, spot);
            yield return FacePoint(Out.Door);
            yield return Seconds(0.2f);
            Hold(Key.E);
            yield return Until(() => View.Match.Phase == MatchPhase.SafeRoom, 10f, "the door of the safe room to be shut");
            LetGo();
            WakeBots();
        }

        /// <summary>The frame around the speaker that can be hurt: it has to be there, and around that one.</summary>
        private void MarkedSpeaker(string what)
        {
            object markers = Inside(Session.Hud, "_markers"), frame = Inside(markers, "_speaker");
            Rect around = (Rect)Inside(frame, "_around");
            VisualElement panel = ((VisualElement)frame).parent;
            Vector3 at = Session.Eyes.GetComponent<Camera>().WorldToViewportPoint(HisSpeaker);
            Rect whole = panel.worldBound;
            // Its own coordinates are those of the layer, from the top left corner.
            var there = new Vector2(at.x * Session.Hud.Root.worldBound.width - whole.x, (1f - at.y) * Session.Hud.Root.worldBound.height - whole.y);
            bool onScreen = at.z > 0f && at.x > 0.02f && at.x < 0.98f && at.y > 0.02f && at.y < 0.98f;
            Check("L-25", what + ": a frame is around the open speaker", !onScreen || Shown((VisualElement)frame) && around.Contains(there), new Map { ["speaker"] = there, ["frame"] = around, ["shown"] = Shown((VisualElement)frame), ["on the screen"] = onScreen });
        }
    }
}
#endif
