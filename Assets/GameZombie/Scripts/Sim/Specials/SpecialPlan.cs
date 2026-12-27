using System;
using System.Collections.Generic;

namespace GameZombie.Sim
{
    /// <summary>
    /// What the match buys with its points, fixed by the seed before it starts. <see cref="MatchLayout"/> needs the number of
    /// mannequins and guards: both stand in the level from the start, and clients work out for themselves which of the
    /// mannequins in the scene are real.
    /// </summary>
    public struct SpecialPlan : IEquatable<SpecialPlan>
    {
        public byte Helmets, Speakers, Mannequins, Guards, Cables, Porters;

        /// <summary>Neighbouring seeds get neighbouring nights. Kinds that are switched off are left out, not replaced.</summary>
        /// <param name="stage">A stage of a run has its own number of points, and its own kinds as soon as there is a cable or a porter.</param>
        public static SpecialPlan Choose(ulong seed, MatchConfig config, StagePlan? stage = null)
        {
            SpecialConfig specials = config.Specials;
            if (stage.HasValue && (specials.Cable.maxAlive > 0 || specials.Porter.maxAlive > 0)) return ForStage(stage.Value, config);
            SpecialNight night = specials.nights[(int)(seed % (ulong)specials.nights.Count)];
            int points = stage.HasValue ? config.Run.stages[stage.Value.Index].specialBudget : specials.budget;
            int times = specials.budget > 0 ? Math.Max(1, (int)Math.Ceiling(points / (float)specials.budget)) : 1;
            int wantedGuards = night.guards * times;
            if (stage.HasValue && stage.Value.Mark == RouteMark.Quiet) wantedGuards = Math.Max(wantedGuards, config.Run.quietGuards);
            var plan = new SpecialPlan();
            plan.Buy(SpecialKind.Cable, night.cables * times, specials, ref points);
            plan.Buy(SpecialKind.Porter, night.porters * times, specials, ref points);
            // These are there from the start, so there can never be more than may be alive at once.
            int guards = Math.Min(wantedGuards, specials.Guard.maxAlive);
            // Next to a porter the points are not enough for two mannequins and him, and he should not become rare.
            if (plan.Porters > 0) plan.Buy(SpecialKind.Guard, guards, specials, ref points);
            plan.Buy(SpecialKind.Mannequin, Math.Min(night.mannequins * times, specials.Mannequin.maxAlive), specials, ref points);
            plan.Buy(SpecialKind.Guard, guards - plan.Guards, specials, ref points);
            plan.Buy(SpecialKind.Speaker, night.speakers * times, specials, ref points);
            plan.Buy(SpecialKind.Helmet, night.helmets * times, specials, ref points);
            return plan;
        }

        /// <summary>
        /// Section 6.4 of the design: one of every kind that <see cref="KindsOf"/> gives the stage, as far as the points go, and
        /// helmets for the rest. A long night has points for a second cable. No helmets before the boss.
        /// </summary>
        private static SpecialPlan ForStage(in StagePlan stage, MatchConfig config)
        {
            SpecialConfig specials = config.Specials;
            int points = config.Run.stages[stage.Index].specialBudget;
            var plan = new SpecialPlan();
            // The road has promised him.
            if (stage.Mark == RouteMark.Quiet) plan.Buy(SpecialKind.Guard, Math.Min(config.Run.quietGuards, specials.Guard.maxAlive), specials, ref points);
            foreach (SpecialKind kind in KindsOf(stage, config)) if (plan.Count(kind) == 0) plan.Buy(kind, 1, specials, ref points);
            if (IsLast(stage, config)) return plan;
            if (plan.Cables > 0) plan.Buy(SpecialKind.Cable, CablesAtOnce(specials, stage) - 1, specials, ref points);
            plan.Buy(SpecialKind.Helmet, points, specials, ref points);
            return plan;
        }

        /// <summary>
        /// The kinds a stage of a run may show beside the helmet: one in the first, two more in the second, all from the third on.
        /// Those the team has not met yet come first. The last stage goes over two of them again before the boss.
        /// </summary>
        internal static List<SpecialKind> KindsOf(in StagePlan stage, MatchConfig config)
        {
            SimRandom dice = RunPlanner.KindDice(stage.RunSeed);
            var kinds = new List<SpecialKind>(5);
            if (IsLast(stage, config))
            {
                kinds.Add(SpecialKind.Speaker);
                kinds.Add(SpecialKind.Cable);
            }
            else for (var kind = SpecialKind.Speaker; kind <= SpecialKind.Porter; kind++) if (kind != SpecialKind.Showman) kinds.Add(kind);
            kinds.RemoveAll(kind => config.Specials.Of(kind).maxAlive == 0);
            for (int i = 0; i < kinds.Count; i++)
            {
                int pick = dice.Range(i, kinds.Count);
                (kinds[i], kinds[pick]) = (kinds[pick], kinds[i]);
            }
            if (IsLast(stage, config)) return kinds;
            int known = stage.Index == 0 ? 0 : Math.Min(2 * stage.Index - 1, kinds.Count), shown = Math.Min(2 * stage.Index + 1, kinds.Count);
            List<SpecialKind> order = kinds.GetRange(known, shown - known);
            order.AddRange(kinds.GetRange(0, known));
            return order;
        }

        private static bool IsLast(in StagePlan stage, MatchConfig config) => stage.Index == config.Run.stages.Count - 1;

        /// <summary>How many cables may be alive at the same time.</summary>
        internal static int CablesAtOnce(SpecialConfig config, in StagePlan? stage) =>
            config.Cable.maxAlive > 0 && stage.HasValue && stage.Value.Index >= config.cableLateStage ? Math.Max(config.Cable.maxAlive, config.cableLateMaxAlive) : config.Cable.maxAlive;

        public int Count(SpecialKind kind)
        {
            switch (kind)
            {
                case SpecialKind.Helmet: return Helmets;
                case SpecialKind.Speaker: return Speakers;
                case SpecialKind.Mannequin: return Mannequins;
                case SpecialKind.Guard: return Guards;
                case SpecialKind.Cable: return Cables;
                case SpecialKind.Porter: return Porters;
                default: return 0;
            }
        }

        private void Buy(SpecialKind kind, int wanted, SpecialConfig config, ref int points)
        {
            SpecialKindConfig numbers = config.Of(kind);
            int count = numbers.maxAlive == 0 ? 0 : Math.Max(0, Math.Min(points / numbers.cost, wanted));
            points -= count * numbers.cost;
            switch (kind)
            {
                case SpecialKind.Helmet: Helmets += (byte)count; break;
                case SpecialKind.Speaker: Speakers += (byte)count; break;
                case SpecialKind.Mannequin: Mannequins += (byte)count; break;
                case SpecialKind.Guard: Guards += (byte)count; break;
                case SpecialKind.Cable: Cables += (byte)count; break;
                case SpecialKind.Porter: Porters += (byte)count; break;
            }
        }

        public bool Equals(SpecialPlan other) =>
            Helmets == other.Helmets && Speakers == other.Speakers && Mannequins == other.Mannequins && Guards == other.Guards && Cables == other.Cables && Porters == other.Porters;
        public override bool Equals(object other) => other is SpecialPlan plan && Equals(plan);
        public override int GetHashCode() => (Helmets, Speakers, Mannequins, Guards, Cables, Porters).GetHashCode();
    }
}
