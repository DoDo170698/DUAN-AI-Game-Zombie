using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>
    /// What happens to the team between two stages (04-game-design.md of the roguelite run, section 1.4). No state of its
    /// own: a match, a saved run and a test all get the same answer.
    /// </summary>
    public static class RunRules
    {
        /// <summary>True in every stage of a run but the last one, which ends with the rescue.</summary>
        public static bool LeadsToSafeRoom(IMatchView view) => view.Run.State.Stage + 1 < view.Run.State.StageCount;

        public static bool DoorIsOpen(IMatchView view) => view.Match.Phase == MatchPhase.Holdout && view.Run.State.DoorProgress >= 1f;

        /// <summary>What the team defends: the breaker of a stage, or the place where the rescue comes.</summary>
        public static Vector3 StandCenter(IMatchView view) => LeadsToSafeRoom(view) ? view.Level.Exit.Breaker : view.Level.RescueZoneCenter;

        /// <summary>Cards belong to the run, everything else to the match.</summary>
        public static ulong CardSeed(IMatchView view) => view.Run.State.StageCount > 0 ? view.Run.State.Seed : view.Match.Seed;

        /// <summary>Everybody works it out from the road and the clock of the stage, so nothing has to be sent.</summary>
        internal static float Rain(IMatchView view) =>
            IsRainy(view) ? Mathf.SmoothStep(0f, 1f, view.Match.Elapsed / view.Config.Run.rainFadeSeconds) : 0f;

        /// <summary>How much of the usual distance a noise can be heard from, by survivors as well as by zombies.</summary>
        public static float HearingScale(IMatchView view) => IsRainy(view) ? view.Config.Run.rainNoiseScale : 1f;

        private static bool IsRainy(IMatchView view) => view.Run.State.StageCount > 0 && view.Run.State.Plan.Mark == RouteMark.Rain;

        // The door ------------------------------------------------------------------------------------------------------

        /// <summary>One bit for everybody who is healthy and not in the safe room yet.</summary>
        public static byte Outside(IMatchView view, Bounds room)
        {
            int outside = 0;
            for (int id = 0; id < view.SurvivorCount; id++)
                if (view.Survivor(id).Life == LifeState.Healthy && !room.Contains(view.Survivor(id).Position)) outside |= 1 << id;
            return (byte)outside;
        }

        /// <summary>Nobody on his feet is shut out. Whoever lies outside is; that is the decision of the one at the door.</summary>
        public static bool MayCloseDoor(IMatchView view, int survivorId, Bounds room) =>
            view.Survivor(survivorId).Life == LifeState.Healthy && room.Contains(view.Survivor(survivorId).Position) && Outside(view, room) == 0;

        /// <summary>Below zero: one player alone may take his time.</summary>
        public static float SafeSeconds(IMatchView view)
        {
            int players = 0;
            for (int id = 0; id < view.SurvivorCount; id++) if (view.Survivor(id).IsHuman) players++;
            return players > 1 ? view.Config.Run.safeRoomMaxSeconds : -1f;
        }

        /// <summary>
        /// The player has decided and only the others are missing. Who does nothing now is not asleep, and must not lose the vote.
        /// </summary>
        public static bool Waits(IMatchView view, int survivorId)
        {
            ref readonly RunViewState run = ref view.Run.State;
            ref readonly TeamCardState team = ref view.Cards.Team;
            if (team.VoteOf(survivorId) != 0 || run.Road == 0 && TeamVote.Of(run.Votes, survivorId) != 0) return true;
            return view.Match.Phase == MatchPhase.SafeRoom && run.Road != 0 && team.Turns == 0 && view.Cards.Hand(survivorId).Turns == 0;
        }

        // From one stage to the next --------------------------------------------------------------------------------------

        /// <summary>
        /// The run as the team stands in the safe room, at the moment the door shuts: nobody is healed yet. Choices still
        /// lacks the road into the next stage.
        /// </summary>
        /// <param name="before">What the team came with.</param>
        internal static RunCarry Leave(IMatchView view, RunCarry before, CardSystem cards, Bounds room)
        {
            var carry = new RunCarry
            {
                RunSeed = before.RunSeed, Stage = (byte)(before.Stage + 1), Choices = before.Choices,
                Team = new CarriedSurvivor[view.SurvivorCount],
                TeamCards = view.Cards.Team.Owned, TeamTurns = view.Cards.Team.Turns, TeamTurnsDone = cards.TeamTurnsDone, RareTeamTurns = cards.RareTeamTurns,
                Elapsed = before.Elapsed + view.Match.Elapsed, Kills = before.Kills + view.Match.ZombiesKilled,
                Difficulty = before.Difficulty, CardPool = before.CardPool, LongWarnings = before.LongWarnings, Player = before.Player
            };
            for (int id = 0; id < carry.Team.Length; id++)
            {
                ref readonly SurvivorState s = ref view.Survivor(id);
                ref CarriedSurvivor to = ref carry.Team[id];
                to.Dead = s.Life == LifeState.Dead || s.Life == LifeState.Downed && !room.Contains(s.Position);
                to.Health = to.Dead ? 0 : s.Health;
                to.Medkits = s.Medkits;
                to.Primary = s.Primary;
                to.Pistol = s.Pistol;
                to.Primary.Cooldown = to.Pistol.Cooldown = 0f;
                (to.Throwable, to.Throwables, to.Armor) = (s.Throwable, s.Throwables, s.Armor);
                to.Stats = s.Stats;
                // Both belong to the match that ends here.
                to.Stats.Outcome = SurvivorOutcome.None;
                to.Stats.LastZoneEntryTick = 0;
                cards.Pack(id, ref to);
            }
            return carry;
        }

        /// <summary>Everybody comes back to strength, the dead return at a price, and there are new cards for all.</summary>
        internal static void Rest(RunCarry carry, MatchConfig config)
        {
            for (int id = 0; id < carry.Team.Length; id++)
            {
                ref CarriedSurvivor s = ref carry.Team[id];
                if (s.Dead) Return(ref s, config);
                else
                {
                    s.Health = Mathf.Max(s.Health, Mathf.Min(config.Run.safeHealth, MostHealth(s, config)));
                    s.Medkits = Mathf.Max(s.Medkits, config.Run.safeMedkits);
                    s.Primary.Reserve = AtLeast(s.Primary, config.Run.safeAmmoShare, config);
                }
                if (config.Roguelite.enabled) s.Turns++;
            }
            if (config.Roguelite.enabled) carry.TeamTurns++;
        }

        private static void Return(ref CarriedSurvivor s, MatchConfig config)
        {
            s.Dead = false;
            s.Health = config.Run.returnHealth;
            s.Medkits = s.Throwables = s.Armor = 0;
            s.Throwable = GearKind.None;
            s.Primary = Loaded(s.Primary.Id, config);
            s.Primary.Reserve = 0;
            s.Primary.Reserve = AtLeast(s.Primary, config.Run.returnAmmoShare, config);
            s.Pistol = Loaded(s.Pistol.Id, config);
            // TurnsDone stays: the lost card was a turn, and that offer must not come back.
            if (s.Newest != CardId.None) s.Cards &= ~CardOffers.Bit(s.Newest);
            s.Newest = CardId.None;
            s.Health = Mathf.Min(s.Health, MostHealth(s, config));
        }

        private static int MostHealth(in CarriedSurvivor s, MatchConfig config) => CardRules.MostHealth(config, (s.Cards & CardOffers.Bit(CardId.C10)) != 0u);

        private static WeaponState Loaded(WeaponId id, MatchConfig config)
        {
            WeaponConfig weapon = config.Weapons[(int)id];
            return new WeaponState { Id = id, Magazine = weapon.magazineSize, Reserve = weapon.reserveMax };
        }

        private static int AtLeast(in WeaponState weapon, float share, MatchConfig config)
        {
            int most = config.Weapons[(int)weapon.Id].reserveMax;
            return most < 0 ? most : Mathf.Max(weapon.Reserve, Mathf.CeilToInt(most * share));
        }

        /// <summary>Whether a run from a file can be played on. The file may hold anything.</summary>
        public static bool IsValid(RunCarry carry, MatchConfig config)
        {
            if (carry?.Team == null || carry.Team.Length != MatchSimulation.TeamSize || carry.Stage < 1 || carry.Stage >= config.Run.stages.Count ||
                carry.Choices >> carry.Stage != 0 || !(carry.Elapsed >= 0f && carry.Elapsed < MostSeconds) || carry.Kills < 0 ||
                carry.TeamTurns > MostTurns || carry.TeamTurnsDone > MostTurns || carry.RareTeamTurns > MostTurns || !AreCards(carry.TeamCards, true, config) || !carry.Variant.IsValid(config) || carry.Player >= carry.Team.Length) return false;
            foreach (CarriedSurvivor s in carry.Team)
            {
                bool valid = !s.Dead && s.Health > 0 && s.Health <= config.Survivor.maxHealth && s.Medkits >= 0 && s.Medkits <= config.Survivor.medkitCarryMax &&
                             IsWeapon(s.Primary, false, config) && IsWeapon(s.Pistol, true, config) && s.Armor >= 0 && s.Armor <= config.Gear.vestPoints &&
                             (s.Throwable == GearKind.None ? s.Throwables == 0 : GearRules.IsThrown(s.Throwable) && s.Throwables > 0 && s.Throwables <= config.Gear.throwMost) && AreCards(s.Cards, false, config) &&
                             s.Turns <= MostTurns && s.TurnsDone <= MostTurns && s.Rerolled <= MostTurns && s.RerollsLeft <= MostTurns &&
                             (s.Newest == CardId.None || (int)s.Newest < 32 && (s.Cards & CardOffers.Bit(s.Newest)) != 0u);
                if (!valid) return false;
            }
            return true;
        }

        private const float MostSeconds = 86400f;
        private const int MostTurns = 32;

        private static bool IsWeapon(in WeaponState weapon, bool pistol, MatchConfig config)
        {
            if ((int)weapon.Id >= config.Weapons.Count || weapon.Id.IsSidearm() != pistol || weapon.Rounds > RoundKind.Pierce ||
                weapon.RoundsLeft < 0 || weapon.RoundsLeft > config.Gear.tinMost || (weapon.Rounds == RoundKind.Plain) != (weapon.RoundsLeft == 0)) return false;
            WeaponConfig numbers = config.Weapons[(int)weapon.Id];
            return weapon.Magazine >= 0 && weapon.Magazine <= numbers.magazineSize && weapon.Cooldown == 0f &&
                   (numbers.reserveMax < 0 ? weapon.Reserve == numbers.reserveMax : weapon.Reserve >= 0 && weapon.Reserve <= numbers.reserveMax);
        }

        private static bool AreCards(uint cards, bool team, MatchConfig config)
        {
            foreach (CardDef card in config.Cards.cards) if (card.team == team) cards &= ~CardOffers.Bit(card.id);
            return cards == 0u;
        }

        /// <param name="roadB">The outcome of the vote for the stage that comes next.</param>
        internal static void TakeRoad(RunCarry carry, bool roadB)
        {
            int bit = 1 << (carry.Stage - 1);
            carry.Choices = (byte)(roadB ? carry.Choices | bit : carry.Choices & ~bit);
        }

        /// <summary>Puts what was carried on a body that stands ready at the start of a stage.</summary>
        internal static void Arrive(in CarriedSurvivor from, ref SurvivorState s)
        {
            s.Health = from.Health;
            s.Medkits = from.Medkits;
            s.Primary = from.Primary;
            s.Pistol = from.Pistol;
            (s.Throwable, s.Throwables, s.Armor) = (from.Throwable, from.Throwables, from.Armor);
            s.Stats = from.Stats;
        }

        // A dead player in the body of a bot ------------------------------------------------------------------------------

        public static bool MayTakeBody(IMatchView view, int seat, int body, float deadSeconds) =>
            view.Survivor(seat).Life == LifeState.Dead && deadSeconds >= view.Config.Run.takeBodySeconds &&
            view.Survivor(body).Life == LifeState.Healthy && !view.Survivor(body).IsHuman;

        /// <summary>The healthy bot nearest to where the player died, -1 when there is none and he has to watch.</summary>
        public static int BodyFor(IMatchView view, int seat, float deadSeconds)
        {
            int nearest = -1;
            float best = float.MaxValue;
            for (int body = 0; body < view.SurvivorCount; body++)
            {
                float distance = (view.Survivor(body).Position - view.Survivor(seat).Position).sqrMagnitude;
                if (distance >= best || !MayTakeBody(view, seat, body, deadSeconds)) continue;
                best = distance;
                nearest = body;
            }
            return nearest;
        }
    }
}
