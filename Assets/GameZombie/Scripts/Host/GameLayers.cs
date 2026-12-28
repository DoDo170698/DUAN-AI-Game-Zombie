namespace GameZombie.Host
{
    /// <summary>Layer numbers from 03-architecture.md section 2.2. ProjectSetup writes them to the project.</summary>
    public static class GameLayers
    {
        public const int World = 8;
        public const int Survivor = 9;
        public const int Interactable = 10;
        public const int ViewModel = 11;
        public const int GateBlocker = 12;

        /// <summary>The only mask for sight and bullets.</summary>
        public const int WorldMask = 1 << World;
        /// <summary>What a survivor cannot stand up into.</summary>
        public const int CeilingMask = WorldMask | 1 << GateBlocker;
    }
}
