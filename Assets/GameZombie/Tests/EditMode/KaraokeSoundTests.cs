using System;
using System.Linq;
using GameZombie.Client;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GameZombie.Tests
{
    /// <summary>The songs of the karaoke.</summary>
    public sealed class KaraokeSoundTests
    {
        private sealed class Sets : IKaraokeView
        {
            public readonly KaraokeState[] Of = new KaraokeState[2];
            public int Count => Of.Length;
            public ref readonly KaraokeState Speaker(int id) => ref Of[id];
        }

        private GameObject _root;
        private AudioLibrary _library;
        private AudioClip[] _songs;
        private readonly Sets _sets = new Sets();
        private AudioContext _audio;
        private KaraokeAudio _karaoke;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("Karaoke sound test");
            _library = ScriptableObject.CreateInstance<AudioLibrary>();
            _songs = Enumerable.Range(0, 3).Select(i => AudioClip.Create("Song " + i, 12600, 1, 1000, false)).ToArray();
            _library.SetCues(Enum.GetValues(typeof(AudioCue)).Cast<AudioCue>().Where(c => c != AudioCue.None).Select(c => new AudioCueDef
            {
                Cue = c, Clips = _songs, Group = VoiceGroup.Free, MinDistance = 10f, MaxDistance = 80f, Volume = 1f, Priority = 50
            }).ToArray());
            var night = new Night { Karaoke = _sets };
            night.Level.Karaoke = Enumerable.Range(0, 2).Select(i => new KaraokeDef { Id = i, Speaker = new Vector3(5f + i, 1f, 0f) }).ToArray();
            var mix = new AudioMix((int)DuckCause.Count);
            _audio = new AudioContext { Mix = mix, Pool = new AudioPool(_root.transform, _library, mix), View = night, Listener = _root.transform, PlayerId = 0 };
            _karaoke = new KaraokeAudio(_audio);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_root);
            Object.DestroyImmediate(_library);
            foreach (AudioClip song in _songs) Object.DestroyImmediate(song);
        }

        private void Set(int id, KaraokeMode mode, float left = 0f)
        {
            _sets.Of[id] = new KaraokeState { Mode = mode, Left = left };
            _karaoke.Update();
        }

        [Test]
        public void EveryRoomHasItsOwnSongOnce()
        {
            Set(0, KaraokeMode.Ready);
            Assert.AreEqual(0, _audio.Pool.Playing(AudioCue.KaraokeMusic));
            for (float left = 12f; left > 0f; left -= 0.1f) Set(0, KaraokeMode.Playing, left);
            Set(1, KaraokeMode.Playing, 12f);
            Assert.AreEqual(2, _audio.Pool.Playing(AudioCue.KaraokeMusic));
            CollectionAssert.AreEquivalent(new[] { _songs[0], _songs[1] }, _root.GetComponentsInChildren<AudioSource>().Where(s => s.isPlaying).Select(s => s.clip).ToArray());
            Set(0, KaraokeMode.Broken);
            Assert.AreEqual(2, _audio.Pool.Playing(AudioCue.KaraokeMusic), "The end of the clip belongs to it.");
        }

        [Test]
        public void WhoeverJoinsLateHearsTheRestAndTheMusicOfTheGameMakesRoom()
        {
            Set(0, KaraokeMode.Playing, 6f);
            AudioSource source = _root.GetComponentsInChildren<AudioSource>().Single(s => s.isPlaying);
            Assert.AreEqual(6000, source.timeSamples, 2);
            for (int i = 0; i < 30; i++)
            {
                _karaoke.Update();
                _audio.Mix.Update(0.03f);
            }
            var untouched = new AudioMix((int)DuckCause.Count);
            Assert.Less(_audio.Mix.Gain(AudioBus.Music), untouched.Gain(AudioBus.Music) * 0.5f);
        }
    }
}
