using System;
using System.Linq;
using GameZombie.Client;
using GameZombie.Editor;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GameZombie.Tests
{
    /// <summary>
    /// The special zombies are heard for what they are. Voices are counted in the pool itself; it is never updated here,
    /// because nothing really plays without a sound device.
    /// </summary>
    public class SpecialAudioTests
    {
        private const float Frame = 1f / 30f;

        private GameObject _root;
        private AudioLibrary _library;
        private AudioClip _clip;
        private Night _night;
        private AudioContext _audio;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("Special audio test");
            _library = ScriptableObject.CreateInstance<AudioLibrary>();
            _clip = AudioClip.Create("Silence", 4800, 1, 48000, false);
            _library.SetCues(Enum.GetValues(typeof(AudioCue)).Cast<AudioCue>().Where(c => c != AudioCue.None).Select(c => new AudioCueDef
            {
                Cue = c, Clips = new[] { _clip }, Group = c == AudioCue.HelmetHit ? VoiceGroup.Impacts : VoiceGroup.Free, MinDistance = 10f, MaxDistance = 70f, Volume = 1f, Priority = 50
            }).ToArray());
            _night = new Night();
            var mix = new AudioMix((int)DuckCause.Count);
            _audio = new AudioContext
            {
                Mix = mix, Pool = new AudioPool(_root.transform, _library, mix), View = _night, Listener = _root.transform, PlayerId = 0
            };
            _audio.Special = new SpecialAudio(_audio);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_root);
            Object.DestroyImmediate(_library);
            Object.DestroyImmediate(_clip);
        }

        private int Playing(AudioCue cue) => _audio.Pool.Playing(cue);
        private void Hear(int frames = 1) { for (int i = 0; i < frames; i++) _audio.Special.Update(Frame); }
        private static GameplayEvent Event(GameplayEventType type, SpecialKind kind, int slot, int actor = 1) =>
            new GameplayEvent { Type = type, Param = (byte)kind, TargetId = slot, ActorId = actor, Position = Vector3.forward * 5f };

        /// <summary>A caption belongs to the sound of the same name, so a new sound without one is silence for whoever cannot hear.</summary>
        [Test]
        public void EverySoundOfASpecialAndOfTheBossHasItsCaption()
        {
            // These only tell the shooter that he has hit something, and he sees that.
            string[] answers = { "HelmetHit", "BasketHit", "PorterHit", "CableFizzle", "CableJump", "CableShocked" };
            string[] families = { "Helmet", "KeoKeo", "Mannequin", "Guard", "Showman", "Cable", "Porter", "Basket" };
            AudioCue[] theirs = Enum.GetValues(typeof(AudioCue)).Cast<AudioCue>().Where(cue => families.Any(cue.ToString().StartsWith) && !answers.Contains(cue.ToString())).ToArray();
            Assert.GreaterOrEqual(theirs.Length, 16);
            CollectionAssert.IsEmpty(theirs.Where(cue => AudioPool.CaptionOf(cue) == HeardSound.None));
            Assert.AreEqual(HeardSound.None, AudioPool.CaptionOf(AudioCue.RifleFire));
        }

        [Test]
        public void WhatSoundsNearTheListenerIsTold()
        {
            var captions = new SoundCaptions();
            _audio.Pool.PlayAt(AudioCue.GuardStep, new Vector3(0f, 0f, 20f), owner: 7);
            _audio.Pool.PlayAt(AudioCue.GuardWhistle, new Vector3(0f, 0f, 75f), owner: 7);
            _audio.Pool.PlayAt(AudioCue.ZombieIdle, new Vector3(0f, 0f, 2f), owner: 8);
            _audio.Pool.Play2D(AudioCue.HelmetDrop);
            _audio.Pool.Tell(captions, Vector3.zero);
            captions.Update(Frame);
            Assert.AreEqual(1, captions.Count, "Not what is too far away, an ordinary zombie, or a sound from nowhere.");
            Assert.AreEqual((HeardSound.GuardStep, 7, new Vector3(0f, 0f, 20f)), (captions[0].Sound, captions[0].Owner, captions[0].Place));
        }

        [Test]
        public void EverySpecialSoundHasItsClips()
        {
            var built = AssetDatabase.LoadAssetAtPath<AudioLibrary>(AudioBuilder.Library);
            var expected = new (AudioCue Cue, int Clips, bool Loop)[]
            {
                (AudioCue.HelmetBreath, 1, true), (AudioCue.HelmetHit, 3, false), (AudioCue.HelmetDrop, 1, false), (AudioCue.KeoKeoMusic, 1, true),
                (AudioCue.KeoKeoScreech, 1, false), (AudioCue.KeoKeoSpeakerDie, 1, false), (AudioCue.MannequinStep, 4, false),
                (AudioCue.MannequinCrack, 2, false), (AudioCue.MannequinWindup, 1, false), (AudioCue.Whistle, 3, false), (AudioCue.CardLocker, 1, false),
                (AudioCue.CardDeal, 1, false), (AudioCue.CardPick, 1, false), (AudioCue.CardTeam, 1, false),
                (AudioCue.CableHum, 1, true), (AudioCue.CableCharge, 1, false), (AudioCue.CableFizzle, 1, false), (AudioCue.CableShock, 2, false),
                (AudioCue.CableJump, 3, false), (AudioCue.CableShocked, 2, false), (AudioCue.CableDying, 1, false), (AudioCue.CableBurst, 2, false),
                (AudioCue.PorterStep, 4, false), (AudioCue.PorterWindup, 1, false), (AudioCue.PorterSweep, 2, false), (AudioCue.PorterHit, 2, false),
                (AudioCue.BasketHit, 3, false), (AudioCue.BasketBreak, 3, false)
            };
            Assert.AreEqual(28, expected.Length);
            foreach (var (cue, clips, loop) in expected)
            {
                AudioCueDef def = built.Get(cue);
                Assert.AreEqual(clips, def.Clips.Count(c => c != null), cue.ToString());
                Assert.AreEqual(loop, def.Loop, cue.ToString());
            }
        }

        [Test]
        public void NewSoundsStandAtTheEndOfTheList()
        {
            Assert.AreEqual((int)AudioCue.UiTick + 1, (int)AudioCue.HelmetBreath);
            Assert.AreEqual((int)AudioCue.HelmetBreath + 13, (int)AudioCue.CardTeam);
            Assert.AreEqual((int)AudioCue.CardTeam + 1, (int)AudioCue.ShowmanStep);
            Assert.AreEqual((int)AudioCue.MusicBossTune + 1, (int)AudioCue.FootstepTile);
            Assert.AreEqual((int)AudioCue.MacheteHit + 1, (int)AudioCue.CableHum);
            Assert.AreEqual((int)AudioCue.CableHum + 13, (int)AudioCue.BasketBreak);
            Assert.AreEqual((int)AudioCue.LureMusic + 44, (int)AudioCue.PickupSilencer);
            Assert.AreEqual((int)AudioCue.PickupSilencer + 4, (int)AudioCue.KaraokeMusic);
            Assert.AreEqual((int)AudioCue.KaraokeMusic, Enum.GetValues(typeof(AudioCue)).Cast<AudioCue>().Max(c => (int)c));
        }

        [Test]
        public void OnlyTheTwoNearestHelmetsBreathe()
        {
            for (int i = 0; i < 4; i++) _night.Put(i, 10 + i, SpecialKind.Helmet, Vector3.forward * (10f + 10f * i));
            Hear(3);
            Assert.AreEqual(SpecialAudio.Breaths, Playing(AudioCue.HelmetBreath));
            // The nearest loses its helmet: it falls silent at once and the third one takes over.
            _night.Places[0].Phase = SpecialPhase.Broken;
            _night.Put(1, 11, SpecialKind.Helmet, Vector3.forward * 200f);
            Hear();
            Assert.AreEqual(2, Playing(AudioCue.HelmetBreath));
            for (int i = 0; i < 4; i++) _night.Places[i].Phase = SpecialPhase.Broken;
            Hear();
            Assert.AreEqual(0, Playing(AudioCue.HelmetBreath));
        }

        /// <summary>D4: what is forty metres away sounds as it does at twenty without the card.</summary>
        [Test]
        public void WithTheAlarmBellSpecialZombiesAreHeardTwiceAsFar()
        {
            _night.Put(0, 7, SpecialKind.Helmet, Vector3.forward * 100f);
            Hear(2);
            Assert.AreEqual((0, 70f), (Playing(AudioCue.HelmetBreath), _audio.Pool.Reach(AudioCue.HelmetBreath)));
            _night.TeamCards.Owned = CardOffers.Bit(CardId.D4);
            Hear(2);
            Assert.AreEqual((1, 140f, 70f), (Playing(AudioCue.HelmetBreath), _audio.Pool.Reach(AudioCue.HelmetBreath), _audio.Pool.Reach(AudioCue.HelmetDrop)));
        }

        [Test]
        public void TheTunePlaysUntilTheSpeakerBreaks()
        {
            Hear();
            Assert.AreEqual(0, Playing(AudioCue.KeoKeoMusic));
            _night.Put(0, 7, SpecialKind.Speaker, Vector3.forward * 30f);
            Hear(5);
            Assert.AreEqual(1, Playing(AudioCue.KeoKeoMusic), "One tune, not one per frame.");
            _audio.Special.OnEvent(Event(GameplayEventType.SpecialPartBroken, SpecialKind.Speaker, 7));
            Assert.AreEqual(0, Playing(AudioCue.KeoKeoMusic));
            Assert.AreEqual(1, Playing(AudioCue.KeoKeoScreech));
            _night.Places[0].Phase = SpecialPhase.Broken;
            Hear(5);
            Assert.AreEqual(0, Playing(AudioCue.KeoKeoMusic));
            _audio.UpdateDelayed(1.1f);
            Assert.AreEqual(1, Playing(AudioCue.KeoKeoSpeakerDie));
            // The body dies later: the broken speaker has nothing left to say.
            _audio.Special.OnEvent(Event(GameplayEventType.SpecialKilled, SpecialKind.Speaker, 7));
            Assert.AreEqual(1, Playing(AudioCue.KeoKeoSpeakerDie));
        }

        [Test]
        public void KilledWithItsSpeakerWholeTheTuneRunsDown()
        {
            _night.Put(0, 7, SpecialKind.Speaker, Vector3.forward * 30f);
            Hear();
            // The kill is told when the zombie has already left the view.
            _night.Places[0] = default;
            _night.Horde[7].Mode = ZombieMode.Inactive;
            _audio.Special.OnEvent(Event(GameplayEventType.SpecialKilled, SpecialKind.Speaker, 7));
            Hear();
            Assert.AreEqual(1, Playing(AudioCue.KeoKeoSpeakerDie));
            Assert.AreEqual(0, Playing(AudioCue.KeoKeoMusic));
            Assert.AreEqual(0, Playing(AudioCue.KeoKeoScreech));
        }

        [Test]
        public void AMannequinClattersOnlyWhenItReallyMoves()
        {
            _night.Put(0, 3, SpecialKind.Mannequin, Vector3.forward * 10f, SpecialPhase.Dormant);
            _night.Horde[3].Speed = 5.2f;
            Hear(60);
            Assert.AreEqual(0, Playing(AudioCue.MannequinStep), "A speed alone is no movement.");
            for (int i = 0; i < 60; i++)
            {
                _night.Horde[3].Position += Vector3.right * (5.2f * Frame);
                Hear();
            }
            // 10.4 m: the first after one metre, then one every stride.
            Assert.That(Playing(AudioCue.MannequinStep), Is.InRange(4, 5));
            int before = Playing(AudioCue.MannequinStep);
            Hear(60);
            Assert.AreEqual(before, Playing(AudioCue.MannequinStep));
        }

        [Test]
        public void TheWarningBreaksOffWithTheAttack()
        {
            _night.Put(0, 3, SpecialKind.Mannequin, Vector3.forward * 2f, SpecialPhase.Windup);
            _audio.Special.OnEvent(Event(GameplayEventType.SpecialWindup, SpecialKind.Mannequin, 3, 0));
            Hear(3);
            Assert.AreEqual(1, Playing(AudioCue.MannequinWindup));
            _night.Places[0].Phase = SpecialPhase.Cracked;
            Hear();
            Assert.AreEqual(0, Playing(AudioCue.MannequinWindup));
        }

        /// <summary>The picture of a windup, with what is left of it.</summary>
        private void Show(SpecialPhase phase, float left = 0f)
        {
            _night.Places[0].Phase = phase;
            _night.Places[0].PhaseLeft = left;
            Hear();
        }

        private void Charge(float seconds = 1.2f, byte last = 0)
        {
            GameplayEvent e = Event(GameplayEventType.SpecialWindup, SpecialKind.Cable, 4);
            e.Value = seconds;
            e.Param2 = last;
            _audio.Special.OnEvent(e);
        }

        [Test]
        public void ChargingIsHeardToTheEndWhenNobodyPushes()
        {
            _night.Put(0, 4, SpecialKind.Cable, Vector3.forward * 6f);
            Hear();
            Assert.AreEqual(1, Playing(AudioCue.CableHum));
            // A client hears it before it sees it.
            Charge();
            Hear(4);
            Assert.AreEqual(1, Playing(AudioCue.CableCharge));
            for (float left = 1.2f; left > 0f; left -= Frame) Show(SpecialPhase.Windup, left);
            Show(SpecialPhase.Active);
            Assert.AreEqual(1, Playing(AudioCue.CableCharge), "It ends with the discharge, by itself.");
            Assert.AreEqual(0, Playing(AudioCue.CableFizzle));
        }

        [TestCase(false, 0)]
        [TestCase(true, 0)]
        [TestCase(true, 2)]
        public void WhoeverRanInTimeHearsTheCurrentGo(bool strikes, int framesLate)
        {
            _night.Put(0, 4, SpecialKind.Cable, Vector3.forward * 6f);
            Charge();
            for (float left = 1.2f; left > 0f; left -= Frame) Show(SpecialPhase.Windup, left);
            _night.Places[0].Phase = SpecialPhase.Active;
            _night.Places[0].PhaseLeft = 0f;
            Hear(framesLate);
            if (strikes) _audio.Special.OnEvent(new GameplayEvent { Type = GameplayEventType.ShockArc, TargetId = 4, ActorId = 1 });
            Hear(10);
            Assert.AreEqual(strikes ? 0 : 1, Playing(AudioCue.CableFizzle), "Told once, and only when there was no arc.");
            Assert.AreEqual(strikes ? 1 : 0, Playing(AudioCue.CableShock));
        }

        [TestCase(1.0f)]
        [TestCase(0.6f)]
        [TestCase(0.2f)]
        public void APushTakesTheCurrentAway(float left)
        {
            _night.Put(0, 4, SpecialKind.Cable, Vector3.forward * 6f);
            Charge();
            for (float now = 1.2f; now >= left; now -= Frame) Show(SpecialPhase.Windup, now);
            Show(SpecialPhase.Active);
            Assert.AreEqual(0, Playing(AudioCue.CableCharge), "Cut off in the same frame.");
            Assert.AreEqual(1, Playing(AudioCue.CableFizzle));
            Hear(5);
            Assert.AreEqual(1, Playing(AudioCue.CableFizzle), "Told once.");
            Assert.AreEqual(1, Playing(AudioCue.CableHum), "It is alive and will try again.");
        }

        [Test]
        public void TheLastSpasmReplacesHumAndCharge()
        {
            _night.Put(0, 4, SpecialKind.Cable, Vector3.forward * 6f);
            Charge();
            Show(SpecialPhase.Windup, 0.9f);
            Charge(0.6f, 1);
            // The picture still shows it charging for a moment.
            Show(SpecialPhase.Windup, 0.8f);
            Show(SpecialPhase.Windup, 0.7f);
            Assert.AreEqual(0, Playing(AudioCue.CableHum) + Playing(AudioCue.CableCharge) + Playing(AudioCue.CableFizzle));
            Show(SpecialPhase.Dying, 0.6f);
            Assert.AreEqual(0, Playing(AudioCue.CableHum) + Playing(AudioCue.CableCharge) + Playing(AudioCue.CableFizzle));
            Assert.AreEqual(1, Playing(AudioCue.CableDying));
            _audio.Special.OnEvent(new GameplayEvent { Type = GameplayEventType.ShockBurst, TargetId = 4, Value = 3f });
            _audio.Special.OnEvent(new GameplayEvent { Type = GameplayEventType.ShockArc, TargetId = 4, ActorId = 1 });
            _audio.UpdateDelayed(0.3f);
            Assert.AreEqual(1, Playing(AudioCue.CableBurst));
            Assert.AreEqual(0, Playing(AudioCue.CableShock), "The burst is the discharge.");
            Assert.AreEqual(1, Playing(AudioCue.CableJump));
            // The next one in the same slot hums again.
            _night.Put(0, 4, SpecialKind.Cable, Vector3.forward * 6f);
            _night.Places[0].Generation = 2;
            Hear();
            Assert.AreEqual(1, Playing(AudioCue.CableHum));
        }

        [Test]
        public void AChainIsOneDischargeAndACrackForEveryLink()
        {
            _night.Put(0, 4, SpecialKind.Cable, Vector3.forward * 6f);
            Hear();
            for (byte link = 0; link < 4; link++)
                _audio.Special.OnEvent(new GameplayEvent { Type = GameplayEventType.ShockArc, TargetId = 4, ActorId = 3 - link, Param = link, Direction = Vector3.right * 2f });
            Assert.AreEqual(1, Playing(AudioCue.CableShock));
            Assert.AreEqual(1, Playing(AudioCue.CableShocked), "Only the player feels it.");
            Assert.AreEqual(0, Playing(AudioCue.CableJump));
            // They follow each other instead of adding up.
            for (int link = 1; link < 4; link++)
            {
                _audio.UpdateDelayed(0.051f);
                Assert.AreEqual(link, Playing(AudioCue.CableJump));
            }
        }

        [Test]
        public void OnlyTheTwoNearestCablesHum()
        {
            for (int i = 0; i < 3; i++) _night.Put(i, 4 + i, SpecialKind.Cable, Vector3.forward * (8f + 6f * i));
            Hear(3);
            Assert.AreEqual(SpecialAudio.Hums, Playing(AudioCue.CableHum));
        }

        [Test]
        public void ThePoleCreaksUntilBothBasketsAreGone()
        {
            _night.Put(0, 6, SpecialKind.Porter, Vector3.forward * 8f);
            void Go(int frames)
            {
                for (int i = 0; i < frames; i++)
                {
                    _night.Horde[6].Position += Vector3.right * (2.6f * Frame);
                    Hear();
                }
            }
            Hear(30);
            Assert.AreEqual(0, Playing(AudioCue.PorterStep));
            Go(60);
            // 5.2 m: two creaks a second.
            Assert.That(Playing(AudioCue.PorterStep), Is.InRange(3, 4));
            int before = Playing(AudioCue.PorterStep);
            _audio.Special.OnEvent(Event(GameplayEventType.SpecialPartBroken, SpecialKind.Porter, 6));
            Assert.AreEqual(1, Playing(AudioCue.BasketBreak));
            Go(30);
            Assert.Greater(Playing(AudioCue.PorterStep), before, "One basket still hangs.");
            before = Playing(AudioCue.PorterStep);
            _night.Places[0].Phase = SpecialPhase.Broken;
            Go(60);
            Assert.AreEqual(before, Playing(AudioCue.PorterStep));
        }

        [Test]
        public void WithoutBasketsHeDoesNotSwing()
        {
            _night.Put(0, 6, SpecialKind.Porter, Vector3.forward * 2f);
            _audio.Special.OnEvent(Event(GameplayEventType.SpecialWindup, SpecialKind.Porter, 6, 3));
            Show(SpecialPhase.Windup, 0.5f);
            Assert.AreEqual(1, Playing(AudioCue.PorterWindup));
            Show(SpecialPhase.Broken);
            Assert.AreEqual(0, Playing(AudioCue.PorterWindup) + Playing(AudioCue.CableFizzle));
        }

        [Test]
        public void ABasketIsNoFleshAndNoMetal()
        {
            var combat = new CombatAudio(_audio);
            _night.Put(0, 6, SpecialKind.Porter, Vector3.forward * 8f);
            Hear();
            combat.OnEvent(new GameplayEvent { Type = GameplayEventType.ZombieHit, ActorId = 1, TargetId = 6, Param = (byte)HitZone.Part });
            combat.OnEvent(Event(GameplayEventType.SpecialPartHit, SpecialKind.Porter, 6));
            combat.Update();
            Assert.AreEqual(1, Playing(AudioCue.BasketHit));
            Assert.AreEqual(0, Playing(AudioCue.ImpactFlesh) + Playing(AudioCue.ImpactMetal));
        }

        [Test]
        public void ThrownOneIsHitAndLandsOnce()
        {
            _audio.Feel = new GameFeelConfig();
            var survivors = new SurvivorAudio(_audio);
            survivors.OnEvent(new GameplayEvent { Type = GameplayEventType.SurvivorThrown, ActorId = 2, TargetId = 6, Direction = Vector3.right, Value = 3f });
            Assert.AreEqual(1, Playing(AudioCue.PorterHit));
            survivors.Update(0.2f);
            Assert.AreEqual(0, Playing(AudioCue.Land));
            survivors.Update(0.2f);
            survivors.Update(0.2f);
            Assert.AreEqual(1, Playing(AudioCue.Land));
        }

        [Test]
        public void SpecialsAreNoCrowdAndDoNotGroan()
        {
            var zombies = new ZombieAudio(_audio);
            for (int i = 0; i < 8; i++) _night.Put(i, i, (SpecialKind)(1 + i % 3), Vector3.forward * (4f + i));
            Hear();
            for (int i = 0; i < 600; i++) zombies.Update(Frame);
            Assert.AreEqual(0, zombies.CrowdCount);
            Assert.AreEqual(0, Playing(AudioCue.ZombieIdle));
            foreach (GameplayEventType type in new[] { GameplayEventType.ZombieAlerted, GameplayEventType.ZombieHit })
                for (int i = 0; i < 40; i++) zombies.OnEvent(Event(type, SpecialKind.None, i % 8));
            Assert.AreEqual(0, Playing(AudioCue.ZombieAlert) + Playing(AudioCue.ZombiePain));
            for (int i = 20; i < 32; i++) _night.Put(i, Vector3.forward * 12f);
            for (int i = 0; i < 600; i++) zombies.Update(Frame);
            Assert.AreEqual(12, zombies.CrowdCount, "The ordinary ones still count.");
            Assert.Greater(Playing(AudioCue.ZombieIdle), 0);
        }

        [Test]
        public void AHelmetRingsUntilItIsGone()
        {
            var combat = new CombatAudio(_audio);
            _night.Put(0, 5, SpecialKind.Helmet, Vector3.forward * 8f);
            Hear();
            var head = new GameplayEvent { Type = GameplayEventType.ZombieHit, ActorId = 0, TargetId = 5, Param = (byte)HitZone.Head };
            combat.OnEvent(head);
            combat.OnEvent(Event(GameplayEventType.SpecialPartHit, SpecialKind.Helmet, 5, 0));
            combat.Update();
            Assert.AreEqual(1, Playing(AudioCue.HelmetHit));
            Assert.AreEqual(0, Playing(AudioCue.ImpactHead) + Playing(AudioCue.HitHead));
            _night.Places[0].Phase = SpecialPhase.Broken;
            Hear();
            combat.OnEvent(head);
            combat.Update();
            Assert.AreEqual(1, Playing(AudioCue.ImpactHead));
            Assert.AreEqual(1, Playing(AudioCue.HitHead));
        }

        [Test]
        public void CardsAreDealtOnceForEachOffer()
        {
            var cards = new CardAudio(_audio);
            cards.Update(Frame);
            Assert.AreEqual(0, Playing(AudioCue.CardDeal));
            _night.Hands[0].Offer.Number = 1;
            _night.TeamCards.Offer.Number = 1;
            cards.Update(Frame);
            cards.Update(Frame);
            Assert.AreEqual(1, Playing(AudioCue.CardDeal), "Both offers of a cabinet with one sound.");
            _night.Hands[3].Offer.Number = 1;
            cards.OnEvent(new GameplayEvent { Type = GameplayEventType.CardTaken, ActorId = 3 });
            cards.Update(Frame);
            Assert.AreEqual(0, Playing(AudioCue.CardPick), "Cards of others are silent.");
            cards.OnEvent(new GameplayEvent { Type = GameplayEventType.CardTaken, ActorId = 0 });
            _night.Hands[0].Offer.Number = 2;
            cards.Update(Frame);
            Assert.AreEqual(1, Playing(AudioCue.CardPick));
            Assert.AreEqual(1, Playing(AudioCue.CardDeal));
            _audio.UpdateDelayed(0.4f);
            Assert.AreEqual(2, Playing(AudioCue.CardDeal), "The next offer waits for the pick.");
            cards.OnEvent(new GameplayEvent { Type = GameplayEventType.TeamCardTaken, ActorId = -1 });
            Assert.AreEqual(1, Playing(AudioCue.CardTeam));
        }

        [Test]
        public void OwnWhistleHasNoDirection()
        {
            var survivors = new SurvivorAudio(_audio);
            survivors.OnEvent(new GameplayEvent { Type = GameplayEventType.WhistleBlown, ActorId = 0 });
            survivors.OnEvent(new GameplayEvent { Type = GameplayEventType.WhistleBlown, ActorId = 2 });
            float[] blends = _root.GetComponentsInChildren<AudioSource>().Where(s => s.clip != null).Select(s => s.spatialBlend).OrderBy(b => b).ToArray();
            CollectionAssert.AreEqual(new[] { 0f, 1f }, blends);
        }
    }
}
