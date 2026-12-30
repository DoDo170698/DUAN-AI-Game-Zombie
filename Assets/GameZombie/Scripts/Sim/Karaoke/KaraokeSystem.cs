using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>
    /// The loudspeakers of the karaoke. Whoever switches one on fills the house with it: every zombie that hears it comes to look,
    /// and those that hunt somebody leave him for it, unless he stands right in front of them. After one song it is broken.
    /// </summary>
    internal sealed class KaraokeSystem : IKaraokeView
    {
        /// <summary>Whoever comes within reach of it later still hears it.</summary>
        private const float CallEvery = 0.5f;

        private readonly SimContext _ctx;
        private readonly GearConfig _gear;
        private readonly KaraokeState[] _speakers;
        private readonly float[] _callIn;

        public KaraokeSystem(SimContext ctx)
        {
            _ctx = ctx;
            _gear = ctx.Config.Gear;
            _speakers = new KaraokeState[ctx.Level.Karaoke.Count];
            _callIn = new float[_speakers.Length];
        }

        public int Count => _speakers.Length;
        public ref readonly KaraokeState Speaker(int id) => ref _speakers[id];

        public void Start(int id, int survivorId)
        {
            if (_speakers[id].Mode != KaraokeMode.Ready) return;
            _speakers[id] = new KaraokeState { Mode = KaraokeMode.Playing, Left = _gear.karaokeSeconds };
            _callIn[id] = 0f;
            _ctx.Events.Emit(new GameplayEvent
            {
                Type = GameplayEventType.KaraokeStarted, ActorId = survivorId, TargetId = id, Position = _ctx.Level.Karaoke[id].Speaker, Value = _gear.karaokeSeconds
            });
        }

        public void Tick(float dt)
        {
            for (int id = 0; id < _speakers.Length; id++) if (_speakers[id].Mode == KaraokeMode.Playing) Play(id, dt);
        }

        private void Play(int id, float dt)
        {
            ref KaraokeState speaker = ref _speakers[id];
            _callIn[id] -= dt;
            if (_callIn[id] <= SimTime.Epsilon)
            {
                _callIn[id] += CallEvery;
                // The box stands at a wall, and behind it is another room. So they are told of the middle of this one.
                Vector3 room = _ctx.Level.Karaoke[id].Room;
                _ctx.Noise.Emit(new NoiseEvent { Position = room, Radius = _gear.karaokeNoiseRadius, Kind = NoiseKind.Other, SourceSurvivorId = -1 });
                _ctx.Horde.LureTo(room, _gear.karaokeRadius * _ctx.Noise.RainScale, _gear.karaokeBlindRange, speaker.Left);
            }
            speaker.Left = Mathf.Max(0f, speaker.Left - dt);
            if (speaker.Left <= SimTime.Epsilon) speaker = new KaraokeState { Mode = KaraokeMode.Broken };
        }
    }
}
