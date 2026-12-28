using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>
    /// What the cards change. The simulation, the prediction of a client, the bots and the HUD all ask here, so they never
    /// disagree. Without cards every answer is the plain rule.
    /// </summary>
    public static class CardRules
    {
        /// <summary>Counts the cards of the team too.</summary>
        public static bool Has(IMatchView view, int id, CardId card) =>
            ((view.Cards.Hand(id).Owned | view.Cards.Team.Owned) & CardOffers.Bit(card)) != 0u;

        /// <summary>
        /// Share of the usual time, fixed when the reload starts. donorId is the teammate whose magazine is used, -1 for none.
        /// </summary>
        public static float ReloadScale(IMatchView view, int id, out int donorId)
        {
            CardConfig cards = view.Config.Cards;
            donorId = Has(view, id, CardId.C08) ? MagazineDonor(view, id) : -1;
            float scale = donorId >= 0 ? cards.swapReloadScale : 1f;
            if (Has(view, id, CardId.D5) && AnyoneDowned(view)) scale *= cards.rescueReloadScale;
            return scale < 1f ? Mathf.Max(scale, cards.reloadFloorScale) : 1f;
        }

        public static bool MayReload(IMatchView view, int id) => !HoldsLastRounds(view, id) || view.Survivor(id).Primary.Magazine <= 0;

        /// <summary>Asked before the shot leaves the magazine.</summary>
        public static bool BodyCountsAsHead(IMatchView view, int id)
        {
            if (!HoldsLastRounds(view, id)) return false;
            WeaponState weapon = view.Survivor(id).Primary;
            CardConfig cards = view.Config.Cards;
            return weapon.Magazine > 0 && weapon.Magazine <= (weapon.Id.Like() == WeaponId.Shotgun ? cards.lastRoundsShotgun : cards.lastRounds);
        }

        /// <summary>The pistol is left out: its rounds never end, so the price would mean nothing and every third shot would kill.</summary>
        private static bool HoldsLastRounds(IMatchView view, int id) =>
            Has(view, id, CardId.C14) && view.Survivor(id).Active != WeaponSlot.Pistol && !HoldsBlade(view, id);

        /// <summary>A blade counts as one round that is always there, which is nothing for the cards about rounds.</summary>
        private static bool HoldsBlade(IMatchView view, int id) =>
            view.Survivor(id).Active != WeaponSlot.Pistol && view.Config.Weapons[(int)view.Survivor(id).Primary.Id].IsMelee;

        /// <summary>
        /// What the cards make of one pellet, on top of the factor for the head. The zone itself stays what it is, so a body is no
        /// head hit for anything else.
        /// </summary>
        /// <param name="bodyAsHead">C14, as it was when the shot left the magazine.</param>
        /// <param name="unaware">C04, for a zombie that had noticed nobody when the shot reached it.</param>
        internal static float DamageScale(CardConfig cards, WeaponConfig weapon, HitZone zone, bool bodyAsHead, bool unaware)
        {
            float scale = bodyAsHead && zone == HitZone.Body ? weapon.headMultiplier : 1f;
            if (unaware) scale *= cards.surpriseScale;
            return Mathf.Min(scale, cards.damageCeilingScale);
        }

        internal static bool IsUnaware(in ZombieState zombie) =>
            zombie.TargetSurvivorId < 0 && (zombie.Mode == ZombieMode.Idle || zombie.Mode == ZombieMode.Wander);

        /// <summary>C05: how far a shot is heard, and from where on a bullet loses its force.</summary>
        internal static float ShotNoise(IMatchView view, int id, WeaponConfig weapon) =>
            Has(view, id, CardId.C05) ? Mathf.Min(weapon.noiseRadius, view.Config.Cards.muffledNoiseRadius) : weapon.noiseRadius;

        internal static float FalloffStart(IMatchView view, int id, WeaponConfig weapon) =>
            Has(view, id, CardId.C05) ? weapon.falloffStart * view.Config.Cards.muffledFalloffScale : weapon.falloffStart;

        /// <summary>How far zombies hear this survivor speak or whistle.</summary>
        public static float VoiceRadius(IMatchView view, int id, VoiceLoudness loudness)
        {
            float radius = VoiceScale.Radius(view.Config.Survivor, loudness);
            return Has(view, id, CardId.C02) ? radius * view.Config.Cards.beatVoiceScale : radius;
        }

        /// <summary>C02: a teammate has given the beat, so no shot of this survivor opens the spread.</summary>
        public static bool IsSteady(IMatchView view, int id) => view.Cards.Hand(id).SteadyLeft > SimTime.Epsilon;

        /// <summary>C06: a zombie that stands there neither sees nor follows this survivor.</summary>
        public static bool IsHiddenFrom(IMatchView view, int id, Vector3 from)
        {
            if (!view.Cards.Hand(id).Hidden) return false;
            float range = view.Config.Cards.hideRange;
            return (view.Survivor(id).Position - from).sqrMagnitude > range * range;
        }

        public static bool MayWhistle(IMatchView view, int id) => !Has(view, id, CardId.C06);

        /// <summary>C09: the nearest teammate on his feet, who loses only a part of every blow while this survivor stands beside him. -1 for nobody.</summary>
        public static int Shields(IMatchView view, int id)
        {
            ref readonly SurvivorState self = ref view.Survivor(id);
            // A bot that has not much left looks after itself.
            if (!Has(view, id, CardId.C09) || self.Life != LifeState.Healthy || !self.IsHuman && self.Health < view.Config.Bot.botShieldHealth) return -1;
            int nearest = -1;
            float best = view.Config.Cards.shieldRange * view.Config.Cards.shieldRange;
            for (int other = 0; other < view.SurvivorCount; other++)
            {
                if (other == id || view.Survivor(other).Life != LifeState.Healthy) continue;
                float distance = (view.Survivor(other).Position - self.Position).sqrMagnitude;
                if (distance > best || nearest >= 0 && distance >= best) continue;
                best = distance;
                nearest = other;
            }
            return nearest;
        }

        /// <summary>Who takes a part of what hits this survivor, the nearest of several. -1 for nobody.</summary>
        internal static int ShieldOf(IMatchView view, int id)
        {
            int nearest = -1;
            float best = float.MaxValue;
            for (int other = 0; other < view.SurvivorCount; other++)
            {
                // Whoever cannot be hurt would make the blow vanish.
                if (other == id || view.Survivor(other).InvulnerableLeft > SimTime.Epsilon || Shields(view, other) != id) continue;
                float distance = (view.Survivor(other).Position - view.Survivor(id).Position).sqrMagnitude;
                if (distance >= best) continue;
                best = distance;
                nearest = other;
            }
            return nearest;
        }

        /// <summary>C10: so far medkits, teammates and the safe room bring this survivor back.</summary>
        public static int MostHealth(IMatchView view, int id) => MostHealth(view.Config, Has(view, id, CardId.C10));

        internal static int MostHealth(MatchConfig config, bool hotBlood) =>
            hotBlood ? Mathf.Min(config.Survivor.maxHealth, config.Cards.hotBloodMostHealth) : config.Survivor.maxHealth;

        /// <summary>C10. As for C14, a gun that never runs out has nothing to gain.</summary>
        private static bool SavesRounds(IMatchView view, int id) =>
            view.Survivor(id).Health < view.Config.Cards.hotBloodHealth && view.Survivor(id).Active != WeaponSlot.Pistol && Has(view, id, CardId.C10) && !HoldsBlade(view, id);

        /// <summary>C10: whether the round of this shot stays in the magazine.</summary>
        /// <param name="heads">Pellets that have hit a head.</param>
        internal static bool KeepsRound(IMatchView view, int id, WeaponConfig weapon, int heads) =>
            heads >= Mathf.Min(weapon.pelletsPerShot, view.Config.Cards.hotBloodPellets) && SavesRounds(view, id);

        /// <summary>C11: whether this survivor may have that gun in his hands on the ground. The pistol always, a blade never.</summary>
        public static bool MayHoldDowned(IMatchView view, int id, WeaponSlot slot) =>
            slot == WeaponSlot.Pistol || Has(view, id, CardId.C11) && !view.Config.Weapons[(int)view.Survivor(id).Primary.Id].IsMelee;

        /// <summary>C16: the lamp burns while its owner aims, so it needs no key of its own.</summary>
        public static bool IsLampLit(IMatchView view, int id) =>
            view.Survivor(id).Aiming && view.Survivor(id).Life != LifeState.Dead && Has(view, id, CardId.C16);

        /// <summary>C16: not a mannequin that is still taken for a real one, or the lamp would tell them apart.</summary>
        internal static bool MayDazzle(in SpecialState special) =>
            special.Kind != SpecialKind.None && special.Kind != SpecialKind.Showman && special.Phase != SpecialPhase.Dormant;

        /// <summary>From how far a zombie can see this survivor.</summary>
        internal static float SeenFrom(IMatchView view, int id, float range) =>
            IsLampLit(view, id) ? Mathf.Max(range, view.Config.Cards.lampSeenRange) : range;

        public static float HoldSeconds(IMatchView view, int id, HoldAction action)
        {
            CardConfig cards = view.Config.Cards;
            switch (action)
            {
                case HoldAction.Revive: return ReviveSeconds(view, id, view.Survivor(id).ActionTargetId);
                case HoldAction.OpenGate: return Quick(view, id, view.Config.Rescue.gateHoldSeconds);
                case HoldAction.CallRescue: return Quick(view, id, view.Config.Rescue.radioHoldSeconds);
                case HoldAction.ThrowSwitch: return Quick(view, id, view.Config.Boss.switchHoldSeconds);
                case HoldAction.HoldBreaker: return Quick(view, id, view.Config.Run.breakerHoldSeconds);
                case HoldAction.CloseSafeDoor: return view.Config.Run.doorHoldSeconds;
                default: return view.Config.Survivor.medkitUseSeconds;
            }
        }

        /// <summary>D5 makes it quicker and the price of C11 longer, by the same share as without D5.</summary>
        public static float ReviveSeconds(IMatchView view, int id, int targetId)
        {
            CardConfig cards = view.Config.Cards;
            float plain = view.Config.Survivor.reviveSeconds, revive = Has(view, targetId, CardId.C11) ? Mathf.Max(plain, cards.notDoneReviveSeconds) : plain;
            return Has(view, id, CardId.D5) ? Mathf.Min(revive, Mathf.Max(cards.rescueReviveSeconds * revive / plain, cards.reviveFloorSeconds)) : revive;
        }

        private static float Quick(IMatchView view, int id, float seconds) =>
            Has(view, id, CardId.C13) ? Mathf.Min(seconds, view.Config.Cards.quickHoldSeconds) : seconds;

        public static float ShoveCooldown(IMatchView view, int id)
        {
            CardConfig cards = view.Config.Cards;
            return Has(view, id, CardId.C15) ? Mathf.Max(cards.dominoShoveCooldown, cards.shoveFloorCooldown) : view.Config.Survivor.shoveCooldown;
        }

        /// <summary>For the next one who goes down, before anything is taken off for going down again.</summary>
        public static float BleedoutSeconds(IMatchView view) => (view.Cards.Team.Owned & CardOffers.Bit(CardId.D5)) != 0u
            ? view.Config.Cards.rescueBleedoutSeconds
            : view.Config.Survivor.downedBleedOutSeconds;

        /// <summary>The teammate who covers this survivor's back, -1 for nobody. Whether the cover is ready is another question.</summary>
        public static int BlockerBehind(IMatchView view, int id)
        {
            if (!Has(view, id, CardId.C07)) return -1;
            CardConfig cards = view.Config.Cards;
            ref readonly SurvivorState self = ref view.Survivor(id);
            Vector3 back = SurvivorGeometry.Forward(self.Yaw + 180f, 0f);
            int nearest = -1;
            float best = cards.blockRange * cards.blockRange;
            for (int other = 0; other < view.SurvivorCount; other++)
            {
                if (other == id || view.Survivor(other).Life != LifeState.Healthy) continue;
                Vector3 offset = view.Survivor(other).Position - self.Position;
                float distance = offset.sqrMagnitude;
                offset.y = 0f;
                // Someone standing in the same spot has no side.
                if (distance > best || offset.sqrMagnitude > 1e-4f && Vector3.Angle(back, offset) > cards.blockMateAngle) continue;
                best = distance;
                nearest = other;
            }
            return nearest;
        }

        /// <summary>Whether a blow that travels in this direction reaches the back of the survivor.</summary>
        internal static bool ComesFromBehind(IMatchView view, int id, Vector3 direction)
        {
            direction.y = 0f;
            return direction.sqrMagnitude > 1e-6f &&
                   Vector3.Angle(SurvivorGeometry.Forward(view.Survivor(id).Yaw, 0f), direction) <= view.Config.Cards.blockHitAngle;
        }

        /// <summary>Health for the one who is treated, and for everybody else around the one who uses the medkit.</summary>
        internal static void HealAmounts(IMatchView view, int id, out int treated, out int others)
        {
            bool shared = Has(view, id, CardId.D1);
            treated = shared ? view.Config.Cards.shareHealUser : view.Config.Survivor.medkitHealAmount;
            others = shared ? view.Config.Cards.shareHealOthers : 0;
        }

        internal static bool SharesHeal(IMatchView view, int userId, int otherId) =>
            Has(view, userId, CardId.D1) && view.Survivor(otherId).Life == LifeState.Healthy &&
            Near(view, userId, otherId, view.Config.Cards.shareHealRange);

        /// <summary>Whether the card does something right now; the HUD marks it then.</summary>
        public static bool IsActiveNow(IMatchView view, int id, CardId card)
        {
            if (!Has(view, id, card)) return false;
            switch (card)
            {
                case CardId.C01: return view.Cards.Hand(id).LureLeft > 0f;
                case CardId.C02:
                    for (int other = 0; other < view.SurvivorCount; other++)
                        if (other != id && IsSteady(view, other) && Near(view, id, other, view.Config.Cards.beatRange)) return true;
                    return false;
                case CardId.C03: return view.Cards.Hand(id).LidCooldownLeft > view.Config.Cards.lidCooldown - view.Config.Cards.lidRingSeconds;
                case CardId.C06: return view.Cards.Hand(id).Hidden;
                case CardId.C07: return view.Cards.Hand(id).BlockCooldownLeft <= 0f && BlockerBehind(view, id) >= 0;
                case CardId.C08: return !HoldsBlade(view, id) && MagazineDonor(view, id) >= 0;
                case CardId.C09: return Shields(view, id) >= 0;
                case CardId.C10: return SavesRounds(view, id);
                case CardId.C11: return view.Survivor(id).Life == LifeState.Downed;
                case CardId.C16: return IsLampLit(view, id);
                case CardId.C14: return BodyCountsAsHead(view, id);
                case CardId.D1:
                    for (int other = 0; other < view.SurvivorCount; other++) if (other != id && SharesHeal(view, id, other)) return true;
                    return false;
                case CardId.D5: return AnyoneDowned(view);
                default: return TeamCardRules.IsActiveNow(view, card);
            }
        }

        /// <summary>The nearest teammate with rounds to hand over.</summary>
        private static int MagazineDonor(IMatchView view, int id)
        {
            int nearest = -1;
            float best = view.Config.Cards.swapRange * view.Config.Cards.swapRange;
            for (int other = 0; other < view.SurvivorCount; other++)
            {
                ref readonly SurvivorState mate = ref view.Survivor(other);
                if (other == id || mate.Life != LifeState.Healthy || mate.Primary.Reserve <= 0) continue;
                float distance = (mate.Position - view.Survivor(id).Position).sqrMagnitude;
                if (distance >= best) continue;
                best = distance;
                nearest = other;
            }
            return nearest;
        }

        private static bool AnyoneDowned(IMatchView view)
        {
            for (int id = 0; id < view.SurvivorCount; id++) if (view.Survivor(id).Life == LifeState.Downed) return true;
            return false;
        }

        internal static bool Near(IMatchView view, int a, int b, float range) =>
            (view.Survivor(a).Position - view.Survivor(b).Position).sqrMagnitude <= range * range;
    }
}
