using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>How a bot plays the cards it has. Without the card every answer is the plain one.</summary>
    internal static class BotCardUse
    {
        /// <summary>Seen from the zone, a little in front of the teammate, who so covers the back.</summary>
        private const float CoverAngle = 45f, CoverShare = 0.8f;
        private const float PlayerPenalty = 15f;

        /// <summary>C01: draws the zombies off somebody on the ground, if the bot can take them and is not the one who helps.</summary>
        public static bool Whistles(IMatchView view, BotSquadBoard board, in SurvivorState self)
        {
            BotConfig config = view.Config.Bot;
            if (!CardRules.Has(view, self.Id, CardId.C01) || !CardRules.MayWhistle(view, self.Id) || self.Life != LifeState.Healthy || self.Health < config.botLureMinHealth ||
                board.ReviveTarget[self.Id] >= 0 || board.Role[self.Id] == BotRole.Watcher) return false;
            ref readonly HandState hand = ref view.Cards.Hand(self.Id);
            if (hand.LureCooldownLeft > 0f || hand.WhistleCooldownLeft > 0f) return false;
            for (int id = 0; id < view.SurvivorCount; id++)
            {
                if (view.Survivor(id).Life != LifeState.Downed) continue;
                float distance = HordeData.FlatDistance(view.Survivor(id).Position, self.Position);
                if (distance >= config.botLureMinDistance && distance <= config.botLureMaxDistance && IsHunted(view, id)) return true;
            }
            return false;
        }

        /// <summary>C02: a horde is here, and somebody stands near enough to gain from the beat.</summary>
        public static bool GivesBeat(IMatchView view, in SurvivorState self)
        {
            if (!CardRules.Has(view, self.Id, CardId.C02) || !CardRules.MayWhistle(view, self.Id) || self.Life != LifeState.Healthy ||
                view.Cards.Hand(self.Id).WhistleCooldownLeft > 0f) return false;
            bool heard = false;
            for (int id = 0; id < view.SurvivorCount && !heard; id++)
                heard = id != self.Id && view.Survivor(id).Life != LifeState.Dead && CardRules.Near(view, self.Id, id, view.Config.Cards.beatRange);
            if (!heard) return false;
            int hunters = 0;
            for (int slot = 0; slot < view.Zombies.Capacity; slot++)
            {
                ref readonly ZombieState zombie = ref view.Zombies.Get(slot);
                if (zombie.Mode != ZombieMode.Inactive && zombie.TargetSurvivorId >= 0 &&
                    HordeData.FlatDistance(zombie.Position, self.Position) <= view.Config.Bot.botBeatRange) hunters++;
            }
            return hunters >= view.Config.Bot.botBeatZombies;
        }

        /// <summary>
        /// C06: badly hurt it sits still, so that they forget it, if they are not upon it already. Not while somebody is down, and
        /// not when the team is about to leave.
        /// </summary>
        public static bool Hides(IMatchView view, BotSquadBoard board, in SurvivorState self, float nearestChaser)
        {
            if (!CardRules.Has(view, self.Id, CardId.C06) || self.Health >= view.Config.Bot.botHideHealth || board.BoardNow || board.DoorId == self.Id ||
                board.LeaderId == self.Id || board.Role[self.Id] != BotRole.None || nearestChaser > view.Config.Zombie.visionRange ||
                nearestChaser <= view.Config.Cards.hideRange) return false;
            for (int id = 0; id < view.SurvivorCount; id++) if (view.Survivor(id).Life == LifeState.Downed) return false;
            return true;
        }

        private static bool IsHunted(IMatchView view, int id)
        {
            for (int slot = 0; slot < view.Zombies.Capacity; slot++)
            {
                ref readonly ZombieState zombie = ref view.Zombies.Get(slot);
                if (zombie.Mode != ZombieMode.Inactive && zombie.TargetSurvivorId == id && view.Specials.IndexOf(slot) < 0) return true;
            }
            return false;
        }

        /// <summary>C07: a place to hold where a teammate stands close behind. Of two with the card only one moves.</summary>
        public static bool TryStandInFront(IMatchView view, BotSquadBoard board, int id, Vector3 own, out Vector3 place)
        {
            place = own;
            if (!CardRules.Has(view, id, CardId.C07)) return false;
            Vector3 center = view.Level.RescueZoneCenter;
            int mate = -1;
            float best = float.MaxValue;
            for (int other = 0; other < view.SurvivorCount; other++)
            {
                if (other == id || view.Survivor(other).Life != LifeState.Healthy || (other > id && CardRules.Has(view, other, CardId.C07))) continue;
                // Rather not at the elbow of a player.
                float distance = HordeData.FlatDistance(view.Survivor(other).Position, own) + (view.Survivor(other).IsHuman ? PlayerPenalty : 0f);
                if (distance >= best) continue;
                best = distance;
                mate = other;
            }
            if (mate < 0) return false;
            Vector3 position = view.Survivor(mate).Position, outward = position - center, ownWay = own - center;
            float yaw = outward.sqrMagnitude > 1f ? Mathf.Atan2(outward.x, outward.z) * Mathf.Rad2Deg : board.FormationYaw;
            // On the side of the teammate where its own place is.
            float side = Vector3.Cross(outward, ownWay).y < 0f ? -CoverAngle : CoverAngle;
            place = position + SurvivorGeometry.Forward(yaw + side, 0f) * (view.Config.Cards.blockRange * CoverShare);
            return true;
        }

        /// <summary>C08: next to somebody with rounds to spare it reloads early, next to somebody without it does not top up at all.</summary>
        public static float TopUpPercent(IMatchView view, int id)
        {
            BotConfig config = view.Config.Bot;
            if (!CardRules.Has(view, id, CardId.C08)) return config.botTacticalReloadPercent;
            CardRules.ReloadScale(view, id, out int donor);
            if (donor < 0) return config.botTacticalReloadPercent;
            return ReservePercent(view, donor) > config.botSwapMatePercent ? config.botSwapReloadPercent : 0f;
        }

        /// <summary>
        /// Bots shoot well and do not like to be close: a gun with rounds beats a blade, and a blade only an empty gun. A sidearm is as
        /// good as another, and a launcher is for somebody who thinks of the whole room.
        /// </summary>
        public static bool IsBetterGun(MatchConfig config, in WeaponState own, in WeaponState other)
        {
            if (other.Id.IsSidearm() || config.Weapons[(int)other.Id].blastRadius > 0f) return false;
            bool blade = config.Weapons[(int)own.Id].IsMelee;
            float has = blade ? 0f : RoundsPercent(config, own);
            if (config.Weapons[(int)other.Id].IsMelee) return !blade && has <= config.Bot.botTakeBladePercent;
            return has <= config.Bot.botSwapGunPercent && RoundsPercent(config, other) >= has + config.Bot.botSwapGunGain;
        }

        private static float RoundsPercent(MatchConfig config, in WeaponState weapon)
        {
            WeaponConfig numbers = config.Weapons[(int)weapon.Id];
            return 100f * (weapon.Magazine + weapon.Reserve) / (numbers.magazineSize + numbers.reserveMax);
        }

        public static float ReservePercent(IMatchView view, int id)
        {
            WeaponState primary = view.Survivor(id).Primary;
            int max = view.Config.Weapons[(int)primary.Id].reserveMax;
            return max > 0 ? 100f * primary.Reserve / max : 100f;
        }

        /// <summary>C15: the push comes back later, so it waits until it reaches more of them.</summary>
        public static int ZombiesForAPush(IMatchView view, int id) =>
            CardRules.Has(view, id, CardId.C15) ? view.Config.Bot.botDominoZombies : view.Config.Bot.botShoveZombies;

        /// <summary>D1: enough hurt teammates around that its own medkit is worth using, however well it is itself.</summary>
        public static bool SharesMedkit(IMatchView view, int id)
        {
            if (view.Survivor(id).Medkits <= 0 || !CardRules.Has(view, id, CardId.D1)) return false;
            int hurt = 0;
            for (int other = 0; other < view.SurvivorCount; other++)
                if (other != id && CardRules.SharesHeal(view, id, other) &&
                    CardRules.MostHealth(view, other) - view.Survivor(other).Health >= view.Config.Cards.shareHealOthers) hurt++;
            return hurt >= view.Config.Bot.botShareHealMates;
        }

        /// <summary>D2: an ammo box waits until those who would get a share are there.</summary>
        public static bool WaitsForMates(IMatchView view, int id, in PickupState pickup)
        {
            if (pickup.Kind != PickupKind.AmmoBox && pickup.Kind != PickupKind.AmmoHalf || !CardRules.Has(view, id, CardId.D2)) return false;
            CardConfig cards = view.Config.Cards;
            int alive = 0, near = 0;
            for (int other = 0; other < view.SurvivorCount; other++)
            {
                if (other == id || view.Survivor(other).Life != LifeState.Healthy) continue;
                alive++;
                if (HordeData.FlatDistance(view.Survivor(other).Position, pickup.Position) <= cards.shareAmmoRange) near++;
            }
            return near < Mathf.Min(cards.shareAmmoCount, alive);
        }

        /// <summary>How many zombies are after somebody.</summary>
        public static int Hunters(IMatchView view)
        {
            int count = 0;
            for (int slot = 0; slot < view.Zombies.Capacity; slot++)
                if (view.Zombies.Get(slot).Mode != ZombieMode.Inactive && view.Zombies.Get(slot).TargetSurvivorId >= 0) count++;
            return count;
        }

        /// <summary>D4: one of the sides the bell has told of, so that together they watch all of them.</summary>
        public static bool TryHearBell(IMatchView view, int id, out Vector3 place)
        {
            ref readonly TeamCardState team = ref view.Cards.Team;
            place = id % 3 == 0 ? team.BellA : id % 3 == 1 ? team.BellB : team.BellC;
            return team.BellLeft > 0f;
        }

        /// <summary>D5: one more goes along to help.</summary>
        public static int Guards(IMatchView view) =>
            view.Config.Bot.botReviveGuards + ((view.Cards.Team.Owned & CardOffers.Bit(CardId.D5)) != 0u ? 1 : 0);

        /// <summary>The nearest cabinet that can be opened now, or -1. Without a player this is the work of the leader.</summary>
        public static int CabinetToOpen(IMatchView view, in SurvivorState self)
        {
            int nearest = -1;
            float best = view.Config.Bot.botCabinetRange;
            for (int i = 0; i < view.Level.Cabinets.Count; i++)
            {
                if (!InteractionRules.TryGetPoint(view, self.Id, InteractKind.OpenCabinet, i, out Vector3 position) || !InteractionRules.IsUnlocked(view, i)) continue;
                float distance = HordeData.FlatDistance(position, self.Position);
                if (distance >= best) continue;
                best = distance;
                nearest = i;
            }
            return nearest;
        }
    }
}
