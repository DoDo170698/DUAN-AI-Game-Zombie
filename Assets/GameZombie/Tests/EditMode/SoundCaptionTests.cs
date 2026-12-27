using System;
using System.Linq;
using GameZombie.Client;
using NUnit.Framework;
using UnityEngine;

namespace GameZombie.Tests
{
    /// <summary>"Chú thích tiếng động": which sounds stand on the screen, for how long, and in which order.</summary>
    public class SoundCaptionTests
    {
        private const float Frame = 1f / 60f;
        private SoundCaptions _captions;

        [SetUp] public void SetUp() => _captions = new SoundCaptions();
        [TearDown] public void TearDown() => UiText.English = false;

        private HeardSound[] Shown => Enumerable.Range(0, _captions.Count).Select(row => _captions[row].Sound).ToArray();

        private void Run(float seconds, params (HeardSound Sound, int Owner)[] sounding)
        {
            for (float t = 0f; t < seconds; t += Frame)
            {
                foreach ((HeardSound sound, int owner) in sounding) _captions.Hear(sound, owner, Vector3.forward * owner);
                _captions.Update(Frame);
            }
        }

        [Test]
        public void AShortSoundStaysLongEnoughToBeRead()
        {
            Run(Frame, (HeardSound.HelmetDrop, 4));
            CollectionAssert.AreEqual(new[] { HeardSound.HelmetDrop }, Shown);
            Run(1.8f);
            Assert.AreEqual(1, _captions.Count);
            Run(0.3f);
            Assert.AreEqual(0, _captions.Count);
        }

        [Test]
        public void ALongOneGoesSoonAfterItHasEnded()
        {
            Run(10f, (HeardSound.KeoKeoMusic, 4));
            Assert.AreEqual(1, _captions.Count);
            Run(0.6f);
            Assert.AreEqual(1, _captions.Count);
            Run(0.4f);
            Assert.AreEqual(0, _captions.Count);
        }

        [Test]
        public void ItGoesWithWhoeverMakesIt()
        {
            _captions.Hear(HeardSound.GuardStep, 7, Vector3.zero);
            _captions.Update(Frame);
            _captions.Hear(HeardSound.GuardStep, 7, new Vector3(5f, 0f, 2f));
            _captions.Update(Frame);
            Assert.AreEqual(1, _captions.Count);
            Assert.AreEqual(new Vector3(5f, 0f, 2f), _captions[0].Place);
            _captions.Hear(HeardSound.GuardStep, 8, Vector3.zero);
            _captions.Update(Frame);
            Assert.AreEqual(2, _captions.Count, "Another one of them somewhere else.");
        }

        [Test]
        public void ABlowThatIsComingStandsFirst()
        {
            Run(1f, (HeardSound.KeoKeoMusic, 1), (HeardSound.HelmetBreath, 2), (HeardSound.MannequinStep, 3), (HeardSound.GuardStep, 4));
            Assert.AreEqual(SoundCaptions.Rows, _captions.Count);
            HeardSound[] before = Shown;
            Run(0.5f, (HeardSound.KeoKeoMusic, 1), (HeardSound.HelmetBreath, 2), (HeardSound.MannequinStep, 3), (HeardSound.GuardStep, 4));
            CollectionAssert.AreEqual(before, Shown, "They do not jump about.");
            Run(Frame, (HeardSound.KeoKeoMusic, 1), (HeardSound.HelmetBreath, 2), (HeardSound.MannequinStep, 3), (HeardSound.GuardStep, 4), (HeardSound.MannequinCrack, 3), (HeardSound.ShowmanWaveWindup, 9));
            CollectionAssert.AreEqual(new[] { HeardSound.ShowmanWaveWindup, HeardSound.MannequinCrack }, Shown.Take(2));
            Assert.IsTrue(SoundCaptions.Warns(Shown[0]) && !SoundCaptions.Warns(Shown[1]));
        }

        [Test]
        public void AFullListLosesWhatMattersLeast()
        {
            Run(Frame, Enumerable.Range(0, 40).Select(owner => (HeardSound.MannequinStep, owner)).ToArray());
            Run(Frame, (HeardSound.GuardWhistle, 99));
            Assert.AreEqual(HeardSound.GuardWhistle, Shown[0]);
            _captions.Hear(HeardSound.None, 1, Vector3.zero);
            Run(3f);
            Assert.AreEqual(0, _captions.Count);
        }

        [Test]
        public void EveryOneHasItsWordsInBothLanguagesAndTheyAreShort()
        {
            foreach (HeardSound sound in Enum.GetValues(typeof(HeardSound)))
                foreach (bool english in new[] { false, true })
                {
                    UiText.English = english;
                    string words = UiText.Heard(sound);
                    if (sound == HeardSound.None) Assert.AreEqual("", words);
                    else Assert.That(words.Length, Is.InRange(5, 38), sound + ": " + words);
                }
        }
    }
}
