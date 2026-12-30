using System;

namespace GameZombie.Sim
{
    /// <summary>What a character takes along into the next stage. It belongs to the body, whoever played it.</summary>
    [Serializable]
    public struct CarriedSurvivor
    {
        /// <summary>Dead, or left behind on the ground outside the door.</summary>
        public bool Dead;
        public int Health, Medkits;
        public WeaponState Primary, Pistol;
        public GearKind Throwable; public int Throwables, Armor;
        /// <summary>One bit per <see cref="CardId"/>.</summary>
        public uint Cards;
        /// <summary>Turns are still open; TurnsDone counts those of the whole run, so no offer ever comes twice.</summary>
        public byte RerollsLeft, Turns, TurnsDone;
        /// <summary>How often the cards of the open turn were changed.</summary>
        public byte Rerolled;
        /// <summary>The price of dying. None for the card a character started with.</summary>
        public CardId Newest;
        public SurvivorStats Stats;
    }

    /// <summary>A run between two stages. Everything the next match needs and everything a saved run holds.</summary>
    [Serializable]
    public sealed class RunCarry
    {
        public ulong RunSeed;
        /// <summary>The stage that comes next, and one bit for every road taken on the way.</summary>
        public byte Stage, Choices;
        /// <summary>Null before the first stage.</summary>
        public CarriedSurvivor[] Team;
        public uint TeamCards;
        public byte TeamTurns, TeamTurnsDone;
        /// <summary>How many of the next cards of the team are rare or better: the reward for a road in the dark, not yet paid.</summary>
        public byte RareTeamTurns;
        public float Elapsed;
        public int Kills;
        /// <summary>The kind of night, the same from the first stage to the last.</summary>
        public byte Difficulty = RunVariant.Normal;
        public uint CardPool = RunVariant.EveryCard;
        /// <summary>Of the stage that comes next. The host may change his mind before every stage.</summary>
        public bool LongWarnings;
        /// <summary>The survivor of whoever leads the run: the player who is alone, or the host of the room.</summary>
        public byte Player;

        public RunVariant Variant => new RunVariant(Difficulty, CardPool, LongWarnings);

        /// <summary>A run that begins now.</summary>
        public static RunCarry Begin(ulong runSeed) => Begin(runSeed, RunVariant.Usual);

        public static RunCarry Begin(ulong runSeed, RunVariant variant, int player = 0) =>
            new RunCarry { RunSeed = runSeed, Difficulty = variant.Difficulty, CardPool = variant.CardPool, LongWarnings = variant.LongWarnings, Player = (byte)player };
    }
}
