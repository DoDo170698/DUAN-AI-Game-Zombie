using System;
using GameZombie.Sim;

namespace GameZombie.Host
{
    /// <summary>
    /// A match that runs somewhere else. A MatchRunner that follows one offers it to presentation in place of its own, so
    /// nothing that draws or sounds has to know the difference.
    /// </summary>
    public interface IMatchSource
    {
        /// <summary>Null until the first state arrived.</summary>
        IMatchView View { get; }
        float InterpolationAlpha { get; }
        event Action<GameplayEvent> GameplayEventRaised;
        /// <summary>Once per frame, before anything is drawn.</summary>
        void Update(float dt);
        /// <summary>Only the survivor of this machine can get a brain here.</summary>
        void SetBrain(int survivorId, ISurvivorBrain brain);
        /// <summary>Seconds until a dead player may go on as a bot, below zero when that never happens in this match.</summary>
        float TakeBodyIn { get; }
        /// <summary>The runner lets go of it, because the scene ends or another match starts.</summary>
        void Close();
    }

    /// <summary>The level a followed match takes place in: the same data and collision the host has.</summary>
    public readonly struct MatchPlace
    {
        public readonly MatchConfig Config;
        public readonly LevelData Level;
        public readonly IWorldQuery World;
        private readonly ISurvivorMotor[] _motors;

        internal MatchPlace(MatchWorld world)
        {
            Config = world.Config;
            Level = world.Level;
            World = world.World;
            _motors = world.Motors;
        }

        /// <summary>The body of one survivor. In a followed match nobody else moves it.</summary>
        public ISurvivorMotor Motor(int survivorId) => _motors[survivorId];
    }
}
