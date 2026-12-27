using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>
    /// The ears of the boss, who is blind. Of every survivor only the loudest sound of the last seconds counts, not all of them
    /// together: otherwise a burst of twenty shots would always beat the one who calls him.
    /// </summary>
    internal sealed class BossHearing
    {
        private readonly SimContext _ctx;
        private readonly BossConfig _config;
        /// <summary>By survivor: how loud, in metres, and how long he still remembers it.</summary>
        private readonly float[] _loudness, _left;
        private readonly uint[] _heardAt, _shoutedAt;

        public BossHearing(SimContext ctx)
        {
            _ctx = ctx;
            _config = ctx.Config.Boss;
            _loudness = new float[ctx.Survivors.Length];
            _left = new float[ctx.Survivors.Length];
            _heardAt = new uint[ctx.Survivors.Length];
            _shoutedAt = new uint[ctx.Survivors.Length];
        }

        /// <summary>Seconds since anybody made a sound.</summary>
        public float Silence { get; private set; }

        /// <summary>Takes in the noises of this step, before they are cleared.</summary>
        public void Listen(float dt)
        {
            Silence += dt;
            for (int id = 0; id < _left.Length; id++)
            {
                _left[id] = Mathf.Max(0f, _left[id] - dt);
                if (_left[id] <= 0f) _loudness[id] = 0f;
            }
            for (int i = 0; i < _ctx.Noise.Count; i++)
            {
                NoiseEvent noise = _ctx.Noise[i];
                int id = noise.SourceSurvivorId;
                if (!_ctx.IsSurvivor(id) || noise.Radius <= 0f) continue;
                bool shout = IsShout(noise);
                if (shout) _shoutedAt[id] = _ctx.Match.Tick;
                float loudness = noise.Radius * (shout ? _config.shoutScale : noise.Kind == NoiseKind.Gunshot ? _config.gunshotScale : 1f);
                if (loudness <= 0f) continue;
                Silence = 0f;
                _heardAt[id] = _ctx.Match.Tick;
                if (loudness < _loudness[id]) continue;
                _loudness[id] = loudness;
                _left[id] = _config.hearingWindowSeconds;
            }
        }

        private bool IsShout(in NoiseEvent noise) => noise.Kind == NoiseKind.Voice &&
            noise.Radius >= CardRules.VoiceRadius(_ctx.View, noise.SourceSurvivorId, VoiceLoudness.Shout) * _ctx.Noise.TeamScale * _ctx.Noise.RainScale - 0.01f;

        /// <summary>Made any sound within the last seconds.</summary>
        public bool HasHeard(int id, float seconds) => _heardAt[id] != 0u && _ctx.Match.Tick - _heardAt[id] <= SimTime.ToTicks(seconds);

        /// <summary>Whistled or shouted within the last seconds.</summary>
        public bool HasShouted(int id, float seconds) => _shoutedAt[id] != 0u && _ctx.Match.Tick - _shoutedAt[id] <= SimTime.ToTicks(seconds);

        /// <summary>How well he hears this survivor from where he stands. Nobody who lies on the ground draws him.</summary>
        public float Score(int id, Vector3 ear) => _ctx.Survivors[id].Life != LifeState.Healthy ? 0f
            : _loudness[id] / Mathf.Max(1f, HordeData.FlatDistance(_ctx.Survivors[id].Position, ear));

        /// <summary>
        /// Whom he goes for: the one he follows, until somebody else is clearly louder. When nobody has made a sound for a while
        /// it is the nearest one. -1 when nobody is left.
        /// </summary>
        public int Choose(Vector3 ear, int current)
        {
            int best = -1;
            float loudest = 0f;
            for (int id = 0; id < _loudness.Length; id++)
            {
                float score = Score(id, ear) * (id == current ? 1f + _config.louderMargin : 1f);
                if (score <= loudest) continue;
                loudest = score;
                best = id;
            }
            if (best >= 0) return best;
            bool keeps = current >= 0 && _ctx.Survivors[current].Life == LifeState.Healthy && Silence < _config.silenceSeconds;
            return keeps ? current : Nearest(ear);
        }

        /// <summary>Those on their feet first.</summary>
        private int Nearest(Vector3 ear)
        {
            int nearest = -1;
            float best = float.MaxValue;
            for (int id = 0; id < _ctx.Survivors.Length; id++)
            {
                if (_ctx.Survivors[id].Life == LifeState.Dead) continue;
                float distance = HordeData.FlatDistance(_ctx.Survivors[id].Position, ear) + (_ctx.Survivors[id].Life == LifeState.Downed ? 1000f : 0f);
                if (distance >= best) continue;
                best = distance;
                nearest = id;
            }
            return nearest;
        }
    }
}
