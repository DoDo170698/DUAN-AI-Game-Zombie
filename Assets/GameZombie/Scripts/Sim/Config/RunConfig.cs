using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>How hard one stage is. The minutes are places on the difficulty curve of the director.</summary>
    [Serializable]
    public sealed class StageNumbers
    {
        [field: SerializeField] [MayBeZero] public float startMinute { get; internal set; }
        [field: SerializeField] [MayBeZero] public float minuteRate { get; internal set; } = 0.8f;
        [field: SerializeField] public int maxAlive { get; internal set; } = 80;
        /// <summary>What there is to fight on the way. Whatever of it still lives when the stand begins comes to it, see <see cref="LeftBehind"/>.</summary>
        [field: SerializeField] [MayBeZero] public int wayZombies { get; internal set; }
        [field: SerializeField] [MayBeZero] public int ammoBoxes { get; internal set; } = 5;
        [field: SerializeField] [MayBeZero] public int medkits { get; internal set; } = 2;
        /// <summary>Points for special zombies, and how many of them can be about at once, helmets not counted.</summary>
        [field: SerializeField] [MayBeZero] public int specialBudget { get; internal set; } = 6;
        [field: SerializeField] [MayBeZero] public int specialsAlive { get; internal set; } = 1;

        internal StageNumbers Copy() => (StageNumbers)MemberwiseClone();
    }

    /// <summary>What a difficulty makes of the other numbers. <see cref="RunVariant"/> says of which.</summary>
    [Serializable]
    public sealed class DifficultyNumbers
    {
        /// <summary>For everything that comes in numbers on the way: groups, hordes and waves.</summary>
        [field: SerializeField] public float hordeScale { get; internal set; } = 1f;
        /// <summary>For the chorus of the boss. It decides most runs, so it has a number of its own.</summary>
        [field: SerializeField] public float chorusScale { get; internal set; } = 1f;
        [field: SerializeField] public float specialScale { get; internal set; } = 1f;
        /// <summary>For the most that are alive at once. Without it that limit swallows what hordeScale adds.</summary>
        [field: SerializeField] public float aliveScale { get; internal set; } = 1f;
        /// <summary>For the time in which a big blow shows itself before it comes.</summary>
        [field: SerializeField] public float warningScale { get; internal set; } = 1f;
        /// <summary>Takes the place of safeAmmoShare. Zero leaves that one.</summary>
        [field: SerializeField] [MayBeZero] public float safeAmmoShare { get; internal set; }

        internal DifficultyNumbers WithWarnings(float scale)
        {
            var numbers = (DifficultyNumbers)MemberwiseClone();
            numbers.warningScale *= scale;
            return numbers;
        }

        internal bool ChangesNothing => hordeScale == 1f && chorusScale == 1f && specialScale == 1f && aliveScale == 1f && warningScale == 1f && safeAmmoShare == 0f;
    }

    [Serializable]
    public sealed class HoldWave
    {
        /// <summary>Seconds since the breaker was thrown.</summary>
        [field: SerializeField] [MayBeZero] public float at { get; internal set; }
        [field: SerializeField] public int size { get; internal set; } = 1;
    }

    /// <summary>The stand in front of a safe room, until its door is open.</summary>
    [Serializable]
    public sealed class StageHold
    {
        [field: SerializeField] public float seconds { get; internal set; } = 60f;
        /// <summary>Zombies per second between the waves.</summary>
        [field: SerializeField] [MayBeZero] public float trickleRate { get; internal set; } = 0.5f;
        public IReadOnlyList<HoldWave> waves { get => _waves; internal set => _waves = value?.ToArray(); }
        [SerializeField] private HoldWave[] _waves = { new HoldWave { at = 5f, size = 14 } };
    }

    /// <summary>04-game-design.md of the roguelite run, sections 1, 2.3 and 8.1.</summary>
    [Serializable]
    public sealed class RunConfig : ICheckedConfig
    {
        /// <summary>The choices of a run are one byte, one bit each.</summary>
        internal const int MostStages = 8;

        /// <summary>Off goes straight into a single match.</summary>
        [field: SerializeField] public bool enabled { get; internal set; }

        /// <summary>The last one is the boss and has no safe room.</summary>
        public IReadOnlyList<StageNumbers> stages { get => _stages; internal set => _stages = value?.ToArray(); }
        [SerializeField] private StageNumbers[] _stages =
        {
            new StageNumbers { startMinute = 4f, minuteRate = 0.8f, maxAlive = 100, ammoBoxes = 5, medkits = 2, specialBudget = 6, specialsAlive = 1, wayZombies = 220 },
            new StageNumbers { startMinute = 2f, minuteRate = 0.8f, maxAlive = 110, ammoBoxes = 5, medkits = 3, specialBudget = 12, specialsAlive = 2, wayZombies = 200 },
            new StageNumbers { startMinute = 3f, minuteRate = 0.9f, maxAlive = 120, ammoBoxes = 6, medkits = 3, specialBudget = 18, specialsAlive = 3, wayZombies = 210 },
            new StageNumbers { startMinute = 5f, minuteRate = 0.8f, maxAlive = 90, ammoBoxes = 4, medkits = 2, specialBudget = 6, specialsAlive = 2, wayZombies = 70 }
        };
        /// <summary>One for every stage but the last.</summary>
        public IReadOnlyList<StageHold> holds { get => _holds; internal set => _holds = value?.ToArray(); }
        [SerializeField] private StageHold[] _holds =
        {
            new StageHold { seconds = 60f, trickleRate = 0.4f, waves = Waves((5f, 18), (35f, 34)) },
            new StageHold { seconds = 75f, trickleRate = 0.5f, waves = Waves((5f, 20), (50f, 36)) },
            new StageHold { seconds = 90f, trickleRate = 0.5f, waves = Waves((5f, 22), (35f, 28), (65f, 42)) }
        };
        [field: SerializeField] public float breakerHoldSeconds { get; internal set; } = 2f;
        [field: SerializeField] public float doorHoldSeconds { get; internal set; } = 2f;

        // Safe room
        /// <summary>With two or more players; one alone may take as long as he likes. The bell rings at the second number.</summary>
        [field: SerializeField] public float safeRoomMaxSeconds { get; internal set; } = 90f;
        [field: SerializeField] [MayBeZero] public float safeRoomBellSeconds { get; internal set; } = 15f;
        /// <summary>Whoever has less gets this much.</summary>
        [field: SerializeField] public int safeHealth { get; internal set; } = 60;
        [field: SerializeField] [MayBeZero] public int safeMedkits { get; internal set; } = 1;
        /// <summary>Share of the most ammunition somebody can carry.</summary>
        [field: SerializeField] [MayBeZero] public float safeAmmoShare { get; internal set; } = 0.85f;
        [field: SerializeField] public int returnHealth { get; internal set; } = 50;
        [field: SerializeField] [MayBeZero] public float returnAmmoShare { get; internal set; } = 0.5f;

        // Roads
        [field: SerializeField] public float routeVoteSeconds { get; internal set; } = 20f;
        [field: SerializeField] [MayBeZero] public int familiarAmmoBoxes { get; internal set; } = 1;
        [field: SerializeField] public float crowdedHordeScale { get; internal set; } = 1.15f;
        /// <summary>The reward: this many more changes of cards for everybody.</summary>
        [field: SerializeField] [MayBeZero] public int crowdedRerolls { get; internal set; } = 1;
        [field: SerializeField] public float quietHordeScale { get; internal set; } = 0.65f;
        [field: SerializeField] public float quietNoiseScale { get; internal set; } = 1.3f;
        [field: SerializeField] [MayBeZero] public int quietGuards { get; internal set; } = 2;
        [field: SerializeField] [MayBeZero] public int quietMedkits { get; internal set; } = 2;
        /// <summary>So many of the usual number of zombies come while the team is in a piece that is a house: nobody can step back there.</summary>
        [field: SerializeField] public float houseCrowdScale { get; internal set; } = 0.8f;

        /// <summary>Easy, usual and hard. The usual one is the game as all other numbers say, so it changes none of them.</summary>
        /// <summary>For whoever has asked for more time, on top of what the difficulty gives.</summary>
        [field: SerializeField] public float longWarningScale { get; internal set; } = 1.5f;
        public IReadOnlyList<DifficultyNumbers> difficulties { get => _difficulties; internal set => _difficulties = value?.ToArray(); }
        [SerializeField] private DifficultyNumbers[] _difficulties =
        {
            new DifficultyNumbers { hordeScale = 0.8f, chorusScale = 0.98f, specialScale = 0.6f, warningScale = 1.3f, safeAmmoShare = 1f },
            new DifficultyNumbers(),
            new DifficultyNumbers { hordeScale = 1.1f, chorusScale = 1.2f, specialScale = 1.4f, aliveScale = 1.15f, safeAmmoShare = 0.5f }
        };

        /// <summary>How often one of the two roads into the second and third stage is a rainy one. Zero: it never rains.</summary>
        [field: SerializeField] [MayBeZero] public float rainChance { get; internal set; } = 0.5f;
        /// <summary>
        /// How often one of the two roads into the second and third stage is jammed with vehicles, never the rainy one. Zero: never.
        /// </summary>
        [field: SerializeField] [MayBeZero] public float jamChance { get; internal set; } = 0.35f;
        /// <summary>In the boxes and on the beds of what stands there. A level has two places for them.</summary>
        [field: SerializeField] [MayBeZero] public int jamAmmoBoxes { get; internal set; } = 2;
        /// <summary>
        /// How often the power is out on one of the two roads into the second and third stage, whenever one of them can go dark: it
        /// needs a scene of its own and has neither rain nor a jam. That is about every second time. Zero: never.
        /// </summary>
        [field: SerializeField] [MayBeZero] public float darkChance { get; internal set; } = 0.8f;
        /// <summary>One bit for every pair of <see cref="RunBlackout.Pairs"/> whose dark scene is in the game. The build sets it.</summary>
        [field: SerializeField] [MayBeZero] public int darkPairs { get; internal set; }
        /// <summary>How far a zombie sees there, in place of <see cref="ZombieConfig.visionRange"/>.</summary>
        [field: SerializeField] public float darkVisionRange { get; internal set; } = 15f;
        /// <summary>
        /// Whether the stages come from the whole list of <see cref="RunPairs"/>. Without it every run goes where it went before
        /// there was one: the same first and second stage, and one fork.
        /// </summary>
        [field: SerializeField] public bool morePairs { get; internal set; } = true;
        /// <summary>How far every noise carries in the rain, and how close a bot has to be to hear a zombie.</summary>
        [field: SerializeField] public float rainNoiseScale { get; internal set; } = 0.6f;
        /// <summary>Until it rains as hard as it can, for eyes and ears only.</summary>
        [field: SerializeField] public float rainFadeSeconds { get; internal set; } = 6f;

        /// <summary>How long a dead player watches before he may take over a bot.</summary>
        [field: SerializeField] [MayBeZero] public float takeBodySeconds { get; internal set; } = 15f;

        internal RunConfig Copy() => (RunConfig)MemberwiseClone();

        private static HoldWave[] Waves(params (float at, int size)[] waves) =>
            waves.Select(w => new HoldWave { at = w.at, size = w.size }).ToArray();

        void ICheckedConfig.Check(string path, List<string> errors)
        {
            if (stages.Count < 2 || stages.Count > MostStages) errors.Add(path + ".stages must hold 2 to " + MostStages + " entries.");
            if (holds.Count != stages.Count - 1) errors.Add(path + ".holds must hold one entry for every stage but the last.");
            for (int i = 0; i < holds.Count; i++)
            {
                string name = path + ".holds[" + i + "]";
                for (int w = 0; w < holds[i].waves.Count; w++)
                    ConfigValidator.Ordered(name + ".waves[" + w + "]", holds[i].waves[w].at, w + 1 < holds[i].waves.Count ? holds[i].waves[w + 1].at : holds[i].seconds, errors);
            }
            ConfigValidator.Ordered(path + ".safeRoomBellSeconds", safeRoomBellSeconds, safeRoomMaxSeconds, errors);
            ConfigValidator.Ordered(path + ".safeAmmoShare", safeAmmoShare, 1f, errors);
            ConfigValidator.Ordered(path + ".rainChance", rainChance, 1f, errors);
            ConfigValidator.Ordered(path + ".jamChance", jamChance, 1f, errors);
            ConfigValidator.Ordered(path + ".darkChance", darkChance, 1f, errors);
            if ((darkPairs & ~RunBlackout.All) != 0) errors.Add(path + ".darkPairs names a pair that has no dark scene.");
            ConfigValidator.Ordered(path + ".returnAmmoShare", returnAmmoShare, 1f, errors);
            if (difficulties.Count != RunVariant.Difficulties) errors.Add(path + ".difficulties must hold " + RunVariant.Difficulties + " entries.");
            else if (!difficulties[RunVariant.Normal].ChangesNothing) errors.Add(path + ".difficulties[" + RunVariant.Normal + "] is the usual night and must change nothing.");
            for (int i = 0; i < difficulties.Count; i++)
                ConfigValidator.Ordered(path + ".difficulties[" + i + "].safeAmmoShare", difficulties[i].safeAmmoShare, 1f, errors);
        }
    }
}
