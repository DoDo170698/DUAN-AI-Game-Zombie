using System;
using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>What a character did before. In the order of the survivors, who are the same six people in every match.</summary>
    public enum Job : byte { None, Worker, Nurse, Doctor, Guard, Vendor, Mechanic }

    [Serializable]
    public sealed class JobDef
    {
        [field: SerializeField] public Job job { get; internal set; }
        /// <summary>Everybody has the first from the start. The second opens with a run won in this job.</summary>
        [field: SerializeField] public CardId first { get; internal set; }
        [field: SerializeField] public CardId second { get; internal set; }
    }

    /// <summary>
    /// The card a character starts a run with (04-game-design.md of the roguelite run, section 5.1). It is one of the cards
    /// there are anyway, but it needs no luck, and it is his even while the player has not unlocked it for the offers.
    /// </summary>
    public static class JobCards
    {
        public const int Count = 6;

        public static bool AreOn(MatchConfig config) => config.Roguelite.enabled && config.Roguelite.jobs;

        public static Job Of(int survivorId) => (Job)(survivorId + 1);
        public static int SurvivorOf(Job job) => (int)job - 1;
        public static bool IsSurvivor(int id) => id >= 0 && id < Count;

        /// <summary>None when there are no jobs.</summary>
        public static CardId Card(MatchConfig config, int survivorId, bool second = false)
        {
            if (!AreOn(config)) return CardId.None;
            Job job = Of(survivorId);
            foreach (JobDef def in config.Roguelite.jobCards)
                if (def.job == job) return second ? def.second : def.first;
            return CardId.None;
        }

        /// <summary>What he starts with. The wish may come from another machine: only his own two are taken.</summary>
        internal static CardId Choose(MatchConfig config, int survivorId, CardId wish)
        {
            CardId second = Card(config, survivorId, true);
            return wish == second && wish != CardId.None ? wish : Card(config, survivorId);
        }
    }
}
