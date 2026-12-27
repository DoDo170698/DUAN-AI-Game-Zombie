using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>All simulation values of a match. The simulation only reads it.</summary>
    [Serializable]
    public sealed class MatchConfig
    {
        [field: SerializeField] public SurvivorConfig Survivor { get; internal set; } = new SurvivorConfig();
        /// <summary>Indexed by <see cref="WeaponId"/>.</summary>
        public IReadOnlyList<WeaponConfig> Weapons { get => _weapons; internal set => _weapons = value?.ToArray(); }
        [SerializeField] private WeaponConfig[] _weapons =
        {
            WeaponConfig.CreateDefault(WeaponId.Pistol),
            WeaponConfig.CreateDefault(WeaponId.Rifle),
            WeaponConfig.CreateDefault(WeaponId.Shotgun),
            WeaponConfig.CreateDefault(WeaponId.Smg),
            WeaponConfig.CreateDefault(WeaponId.Machete)
        };
        [field: SerializeField] public ZombieConfig Zombie { get; internal set; } = new ZombieConfig();
        [field: SerializeField] public DirectorConfig Director { get; internal set; } = new DirectorConfig();
        [field: SerializeField] public HoldoutConfig Holdout { get; internal set; } = new HoldoutConfig();
        [field: SerializeField] public BotConfig Bot { get; internal set; } = new BotConfig();
        [field: SerializeField] public RescueConfig Rescue { get; internal set; } = new RescueConfig();
        [field: SerializeField] public TechConfig Tech { get; internal set; } = new TechConfig();
        [field: SerializeField] public RogueliteConfig Roguelite { get; internal set; } = new RogueliteConfig();
        [field: SerializeField] public CardConfig Cards { get; internal set; } = new CardConfig();
        [field: SerializeField] public SpecialConfig Specials { get; internal set; } = new SpecialConfig();
        [field: SerializeField] public BossConfig Boss { get; internal set; } = new BossConfig();
        [field: SerializeField] public RunConfig Run { get; internal set; } = new RunConfig();

        /// <summary>Its groups are still the ones of the original.</summary>
        internal MatchConfig Copy() => (MatchConfig)MemberwiseClone();
    }
}
