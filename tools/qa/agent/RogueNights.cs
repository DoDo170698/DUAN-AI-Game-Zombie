#if QA_CABLE
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Qa
{
    /// <summary>
    /// Which special zombies a night brings, against 04-game-design.md 6.4: read from the plans of many seeds, without playing them.
    /// That a new kind comes alone, and that a cable and a porter never meet in a narrow place, is counted in whole matches (RogueStats).
    /// </summary>
    internal sealed partial class RogueRules
    {
        private static readonly SpecialKind[] Bigs = { SpecialKind.Speaker, SpecialKind.Mannequin, SpecialKind.Guard, SpecialKind.Cable, SpecialKind.Porter };
        // 6.3 and 6.4 of the design; 07-ly-do-quay-lai.md 1 for the easy and the hard night.
        private static readonly int[] PointsOfAStage = { 6, 12, 18, 6 };
        private static int PriceOf(SpecialKind kind) => kind == SpecialKind.Helmet ? 1 : kind == SpecialKind.Porter ? 4 : 3;

        private IEnumerator WhoComes()
        {
            yield return _s.Begin(Setup(651));
            MatchConfig usual = _s.Sim.Config;
            const int Runs = 400;
            string[] nights = { "Dạo Đêm", "Đêm Thường", "Thức Trắng" };
            var wrong = new List<string>();
            var report = new List<string>();
            var firsts = new Dictionary<SpecialKind, int>();
            void Wrong(string what) { if (wrong.Count < 6) wrong.Add(what); else if (wrong.Count == 6) wrong.Add("..."); }
            for (byte night = 0; night < 3; night++)
            {
                MatchConfig config = new RunVariant(night, RunVariant.EveryCard).Apply(usual);
                for (int stage = 0; stage < 4; stage++)
                {
                    int points = Mathf.FloorToInt(PointsOfAStage[stage] * usual.Run.difficulties[night].specialScale + 0.5f);
                    int helmets = 0, bigs = 0, spent = 0, without = 0;
                    var kinds = new Dictionary<SpecialKind, int>();
                    for (ulong run = 1; run <= Runs; run++)
                    {
                        byte choices = (byte)((run * 2654435761u >> 7) & 7u);
                        StagePlan plan = RunPlanner.Stage(run, stage, choices, config.Run);
                        SpecialPlan who = SpecialPlan.Choose(plan.Seed, config, plan);
                        SpecialKind[] there = Bigs.Where(k => who.Count(k) > 0).ToArray();
                        int cost = who.Helmets + Bigs.Sum(k => PriceOf(k) * who.Count(k));
                        string name = nights[night] + " run " + run + " stage " + (stage + 1) + ": " + who.Helmets + " helmets, " + string.Join(" ", there.Select(k => who.Count(k) + " " + k));
                        helmets += who.Helmets;
                        bigs += there.Sum(k => who.Count(k));
                        spent += cost;
                        foreach (SpecialKind kind in there) kinds[kind] = kinds.TryGetValue(kind, out int n) ? n + 1 : 1;
                        if (cost > points) Wrong(name + " costs " + cost + " of " + points);
                        if (who.Guards > 2 || who.Mannequins > 2 || who.Cables > (stage >= 2 ? 2 : 1) * 2 || who.Porters > 1 && stage < 2) Wrong(name + ": too many of a kind");
                        bool quiet = plan.Mark == RouteMark.Quiet;
                        if (quiet && who.Guards == 0) Wrong(name + ": a quiet road without a guard");
                        if (night == RunVariant.Easy) { if (who.Helmets == 0) without++; }
                        else if (stage == 0 && (there.Length != 1 || who.Helmets == 0)) Wrong(name + ": the first stage has helmets and one other kind");
                        // The road may have promised a guard besides.
                        else if (stage == 1 && (there.Length < 3 || there.Length > (quiet ? 4 : 3) || who.Helmets == 0 && !quiet)) Wrong(name + ": the second stage brings two more kinds");
                        else if (stage == 2 && night == RunVariant.Normal && there.Length != 5) Wrong(name + ": the third stage has all of them");
                        if (stage == 3 && there.Any(k => k != SpecialKind.Speaker && k != SpecialKind.Cable) && !quiet) Wrong(name + ": before the boss only what helps against him");
                        if (stage == 0 && night == RunVariant.Normal && there.Length == 1) firsts[there[0]] = firsts.TryGetValue(there[0], out int f) ? f + 1 : 1;
                    }
                    report.Add(nights[night] + " " + (stage + 1) + ": " + points + " points, " + (spent / (float)Runs).ToString("0.0") + " spent, " + (helmets / (float)Runs).ToString("0.0") + " helmets, " + (bigs / (float)Runs).ToString("0.0") + " big; share of runs " +
                               string.Join(" ", Bigs.Select(k => k + " " + (100f * (kinds.TryGetValue(k, out int c) ? c : 0) / Runs).ToString("0") + "%")) + (without > 0 ? "; without any helmet " + without : ""));
                }
            }
            _s.Check("RT-06 nights", "first stage helmets and one other kind, second two more, third all, last only speaker and cable, within the points of the stage, over " + Runs + " runs of each night", wrong.Count == 0, string.Join("\n          ", wrong.Concat(report)));
            _s.Check("RT-06 nights", "each of the five kinds is the first one in 10 to 30 of 100 runs", firsts.Count == 5 && firsts.Values.All(n => n >= Runs / 10 && n <= Runs * 3 / 10), string.Join(" ", Bigs.Select(k => k + " " + (firsts.TryGetValue(k, out int n) ? n : 0))));

            // What the second and third stage bring is new to the team first of all: whoever came in stage 1 is known.
            int fresh = 0;
            for (ulong run = 1; run <= Runs; run++)
            {
                SpecialKind[] Of(int stage)
                {
                    StagePlan plan = RunPlanner.Stage(run, stage, 0, usual.Run);
                    SpecialPlan who = SpecialPlan.Choose(plan.Seed, usual, plan);
                    return Bigs.Where(k => who.Count(k) > 0).ToArray();
                }
                if (Of(1).Except(Of(0)).Count() >= 2) fresh++;
            }
            _s.Check("RT-06 nights", "the second stage has two kinds the first one did not have", fresh == Runs, Say(fresh, "of", Runs));

            // A match of its own.
            var single = new List<string>();
            bool fine = true;
            int withCable = 0, withPorter = 0;
            for (ulong seed = 0; seed < 10; seed++)
            {
                SpecialPlan who = SpecialPlan.Choose(seed, usual);
                fine &= !(who.Cables > 0 && who.Porters > 0) && who.Helmets + Bigs.Sum(k => PriceOf(k) * who.Count(k)) <= usual.Specials.budget;
                if (who.Cables > 0) withCable++;
                if (who.Porters > 0) withPorter++;
                if (seed < 5) single.Add(who.Helmets + "h " + string.Join(" ", Bigs.Where(k => who.Count(k) > 0).Select(k => who.Count(k) + " " + k)));
            }
            _s.Check("RT-06 nights", "a match of its own has a cable or a porter in some nights, never both", fine && withCable > 0 && withPorter > 0, string.Join(" | ", single));

            // Switched off, the plans are those of build 5.3.
            MatchConfig off = usual.Copy();
            off.Specials = usual.Specials.Copy();
            off.Specials.Cable = usual.Specials.Cable.Copy();
            off.Specials.Porter = usual.Specials.Porter.Copy();
            off.Specials.Cable.maxAlive = off.Specials.Porter.maxAlive = 0;
            int left = 0;
            for (ulong run = 1; run <= 100; run++)
                for (int stage = 0; stage < 4; stage++)
                {
                    StagePlan plan = RunPlanner.Stage(run, stage, 0, off.Run);
                    SpecialPlan who = SpecialPlan.Choose(plan.Seed, off, plan);
                    if (who.Cables + who.Porters > 0) left++;
                }
            _s.Check("RT-06 nights", "both can be switched off", left == 0, Say("stages with one of them", left));
        }

        /// <summary>Where 2000 runs go on all eight ways: pieces, doors, marks and seeds, as one number.</summary>
        private static ulong PlanPrint(RunConfig run)
        {
            ulong print = 14695981039346656037UL;
            void Add(ulong value)
            {
                for (int i = 0; i < 8; i++)
                {
                    print = (print ^ (value & 0xffUL)) * 1099511628211UL;
                    value >>= 8;
                }
            }
            for (ulong seed = 1; seed <= 2000; seed++)
                for (int way = 0; way < 8; way++)
                    for (int stage = 0; stage < 4; stage++)
                    {
                        StagePlan plan = RunPlanner.Stage(seed, stage, (byte)(way & ((1 << stage) - 1)), run);
                        Add(((ulong)plan.First << 24) | ((ulong)plan.Second << 16) | ((ulong)plan.Mark << 8) | plan.Doors);
                        Add(plan.Seed);
                    }
            return print;
        }

        /// <summary>From the sources of build 5.4 (.tmp/ws/next, 27/12/2026).</summary>
        private const ulong PlanPrintOf54 = 0x8a9a38a75f14e0b1UL;

        /// <summary>Build 5.5 has a switch for its new pairs and its jam. Without them its runs have to be those of 5.4.</summary>
        private IEnumerator PlansOfTheRuns()
        {
            yield return _s.Begin(Setup(652));
            RunConfig run = _s.Sim.Config.Run.Copy();
#if QA_PAIRS
            run.morePairs = false;
            run.jamChance = 0f;
#endif
            ulong print = PlanPrint(run);
            _s.Check("MAP off", "2000 runs on all their ways go where they went in build 5.4 while nothing new is switched on", print == PlanPrintOf54, "0x" + print.ToString("x16") + "UL");
        }
    }
}
#endif
