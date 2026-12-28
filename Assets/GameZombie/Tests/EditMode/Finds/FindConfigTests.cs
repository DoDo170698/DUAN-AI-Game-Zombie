using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using GameZombie.Sim;
using NUnit.Framework;

namespace GameZombie.Tests
{
    /// <summary>The numbers of guns that are found and of gear are checked before a match starts, like all the others.</summary>
    public class FindConfigTests
    {
        private static List<string> Errors(Action<MatchConfig> change)
        {
            var config = new MatchConfig();
            change(config);
            var errors = new List<string>();
            ConfigValidator.Validate(config, errors);
            return errors;
        }

        [Test]
        public void TheNumbersOfTheGameAreFineWithAndWithoutFinds([Values(false, true)] bool finds) =>
            CollectionAssert.IsEmpty(Errors(c => c.Roguelite.finds = finds));

        [Test]
        public void ABelowZeroNumberOfTheGearIsNamedWhicheverItIs()
        {
            PropertyInfo[] all = typeof(GearConfig).GetProperties(BindingFlags.Instance | BindingFlags.Public);
            Assert.GreaterOrEqual(all.Length, 30);
            foreach (PropertyInfo property in all)
            {
                List<string> errors = Errors(c => property.SetValue(c.Gear, Convert.ChangeType(-1, property.PropertyType)));
                Assert.IsTrue(errors.Contains("Gear." + property.Name + " must not be negative."), property.Name + ": " + string.Join(", ", errors));
            }
        }

        private static readonly Dictionary<string, Action<MatchConfig>> Wrong = new Dictionary<string, Action<MatchConfig>>
        {
            ["Gear config is missing."] = c => c.Gear = null,
            ["Gear.throwSpeed must be above zero."] = c => c.Gear.throwSpeed = 0f,
            ["Gear.grenadeRadius is not a finite number."] = c => c.Gear.grenadeRadius = float.NaN,
            ["tin: 70 must not exceed 60."] = c => c.Gear.tinLeast = 70,
            ["Roguelite.matGuns is empty."] = c => c.Roguelite.matGuns = new WeaponId[0],
            ["Roguelite.matGuns[1] names nothing."] = c => c.Roguelite.matGuns = new[] { WeaponId.Smg, (WeaponId)WeaponIds.Count },
            ["Roguelite.wayGuns[0] names nothing."] = c => c.Roguelite.wayGuns = new[] { (WeaponId)200 },
            ["Roguelite.wayGear is empty."] = c => c.Roguelite.wayGear = null,
            ["Roguelite.wayGear[2] names nothing."] = c => c.Roguelite.wayGear = new[] { GearKind.Vest, GearKind.Drink, GearKind.None },
            ["Roguelite.wayGear[0] names nothing."] = c => c.Roguelite.wayGear = new[] { GearKind.Silencer + 1 },
            ["Roguelite.areaGuns must not be negative."] = c => c.Roguelite.areaGuns = -1,
            ["Weapons must hold exactly 13 entries."] = c => c.Weapons = c.Weapons.Take(5).ToArray(),
            ["Weapons[Sniper].id does not match its position."] = c => c.Weapons[(int)WeaponId.Sniper].id = WeaponId.Lmg,
            ["Weapons[Launcher] needs both a blastRadius and a blastDamage, or neither."] = c => c.Weapons[(int)WeaponId.Launcher].blastDamage = 0,
            ["Weapons[Rifle] needs both a blastRadius and a blastDamage, or neither."] = c => c.Weapons[(int)WeaponId.Rifle].blastRadius = 2f,
            ["Weapons[Crossbow] needs boxRounds."] = c => c.Weapons[(int)WeaponId.Crossbow].boxRounds = 0,
            ["Weapons[Lmg].moveScale must be above zero."] = c => c.Weapons[(int)WeaponId.Lmg].moveScale = 0f,
            ["Weapons[Axe] needs a meleeRange and a meleeArc."] = c => c.Weapons[(int)WeaponId.Axe].meleeArc = 0f,
            ["Bot.botTossZombies must be above zero."] = c => c.Bot.botTossZombies = 0
        };

        private static IEnumerable<string> WrongOnes => Wrong.Keys;

        [Test]
        public void AWrongNumberIsToldByItsName([ValueSource(nameof(WrongOnes))] string message) =>
            CollectionAssert.AreEqual(new[] { message }, Errors(Wrong[message]));

        [Test]
        public void APistolAndABladeNeedNoBox()
        {
            foreach (WeaponConfig gun in new MatchConfig().Weapons)
                Assert.AreEqual(gun.reserveMax > 0, gun.boxRounds > 0, gun.id.ToString());
        }
    }
}
