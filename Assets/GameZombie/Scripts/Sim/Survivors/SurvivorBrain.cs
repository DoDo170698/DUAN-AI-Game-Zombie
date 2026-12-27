namespace GameZombie.Sim
{
    public readonly struct BrainContext
    {
        public readonly IMatchView View; public readonly int SelfId; public readonly float Dt;
        public BrainContext(IMatchView view, int selfId, float dt) { View = view; SelfId = selfId; Dt = dt; }
    }

    public interface ISurvivorBrain
    {
        bool IsHuman { get; }
        void OnAttached(int survivorId);
        void OnDetached();
        /// <summary>Called exactly once per tick; must not allocate.</summary>
        SurvivorCommand Think(in BrainContext ctx);
    }
}
