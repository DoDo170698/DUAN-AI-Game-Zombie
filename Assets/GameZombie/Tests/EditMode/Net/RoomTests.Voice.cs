using System;
using System.Collections.Generic;
using System.Linq;
using GameZombie.Net;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace GameZombie.Tests
{
    /// <summary>Voices in a room: who hears whom, and what the host does not pass on.</summary>
    public partial class RoomTests
    {
        private const byte Whisper = 40, Talk = 120, Shout = 255;

        /// <summary>A room of six in the order of their seats. Seat 0 is the host.</summary>
        private sealed class Talkers
        {
            public readonly TestRoom Room;
            /// <summary>Voices that came in over the line of each seat, whatever the game does with them, and those that somebody hears.</summary>
            public readonly int[] OnTheLine = new int[6];
            public readonly List<VoicePacket>[] Heard = Enumerable.Range(0, 6).Select(_ => new List<VoicePacket>()).ToArray();
            public readonly Vector3[] Places = new Vector3[6];
            private readonly ushort[] _numbers = new ushort[6];
            private readonly float[] _next = new float[6];
            public readonly Dictionary<int, byte> Speaking = new Dictionary<int, byte>();
            private readonly byte[] _data = new byte[VoiceFormat.MostDataBytes];

            public Talkers(int guests = 5, bool mortal = false)
            {
                Room = new TestRoom { Mortal = mortal };
                Room.Host.Heard += (in VoicePacket packet) => Heard[0].Add(packet);
                for (int i = 1; i <= guests; i++)
                {
                    int seat = i;
                    Player player = Room.Enter("Bạn " + i);
                    player.Line.Received += (peer, packet, length) => OnTheLine[seat] += packet[0] == (byte)PacketKind.Voice ? 1 : 0;
                    player.Room.Heard += (in VoicePacket packet) => Heard[seat].Add(packet);
                    Room.Run(0.1f);
                    Assert.AreEqual(seat, player.Room.Seat);
                }
            }

            public void StartMatch()
            {
                Room.StartMatch();
                foreach (Player player in Room.Players) Room.Follow(player);
                Run(1.5f);
                Assert.IsFalse(Room.Host.Holds);
                Forget();
            }

            public void Forget()
            {
                Array.Clear(OnTheLine, 0, 6);
                foreach (List<VoicePacket> heard in Heard) heard.Clear();
            }

            public VoicePacket Packet(int seat, byte loudness) => new VoicePacket
            {
                Seat = seat, Number = ++_numbers[seat], Time = (ushort)(2 * _numbers[seat]), Loudness = loudness, Data = _data, Length = _data.Length
            };

            public void Say(int seat, byte loudness = Talk)
            {
                if (seat == 0) Room.Host.Say(Packet(0, loudness));
                else Room.Players[seat - 1].Room.Say(Packet(seat, loudness));
            }

            /// <summary>Everybody stays where they are put, and whoever is speaking sends 25 packets per second.</summary>
            public void Run(float seconds) => Room.Run(seconds, () =>
            {
                for (int id = 0; id < 6 && Room.Stage != null; id++) Room.Stage.Sim.Context.Survivors[id].Position = Places[id];
                foreach (KeyValuePair<int, byte> speaker in Speaking)
                {
                    if ((_next[speaker.Key] -= Frame) > 0f) continue;
                    _next[speaker.Key] += VoiceFormat.PacketSeconds;
                    Say(speaker.Key, speaker.Value);
                }
            });

            /// <summary>Who heard something in this time.</summary>
            public string WhoHears(int seat, byte loudness, float seconds = 0.5f)
            {
                Speaking.Clear();
                Run(1.5f);
                Forget();
                Speaking[seat] = loudness;
                Run(seconds);
                Speaking.Clear();
                Run(0.1f);
                for (int i = 1; i < 6; i++) Assert.AreEqual(Heard[i].Count, OnTheLine[i], "A voice on the line of seat " + i + " that it must not get.");
                return string.Concat(Enumerable.Range(0, 6).Where(i => Heard[i].Count > 0).Select(i => i.ToString()));
            }
        }

        [Test]
        public void InTheLobbyAllHearEachOther()
        {
            var room = new Talkers();
            Assert.AreEqual("12345", room.WhoHears(0, Whisper));
            Assert.AreEqual("01245", room.WhoHears(3, Whisper));
            foreach (int seat in new[] { 0, 1, 5 })
                foreach (VoicePacket packet in room.Heard[seat]) Assert.AreEqual((3, 3, VoiceManner.Room, Whisper), (packet.Seat, packet.Body, packet.Manner, packet.Loudness));
            CollectionAssert.AreEqual(Enumerable.Range(room.Heard[1][0].Number, room.Heard[1].Count), room.Heard[1].Select(packet => (int)packet.Number));
            Assert.GreaterOrEqual(room.Heard[1].Count, 12);
        }

        [Test]
        public void VC03_AVoiceGoesOnlyToThoseWhoAreNear()
        {
            var room = new Talkers();
            for (int id = 0; id < 6; id++) room.Places[id] = new Vector3(10f * id, 0f, 0f);
            room.StartMatch();
            Assert.AreEqual("0", room.WhoHears(1, Whisper).Replace("2", ""), "8 m and a little more.");
            Assert.AreEqual("2", room.WhoHears(1, Whisper).Replace("0", ""));
            Assert.AreEqual("023", room.WhoHears(1, Talk), "16 m and a little more.");
            Assert.AreEqual("0234", room.WhoHears(1, Shout), "28 m and a little more, but never beyond 32 m.");
            Assert.AreEqual("123", room.WhoHears(0, Shout));
            foreach (VoicePacket packet in room.Heard[1]) Assert.AreEqual((0, VoiceManner.Near, Shout), (packet.Body, packet.Manner, packet.Loudness));
            room.Places[2] = new Vector3(42.5f, 0f, 0f);
            Assert.AreEqual("034", room.WhoHears(1, Shout), "He has walked away.");
            // The end of a sentence is softer than its start and still belongs to it.
            room.Speaking[1] = Shout;
            room.Run(1f);
            room.Forget();
            room.Speaking[1] = 1;
            room.Run(0.3f);
            Assert.Greater(room.Heard[4].Count, 4);
            room.Run(3f);
            room.Forget();
            room.Run(0.5f);
            Assert.AreEqual(0, room.OnTheLine[4]);
        }

        [Test]
        public void TheDeadTakePartByRadio()
        {
            var room = new Talkers(mortal: true);
            for (int id = 0; id < 6; id++) room.Places[id] = new Vector3(100f * id, 0f, 0f);
            room.StartMatch();
            Assert.AreEqual("", room.WhoHears(1, Shout));
            for (int i = 0; i < 100 && room.Room.Stage.Sim.Survivor(1).Life != LifeState.Dead; i++) room.Room.Stage.Sim.Damage.DamageSurvivor(1, new DamageInfo { Source = DamageSource.Zombie, Amount = 100 });
            Assert.AreEqual("02345", room.WhoHears(1, Whisper));
            Assert.IsTrue(room.Heard[4].All(packet => packet.Manner == VoiceManner.Radio && packet.Body == 1));
            Assert.AreEqual("1", room.WhoHears(3, Whisper), "She hears the living, and they do not hear each other from here.");
            Assert.IsTrue(room.Heard[1].All(packet => packet.Manner == VoiceManner.Radio));
            room.Places[2] = room.Places[3] + new Vector3(3f, 0f, 0f);
            Assert.AreEqual("12", room.WhoHears(3, Whisper));
            Assert.AreEqual((VoiceManner.Radio, VoiceManner.Near), (room.Heard[1][0].Manner, room.Heard[2][0].Manner), "The same packet, to each in the right way.");
        }

        [Test]
        public void WhileAMatchLoadsAndAfterItsEndAllAreTogether()
        {
            var room = new Talkers(guests: 2, mortal: true);
            for (int id = 0; id < 6; id++) room.Places[id] = new Vector3(100f * id, 0f, 0f);
            room.Room.Host.StartMatch();
            Assert.AreEqual("02", room.WhoHears(1, Whisper), "The host loads the level.");
            room.Room.StartMatch();
            room.Room.Follow(room.Room.Players[0]);
            Assert.IsTrue(room.Room.Host.Holds);
            Assert.AreEqual("02", room.WhoHears(1, Whisper), "Somebody else does.");
            room.Room.Follow(room.Room.Players[1]);
            room.Run(1f);
            Assert.IsFalse(room.Room.Host.Holds);
            Assert.AreEqual("", room.WhoHears(1, Shout));
            for (int round = 0; round < 60; round++)
                for (int id = 0; id < 6; id++) room.Room.Stage.Sim.Damage.DamageSurvivor(id, new DamageInfo { Source = DamageSource.Zombie, Amount = 100 });
            room.Run(0.5f);
            Assert.AreEqual(MatchPhase.Ended, room.Room.Stage.Sim.Match.Phase);
            Assert.AreEqual("02", room.WhoHears(1, Whisper));
            Assert.AreEqual(VoiceManner.Room, room.Heard[2][0].Manner);
            room.Room.Host.ReturnToLobby();
            room.Room.Stage = null;
            Assert.AreEqual("12", room.WhoHears(0, Whisper));
        }

        [Test]
        public void WhoIsNotInTheMatchYetNeitherSpeaksNorHears()
        {
            var room = new Talkers(guests: 1);
            room.StartMatch();
            Player late = room.Room.Enter("Muộn");
            int heard = 0;
            late.Line.Received += (peer, packet, length) => heard += packet[0] == (byte)PacketKind.Voice ? 1 : 0;
            room.Run(0.3f);
            Assert.AreEqual(2, late.Room.Seat);
            room.Speaking[1] = Shout;
            room.Run(0.5f);
            Assert.AreEqual((0, true), (heard, room.Heard[0].Count > 0));
            room.Speaking.Clear();
            room.Forget();
            for (int i = 0; i < 20; i++)
            {
                late.Room.Say(room.Packet(2, Shout));
                room.Run(0.04f);
            }
            Assert.AreEqual((0, 0), (room.Heard[0].Count, room.OnTheLine[1]));
            room.Room.Follow(late);
            room.Run(1.5f);
            room.Speaking[1] = Shout;
            room.Run(0.5f);
            Assert.Greater(heard, 10);
        }

        [Test]
        public void VC04_ForgedRepeatedAndBrokenVoicesAreDropped()
        {
            var room = new Talkers();
            for (int id = 0; id < 6; id++) room.Places[id] = new Vector3(100f * id, 0f, 0f);
            room.StartMatch();
            Player liar = room.Room.Players[0];
            var data = new byte[1024];
            void Send(VoicePacket packet, int extra = 0, bool seal = true)
            {
                int length = packet.Write(data) + extra;
                liar.Line.Send(0, data, seal ? NetProtocol.Seal(data, length) : length + NetProtocol.ChecksumBytes);
            }
            int Heard() => room.Heard.Sum(heard => heard.Count) + room.OnTheLine.Sum();
            // The body and the manner are what the host says, not what is claimed.
            VoicePacket honest = room.Packet(1, Shout);
            honest.Manner = VoiceManner.Room;
            honest.Body = 4;
            Send(honest);
            room.Run(0.1f);
            Assert.AreEqual(0, Heard(), "She cannot speak to those who are far away.");
            room.Places[2] = room.Places[1];
            room.Run(0.1f);
            honest.Number++;
            Send(honest);
            room.Run(0.1f);
            Assert.AreEqual((1, 1, 1, VoiceManner.Near), (room.Heard[2].Count, room.Heard[2][0].Seat, room.Heard[2][0].Body, room.Heard[2][0].Manner));

            room.Forget();
            Send(honest);
            honest.Number -= 1;
            Send(honest);
            room.Run(0.1f);
            Assert.AreEqual(0, Heard(), "The same packets again.");
            honest.Number += 2;
            Send(honest, seal: false);
            for (int seat = 0; seat < 8; seat++)
            {
                VoicePacket forged = room.Packet(1, Shout);
                forged.Seat = seat;
                forged.Number = (ushort)(100 + seat);
                if (seat != 1) Send(forged);
            }
            Send(room.Packet(1, Shout), 1);
            Send(room.Packet(1, Shout), 500);
            VoicePacket empty = room.Packet(1, Shout);
            empty.Length = 0;
            Send(empty);
            room.Run(0.1f);
            Assert.AreEqual(0, Heard(), "In the name of others, too long or without a sound.");
            Assert.AreEqual(1, room.Room.Host.Match.SurvivorOf(liar.Line.Number), "Nobody loses the seat for it.");

            // An older one that only took a longer way is welcome, for a while.
            VoicePacket[] late = Enumerable.Range(0, 40).Select(_ => room.Packet(1, Shout)).ToArray();
            room.Run(1.5f);
            Send(late[39]);
            Send(late[37]);
            Send(late[8]);
            Send(late[2]);
            room.Run(0.1f);
            CollectionAssert.AreEqual(new[] { late[39].Number, late[37].Number, late[8].Number }, room.Heard[2].Select(packet => packet.Number));
        }

        [Test]
        public void VC04_AFloodOfVoicesHurtsNobody()
        {
            var room = new Talkers();
            room.StartMatch();
            Player loud = room.Room.Players[0];
            RemoteBrain commands = room.Room.Host.Match.BrainOf(loud.Line.Number);
            for (int second = 0; second < 5; second++)
            {
                loud.Brain.Command.Yaw = second * 20f;
                for (int i = 0; i < 60; i++)
                {
                    for (int copies = 0; copies < 8; copies++) loud.Room.Say(room.Packet(1, Talk));
                    room.Run(Frame);
                }
                Assert.AreEqual(second * 20f, commands.LastCommand.Yaw, 0.1f, "The commands of the same player still arrive.");
            }
            int most = 5 * new NetSettings().VoicePacketsPerSecond + new NetSettings().VoiceBurst + 5;
            Assert.That(room.Heard[2].Count, Is.InRange(100, most), "Of 2400.");
            Assert.AreEqual(0, room.Room.Host.Match.DroppedPackets);
            Assert.Greater(room.Room.Host.DroppedVoices, 2000);
            Assert.AreEqual(SeatHolder.Person, room.Room.Seats[1].Holder);
        }

        /// <summary>A line that brings packets from the same arrays again and again and forgets what is sent.</summary>
        private sealed class DeafLine : ITransport
        {
            public long Bytes;
            public event ReceivePacket Received;
            public event Action<int> Disconnected { add { } remove { } }
            public void Bring(int peer, byte[] packet, int length) => Received?.Invoke(peer, packet, length);
            public void Send(int peer, byte[] packet, int length) => Bytes += length;
            public void Poll(float dt) { }
            public void Drop(int peer) { }
            public void Dispose() { }
        }

        [Test]
        public void VC05_PassingVoicesOnAllocatesNothing()
        {
            var line = new DeafLine();
            var host = new RoomHost(line, 7ul, new BotConfig(), "Lan", WeaponId.Rifle);
            var packets = new byte[6][];
            for (int peer = 1; peer < 6; peer++)
            {
                packets[peer] = new byte[1024];
                line.Bring(peer, packets[peer], NetProtocol.Seal(packets[peer], new Enter { Version = NetProtocol.Version, RulesHash = 7ul, Name = "Bạn " + peer }.Write(packets[peer])));
            }
            int heard = 0;
            host.Heard += (in VoicePacket packet) => heard++;
            ushort number = 0;
            var data = new byte[VoiceFormat.MostDataBytes];
            void Speak(int frames)
            {
                for (int i = 0; i < frames; i++)
                {
                    number++;
                    for (int seat = 1; seat < 6; seat++)
                    {
                        var packet = new VoicePacket { Seat = seat, Number = number, Loudness = Talk, Data = data, Length = data.Length };
                        // Every third one is broken in some way.
                        int length = NetProtocol.Seal(packets[seat], packet.Write(packets[seat]));
                        if (number % 3 == 0) packets[seat][number % length] ^= 4;
                        line.Bring(seat, packets[seat], length);
                    }
                    host.Update(0.04f);
                }
            }
            host.Update(0.1f);
            Assert.AreEqual(6, host.State.People);
            Speak(100);
            long bytes = line.Bytes;
            Assert.That(() => Speak(100), Is.Not.AllocatingGCMemory());
            Assert.Greater(line.Bytes - bytes, 5 * 4 * 60 * 300);
            Assert.Greater(heard, 600);
            GC.KeepAlive(host);
        }

        [Test]
        public void ALineThatLosesTheMatchCarriesNoVoices()
        {
            var room = new Talkers(guests: 2);
            room.StartMatch();
            room.Speaking[1] = Talk;
            room.Run(3f);
            Assert.AreEqual(0f, room.Room.Host.Match.SenderOf(2).Lost);
            // The third packet of three never arrives.
            int count = 0;
            Wire line = room.Room.Players[1].Line;
            Func<int, Wire> way = room.Room.Line.Other;
            room.Room.Line.Other = peer => peer == line.Number && ++count % 3 == 0 ? null : way(peer);
            room.Run(3.5f);
            room.Forget();
            room.Run(1f);
            Assert.Greater(room.Room.Host.Match.SenderOf(2).Lost, 0.25f);
            Assert.AreEqual(0, room.OnTheLine[2]);
            Assert.Greater(room.Heard[0].Count, 20, "The others go on talking.");
            room.Room.Line.Other = way;
            room.Run(4f);
            room.Forget();
            room.Run(1f);
            Assert.Greater(room.OnTheLine[2], 20);
        }

        [Test]
        public void TheNextPlayerOnASeatIsNotTakenForTheLastOne()
        {
            var room = new Talkers(guests: 2);
            for (int i = 0; i < 30; i++)
            {
                room.Say(2);
                room.Run(0.04f);
            }
            room.Room.Players[1].Room.Dispose();
            room.Run(0.05f);
            Player next = room.Room.Enter("Mới");
            room.Run(0.1f);
            Assert.AreEqual(2, next.Room.Seat);
            room.Forget();
            // Begins to count anew, much lower than the player before.
            for (ushort number = 1; number < 6; number++)
            {
                next.Room.Say(new VoicePacket { Number = number, Loudness = Talk, Data = new byte[VoiceFormat.MostDataBytes], Length = VoiceFormat.MostDataBytes });
                room.Run(0.04f);
            }
            Assert.AreEqual(5, room.Heard[1].Count);
        }

        /// <summary>From one mouth to another ear over two lines and the host between them, in memory.</summary>
        [Test]
        public void VC01_SpeechArrivesAsItWasSpoken()
        {
            var room = new Talkers();
            var spoken = new List<float>();
            var heard = new List<float>();
            var stream = new VoiceStream();
            var voice = new SyntheticVoice(4);
            double now = 0.0;
            var sender = new VoiceSender((in VoicePacket packet) => room.Room.Players[0].Room.Say(packet));
            room.Room.Players[1].Room.Heard += (in VoicePacket packet) => stream.Add(packet, now);
            var block = new float[VoiceFormat.BlockSamples];
            var data = new float[VoiceFormat.BlockSamples];
            for (double seconds = 0.0; seconds < 20.0; seconds += Frame)
            {
                now += Frame;
                for (; spoken.Count + block.Length <= now * VoiceFormat.SampleRate; spoken.AddRange(block))
                {
                    voice.Fill(block);
                    sender.Add(block, block.Any(sample => Math.Abs(sample) > 1e-3f) ? Talk : (byte)0);
                }
                room.Run(Frame * 0.5f);
                for (; heard.Count + data.Length <= now * VoiceFormat.SampleRate; heard.AddRange(data))
                {
                    Array.Fill(data, 1f);
                    stream.Read(data, 1, VoiceFormat.SampleRate, heard.Count / (double)VoiceFormat.SampleRate);
                }
            }
            (double decibels, double worst, List<int> lags) = VoiceLab.Quality(spoken, heard, latest: 3200);
            TestContext.WriteLine("SNR over the line " + decibels.ToString("0.0") + " dB, worst tenth of a second " + worst.ToString("0.0") + " dB, " + lags.Min() / 16 + " to " + lags.Max() / 16 + " ms later");
            Assert.Greater(lags.Count, 60);
            Assert.GreaterOrEqual(decibels, 20.0);
            Assert.LessOrEqual(lags.Max(), 3200);
            Assert.AreEqual((0, 0), (stream.Lost, stream.Late));
        }

        /// <summary>Bytes per second as the transport counts them. UDP and IP add 28 for every packet.</summary>
        [Test]
        public void VC06_WhatVoicesCost()
        {
            var room = new Talkers();
            for (int id = 0; id < 6; id++) room.Places[id] = new Vector3(id, 0f, 0f);
            room.StartMatch();
            var toPeer = new long[7];
            long packets = 0, voices = 0, up = 0;
            Func<int, Wire> way = room.Room.Line.Other;
            foreach (Player player in room.Room.Players)
            {
                int seat = player.Room.Seat;
                player.Line.Received += (peer, packet, length) =>
                {
                    toPeer[seat] += length;
                    if (packet[0] != (byte)PacketKind.Voice) return;
                    packets++;
                    voices += length;
                };
            }
            room.Room.Line.Received += (peer, packet, length) => up += peer == 1 && packet[0] == (byte)PacketKind.Voice ? length : 0;
            void Measure(string what, params int[] speakers)
            {
                room.Speaking.Clear();
                foreach (int seat in speakers) room.Speaking[seat] = Talk;
                Array.Clear(toPeer, 0, toPeer.Length);
                packets = voices = up = 0;
                const float seconds = 10f;
                room.Run(seconds);
                TestContext.WriteLine(what + ": the host sends " + (toPeer.Sum() / seconds / 1024f).ToString("0.0") + " KB/s, of it voices " + (voices / seconds / 1024f).ToString("0.0") + " KB/s (" +
                    ((voices + 28 * packets) / seconds / 1024f).ToString("0.0") + " with headers) in " + (packets / seconds).ToString("0") + " packets/s; one speaking guest sends " + (up / seconds / 1024f).ToString("0.0") + " KB/s; a guest gets at most " +
                    (toPeer.Max() / seconds / 1024f).ToString("0.0") + " KB/s");
            }
            Measure("silence");
            Assert.AreEqual(0, voices);
            Measure("one of six talks", 1);
            Assert.That(up / 10f, Is.InRange(8000f, 8600f), "Per speaker.");
            Measure("three of six talk", 0, 1, 2);
            Assert.That(voices / 10f, Is.InRange(13 * 8000f, 13 * 8600f), "The host's own voice goes to five, each guest's to the four others.");
            Measure("all six talk", 0, 1, 2, 3, 4, 5);
        }

        [Test]
        public void VC07_VoicesDoNotChangeTheMatch()
        {
            ulong Play(bool voices)
            {
                var room = new Talkers();
                room.Room.StartMatch();
                foreach (Player player in room.Room.Players) room.Room.Follow(player);
                ulong hash = 14695981039346656037ul;
                for (int i = 0; i < 30; i++)
                {
                    foreach (Player player in room.Room.Players) player.Brain.Command = new SurvivorCommand { Yaw = i * 13f % 360f, Move = new Vector2(i % 3 - 1, 1f), Buttons = (CommandButtons)(i % 2) };
                    if (voices) for (int seat = 0; seat < 6; seat++) room.Speaking[seat] = (byte)(1 + i * 8);
                    foreach (int seat in room.Speaking.Keys.ToArray()) room.Say(seat, Shout);
                    room.Room.Run(0.5f, () =>
                    {
                        foreach (int seat in room.Speaking.Keys) room.Say(seat, room.Speaking[seat]);
                    });
                    MatchSimulation sim = room.Room.Stage.Sim;
                    void Mix(float value) => hash = (hash ^ (uint)BitConverter.ToInt32(BitConverter.GetBytes(value), 0)) * 1099511628211ul;
                    for (int id = 0; id < 6; id++)
                    {
                        Mix(sim.Survivor(id).Position.x);
                        Mix(sim.Survivor(id).Position.z);
                        Mix(sim.Survivor(id).Health);
                    }
                    for (int slot = 0; slot < sim.Zombies.Capacity; slot++)
                    {
                        ref readonly ZombieState zombie = ref sim.Zombies.Get(slot);
                        Mix((float)zombie.Mode);
                        Mix(zombie.Position.x);
                        Mix(zombie.Position.z);
                    }
                    Mix(sim.Match.Tick);
                }
                if (voices) Assert.Greater(room.Heard[3].Count, 100);
                return hash;
            }
            Assert.AreEqual(Play(false), Play(true));
        }
    }
}
