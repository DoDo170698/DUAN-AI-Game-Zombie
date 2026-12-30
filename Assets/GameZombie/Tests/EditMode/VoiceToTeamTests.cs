using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using GameZombie.Client;
using GameZombie.Net;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace GameZombie.Tests
{
    /// <summary>From the microphone of one player to the line, and from the line to the ears of another: what may leave, and what is heard.</summary>
    public class VoiceToTeamTests
    {
        private const float Frame = 1f / 60f;
        private const string Folder = ".tmp/test-results/voice/";

        // What leaves ------------------------------------------------------------------------------------

        /// <summary>Lets everything through and counts the voices.</summary>
        private sealed class CountingLine : ITransport
        {
            private readonly ITransport _inner;
            public int Voices, Others;

            public CountingLine(ITransport inner) => _inner = inner;

            public event ReceivePacket Received { add { _inner.Received += value; } remove { _inner.Received -= value; } }
            public event Action<int> Disconnected { add { _inner.Disconnected += value; } remove { _inner.Disconnected -= value; } }

            public void Send(int peer, byte[] packet, int length)
            {
                if (packet[0] == (byte)PacketKind.Voice) Voices++;
                else Others++;
                _inner.Send(peer, packet, length);
            }

            public void Drop(int peer) => _inner.Drop(peer);
            public void Poll(float dt) => _inner.Poll(dt);
            public void Dispose() => _inner.Dispose();
        }

        /// <summary>A guest whose microphone plays the same sound over and over, and the host at the other end of his line.</summary>
        private sealed class Talker
        {
            public readonly SettingsStore Settings = new SettingsStore(null);
            public readonly CountingLine Line;
            public readonly RoomHost Host;
            public readonly RoomClient Guest;
            public readonly PlayerVoice Voice;
            /// <summary>What the host's own player gets.</summary>
            public readonly List<VoicePacket> Heard = new List<VoicePacket>();
            public bool Living, Key, Blocked, Focused = true;
            /// <summary>What the match gets.</summary>
            public byte Level;
            public double Now;

            public Talker(MicMode mode, bool toTeam = true, float[] sound = null, bool recording = false)
            {
                Wire host = new Wire(), guest = new Wire { Number = 1 };
                host.Other = _ => guest;
                guest.Other = _ => host;
                Line = new CountingLine(guest);
                Host = new RoomHost(host, 7ul, "Lan");
                Host.Heard += (in VoicePacket packet) => Heard.Add(packet);
                Guest = new RoomClient(Line, 7ul, "Mai");
                Settings.Edit(s =>
                {
                    s.micMode = mode;
                    s.voiceToTeam = toTeam;
                });
                Voice = new PlayerVoice(Settings, new TestMicrophone(sound ?? Vowel(), () => Now), recording: recording);
                Run(0.5f);
                Assert.AreEqual(RoomClientState.Inside, Guest.State);
                Voice.SpeakTo(Guest.Say);
            }

            public void Run(float seconds, Action everyFrame = null)
            {
                for (int i = Mathf.RoundToInt(seconds / Frame); i > 0; i--)
                {
                    Now += Frame;
                    everyFrame?.Invoke();
                    Host.Update(Frame);
                    Guest.Update(Frame);
                    Voice.Update(Frame, Living, tuning: false, Focused, Key);
                    if (Living) Level = Voice.Speak(Key, Blocked);
                }
            }

            /// <returns>The voices that left in this time.</returns>
            public int Leaves(float seconds, Action everyFrame = null)
            {
                int before = Line.Voices;
                Run(seconds, everyFrame);
                return Line.Voices - before;
            }
        }

        private static float[] Vowel(float seconds = 4f, float amplitude = 0.4f)
        {
            var sound = new float[Mathf.RoundToInt(seconds * VoiceFormat.SampleRate)];
            VoiceLab.Vowel(amplitude)(sound);
            return sound;
        }

        /// <summary>Of somebody who speaks without a pause.</summary>
        private static readonly NUnit.Framework.Constraints.Constraint ASecondOfVoices = Is.InRange(22, 26);

        [Test]
        public void VC03_WithTheSwitchOffNotOneByteOfAVoiceLeaves()
        {
            var me = new Talker(MicMode.Open, toTeam: false) { Living = true };
            Assert.AreEqual(0, me.Leaves(3f));
            Assert.Greater(me.Level, 0, "The zombies hear him all the same.");
            Assert.IsFalse(me.Voice.View.ToTeam || me.Voice.View.Sending);
            Assert.Greater(me.Line.Others, 0);

            me.Settings.Edit(s => s.voiceToTeam = true);
            Assert.That(me.Leaves(1f), ASecondOfVoices);
            Assert.IsTrue(me.Voice.View.ToTeam && me.Voice.View.Sending);
            me.Living = false;
            me.Run(Frame);
            Assert.AreEqual(me.Line.Voices, me.Heard.Count, 1);
            Assert.IsTrue(me.Heard.All(packet => packet.Seat == 1 && packet.Manner == VoiceManner.Room), "The host says who it was.");
            Assert.AreEqual(me.Level, me.Heard.Last().Loudness, 2);
        }

        [TestCase("the switch")]
        [TestCase("the microphone")]
        [TestCase("another window")]
        [TestCase("the room")]
        [TestCase("the game ends")]
        public void VC03_NothingLeavesFromThatFrameOn(string way)
        {
            foreach (bool living in new[] { false, true })
            {
                var me = new Talker(MicMode.Open) { Living = living };
                Assert.That(me.Leaves(1f), ASecondOfVoices);
                me.Run(0.5f);
                byte clock = me.Heard.Last().Clock;
                switch (way)
                {
                    case "the switch": me.Settings.Edit(s => s.voiceToTeam = false); break;
                    case "the microphone": me.Settings.Edit(s => s.micMode = MicMode.Off); break;
                    case "another window": me.Focused = false; break;
                    case "the room": me.Voice.SpeakTo(null); break;
                    case "the game ends": me.Voice.Close(); break;
                }
                if (way != "the game ends")
                {
                    Assert.AreEqual(0, me.Leaves(1f));
                    Assert.IsFalse(me.Voice.View.Sending);
                }
                if (way == "the microphone") Assert.IsFalse(me.Settings.Current.voiceToTeam, "Whoever switches the microphone on again is not heard before he wants it.");
                me.Settings.Edit(s =>
                {
                    s.micMode = MicMode.Open;
                    s.voiceToTeam = true;
                });
                me.Focused = true;
                me.Voice.SpeakTo(me.Guest.Say);
                // What was on its way already.
                me.Host.Update(Frame);
                me.Heard.Clear();
                me.Run(1f);
                Assert.Greater(me.Heard.Count, 15);
                Assert.IsTrue(me.Heard.All(packet => packet.Clock != clock), "Whoever listens must see that time was left out.");
            }
        }

        /// <summary>After a frame of half a second or more, for example while a level is loaded, nobody knows what is missing.</summary>
        [Test]
        public void AFrameThatTookTooLongLeavesAGapAndNoMess()
        {
            var me = new Talker(MicMode.Open);
            me.Run(1f);
            byte clock = me.Heard.Last().Clock;
            me.Heard.Clear();
            me.Now += 2.0;
            me.Voice.Update(2f, false, false, true);
            me.Run(1f);
            Assert.IsTrue(me.Heard.Count > 15 && me.Heard.All(packet => packet.Clock != clock));
        }

        [Test]
        public void WhoLivesIsHeardByTheTeamWhenTheZombiesHearHim()
        {
            var me = new Talker(MicMode.Hold) { Living = true };
            Assert.AreEqual((0, 0), (me.Leaves(1f), (int)me.Level), "Without the key.");
            me.Key = true;
            me.Run(0.1f);
            Assert.That(me.Leaves(1f), ASecondOfVoices);
            Assert.Greater(me.Level, 0);
            Assert.AreEqual(me.Level, me.Heard.Last().Loudness, 2);
            me.Blocked = true;
            Assert.LessOrEqual(me.Leaves(0.3f), 5, "The end of the word still goes out.");
            Assert.AreEqual((0, 0), (me.Leaves(1f), (int)me.Level), "No whispering behind an open menu.");
            me.Blocked = false;
            me.Run(0.1f);
            Assert.That(me.Leaves(1f), ASecondOfVoices);
            me.Key = false;
            me.Run(0.3f);
            Assert.AreEqual((0, 0), (me.Leaves(1f), (int)me.Level));
        }

        [TestCase(MicMode.Hold)]
        [TestCase(MicMode.Open)]
        public void InTheLobbyAndAmongTheDeadOnlyTheKeyCounts(MicMode mode)
        {
            var me = new Talker(mode);
            if (mode == MicMode.Hold) Assert.AreEqual(0, me.Leaves(1f));
            else Assert.That(me.Leaves(1f), ASecondOfVoices);
            me.Key = true;
            me.Run(0.1f);
            Assert.That(me.Leaves(1f), ASecondOfVoices);
            Assert.IsFalse(me.Voice.View.InMatch, "The match has no part in it.");
            // The menu that was open when he died says nothing about later.
            me.Living = me.Blocked = true;
            me.Run(0.5f);
            Assert.AreEqual(0, me.Leaves(0.5f));
            me.Living = false;
            Assert.That(me.Leaves(1f), ASecondOfVoices);
        }

        [Test]
        public void OwnShotsDoNotCutAVoice()
        {
            void Shoot(Talker who)
            {
                if ((int)(who.Now * 10.0) != (int)((who.Now - Frame) * 10.0)) who.Voice.OwnShot();
            }
            var holds = new Talker(MicMode.Hold) { Living = true };
            holds.Run(0.5f, () => Shoot(holds));
            holds.Key = true;
            holds.Run(0.1f, () => Shoot(holds));
            Assert.That(holds.Leaves(1f, () => Shoot(holds)), ASecondOfVoices, "Whoever holds the key wants to be heard.");
            Assert.Greater(holds.Heard.Last().Loudness, 80, "As far as somebody talks.");
            holds.Key = false;
            holds.Run(0.3f, () => Shoot(holds));
            Assert.AreEqual(0, holds.Leaves(1f, () => Shoot(holds)));

            var open = new Talker(MicMode.Open) { Living = true };
            open.Run(1f);
            Assert.That(open.Leaves(1f, () => Shoot(open)), ASecondOfVoices, "He spoke before the first shot.");
            byte loudness = open.Heard.Last().Loudness;
            Assert.Greater(loudness, 80);

            var silent = new Talker(MicMode.Open, sound: new float[VoiceFormat.SampleRate].Concat(Vowel()).ToArray()) { Living = true };
            Assert.AreEqual(0, silent.Leaves(1f, () => Shoot(silent)));
            Assert.AreEqual(0, silent.Leaves(1f, () => Shoot(silent)), "Without a key the gun itself would be sent.");
            silent.Run(0.5f);
            Assert.Greater(silent.Leaves(0.5f), 9);
        }

        [Test]
        public void VC08_WithoutARoomNotEvenAPacketIsMade()
        {
            double now = 0.0;
            var settings = new SettingsStore(null);
            settings.Edit(s =>
            {
                s.micMode = MicMode.Open;
                s.voiceToTeam = true;
            });
            var voice = new PlayerVoice(settings, new TestMicrophone(Vowel(), () => now));
            byte level = 0;
            void Run(bool living)
            {
                for (int i = 0; i < 60; i++)
                {
                    now += Frame;
                    voice.Update(Frame, living, tuning: false, focused: true, keyHeld: true);
                    Assert.IsFalse(voice.View.ToTeam || voice.View.Sending);
                    if (living) level = voice.Speak(true, false);
                }
            }
            Run(living: true);
            Assert.Greater(level, 0);
            Run(living: false);
            Assert.AreEqual(MicState.Closed, voice.View.State, "Nobody is there to hear him, so the microphone is closed.");
        }

        [Test]
        public void ARecordingIsAlwaysOnAndLeavesTheSettingsAlone()
        {
            var me = new Talker(MicMode.Off, toTeam: false, recording: true) { Focused = false };
            string before = me.Settings.Current.ToJson();
            Assert.That(me.Leaves(1f), ASecondOfVoices, "Six games on one machine cannot all be in front.");
            Assert.IsFalse(me.Voice.View.Unexplained);
            me.Voice.Explained();
            me.Living = true;
            Assert.That(me.Leaves(1f), ASecondOfVoices);
            Assert.Greater(me.Level, 0, "The zombies hear a recording like a person.");
            me.Blocked = true;
            Assert.That(me.Leaves(1f), ASecondOfVoices, "The window that is not in front has its menu open.");
            Assert.AreEqual(0, me.Level);
            Assert.AreEqual(before, me.Settings.Current.ToJson());
            me.Voice.SpeakTo(null);
            Assert.AreEqual(0, me.Leaves(1f));

            // -gz-voice says how loud the player is and has no sound.
            var settings = new SettingsStore(null);
            var level = new PlayerVoice(settings, new TestMicrophone(Vowel(), () => me.Now), 200, recording: true);
            int packets = 0;
            level.SpeakTo((in VoicePacket packet) => packets++);
            level.Update(Frame, true, false, true);
            Assert.AreEqual((200, 0), ((int)level.Speak(true, false), packets));
            Assert.IsFalse(level.View.ToTeam);
        }

        // The settings and the options -------------------------------------------------------------------

        [Test]
        public void TheSwitchIsOffUntilThePlayerWantsItAndNeverOnWithoutAMicrophone()
        {
            Assert.IsFalse(new GameSettings().voiceToTeam);
            var store = new SettingsStore(null);
            store.Edit(s => s.voiceToTeam = true);
            Assert.IsFalse(store.Current.voiceToTeam);
            store.Edit(s =>
            {
                s.micMode = MicMode.Hold;
                s.voiceToTeam = true;
                s.voiceVolume = 140;
            });
            Assert.AreEqual((true, 100), (store.Current.voiceToTeam, store.Current.voiceVolume));
            Assert.IsTrue(GameSettings.Parse(store.Current.ToJson(), out _).voiceToTeam);
            Assert.IsFalse(GameSettings.Parse("{ \"micMode\": \"off\", \"voiceToTeam\": true }", out _).voiceToTeam);
            Assert.IsFalse(GameSettings.Parse("{ \"micMode\": \"open\" }", out _).voiceToTeam, "The file of an older version.");
            store.Edit(s => s.micMode = MicMode.Off);
            store.Edit(s => s.micMode = MicMode.Hold);
            Assert.IsFalse(store.Current.voiceToTeam);
            store.Edit(s => s.voiceToTeam = true);
            store.Reset();
            Assert.IsFalse(store.Current.voiceToTeam);
        }

        [Test]
        public void ThePrivacyLineSaysWhatIsTrue()
        {
            StringAssert.Contains("không gửi đi đâu", UiText.MicPrivacy);
            StringAssert.Contains("không nghe được giọng bạn", UiText.MicPrivacyCoop);
            StringAssert.Contains("được gửi", UiText.MicPrivacyTeam);
            StringAssert.Contains("không ghi âm", UiText.MicPrivacyTeam);
            // SealedLineTests.Room_SendsNoVoiceInTheOpen
            StringAssert.Contains("được mã hóa", UiText.MicPrivacyTeamLine);
        }

        [Test]
        public void TestersCanGiveASoundInsteadOfAMicrophone()
        {
            string file = Wave("option", 16000, 1, 1600, (i, c) => 1000);
            Assert.AreEqual(file, AutomationOptions.Parse(new[] { "game.exe", "-gz-voice-wav", file }).VoiceWav);
            Assert.AreEqual("synth:-40", AutomationOptions.Parse(new[] { "-gz-voice-wav", "synth:-40", "-gz-voice-log", "a.csv" }).VoiceWav);
            Assert.AreEqual("a.csv", AutomationOptions.Parse(new[] { "-gz-voice-log", "a.csv" }).VoiceLog);
            AutomationOptions none = AutomationOptions.Parse(new[] { "game.exe" });
            Assert.IsTrue(none.VoiceWav == null && none.VoiceLog == null && none.Plain);
            Assert.IsFalse(AutomationOptions.Parse(new[] { "-gz-voice-wav", "synth" }).Automated, "Somebody may play with it.");
            Assert.Throws<ArgumentException>(() => AutomationOptions.Parse(new[] { "-gz-voice-wav", Folder + "nothing.wav" }));
            Assert.Throws<ArgumentException>(() => AutomationOptions.Parse(new[] { "-gz-voice-wav" }));
            Assert.Throws<ArgumentException>(() => AutomationOptions.Parse(new[] { "-gz-voice-wav", "synth", "-gz-voice", "120" }));
        }

        // The recording that takes the place of a microphone ----------------------------------------------

        private static string Wave(string name, int rate, int channels, int frames, Func<int, int, short> sample, int extensible = 0)
        {
            Directory.CreateDirectory(Folder);
            string path = Folder + name + ".wav";
            File.WriteAllBytes(path, WaveBytes(rate, channels, frames, sample, extensible));
            return path;
        }

        private static byte[] WaveBytes(int rate, int channels, int frames, Func<int, int, short> sample, int extensible = 0, short bits = 16, short kind = 1)
        {
            var file = new MemoryStream();
            var writer = new BinaryWriter(file, Encoding.ASCII);
            int size = frames * channels * 2;
            writer.Write("RIFF".ToCharArray());
            writer.Write(4 + 8 + 16 + extensible + 8 + 3 + 1 + 8 + size);
            writer.Write("WAVEfmt ".ToCharArray());
            writer.Write(16 + extensible);
            writer.Write(kind);
            writer.Write((short)channels);
            writer.Write(rate);
            writer.Write(rate * channels * 2);
            writer.Write((short)(channels * 2));
            writer.Write(bits);
            writer.Write(new byte[extensible]);
            // Editors like to put something of their own in between; an odd length is filled up.
            writer.Write("LIST".ToCharArray());
            writer.Write(3);
            writer.Write(new byte[4]);
            writer.Write("data".ToCharArray());
            writer.Write(size);
            for (int i = 0; i < frames; i++)
                for (int c = 0; c < channels; c++) writer.Write(sample(i, c));
            return file.ToArray();
        }

        [TestCase(16000, 1)]
        [TestCase(48000, 2)]
        [TestCase(44100, 2)]
        [TestCase(11025, 1)]
        public void ARecordingOfAnyRateBecomesTheOneOfTheLine(int rate, int channels)
        {
            const float hertz = 440f;
            // The two sides of a stereo file are as far apart as they can be, and their mean is what counts.
            float[] sound = TestMicrophone.ReadWave(WaveBytes(rate, channels, rate, (i, c) => (short)(10000f * Mathf.Sin(2f * Mathf.PI * hertz * i / rate) * (channels == 1 ? 1f : c * 2f)), extensible: rate == 48000 ? 24 : 0));
            Assert.AreEqual(VoiceFormat.SampleRate, sound.Length, 1);
            double wrong = 0.0, all = 0.0;
            // The mean of the time a sample stands for comes half a sample later.
            double shift = rate > 2 * VoiceFormat.SampleRate ? 0.5 * (1.0 - (double)VoiceFormat.SampleRate / rate) / VoiceFormat.SampleRate : 0.0;
            for (int i = 100; i < sound.Length - 100; i++)
            {
                double wanted = 10000.0 / 32768.0 * Math.Sin(2.0 * Math.PI * hertz * (i / (double)VoiceFormat.SampleRate + shift));
                wrong += (sound[i] - wanted) * (sound[i] - wanted);
                all += wanted * wanted;
            }
            Assert.Greater(10.0 * Math.Log10(all / wrong), 20.0, "dB");
        }

        [Test]
        public void WhatIsNoRecordingIsSaidSo()
        {
            byte[] good = WaveBytes(16000, 1, 1600, (i, c) => (short)(i * 10));
            Assert.AreEqual(1600, TestMicrophone.ReadWave(good).Length);
            Assert.Throws<ArgumentException>(() => TestMicrophone.ReadWave(new byte[0]));
            Assert.Throws<ArgumentException>(() => TestMicrophone.ReadWave(Encoding.ASCII.GetBytes("RIFFxxxxWAVE")));
            Assert.Throws<ArgumentException>(() => TestMicrophone.ReadWave(WaveBytes(16000, 1, 0, null)), "Empty.");
            Assert.Throws<ArgumentException>(() => TestMicrophone.ReadWave(WaveBytes(16000, 1, 100, (i, c) => 0, bits: 24)));
            Assert.Throws<ArgumentException>(() => TestMicrophone.ReadWave(WaveBytes(16000, 1, 100, (i, c) => 0, kind: 3)), "Numbers with a point.");
            Assert.Throws<ArgumentException>(() => TestMicrophone.Load("synth:loud", 1));
            // The size of a piece in between is at 40, that of the sound at 52. A program that writes while it still records does not know the end.
            byte[] endless = good.ToArray(), torn = good.ToArray();
            for (int i = 0; i < 4; i++) (endless[52 + i], torn[40 + i]) = (0xFF, i == 3 ? (byte)0x7F : (byte)0xFF);
            Assert.AreEqual(1600, TestMicrophone.ReadWave(endless).Length);
            Assert.Throws<ArgumentException>(() => TestMicrophone.ReadWave(torn));
            var random = new System.Random(3);
            for (int i = 0; i < 2000; i++)
            {
                byte[] bad = good.Take(random.Next(good.Length)).ToArray();
                for (int k = random.Next(4); k > 0 && bad.Length > 0; k--) bad[random.Next(Math.Min(bad.Length, 80))] = (byte)random.Next(256);
                try { TestMicrophone.ReadWave(bad); }
                catch (ArgumentException) { }
            }
        }

        [Test]
        public void ARecordingRunsWithTheClockAndStartsAgainAtItsEnd()
        {
            float[] sound = Enumerable.Range(0, 24000).Select(i => i / 24000f).ToArray();
            double now = 10.0;
            var microphone = new TestMicrophone(sound, () => now);
            Assert.IsTrue(microphone.Open(null));
            Assert.AreEqual(0, microphone.Position);
            now += 1.0;
            Assert.AreEqual(16000, microphone.Position, 1);
            now += 1.0;
            Assert.AreEqual(8000, microphone.Position, 1);
            var block = new float[320];
            microphone.Read(block, 23900);
            Assert.AreEqual((sound[23900], sound[99], sound[219]), (block[0], block[199], block[319]));
            Assert.GreaterOrEqual(new TestMicrophone(new float[100], () => now).Length, 16000, "As long as the ring of a device.");

            float[] one = TestMicrophone.Load("synth", 1), other = TestMicrophone.Load("synth", 2), quiet = TestMicrophone.Load("synth:-40", 1);
            CollectionAssert.AreNotEqual(one, other, "Everybody says something else.");
            CollectionAssert.AreEqual(one, TestMicrophone.Load("synth", 1));
            Assert.AreEqual(20f, 20f * Mathf.Log10(one.Max() / quiet.Max()), 0.1f);
        }

        // What is heard ----------------------------------------------------------------------------------

        /// <summary>What a player in seat 0 hears of the others. The bodies stand in a row on a street.</summary>
        private sealed class Listener
        {
            public readonly BarkStage Match = new BarkStage();
            /// <summary>By seat, 0 for a bot.</summary>
            public readonly int[] People = { 1, 2, 3, 0, 0, 0 };
            public readonly TeamVoices Team;
            public Vector3 Ear = new Vector3(0f, 1.6f, 0f);
            public double Now;
            public bool InMatch = true;
            private readonly ushort[] _numbers = new ushort[6];
            private readonly Action<float[]>[] _mouths = new Action<float[]>[6];
            private readonly float[] _samples = new float[VoiceFormat.PacketSamples], _data = new float[1920];
            private readonly IVoiceCodec _codec = VoiceFormat.CreateCodec();

            public Listener() => Team = new TeamVoices(seat => People[seat]);

            public void Say(int seat, byte loudness = 120, VoiceManner manner = VoiceManner.Near, int body = -1, float amplitude = 0.4f)
            {
                (_mouths[seat] ??= VoiceLab.Vowel(1f))(_samples);
                for (int i = 0; i < _samples.Length; i++) _samples[i] *= amplitude;
                var data = new byte[VoiceFormat.MostDataBytes];
                int length = _codec.Encode(_samples, data, 0);
                ushort number = ++_numbers[seat];
                Team.Hear(new VoicePacket { Seat = seat, Body = body < 0 ? seat : body, Manner = manner, Number = number, Time = (ushort)(2 * number), Loudness = loudness, Data = data, Length = length }, Now);
            }

            public void Pass(float seconds)
            {
                for (int i = Mathf.RoundToInt(seconds / 0.02f); i > 0; i--)
                {
                    Now += 0.02;
                    Team.Update(InMatch ? Match : null, Ear, 0.02f, Now);
                }
            }

            /// <summary>Somebody talks for a while, and the loudspeaker plays it.</summary>
            /// <returns>How loud it was at the end, without the distance.</returns>
            public float Hears(int seat, float seconds, byte loudness = 120, VoiceManner manner = VoiceManner.Near, int body = -1, float amplitude = 0.4f)
            {
                double energy = 0.0, samples = 0.0;
                for (int i = 0, count = Mathf.RoundToInt(seconds / VoiceFormat.PacketSeconds); i < count; i++)
                {
                    Say(seat, loudness, manner, body, amplitude);
                    for (int k = 0; k < 2; k++)
                    {
                        Pass(0.02f);
                        Array.Fill(_data, 1f);
                        if (Team[seat] == null) continue;
                        Team[seat].Stream.Read(_data, 2, 48000, Now);
                        if (i == count * 3 / 4) (energy, samples) = Team[seat].Stream.Played;
                    }
                }
                if (Team[seat] == null) return 0f;
                (double Energy, double Samples) played = Team[seat].Stream.Played;
                return Mathf.Sqrt((float)((played.Energy - energy) / (played.Samples - samples)));
            }
        }

        [Test]
        public void AVoiceCarriesAsFarAsForTheZombies()
        {
            foreach ((byte level, float metres) in new[] { ((byte)40, 8f), ((byte)120, 16f), ((byte)255, 28f) })
            {
                var me = new Listener();
                me.Say(1, level);
                me.Pass(0.02f);
                Assert.AreEqual(metres, me.Team[1].Reach);
            }
            var far = new Listener();
            far.Match.Rules.Survivor.voiceShoutRadius = 60f;
            far.Say(1, 255);
            far.Pass(0.02f);
            Assert.AreEqual(new NetSettings().VoiceRange, far.Team[1].Reach, "The host sends nothing from beyond.");

            // The end of a sentence is softer than its start, and still nobody cuts it off.
            var mai = new Listener();
            mai.Say(1, 255);
            mai.Pass(0.04f);
            mai.Say(1, 40);
            mai.Pass(0.04f);
            Assert.Greater(mai.Team[1].Reach, 27f);
        }

        [Test]
        public void AVoiceComesFromTheHeadAndIsSeenWhileItSpeaks()
        {
            var me = new Listener();
            me.Match.Team[1].Position = new Vector3(3f, 0f, 4f);
            Assert.IsFalse(me.Team.IsTalking(1));
            me.Hears(1, 0.4f);
            Assert.AreEqual((1 << 1, 0, true), (me.Team.Near, me.Team.Radio, me.Team.IsHeard));
            Assert.IsTrue(me.Team.IsTalking(1) && !me.Team.IsTalking(2));
            Assert.AreEqual(5f, me.Team[1].Metres, 1e-3f);
            Assert.AreEqual(new Vector3(3f, 1.6f, 4f), me.Team[1].Place);
            me.Match.Team[1].Position = new Vector3(15f, 0f, 0f);
            me.Pass(0.02f);
            Assert.AreEqual((1 << 1, false), (me.Team.Near, me.Team.IsHeard), "He speaks, but too far away to be understood.");
            me.Pass(0.2f);
            Assert.IsTrue(me.Team.IsTalking(1), "A gap between two words.");
            me.Pass(0.6f);
            Assert.AreEqual((0, false), (me.Team.Near, me.Team.IsTalking(1)));

            // A dead player goes on as a bot, and his voice comes from there.
            me.Hears(1, 0.4f, body: 4);
            Assert.AreEqual((1 << 4, 1 << 4), (me.Team.Near, 1 << me.Team[1].Body));
            me.Hears(1, 0.4f, manner: VoiceManner.Radio, body: 4);
            Assert.AreEqual((0, 1 << 4, true), (me.Team.Near, me.Team.Radio, me.Team.IsHeard), "Over the radio there is no distance.");
        }

        [Test]
        public void WithoutAMatchOnlyTheRoomIsHeard()
        {
            var me = new Listener { InMatch = false };
            me.Hears(1, 0.4f, manner: VoiceManner.Room);
            Assert.IsTrue(me.Team.IsTalking(1) && me.Team.IsHeard);
            me.Hears(2, 0.4f);
            Assert.IsFalse(me.Team.IsTalking(2), "The last words of a match that is not on the screen any more.");
        }

        [Test]
        public void VC03_AMutedPersonIsSilentOnThisMachineOnly()
        {
            var me = new Listener();
            var other = new Listener();
            Assert.Greater(me.Hears(1, 1f), 0.05f);
            me.Team.Mute(1, true);
            me.Pass(0.02f);
            Assert.AreEqual((true, false, 0), (me.Team.IsMuted(1), me.Team.IsTalking(1), me.Team.Near));
            int received = me.Team[1].Stream.Received;
            Assert.Less(me.Hears(1, 1f), 1e-4f);
            Assert.AreEqual(received, me.Team[1].Stream.Received, "It is not even unpacked.");
            Assert.Greater(other.Hears(1, 1f), 0.05f);
            Assert.Greater(me.Hears(2, 1f), 0.05f, "Nobody else is muted.");

            // He goes, somebody else takes the seat, and he comes back to another one.
            (me.People[1], me.People[3]) = (4, 2);
            Assert.IsTrue(me.Team.IsMuted(3) && !me.Team.IsMuted(1));
            Assert.Greater(me.Hears(1, 1f), 0.05f);
            Assert.IsNull(me.Team[3]);
            Assert.AreEqual(0f, me.Hears(3, 0.5f));
            me.Team.Mute(3, false);
            Assert.Greater(me.Hears(3, 1f), 0.05f);
            me.People[3] = 0;
            me.Team.Mute(3, true);
            Assert.IsFalse(me.Team.IsMuted(3), "A bot has no voice to mute.");
        }

        [Test]
        public void QuietAndLoudMicrophonesComeCloserTogether()
        {
            float Loudness(float amplitude) => new Listener().Hears(1, 6f, amplitude: amplitude);
            float quiet = Loudness(0.03f), usual = Loudness(0.15f), loud = Loudness(0.9f);
            Assert.Greater(quiet, 0.05f);
            Assert.Less(loud, 0.35f);
            Assert.Less(20f * Mathf.Log10(loud / quiet), 12f, "29.5 dB were between them.");
            Assert.That(usual, Is.InRange(quiet, loud));
            Assert.Greater(Loudness(0.9f), Loudness(0.45f), "Whoever is louder stays louder.");
        }

        [Test]
        public void TheSliderChangesTheOthersAtOnce()
        {
            var me = new Listener();
            var settings = new GameSettings();
            me.Team.Apply(settings);
            float full = me.Hears(1, 2f);
            settings.voiceVolume = 50;
            me.Team.Apply(settings);
            Assert.AreEqual(full * 0.25f, me.Hears(1, 2f), full * 0.03f);
            settings.voiceVolume = 0;
            me.Team.Apply(settings);
            Assert.Less(me.Hears(1, 2f), 1e-4f);
        }

        /// <summary>The same sentence near by and over the radio. The radio has to stay behind those who stand beside the player.</summary>
        [Test]
        public void TheRadioIsSofterThanAVoiceNearBy()
        {
            float Loudness(VoiceManner manner)
            {
                var team = new TeamVoices(_ => 2);
                var sound = new float[VoiceFormat.BlockSamples];
                var speech = new SyntheticVoice(4);
                var data = new float[1920];
                double now = 0.0;
                var sender = new VoiceSender((in VoicePacket packet) =>
                {
                    VoicePacket said = packet;
                    said.Manner = manner;
                    team.Hear(said, now);
                });
                for (int i = 0; i < 500; i++, now += 0.02)
                {
                    speech.Fill(sound);
                    sender.Add(sound, 120);
                    Array.Fill(data, 1f);
                    team[0]?.Stream.Read(data, 2, 48000, now);
                }
                (double energy, double samples) = team[0].Stream.Played;
                return 10f * Mathf.Log10((float)(energy / samples));
            }
            float near = Loudness(VoiceManner.Near), radio = Loudness(VoiceManner.Radio);
            TestContext.WriteLine("Near " + near.ToString("0.0") + " dB, radio " + radio.ToString("0.0") + " dB");
            Assert.That(near - radio, Is.InRange(2f, 8f));
        }

        // What it costs ----------------------------------------------------------------------------------

        [Test]
        public void VC05_TalkingAndHearingFiveOthersAllocatesNothing()
        {
            (Action<int> frames, Func<int> packets) = Crowd();
            frames(300);
            Assert.That(() => frames(300), Is.Not.AllocatingGCMemory());
            Assert.Greater(packets(), 5 * 200);
        }

        [Test]
        public void VC05_TheMainThreadHardlyNoticesFiveVoices()
        {
            (Action<int> frames, _) = Crowd();
            frames(600);
            double best = double.MaxValue, worst = 0.0;
            for (int i = 0; i < 10; i++)
            {
                var watch = System.Diagnostics.Stopwatch.StartNew();
                frames(300);
                double each = watch.Elapsed.TotalMilliseconds / 300;
                best = Math.Min(best, each);
                worst = Math.Max(worst, each);
            }
            TestContext.WriteLine("Five others speak and the player too: " + best.ToString("0.0000") + " to " + worst.ToString("0.0000") + " ms per frame on the main thread");
            // Other programs may take the processor away in between, so the best run counts.
            Assert.Less(best, 0.2);
        }

        /// <summary>Everything the main thread of a machine does for voices in a match, without Unity: its own microphone and five others who never stop.</summary>
        private static (Action<int> Frames, Func<int> Packets) Crowd()
        {
            var match = new BarkStage();
            var team = new TeamVoices(_ => 2);
            double now = 0.0;
            var settings = new SettingsStore(null);
            settings.Edit(s =>
            {
                s.micMode = MicMode.Open;
                s.voiceToTeam = true;
            });
            var voice = new PlayerVoice(settings, new TestMicrophone(Vowel(), () => now));
            int heard = 0;
            // The host gets every packet of the others over the line; here all of them say what the player says.
            voice.SpeakTo((in VoicePacket packet) =>
            {
                for (int seat = 1; seat < 6; seat++, heard++)
                {
                    VoicePacket said = packet;
                    said.Seat = said.Body = seat;
                    team.Hear(said, now);
                }
            });
            return (frames =>
            {
                for (int i = 0; i < frames; i++)
                {
                    now += Frame;
                    voice.Update(Frame, true, false, true);
                    voice.Speak(false, false);
                    team.Update(match, Vector3.zero, Frame, now);
                    bool sending = voice.View.Sending;
                    for (int seat = 0; seat < 6; seat++) sending |= team.IsTalking(seat) || team.IsMuted(seat);
                }
            }, () => heard);
        }

        // The table for testers --------------------------------------------------------------------------

        [Test]
        public void TheTableTellsWhenAndHowLoudAVoiceWasHeard()
        {
            string path = Folder + "table.csv";
            var me = new Listener();
            using (var log = new VoiceLog(path))
            {
                log.Update();
                log.Said(0, new VoicePacket { Number = 65535, Loudness = 200 });
                for (int i = 0; i < 25; i++)
                {
                    me.Hears(1, VoiceFormat.PacketSeconds);
                    log.Heard(1, me.Team[1]);
                    log.Heard(1, me.Team[1]);
                }
            }
            string[][] lines = File.ReadAllLines(path).Select(line => line.Split(',')).ToArray();
            string[] names = lines[0];
            Assert.IsTrue(lines.All(line => line.Length == names.Length), "Every line has every column.");
            string Of(string[] line, string name) => line[Array.IndexOf(names, name)];
            CollectionAssert.AreEqual(new[] { "said", "0", "65535", "200" }, new[] { Of(lines[1], "what"), Of(lines[1], "seat"), Of(lines[1], "number"), Of(lines[1], "loudness") });
            double utc = double.Parse(Of(lines[1], "utc"), System.Globalization.CultureInfo.InvariantCulture);
            Assert.AreEqual((DateTime.UtcNow - DateTime.UnixEpoch).TotalSeconds, utc, 5.0);
            string[][] heard = lines.Skip(2).ToArray();
            Assert.Greater(heard.Length, 15);
            CollectionAssert.AllItemsAreUnique(heard.Select(line => Of(line, "number")).ToArray(), "One line for every packet.");
            Assert.IsTrue(heard.All(line => Of(line, "what") == "heard" && Of(line, "manner") == "Near" && Of(line, "metres") == "2.00" && Of(line, "reach") == "16.00"));
            Assert.Greater(double.Parse(Of(heard.Last(), "rms"), System.Globalization.CultureInfo.InvariantCulture), 0.05);
            Assert.IsFalse(File.ReadAllText(path).Contains("Mai"), "No names.");
        }
    }
}
