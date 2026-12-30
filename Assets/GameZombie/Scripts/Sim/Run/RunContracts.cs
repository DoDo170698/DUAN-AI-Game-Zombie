namespace GameZombie.Sim
{
    /// <summary>A part of the map. Sent as a number: new ones go to the end.</summary>
    public enum RoutePiece : byte { None, P01, P02, P03, P04, P05, P06, P07 }
    /// <summary>What a road promises and what it asks for. Sent as a number: new ones go to the end.</summary>
    public enum RouteMark : byte { Familiar, Crowded, Quiet, Rain, Jam, Blackout }

    /// <summary>One stage of a run. Second is None in the last one, which has a single piece.</summary>
    public struct StagePlan
    {
        /// <summary>0 for the first.</summary>
        public byte Index;
        public RoutePiece First, Second;
        public RouteMark Mark;
        /// <summary>Two bits each, 0 to 2 from west to east: out of First, into Second, out of Second.</summary>
        public byte Doors;
        /// <summary>The seed of the match that plays this stage.</summary>
        public ulong Seed;
        /// <summary>The seed of the whole run: in which order the team meets the special zombies follows from it.</summary>
        public ulong RunSeed;
    }

    public struct RunViewState
    {
        /// <summary>StageCount is zero for a match that belongs to no run.</summary>
        public byte Stage, StageCount;
        /// <summary>The seed of the whole run; cards come from it.</summary>
        public ulong Seed;
        public StagePlan Plan;
        /// <summary>The roads into the next stage, once the team is in the safe room.</summary>
        public StagePlan OfferA, OfferB;
        /// <summary>Two bits per survivor: 0 has not voted, 1 is A, 2 is B.</summary>
        public ushort Votes;
        /// <summary>Below zero while nobody has voted.</summary>
        public float VoteLeft;
        /// <summary>0 while the team has not decided, 1 is A, 2 is B.</summary>
        public byte Road;
        /// <summary>SafeLeft is below zero when nothing hurries the team. DoorProgress: 0 is shut, 1 is open.</summary>
        public float SafeLeft, DoorProgress;
        /// <summary>One bit per healthy survivor who is still outside the door.</summary>
        public byte Outside;
    }

    /// <summary>The run a match belongs to. Read-only.</summary>
    public interface IRunView { ref readonly RunViewState State { get; } }

    /// <summary>A match on its own.</summary>
    public sealed class NoRun : IRunView
    {
        public static readonly NoRun Instance = new NoRun();
        private readonly RunViewState _state = new RunViewState { VoteLeft = -1f, SafeLeft = -1f };

        private NoRun() { }

        public ref readonly RunViewState State => ref _state;
    }
}
