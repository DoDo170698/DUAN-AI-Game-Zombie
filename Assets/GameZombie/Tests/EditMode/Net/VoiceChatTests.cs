using System;
using System.Collections.Generic;
using System.Linq;
using GameZombie.Net;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace GameZombie.Tests
{
    /// <summary>A voice on its way: into packets, over a line of any quality, and out of a loudspeaker.</summary>
    public class VoiceChatTests
    {
        private const int Block = VoiceFormat.BlockSamples, Packet = VoiceFormat.PacketSamples;

        private static double Decibels(double ratio) => 10.0 * Math.Log10(ratio);

        /// <summary>Packets of a voice with their own copy of the data.</summary>
        private static List<VoicePacket> Record(Action<float[]> speak, int blocks, Func<int, byte> loudness = null, VoiceSender sender = null, List<VoicePacket> packets = null)
        {
            packets = packets ?? new List<VoicePacket>();
            sender = sender ?? new VoiceSender((in VoicePacket packet) => packets.Add(Copy(packet)));
            var block = new float[Block];
            for (int i = 0; i < blocks; i++)
            {
                speak(block);
                sender.Add(block, loudness == null ? (byte)120 : loudness(i));
            }
            return packets;
        }

        private static VoicePacket Copy(VoicePacket packet)
        {
            packet.Data = packet.Data.ToArray();
            return packet;
        }

        /// <summary>Plays as a loudspeaker of 16 kHz does that asks for 20 ms at a time.</summary>
        private static float[] Play(VoiceStream stream, double from, int blocks)
        {
            var all = new List<float>();
            for (int i = 0; i < blocks; i++)
            {
                float[] data = Enumerable.Repeat(1f, Block).ToArray();
                stream.Read(data, 1, VoiceFormat.SampleRate, from + i * 0.02);
                all.AddRange(data);
            }
            return all.ToArray();
        }

        // The codec -------------------------------------------------------------------------------

        [TestCase(1, -40f)]
        [TestCase(2, -20f)]
        [TestCase(3, -10f)]
        public void VC01_TheCodecKeepsWhatWasSaid(int seed, float level)
        {
            var voice = new SyntheticVoice(seed, level);
            IVoiceCodec codec = VoiceFormat.CreateCodec(), other = VoiceFormat.CreateCodec();
            var spoken = new float[Packet];
            var heard = new float[Packet];
            var data = new byte[VoiceFormat.MostDataBytes];
            double signal = 0.0, noise = 0.0;
            for (int i = 0; i < 500; i++)
            {
                voice.Fill(spoken);
                Assert.AreEqual(data.Length, codec.Encode(spoken, data, 0));
                Assert.IsTrue(other.Decode(data, 0, data.Length, heard, 0));
                for (int s = 0; s < Packet; s++)
                {
                    signal += spoken[s] * spoken[s];
                    noise += (spoken[s] - heard[s]) * (spoken[s] - heard[s]);
                }
            }
            TestContext.WriteLine("SNR of the codec " + Decibels(signal / noise).ToString("0.0") + " dB at " + level + " dB");
            Assert.GreaterOrEqual(Decibels(signal / noise), 20.0);
        }

        [Test]
        public void ACodecNeverTrustsWhatItGets()
        {
            IVoiceCodec codec = VoiceFormat.CreateCodec();
            var samples = new float[Packet];
            var data = new byte[VoiceFormat.MostDataBytes];
            for (int i = 0; i < Packet; i++) samples[i] = i % 7 == 0 ? float.NaN : i % 5 == 0 ? float.PositiveInfinity : i % 3 == 0 ? -1e30f : 1e30f;
            codec.Encode(samples, data, 0);
            var random = new SimRandom(3, RandomStream.Bot);
            for (int round = 0; round < 300; round++)
            {
                Assert.AreEqual(data[2] <= 88, codec.Decode(data, 0, data.Length, samples, 0));
                foreach (float sample in samples) Assert.That(sample, Is.InRange(-1f, 1f));
                for (int i = 0; i < data.Length; i++) data[i] = (byte)random.Range(0, 256);
                Array.Clear(samples, 0, samples.Length);
            }
            foreach (int length in new[] { 0, 1, 3, data.Length - 1, data.Length + 1 }) Assert.IsFalse(codec.Decode(new byte[data.Length + 1], 0, length, samples, 0));
        }

        // From the microphone into packets --------------------------------------------------------

        [Test]
        public void SilenceIsNotSentAndNoLetterIsLost()
        {
            // Two blocks of a voice, first soft and then loud enough to be noticed.
            int at = 0;
            void Speak(float[] block)
            {
                for (int i = 0; i < Block; i++) block[i] = at >= 9 && at < 12 ? 0.2f * (float)Math.Sin(0.2 * i) : 0f;
                at++;
            }
            List<VoicePacket> packets = Record(Speak, 40, i => i == 10 || i == 11 ? (byte)90 : (byte)0);
            CollectionAssert.AreEqual(new[] { 9, 11, 13, 15 }, packets.Select(packet => (int)packet.Time - 1), "From 20 ms before the first loud block until 120 ms after the last one.");
            CollectionAssert.AreEqual(new[] { 1, 2, 3, 4 }, packets.Select(packet => (int)packet.Number));
            CollectionAssert.AreEqual(new[] { 90, 90, 1, 1 }, packets.Select(packet => (int)packet.Loudness));
            var samples = new float[Packet];
            VoiceFormat.CreateCodec().Decode(packets[0].Data, 0, packets[0].Length, samples, 0);
            Assert.Greater(samples.Take(Block).Max(), 0.15f, "The start of the word.");
        }

        [Test]
        public void AfterStoppingNothingIsLeft()
        {
            var packets = new List<VoicePacket>();
            var sender = new VoiceSender((in VoicePacket packet) => packets.Add(Copy(packet)));
            Record(VoiceLab.Vowel(), 21, null, sender, packets);
            Assert.IsTrue(sender.IsSpeaking);
            int before = packets.Count;
            sender.Stop();
            Assert.IsFalse(sender.IsSpeaking);
            Assert.AreEqual(before, packets.Count, "Not even a farewell.");
            sender.Stop();
            Record(block => Array.Clear(block, 0, block.Length), 2, null, sender, packets);
            VoicePacket next = packets[before];
            Assert.AreEqual((packets[0].Clock + 1, packets[before - 1].Number + 1), ((int)next.Clock, (int)next.Number));
            var samples = new float[Packet];
            VoiceFormat.CreateCodec().Decode(next.Data, 0, next.Length, samples, 0);
            Assert.AreEqual(0f, samples.Max(sample => Math.Abs(sample)), "What was said before the stop never leaves.");
        }

        [Test]
        public void TheConstantOfACheapMicrophoneIsTakenOut()
        {
            Action<float[]> vowel = VoiceLab.Vowel(0.1f);
            List<VoicePacket> packets = Record(block =>
            {
                vowel(block);
                for (int i = 0; i < Block; i++) block[i] += 0.3f;
            }, 60);
            var samples = new float[Packet];
            VoiceFormat.CreateCodec().Decode(packets.Last().Data, 0, packets.Last().Length, samples, 0);
            Assert.AreEqual(0f, samples.Average(), 0.02f);
            foreach (float bad in new[] { float.NaN, float.NegativeInfinity, 1e30f })
                Assert.DoesNotThrow(() => Record(block => Array.Fill(block, bad), 10));
        }

        // Out of the loudspeaker -------------------------------------------------------------------

        /// <summary>A vowel has no quick changes, so whatever is much larger is a click.</summary>
        [TestCase(0.02f, 0f, 0f)]
        [TestCase(0.02f, 0.05f, 0.05f)]
        [TestCase(0.05f, 0.15f, 0.1f)]
        [TestCase(0.05f, 0.4f, 0.3f)]
        public void VC01_LossAndJitterMakeNoClicks(float delay, float jitter, float loss)
        {
            const float natural = 0.0178f;
            var lab = new VoiceLab { Delay = delay, Jitter = jitter, Loss = loss }.Run(20.0, VoiceLab.Vowel(seconds: 19.0));
            float step = VoiceLab.LargestStep(lab.Heard);
            int holes = 0;
            for (int i = 48000; i < 18 * 48000; i += 480) holes += lab.Heard.Skip(i).Take(480).All(sample => sample == 0f) ? 1 : 0;
            TestContext.WriteLine("jitter " + jitter * 1000f + " ms, loss " + loss * 100f + " %: largest step " + step.ToString("0.0000") + ", " + holes + " silent hundredths, received " + lab.Stream.Received + "/" + lab.Sent +
                ", late " + lab.Stream.Late + ", planned delay up to " + (lab.Planned.Max() * 1000f).ToString("0") + " ms, mouth to ear " + (lab.Delays.Average() * 1000f).ToString("0") + " ms");
            Assert.LessOrEqual(step, natural * 1.4f);
            Assert.AreEqual(loss > 0f, holes > 0, "The test must really lose something.");
            if (loss == 0f) Assert.AreEqual(0, lab.Stream.Lost + lab.Stream.Late);
            Assert.AreEqual(lab.Sent, lab.Stream.Received + lab.Stream.Lost + lab.Stream.Late, 3, "Only the last ones can get lost without a trace.");
            Assert.IsFalse(lab.Stream.IsTalking(20.0));
        }

        [Test]
        public void AHoleWithoutFadingWouldBeSeen()
        {
            var lab = new VoiceLab().Run(3.0, VoiceLab.Vowel());
            float[] torn = lab.Heard.ToArray();
            for (int hole = 60000; hole < torn.Length; hole += 9973) Array.Clear(torn, hole, Math.Min(1920, torn.Length - hole));
            Assert.Greater(VoiceLab.LargestStep(torn), 0.1f);
        }

        [TestCase(48000, 1024, 60)]
        [TestCase(48000, 512, 144)]
        [TestCase(44100, 1024, 60)]
        [TestCase(48000, 1024, 30)]
        public void VC02_ACalmLineIsHeardWithinAFifthOfASecond(int rate, int block, int frames)
        {
            var lab = new VoiceLab { Delay = 0.001f, Rate = rate, Block = block, FramesPerSecond = frames }.Run(30.0, new SyntheticVoice(5).Fill);
            TestContext.WriteLine(rate + " Hz, blocks of " + block + ", " + frames + " fps: mouth to ear " + (lab.Delays.Average() * 1000f).ToString("0") + " ms, " + (lab.Delays.Min() * 1000f).ToString("0") + " to " + (lab.Delays.Max() * 1000f).ToString("0"));
            Assert.AreEqual(lab.Sent, lab.Stream.Received);
            Assert.GreaterOrEqual(lab.Delays.Count, lab.Sent - 3, "Every packet is played.");
            Assert.LessOrEqual(lab.Delays.Max(), 0.2f);
        }

        [Test]
        public void TheDelayFollowsTheLine()
        {
            var calm = new VoiceLab { Delay = 0.02f, Jitter = 0.01f }.Run(20.0, VoiceLab.Vowel());
            var poor = new VoiceLab { Delay = 0.02f, Jitter = 0.2f }.Run(20.0, VoiceLab.Vowel());
            Assert.Less(calm.Planned.Skip(600).Average(), 0.08f);
            Assert.Greater(poor.Planned.Skip(600).Average(), 0.12f);
            Assert.LessOrEqual(poor.Planned.Max(), VoiceStream.LongestDelay);
            Assert.LessOrEqual(poor.Stream.Late, poor.Sent / 50);
            // The line gets better in the middle of a sentence.
            poor.Jitter = 0.01f;
            poor.Run(15.0, VoiceLab.Vowel());
            Assert.Less(poor.Planned.Last(), 0.09f);
            Assert.Less(poor.Delays.Last(), poor.Delays.Take(400).Average() - 0.03f);
        }

        /// <summary>Loading or a hiccup of the graphics: the packets come all at once, much too late.</summary>
        [Test]
        public void AStallOfTheListenerIsMadeUpFor()
        {
            var lab = new VoiceLab { ListenerStalls = (5.0, 5.7) }.Run(12.0, VoiceLab.Vowel());
            float before = lab.Delays.Take(100).Average(), after = lab.Delays.Skip(lab.Delays.Count - 50).Average();
            TestContext.WriteLine("before " + (before * 1000f).ToString("0") + " ms, longest " + (lab.Delays.Max() * 1000f).ToString("0") + " ms, six seconds later " + (after * 1000f).ToString("0") + " ms, late " + lab.Stream.Late);
            Assert.LessOrEqual(lab.Delays.Max(), before + 0.16f);
            Assert.LessOrEqual(after, before + 0.05f);
            Assert.LessOrEqual(VoiceLab.LargestStep(lab.Heard), 0.025f);
        }

        [TestCase(0.002)]
        [TestCase(-0.002)]
        public void ClocksThatDriftApartAreNoProblem(double drift)
        {
            var lab = new VoiceLab { Drift = drift }.Run(60.0, VoiceLab.Vowel());
            TestContext.WriteLine("drift " + drift + ": " + (lab.Delays.Min() * 1000f).ToString("0") + " to " + (lab.Delays.Max() * 1000f).ToString("0") + " ms, at the end " + (lab.Delays.Last() * 1000f).ToString("0"));
            Assert.AreEqual(lab.Sent, lab.Stream.Received);
            Assert.LessOrEqual(lab.Delays.Max() - lab.Delays.Min(), 0.09f);
            for (int i = 48000; i + 480 < lab.Heard.Count; i += 480) Assert.IsFalse(lab.Heard.Skip(i).Take(480).All(sample => sample == 0f), "A gap after " + i / 48000f + " s.");
        }

        [Test]
        public void OrderIsRestoredAndCopiesAreIgnored()
        {
            List<VoicePacket> packets = Record(VoiceLab.Vowel(), 20);
            Assert.AreEqual(10, packets.Count);
            var stream = new VoiceStream();
            var played = new List<int>();
            var heard = new List<float>();
            // Which packets arrive after so many times 20 ms. Without a delay it would be every second one.
            var arrivals = new Dictionary<int, int[]>
            {
                [0] = new[] { 0, 0 }, [4] = new[] { 2, 1 }, [5] = new[] { 2 }, [6] = new[] { 3, 0 }, [10] = new[] { 5 }, [11] = new[] { 4, 5 }, [12] = new[] { 6 }, [14] = new[] { 7 },
                [16] = new[] { 8, 7 }, [18] = new[] { 9 }, [19] = new[] { 1, 9 }
            };
            for (int i = 0; i < 40; i++)
            {
                double now = 10.0 + i * 0.02;
                if (arrivals.TryGetValue(i, out int[] fresh)) foreach (int packet in fresh) stream.Add(packets[packet], now);
                heard.AddRange(Play(stream, now, 1));
                if (stream.Playing.At >= 10.0 && (played.Count == 0 || played.Last() != stream.Playing.Number)) played.Add(stream.Playing.Number);
                if (i < 22 || i > 28) Assert.AreEqual(i < 22, stream.IsTalking(now), "After " + i * 20 + " ms.");
            }
            Assert.AreEqual((10, 0, 0), (stream.Received, stream.Lost, stream.Late));
            CollectionAssert.AreEqual(Enumerable.Range(1, 10), played);
            int first = heard.FindIndex(sample => sample != 0f), last = heard.FindLastIndex(sample => sample != 0f);
            Assert.AreEqual(10 * Packet, last - first, 500, "Without a gap, a little faster at most.");
            Assert.LessOrEqual(VoiceLab.LargestStep(heard), 0.06f);
        }

        [Test]
        public void AnotherFormatIsNotPlayed()
        {
            List<VoicePacket> packets = Record(VoiceLab.Vowel(), 11);
            var stream = new VoiceStream();
            VoicePacket odd = packets[0];
            odd.Codec = 3;
            stream.Add(odd, 1.0);
            odd = packets[1];
            odd.Data = packets[1].Data.ToArray();
            odd.Data[2] = 200;
            stream.Add(odd, 1.0);
            odd = packets[2];
            odd.Length = 40;
            stream.Add(odd, 1.0);
            Assert.AreEqual(0, stream.Received);
            Assert.IsTrue(Play(stream, 1.0, 30).All(sample => sample == 0f));
        }

        [Test]
        public void ANewMicrophoneIsHeardLikeTheOldOne()
        {
            var packets = new List<VoicePacket>();
            var sender = new VoiceSender((in VoicePacket packet) => packets.Add(Copy(packet)));
            Record(VoiceLab.Vowel(), 200, null, sender, packets);
            int first = packets.Count;
            sender.Stop();
            Record(VoiceLab.Vowel(), 30, null, sender, packets);
            var stream = new VoiceStream();
            double Feed(int from, int to, double at)
            {
                for (int i = from; i < to; i++, at += 0.04)
                {
                    stream.Add(packets[i], at);
                    Play(stream, at, 2);
                }
                return at;
            }
            Feed(first - 10, first, 5.0);
            // Its clock says that this is long before the last packet.
            Feed(first, first + 5, 5.6);
            Assert.AreEqual((15, 0, 0), (stream.Received, stream.Lost, stream.Late));
            Assert.AreEqual(packets[first + 4].Number, stream.Playing.Number + 1, 1);
            stream.Add(packets[first - 11], 5.9);
            Assert.AreEqual(15, stream.Received, "A straggler from the old one.");
        }

        /// <summary>His game has started anew, so all of its counters have too, and one of eight clocks is the old one.</summary>
        [TestCase(0.3)]
        [TestCase(1.5)]
        [TestCase(5.0)]
        public void WhoComesBackAtOnceIsHeardAtOnce(double pause)
        {
            List<VoicePacket> packets = Record(VoiceLab.Vowel(), 2000);
            var stream = new VoiceStream();
            double now = 5.0;
            float Feed(int from, int to)
            {
                float loudest = 0f;
                for (int i = from; i < to; i++, now += 0.04)
                {
                    stream.Add(packets[i], now);
                    loudest = Play(stream, now, 2).Max();
                }
                return loudest;
            }
            Assert.Greater(Feed(packets.Count - 50, packets.Count), 0.05f);
            now += pause;
            // Less than a second after the last word nobody can tell his first packets from late ones.
            Feed(0, pause < 1.0 ? 25 : 8);
            Assert.Greater(Feed(pause < 1.0 ? 25 : 8, 60), 0.05f);
            Assert.LessOrEqual(stream.Delay, VoiceStream.LongestDelay);
            int late = stream.Late;
            Feed(60, 100);
            Assert.AreEqual(late, stream.Late);
        }

        [Test]
        public void ARadioCarriesTheMiddleOnly()
        {
            float Loudness(double hertz)
            {
                long at = 0;
                List<VoicePacket> packets = Record(block =>
                {
                    for (int i = 0; i < Block; i++, at++) block[i] = 0.05f * (float)Math.Sin(2.0 * Math.PI * hertz * at / VoiceFormat.SampleRate);
                }, 21);
                var stream = new VoiceStream();
                for (int i = 0; i < 10; i++)
                {
                    VoicePacket packet = packets[i];
                    packet.Manner = VoiceManner.Radio;
                    stream.Add(packet, 1.0);
                }
                return Play(stream, 1.0, 14).Skip(2000).Max();
            }
            float middle = Loudness(1200.0);
            Assert.Greater(middle, 0.06f);
            Assert.Less(Loudness(120.0), middle * 0.25f);
            Assert.Less(Loudness(6500.0), middle * 0.25f);
        }

        [Test]
        public void VC05_TalkingAllocatesNothing()
        {
            var streams = Enumerable.Range(0, 5).Select(_ => new VoiceStream()).ToArray();
            double now = 0.0;
            var sender = new VoiceSender((in VoicePacket packet) =>
            {
                foreach (VoiceStream stream in streams) stream.Add(packet, now);
            });
            var block = new float[Block];
            var data = new float[2048];
            Action<float[]> speak = VoiceLab.Vowel();
            void Run(int blocks)
            {
                for (int i = 0; i < blocks; i++, now += 0.02)
                {
                    speak(block);
                    sender.Add(block, 100);
                    foreach (VoiceStream stream in streams) stream.Read(data, 2, 48000, now);
                }
            }
            Run(100);
            Assert.That(() => Run(200), Is.Not.AllocatingGCMemory());
            Assert.AreEqual(149, streams[4].Received, 1);
        }

        // The packet ---------------------------------------------------------------------------------

        [Test]
        public void APacketArrivesAsItWasSent()
        {
            var sent = new VoicePacket
            {
                Seat = 5, Body = 3, Manner = VoiceManner.Radio, Clock = 6, Codec = 5, Number = 54321, Time = 65535, Loudness = 201, Data = Enumerable.Range(0, 400).Select(i => (byte)i).ToArray(), At = 17,
                Length = VoiceFormat.MostDataBytes
            };
            var packet = new byte[VoicePacket.MostBytes];
            int length = NetProtocol.Seal(packet, sent.Write(packet));
            Assert.AreEqual(VoicePacket.MostBytes, length);
            Assert.IsTrue(NetProtocol.TryOpen(packet, length, out PacketKind kind, out _) && kind == PacketKind.Voice);
            Assert.IsTrue(VoicePacket.TryRead(packet, length, out VoicePacket read));
            Assert.AreEqual((sent.Seat, sent.Body, sent.Manner, sent.Clock, sent.Codec, sent.Number, sent.Time, sent.Loudness), (read.Seat, read.Body, read.Manner, read.Clock, read.Codec, read.Number, read.Time, read.Loudness));
            CollectionAssert.AreEqual(sent.Data.Skip(17).Take(sent.Length), read.Data.Skip(read.At).Take(read.Length));
            // Any bytes give a packet that is safe to use, or none.
            var random = new SimRandom(8, RandomStream.Bot);
            for (int round = 0; round < 5000; round++)
            {
                for (int i = 0; i < packet.Length; i++) packet[i] = (byte)random.Range(0, 256);
                length = random.Range(0, packet.Length + 1);
                if (!VoicePacket.TryRead(packet, length, out read)) continue;
                Assert.IsTrue(read.Seat < 6 && read.Body < 6 && read.Manner <= VoiceManner.Room && read.Codec < 8 && read.Clock < 8 && read.Length > 0 && read.At + read.Length <= length);
            }
        }
    }
}
