#if QA_JOBS || QA_WORDS || QA_PAIRS
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Qa
{
    /// <summary>
    /// Build 5.5 against .tmp/handoff/5.5.md and the design it names: the card of a job, the words of the wheel and what bots do
    /// about them, the eight pairs of pieces and the jammed road, and warnings that last longer.
    /// </summary>
    internal sealed partial class RogueRules
    {
#if QA_JOBS
        /// <summary>04-game-design.md 5.1, in the order of the survivors.</summary>
        private static readonly (Job Job, CardId First, CardId Second)[] JobsOfTheDesign =
        {
            (Job.Worker, CardId.C15, CardId.C08), (Job.Nurse, CardId.C06, CardId.C07), (Job.Doctor, CardId.C09, CardId.C10),
            (Job.Guard, CardId.C12, CardId.C16), (Job.Vendor, CardId.C01, CardId.C03), (Job.Mechanic, CardId.C13, CardId.C14)
        };

        private static readonly FieldInfo TurnsDoneField = typeof(CardSystem).GetField("_turnsDone", BindingFlags.Instance | BindingFlags.NonPublic);
        private int TurnsDone(int id) => ((int[])TurnsDoneField.GetValue(_s.Sim.Context.Cards))[id];

        /// <summary>Everybody starts with the card of his job, or with the second one when he has it and wants it.</summary>
        private IEnumerator JobsAtTheStart()
        {
            _s.Jobs = true;
            try
            {
                var wrong = new List<string>();
                foreach (ulong seed in new ulong[] { 701, 702, 703 })
                {
                    yield return _s.Begin(Setup(seed));
                    _s.Ticks(2);
                    for (int id = 0; id < 6; id++)
                    {
                        HandState hand = _s.Hand(id);
                        if (hand.Owned != RogueStage.Bit(JobsOfTheDesign[id].First) || hand.Turns != 0 || hand.Offer.Number != 0 || hand.RerollsLeft != 1 || TurnsDone(id) != 1)
                            wrong.Add("seed " + seed + " survivor " + id + ": owns " + hand.Owned.ToString("x") + " turns " + hand.Turns + " offer " + hand.Offer.Number + " changes " + hand.RerollsLeft + " done " + TurnsDone(id));
                    }
                    if (_s.TeamCards.Offer.Number != 0 || _s.TeamCards.Owned != 0u) wrong.Add("seed " + seed + ": the team has something");
                    int told = _s.Count(GameplayEventType.CardTaken) + _s.Count(GameplayEventType.CardTurnGranted);
                    if (told > 0) wrong.Add("seed " + seed + ": " + told + " notices of cards nobody has picked");
                }
                _s.Check("JOB start", "each of the six starts with the first card of his job, as in the design; no turn is open, nobody is told of a pick, one change of cards is left", wrong.Count == 0, string.Join("; ", wrong));

                MatchSetup wishes = Setup(704);
                wishes.StartCards = new[]
                {
                    new StartCard { Card = CardId.C08 }, new StartCard { Card = CardId.None }, new StartCard { Card = CardId.C12 },
                    new StartCard { Card = CardId.D1 }, new StartCard { Card = (CardId)200 }, new StartCard { Card = CardId.C14, RerollUsed = true }
                };
                yield return _s.Begin(wishes);
                _s.Ticks(2);
                CardId[] should = { CardId.C08, CardId.C06, CardId.C09, CardId.C12, CardId.C01, CardId.C14 };
                _s.Check("JOB start", "the second card comes to whoever asks for it; a card of another job, of the team or one that does not exist is no wish, and he gets his first one",
                    Enumerable.Range(0, 6).All(id => _s.Hand(id).Owned == RogueStage.Bit(should[id])) && _s.Hand(5).RerollsLeft == 0,
                    Say("owned", string.Join(" ", Enumerable.Range(0, 6).Select(id => _s.Hand(id).Owned.ToString("x"))), "wanted", string.Join(" ", should.Select(c => RogueStage.Bit(c).ToString("x")))));

                // The first cabinet: three cards like for anybody, without the one he has.
                var offers = new List<string>();
                bool good = true;
                int own = 0;
                for (ulong seed = 710; seed < 740; seed++)
                {
                    yield return _s.Begin(Setup(seed));
                    _s.Ticks(1);
                    _s.Sim.Context.Cards.GrantAll();
                    _s.Ticks(1);
                    for (int id = 0; id < 6; id++)
                    {
                        HandState hand = _s.Hand(id);
                        CardOffer due = CardOffers.Personal(seed, id, 1, 0, RogueStage.Bit(JobsOfTheDesign[id].First), _s.Sim.Config.Cards);
                        bool fine = hand.Turns == 1 && hand.Offer.Number > 0 && Same(hand.Offer, due) && Cards(hand.Offer).Distinct().Count() == 3 && Cards(hand.Offer).All(c => Personal.Contains(c));
                        if (Cards(hand.Offer).Contains(JobsOfTheDesign[id].First)) own++;
                        good &= fine;
                        if (!fine && offers.Count < 5) offers.Add("seed " + seed + " survivor " + id + ": " + string.Join("/", Cards(hand.Offer)));
                    }
                }
                _s.Check("JOB start", "the first cabinet offers everybody three cards, never the one of his job, over 30 matches", good && own == 0, string.Join("; ", offers));

                // One pick and one change of cards after that, as a player does it.
                yield return _s.Begin(Setup(741));
                _s.Ticks(1);
                _s.Sim.Context.Cards.GrantAll();
                _s.Ticks(1);
                CardOffer before = _s.Hand(0).Offer;
                _s.Card(0, CardAction.Reroll);
                CardOffer after = _s.Hand(0).Offer;
                _s.Card(0, CardAction.Take1);
                _s.Check("JOB start", "changing the cards and taking one works as before, and he then has two", !Cards(before).Intersect(Cards(after)).Any() && _s.Hand(0).Owned == (RogueStage.Bit(CardId.C15) | RogueStage.Bit(after.A)) && _s.Hand(0).Turns == 0,
                    Say(string.Join("/", Cards(before)), "->", string.Join("/", Cards(after)), "owned", _s.Hand(0).Owned));
            }
            finally
            {
                _s.Jobs = false;
            }
        }

        /// <summary>Dying costs the newest card and never the one of the job.</summary>
        private IEnumerator JobsAndDeath()
        {
            _s.Jobs = true;
            try
            {
                MatchSetup first = StageOf(751, 0, 0, true);
                yield return _s.Begin(first);
                _s.Ticks(2);
                RunCarry before = first.Carry;
                bool has = Enumerable.Range(0, 6).All(id => _s.Hand(id).Owned == RogueStage.Bit(JobsOfTheDesign[id].First));
                _s.Check("JOB run", "the first stage of a run begins with the cards of the jobs too", has, string.Join(" ", Enumerable.Range(0, 6).Select(id => _s.Hand(id).Owned.ToString("x"))));
                // 0 and 1 take a card each; 0 and 2 die.
                _s.Sim.Context.Cards.GrantAll();
                _s.Ticks(1);
                CardId zero = _s.Hand(0).Offer.A, one = _s.Hand(1).Offer.B;
                _s.Card(0, CardAction.Take1);
                _s.Card(1, CardAction.Take2);
                foreach (int id in new[] { 0, 2 })
                {
                    _s.S(id).Life = LifeState.Dead;
                    _s.S(id).Health = 0;
                }
                var room = new Bounds(_s.S(1).Position, Vector3.one * 2f);
                RunCarry carry = RunRules.Leave(_s.Sim, before, _s.Sim.Context.Cards, room);
                RunRules.Rest(carry, _s.Sim.Config);
                uint Job(int id) => RogueStage.Bit(JobsOfTheDesign[id].First);
                _s.Check("JOB run", "who dies loses the card he took last and keeps the one of his job; who dies with only that loses nothing",
                    carry.Team[0].Cards == Job(0) && carry.Team[1].Cards == (Job(1) | RogueStage.Bit(one)) && carry.Team[2].Cards == Job(2) && carry.Team[0].Newest == CardId.None && RunRules.IsValid(carry, _s.Sim.Config),
                    Say("0 took", zero, "has", carry.Team[0].Cards.ToString("x"), "1 took", one, "has", carry.Team[1].Cards.ToString("x"), "2 has", carry.Team[2].Cards.ToString("x"), "newest", carry.Team[0].Newest, "valid", RunRules.IsValid(carry, _s.Sim.Config)));
                yield return _s.Begin(new MatchSetup { Seed = carry.RunSeed, HumanPrimary = WeaponId.Rifle, Carry = carry });
                _s.Ticks(2);
                bool again = Enumerable.Range(0, 6).All(id => _s.Owns(id, JobsOfTheDesign[id].First) && _s.Hand(id).Turns >= 1 && !Cards(_s.Hand(id).Offer).Contains(JobsOfTheDesign[id].First));
                _s.Check("JOB run", "in the next stage everybody still has it, and it is not offered", again && !_s.Owns(0, zero), string.Join(" ", Enumerable.Range(0, 6).Select(id => _s.Hand(id).Owned.ToString("x") + ":" + string.Join("/", Cards(_s.Hand(id).Offer)))));

                // Twice in a row, with nothing left but the card of the job.
                RunCarry second = RunRules.Leave(_s.Sim, carry, _s.Sim.Context.Cards, room);
                for (int id = 0; id < 6; id++) second.Team[id].Dead = true;
                RunRules.Rest(second, _s.Sim.Config);
                _s.Check("JOB run", "a whole team that dies again keeps its six jobs", Enumerable.Range(0, 6).All(id => (second.Team[id].Cards & Job(id)) != 0u), string.Join(" ", second.Team.Select(t => t.Cards.ToString("x"))));

                var wrong = new List<string>();
                for (ulong run = 1; run <= 60; run++)
                    for (int stage = 1; stage < 4; stage++)
                    {
                        RunCarry way = RunShortcut.To(run, stage, WeaponId.Rifle, _s.Sim.Config, RunVariant.Usual);
                        for (int id = 0; id < 6; id++)
                            if ((way.Team[id].Cards & Job(id)) == 0u || way.Team[id].TurnsDone != stage + 1 || way.Team[id].Newest == JobsOfTheDesign[id].First || CountBits(way.Team[id].Cards) > stage + 1)
                                wrong.Add("run " + run + " stage " + (stage + 1) + " survivor " + id);
                    }
                _s.Check("JOB run", "-gz-stage: a run that is entered in the middle has the jobs too, and no more cards than turns", wrong.Count == 0, string.Join("; ", wrong.Take(6)));
            }
            finally
            {
                _s.Jobs = false;
            }
        }

        private static int CountBits(uint bits)
        {
            int count = 0;
            for (; bits != 0u; bits &= bits - 1u) count++;
            return count;
        }

        /// <summary>One job for everybody on a day, and every job comes round.</summary>
        private IEnumerator JobsOfTheDays()
        {
            var often = new int[7];
            int longest = 0, row = 0;
            Job last = Job.None;
            const int Days = 1460;
            for (int i = 0; i < Days; i++)
            {
                DateTime day = new DateTime(2026, 12, 27).AddDays(i);
                ulong seed = DailyRun.SeedOf(day.Year * 10000 + day.Month * 100 + day.Day, RunContent.Version);
                Job job = DailyRun.JobOf(seed);
                if (job != DailyRun.JobOf(seed) || (int)job > 6) often[0]++;
                else often[(int)job]++;
                row = job == last ? row + 1 : 1;
                last = job;
                longest = Mathf.Max(longest, row);
            }
            _s.Check("JOB daily", "over four years each job is the one of the day on about every sixth day, and never none", often[0] == 0 && often.Skip(1).All(n => n >= Days / 6 * 0.8f && n <= Days / 6 * 1.2f), Say("days", string.Join("/", often), "longest row", longest));
            yield break;
        }
#endif

#if QA_WORDS
        private void SayWord(int id, QuickWord word, int ticks = 3)
        {
            _s.Orders[id].Word = word;
            _s.Ticks(ticks);
            _s.Orders[id].Word = QuickWord.None;
            _s.Ticks(1);
        }

        private int Said(int id) => _s.Count(GameplayEventType.QuickWordSaid, e => e.ActorId == id);

        /// <summary>GD 4.1: a whisper to the zombies, one word in two seconds.</summary>
        private IEnumerator WordsAreHeard()
        {
            yield return _s.Begin(Setup(761));
            _s.Calm();
            _s.Put(0, _s.Room);
            var said = new List<string>();
            bool good = true;
            foreach (QuickWord word in Enumerable.Range(1, 8).Select(i => (QuickWord)i))
            {
                _s.Log.Clear();
                SayWord(0, word);
                GameplayEvent[] e = _s.Log.Where(x => x.Type == GameplayEventType.QuickWordSaid).ToArray();
                bool fine = e.Length == 1 && e[0].ActorId == 0 && e[0].Param == (byte)word && Close(e[0].Value, 8f, 0.01f);
                good &= fine;
                said.Add(word + (fine ? "" : " WRONG " + e.Length + " value " + e.Select(x => x.Value).FirstOrDefault()));
                _s.Run(2.05f);
            }
            _s.Check("WORD noise", "each of the eight words is said once, by whoever chose it, and carries 8 m", good, string.Join(", ", said));

            _s.Log.Clear();
            _s.Orders[0].Word = QuickWord.Go;
            _s.Run(7f);
            int held = Said(0);
            _s.Orders[0].Word = QuickWord.None;
            _s.Run(2.05f);
            _s.Log.Clear();
            SayWord(0, QuickWord.Go);
            SayWord(0, QuickWord.Wait);
            _s.Run(1.5f);
            SayWord(0, QuickWord.Follow);
            int early = Said(0);
            _s.Run(0.6f);
            SayWord(0, QuickWord.Careful);
            _s.Check("WORD noise", "a word that is held is said once; within two seconds nobody says another one", held == 1 && early == 1 && Said(0) == 2, Say("held 7 s:", held, "three in 1.6 s:", early, "after 2 s:", Said(0)));

            // As fast as a machine can send them.
            _s.Run(2.1f);
            _s.Log.Clear();
            for (int i = 0; i < 600; i++)
            {
                _s.Orders[0].Word = i % 2 == 0 ? (QuickWord)(1 + i / 2 % 8) : QuickWord.None;
                _s.Ticks(1);
            }
            int flood = Said(0);
            _s.Orders[0].Word = (QuickWord)200;
            _s.Ticks(5);
            _s.Run(2.1f);
            int after = Said(0);
            SayWord(0, (QuickWord)9);
            _s.Check("WORD noise", "ten seconds of a new word in every step give at most one in two seconds, and a word that does not exist is none", flood >= 4 && flood <= 6 && Said(0) == after, Say("said", flood, "then", Said(0) - after));

            // Who may not.
            _s.Calm();
            _s.Put(0, _s.Room);
            _s.Log.Clear();
            _s.Obey(1, false);
            SayWord(1, QuickWord.Go);
            int bot = Said(1);
            _s.Down(0);
            _s.Ticks(2);
            SayWord(0, QuickWord.Medkit);
            int down = Said(0);
            _s.S(0).Life = LifeState.Dead;
            SayWord(0, QuickWord.Go);
            _s.Check("WORD noise", "bots, the downed and the dead say nothing with it", bot == 0 && down == 0 && Said(0) == 0, Say("bot", bot, "down", down, "dead", Said(0)));

            // Zombies that stand and look away.
            foreach ((float distance, bool hears) in new[] { (6f, true), (7.5f, true), (9f, false), (12f, false) })
            {
                _s.Calm();
                _s.Put(0, _s.Room);
                _s.Orders[0].Buttons = CommandButtons.Crouch;
                _s.Orders[0].Yaw = _s.Yaw;
                _s.Run(2.1f);
                // It looks where nobody stands, all the time: one that turns round by itself would see somebody.
                Vector3 there = _s.At(distance);
                ZombieHandle zombie = default;
                ZombieMode before = ZombieMode.Chase;
                float yaw = _s.Yaw;
                for (int turn = 0; turn < 8 && before == ZombieMode.Chase; turn++)
                {
                    _s.Sweep(true);
                    zombie = _s.Zombie(there, yaw = _s.Yaw + (turn % 2 == 0 ? turn : -turn - 1) * 22f);
                    Held(zombie, there, yaw, () => false, 1.6f);
                    before = _s.Z(zombie).Mode;
                }
                float real = RogueStage.Flat(_s.Z(zombie).Position, _s.S(0).Position);
                if (before == ZombieMode.Chase) { _s.Check("WORD noise", "the zombie at " + distance + " m knew of him before he spoke", false, "hunts " + _s.Z(zombie).TargetSurvivorId); continue; }
                _s.Orders[0].Word = QuickWord.Careful;
                float turned = Held(zombie, there, yaw, () => _s.Z(zombie).Mode == ZombieMode.Chase || _s.Z(zombie).Mode == ZombieMode.Investigate, 0.8f);
                _s.Orders[0].Word = QuickWord.None;
                _s.Check("WORD noise", "a zombie that looks away " + (hears ? "hears" : "does not hear") + " it from " + distance + " m", turned >= 0f == hears, Say("really", real, "m, before", before, "after", _s.Z(zombie).Mode, turned));
            }
        }

        /// <summary>The bots around do something about four of the words.</summary>
        private IEnumerator WordsForTheBots()
        {
            IEnumerator Together(ulong seed, float apart = 5f)
            {
                yield return _s.Begin(Setup(seed));
                _s.Calm();
                _s.Put(0, _s.Room);
                for (int id = 1; id < 6; id++)
                {
                    _s.Spot(_s.Room, apart - 1.2f, apart + 1.2f, out Vector3 place);
                    _s.Put(id, id <= 5 && _s.Spot(_s.Room + Quaternion.Euler(0f, id * 72f, 0f) * Vector3.forward, apart - 1.5f, apart + 1.5f, out Vector3 own) ? own : place);
                    _s.SetBrain(id, null);
                }
                _s.Run(3f);
            }

            float From(int id) => RogueStage.Flat(_s.S(id).Position, _s.S(0).Position);
            int[] bots = { 1, 2, 3, 4, 5 };

            // Follow me ----------------------------------------------------------------------------------------------------
            yield return Together(771);
            float usual = bots.Average(id => From(id));
            _s.Log.Clear();
            SayWord(0, QuickWord.Follow);
            float close = _s.Until(() => bots.All(id => From(id) <= 4.2f), 6f);
            float worst = 0f;
            _s.EachStep = () => worst = Mathf.Max(worst, bots.Max(id => From(id)));
            _s.Run(3f);
            _s.EachStep = null;
            // He walks on: they come along.
            Vector3 there = _s.At(10f);
            _s.LookAt(0, there);
            _s.Orders[0].Move = Vector2.up;
            _s.Run(2.5f, () => RogueStage.Flat(_s.S(0).Position, there) < 0.6f);
            _s.Orders[0].Move = Vector2.zero;
            float along = _s.Until(() => bots.All(id => From(id) <= 4.5f), 3f);
            _s.Check("WORD bots", "\"Theo tôi\": within a few seconds all five stand close around him, stay there, and come along when he walks", close >= 0f && worst <= 5f && along >= 0f,
                Say("before", usual, "m on average; all within 4.2 m after", close, "s, farthest in the next 3 s", worst, "m; after his walk", along, "s"));
            _s.Run(12f);
            float later = bots.Average(id => From(id));
            _s.Check("WORD bots", "after ten seconds they stand as they did before", bots.All(id => _s.S(id).Life == LifeState.Healthy) && later >= 2.6f, Say("before", usual, "now", later));

            // Wait ---------------------------------------------------------------------------------------------------------
            yield return Together(772);
            Vector3[] places = bots.Select(id => _s.S(id).Position).ToArray();
            SayWord(0, QuickWord.Wait);
            float moved = 0f;
            _s.EachStep = () => moved = Mathf.Max(moved, bots.Select((id, i) => RogueStage.Flat(_s.S(id).Position, places[i])).Max());
            _s.LookAt(0, _s.At(9f));
            _s.Orders[0].Move = Vector2.up;
            _s.Run(2f);
            _s.Orders[0].Move = Vector2.zero;
            _s.Run(6.5f);
            float inTime = moved;
            _s.EachStep = null;
            float free = _s.Until(() => bots.Any(id => RogueStage.Flat(_s.S(id).Position, places[id - 1]) > 2f), 12f);
            _s.Check("WORD bots", "\"Đợi đã\": they stay where they are for ten seconds while he walks on, and then come after him", inTime <= 1.6f && free >= 0f, Say("moved at most", inTime, "m in 8.5 s; the first one leaves", free, "s later"));

            // Go sets them free --------------------------------------------------------------------------------------------
            yield return Together(773);
            places = bots.Select(id => _s.S(id).Position).ToArray();
            SayWord(0, QuickWord.Wait);
            _s.LookAt(0, _s.At(12f));
            _s.Orders[0].Move = Vector2.up;
            _s.Run(2.4f);
            _s.Orders[0].Move = Vector2.zero;
            float still = bots.Select((id, i) => RogueStage.Flat(_s.S(id).Position, places[i])).Max();
            SayWord(0, QuickWord.Go);
            float gone = _s.Until(() => bots.Any(id => RogueStage.Flat(_s.S(id).Position, places[id - 1]) > 2f), 5f);
            _s.Check("WORD bots", "\"Đi thôi\" sets them free before that", still <= 1.6f && gone >= 0f && gone < 4f, Say("moved", still, "then the first leaves after", gone));

            // Somebody falls -----------------------------------------------------------------------------------------------
            yield return Together(774);
            SayWord(0, QuickWord.Wait);
            _s.Run(1f);
            _s.Down(5);
            float helped = _s.Until(() => _s.S(5).Life == LifeState.Healthy, 14f);
            _s.Check("WORD bots", "somebody goes down while they wait: they help him at once", helped >= 0f, Say("on his feet after", helped));

            // Too far away -------------------------------------------------------------------------------------------------
            yield return Together(775, 5f);
            bool spot = _s.Spot(_s.Room, 18f, 23f, out Vector3 far);
            if (spot)
            {
                _s.Put(1, far);
                _s.Ticks(1);
                float at = From(1);
                SayWord(0, QuickWord.Wait);
                _s.Run(3f);
                _s.Check("WORD bots", "whoever is more than 16 m away does not hear it and comes nearer", RogueStage.Flat(_s.S(1).Position, far) > 2f, Say("from", at, "m to", From(1), "m"));
            }

            // They still defend themselves ---------------------------------------------------------------------------------
            yield return Together(776);
            SayWord(0, QuickWord.Wait);
            ZombieHandle[] three = { _s.Zombie(_s.At(14f, -1f), _s.Yaw + 180f, SpecialKind.None, SpawnKind.Horde, _s.Room), _s.Zombie(_s.At(14f, 1f), _s.Yaw + 180f, SpecialKind.None, SpawnKind.Horde, _s.Room), _s.Zombie(_s.At(15f), _s.Yaw + 180f, SpecialKind.None, SpawnKind.Horde, _s.Room) };
            float dead = _s.Until(() => three.All(z => !_s.Alive(z)), 9f);
            _s.Check("WORD bots", "while they wait they shoot what comes", dead >= 0f && bots.All(id => _s.S(id).Health > 40), Say("three dead after", dead, "s, health", string.Join("/", bots.Select(id => _s.S(id).Health))));
        }

        /// <summary>"Cần băng gạc": one bot comes and heals, below 60 only.</summary>
        private IEnumerator WordForABandage()
        {
            var report = new List<string>();
            foreach ((int health, bool asks, bool comes) in new[] { (50, true, true), (59, true, true), (60, true, false), (80, true, false), (50, false, false) })
            {
                yield return _s.Begin(Setup(781));
                _s.Calm();
                _s.Put(0, _s.Room);
                for (int id = 1; id < 6; id++)
                {
                    _s.Put(id, _s.Spot(_s.Room + Quaternion.Euler(0f, id * 72f, 0f) * Vector3.forward, 3f, 7f, out Vector3 place) ? place : _s.At(id));
                    _s.SetBrain(id, null);
                    _s.S(id).Medkits = id == 1 ? 0 : 1;
                }
                _s.S(0).Medkits = 0;
                _s.Run(2f);
                _s.S(0).Health = health;
                _s.Log.Clear();
                if (asks) SayWord(0, QuickWord.Medkit);
                float healed = _s.Until(() => _s.S(0).Health > health, 12f);
                int kits = Enumerable.Range(1, 5).Sum(id => _s.S(id).Medkits);
                int helpers = _s.Log.Where(e => e.Type == GameplayEventType.HealStarted && e.TargetId == 0).Select(e => e.ActorId).Distinct().Count();
                bool fine = healed >= 0f == comes && kits == (comes ? 3 : 4) && helpers == (comes ? 1 : 0);
                report.Add((asks ? "asks" : "is silent") + " with " + health + ": " + (healed >= 0f ? "healed to " + _s.S(0).Health + " after " + healed.ToString("0.0") + " s by " + helpers : "nobody") + ", medkits left " + kits + (fine ? "" : " WRONG"));
                _s.Check("WORD medkit", (asks ? "asking" : "saying nothing") + " with " + health + " health: " + (comes ? "one bot comes and spends one medkit" : "nobody comes"), fine, report[report.Count - 1]);
            }

            // Nobody has one.
            yield return _s.Begin(Setup(782));
            _s.Calm();
            _s.Put(0, _s.Room);
            for (int id = 1; id < 6; id++)
            {
                _s.Put(id, _s.Spot(_s.Room + Quaternion.Euler(0f, id * 72f, 0f) * Vector3.forward, 3f, 7f, out Vector3 place) ? place : _s.At(id));
                _s.SetBrain(id, null);
                _s.S(id).Medkits = 0;
            }
            _s.S(0).Medkits = 1;
            _s.S(0).Health = 30;
            _s.Run(1f);
            SayWord(0, QuickWord.Medkit);
            _s.Run(6f);
            _s.Check("WORD medkit", "without a medkit among them nobody comes, and his own stays his", _s.S(0).Health == 30 && _s.S(0).Medkits == 1, Say("health", _s.S(0).Health, "medkits", _s.S(0).Medkits));
        }
#endif

#if QA_PAIRS
        /// <summary>5.5.md A and 04-game-design.md 2.3: which pieces follow each other, over many runs and all the roads one can take.</summary>
        private IEnumerator PairsOfARun()
        {
            yield return _s.Begin(Setup(791));
            RunConfig run = _s.Sim.Config.Run;
            var wrong = new Dictionary<string, int>();
            var example = new Dictionary<string, string>();
            void Wrong(string what, string where)
            {
                wrong[what] = wrong.TryGetValue(what, out int n) ? n + 1 : 1;
                if (!example.ContainsKey(what)) example[what] = where;
            }
            var allowed = new HashSet<string> { "P01_P02", "P02_P01", "P04_P02", "P01_P05", "P06_P02", "P04_P06", "P05_P04", "P05_P01", "P02_P07", "P05_P07" };
            var opens = new HashSet<string> { "P01_P05", "P05_P04", "P05_P01", "P05_P07" };
            var seen = new Dictionary<string, int>[4];
            for (int i = 0; i < 4; i++) seen[i] = new Dictionary<string, int>();
            const int Runs = 4000;
            int jams = 0, rains = 0, offers = 0, both = 0;
            var perStage = new int[4];
            string Name(StagePlan p) => p.Second == RoutePiece.None ? p.First.ToString() : p.First + "_" + p.Second;
            for (ulong seed = 1; seed <= Runs; seed++)
                for (int way = 0; way < 8; way++)
                {
                    string where = "run " + seed + " way " + way;
                    var walked = new List<StagePlan>();
                    for (int stage = 0; stage < 4; stage++)
                    {
                        byte choices = (byte)(way & ((1 << stage) - 1));
                        StagePlan plan = RunPlanner.Stage(seed, stage, choices, run);
                        string name = Name(plan);
                        if (stage == 3 ? name != "P03" : !allowed.Contains(name)) Wrong("a pair that is not in the list", where + " stage " + (stage + 1) + " " + name);
                        if (stage == 0 && !opens.Contains(name)) Wrong("a first stage that may not open a run", where + " " + name);
                        if (stage == 2 && plan.First != RoutePiece.P02 && plan.Second != RoutePiece.P02) Wrong("a third stage without the market", where + " " + name);
                        if (stage < 3 && walked.Any(w => new[] { w.First, w.Second }.OrderBy(x => x).SequenceEqual(new[] { plan.First, plan.Second }.OrderBy(x => x)))) Wrong("the same two pieces twice in a run", where + " stage " + (stage + 1) + " " + name);
                        if (stage == 1 || stage == 2) if (walked[stage - 1].Second == plan.First) Wrong("through the door it came from into the same piece", where + " stage " + (stage + 1) + " " + name);
                        if (plan.Index != stage || stage < 3 && plan.Doors > 63) Wrong("index or doors", where);
                        if (stage > 0)
                        {
                            (StagePlan a, StagePlan b) = RunPlanner.Offer(seed, stage, choices, run);
                            offers++;
                            StagePlan took = (way >> (stage - 1) & 1) != 0 ? b : a;
                            if (Name(took) != name || took.Seed != plan.Seed || took.Mark != plan.Mark || took.Doors != plan.Doors) { if (stage == 3 || (choices >> (stage - 1) & 1) == (way >> (stage - 1) & 1)) Wrong("the road on the board is not the one that is played", where + " stage " + (stage + 1)); }
                            if (a.Mark == b.Mark) Wrong("two roads with the same mark", where + " stage " + (stage + 1) + " " + a.Mark);
                            if (stage < 3 && Name(a) == Name(b)) Wrong("two roads through the same pieces", where + " stage " + (stage + 1) + " " + Name(a));
                            int jam = (a.Mark == RouteMark.Jam ? 1 : 0) + (b.Mark == RouteMark.Jam ? 1 : 0), rain = (a.Mark == RouteMark.Rain ? 1 : 0) + (b.Mark == RouteMark.Rain ? 1 : 0);
                            if (jam > 1 || rain > 1) Wrong("two jams or two rains in one offer", where);
                            if (jam + rain == 2) both++;
                            if (stage == 3 && jam + rain > 0) Wrong("a jam or rain before the boss", where);
                            jams += jam;
                            rains += rain;
                            perStage[stage] += jam;
                        }
                        else if (plan.Mark != RouteMark.Familiar) Wrong("a first stage with a mark", where + " " + plan.Mark);
                        seen[stage][name] = seen[stage].TryGetValue(name, out int n) ? n + 1 : 1;
                        walked.Add(plan);
                    }
                }
            string report = string.Join("\n          ", wrong.Select(w => w.Key + ": " + w.Value + " times, e.g. " + example[w.Key]).Concat(seen.Take(3).Select((s, i) => "stage " + (i + 1) + ": " + string.Join(", ", s.OrderByDescending(p => p.Value).Select(p => p.Key + " " + (100f * p.Value / (Runs * 8)).ToString("0.0") + "%")))));
            _s.Check("MAP pairs", Runs + " runs on all eight ways: only pairs of the list, the first stage one that opens, the third with the market, no pair twice, never back into the piece one comes from, two different roads", wrong.Count == 0, report);
            _s.Check("MAP pairs", "every one of the ten pairs is played, and each of the four that open does open", allowed.All(a => seen.Take(3).Any(s => s.ContainsKey(a))) && opens.All(o => seen[0].TryGetValue(o, out int n) && n > Runs * 8 / 5), Say("first stages", string.Join(" ", seen[0].Select(p => p.Key + " " + p.Value))));
            float share = jams / (Runs * 16f);
            _s.Check("MAP jam", "about 35 in 100 offers into the second and third stage have one jammed road, none has two, and none is before the boss", share > 0.32f && share < 0.38f && perStage[3] == 0, Say("share", share, "stage 2", perStage[1], "stage 3", perStage[2], "rain and jam in one offer", both, "rain", rains / (Runs * 16f)));
            _s.Check("MAP seeds", "a third of all runs has the same way as another run of the ten before at most", WaysAlike(run, out string alike), alike);

        }

        private static bool WaysAlike(RunConfig run, out string report)
        {
            int alike = 0;
            var last = new Queue<string>();
            const int Runs = 1000;
            for (ulong seed = 1; seed <= Runs; seed++)
            {
                string way = string.Join(" ", Enumerable.Range(0, 3).Select(stage => { StagePlan p = RunPlanner.Stage(seed, stage, 0, run); return p.First + "_" + p.Second + "/" + p.Mark + "/" + p.Doors; }));
                if (last.Contains(way)) alike++;
                last.Enqueue(way);
                if (last.Count > 10) last.Dequeue();
            }
            report = Say(alike, "of", Runs);
            return alike <= Runs / 3;
        }

        /// <summary>Every number of a configuration by its name.</summary>
        private static void Numbers(object at, string path, Dictionary<string, float> all)
        {
            if (at == null || at is string) return;
            Type type = at.GetType();
            if (type.IsPrimitive || type.IsEnum)
            {
                all[path] = Convert.ToSingle(at, System.Globalization.CultureInfo.InvariantCulture);
                return;
            }
            if (at is IList list)
            {
                for (int i = 0; i < list.Count; i++) Numbers(list[i], path + "." + i, all);
                return;
            }
            foreach (FieldInfo field in type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
                Numbers(field.GetValue(at), (path.Length > 0 ? path + "." : "") + (field.Name.StartsWith("<") ? field.Name.Substring(1, field.Name.IndexOf('>') - 1) : field.Name.TrimStart('_')), all);
        }

        /// <summary>GD 8.2: the big blows show themselves half as long again, those of the cable and the porter too, and nothing else changes.</summary>
        private IEnumerator LongerWarnings()
        {
            yield return _s.Begin(Setup(792));
            MatchConfig usual = _s.Sim.Config;
            string[] mayChange = { "Boss.waveWarningSeconds", "Specials.Cable.windupSeconds", "Specials.Guard.windupSeconds", "Specials.Helmet.windupSeconds", "Specials.Mannequin.windupSeconds", "Specials.Porter.windupSeconds" };
            var told = new List<string>();
            bool good = true;
            for (byte night = 0; night < 3; night++)
            {
                var plain = new Dictionary<string, float>();
                var longer = new Dictionary<string, float>();
                Numbers(new RunVariant(night, RunVariant.EveryCard).Apply(usual), "", plain);
                Numbers(new RunVariant(night, RunVariant.EveryCard, true).Apply(usual), "", longer);
                string[] changed = plain.Keys.Where(k => plain[k] != longer[k]).OrderBy(k => k, StringComparer.Ordinal).ToArray();
                good &= changed.SequenceEqual(mayChange.Where(k => plain[k] != 0f)) && changed.All(k => Close(longer[k] / plain[k], 1.5f, 0.001f)) && plain.Count == longer.Count;
                told.Add("night " + night + ": " + string.Join(", ", changed.Select(k => k + " " + plain[k].ToString("0.###") + " -> " + longer[k].ToString("0.###"))));
            }
            _s.Check("AID warnings", "every big blow announces itself one and a half times as long, on each of the three nights, and no other number of the match changes", good, string.Join("\n          ", told));

            // In matches of their own, with the clock.
            var sweep = new float[2];
            var shock = new float[2];
            foreach (int which in new[] { 0, 1 })
            {
                MatchSetup setup = Setup(793);
                setup.LongWarnings = which == 1;
                yield return _s.Begin(setup);
                _s.Calm();
                _s.Put(0, _s.At(3f));
                _s.Ticks(2);
                Vector3 there = _s.At(4.8f);
                ZombieHandle porter = _s.Zombie(there, _s.Yaw + 180f, SpecialKind.Porter);
                Held(porter, there, _s.Yaw + 180f, () => _s.Log.Any(e => Braces(porter, e)), 5f);
                GameplayEvent begins = _s.Log.FirstOrDefault(e => Braces(porter, e));
                Held(porter, there, _s.Yaw + 180f, () => _s.Count(GameplayEventType.PorterSweep) > 0, 4f);
                GameplayEvent swings = _s.Log.FirstOrDefault(e => e.Type == GameplayEventType.PorterSweep);
                sweep[which] = begins.Tick > 0u && swings.Tick > 0u ? (swings.Tick - (float)begins.Tick) * Tick : -1f;
                _s.Calm();
                _s.Put(0, _s.At(1f));
                _s.Ticks(2);
                there = _s.At(8f);
                ZombieHandle cable = _s.Zombie(there, _s.Yaw + 180f, SpecialKind.Cable);
                Discharge(cable, there, _s.Yaw + 180f, out shock[which]);
            }
            _s.Check("AID warnings", "with the clock: the porter braces 0.7 s and then 1.05 s, the cable charges 1.2 s and then 1.8 s", Close(sweep[0], 0.7f, 0.04f) && Close(sweep[1], 1.05f, 0.04f) && Close(shock[0], 1.2f, 0.04f) && Close(shock[1], 1.8f, 0.04f),
                Say("porter", sweep[0], sweep[1], "cable", shock[0], shock[1]));

            // It goes along from stage to stage, and the next one may be without it.
            MatchSetup run = StageOf(794, 0, 0, true);
            run.Carry.LongWarnings = true;
            yield return _s.Begin(run);
            _s.Ticks(1);
            float first = _s.Sim.Config.Specials.Porter.windupSeconds;
            RunCarry next = RunRules.Leave(_s.Sim, run.Carry, _s.Sim.Context.Cards, new Bounds(_s.S(0).Position, Vector3.one * 2f));
            RunRules.Rest(next, _s.Sim.Config);
            bool goesOn = next.LongWarnings && next.Variant.LongWarnings;
            next.LongWarnings = false;
            yield return _s.Begin(new MatchSetup { Seed = next.RunSeed, HumanPrimary = WeaponId.Rifle, Carry = next });
            _s.Ticks(1);
            _s.Check("AID warnings", "a run keeps it from stage to stage until it is switched off, and then the next stage is an ordinary one", Close(first, 1.05f, 0.001f) && goesOn && Close(_s.Sim.Config.Specials.Porter.windupSeconds, 0.7f, 0.001f), Say("first stage", first, "goes on", goesOn, "switched off", _s.Sim.Config.Specials.Porter.windupSeconds));
        }
#endif
    }
}
#endif
