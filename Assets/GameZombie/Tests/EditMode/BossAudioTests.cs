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
    /// <summary>What the ear knows about the fight. Needs no sound and no engine.</summary>
    public class BossLayerTests
    {
        private static GameplayEvent Event(GameplayEventType type, int stage = 0, uint tick = 1) =>
            new GameplayEvent { Type = type, Param = (byte)stage, Tick = tick, ActorId = -1, TargetId = -1 };

        private static string Layers(BossFight fight) =>
            string.Join(" ", Enumerable.Range(0, BossFight.Layers).Select(i => fight.Level(i).ToString(System.Globalization.CultureInfo.InvariantCulture)));

        [Test]
        public void EverySpeakerTakesOneLayerAndTheFloorGoesLast()
        {
            var fight = new BossFight();
            Assert.AreEqual("0 0 0", Layers(fight));
            fight.OnEvent(Event(GameplayEventType.BossArrived));
            Assert.AreEqual("1 1 1", Layers(fight));
            fight.OnEvent(Event(GameplayEventType.BossSpeakerBroken, 1));
            Assert.AreEqual("1 1 0", Layers(fight));
            fight.OnEvent(Event(GameplayEventType.BossSpeakerBroken, 2));
            Assert.AreEqual("1 0 0", Layers(fight));
            fight.OnEvent(Event(GameplayEventType.BossSpeakerBroken, 3));
            Assert.AreEqual("0 0 0", Layers(fight));
        }

        [Test]
        public void HearingItTwiceOrLateChangesNothing()
        {
            var fight = new BossFight();
            fight.OnEvent(Event(GameplayEventType.BossArrived));
            fight.OnEvent(Event(GameplayEventType.BossSpeakerBroken, 2));
            fight.OnEvent(Event(GameplayEventType.BossSpeakerBroken, 2));
            fight.OnEvent(Event(GameplayEventType.BossSpeakerBroken, 1));
            Assert.AreEqual("1 0 0", Layers(fight));
            fight.OnEvent(Event(GameplayEventType.BossKilled, 3));
            fight.OnEvent(Event(GameplayEventType.BossArrived));
            Assert.IsFalse(fight.On);
            Assert.AreEqual("0 0 0", Layers(fight));
        }

        [Test]
        public void WhoeverJoinsLateHearsTheLayersThatAreLeft()
        {
            var night = new Night { Now = { Phase = MatchPhase.Holdout }, Boss = { Act = BossAct.Roaming, Stage = 2 } };
            var fight = new BossFight();
            fight.Update(night);
            Assert.AreEqual("1 1 0", Layers(fight));
            night.Boss.Act = BossAct.Shorted;
            fight.Update(night);
            Assert.AreEqual("0.4 0.4 0", Layers(fight));
            night.Boss.Act = BossAct.Dying;
            fight.Update(night);
            Assert.IsFalse(fight.On);
            // Dead before they came: no tune at all.
            var later = new BossFight();
            later.Update(night);
            Assert.IsFalse(later.On);
        }

        [Test]
        public void AnEventOfTheBossIsHeardOnce()
        {
            var echo = new EventEcho();
            Assert.IsFalse(echo.Heard(Event(GameplayEventType.BossWave, 3, 100)));
            Assert.IsTrue(echo.Heard(Event(GameplayEventType.BossWave, 3, 100)));
            Assert.IsFalse(echo.Heard(Event(GameplayEventType.BossWave, 3, 118)), "The second wave of the last stage.");
            Assert.IsTrue(echo.Heard(Event(GameplayEventType.BossWave, 3, 100)), "Late as well.");
            GameplayEvent one = Event(GameplayEventType.SwitchThrown, 0, 200), other = one;
            (one.TargetId, other.TargetId) = (0, 1);
            Assert.IsFalse(echo.Heard(one));
            Assert.IsFalse(echo.Heard(other));
            GameplayEvent pellet = Event(GameplayEventType.BulletImpact);
            Assert.IsFalse(echo.Heard(pellet) || echo.Heard(pellet), "A shotgun hits a wall many times in one tick.");
        }
    }

    /// <summary>Voices are counted in the pool, as in <see cref="SpecialAudioTests"/>.</summary>
    public class BossAudioTests
    {
        private const float Frame = 1f / 30f;
        private const int Body = 9;

        private GameObject _root;
        private AudioLibrary _library;
        private AudioClip _clip;
        private Night _night;
        private AudioContext _audio;
        private BossAudio _boss;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("Boss audio test");
            _library = ScriptableObject.CreateInstance<AudioLibrary>();
            _clip = AudioClip.Create("Silence", 4800, 1, 48000, false);
            _library.SetCues(Enum.GetValues(typeof(AudioCue)).Cast<AudioCue>().Where(c => c != AudioCue.None).Select(c => new AudioCueDef
            {
                Cue = c, Clips = new[] { _clip }, Group = VoiceGroup.Free, MinDistance = 10f, MaxDistance = 90f, Volume = 1f, Priority = 50
            }).ToArray());
            _night = new Night();
            var mix = new AudioMix((int)DuckCause.Count);
            _audio = new AudioContext
            {
                Mix = mix, Pool = new AudioPool(_root.transform, _library, mix), View = _night, Listener = _root.transform, PlayerId = 0
            };
            _audio.Special = new SpecialAudio(_audio);
            _boss = new BossAudio(_audio);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_root);
            Object.DestroyImmediate(_library);
            Object.DestroyImmediate(_clip);
        }

        private int Playing(AudioCue cue) => _audio.Pool.Playing(cue);
        private static GameplayEvent Event(GameplayEventType type, int param = 0, int target = -1) =>
            new GameplayEvent { Type = type, Param = (byte)param, TargetId = target, ActorId = -1, Position = Vector3.forward * 5f };

        private void Arrive(BossAct act = BossAct.Roaming)
        {
            _night.Now.Phase = MatchPhase.Holdout;
            _night.Boss.Act = act;
            _night.Boss.Stage = 1;
            _night.Boss.Slot = Body;
            _night.Put(0, Body, SpecialKind.Showman, Vector3.forward * 20f);
        }

        [Test]
        public void EverySoundOfTheBossHasItsClips()
        {
            var built = AssetDatabase.LoadAssetAtPath<AudioLibrary>(AudioBuilder.Library);
            var expected = new (AudioCue Cue, int Clips, bool Loop)[]
            {
                (AudioCue.ShowmanStep, 3, false), (AudioCue.ShowmanWaveWindup, 1, false), (AudioCue.ShowmanWave, 2, false), (AudioCue.ShowmanShort, 1, false),
                (AudioCue.ShowmanSpeakerBreak, 3, false), (AudioCue.ShowmanDeath, 1, false), (AudioCue.GuardStep, 1, true), (AudioCue.GuardWhistle, 1, false),
                (AudioCue.GuardWhistleCut, 1, false), (AudioCue.CircleOn, 1, false), (AudioCue.CircleOff, 1, false), (AudioCue.CircleBurn, 1, false),
                (AudioCue.LidRing, 1, false), (AudioCue.UiMark, 1, false), (AudioCue.MusicBossFloor, 1, true), (AudioCue.MusicBossBrass, 1, true),
                (AudioCue.MusicBossTune, 1, true)
            };
            foreach (var (cue, clips, loop) in expected)
            {
                AudioCueDef def = built.Get(cue);
                Assert.AreEqual(clips, def.Clips.Count(c => c != null), cue.ToString());
                Assert.AreEqual(loop, def.Loop, cue.ToString());
            }
            int samples = built.Get(AudioCue.MusicBossFloor).Clips[0].samples;
            Assert.AreEqual(samples, built.Get(AudioCue.MusicBossBrass).Clips[0].samples);
            Assert.AreEqual(samples, built.Get(AudioCue.MusicBossTune).Clips[0].samples);
        }

        [Test]
        public void TheTuneTakesThePlaceOfTheMusicAndLosesItsLayers()
        {
            var music = new MusicDirector(_audio, _root.transform, _library);
            AudioSource Stem(AudioCue cue) => _root.GetComponentsInChildren<AudioSource>().Single(s => s.name == cue.ToString());
            void Play(float seconds)
            {
                for (float t = 0f; t < seconds; t += Frame)
                {
                    _audio.Fight.Update(_night);
                    music.Update(Frame);
                }
            }
            Play(3f);
            Assert.IsFalse(music.BossPlaying);
            Assert.Greater(Stem(AudioCue.MusicExplore).volume, 0f);
            Arrive();
            Play(1.2f);
            Assert.IsTrue(music.BossPlaying);
            Assert.AreEqual(0f, Stem(AudioCue.MusicExplore).volume);
            Assert.AreEqual(0f, Stem(AudioCue.MusicHoldout).volume);
            for (int broken = 0; broken < 3; broken++)
            {
                for (int layer = 0; layer < 3; layer++) Assert.AreEqual(layer < 3 - broken ? 1f : 0f, music.BossLevel(layer), broken + " broken, layer " + layer);
                _audio.Fight.OnEvent(Event(GameplayEventType.BossSpeakerBroken, broken + 1));
                Play(0.5f);
            }
            _audio.Fight.OnEvent(Event(GameplayEventType.BossKilled, 3));
            Play(0.5f);
            Assert.IsFalse(music.BossPlaying);
            _night.Now.Phase = MatchPhase.Boarding;
            _night.Boss.Act = BossAct.None;
            Play(3f);
            Assert.IsFalse(music.BossPlaying);
        }

        [Test]
        public void ALostMatchEndsTheTune()
        {
            var music = new MusicDirector(_audio, _root.transform, _library);
            Arrive();
            _audio.Fight.Update(_night);
            music.Update(Frame);
            Assert.IsTrue(music.BossPlaying);
            music.OnEvent(Event(GameplayEventType.MatchEnded, (int)MatchResult.Lost));
            for (int i = 0; i < 24; i++) music.Update(Frame);
            Assert.IsFalse(music.BossPlaying);
        }

        [Test]
        public void TwoWavesInARowEachHaveTheirWarning()
        {
            Arrive(BossAct.WaveWindup);
            _boss.OnEvent(Event(GameplayEventType.BossWaveWindup));
            _boss.Update();
            _boss.OnEvent(Event(GameplayEventType.BossWaveWindup));
            Assert.AreEqual(2, Playing(AudioCue.ShowmanWaveWindup));
            _boss.OnEvent(Event(GameplayEventType.BossWave));
            Assert.AreEqual(1, Playing(AudioCue.ShowmanWave));
            _boss.OnEvent(Event(GameplayEventType.BossShorted, 3));
            Assert.AreEqual(0, Playing(AudioCue.ShowmanWaveWindup), "A shorted boss sends no wave.");
        }

        [Test]
        public void TheShortEndsWithTheSpeakerOrTheBoss()
        {
            Arrive();
            // Over the network the event may be there before the state.
            _boss.OnEvent(Event(GameplayEventType.BossShorted, 1));
            _boss.Update();
            Assert.AreEqual(1, Playing(AudioCue.ShowmanShort));
            _night.Boss.Act = BossAct.Shorted;
            _boss.Update();
            _boss.OnEvent(Event(GameplayEventType.BossSpeakerBroken, 1));
            Assert.AreEqual(0, Playing(AudioCue.ShowmanShort));
            Assert.AreEqual(1, Playing(AudioCue.ShowmanSpeakerBreak));
            _boss.OnEvent(Event(GameplayEventType.BossShorted, 2));
            _boss.Update();
            _night.Boss.Act = BossAct.Roaming;
            _boss.Update();
            Assert.AreEqual(0, Playing(AudioCue.ShowmanShort), "He came to himself early.");
            _boss.OnEvent(Event(GameplayEventType.BossShorted, 3));
            _boss.OnEvent(Event(GameplayEventType.BossKilled, 3));
            Assert.AreEqual(0, Playing(AudioCue.ShowmanShort));
            Assert.AreEqual(1, Playing(AudioCue.ShowmanDeath));
        }

        [Test]
        public void HisCartIsHeardOnlyWhileHeWalks()
        {
            Arrive();
            for (int i = 0; i < 60; i++) _audio.Special.Update(Frame);
            Assert.AreEqual(0, Playing(AudioCue.ShowmanStep));
            for (int i = 0; i < 60; i++)
            {
                _night.Horde[Body].Position += Vector3.right * (2.8f * Frame);
                _audio.Special.Update(Frame);
            }
            // 5.6 m: the first after one metre, then one every two.
            Assert.That(Playing(AudioCue.ShowmanStep), Is.InRange(2, 3));
            Assert.AreEqual(0, Playing(AudioCue.MannequinStep));
        }

        [Test]
        public void ACircleTellsWhenItsPowerGoes()
        {
            _boss.OnEvent(Event(GameplayEventType.SwitchThrown, 0, 1));
            Assert.AreEqual(1, Playing(AudioCue.CircleOn));
            _night.Circles[1].Mode = CircleMode.Powered;
            _boss.Update();
            _night.Circles[1].Mode = CircleMode.Cooling;
            _boss.Update();
            _boss.Update();
            Assert.AreEqual(1, Playing(AudioCue.CircleOff));
            _night.Circles[2].Mode = CircleMode.Powered;
            _boss.Update();
            _night.Circles[2].Mode = CircleMode.Burnt;
            _boss.Update();
            _boss.OnEvent(Event(GameplayEventType.SwitchBurnt, 0, 2));
            Assert.AreEqual(1, Playing(AudioCue.CircleOff), "A burnt one has its own sound.");
            Assert.AreEqual(1, Playing(AudioCue.CircleBurn));
        }

        [Test]
        public void TheGuardIsHeardWalkingAndNotStanding()
        {
            _night.Put(0, 4, SpecialKind.Guard, Vector3.forward * 20f, SpecialPhase.Patrol);
            for (int i = 0; i < 10; i++) _audio.Special.Update(Frame);
            Assert.AreEqual(0, Playing(AudioCue.GuardStep));
            for (int i = 0; i < 30; i++)
            {
                _night.Horde[4].Position += Vector3.right * (1.4f * Frame);
                _audio.Special.Update(Frame);
            }
            Assert.AreEqual(1, Playing(AudioCue.GuardStep));
            for (int i = 0; i < 20; i++) _audio.Special.Update(Frame);
            Assert.AreEqual(0, Playing(AudioCue.GuardStep));
        }

        [Test]
        public void APushCutsTheWhistleOnce()
        {
            SpecialAudio special = _audio.Special;
            _night.Put(0, 4, SpecialKind.Guard, Vector3.forward * 20f, SpecialPhase.Alerted);
            special.OnEvent(Event(GameplayEventType.GuardWhistleStarted, 0, 4));
            Assert.AreEqual(1, Playing(AudioCue.GuardWhistle));
            special.OnEvent(Event(GameplayEventType.GuardWhistleEnded, 1, 4));
            special.OnEvent(Event(GameplayEventType.GuardWhistleEnded, 1, 4));
            special.OnEvent(Event(GameplayEventType.SpecialKilled, (int)SpecialKind.Guard, 4));
            Assert.AreEqual(0, Playing(AudioCue.GuardWhistle));
            Assert.AreEqual(1, Playing(AudioCue.GuardWhistleCut));
            special.OnEvent(Event(GameplayEventType.GuardWhistleStarted, 0, 4));
            special.OnEvent(Event(GameplayEventType.GuardWhistleEnded, 0, 4));
            special.OnEvent(Event(GameplayEventType.SpecialKilled, (int)SpecialKind.Guard, 4));
            Assert.AreEqual(1, Playing(AudioCue.GuardWhistleCut), "He had blown it to the end.");
        }

        [Test]
        public void MarksOfOthersAreHeardWhenTheyAreCalled()
        {
            var survivors = new SurvivorAudio(_audio);
            GameplayEvent mark = Event(GameplayEventType.MarkPlaced, (int)MarkKind.Zombie, 4);
            mark.ActorId = 2;
            survivors.OnEvent(mark);
            Assert.AreEqual(0, Playing(AudioCue.UiMark));
            mark.Param2 = 1;
            survivors.OnEvent(mark);
            Assert.AreEqual(1, Playing(AudioCue.UiMark));
            mark.ActorId = 0;
            mark.Param2 = 0;
            survivors.OnEvent(mark);
            Assert.AreEqual(2, Playing(AudioCue.UiMark));
        }

        [Test]
        public void TheBusWaitsForTheEndOfTheBoss()
        {
            var world = new WorldAudio(_audio);
            _night.Level.Route = new[] { new RouteNode() };
            Arrive();
            _audio.Fight.Update(_night);
            for (int i = 0; i < 90; i++) world.Update(Frame);
            Assert.AreEqual(0, Playing(AudioCue.BusArrive) + Playing(AudioCue.Siren));
            _audio.Fight.OnEvent(Event(GameplayEventType.BossKilled, 3));
            _night.Boss.Act = BossAct.Dying;
            _night.Boss.ActLeft = 7f;
            world.Update(Frame);
            Assert.AreEqual(0, Playing(AudioCue.BusArrive), "Its clip is shorter than the end of the boss.");
            _night.Boss.ActLeft = 5.3f;
            world.Update(Frame);
            world.Update(Frame);
            Assert.AreEqual(1, Playing(AudioCue.BusArrive));
        }
    }
}
