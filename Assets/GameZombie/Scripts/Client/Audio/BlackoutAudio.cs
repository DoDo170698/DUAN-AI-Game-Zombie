using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>
    /// "Cúp Điện" as one hears it: nothing hums any more, dogs answer one another over the roofs, and the bang of a transformer
    /// comes a moment after its flash. None of it means anything to a zombie.
    /// </summary>
    internal sealed class BlackoutAudio
    {
        private const float SoonestDog = 15f, LatestDog = 38f, NearestDog = 26f, FarthestDog = 46f, AnswerChance = 0.55f;
        /// <summary>A sound that far away would be silent: it is played from here, on the right side.</summary>
        private const float BangAway = 34f, Height = 5f;

        private readonly AudioContext _audio;
        private float _before = -1f, _nextDog = 9f;

        public BlackoutAudio(AudioContext audio) => _audio = audio;

        /// <summary>What needs no socket: the generator in its corner.</summary>
        internal static LevelSound.Hum[] WithoutPower(LevelSound.Hum[] hums) =>
            System.Array.FindAll(hums, hum => hum.Cue != AudioCue.AirCon && hum.Cue != AudioCue.NeonBuzz && hum.Cue != AudioCue.Fan);

        public void Update(float dt)
        {
            ref readonly MatchState match = ref _audio.View.Match;
            if (match.Phase == MatchPhase.Ended) return;
            FarTransformer.Blow blow = FarTransformer.In(match.Seed, FarTransformer.StretchAt(match.Elapsed));
            if (IsHeard(_before, match.Elapsed, blow))
            {
                _audio.Pool.PlayAt(AudioCue.TransformerFar, _audio.Listener.position + blow.Way * BangAway + Vector3.up * Height);
                _nextDog = Random.Range(1.2f, 3f);
            }
            _before = match.Elapsed;
            _nextDog -= dt;
            if (_nextDog > 0f) return;
            _nextDog = Random.Range(SoonestDog, LatestDog);
            if (_audio.View.Pacing == PacingPhase.Peak || _audio.View.Pacing == PacingPhase.Holdout) return;
            Bark(0f);
            if (Random.value < AnswerChance) Bark(Random.Range(1.4f, 3.2f));
        }

        /// <summary>Once, when the clock passes it. Whoever joins later has missed it.</summary>
        internal static bool IsHeard(float before, float now, in FarTransformer.Blow blow) => before >= 0f && before < blow.HeardAt && now >= blow.HeardAt;

        private void Bark(float later)
        {
            Vector2 way = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f)) * Vector2.right * Random.Range(NearestDog, FarthestDog);
            _audio.PlayLater(later, AudioCue.DogFar, _audio.Listener.position + new Vector3(way.x, Height, way.y), -1, Random.Range(0.7f, 1f));
        }
    }
}
