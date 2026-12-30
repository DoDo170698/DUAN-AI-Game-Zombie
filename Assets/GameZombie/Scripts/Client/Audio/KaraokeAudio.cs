using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>
    /// The songs of the karaoke. A clip is as long as its box lives, with the failing current in it, and every machine plays the
    /// same one for the same room. The music of the game makes room for it.
    /// </summary>
    internal sealed class KaraokeAudio
    {
        private const float Clip = 12.6f, Late = 0.3f, OwnMusic = -9f;

        private readonly AudioContext _audio;
        private readonly VoiceHandle[] _songs;
        private readonly bool[] _plays;

        public KaraokeAudio(AudioContext audio)
        {
            _audio = audio;
            _songs = new VoiceHandle[audio.View.Karaoke.Count];
            _plays = new bool[_songs.Length];
        }

        public void Update()
        {
            for (int id = 0; id < _songs.Length; id++)
            {
                KaraokeState set = _audio.View.Karaoke.Speaker(id);
                bool plays = set.Mode == KaraokeMode.Playing;
                Vector3 place = _audio.View.Level.Karaoke[id].Speaker;
                if (plays && !_plays[id])
                {
                    _songs[id] = _audio.Pool.PlayAt(AudioCue.KaraokeMusic, id, place);
                    // Whoever joins late hears the rest.
                    float gone = _audio.View.Config.Gear.karaokeSeconds - set.Left;
                    if (gone > Late) _audio.Pool.Skip(_songs[id], gone / Clip);
                }
                _plays[id] = plays;
                float reach = _audio.Pool.Reach(AudioCue.KaraokeMusic) * 0.5f;
                if (plays && (place - _audio.Listener.position).sqrMagnitude < reach * reach)
                    _audio.Mix.Lower((int)DuckCause.Karaoke, AudioBus.Music, OwnMusic, 0.3f, 0.3f, 1.2f);
            }
        }

        public void StopLoops()
        {
            for (int id = 0; id < _songs.Length; id++) _audio.Pool.Stop(ref _songs[id], 0.5f);
        }
    }
}
