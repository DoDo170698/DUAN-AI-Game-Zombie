using GameZombie.Host;
using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>Something that has to happen before a view shows what it is for.</summary>
    public enum PerfMoment { None, Boss, SafeRoom }

    /// <summary>A named camera of -gz-view with the load that belongs to it. Its transform is the camera.</summary>
    public sealed class PerfViewPoint : MonoBehaviour
    {
        public const string Default = "horde-close", Boss = "boss", Room = "room";

        [Tooltip("The value of -gz-view.")]
        public string ViewName;
        [Tooltip("Use the eyes of survivor 0 instead of this transform.")]
        public bool FirstPerson;
        [Tooltip("Where the six survivors stand while measuring. Empty keeps the level's own spawns.")]
        public SpawnPose[] SurvivorSpawns = new SpawnPose[0];
        [Tooltip("Zombie spawn groups in use while measuring. Empty keeps all.")]
        public byte[] ZombieGroups = new byte[0];
        [Tooltip("Survivor 0 calls the rescue during the warm-up, or throws the breaker of a stage.")]
        public bool CallRescue;
        [Tooltip("A picture waits for this as well, and the six stand here then too.")]
        public PerfMoment WaitFor;
        [Tooltip("Seconds before the measurement begins.")]
        public float WarmUpSeconds = 10f;
        [Tooltip("The dead do not dissolve but lie until their places are needed, so that all corpseMax places are taken.")]
        public bool KeepCorpses;
        [Tooltip("How many zombies the match must keep alive. Zero stands for all it can hold.")]
        public int Zombies;

        [Header("A run counts only with at least this much on average")]
        public float MinZombiesWithin10m;
        public float MinCorpses;
        [Tooltip("All six survivors and some zombies must stay in the picture.")]
        public bool TeamInView;

        /// <summary>Null when the loaded scene has no view of that name.</summary>
        public static PerfViewPoint Find(string viewName)
        {
            foreach (PerfViewPoint view in FindObjectsByType<PerfViewPoint>())
                if (view.ViewName == viewName) return view;
            return null;
        }

        /// <summary>Must run before the match starts: a match copies the level.</summary>
        public void ApplyTo(LevelDefinition level)
        {
            if (SurvivorSpawns.Length > 0) level.SurvivorSpawns = SurvivorSpawns;
            if (ZombieGroups.Length > 0) level.ZombieSpawns = System.Array.FindAll(level.ZombieSpawns, spawn => System.Array.IndexOf(ZombieGroups, spawn.Group) >= 0);
        }
    }
}
