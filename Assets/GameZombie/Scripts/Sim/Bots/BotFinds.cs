using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>What a bot thinks of guns and gear: what it picks up, what it leaves to the player, and from how far it shoots.</summary>
    internal static class BotFinds
    {
        /// <summary>So many metres further it walks for a plain gun instead of one that needs a good hand.</summary>
        private const float FussyGun = 4f;
        private const float LongShare = 1.15f, ShortShare = 0.75f, ArrowShare = 0.7f, ShellShare = 0.6f;

        /// <summary>Whether it has a use for a gun or a piece of gear.</summary>
        public static bool Wants(IMatchView view, in SurvivorState self, in PickupState pickup)
        {
            if (pickup.Kind == PickupKind.Gun) return BotCardUse.IsBetterGun(view.Config, self.Primary, pickup.Gun);
            if (!GearRules.Helps(view, self.Id, pickup.Gear)) return false;
            switch (pickup.Gear)
            {
                case GearKind.Vest: return self.Armor < view.Config.Bot.botVestBelow;
                case GearKind.Drink: return self.Health < view.Config.Bot.botDrinkHealth;
                // To be quiet is an idea of the player.
                case GearKind.Silencer: return false;
                default: return GearRules.IsThrown(pickup.Gear) ? self.Throwables == 0
                    : self.Primary.RoundsLeft == 0 && GearRules.GunFor(view.Config, self, pickup.Gear) == WeaponSlot.Primary;
            }
        }

        /// <summary>How much further away it seems to be than it is.</summary>
        public static float Reluctance(in PickupState pickup)
        {
            if (pickup.Kind != PickupKind.Gun) return 0f;
            WeaponId gun = pickup.Gun.Id;
            return gun == WeaponId.Sniper || gun == WeaponId.Crossbow || gun == WeaponId.Sawed ? FussyGun : 0f;
        }

        /// <summary>The mat by the start is laid out for the players: whoever is near it and has nothing but a blade chooses first.</summary>
        public static bool IsPlayersTurn(IMatchView view, int item)
        {
            BotConfig config = view.Config.Bot;
            int find = item - view.Level.FirstFind;
            if (find < 0 || !view.Level.Finds[find].OnMat || view.Match.Tick >= SimTime.ToTicks(config.botMatDelay)) return false;
            for (int id = 0; id < view.SurvivorCount; id++)
            {
                ref readonly SurvivorState player = ref view.Survivor(id);
                if (player.IsHuman && player.Life == LifeState.Healthy && view.Config.Weapons[(int)player.Primary.Id].IsMelee &&
                    HordeData.FlatDistance(player.Position, view.Pickup(item).Position) <= config.botYieldRange) return true;
            }
            return false;
        }

        /// <summary>So long a bot leaves a find to the player who has come near it.</summary>
        public static float PlayersSeconds(IMatchView view, int human, in PickupState pickup)
        {
            BotConfig config = view.Config.Bot;
            bool his = pickup.Kind == PickupKind.Gun ? view.Config.Weapons[(int)view.Survivor(human).Primary.Id].IsMelee
                : pickup.Kind == PickupKind.Gear && GearRules.Helps(view, human, pickup.Gear);
            return his ? config.botFindDelay : config.botPickupDelay;
        }

        public static float FireRange(BotConfig config, WeaponId gun)
        {
            switch (gun)
            {
                case WeaponId.Sniper: return config.botFireRangeRifle * LongShare;
                case WeaponId.Crossbow: return config.botFireRangeRifle * ArrowShare;
                case WeaponId.Launcher: return config.botFireRangeRifle * ShellShare;
                case WeaponId.Sawed: return config.botFireRangeShotgun * ShortShare;
            }
            switch (gun.Like())
            {
                case WeaponId.Rifle: return config.botFireRangeRifle;
                case WeaponId.Smg: return config.botFireRangeSmg;
                case WeaponId.Shotgun: return config.botFireRangeShotgun;
                default: return config.botFireRangePistol;
            }
        }
    }
}
