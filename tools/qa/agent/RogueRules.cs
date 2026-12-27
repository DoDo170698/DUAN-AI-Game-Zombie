#if QA_ROGUE
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Qa
{
    /// <summary>
    /// Slice 1 of the roguelite run against docs/team/roguelite-run/04-game-design.md: what every card does, what it costs and
    /// where it ends, cabinets, votes, the whistle and the three special zombies. The numbers are written here from the
    /// document on purpose, not read from the configuration: a configuration with old numbers has to be noticed.
    /// </summary>
    internal sealed partial class RogueRules
    {
        // 04-game-design.md 3.2, 3.3, 4 and 6.3, 03-architecture.md 3 for what the design leaves open.
        private const float Tick = SimTime.TickSeconds;
#if QA_RUN
        /// <summary>Slices 2 to 4 add five loud and quiet ones, each with a switch of its own.</summary>
        private IEnumerable<CardId> Personal => FirstSeven.Concat(new[]
        {
            CardId.C02, CardId.C03, CardId.C04, CardId.C05, CardId.C06,
#if QA_CARDS24
            CardId.C09, CardId.C10, CardId.C11, CardId.C16
#endif
        }.Where(c => _s.Sim.Config.Cards.Find(c).enabled));
        private static readonly CardId[] FirstSeven =
#else
        private static readonly CardId[] Personal =
#endif
            { CardId.C01, CardId.C07, CardId.C08, CardId.C12, CardId.C13, CardId.C14, CardId.C15 };
#if QA_CARDS24
        private IEnumerable<CardId> ForTeam => new[] { CardId.D1, CardId.D2, CardId.D5, CardId.D3, CardId.D4, CardId.D6, CardId.D7, CardId.D8 }.Where(c => _s.Sim.Config.Cards.Find(c).enabled);
#else
        private static readonly CardId[] ForTeam = { CardId.D1, CardId.D2, CardId.D5 };
#endif

        private readonly RogueStage _s;
        private readonly string _only;

        public RogueRules(RogueStage stage, string only = null) { _s = stage; _only = only; }

        /// <summary>One rule after the other. A rule that breaks is one failed check and the next one starts with a new match.</summary>
        public IEnumerator Run()
        {
            foreach (Func<IEnumerator> rule in new Func<IEnumerator>[]
            {
                Deal, Take, Change, WhileDown, BotsPick, ChosenBefore, Cabinet, Votes, Whistle,
                Voice, BackToBack, MagazineSwap, LeaveItToMe, Locksmith, LastRounds, Domino, SharedMeal, SharedAmmo, NobodyLeft,
                Helmet, Speaker, Mannequin,
#if QA_RUN
                NumbersOfHim, BossComes, WhomHeCounts, EndOfTheRoad, BossEars, Rings, SpeakersOfHim, Ammunition, WhoseBox, WaveOfHim, ThrownAbout, LongFight, Lured, TeamDown, HandOver, SomebodyMustCall, SameFight,
                Beat, LidOfThePot, Barefoot, Muffled, Breath, DownInFlight, NewCardsInTheDeck,
                GuardRound, GuardSees, GuardHears, GuardWhistle, GuardAndBots, Marks, Called,
                Roads, Stands, TheDoor, TheVote, TakenAlong, Borrowed, Beaten, ComingAndGoing, AtTheDoor,
#endif
#if QA_BEHIND
                RanPast, RanPastHim, ShelfOfTheRoom,
#endif
#if QA_CARDS24
                CoverForHim, HotBlood, NotDoneYet, LampOnHim, GateInAHurry, BellBefore, HornInTheStand, StashOfThree, SpreeAtTheStand, WholeDeck, DeedsThatCount,
#endif
#if QA_CABLE
                CableNumbers, CableChain, CableRainAndLight, CableIsPushed, CableDies, CableAndBots,
                PorterNumbers, PorterBasketsBreak, PorterSweeps, PorterAndBots, WhoComes,
#endif
#if QA_JOBS
                JobsAtTheStart, JobsAndDeath, JobsOfTheDays,
#endif
#if QA_WORDS
                WordsAreHeard, WordsForTheBots, WordForABandage,
#endif
#if QA_PAIRS
                PairsOfARun, LongerWarnings,
#endif
#if QA_CABLE
                PlansOfTheRuns,
#endif
#if QA_NEXT
                NewGunsAndCards, BladeAndSpecials
#endif
            })
            {
                string name = rule.Method.Name;
                if (_only != null && !_only.Split(',').Contains(name)) continue;
                var stack = new Stack<IEnumerator>();
                stack.Push(rule());
                string broken = null;
                while (stack.Count > 0 && broken == null)
                {
                    object current = null;
                    bool moved = false;
                    try
                    {
                        moved = stack.Peek().MoveNext();
                        if (moved) current = stack.Peek().Current;
                    }
                    catch (Exception error)
                    {
                        broken = error.ToString();
                    }
                    if (broken != null) break;
                    if (!moved) stack.Pop();
                    else if (current is IEnumerator inner) stack.Push(inner);
                    else yield return current;
                }
                if (broken != null) _s.Check("agent", "the rule " + name + " runs to its end", false, broken);
                yield return null;
            }
        }

        private static string Say(params object[] parts) => string.Join(" ", parts.Select(p => p is float f ? f.ToString("0.###") : p?.ToString() ?? "-"));
        private static CardId[] Cards(CardOffer offer) => new[] { offer.A, offer.B, offer.C };
        private static bool Same(CardOffer a, CardOffer b) => a.A == b.A && a.B == b.B && a.C == b.C;
        private static bool Close(float value, float wanted, float tolerance = 2.5f * Tick) => Mathf.Abs(value - wanted) <= tolerance;
        private static MatchSetup Setup(ulong seed, WeaponId primary = WeaponId.Rifle) => new MatchSetup { Seed = seed, HumanPrimary = primary };

        // Turns ---------------------------------------------------------------------------------------------------------

        private IEnumerator Deal()
        {
            var offers = new List<string>();
            bool good = true, sameAgain = false;
            CardOffer[] first = null;
            foreach (ulong seed in new ulong[] { 21, 21, 22, 23, 24 })
            {
                yield return _s.Begin(Setup(seed));
                _s.Ticks(2);
                CardOffer[] now = Enumerable.Range(0, 6).Select(id => _s.Hand(id).Offer).ToArray();
                for (int id = 0; id < 6; id++)
                {
                    HandState hand = _s.Hand(id);
                    good &= hand.Turns == 1 && hand.RerollsLeft == 1 && hand.Owned == 0u && hand.Offer.Number > 0 && Cards(hand.Offer).Distinct().Count() == 3 && Cards(hand.Offer).All(c => Personal.Contains(c));
                }
                good &= _s.TeamCards.Offer.Number == 0;
                offers.Add(seed + ": " + string.Join("/", Cards(now[0])) + "  " + string.Join("/", Cards(now[1])));
                if (first == null) first = now;
                else if (offers.Count == 2) sameAgain = now.Zip(first, Same).All(x => x);
            }
            _s.Check("RT-03", "a match begins with one turn for everybody: three different cards of his own, one change of cards, nothing for the team yet", good, string.Join(" | ", offers));
            _s.Check("RT-02", "the same seed deals the same cards", sameAgain);
        }

        private IEnumerator Take()
        {
            yield return _s.Begin(Setup(31));
            _s.Ticks(3);
            CardOffer mine = _s.Hand(0).Offer;
            CardOffer[] others = Enumerable.Range(1, 5).Select(id => _s.Hand(id).Offer).ToArray();
            _s.Put(0, _s.Room);
            _s.Orders[0].Yaw = _s.Yaw;
            _s.Ticks(2);
            Vector3 from = _s.S(0).Position;
            int shots = _s.Count(GameplayEventType.ShotFired);
            // Held for a while, as a finger does it, while walking and shooting.
            _s.Orders[0].Move = Vector2.up;
            _s.Orders[0].Buttons = CommandButtons.Fire;
            _s.Orders[0].Card = CardAction.Take2;
            _s.Orders[0].CardOffer = mine.Number;
            _s.Ticks(30);
            float walked = RogueStage.Flat(_s.S(0).Position, from);
            bool fired = _s.Count(GameplayEventType.ShotFired) > shots;
            HandState hand = _s.Hand(0);
            _s.Check("RT-05", "card 2 is taken once, however long the key is held; walking and shooting go on meanwhile",
                hand.Owned == RogueStage.Bit(mine.B) && hand.Turns == 0 && hand.Offer.Number == 0 && _s.Count(GameplayEventType.CardTaken, e => e.ActorId == 0 && e.Param == (byte)mine.B) == 1 && walked > 0.8f && fired,
                Say("offer", string.Join("/", Cards(mine)), "owned", hand.Owned, "turns", hand.Turns, "walked", walked, "fired", fired));
            _s.Release(0);
            int gone = _s.Rejections(RejectReason.CardGone, 0);
            _s.Card(0, CardAction.Take1, mine.Number);
            _s.Check("RT-05", "a press that comes too late, for an offer that is gone, takes nothing", _s.Hand(0).Owned == RogueStage.Bit(mine.B) && _s.Rejections(RejectReason.CardGone, 0) == gone + 1,
                Say("rejected", _s.Rejections(RejectReason.CardGone, 0) - gone));
            _s.Check("RT-03", "the cards of the others stay as they are when somebody takes one", Enumerable.Range(1, 5).All(id => Same(_s.Hand(id).Offer, others[id - 1])));
        }

        private IEnumerator Change()
        {
            yield return _s.Begin(Setup(32));
            _s.Ticks(3);
            CardOffer before = _s.Hand(0).Offer, menu = CardOffers.Personal(32, 0, 0, 1, 0u, _s.Sim.Config.Cards);
            _s.Card(0, CardAction.Reroll);
            HandState after = _s.Hand(0);
            _s.Check("RT-03", "one change gives three cards that were not there before, the same ones the menu would show, and keeps the turn",
                !Cards(before).Intersect(Cards(after.Offer)).Any() && Cards(after.Offer).Distinct().Count() == 3 && Same(after.Offer, menu) && after.Turns == 1 && after.RerollsLeft == 0,
                Say(string.Join("/", Cards(before)), "->", string.Join("/", Cards(after.Offer)), "menu", string.Join("/", Cards(menu))));
            _s.Card(0, CardAction.Reroll);
            _s.Check("RT-03", "there is no second change", Same(_s.Hand(0).Offer, after.Offer) && _s.Hand(0).Turns == 1 && _s.Rejections(RejectReason.CardGone, 0) == 1, Say("rejected", _s.Rejections(RejectReason.CardGone, 0)));
        }

        private IEnumerator WhileDown()
        {
            yield return _s.Begin(Setup(33));
            _s.Ticks(3);
            _s.Down(0);
            _s.Ticks(2);
            _s.Card(0, CardAction.Take1);
            bool waits = _s.Hand(0).Turns == 1 && _s.Hand(0).Owned == 0u && _s.Rejections(RejectReason.WrongState, 0) == 1;
            _s.S(0).Life = LifeState.Healthy;
            _s.S(0).Health = 35;
            _s.Card(0, CardAction.Take1);
            _s.Check("RT-05", "somebody who lies on the ground cannot pick, and his turn waits for him", waits && _s.Hand(0).Turns == 0 && _s.Hand(0).Owned != 0u, Say("turns", _s.Hand(0).Turns));
        }

        private IEnumerator BotsPick()
        {
            foreach (bool picks in new[] { true, false })
            {
                yield return _s.Begin(Setup(34));
                for (int id = 1; id < 6; id++) _s.SetBrain(id, null);
                _s.Run(5f);
                bool early = Enumerable.Range(1, 5).Any(id => _s.Hand(id).Owned != 0u);
                uint from = _s.Sim.Match.Tick;
                if (picks) _s.Card(0, CardAction.Take1);
                float seconds = _s.Until(() => Enumerable.Range(1, 5).All(id => _s.Hand(id).Owned != 0u), 30f);
                float at = SimTime.ToSeconds(_s.Sim.Match.Tick);
                bool one = Enumerable.Range(1, 5).All(id => _s.Hand(id).Turns == 0 && Personal.Count(c => _s.Owns(id, c)) == 1);
                // Drawing the special zombies is only for a bot among two that stay close (design 3.2, C12).
                int close = Enumerable.Range(1, 5).Count(id => _s.Owns(id, CardId.C07) || _s.Owns(id, CardId.C08));
                if (picks) _s.Check("RT-05", "bots let the player choose first and pick two seconds after him, one card each", !early && one && seconds > 1.8f && seconds < 2.6f, Say("after", seconds, "s"));
                else _s.Check("RT-05", "when the player does not choose, bots stop waiting after 30 s", !early && one && at > 29.5f && at < 31f, Say("at", at, "s, bots with a card for staying close", close));
            }
        }

        /// <summary>The card that was picked in the menu.</summary>
        private IEnumerator ChosenBefore()
        {
            var start = new StartCard[6];
            start[0] = new StartCard { Card = CardId.C13, RerollUsed = true };
            start[1] = new StartCard { Card = CardId.D1 };
            yield return _s.Begin(new MatchSetup { Seed = 35, HumanPrimary = WeaponId.Rifle, StartCards = start });
            _s.Ticks(2);
            _s.Check("RT-05", "a card picked in the menu is there from the start, without another turn, and a change used there is used up",
                _s.Hand(0).Owned == RogueStage.Bit(CardId.C13) && _s.Hand(0).Turns == 0 && _s.Hand(0).RerollsLeft == 0, Say("turns", _s.Hand(0).Turns, "changes", _s.Hand(0).RerollsLeft));
            _s.Check("RT-05", "a card of the team is no card for one survivor: he gets an ordinary turn", _s.Hand(1).Owned == 0u && _s.Hand(1).Turns == 1 && _s.TeamCards.Owned == 0u);
        }

        // Cabinets and votes --------------------------------------------------------------------------------------------

        private IEnumerator Cabinet()
        {
            yield return _s.Begin(Setup(41));
            _s.Ticks(3);
            _s.Card(0, CardAction.Take1);
            int count = _s.Sim.Level.Cabinets.Count;
            _s.Check("RT-10", "the level has one cabinet at each gate", count == 2 && _s.Sim.Level.Cabinets.Select(c => c.GateId).OrderBy(g => g).SequenceEqual(new[] { 0, 1 }),
                string.Join(" | ", _s.Sim.Level.Cabinets.Select(c => c.Id + " gate " + c.GateId + " at " + c.Position)));
            for (int cabinet = 0; cabinet < count; cabinet++)
            {
                Vector3 place = _s.Sim.Level.Cabinets[cabinet].Position;
                int gate = _s.Sim.Level.Cabinets[cabinet].GateId;
                bool found = _s.Spot(new Vector3(place.x, 0f, place.z), 0.5f, 1.4f, out Vector3 feet);
                _s.Put(0, feet);
                _s.LookAt(0, new Vector3(place.x, 0f, place.z));
                _s.Release(0);
                bool shown = InteractionQuery.FindFocus(_s.View, 0, out InteractKind kind, out int target) && kind == InteractKind.OpenCabinet && target == cabinet;
                _s.Log.Clear();
                _s.Order(0, CommandButtons.Interact, InteractKind.OpenCabinet, cabinet);
                _s.Ticks(20);
                bool locked = _s.Count(GameplayEventType.CabinetOpened) == 0 && _s.Rejections(RejectReason.WrongState, 0) == 1;
                _s.Release(0);
                _s.OpenGate(gate);

                if (cabinet == 0)
                {
                    _s.Kill(5);
                    _s.Down(4);
                }
                int[] before = Enumerable.Range(0, 6).Select(id => (int)_s.Hand(id).Turns).ToArray();
                CardOffer open = _s.Hand(1).Offer;
                _s.Log.Clear();
                uint from = _s.Sim.Match.Tick;
                _s.Order(0, CommandButtons.Interact, InteractKind.OpenCabinet, cabinet);
                float seconds = _s.Until(() => _s.Count(GameplayEventType.CabinetOpened) > 0, 3f);
                _s.Ticks(20);
                int[] gained = Enumerable.Range(0, 6).Select(id => _s.Hand(id).Turns - before[id]).ToArray();
                TeamCardState team = _s.TeamCards;
                _s.Check("RT-05", "cabinet " + cabinet + ": in reach it is what E would open; locked while its gate is closed, opened by one short press once the gate stands open",
                    found && shown && locked && seconds >= 0f && seconds < 0.1f, Say("focus", shown ? kind + " " + target : "nothing", "locked", locked, "opened after", seconds));
                _s.Check("RT-05", "cabinet " + cabinet + ": a turn for everybody who lives, also on the ground, none for the dead, and one for the team",
                    gained.Take(5).All(g => g == 1) && gained[5] == 0 && team.Turns == 1 && team.Offer.Number > 0 && Cards(team.Offer).Where(c => c != CardId.None).All(c => ForTeam.Contains(c) && (team.Owned & RogueStage.Bit(c)) == 0u) &&
                    (open.Number == 0 || Same(_s.Hand(1).Offer, open)), Say("turns", string.Join(",", gained), "team", string.Join("/", Cards(team.Offer))));
                _s.Release(0);
                _s.Log.Clear();
                _s.Order(0, CommandButtons.Interact, InteractKind.OpenCabinet, cabinet);
                _s.Ticks(20);
                _s.Release(0);
                _s.Check("RT-05", "cabinet " + cabinet + ": nobody opens it twice", _s.Count(GameplayEventType.CabinetOpened) == 0 && _s.Count(GameplayEventType.CardTurnGranted) == 0);

                // The open offers are used up one after the other and never show a card one has.
                bool clean = true;
                for (int turn = 0; turn < 4 && _s.Hand(1).Turns > 0; turn++)
                {
                    clean &= Cards(_s.Hand(1).Offer).All(c => c == CardId.None || !_s.Owns(1, c));
                    _s.Card(1, CardAction.Take1);
                }
                _s.Card(0, CardAction.Take1);
                _s.Card(0, CardAction.Vote1);
                clean &= _s.Hand(1).Turns == 0 && _s.Hand(1).Offer.Number == 0 && _s.TeamCards.Turns == 0;
                _s.Check("RT-05", "cabinet " + cabinet + ": saved turns are played one after the other, without cards one has", clean && Personal.Count(c => _s.Owns(1, c)) == cabinet + 2,
                    Say("cards of survivor 1", Personal.Count(c => _s.Owns(1, c)), "team", ForTeam.Count(c => (_s.TeamCards.Owned & RogueStage.Bit(c)) != 0u)));
            }
        }

        private IEnumerator Ballot(params int[] humans)
        {
            yield return _s.Begin(Setup(42), humans);
            _s.Ticks(3);
            _s.Sim.Context.Cards.OpenCabinet(0, 0);
            _s.Ticks(1);
            _s.Log.Clear();
        }

        private CardId Taken() => _s.Log.Where(e => e.Type == GameplayEventType.TeamCardTaken).Select(e => (CardId)e.Param).DefaultIfEmpty(CardId.None).First();

        private IEnumerator Votes()
        {
            yield return Ballot(0);
            CardOffer offer = _s.TeamCards.Offer;
            _s.Card(1, CardAction.Vote2);
            bool deaf = Taken() == CardId.None && _s.Rejections(RejectReason.WrongState, 1) == 1;
            _s.Card(0, CardAction.Vote3);
            _s.Check("RT-05", "a player alone among bots decides at once, and bots have no vote", deaf && Taken() == offer.C, Say("offer", string.Join("/", Cards(offer)), "taken", Taken()));

            yield return Ballot(0, 1);
            offer = _s.TeamCards.Offer;
            _s.Run(25f);
            bool patient = Taken() == CardId.None && _s.TeamCards.VoteLeft < 0f;
            _s.Card(0, CardAction.Vote1);
            float left = _s.TeamCards.VoteLeft;
            float waited = _s.Until(() => Taken() != CardId.None, 30f);
            _s.Check("RT-05", "nobody is hurried before the first vote; the second player then has 20 s", patient && Close(left, 20f, 0.1f) && Close(waited, 20f, 0.2f) && Taken() == offer.A, Say("left after the vote", left, "decided after", waited, "taken", Taken()));

            yield return Ballot(0, 1);
            offer = _s.TeamCards.Offer;
            _s.Card(0, CardAction.Vote1);
            _s.Run(3f);
            _s.Card(0, CardAction.Vote2);
            bool open = Taken() == CardId.None;
            _s.Card(1, CardAction.Vote2);
            _s.Check("RT-05", "a vote can be changed, and the last missing vote ends it at once", open && Taken() == offer.B, Say("taken", Taken()));

            yield return Ballot(0, 1);
            offer = _s.TeamCards.Offer;
            _s.Card(1, CardAction.Vote2);
            _s.Card(0, CardAction.Vote3);
            _s.Check("RT-05", "one against one: the card of the room's host", Taken() == offer.C, Say("taken", Taken()));

            yield return Ballot(0, 1, 2, 3, 4);
            offer = _s.TeamCards.Offer;
            _s.Card(1, CardAction.Vote2);
            _s.Card(2, CardAction.Vote3);
            _s.Card(3, CardAction.Vote2);
            _s.Card(4, CardAction.Vote3);
            _s.Card(0, CardAction.Vote1);
            _s.Check("RT-05", "two against two without the host's card: one of the two, never the third", Taken() == offer.B || Taken() == offer.C, Say("offer", string.Join("/", Cards(offer)), "taken", Taken()));

            yield return Ballot(0, 1);
            offer = _s.TeamCards.Offer;
            _s.Card(1, CardAction.Vote2);
            _s.Obey(0, false);
            _s.Ticks(3);
            _s.Check("RT-05", "a player leaves the room: the others decide without him", Taken() == offer.B, Say("taken", Taken()));

            yield return Ballot(0, 1);
            offer = _s.TeamCards.Offer;
            _s.Card(1, CardAction.Vote3);
            _s.Kill(0);
            _s.Ticks(3);
            _s.Check("RT-05", "a dead player has no vote any more", Taken() == offer.C, Say("taken", Taken()));

            yield return Ballot(-1);
            float bots = _s.Until(() => Taken() != CardId.None, 6f);
            _s.Check("RT-05", "a team without players takes a card after two seconds", bots > 1.8f && bots < 2.3f, Say("after", bots));
        }

        // The whistle ---------------------------------------------------------------------------------------------------

        private int Whistles(int id) => _s.Count(GameplayEventType.WhistleBlown, e => e.ActorId == id);

        private IEnumerator Whistle()
        {
            yield return _s.Begin(Setup(51));
            var heard = new List<string>();
            int near = 0, far = 0, trials = 0;
            for (int i = 0; i < 6; i++)
            {
                _s.Calm();
                Vector3 source = _s.At(i % 3 * 1.5f, i / 3);
                _s.Put(0, source);
                // The others stand beside him, or the far zombie would find them at the start.
                for (int id = 1; id < 6; id++) _s.Put(id, _s.At(-0.8f * (id % 3), id % 2 == 0 ? 0.8f : -0.8f));
                if (!_s.Spot(source, 21f + i, 27f, out Vector3 inside) || !_s.Spot(source, 30f, 40f, out Vector3 outside)) continue;
                trials++;
                ZombieHandle a = _s.Zombie(inside, RogueStage.YawTo(source, inside)), b = _s.Zombie(outside, RogueStage.YawTo(source, outside));
                _s.Run(0.6f);
                _s.Order(0, CommandButtons.Whistle);
                bool came = false, strayed = false;
                _s.Run(3f, () =>
                {
                    ZombieMode mode = _s.Z(a).Mode;
                    came |= mode == ZombieMode.Investigate || mode == ZombieMode.Chase;
                    strayed |= _s.Z(b).Mode == ZombieMode.Investigate || _s.Z(b).Mode == ZombieMode.Chase;
                    return false;
                });
                _s.Release(0);
                if (came) near++;
                if (!strayed) far++;
                heard.Add(Say(RogueStage.Flat(inside, source), came ? "came" : "did not", "/", RogueStage.Flat(outside, source), strayed ? "came" : "did not"));
            }
            _s.Check("RT-08", "a whistle calls a zombie up to 28 m away and none beyond", trials >= 3 && near == trials && far == trials, string.Join(" | ", heard));

            _s.Calm();
            _s.Order(0, CommandButtons.Whistle);
            _s.Run(5f);
            int held = Whistles(0);
            _s.Release(0);
            _s.Run(3f);
            _s.Log.Clear();
            _s.Order(0, CommandButtons.Whistle);
            _s.Ticks(3);
            _s.Release(0);
            _s.Run(1.5f);
            _s.Order(0, CommandButtons.Whistle);
            float again = _s.Until(() => Whistles(0) == 2, 4f);
            float gap = _s.Log.Where(e => e.Type == GameplayEventType.WhistleBlown).Select(e => (float)e.Tick).DefaultIfEmpty(0f).Max() - _s.Log.Where(e => e.Type == GameplayEventType.WhistleBlown).Select(e => (float)e.Tick).DefaultIfEmpty(0f).Min();
            _s.Check("RT-08", "one press is one whistle, and the next one comes three seconds later at the earliest", held == 1 && again > 0f && Close(gap * Tick, 3f, 0.05f), Say("while held", held, "gap", gap * Tick));
            _s.Release(0);

            _s.Calm();
            _s.Down(0);
            _s.Kill(1);
            _s.Ticks(2);
            _s.Order(0, CommandButtons.Whistle);
            _s.Order(1, CommandButtons.Whistle);
            _s.Run(1f);
            _s.Check("RT-08", "who lies on the ground can still whistle, the dead cannot", Whistles(0) == 1 && Whistles(1) == 0, Say(Whistles(0), Whistles(1)));
        }

        // Personal cards ------------------------------------------------------------------------------------------------

        /// <summary>A zombie that is after survivor 1, who stands right beside it.</summary>
        private ZombieHandle Busy(SpecialKind kind = SpecialKind.None)
        {
            _s.Put(0, _s.At(0f));
            _s.Put(1, _s.At(6f, 1f));
            ZombieHandle zombie = _s.Zombie(_s.At(7.5f, 1f), _s.Yaw + 180f, kind, SpawnKind.Group, _s.S(1).Position);
            _s.Run(1.2f, () => _s.Z(zombie).TargetSurvivorId == 1);
            _s.S(1).Health = 100;
            return zombie;
        }

        private IEnumerator Voice()
        {
            yield return _s.Begin(Setup(61));
            foreach (string way in new[] { "whistle", "shout" })
            {
                _s.Calm();
                _s.Give(0, CardId.C01);
                ZombieHandle zombie = Busy();
                int before = _s.Z(zombie).TargetSurvivorId;
                void Call()
                {
                    if (way == "whistle") _s.Order(0, CommandButtons.Whistle);
                    else _s.Orders[0].Voice = 255;
                }
                void Silence()
                {
                    _s.Release(0);
                    _s.Orders[0].Voice = 0;
                    _s.Ticks(2);
                }
                Call();
                float turned = _s.Until(() => _s.Z(zombie).TargetSurvivorId == 0, 1f);
                Silence();
                // It must not go back to the one who stands closer before the time is over.
                float faithful = _s.Until(() => _s.Z(zombie).TargetSurvivorId != 0, 3.4f);
                float cooldown = _s.Hand(0).LureCooldownLeft;
                GameplayEvent started = _s.Log.FirstOrDefault(e => e.Type == GameplayEventType.LureStarted);
                _s.Check("RT-04 C01", way + ": a zombie that was after somebody else drops him and hunts the one who called, for four seconds",
                    before == 1 && turned >= 0f && turned < 0.3f && faithful < 0f && started.Amount == 1 && Close(started.Value, 4f), Say("target before", before, "turned after", turned, "left after", faithful, "drawn", started.Amount));
                _s.Run(1f);
                _s.S(0).Health = _s.S(1).Health = 100;
                Call();
                _s.Run(1f);
                Silence();
                int during = _s.Count(GameplayEventType.LureStarted);
                _s.Check("RT-04 C01", way + ": the next call within 20 s makes noise but draws nobody away", during == 1 && cooldown > 15f && cooldown < 20.01f, Say("lures", during, "cooldown left", cooldown));
            }

            _s.Calm();
            _s.Give(0, CardId.C01);
            _s.Order(0, CommandButtons.Whistle);
            _s.Run(0.5f);
            _s.Release(0);
            _s.Check("RT-04 C01", "nobody around to hear it: the card stays ready", _s.Hand(0).LureCooldownLeft <= 0f && _s.Count(GameplayEventType.LureStarted) == 0);

            _s.Calm();
            ZombieHandle plain = Busy();
            _s.Order(0, CommandButtons.Whistle);
            _s.Run(1f);
            _s.Release(0);
            _s.Check("RT-04 C01", "without the card a whistle does not take a zombie away from the one it is after", _s.Z(plain).TargetSurvivorId == 1 && _s.Count(GameplayEventType.LureStarted) == 0, Say("target", _s.Z(plain).TargetSurvivorId));

            _s.Calm();
            _s.Give(0, CardId.C01);
            ZombieHandle special = Busy(SpecialKind.Helmet), other = _s.Zombie(_s.At(8f, -1f), _s.Yaw + 180f, SpecialKind.None, SpawnKind.Group, _s.S(1).Position);
            _s.Run(0.5f);
            int hunted = _s.Z(special).TargetSurvivorId;
            _s.Order(0, CommandButtons.Whistle);
            _s.Run(0.5f);
            _s.Release(0);
            _s.Check("RT-04 C01", "special zombies do not listen to it", hunted == 1 && _s.Z(special).TargetSurvivorId == 1 && _s.Z(other).TargetSurvivorId == 0, Say("special hunts", _s.Z(special).TargetSurvivorId, "ordinary hunts", _s.Z(other).TargetSurvivorId));

            // 25 m, not a metre more: inside and outside, both already hunting somebody else.
            _s.Calm();
            _s.Give(0, CardId.C01);
            Vector3 centre = _s.At(0f);
            _s.Put(0, centre);
            if (_s.Spot(centre, 21f, 24.3f, out Vector3 inside) && _s.Spot(centre, 26f, 31f, out Vector3 outside))
            {
                ZombieHandle a = _s.Zombie(inside, 0f), b = _s.Zombie(outside, 0f);
                _s.Run(0.3f);
                _s.Order(0, CommandButtons.Whistle);
                _s.Ticks(4);
                _s.Release(0);
                int drawn = _s.Log.Where(e => e.Type == GameplayEventType.LureStarted).Select(e => e.Amount).DefaultIfEmpty(0).Sum();
                _s.Check("RT-04 C01", "it reaches 25 m", drawn == 1 && _s.Z(a).TargetSurvivorId == 0 && _s.Z(b).TargetSurvivorId != 0, Say("drawn", drawn, "at", RogueStage.Flat(inside, centre), "and", RogueStage.Flat(outside, centre)));
            }
        }

        private IEnumerator BackToBack()
        {
            yield return _s.Begin(Setup(62));
            Vector3 Forward() => Quaternion.Euler(0f, _s.Yaw, 0f) * Vector3.forward;
            // A blow travels from the zombie to the survivor: from behind it goes the way he looks.
            int Blow(Vector3 way)
            {
                int had = _s.S(0).Health;
                _s.S(0).InvulnerableLeft = 0f;
                _s.Hit(0, 10, way);
                _s.Ticks(1);
                return had - _s.S(0).Health;
            }
            void Stand(float back, float aside = 0f, bool card = true)
            {
                _s.Calm();
                if (card) _s.Give(0, CardId.C07);
                _s.Put(0, _s.Room);
                Vector3 mate = _s.Room - Forward() * back + Quaternion.Euler(0f, _s.Yaw, 0f) * Vector3.right * aside;
                _s.Put(1, mate);
                _s.Orders[1].Yaw = _s.Yaw + 180f;
                _s.Ticks(2);
            }
            Stand(1.4f);
            int first = Blow(Forward()), second = Blow(Forward());
            _s.Run(5.7f);
            int early = Blow(Forward());
            _s.Run(0.5f);
            int late = Blow(Forward());
            _s.Check("RT-04 C07", "a teammate at the back takes one blow from behind, then again after six seconds", first == 0 && second == 10 && early == 10 && late == 0, Say("lost", first, second, early, late));
            _s.Check("RT-04 C07", "the match says so", _s.Count(GameplayEventType.HitBlocked, e => e.ActorId == 0 && e.Amount == 10) == 2, Say(_s.Count(GameplayEventType.HitBlocked)));
            Stand(1.4f);
            int front = Blow(-Forward());
            Stand(2.6f);
            int away = Blow(Forward());
            Stand(-1.4f);
            int ahead = Blow(Forward());
            Stand(1.4f);
            _s.Down(1);
            _s.Ticks(1);
            int fallen = Blow(Forward());
            Stand(1.4f, 0f, false);
            int none = Blow(Forward());
            _s.Check("RT-04 C07", "the price: no help from the front, from a teammate 2.6 m away, in front, or on the ground, and nothing without the card",
                front == 10 && away == 10 && ahead == 10 && fallen == 10 && none == 10, Say("from the front", front, "2.6 m", away, "mate in front", ahead, "mate down", fallen, "no card", none));
        }

        /// <summary>Seconds from the press until the magazine is full.</summary>
        private float Reload(int id, int magazine = 3)
        {
            _s.S(id).Primary.Magazine = magazine;
            _s.Release(id);
            _s.Order(id, CommandButtons.Reload);
            _s.Ticks(2);
            _s.Order(id, CommandButtons.None);
            float seconds = _s.Until(() => !_s.S(id).Reloading, 12f);
            return seconds < 0f ? seconds : seconds + 2f * Tick;
        }

        private IEnumerator MagazineSwap()
        {
            yield return _s.Begin(Setup(63));
            void Stand(float apart, WeaponId weapon = WeaponId.Rifle, bool card = true)
            {
                _s.Calm(weapon);
                if (card) _s.Give(0, CardId.C08);
                _s.Put(0, _s.At(0f));
                _s.Put(1, _s.At(apart));
                _s.Ticks(2);
                _s.S(0).Primary.Reserve = 100;
                _s.S(1).Primary.Reserve = 80;
            }
            Stand(2.5f);
            float near = Reload(0);
            int paid = 80 - _s.S(1).Primary.Reserve, mine = 100 - _s.S(0).Primary.Reserve;
            Stand(3.6f);
            float far = Reload(0);
            int kept = 80 - _s.S(1).Primary.Reserve;
            _s.Check("RT-04 C08", "within 3 m of a teammate a rifle takes 60 % of 2.2 s, beyond it the whole time", Close(near, 2.2f * 0.6f, 0.06f) && Close(far, 2.2f, 0.06f), Say(near, far));
            _s.Check("RT-04 C08", "the price: he loses 5 rounds, one's own rounds still go into the magazine", paid == 5 && kept == 0 && mine == 27, Say("he", paid, "when far", kept, "own", mine));
            Stand(2.5f);
            _s.S(0).Primary.Magazine = 3;
            _s.Order(0, CommandButtons.Reload);
            _s.Ticks(20);
            _s.Orders[0].SelectWeapon = WeaponSlot.Pistol;
            _s.Ticks(5);
            _s.Orders[0].SelectWeapon = WeaponSlot.None;
            _s.Order(0, CommandButtons.None);
            _s.Ticks(60);
            _s.Check("RT-04 C08", "a reload that is broken off costs him nothing", _s.S(1).Primary.Reserve == 80 && _s.S(0).Primary.Magazine == 3, Say(_s.S(1).Primary.Reserve, _s.S(0).Primary.Magazine));
            Stand(2.5f);
            _s.S(1).Primary.Reserve = 0;
            float empty = Reload(0);
            _s.Check("RT-04 C08", "a teammate without rounds is no help", Close(empty, 2.2f, 0.06f), Say(empty));
            Stand(2.5f, WeaponId.Shotgun);
            float shells = Reload(0, 0), whole = 0.4f + 8f * 0.45f;
            int gave = 80 - _s.S(1).Primary.Reserve;
            _s.Check("RT-04 C08", "the shotgun too, eight shells", Close(shells, whole * 0.6f, 0.15f) && gave == 5, Say(shells, "of", whole, "he lost", gave));
        }

        private IEnumerator LeaveItToMe()
        {
            yield return _s.Begin(Setup(64));
            int Target(SpecialKind kind, bool card)
            {
                _s.Calm();
                if (card) _s.Give(0, CardId.C12);
                _s.Put(0, _s.At(0f, -0.5f));
                _s.Put(1, _s.At(3.5f, 1f));
                // The zombie stands closer to survivor 1 and sees both.
                ZombieHandle zombie = _s.Zombie(_s.At(7.8f), _s.Yaw + 180f, kind, SpawnKind.Group);
                _s.Until(() => _s.Z(zombie).TargetSurvivorId >= 0, 3f);
                _s.Run(0.6f);
                return _s.Z(zombie).TargetSurvivorId;
            }
            int plain = Target(SpecialKind.Helmet, false), drawn = Target(SpecialKind.Helmet, true), ordinary = Target(SpecialKind.None, true);
            _s.Check("RT-04 C12", "a special zombie goes for the one with the card although somebody else is nearer; ordinary ones do not care", plain == 1 && drawn == 0 && ordinary == 1, Say("without", plain, "with", drawn, "ordinary", ordinary));

            foreach (bool holder in new[] { true, false })
            {
                _s.Calm();
                _s.Give(0, CardId.C12);
                int by = holder ? 0 : 1;
                _s.Put(by, _s.At(0f));
                ZombieHandle zombie = _s.Zombie(_s.At(7f), _s.Yaw, SpecialKind.Helmet);
                _s.Ticks(5);
                _s.Sim.Damage.DamageZombie(zombie, new DamageInfo { Source = DamageSource.Survivor, SourceId = by, Weapon = WeaponId.Rifle, Zone = HitZone.Body, Amount = 1000, Point = _s.Z(zombie).Position + Vector3.up, Direction = Vector3.forward });
                _s.Ticks(2);
                int[] drops = Enumerable.Range(0, _s.Sim.PickupCount).Where(i => _s.Sim.Pickup(i).Kind == PickupKind.AmmoHalf && _s.Sim.Pickup(i).Available).ToArray();
                if (!holder)
                {
                    _s.Check("RT-04 C12", "a kill by somebody else leaves no ammunition", drops.Length == 0, Say("drops", drops.Length));
                    continue;
                }
                float where = drops.Length > 0 ? RogueStage.Flat(_s.Sim.Pickup(drops[0]).Position, _s.At(7f)) : -1f;
                bool took = false;
                int gained = 0;
                if (drops.Length > 0)
                {
                    Vector3 place = _s.Sim.Pickup(drops[0]).Position;
                    _s.Spot(new Vector3(place.x, 0f, place.z), 0.3f, 1.2f, out Vector3 feet);
                    _s.Put(0, feet);
                    _s.S(0).Primary.Reserve = 50;
                    _s.Release(0);
                    _s.Order(0, CommandButtons.Interact, InteractKind.Pickup, drops[0]);
                    _s.Ticks(3);
                    took = !_s.Sim.Pickup(drops[0]).Available;
                    gained = _s.S(0).Primary.Reserve - 50;
                }
                _s.Check("RT-04 C12", "his kill leaves half a box where the zombie fell, for anybody to take: 45 rifle rounds", drops.Length == 1 && where < 1.5f && took && gained == 45, Say("drops", drops.Length, "beside the body", where, "rounds", gained));
                if (drops.Length > 0) _s.Sim.Context.Pickups[drops[0]].Available = false;
            }
        }

        private IEnumerator Locksmith()
        {
            var gates = new List<string>();
            bool good = true;
            foreach (bool card in new[] { true, false })
            {
                yield return _s.Begin(Setup(65));
                _s.Calm();
                if (card) _s.Give(0, CardId.C13);
                float[] wanted = card ? new[] { 0.5f, 0.5f, 0.5f } : new[] { 1.5f, 1.5f, 2f };
                for (int step = 0; step < 3; step++)
                {
                    Vector3 place = step < 2 ? _s.Sim.Level.Gates[step].SwitchPosition : _s.Sim.Level.RadioPosition;
                    if (!_s.Beside(place, 0.4f, 1.7f, out Vector3 feet)) throw new InvalidOperationException("No place at switch " + step);
                    _s.Put(0, feet);
                    _s.LookAt(0, new Vector3(place.x, 0f, place.z));
                    _s.Release(0);
                    _s.Log.Clear();
                    GameplayEventType done = step < 2 ? GameplayEventType.GateActivated : GameplayEventType.RescueCalled;
                    uint from = _s.Sim.Match.Tick;
                    _s.Order(0, CommandButtons.Interact, step < 2 ? InteractKind.OpenGate : InteractKind.CallRescue, step < 2 ? step : 0);
                    float seconds = _s.Until(() => _s.Count(done) > 0, 4f);
                    _s.Release(0);
                    good &= Close(seconds, wanted[step], 0.05f);
                    gates.Add((card ? "card " : "plain ") + (step < 2 ? "gate " + step : "radio") + " " + seconds.ToString("0.00"));
                    if (step < 2) _s.OpenGate(step);
                }
            }
            _s.Check("RT-04 C13", "switches and the radio need half a second instead of 1.5 and 2", good, string.Join(" | ", gates));

            // The price: everybody within 20 m hears the press itself, not only the gate that moves afterwards.
            foreach (bool card in new[] { true, false })
            {
                yield return _s.Begin(Setup(66));
                _s.Calm();
                if (card) _s.Give(0, CardId.C13);
                Vector3 place = _s.Sim.Level.RadioPosition;
                _s.OpenGate(0);
                _s.OpenGate(1);
                _s.Beside(place, 0.4f, 1.7f, out Vector3 feet);
                bool spots = _s.Spot(feet, 13f, 18.5f, out Vector3 inside) & _s.Spot(feet, 23f, 32f, out Vector3 outside);
                _s.Put(0, feet);
                ZombieHandle a = _s.Zombie(inside, RogueStage.YawTo(feet, inside)), b = _s.Zombie(outside, RogueStage.YawTo(feet, outside));
                _s.Run(0.6f);
                _s.Order(0, CommandButtons.Interact, InteractKind.CallRescue);
                _s.Ticks(20);
                bool near = _s.Z(a).Mode == ZombieMode.Investigate || _s.Z(a).Mode == ZombieMode.Chase, far = _s.Z(b).Mode == ZombieMode.Investigate || _s.Z(b).Mode == ZombieMode.Chase;
                _s.Release(0);
                _s.Check("RT-04 C13", card ? "the price: the press is heard 20 m away" : "without the card nobody hears a hand on the radio", spots && near == card && !far,
                    Say(RogueStage.Flat(inside, feet), near ? "heard it" : "did not", "/", RogueStage.Flat(outside, feet), far ? "heard it" : "did not"));
            }
        }

        private int BodyShot(CardId card, int magazine, WeaponId weapon, out bool dead)
        {
            _s.Calm(weapon == WeaponId.Pistol ? WeaponId.Rifle : weapon);
            if (card != CardId.None) _s.Give(0, card);
            _s.Put(0, _s.At(0f));
            if (weapon == WeaponId.Pistol)
            {
                _s.Orders[0].SelectWeapon = WeaponSlot.Pistol;
                _s.Run(1f);
                _s.S(0).Pistol.Magazine = magazine;
            }
            else _s.S(0).Primary.Magazine = magazine;
            ZombieHandle zombie = _s.Zombie(_s.At(weapon == WeaponId.Shotgun ? 4.6f : 6f), _s.Yaw);
            // More health than any shot can take, so that the damage can be read.
            _s.Body(zombie).Health = 5000;
            List<GameplayEvent> events = _s.Shoot(0, zombie, 0.95f);
            dead = !_s.Alive(zombie);
            return events.Where(e => (e.Type == GameplayEventType.ZombieHit || e.Type == GameplayEventType.ZombieKilled) && e.TargetId == zombie.Slot).Sum(e => e.Amount);
        }

        private IEnumerator LastRounds()
        {
            yield return _s.Begin(Setup(67));
            int sixth = BodyShot(CardId.C14, 6, WeaponId.Rifle, out _), fifth = BodyShot(CardId.C14, 5, WeaponId.Rifle, out _), last = BodyShot(CardId.C14, 1, WeaponId.Rifle, out _), plain = BodyShot(CardId.None, 5, WeaponId.Rifle, out _);
            _s.Check("RT-04 C14", "the last five rounds of a rifle count as hits on the head: 102 instead of 34, and 34 is all without the card", sixth == 34 && fifth == 102 && last == 102 && plain == 34, Say("6th", sixth, "5th", fifth, "1st", last, "no card", plain));
            int third = BodyShot(CardId.C14, 3, WeaponId.Shotgun, out _), second = BodyShot(CardId.C14, 2, WeaponId.Shotgun, out _), pistol = BodyShot(CardId.C14, 3, WeaponId.Pistol, out _), usual = BodyShot(CardId.None, 3, WeaponId.Pistol, out _);
            _s.Check("RT-04 C14", "a shotgun has two of them, and the pistol none", second > third * 1.25f && third > 0 && pistol == usual && pistol > 0, Say("3rd shell", third, "2nd", second, "pistol", pistol, usual));

            _s.Calm();
            _s.Give(0, CardId.C14);
            _s.S(0).Primary.Magazine = 4;
            _s.Order(0, CommandButtons.Reload);
            _s.Ticks(10);
            bool refused = !_s.S(0).Reloading && _s.Rejections(RejectReason.WrongState, 0) >= 1;
            _s.Release(0);
            _s.S(0).Primary.Magazine = 0;
            _s.Order(0, CommandButtons.Reload);
            _s.Ticks(5);
            bool allowed = _s.S(0).Reloading;
            _s.Release(0);
            float seconds = _s.Until(() => !_s.S(0).Reloading, 5f);
            _s.Check("RT-04 C14", "the price: no reload before the magazine is empty, and an empty one is reloaded as usual", refused && allowed && _s.S(0).Primary.Magazine == 30, Say("refused", refused, "then", allowed, seconds));
        }

        private IEnumerator Domino()
        {
            yield return _s.Begin(Setup(68));
            foreach (bool card in new[] { true, false })
            {
                _s.Calm();
                if (card) _s.Give(0, CardId.C15);
                _s.Put(0, _s.At(0f));
                ZombieHandle front = _s.Zombie(_s.At(1.3f), _s.Yaw + 180f, SpecialKind.None, SpawnKind.Group, _s.At(0f)), behind = _s.Zombie(_s.At(2.4f), _s.Yaw + 180f, SpecialKind.None, SpawnKind.Group, _s.At(0f)),
                    aside = _s.Zombie(_s.At(2.4f, 2.2f), _s.Yaw + 180f, SpecialKind.None, SpawnKind.Group, _s.At(0f));
                _s.LookAt(0, _s.At(1.3f));
                _s.Ticks(3);
                _s.Order(0, CommandButtons.Shove);
                bool fell = false, sideways = false;
                _s.Run(0.6f, () =>
                {
                    fell |= _s.Z(behind).Mode == ZombieMode.Stagger;
                    sideways |= _s.Z(aside).Mode == ZombieMode.Stagger;
                    return false;
                });
                _s.Release(0);
                int pushed = _s.Log.Where(e => e.Type == GameplayEventType.Shoved).Select(e => e.Amount).DefaultIfEmpty(-1).First();
                _s.Check("RT-04 C15", card ? "the pushed zombie knocks over the one behind it, and nobody it does not touch" : "without the card only the pushed one staggers", fell == card && (!card || !sideways) && pushed >= 1,
                    Say("pushed", pushed, "behind", fell, "beside", sideways));

                _s.Calm();
                if (card) _s.Give(0, CardId.C15);
                _s.Order(0, CommandButtons.Shove);
                _s.Ticks(2);
                _s.Release(0);
                float wait = -1f;
                for (int i = 0; i < 300 && wait < 0f; i++)
                {
                    _s.Order(0, i % 2 == 0 ? CommandButtons.Shove : CommandButtons.None);
                    _s.Ticks(1);
                    GameplayEvent[] shoves = _s.Log.Where(e => e.Type == GameplayEventType.Shoved).ToArray();
                    if (shoves.Length >= 2) wait = (shoves[1].Tick - shoves[0].Tick) * Tick;
                }
                _s.Check("RT-04 C15", card ? "the price: 1.6 s between two pushes" : "one second between two pushes without the card", Close(wait, card ? 1.6f : 1f, 0.06f), Say(wait));
            }
        }

        // Cards of the team ---------------------------------------------------------------------------------------------

        private IEnumerator SharedMeal()
        {
            yield return _s.Begin(Setup(71));
            foreach (bool card in new[] { true, false })
            {
                _s.Calm();
                if (card) _s.Give(0, CardId.D1);
                _s.Put(0, _s.At(0f));
                _s.Put(1, _s.At(3.4f));
                _s.Put(2, _s.At(5.2f));
                for (int id = 0; id < 3; id++) _s.S(id).Health = 30;
                _s.Ticks(2);
                _s.Order(0, CommandButtons.UseMedkit);
                float seconds = _s.Until(() => _s.S(0).Medkits == 0, 5f);
                _s.Release(0);
                int me = _s.S(0).Health - 30, near = _s.S(1).Health - 30, far = _s.S(2).Health - 30;
                _s.Check("RT-04 D1", card ? "one medkit gives its user 40 instead of 60, and 25 to everybody within 4 m" : "without the card it gives the user 60 and nobody else anything",
                    card ? me == 40 && near == 25 && far == 0 : me == 60 && near == 0 && far == 0, Say("user", me, "at 3.4 m", near, "at 5.2 m", far, "after", seconds));
            }
        }

        private IEnumerator SharedAmmo()
        {
            yield return _s.Begin(Setup(72));
            int box = Enumerable.Range(0, _s.Sim.PickupCount).First(i => _s.Sim.Pickup(i).Kind == PickupKind.AmmoBox && _s.Sim.Pickup(i).Available);
            Vector3 home = _s.Sim.Pickup(box).Position;
            int[] TakeBox(bool card, bool alone)
            {
                _s.Calm();
                if (card) _s.Give(0, CardId.D2);
                _s.Sim.Context.Pickups[box].Position = _s.At(1f) + Vector3.up * 0.3f;
                _s.Sim.Context.Pickups[box].Available = true;
                _s.Put(0, _s.At(0f));
                if (!alone)
                {
                    _s.Put(1, _s.At(3f));
                    _s.Put(2, _s.At(5f));
                    _s.Put(3, _s.At(7f));
                    _s.Arm(2, WeaponId.Shotgun);
                }
                for (int id = 0; id < 6; id++) _s.S(id).Primary.Reserve = 10;
                _s.Ticks(2);
                _s.Order(0, CommandButtons.Interact, InteractKind.Pickup, box);
                _s.Ticks(3);
                _s.Release(0);
                return Enumerable.Range(0, 6).Select(id => _s.S(id).Primary.Reserve - 10).ToArray();
            }
            int[] together = TakeBox(true, false), single = TakeBox(true, true), usual = TakeBox(false, false);
            _s.Sim.Context.Pickups[box].Position = home;
            // 90 rifle rounds and 24 shells in a box; 35 % is 31.5 and 8.4.
            _s.Check("RT-04 D2", "a box gives half to the one who takes it and 35 % to each of the two nearest, everybody in his own kind of rounds",
                together[0] == 45 && (together[1] == 31 || together[1] == 32) && together[2] == 8 && together.Skip(3).All(a => a == 0), string.Join(",", together));
            _s.Check("RT-04 D2", "the price: who walks alone gets only half", single[0] == 45 && single.Skip(1).All(a => a == 0), string.Join(",", single));
            _s.Check("RT-04 D2", "without the card the whole box goes to one", usual[0] == 90 && usual.Skip(1).All(a => a == 0), string.Join(",", usual));
        }

        private IEnumerator NobodyLeft()
        {
            yield return _s.Begin(Setup(73));
            void Fall(bool card)
            {
                _s.Calm();
                if (card) _s.Give(0, CardId.D5);
                _s.Put(1, _s.At(0f));
                _s.Put(2, _s.At(1f));
                _s.LookAt(2, _s.At(0f));
                _s.Ticks(2);
                _s.Down(1);
                _s.Ticks(2);
            }
            foreach (bool card in new[] { true, false })
            {
                Fall(card);
                float left = _s.S(1).BleedoutLeft;
                _s.Order(2, CommandButtons.Interact, InteractKind.Revive, 1);
                float revived = _s.Until(() => _s.S(1).Life == LifeState.Healthy, 8f);
                _s.Release(2);
                Fall(card);
                _s.Put(3, _s.Sim.Level.SurvivorSpawns[3].Position);
                float reload = Reload(3);
                _s.S(1).Life = LifeState.Healthy;
                _s.S(1).Health = 100;
                _s.Ticks(2);
                float calm = Reload(3);
                _s.Check("RT-04 D5", card ? "somebody is down: help takes 2.5 s and everybody reloads one and a half times as fast" : "without the card help takes 4 s and a reload 2.2 s",
                    Close(revived, card ? 2.5f : 4f, 0.08f) && Close(reload, card ? 2.2f / 1.5f : 2.2f, 0.06f) && Close(calm, 2.2f, 0.06f), Say("help", revived, "reload", reload, "nobody down", calm));
                _s.Check("RT-04 D5", card ? "the price: 25 s to live instead of 40" : "40 s to live without the card", Close(left, card ? 25f : 40f, 0.1f), Say(left));
            }

            // The limits hold whatever is combined.
            _s.Calm();
            _s.Give(0, CardId.C08, CardId.D5, CardId.C15, CardId.C14);
            _s.Put(0, _s.At(0f));
            _s.Put(1, _s.At(2f));
            _s.Put(2, _s.At(4f));
            _s.S(1).Primary.Reserve = 80;
            _s.Down(2);
            _s.Ticks(2);
            float both = Reload(0, 0);
            _s.Check("RT-04 limits", "swapped magazine and somebody down together: a reload never takes less than half of its time", Close(both, 1.1f, 0.06f), Say(both, "instead of", 2.2f * 0.6f / 1.5f));
        }
    }
}
#endif
