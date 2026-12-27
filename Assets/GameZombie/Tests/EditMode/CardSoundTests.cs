using System;
using System.Linq;
using GameZombie.Client;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GameZombie.Tests
{
    /// <summary>The gong of D4 and the loudspeaker of D6.</summary>
    public sealed class CardSoundTests
    {
        private const float Frame = 1f / 30f;

        private GameObject _root;
        private AudioLibrary _library;
        private AudioClip _clip;
        private Night _night;
        private AudioContext _audio;
        private WorldAudio _world;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("Card sound test");
            _library = ScriptableObject.CreateInstance<AudioLibrary>();
            _clip = AudioClip.Create("Silence", 12600, 1, 1000, false);
            _library.SetCues(Enum.GetValues(typeof(AudioCue)).Cast<AudioCue>().Where(c => c != AudioCue.None).Select(c => new AudioCueDef
            {
                Cue = c, Clips = new[] { _clip }, Group = VoiceGroup.Free, MinDistance = 10f, MaxDistance = 90f, Volume = 1f, Priority = 50
            }).ToArray());
            _night = new Night();
            var mix = new AudioMix((int)DuckCause.Count);
            _audio = new AudioContext { Mix = mix, Pool = new AudioPool(_root.transform, _library, mix), View = _night, Listener = _root.transform, PlayerId = 0 };
            _world = new WorldAudio(_audio);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_root);
            Object.DestroyImmediate(_library);
            Object.DestroyImmediate(_clip);
        }

        private int Playing(AudioCue cue) => _audio.Pool.Playing(cue);

        private void Horn(HornMode mode, float left = 0f)
        {
            _night.TeamCards.Horn = mode;
            _night.TeamCards.HornLeft = left;
            _night.TeamCards.HornPlace = Vector3.forward * 11f;
            _world.Update(Frame);
        }

        [Test]
        public void TheTunePlaysOnceAndRunsOutByItself()
        {
            Horn(HornMode.Ready);
            Assert.AreEqual(0, Playing(AudioCue.LureMusic));
            for (float left = 12f; left > 0f; left -= Frame) Horn(HornMode.Playing, left);
            // The clock of a client may reach zero before it hears that it is over.
            Horn(HornMode.Playing);
            Horn(HornMode.Playing);
            Assert.AreEqual(1, Playing(AudioCue.LureMusic));
            Horn(HornMode.Spent);
            Assert.AreEqual(1, Playing(AudioCue.LureMusic), "The end of the clip belongs to it.");
            Horn(HornMode.Ready);
            Horn(HornMode.Playing, 12f);
            Assert.AreEqual(2, Playing(AudioCue.LureMusic), "Ready again in the next stand.");
        }

        [Test]
        public void AStandThatEndsEarlyCutsItOff()
        {
            Horn(HornMode.Playing, 12f);
            Horn(HornMode.Playing, 7f);
            Horn(HornMode.Spent);
            Assert.AreEqual(0, Playing(AudioCue.LureMusic));
        }

        [TestCase(12f, 0)]
        [TestCase(6f, 6000)]
        public void WhoeverJoinsLateHearsTheRest(float left, int from)
        {
            Horn(HornMode.Playing, left);
            AudioSource source = _root.GetComponentsInChildren<AudioSource>().Single(s => s.isPlaying);
            Assert.AreEqual(from, source.timeSamples, 2);
        }

        [Test]
        public void EverySideHasItsGong()
        {
            for (byte side = 0; side < 3; side++)
                _world.OnEvent(new GameplayEvent { Type = GameplayEventType.BellRung, Param = side, Param2 = 3, Value = 8f, Position = Vector3.right * (30f + side) });
            _audio.UpdateDelayed(0.01f);
            Assert.AreEqual(1, Playing(AudioCue.AlarmGong));
            _audio.UpdateDelayed(0.36f);
            Assert.AreEqual(2, Playing(AudioCue.AlarmGong));
            _audio.UpdateDelayed(0.36f);
            Assert.AreEqual(3, Playing(AudioCue.AlarmGong));
            Assert.AreEqual(0, Playing(AudioCue.LidRing));
        }

        [Test]
        public void TheCableAndThePorterAreHeardTwiceAsFarToo()
        {
            float reach = _audio.Pool.Reach(AudioCue.CableHum);
            _audio.Pool.SpecialReach = 2f;
            Assert.AreEqual(2f * reach, _audio.Pool.Reach(AudioCue.CableHum));
            Assert.AreEqual(2f * reach, _audio.Pool.Reach(AudioCue.PorterStep));
            Assert.AreEqual(reach, _audio.Pool.Reach(AudioCue.CableCharge), "The attacks themselves are loud enough.");
        }
    }
}
