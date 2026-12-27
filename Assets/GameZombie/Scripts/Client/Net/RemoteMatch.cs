using System;
using GameZombie.Host;
using GameZombie.Net;
using GameZombie.Sim;

namespace GameZombie.Client
{
    /// <summary>The match of another machine for the MatchRunner of this scene to follow. The room feeds it from its line.</summary>
    internal sealed class RemoteMatch : IMatchSource
    {
        private readonly RoomClient _room;
        private int _brainFor = -1;

        /// <param name="round">The match the level was loaded for; the room may be at the next one by now.</param>
        public RemoteMatch(MatchPlace place, RoomClient room, ITransport line, byte round, RunStage stage)
        {
            _room = room;
            Client = new NetClient(place.Config, place.Level, (packet, length) => line.Send(0, packet, length), room.Ticket, round: round, stage: stage);
            Client.PredictSelf(place.World, place.Motor);
            _room.Match = Client;
        }

        public NetClient Client { get; }
        public IMatchView View => Client.View;
        public float TakeBodyIn => Client.TakeBodyIn;
        public float InterpolationAlpha => Client.InterpolationAlpha;
        public event Action<GameplayEvent> GameplayEventRaised
        {
            add => Client.GameplayEventRaised += value;
            remove => Client.GameplayEventRaised -= value;
        }

        public void Update(float dt) => Client.Update(dt);

        public void SetBrain(int survivorId, ISurvivorBrain brain)
        {
            if (survivorId != Client.SurvivorId) throw new ArgumentException("Only survivor " + Client.SurvivorId + " belongs to this machine.", nameof(survivorId));
            _brainFor = survivorId;
            Client.SetLocalBrain(brain);
        }

        /// <summary>The seat in the room stays: the next match may follow.</summary>
        public void Close()
        {
            if (_brainFor >= 0) Client.SetLocalBrain(null);
            if (_room.Match == Client) _room.Match = null;
        }
    }
}
