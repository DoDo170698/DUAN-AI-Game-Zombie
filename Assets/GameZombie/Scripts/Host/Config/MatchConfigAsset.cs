using System;
using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Host
{
    /// <summary>References every simulation asset and assembles the plain <see cref="MatchConfig"/>.</summary>
    [CreateAssetMenu(menuName = "GameZombie/Config/Match", fileName = "CFG_Match")]
    public sealed class MatchConfigAsset : ScriptableObject
    {
        [SerializeField] private SurvivorConfigAsset _survivor;
        [SerializeField] private WeaponConfigAsset _pistol, _rifle, _shotgun, _smg, _machete, _carbine, _sniper, _lmg, _sawed, _launcher, _crossbow, _axe, _revolver;
        [SerializeField] private GearConfigAsset _gear;
        [SerializeField] private ZombieConfigAsset _zombie;
        [SerializeField] private DirectorConfigAsset _director;
        [SerializeField] private HoldoutConfigAsset _holdout;
        [SerializeField] private BotConfigAsset _bot;
        [SerializeField] private RescueConfigAsset _rescue;
        [SerializeField] private TechConfigAsset _tech;
        [SerializeField] private RogueliteConfigAsset _roguelite;
        [SerializeField] private CardConfigAsset _cards;
        [SerializeField] private SpecialConfigAsset _specials;
        [SerializeField] private BossConfigAsset _boss;
        [SerializeField] private RunConfigAsset _run;

        /// <summary>Assigned by the Editor config builder. The result shares data with the assets, so tuning in the Editor applies to a running match.</summary>
        public MatchConfig CreateMatchConfig() => new MatchConfig
        {
            Survivor = Require(_survivor, nameof(_survivor)).Values,
            Weapons = new[]
            {
                Require(_pistol, nameof(_pistol)).Values, Require(_rifle, nameof(_rifle)).Values,
                Require(_shotgun, nameof(_shotgun)).Values, Require(_smg, nameof(_smg)).Values, Require(_machete, nameof(_machete)).Values,
                Require(_carbine, nameof(_carbine)).Values, Require(_sniper, nameof(_sniper)).Values, Require(_lmg, nameof(_lmg)).Values,
                Require(_sawed, nameof(_sawed)).Values, Require(_launcher, nameof(_launcher)).Values, Require(_crossbow, nameof(_crossbow)).Values,
                Require(_axe, nameof(_axe)).Values, Require(_revolver, nameof(_revolver)).Values
            },
            Gear = Require(_gear, nameof(_gear)).Values,
            Zombie = Require(_zombie, nameof(_zombie)).Values,
            Director = Require(_director, nameof(_director)).Values,
            Holdout = Require(_holdout, nameof(_holdout)).Values,
            Bot = Require(_bot, nameof(_bot)).Values,
            Rescue = Require(_rescue, nameof(_rescue)).Values,
            Tech = Require(_tech, nameof(_tech)).Values,
            Roguelite = Require(_roguelite, nameof(_roguelite)).Values,
            Cards = Require(_cards, nameof(_cards)).Values,
            Specials = Require(_specials, nameof(_specials)).Values,
            Boss = Require(_boss, nameof(_boss)).Values,
            Run = Require(_run, nameof(_run)).Values
        };

        private T Require<T>(T asset, string field) where T : ScriptableObject
        {
            if (asset == null) throw new InvalidOperationException(name + " has no asset assigned to " + field + ".");
            return asset;
        }
    }
}
