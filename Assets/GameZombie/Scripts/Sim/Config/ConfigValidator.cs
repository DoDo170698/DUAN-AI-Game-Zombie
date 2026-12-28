using System;
using System.Collections.Generic;
using System.Reflection;

namespace GameZombie.Sim
{
    /// <summary>Zero is a valid setting. Without this every number of a config must be above zero.</summary>
    [AttributeUsage(AttributeTargets.Property)] internal sealed class MayBeZeroAttribute : Attribute { }
    /// <summary>Any finite number is a valid setting.</summary>
    [AttributeUsage(AttributeTargets.Property)] internal sealed class MayBeNegativeAttribute : Attribute { }

    /// <summary>A group that knows how its own values must fit together. Asked only when each of them is fine by itself.</summary>
    internal interface ICheckedConfig { void Check(string path, List<string> errors); }

    /// <summary>Checks tuning values once, before a match starts. Uses reflection, so never call it per tick.</summary>
    public static class ConfigValidator
    {
        public const int WeaponCount = WeaponIds.Count;
        private const int MaxZombies = 150;
        private const float MaxWarpSeconds = 15f;

        // Fields where a negative number is meaningful.
        private static readonly HashSet<string> SignedFields = new HashSet<string>
            { "botSlotAngles", "reserveStart", "reserveMax" };

        // Fields where zero is a valid setting. Everything else must be above zero. New groups carry the attributes above instead.
        private static readonly HashSet<string> ZeroAllowed = new HashSet<string>
        {
            "footstepNoiseRadius", "sprintNoiseRadius", "voiceWhisperRadius", "voiceTalkRadius", "voiceShoutRadius",
            "stepOffset", "airControlMultiplier", "fireInputBufferSeconds",
            "downedRepeatPenaltySeconds", "downedHitTimePenalty", "reviveInvulnerableSeconds",
            "shoveKnockback", "shoveStunSeconds", "shoveCooldown",
            "startMedkits", "medkitCarryMax", "medkitMoveMultiplier", "medkitMinMissingHealth",
            "reloadSeconds", "reloadStartSeconds", "reloadPerShellSeconds", "equipSeconds", "adsSeconds",
            "spreadStand", "spreadMove", "spreadAds", "spreadAir", "spreadCrouchMultiplier",
            "spreadBloomPerShot", "spreadBloomMax", "spreadBloomRecovery",
            "recoilPitch", "recoilYawRange", "recoilRecoverySpeed", "recoilMaxPitch", "recoilAdsMultiplier",
            "falloffStart", "falloffMinMultiplier", "penetrationCount", "penetrationDamageMultiplier", "noiseRadius",
            "wanderSpeed", "variantWeights", "hearingMultiplier", "visionConfirmSeconds",
            "retargetHysteresis", "downedTargetDistancePenalty", "hitSlowMultiplier", "hitSlowSeconds",
            "staggerSeconds", "staggerCooldown", "shotgunKnockback", "corpseSeconds", "corpseFadeSeconds", "corpseMax",
            "minute", "buildUpRate", "openingGraceSeconds", "peakExitHoldSeconds", "peakTrickleMultiplier",
            "intensityPerDamage", "intensityPerNearZombie", "intensityNearCap", "intensityDecayDelay",
            "intensityHumanWeight", "intensityBotWeight", "teamAverageShare", "teamMaxShare",
            "initialWanderers", "spawnViewMarginDegrees", "hordeWarningSeconds", "spawnBudgetCap",
            "spawnWeightAhead", "spawnWeightSide", "spawnWeightBehind", "humanCountSpawnMultiplier",
            "firstWaveDelay", "waveSizeStep", "waveSkipRemaining", "finalWaveWarningSeconds",
            "holdoutTrickleRate", "boardingTrickleRate", "rescueNoiseRadius", "gateNoiseRadius",
            "rescueEarliestArrival", "boardingEarlyCloseSeconds", "mapMedkits", "mapAmmoBoxes",
            "botRifleCount", "botShotgunCount", "botReactionMin", "botAimSigma", "botAimSettleSeconds",
            "attackingMeBonus", "attackingHumanBonus", "attackingDownedBonus", "crowdPenalty", "botTargetSwitchMargin",
            "botHeadAimChance", "botBurstPauseMin", "botLineOfFireGrace", "botPickupDelay",
            "botTacticalReloadPercent", "botSaveAmmoPercent", "botSeekAmmoPercent", "humanNeedsAmmoPercent",
            "botReviveGuards", "botReviveAbortHealth", "botSaveAmmoMaxZombies", "botLeaderMaxWaitSeconds",
            "zombieSeparationRadius", "loseSightSeconds"
        };

        public static void Validate(MatchConfig config, List<string> errors)
        {
            if (config == null)
            {
                errors.Add("MatchConfig is missing.");
                return;
            }

            bool complete = CheckGroup("Survivor", config.Survivor, errors);
            complete &= CheckGroup("Gear", config.Gear, errors);
            complete &= CheckGroup("Zombie", config.Zombie, errors);
            complete &= CheckGroup("Director", config.Director, errors);
            complete &= CheckGroup("Holdout", config.Holdout, errors);
            complete &= CheckGroup("Bot", config.Bot, errors);
            complete &= CheckGroup("Rescue", config.Rescue, errors);
            complete &= CheckGroup("Tech", config.Tech, errors);
            complete &= CheckGroup("Roguelite", config.Roguelite, errors);
            complete &= CheckGroup("Cards", config.Cards, errors);
            complete &= CheckGroup("Specials", config.Specials, errors);
            complete &= CheckGroup("Boss", config.Boss, errors);
            complete &= CheckGroup("Run", config.Run, errors);
            CheckWeapons(config.Weapons, errors);
            if (complete) CheckRelations(config, errors);
        }

        private static bool CheckGroup(string name, object group, List<string> errors)
        {
            if (group == null)
            {
                errors.Add(name + " config is missing.");
                return false;
            }
            bool complete = true;
            int before = errors.Count;
            foreach (PropertyInfo property in group.GetType().GetProperties(BindingFlags.Instance | BindingFlags.Public))
                complete &= CheckValue(name + "." + property.Name, LowestOf(property), property.GetValue(group), errors);
            if (complete && errors.Count == before && group is ICheckedConfig checkedGroup) checkedGroup.Check(name, errors);
            return complete;
        }

        private enum Lowest { AboveZero, Zero, Any }

        private static Lowest LowestOf(MemberInfo member)
        {
            if (SignedFields.Contains(member.Name) || member.IsDefined(typeof(MayBeNegativeAttribute))) return Lowest.Any;
            return ZeroAllowed.Contains(member.Name) || member.IsDefined(typeof(MayBeZeroAttribute)) ? Lowest.Zero : Lowest.AboveZero;
        }

        private static bool CheckValue(string path, Lowest lowest, object value, List<string> errors)
        {
            switch (value)
            {
                case int number:
                    CheckNumber(path, lowest, number, errors);
                    return true;
                case float number:
                    CheckNumber(path, lowest, number, errors);
                    return true;
                case float[] numbers when numbers.Length > 0:
                    for (int i = 0; i < numbers.Length; i++) CheckNumber(path + "[" + i + "]", lowest, numbers[i], errors);
                    return true;
                case int[] numbers when numbers.Length > 0:
                    for (int i = 0; i < numbers.Length; i++) CheckNumber(path + "[" + i + "]", lowest, numbers[i], errors);
                    return true;
                case DifficultyPoint[] points when points.Length > 0:
                    for (int i = 0; i < points.Length; i++) CheckPoint(path + "[" + i + "]", points[i], errors);
                    return true;
                case Array entries when entries.Length > 0 && IsGroup(entries.GetType().GetElementType()):
                {
                    bool complete = true;
                    for (int i = 0; i < entries.Length; i++) complete &= CheckGroup(path + "[" + i + "]", entries.GetValue(i), errors);
                    return complete;
                }
                case Array names when names.Length > 0 && names.GetType().GetElementType().IsEnum:
                    for (int i = 0; i < names.Length; i++)
                        if (!Enum.IsDefined(names.GetType().GetElementType(), names.GetValue(i)) || names.GetValue(i) is GearKind.None) errors.Add(path + "[" + i + "] names nothing.");
                    return true;
                case null:
                case Array _:
                    errors.Add(path + " is empty.");
                    return false;
                default:
                    return !IsGroup(value.GetType()) || CheckGroup(path, value, errors);
            }
        }

        private static bool IsGroup(Type type) => type.IsClass && type.Namespace == typeof(MatchConfig).Namespace;

        private static void CheckPoint(string path, DifficultyPoint point, List<string> errors)
        {
            foreach (FieldInfo field in typeof(DifficultyPoint).GetFields(BindingFlags.Instance | BindingFlags.Public))
                CheckNumber(path + "." + field.Name, LowestOf(field), (float)field.GetValue(point), errors);
        }

        private static void CheckNumber(string path, Lowest lowest, float value, List<string> errors)
        {
            if (float.IsNaN(value) || float.IsInfinity(value)) errors.Add(path + " is not a finite number.");
            else if (lowest == Lowest.Any) return;
            else if (value < 0f) errors.Add(path + " must not be negative.");
            else if (value == 0f && lowest == Lowest.AboveZero) errors.Add(path + " must be above zero.");
        }

        private static void CheckWeapons(IReadOnlyList<WeaponConfig> weapons, List<string> errors)
        {
            if (weapons == null || weapons.Count != WeaponCount)
            {
                errors.Add("Weapons must hold exactly " + WeaponCount + " entries.");
                return;
            }
            for (int i = 0; i < weapons.Count; i++)
            {
                string name = "Weapons[" + (WeaponId)i + "]";
                WeaponConfig weapon = weapons[i];
                if (!CheckGroup(name, weapon, errors)) continue;
                if ((int)weapon.id != i) errors.Add(name + ".id does not match its position.");
                if (weapon.reserveStart < -1 || weapon.reserveMax < -1) errors.Add(name + " reserve must be -1 or more.");
                if ((weapon.reserveStart < 0) != (weapon.reserveMax < 0)) errors.Add(name + " reserve must be unlimited in both fields or neither.");
                if (weapon.reloadSeconds <= 0f && weapon.reloadPerShellSeconds <= 0f) errors.Add(name + " needs a reload time.");
                if (weapon.IsMelee)
                {
                    if (weapon.meleeRange <= 0f || weapon.meleeArc <= 0f) errors.Add(name + " needs a meleeRange and a meleeArc.");
                    if (weapon.magazineSize != 1 || weapon.reserveMax >= 0) errors.Add(name + " is a blade: magazineSize must be 1 and the reserve -1.");
                    continue;
                }
                CheckBuildUp(name + ".recoilPitch", weapon.recoilPitch, weapon.recoilRecoverySpeed, weapon, errors);
                CheckBuildUp(name + ".spreadBloom", weapon.spreadBloomPerShot, weapon.spreadBloomRecovery, weapon, errors);
                Ordered(name + ".reserve", weapon.reserveStart, weapon.reserveMax, errors);
                Ordered(name + ".falloff", weapon.falloffStart, weapon.falloffEnd, errors);
                Ordered(name + ".range", weapon.falloffEnd, weapon.maxRange, errors);
                if ((weapon.blastRadius > 0f) != (weapon.blastDamage > 0)) errors.Add(name + " needs both a blastRadius and a blastDamage, or neither.");
                if (weapon.reserveMax > 0 && weapon.boxRounds <= 0) errors.Add(name + " needs boxRounds.");
            }
        }

        // 04-game-design.md section 3: sustained fire must build up, otherwise the maximum is never reached.
        private static void CheckBuildUp(string name, float perShot, float recovery, WeaponConfig weapon, List<string> errors)
        {
            if (perShot > 0f && perShot <= recovery * 60f / weapon.roundsPerMinute)
                errors.Add(name + " recovers completely between shots.");
        }

        private static void CheckRelations(MatchConfig config, List<string> errors)
        {
            SurvivorConfig survivor = config.Survivor;
            ZombieConfig zombie = config.Zombie;
            DirectorConfig director = config.Director;
            BotConfig bot = config.Bot;
            RescueConfig rescue = config.Rescue;

            Ordered("interactRange", survivor.interactRange, survivor.interactCancelRange, errors);
            Ordered("downedBleedOut", survivor.downedMinBleedOutSeconds, survivor.downedBleedOutSeconds, errors);
            Ordered("medkits", survivor.startMedkits, survivor.medkitCarryMax, errors);
            Ordered("revivedHealth", survivor.revivedHealth, survivor.maxHealth, errors);
            Ordered("crouchCapsuleHeight", survivor.crouchCapsuleHeight, survivor.capsuleHeight, errors);
            Ordered("voiceWhisperLevel", survivor.voiceWhisperLevel, survivor.voiceTalkLevel, errors);
            Ordered("voiceTalkLevel", survivor.voiceTalkLevel, survivor.voiceShoutLevel, errors);
            Ordered("voiceShoutLevel", survivor.voiceShoutLevel, byte.MaxValue, errors);
            Ordered("voiceWhisperRadius", survivor.voiceWhisperRadius, survivor.voiceTalkRadius, errors);
            Ordered("voiceTalkRadius", survivor.voiceTalkRadius, survivor.voiceShoutRadius, errors);

            Ordered("attackRange", zombie.attackStartRange, zombie.attackHitRange, errors);
            Ordered("attackTiming", zombie.attackWindupSeconds, zombie.attackIntervalSeconds, errors);
            Ordered("stuckSeconds", zombie.stuckRepathSeconds, zombie.stuckRemoveSeconds, errors);
            if (zombie.chaseSpeedCap >= survivor.sprintSpeed) errors.Add("chaseSpeedCap must be below sprintSpeed.");
            if (zombie.variantSpeedMultipliers.Count != 3 || zombie.variantWeights.Count != 3)
                errors.Add("Zombie variant arrays must hold 3 entries.");

            Ordered("buildUpSeconds", director.buildUpMinSeconds, director.buildUpMaxSeconds, errors);
            Ordered("peakSeconds", director.peakMinSeconds, director.peakMaxSeconds, errors);
            Ordered("restSeconds", director.restMinSeconds, director.restMaxSeconds, errors);
            Ordered("spawnDistance", director.spawnMinDistance, director.spawnMaxDistance, errors);
            Ordered("spawnGroup", director.spawnGroupMin, director.spawnGroupMax, errors);
            Ordered("hordeDirections", director.hordeDirectionsMin, director.hordeDirectionsMax, errors);
            Ordered("hordeWarningSeconds + hordeReleaseSeconds", director.hordeWarningSeconds + director.hordeReleaseSeconds,
                director.peakMinSeconds, errors);
            if (director.hardMaxAlive > MaxZombies) errors.Add("hardMaxAlive must be at most " + MaxZombies + ".");
            if (director.humanCountSpawnMultiplier.Count != 6) errors.Add("humanCountSpawnMultiplier must hold 6 entries.");
            for (int i = 1; i < director.difficultyCurve.Count; i++)
                if (director.difficultyCurve[i].minute <= director.difficultyCurve[i - 1].minute)
                    errors.Add("difficultyCurve minutes must increase.");

            Ordered("waveSize", config.Holdout.waveBaseSize, config.Holdout.waveSizeMax, errors);

            Ordered("botFollow", bot.botFollowMin, bot.botFollowMax, errors);
            Ordered("botWarpDistance", bot.botWarpMinDistance, bot.botWarpMaxDistance, errors);
            Ordered("botReaction", bot.botReactionMin, bot.botReactionMax, errors);
            Ordered("botBurst", bot.botBurstMin, bot.botBurstMax, errors);
            Ordered("botBurstPause", bot.botBurstPauseMin, bot.botBurstPauseMax, errors);
            if (bot.botWarpAfterSeconds >= MaxWarpSeconds) errors.Add("botWarpAfterSeconds must be below " + MaxWarpSeconds + ".");

            Ordered("holdout", rescue.holdoutMin, rescue.holdoutMax, errors);
            Ordered("boarding", rescue.boardingEarlyCloseSeconds, rescue.boardingSeconds, errors);
            Ordered("tin", config.Gear.tinLeast, config.Gear.tinMost, errors);
            Ordered("aloneVote", config.Roguelite.aloneVoteWarnSeconds, config.Roguelite.aloneVoteSeconds, errors);
        }

        internal static void Ordered(string name, float min, float max, List<string> errors)
        {
            if (min > max) errors.Add(name + ": " + min + " must not exceed " + max + ".");
        }
    }
}
