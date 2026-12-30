using System;
using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>
    /// What a team could own that has played up to a stage: for trying a stage out without the ones before it. The same seed
    /// always gives the same cards, weapons and roads.
    /// </summary>
    internal static class RunShortcut
    {
        private const float StageSeconds = 270f;
        private const int StageKills = 90;
        private const int MostTries = 1000;

        /// <param name="stage">0 for the first, which nobody brings anything to.</param>
        /// <param name="original">As it comes from the assets, before the variant.</param>
        /// <param name="road">
        /// The mark of the stage. A road is never made up: when the seed offers no such road, the next seed that does is taken, and
        /// the run that comes back is one that could have been played. Null takes any.
        /// </param>
        public static RunCarry To(ulong runSeed, int stage, WeaponId primary, MatchConfig original, RunVariant variant, RouteMark? road = null)
        {
            MatchConfig config = variant.Apply(original);
            byte choices = 0;
            for (int tries = 0; !TakeRoads(runSeed, stage, road, config.Run, out choices); runSeed++)
                if (++tries == MostTries) throw new ArgumentException("No road into stage " + (stage + 1) + " is " + road + ".", nameof(road));
            RunCarry carry = RunCarry.Begin(runSeed, variant);
            if (stage == 0) return carry;
            carry.Stage = (byte)stage;
            carry.Elapsed = stage * StageSeconds;
            carry.Kills = stage * StageKills;
            carry.Choices = choices;
            carry.Team = new CarriedSurvivor[MatchSimulation.TeamSize];
            for (int id = 0; id < carry.Team.Length; id++)
                carry.Team[id] = Survivor(runSeed, id, stage, id == 0 ? primary : config.Bot.PrimaryOf(id - 1), config);
            if (!config.Roguelite.enabled) return carry;
            SimRandom dice = RunPlanner.ShortcutDice(runSeed, (uint)carry.Team.Length);
            // One vote in every safe room.
            for (; carry.TeamTurnsDone < stage; carry.TeamTurnsDone++)
            {
                bool rare = RunPlanner.Stage(runSeed, carry.TeamTurnsDone, choices, config.Run).Mark == RouteMark.Blackout;
                carry.TeamCards |= CardOffers.Bit(Pick(CardOffers.Team(runSeed, carry.TeamTurnsDone, carry.TeamCards, config.Cards, rare), ref dice, config));
            }
            return carry;
        }

        /// <summary>The roads a team of bots takes, the last one with the mark that is asked for.</summary>
        /// <returns>False when there is no such road.</returns>
        private static bool TakeRoads(ulong runSeed, int stage, RouteMark? mark, RunConfig config, out byte choices)
        {
            choices = 0;
            for (int next = 1; next <= stage; next++)
                if (RunPlanner.Dice(runSeed, next).Range(0, 2) == 1) choices |= (byte)(1 << (next - 1));
            if (!mark.HasValue || RunPlanner.Stage(runSeed, stage, choices, config).Mark == mark) return true;
            if (stage > 0) choices ^= (byte)(1 << (stage - 1));
            return RunPlanner.Stage(runSeed, stage, choices, config).Mark == mark;
        }

        /// <summary>As he leaves a safe room: with at least what it gives, and often a little more.</summary>
        private static CarriedSurvivor Survivor(ulong runSeed, int id, int stage, WeaponId primary, MatchConfig config)
        {
            SimRandom dice = RunPlanner.ShortcutDice(runSeed, (uint)id);
            var s = new CarriedSurvivor
            {
                Health = dice.Range(config.Run.safeHealth, config.Survivor.maxHealth + 1),
                Medkits = Mathf.Min(config.Run.safeMedkits, config.Survivor.medkitCarryMax),
                Primary = Loaded(primary.IsSidearm() ? WeaponId.Rifle : primary, dice.Range(config.Run.safeAmmoShare, 1f), config),
                Pistol = Loaded(WeaponId.Pistol, 1f, config)
            };
            if (!config.Roguelite.enabled) return s;
            s.RerollsLeft = (byte)Mathf.Clamp(config.Roguelite.rerollsPerMatch, 0, byte.MaxValue);
            CardId job = JobCards.Card(config, id);
            if (job != CardId.None) (s.Cards, s.TurnsDone) = (CardOffers.Bit(job), 1);
            // The card everybody begins with, and one from every safe room.
            for (; s.TurnsDone <= stage; s.TurnsDone++)
            {
                CardId card = Pick(CardOffers.Personal(runSeed, id, s.TurnsDone, 0, s.Cards, config.Cards), ref dice, config);
                if (card == CardId.None) continue;
                s.Cards |= CardOffers.Bit(card);
                if (s.TurnsDone > 0) s.Newest = card;
            }
            return s;
        }

        private static WeaponState Loaded(WeaponId id, float share, MatchConfig config)
        {
            WeaponConfig weapon = config.Weapons[(int)id];
            return new WeaponState { Id = id, Magazine = weapon.magazineSize, Reserve = weapon.reserveMax < 0 ? weapon.reserveMax : Mathf.CeilToInt(weapon.reserveMax * share) };
        }

        /// <summary>Any of the three, but none that a bot would never take while there is another.</summary>
        private static CardId Pick(in CardOffer offer, ref SimRandom dice, MatchConfig config)
        {
            int first = dice.Range(0, 3);
            CardId second = CardId.None;
            for (int i = 0; i < 3; i++)
            {
                CardDef card = config.Cards.Find(offer[(first + i) % 3]);
                if (card == null) continue;
                if (!card.botRefuses) return card.id;
                second = card.id;
            }
            return second;
        }
    }
}
