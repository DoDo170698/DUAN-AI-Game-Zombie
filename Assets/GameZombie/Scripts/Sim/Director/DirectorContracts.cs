using System.Collections.Generic;
using UnityEngine;

namespace GameZombie.Sim
{
    public enum PacingPhase : byte { Opening, BuildUp, Peak, Rest, Holdout }

    public struct DirectorSurvivorInput { public LifeState Life; public bool IsHuman; public int DamageTaken, NearChasers; }

    /// <summary>Reused between updates so the director does not allocate.</summary>
    public sealed class DirectorInput
    {
        public float Elapsed, Dt, PhaseTimeLeft, HoldoutSeconds; public MatchPhase Match; public int HumanCount;
        public bool GateActivated;
        /// <summary>Waves of zombies that were left behind on the way. They come before anything else of the stand.</summary>
        public int LeftBehind;
        /// <summary>So many of the first wave of a stand are on their way already.</summary>
        public int Early;
        /// <summary>D3: times the usual number in the horde of that gate.</summary>
        public float GateHordeScale = 1f;
        /// <summary>Times the usual number of zombies, where the team is now.</summary>
        public float CrowdScale = 1f;
        /// <summary>Shortest rest; zero for the one of the config.</summary>
        public float RestSeconds;
        /// <summary>D4: hordes and waves are ordered so long before they come out. Zero without the card.</summary>
        public float BellSeconds;
        /// <summary>The boss of the last stand is there: he brings his own zombies.</summary>
        public bool Boss;
        public readonly DirectorSurvivorInput[] Survivors = new DirectorSurvivorInput[6];
    }

    public enum SpawnKind : byte { Initial, Group, Horde, Trickle, HoldoutWave, FinalWave }
    public struct SpawnOrder
    {
        public SpawnKind Kind; public int Count, Directions; public float DelaySeconds, ReleaseSeconds;
        /// <summary>So many of them wear one.</summary>
        public int Helmets;
    }
    public struct SpawnRequest
    {
        public SpawnKind Kind; public Vector3 Position, Clue; public bool HasClue; public float Yaw, ChaseSpeed; public byte Variant;
        /// <summary>Health and speed of a special zombie come from its config, not from here.</summary>
        public SpecialKind Special;
    }

    public interface IDirector
    {
        PacingPhase Phase { get; }
        /// <summary>0..100.</summary>
        float TeamIntensity { get; }
        void Tick(DirectorInput input, ref SimRandom rng, List<SpawnOrder> orders);
    }

    public enum DeferReason : byte { None, NoValidPoint, AliveCap, RateLimit }

    /// <summary>Up to three spawn groups (alcoves or houses) that one order comes out of.</summary>
    internal struct SpawnGroups
    {
        public const int Max = 3;
        public int Count; public byte A, B, C;
        public byte this[int index] => index == 0 ? A : index == 1 ? B : C;

        /// <summary>Kept in ascending order, so the first group is never smaller than the others.</summary>
        public void Add(byte group)
        {
            if (Count >= Max) return;
            if (Count == 0) A = group;
            else if (Count == 1) { if (group < A) { B = A; A = group; } else B = group; }
            else if (group < A) { C = B; B = A; A = group; }
            else if (group < B) { C = B; B = group; }
            else C = group;
            Count++;
        }

        public bool Contains(byte group)
        {
            for (int i = 0; i < Count; i++) if (this[i] == group) return true;
            return false;
        }
    }

    internal interface ISpawnResolver
    {
        /// <summary>Checks a few more points. Called every tick while orders are waiting.</summary>
        void Survey(IMatchView view);
        /// <summary>Forgets the survey, because it would be stale by the next order.</summary>
        void Reset();
        /// <summary>False when no group has a valid point yet.</summary>
        bool TryChooseGroups(IMatchView view, int directions, ref SimRandom rng, out SpawnGroups groups);
        /// <summary>False when no point of the group is valid; the order is then deferred, the rule is never relaxed (BR-15).</summary>
        bool TryResolve(IMatchView view, byte group, ref SimRandom rng, out Vector3 position);
        /// <summary>Middle of the points of a group.</summary>
        Vector3 CenterOf(byte group);
        /// <summary>Metres from the nearest of their points to the team, by the last survey. Zero when nobody knows.</summary>
        float ShortestWay(in SpawnGroups groups);
        /// <summary>Metres on foot, or a negative number when there is no way.</summary>
        float Way(Vector3 from, Vector3 to);
    }
}
