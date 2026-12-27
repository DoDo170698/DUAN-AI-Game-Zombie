using System;
using System.IO;
using GameZombie.Client;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace GameZombie.Tests
{
    /// <summary>From the microphone to the command: the meter, broken devices, privacy, the settings and the option for testers.</summary>
    public class MicrophoneTests
    {
        private const int Usual = 30;
        private const float Frame = 1f / 60f;

        /// <summary>A device made of numbers. <see cref="Play"/> lets time pass for it.</summary>
        private sealed class FakeMicrophone : IMicrophone
        {
            public string[] Names { get; set; } = { "Headset", "Webcam" };
            public bool Refuses, Stuck, Muted;
            public int Opened, Closed;
            public string Current;
            public float Amplitude;
            private readonly float[] _ring = new float[16000];
            private double _time;

            public bool IsOpen { get; private set; }
            /// <summary>Unity has taken the clip away.</summary>
            public bool Gone;
            public int Length => Gone ? 0 : _ring.Length;
            public int Position { get; private set; }

            public bool Open(string name)
            {
                Opened++;
                Gone = false;
                Current = name;
                Position = 0;
                IsOpen = !Refuses;
                return IsOpen;
            }

            public void Close()
            {
                if (IsOpen) Closed++;
                IsOpen = false;
            }

            public void Play(float dt)
            {
                if (!IsOpen || Stuck) return;
                for (int i = 0; i < Mathf.RoundToInt(dt * 16000f); i++, _time += 1.0 / 16000.0)
                {
                    _ring[Position] = Muted ? 0f : Amplitude * (float)Math.Sin(2.0 * Math.PI * 200.0 * _time) + 1e-5f;
                    Position = (Position + 1) % _ring.Length;
                }
            }

            public void Read(float[] block, int from)
            {
                if (!IsOpen) throw new InvalidOperationException("A closed device must not be read.");
                Array.Copy(_ring, from, block, 0, block.Length);
            }
        }

        private static float Amplitude(float db) => Mathf.Pow(10f, db / 20f);

        private static void Hear(LoudnessMeter meter, float db, float seconds, bool ignore = false, float constant = 0f)
        {
            var block = new float[LoudnessMeter.BlockSize];
            for (int i = 0; i < Mathf.RoundToInt(seconds * 50f); i++)
            {
                for (int s = 0; s < block.Length; s++) block[s] = Amplitude(db) * Mathf.Sin(2f * Mathf.PI * 200f * s / LoudnessMeter.SampleRate) + constant;
                meter.Add(block, ignore);
            }
        }

        private static LoudnessMeter QuietRoom()
        {
            var meter = new LoudnessMeter();
            Hear(meter, -80f, 2f);
            return meter;
        }

        private static VoiceLoudness Step(byte level) => VoiceScale.Step(new SurvivorConfig(), level);

        // The meter ----------------------------------------------------------------------------------

        [TestCase(-100f, VoiceLoudness.Silent, 0, 0)]
        [TestCase(-40f, VoiceLoudness.Whisper, 50, 60)]
        [TestCase(-20f, VoiceLoudness.Talk, 165, 180)]
        [TestCase(-6f, VoiceLoudness.Shout, 254, 255)]
        public void ASineOfKnownLoudnessGivesTheAgreedStep(float db, VoiceLoudness step, int from, int to)
        {
            LoudnessMeter meter = QuietRoom();
            Hear(meter, db, 0.2f);
            byte level = meter.Level(Usual);
            Assert.That((int)level, Is.InRange(from, to));
            Assert.AreEqual(step, Step(level));
            Assert.AreEqual(Mathf.Clamp01((db + 70f) / 70f), meter.Position, 0.01f);
        }

        [Test]
        public void LouderIsNeverLessAndTheScaleUsesEveryStep()
        {
            byte last = 0;
            for (float db = -60f; db <= 0f; db += 1f)
            {
                LoudnessMeter meter = QuietRoom();
                Hear(meter, db, 0.1f);
                byte level = meter.Level(Usual);
                Assert.GreaterOrEqual(level, last, db + " dB");
                last = level;
            }
            Assert.AreEqual(255, last);
        }

        [Test]
        public void TheThresholdDecidesWhatIsSilence()
        {
            LoudnessMeter meter = QuietRoom();
            Hear(meter, -40f, 0.2f);
            Assert.Greater(meter.Level(0), meter.Level(Usual));
            Assert.Greater(meter.Level(40), 0);
            Assert.AreEqual(0, meter.Level(45), "-38.5 dB");
            Hear(meter, 0f, 0.2f);
            for (int threshold = 0; threshold <= 80; threshold += 5) Assert.AreEqual(255, meter.Level(threshold), threshold.ToString());
            Assert.Greater(meter.Level(95), 0, "Even a very high threshold lets something through.");
        }

        [Test]
        public void ItRisesWithinTwoBlocksAndFallsSlowly()
        {
            LoudnessMeter meter = QuietRoom();
            Hear(meter, -20f, 0.02f);
            Assert.AreEqual(0, meter.Level(Usual), "One loud block alone is a click.");
            Hear(meter, -20f, 0.02f);
            byte talking = meter.Level(Usual);
            Assert.Greater(talking, 160);
            Hear(meter, -80f, 0.04f);
            byte gap = meter.Level(Usual);
            Assert.Less(gap, talking);
            Assert.AreEqual(VoiceLoudness.Talk, Step(gap), "The gap between two syllables is not silence.");
            Hear(meter, -80f, 0.2f);
            Assert.AreEqual(0, meter.Level(Usual), "But the end of a sentence is.");
        }

        [Test]
        public void SteadyNoiseBecomesSilenceAndAVoiceAboveItDoesNot()
        {
            LoudnessMeter meter = QuietRoom();
            Hear(meter, -40f, 0.5f);
            Assert.Greater(meter.Level(Usual), 0, "A fan that was just switched on.");
            Hear(meter, -40f, 2f);
            Assert.AreEqual(0, meter.Level(Usual), "Two seconds later it belongs to the room.");
            Hear(meter, -20f, 0.1f);
            Assert.AreEqual(VoiceLoudness.Talk, Step(meter.Level(Usual)));
            Hear(meter, -6f, 5f);
            Assert.AreEqual(255, meter.Level(Usual), "A scream without a pause stays a scream.");
        }

        [Test]
        public void OtherNoiseIsIgnoredWithoutForgettingTheRoom()
        {
            LoudnessMeter meter = QuietRoom();
            Hear(meter, -6f, 3f, ignore: true);
            Assert.AreEqual(0, meter.Level(Usual));
            Hear(meter, -40f, 0.1f);
            Assert.AreEqual(VoiceLoudness.Whisper, Step(meter.Level(Usual)));
        }

        [Test]
        public void BadSamplesAndAConstantAreHarmless()
        {
            LoudnessMeter meter = QuietRoom();
            Hear(meter, -100f, 0.2f, constant: 0.5f);
            Assert.AreEqual(0, meter.Level(Usual));
            foreach (float bad in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity, 1e30f })
            {
                Hear(meter, -100f, 0.1f, constant: bad);
                Hear(meter, -80f, 0.6f);
                Assert.AreEqual(0, meter.Level(Usual), "Stuck after " + bad);
                Hear(meter, -20f, 0.1f);
                Assert.AreEqual(VoiceLoudness.Talk, Step(meter.Level(Usual)), "Deaf after " + bad);
                Hear(meter, -80f, 0.6f);
            }
            Hear(meter, 300f, 0.1f);
            Hear(meter, -80f, 0.8f);
            Assert.AreEqual(0, meter.Level(Usual), "Stuck after samples far above full scale.");
        }

        [Test]
        public void TheWordOnTheScreenRisesAtOnceAndFallsAfterAMoment()
        {
            var steady = new SteadyLoudness();
            Assert.AreEqual(VoiceLoudness.Talk, steady.Next(VoiceLoudness.Talk, 0.02f));
            Assert.AreEqual(VoiceLoudness.Shout, steady.Next(VoiceLoudness.Shout, 0.02f));
            for (float t = 0f; t < 0.25f; t += 0.02f) Assert.AreEqual(VoiceLoudness.Shout, steady.Next(VoiceLoudness.Silent, 0.02f));
            for (float t = 0f; t < 0.1f; t += 0.02f) steady.Next(VoiceLoudness.Silent, 0.02f);
            Assert.AreEqual(VoiceLoudness.Silent, steady.Next(VoiceLoudness.Silent, 0.02f));
        }

        // The device ---------------------------------------------------------------------------------

        private static void Run(MicrophoneInput input, FakeMicrophone device, float seconds, bool ignore = false)
        {
            for (float t = 0f; t < seconds; t += Frame)
            {
                device.Play(Frame);
                input.Update(Frame, ignore);
            }
        }

        [Test]
        public void ItListensToTheChosenDevice()
        {
            var device = new FakeMicrophone { Amplitude = Amplitude(-20f) };
            var input = new MicrophoneInput(device);
            input.Open("Webcam");
            Assert.AreEqual(MicState.Opening, input.State);
            Run(input, device, 0.5f);
            Assert.AreEqual(MicState.Listening, input.State);
            Assert.AreEqual("Webcam", device.Current);
            Assert.IsFalse(input.FellBack);
            Assert.AreEqual(VoiceLoudness.Talk, Step(input.Meter.Level(Usual)));
            input.Close();
            Assert.IsFalse(device.IsOpen);
            Assert.AreEqual(0, input.Meter.Level(Usual), "Nothing stays behind.");
            input.Open("");
            Assert.IsNull(device.Current, "The default device has no name.");
        }

        [Test]
        public void TheRingMayTurnAnyNumberOfTimes()
        {
            var device = new FakeMicrophone();
            var input = new MicrophoneInput(device);
            input.Open("");
            Run(input, device, 7.3f);
            Assert.AreEqual(0, input.Meter.Level(Usual));
            device.Amplitude = Amplitude(-6f);
            Run(input, device, 0.1f);
            Assert.AreEqual(255, input.Meter.Level(Usual), "The newest sound counts, not what is left of the last turn.");
        }

        [Test]
        public void NoDeviceIsReportedAndCanBeRetried()
        {
            var device = new FakeMicrophone { Names = new string[0] };
            var input = new MicrophoneInput(device);
            input.Open("");
            Run(input, device, 5f);
            Assert.AreEqual(MicState.NoDevice, input.State);
            Assert.AreEqual(0, device.Opened);
            device.Names = new[] { "Headset" };
            input.Open("");
            Run(input, device, 0.1f);
            Assert.AreEqual(MicState.Listening, input.State);
        }

        [Test]
        public void ADeviceThatCannotOpenIsReported()
        {
            var device = new FakeMicrophone { Refuses = true };
            var input = new MicrophoneInput(device);
            input.Open("");
            Assert.AreEqual(MicState.Failed, input.State);
            Run(input, device, 5f);
            Assert.AreEqual(1, device.Opened, "Opening takes time, so it is not tried again and again during a match.");
        }

        [Test]
        public void ADeviceThatNeverStartsIsGivenUpAfterThreeSeconds()
        {
            var device = new FakeMicrophone { Stuck = true };
            var input = new MicrophoneInput(device);
            input.Open("");
            Run(input, device, 2.8f);
            Assert.AreEqual(MicState.Opening, input.State);
            Run(input, device, 0.4f);
            Assert.AreEqual(MicState.Failed, input.State);
            Assert.IsFalse(device.IsOpen);
        }

        [Test]
        public void ExactZerosMeanThatWindowsForbidsListening()
        {
            var device = new FakeMicrophone { Muted = true };
            var input = new MicrophoneInput(device);
            input.Open("");
            Run(input, device, 2.8f);
            Assert.AreEqual(MicState.Listening, input.State);
            Run(input, device, 0.4f);
            Assert.AreEqual(MicState.NoSignal, input.State);
            device.Muted = false;
            Run(input, device, 0.1f);
            Assert.AreEqual(MicState.Listening, input.State, "Allowed in the meantime.");
            device.Muted = true;
            Run(input, device, 5f);
            Assert.AreEqual(MicState.Listening, input.State, "Some headsets send zeros between words.");
        }

        [Test]
        public void PullingTheChosenDeviceOutFallsBackToTheDefaultOne()
        {
            var device = new FakeMicrophone { Amplitude = Amplitude(-20f) };
            var input = new MicrophoneInput(device);
            input.Open("Headset");
            Run(input, device, 1f);
            device.Names = new[] { "Webcam" };
            device.Stuck = true;
            Run(input, device, 0.4f);
            Assert.AreEqual(1, device.Opened, "A short hiccup is no reason to open it again.");
            Run(input, device, 0.2f);
            device.Stuck = false;
            Run(input, device, 0.2f);
            Assert.AreEqual(MicState.Listening, input.State);
            Assert.IsTrue(input.FellBack);
            Assert.IsNull(device.Current);

            device.Names = new string[0];
            device.Stuck = true;
            Run(input, device, 1f);
            Assert.AreEqual(MicState.NoDevice, input.State);
            Assert.IsFalse(device.IsOpen);
            Assert.AreEqual(0, input.Meter.Level(Usual));
        }

        [Test]
        public void ADeviceThatKeepsDyingIsGivenUp()
        {
            var device = new FakeMicrophone();
            var input = new MicrophoneInput(device);
            input.Open("");
            for (int i = 0; i < 6; i++)
            {
                device.Stuck = false;
                Run(input, device, 0.1f);
                device.Stuck = true;
                Run(input, device, 0.7f);
            }
            Assert.AreEqual(MicState.Failed, input.State);
            Assert.AreEqual(4, device.Opened);
        }

        [Test]
        public void ADeviceWithoutARingIsOpenedAgain()
        {
            var device = new FakeMicrophone();
            var input = new MicrophoneInput(device);
            input.Open("");
            Run(input, device, 1f);
            device.Gone = true;
            Run(input, device, 0.4f);
            Assert.AreEqual((MicState.Listening, 1), (input.State, device.Opened));
            Run(input, device, 0.4f);
            Assert.AreEqual((MicState.Listening, 2), (input.State, device.Opened));
        }

        [Test]
        public void OneLongFrameIsNotALostDevice()
        {
            var device = new FakeMicrophone();
            var input = new MicrophoneInput(device);
            input.Open("");
            Run(input, device, 1f);
            input.Update(4f, false);
            Assert.AreEqual(MicState.Listening, input.State);
            Assert.AreEqual(1, device.Opened);
        }

        // Privacy and the way into the match ----------------------------------------------------------

        private static (PlayerVoice Voice, FakeMicrophone Device, SettingsStore Settings) Player(MicMode mode)
        {
            var device = new FakeMicrophone { Amplitude = Amplitude(-20f) };
            var settings = new SettingsStore(null);
            settings.Edit(s => s.micMode = mode);
            return (new PlayerVoice(settings, device), device, settings);
        }

        private static void Run(PlayerVoice voice, FakeMicrophone device, bool playing, bool tuning, bool focused = true, float seconds = 0.3f)
        {
            for (float t = 0f; t < seconds; t += Frame)
            {
                device.Play(Frame);
                voice.Update(Frame, playing, tuning, focused);
            }
        }

        [Test]
        public void SwitchedOffNothingIsEverOpened()
        {
            (PlayerVoice voice, FakeMicrophone device, SettingsStore settings) = Player(MicMode.Off);
            Run(voice, device, playing: true, tuning: true);
            Assert.AreEqual(MicMode.Off, new GameSettings().micMode, "Off is the default.");
            Assert.AreEqual(0, device.Opened);
            Assert.AreEqual(0, voice.Speak(true, false));
            Assert.IsFalse(voice.View.InMatch);
        }

        [Test]
        public void ItIsOpenOnlyInAMatchOrWhileItIsSetUp()
        {
            (PlayerVoice voice, FakeMicrophone device, SettingsStore settings) = Player(MicMode.Open);
            Run(voice, device, playing: false, tuning: false);
            Assert.AreEqual(0, device.Opened, "The menu does not listen.");
            Run(voice, device, playing: false, tuning: true);
            Assert.IsTrue(device.IsOpen);
            voice.Update(Frame, false, false, true);
            Assert.IsFalse(device.IsOpen, "Leaving the settings closes it at once.");
            Run(voice, device, playing: true, tuning: false);
            Assert.IsTrue(device.IsOpen);
            voice.Update(Frame, true, false, false);
            Assert.IsFalse(device.IsOpen, "Another window is in front.");
            Assert.AreEqual(0, voice.Speak(false, false));
            Run(voice, device, playing: true, tuning: false);
            settings.Edit(s => s.micMode = MicMode.Off);
            voice.Update(Frame, true, true, true);
            Assert.IsFalse(device.IsOpen, "Switching it off closes it at once.");
            Run(voice, device, playing: true, tuning: true);
            settings.Edit(s => s.micMode = MicMode.Open);
            Run(voice, device, playing: true, tuning: false);
            voice.Close();
            Assert.IsFalse(device.IsOpen);
        }

        [Test]
        public void TheKeyDecidesWhatTheMatchHears()
        {
            (PlayerVoice voice, FakeMicrophone device, SettingsStore settings) = Player(MicMode.Hold);
            Run(voice, device, playing: true, tuning: false);
            Assert.AreEqual(0, voice.Speak(keyHeld: false, blocked: false));
            Assert.Greater(voice.View.Heard, 0, "The settings show the level without the key.");
            Assert.AreEqual(VoiceLoudness.Talk, Step(voice.Speak(keyHeld: true, blocked: false)));
            Assert.AreEqual(voice.View.Heard, voice.View.Level);
            Assert.AreEqual(0, voice.Speak(keyHeld: true, blocked: true), "An open menu lets the key go.");
            Assert.IsFalse(voice.View.KeyHeld);
            settings.Edit(s => s.micMode = MicMode.Open);
            Assert.AreEqual(VoiceLoudness.Talk, Step(voice.Speak(keyHeld: false, blocked: false)));
            Assert.AreEqual(0, voice.Speak(keyHeld: false, blocked: true));
        }

        [Test]
        public void AnotherDeviceIsOpenedWhenThePlayerChoosesIt()
        {
            (PlayerVoice voice, FakeMicrophone device, SettingsStore settings) = Player(MicMode.Open);
            Run(voice, device, playing: false, tuning: true);
            Assert.IsNull(device.Current);
            settings.Edit(s => s.micDevice = "Webcam");
            Run(voice, device, playing: false, tuning: true);
            Assert.AreEqual("Webcam", device.Current);
            Assert.AreEqual(2, device.Opened);
            Assert.AreEqual(1, device.Closed);
        }

        [Test]
        public void TheOwnGunIsNotAVoice()
        {
            (PlayerVoice voice, FakeMicrophone device, _) = Player(MicMode.Open);
            device.Amplitude = Amplitude(-80f);
            Run(voice, device, playing: true, tuning: false, seconds: 1f);
            voice.OwnShot();
            device.Amplitude = Amplitude(-10f);
            Run(voice, device, playing: true, tuning: false, seconds: 0.3f);
            Assert.AreEqual(0, voice.Speak(false, false));
            Run(voice, device, playing: true, tuning: false, seconds: 0.2f);
            Assert.Greater(voice.Speak(false, false), 0, "Whoever still shouts after the shot is heard.");
        }

        [Test]
        public void AFixedLevelNeedsNoMicrophone()
        {
            var device = new FakeMicrophone();
            var voice = new PlayerVoice(new SettingsStore(null), device, 200);
            Run(voice, device, playing: true, tuning: true);
            Assert.AreEqual(0, device.Opened);
            Assert.AreEqual(200, voice.Speak(false, false));
            Assert.AreEqual(0, voice.Speak(false, true));
            Assert.IsTrue(voice.View.InMatch);
            Assert.IsFalse(voice.View.Unexplained, "Testers get no lesson, and the player's file does not change.");
        }

        [Test]
        public void AStagedPictureNeverReachesTheMatch()
        {
            var voice = new PlayerVoice(new SettingsStore(null), null) { Staged = new VoiceView { Mode = MicMode.Open, State = MicState.Listening, Level = 255, Heard = 255 } };
            Assert.AreEqual(255, voice.View.Level);
            Assert.AreEqual(0, voice.Speak(true, false));
            voice.Update(Frame, true, true, true);
            voice.Retry();
            Assert.AreEqual(0, voice.Devices.Length);
        }

        [Test]
        public void TheHintIsForTheFirstTimeOnly()
        {
            (PlayerVoice voice, FakeMicrophone device, SettingsStore settings) = Player(MicMode.Open);
            Assert.IsFalse(voice.View.Unexplained, "Not before the microphone works.");
            Run(voice, device, playing: true, tuning: false);
            Assert.IsTrue(voice.View.Unexplained);
            voice.Explained();
            Assert.IsTrue(settings.Current.micHintShown);
            Assert.IsFalse(voice.View.Unexplained);
        }

        [Test]
        public void ListeningAllocatesNothing()
        {
            (PlayerVoice voice, FakeMicrophone device, _) = Player(MicMode.Open);
            Run(voice, device, playing: true, tuning: false, seconds: 1f);
            int heard = 0;
            Assert.That(() =>
            {
                for (int i = 0; i < 200; i++)
                {
                    device.Play(Frame);
                    voice.Update(Frame, true, false, true);
                    heard += voice.Speak(false, false) + voice.View.Level;
                }
            }, Is.Not.AllocatingGCMemory());
            Assert.Greater(heard, 0);
        }

        private sealed class Body : IMatchView
        {
            private SurvivorState _self = new SurvivorState { Life = LifeState.Healthy };
            private MatchState _match;
            public ref readonly MatchState Match => ref _match;
            public int SurvivorCount => 1;
            public ref readonly SurvivorState Survivor(int id) => ref _self;
            public IZombieHordeView Zombies => null;
            public int PickupCount => 0;
            public ref readonly PickupState Pickup(int id) => throw new NotSupportedException();
            public int GateCount => 0;
            public ref readonly GateState Gate(int id) => throw new NotSupportedException();
            public PacingPhase Pacing => default;
            public float TeamIntensity => 0f;
            public LevelData Level => null;
            public MatchConfig Config => null;
        }

        [Test]
        public void TheBrainSendsTheVoiceWithEveryCommand()
        {
            var brain = new HumanBrain(0f, 0f) { Voice = 90 };
            var context = new BrainContext(new Body(), 0, Frame);
            Assert.AreEqual(90, brain.Think(context).Voice);
            Assert.AreEqual(90, brain.Think(context).Voice, "It stays until the next frame changes it.");
            brain.Blocked = true;
            Assert.AreEqual(0, brain.Think(context).Voice);
        }

        // Settings and options -------------------------------------------------------------------------

        [Test]
        public void TheMicrophoneSettingsSurviveARestart()
        {
            string path = Path.Combine(".tmp/test-results/settings", "microphone.json");
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.Delete(path);
            const string name = "Mikrofon \"Größe\" \\ (2- USB Audio), \"masterVolume\": 3";
            var store = new SettingsStore(path);
            Assert.AreEqual((MicMode.Off, "", 30, false), Microphone(store.Current));
            store.Edit(s => (s.micMode, s.micDevice, s.micThreshold, s.micHintShown) = (MicMode.Open, name, 45, true));
            Assert.IsTrue(store.Save());
            GameSettings read = GameSettings.Parse(File.ReadAllText(path), out bool complete);
            Assert.IsTrue(complete);
            Assert.AreEqual((MicMode.Open, name, 45, true), Microphone(read));
            Assert.AreEqual(80, read.masterVolume);
            store.Reset();
            Assert.AreEqual((MicMode.Off, "", 30, false), Microphone(store.Current));
            store.Edit(s => s.micMode = MicMode.Hold);
            Assert.AreEqual(MicMode.Hold, GameSettings.Parse(store.Current.ToJson(), out _).micMode);
            File.Delete(path);
        }

        private static (MicMode, string, int, bool) Microphone(GameSettings s) => (s.micMode, s.micDevice, s.micThreshold, s.micHintShown);

        [Test]
        public void BadMicrophoneSettingsNeverSwitchItOn()
        {
            foreach (string mode in new[] { "true", "1", "\"on\"", "\"OPEN\"", "open", "null", "\"\"" })
            {
                GameSettings read = GameSettings.Parse("{ \"micMode\": " + mode + ", \"micDevice\": 7, \"micThreshold\": 5000 }", out bool complete);
                Assert.AreEqual((MicMode.Off, "", 100, false), Microphone(read), mode);
                Assert.IsFalse(complete);
            }
            Assert.AreEqual((MicMode.Off, "", 30, false), Microphone(GameSettings.Parse("{ \"masterVolume\": 80 }", out _)), "A file from before the microphone.");
        }

        [Test]
        public void ADeviceNameCannotBreakTheFile()
        {
            var settings = new GameSettings { micDevice = "a\nb\t\"c\\" };
            GameSettings read = GameSettings.Parse(settings.ToJson(), out bool complete);
            Assert.IsTrue(complete);
            Assert.AreEqual("ab\"c\\", read.micDevice);
            settings.micDevice = null;
            settings.Clamp();
            Assert.AreEqual("", settings.micDevice);
        }

        [Test]
        public void TheOptionForTesters()
        {
            Assert.IsNull(AutomationOptions.Parse(new[] { "game.exe" }).Voice);
            AutomationOptions options = AutomationOptions.Parse(new[] { "-gz-voice", "180" });
            Assert.AreEqual((byte)180, options.Voice);
            Assert.IsFalse(options.Automated, "The tester still plays, with the menu and the settings.");
            foreach (string bad in new[] { "256", "-1", "1.5", "1e2", "loud", "" })
                Assert.Throws<ArgumentException>(() => AutomationOptions.Parse(new[] { "-gz-voice", bad }), bad);
            Assert.Throws<ArgumentException>(() => AutomationOptions.Parse(new[] { "-gz-voice" }));
        }
    }
}
