namespace GameZombie.Sim
{
    /// <summary>What a seed leads to.</summary>
    public static class RunContent
    {
        /// <summary>
        /// Raise it by hand with every change of pieces of the town, of cards or of config numbers: the same seed is another
        /// run then, and the run of the day gets another seed.
        /// </summary>
        public const int Version = 3;
    }
}
