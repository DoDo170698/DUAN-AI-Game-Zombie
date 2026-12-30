using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using GameZombie.Net;
using NUnit.Framework;

namespace GameZombie.Tests
{
    /// <summary>A line on which somebody sits who reads, keeps, changes and repeats everything.</summary>
    public sealed class SealedLineTests
    {
        private const float Frame = 1f / 60f;
        private static readonly byte[] Code = Enumerable.Range(1, 32).Select(i => (byte)i).ToArray(), OtherCode = Enumerable.Range(2, 32).Select(i => (byte)i).ToArray();

        /// <summary>One end of the line in between. The test carries the packets.</summary>
        private sealed class Tap : ITransport
        {
            public readonly List<(int Peer, byte[] Data)> Out = new List<(int, byte[])>();
            public readonly List<int> Dropped = new List<int>();
            public event ReceivePacket Received;
            public event Action<int> Disconnected;
            public void Send(int peer, byte[] packet, int length) => Out.Add((peer, packet.Take(length).ToArray()));
            public void Drop(int peer) => Dropped.Add(peer);
            public void Poll(float dt) { }
            public void Dispose() { }
            public void Lose(int peer) => Disconnected?.Invoke(peer);
            public void Give(int peer, byte[] packet)
            {
                var buffer = new byte[2048];
                packet.CopyTo(buffer, 0);
                Received?.Invoke(peer, buffer, packet.Length);
            }
        }

        private sealed class Pair
        {
            public readonly Tap HostTap = new Tap(), ClientTap = new Tap();
            public readonly SealedLine Host, Client;
            public readonly List<(int Peer, string Text)> AtHost = new List<(int, string)>();
            public readonly List<string> AtClient = new List<string>();
            /// <summary>Everything that went over the line.</summary>
            public readonly List<byte[]> Seen = new List<byte[]>();
            public int Peer = 1;
            /// <summary>Somebody in between: gets every packet and returns what is passed on.</summary>
            public Func<byte[], byte[]> Up = data => data, Down = data => data;

            public Pair(byte[] hostCode = null, byte[] clientCode = null)
            {
                Host = new SealedLine(HostTap, true, hostCode);
                Client = new SealedLine(ClientTap, false, clientCode);
                Host.Received += (peer, packet, length) => AtHost.Add((peer, Encoding.ASCII.GetString(packet, 0, length)));
                Client.Received += (peer, packet, length) => AtClient.Add(Encoding.ASCII.GetString(packet, 0, length));
            }

            public void Carry()
            {
                (int, byte[] Data)[] up = ClientTap.Out.ToArray(), down;
                ClientTap.Out.Clear();
                foreach ((int _, byte[] data) in up)
                {
                    Seen.Add(data);
                    if (Up(data) is byte[] passed) HostTap.Give(Peer, passed);
                }
                down = HostTap.Out.ToArray();
                HostTap.Out.Clear();
                foreach ((int peer, byte[] data) in down)
                {
                    Seen.Add(data);
                    if (peer == Peer && Down(data) is byte[] passed) ClientTap.Give(0, passed);
                }
            }

            public void Run(float seconds)
            {
                for (float left = seconds; left > 0f; left -= Frame)
                {
                    Client.Poll(Frame);
                    Carry();
                    Host.Poll(Frame);
                }
            }

            public void ClientSays(string text) => Client.Send(0, Encoding.ASCII.GetBytes(text), text.Length);
            public void HostSays(string text) => Host.Send(Peer, Encoding.ASCII.GetBytes(text), text.Length);

            /// <summary>Both hear each other now.</summary>
            public void ExpectOpen()
            {
                AtHost.Clear();
                AtClient.Clear();
                ClientSays("up");
                Carry();
                HostSays("down");
                Carry();
                Assert.That(AtHost, Is.EqualTo(new[] { (Peer, "up") }));
                Assert.That(AtClient, Is.EqualTo(new[] { "down" }));
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Line_CarriesPacketsNobodyElseCanRead(bool withCode)
        {
            var pair = withCode ? new Pair(Code, Code) : new Pair();
            pair.Run(0.1f);
            pair.ExpectOpen();
            pair.AtHost.Clear();
            string secret = "Somebody sits in the lobby. " + new string('x', 1172);
            pair.ClientSays(secret);
            pair.ClientSays(secret);
            pair.Carry();
            Assert.That(pair.AtHost, Is.EqualTo(new[] { (1, secret), (1, secret) }));
            byte[][] sent = pair.Seen.Where(data => data.Length > 1000).ToArray();
            Assert.That(sent.Select(data => data.Length), Is.EqualTo(new[] { 1221, 1221 }), "Still one packet on every road, IPv6 too.");
            Assert.That(sent[0].Skip(5).Zip(sent[1].Skip(5), (a, b) => a == b).Count(same => same), Is.LessThan(40), "The same words look different every time.");
            foreach (byte[] data in pair.Seen) Assert.That(Encoding.ASCII.GetString(data), Does.Not.Contain("lobby").And.Not.Contain("xxxx"));
        }

        [Test]
        public void Line_OpensOnlyWithTheSameCode()
        {
            var wrong = new Pair(Code, OtherCode);
            wrong.Run(1f);
            wrong.ClientSays("hello");
            wrong.Carry();
            Assert.That((wrong.AtHost.Count, wrong.HostTap.Out.Count, wrong.Client.NeedsCode), Is.EqualTo((0, 0, false)));

            // The host still works the key out when the first hello comes.
            var late = new Pair(null, Code);
            late.Run(0.5f);
            late.Host.Code = Code;
            late.Run(0.5f);
            late.ExpectOpen();

            // Whoever thinks that a code is in the game does not talk to a host who knows none.
            var none = new Pair(null, Code);
            none.Run(1f);
            Assert.That(none.Seen.Count(data => data[0] == 0xD2), Is.Zero);
        }

        [Test]
        public void Line_TellsAStrangerFromAfarThatACodeIsNeeded()
        {
            var pair = new Pair(Code);
            bool near = false;
            pair.Host.IsWelcome = _ => near;
            pair.Run(0.5f);
            Assert.That(pair.Client.NeedsCode, Is.True);
            pair.ClientSays("hello");
            pair.Carry();
            Assert.That(pair.AtHost, Is.Empty);
            near = true;
            pair.Run(0.5f);
            pair.ExpectOpen();
        }

        /// <summary>Version 0.6 did not seal its lines. Such a game hears at least that it is too old, and nothing else.</summary>
        [Test]
        public void Line_TellsAnOldGameWhyItCannotComeIn()
        {
            var pair = new Pair();
            using var room = new RoomHost(pair.Host, 7ul, "Lan");
            pair.Host.AnswerPlain = room.AnswerOldVersion;
            var packet = new byte[NetProtocol.MaxClientPacketBytes];
            byte[] Enter(ushort version) => packet.Take(NetProtocol.Seal(packet, new Enter { Version = version, RulesHash = 7ul, Name = "Mai", Wish = GameZombie.Net.Enter.NoWish }.Write(packet))).ToArray();
            pair.HostTap.Give(5, Enter(NetProtocol.Version - 1));
            (int peer, byte[] answer) = pair.HostTap.Out.Single();
            Assert.That(peer, Is.EqualTo(5));
            Assert.That(NetProtocol.TryOpen(answer, answer.Length, out PacketKind kind, out BitReader reader), Is.True);
            Assert.That((kind, (RejectCode)reader.Read(8)), Is.EqualTo((PacketKind.Reject, RejectCode.Version)));

            pair.HostTap.Give(5, Enter(NetProtocol.Version));
            pair.HostTap.Give(5, new byte[] { 1, 2, 3 });
            Assert.That(pair.HostTap.Out.Count, Is.EqualTo(1), "This version has no reason to speak openly.");
            Assert.That(room.State.People, Is.EqualTo(1));
        }

        /// <summary>Somebody on the way puts keys of his own into the packets. Without a code he would read everything; with one nobody talks to him.</summary>
        [Test]
        public void Line_WithACodeKeepsOutWhoeverSitsInBetween()
        {
            var pair = new Pair(Code, Code);
            byte[] own = X25519.PublicKey(X25519.NewPrivateKey());
            pair.Up = data =>
            {
                if (data[0] == 0xD1) own.CopyTo(data, 3);
                return data;
            };
            pair.Run(1f);
            Assert.That(pair.Seen.Count(data => data[0] == 0xD2), Is.Zero, "The host does not answer a changed hello.");
            pair.Up = data => data;
            pair.Down = data =>
            {
                if (data[0] == 0xD2) own.CopyTo(data, 1);
                return data;
            };
            pair.Run(1f);
            pair.ClientSays("hello");
            pair.Carry();
            Assert.That(pair.AtHost, Is.Empty, "The client does not take a changed answer.");
            pair.Down = data => data;
            pair.Run(1f);
            pair.ExpectOpen();
        }

        [Test]
        public void Packet_IsTakenOnceAndUnchanged()
        {
            var pair = new Pair(Code, Code);
            pair.Run(0.1f);
            pair.ExpectOpen();
            pair.AtHost.Clear();
            pair.ClientSays("pay once");
            byte[] packet = pair.ClientTap.Out[0].Data;
            pair.ClientTap.Out.Clear();
            for (int i = 0; i < packet.Length; i++)
            {
                packet[i] ^= 1;
                pair.HostTap.Give(1, packet);
                packet[i] ^= 1;
            }
            for (int length = 0; length < packet.Length; length++) pair.HostTap.Give(1, packet.Take(length).ToArray());
            Assert.That(pair.AtHost, Is.Empty);
            for (int copies = 0; copies < 3; copies++) pair.HostTap.Give(1, packet);
            Assert.That(pair.AtHost, Is.EqualTo(new[] { (1, "pay once") }));
        }

        [Test]
        public void Packets_MayComeInAnotherOrder()
        {
            var pair = new Pair();
            pair.Run(0.1f);
            pair.ExpectOpen();
            pair.AtHost.Clear();
            for (int i = 0; i < 100; i++) pair.ClientSays(i.ToString());
            byte[][] sent = pair.ClientTap.Out.Select(packet => packet.Data).ToArray();
            pair.ClientTap.Out.Clear();
            pair.HostTap.Give(1, sent[60]);
            for (int i = 0; i < 60; i++) pair.HostTap.Give(1, sent[i]);
            pair.HostTap.Give(1, sent[99]);
            // Too old by now: it could just as well be a copy.
            pair.HostTap.Give(1, sent[61 - 27]);
            pair.HostTap.Give(1, sent[98]);
            Assert.That(pair.AtHost.Select(got => got.Text), Is.EqualTo(new[] { "60" }.Concat(Enumerable.Range(0, 60).Select(i => i.ToString())).Concat(new[] { "99", "98" })));
            pair.AtHost.Clear();
            foreach (byte[] packet in sent) pair.HostTap.Give(1, packet);
            Assert.That(pair.AtHost.Select(got => got.Text), Is.EqualTo(Enumerable.Range(61, 37).Select(i => i.ToString())), "Only what has not come yet.");
        }

        /// <summary>Old hellos and answers of the same line do not disturb it.</summary>
        [Test]
        public void Line_SurvivesEverythingThatIsSentAgain()
        {
            var pair = new Pair(Code, Code);
            pair.Run(0.1f);
            pair.ExpectOpen();
            byte[][] seen = pair.Seen.ToArray();
            for (int round = 0; round < 3; round++)
            {
                foreach (byte[] packet in seen)
                {
                    pair.HostTap.Give(1, packet);
                    pair.ClientTap.Give(0, packet);
                }
                pair.HostTap.Out.Clear();
                pair.ExpectOpen();
            }
        }

        /// <summary>The client is seen at another address, for example after its router has started anew: for the host it is somebody new.</summary>
        [Test]
        public void Line_ComesBackAfterABreak()
        {
            var pair = new Pair(Code, Code);
            pair.Run(0.1f);
            pair.ExpectOpen();
            pair.Peer = 2;
            pair.ClientSays("is anybody there");
            pair.Carry();
            Assert.That(pair.AtHost.Count, Is.EqualTo(1), "Nobody can read this any more.");
            pair.Run(2.5f);
            pair.ExpectOpen();
            pair.Host.Drop(2);
            Assert.That(pair.HostTap.Dropped, Is.EqualTo(new[] { 2 }));
            pair.HostSays("gone");
            Assert.That(pair.HostTap.Out, Is.Empty);
        }

        /// <summary>While the key changes, packets with the old one are still good on both ends.</summary>
        [Test]
        public void Line_LosesNothingWhileTheKeyChanges()
        {
            var pair = new Pair();
            pair.Run(0.1f);
            pair.ExpectOpen();
            byte[] answer = null;
            pair.Down = data =>
            {
                if (data[0] != 0xD2) return data;
                answer = data;
                return null;
            };
            pair.Run(2.2f);
            Assert.That(answer, Is.Not.Null);
            pair.ExpectOpen();
            pair.ClientTap.Give(0, answer);
            pair.Down = data => data;
            pair.HostSays("old key");
            pair.Carry();
            Assert.That(pair.AtClient.Last(), Is.EqualTo("old key"));
            pair.ExpectOpen();
        }

        [Test]
        public void Line_ReportsWhatTheOneBelowReports()
        {
            var pair = new Pair();
            var lost = new List<int>();
            pair.Host.Disconnected += lost.Add;
            pair.Run(0.1f);
            pair.HostTap.Lose(1);
            Assert.That(lost, Is.EqualTo(new[] { 1 }));
        }

        [Test]
        public void Noise_DoesNoHarm()
        {
            var pair = new Pair(Code, Code);
            pair.Run(0.1f);
            pair.ExpectOpen();
            var random = new Random(11);
            for (int i = 0; i < 5000; i++)
            {
                var noise = new byte[random.Next(1, 200)];
                random.NextBytes(noise);
                noise[0] = (byte)(0xD0 + i % 6);
                pair.HostTap.Give(i % 2 + 1, noise);
                pair.ClientTap.Give(0, noise);
            }
            pair.HostTap.Out.Clear();
            pair.ExpectOpen();
        }

        /// <summary>The page of the microphone promises it: whoever listens on the way hears no voice.</summary>
        [Test]
        public void Room_SendsNoVoiceInTheOpen()
        {
            var pair = new Pair();
            var host = new RoomHost(pair.Host, 7ul, "A");
            var guest = new RoomClient(pair.Client, 7ul, "B");
            byte[] sound = Enumerable.Range(0, VoiceFormat.MostDataBytes).Select(i => (byte)(i * 73 + (i >> 3))).ToArray();
            var heard = new List<byte[]>();
            HandleVoice listen = (in VoicePacket packet) => heard.Add(packet.Data.Skip(packet.At).Take(packet.Length).ToArray());
            host.Heard += listen;
            guest.Heard += listen;
            for (int frame = 0; frame < 120; frame++)
            {
                guest.Update(Frame);
                pair.Carry();
                host.Update(Frame);
                if (frame != 60) continue;
                var said = new VoicePacket { Number = 1, Time = 2, Loudness = 120, Data = sound, Length = sound.Length };
                guest.Say(said);
                host.Say(said);
            }
            Assert.That(heard, Is.EqualTo(new[] { sound, sound }), "Both have heard the other one.");
            string part = BitConverter.ToString(sound, 40, 8);
            foreach (byte[] packet in pair.Seen)
            {
                Assert.That(packet[0], Is.InRange(0xD1, 0xD3), "Nothing goes around the seal.");
                Assert.That(BitConverter.ToString(packet), Does.Not.Contain(part));
            }
        }

        /// <summary>A match sends hundreds of packets a second.</summary>
        [Test]
        public void Packets_LeaveNoGarbage()
        {
            var pair = new Pair();
            pair.Run(0.1f);
            pair.ExpectOpen();
            byte[] text = new byte[1200];
            var quiet = new Echo();
            SealedLine host = new SealedLine(quiet, true), client = new SealedLine(quiet.Other, false);
            for (int i = 0; i < 30; i++)
            {
                client.Poll(Frame);
                host.Poll(Frame);
            }
            int got = 0;
            host.Received += (peer, packet, length) => got += length;
            for (int i = 0; i < 100; i++) client.Send(0, text, text.Length);
            int before = GC.CollectionCount(0);
            for (int i = 0; i < 20000; i++) client.Send(0, text, text.Length);
            Assert.That(got, Is.EqualTo(20100 * 1200));
            Assert.That(GC.CollectionCount(0) - before, Is.Zero, "24 MB went by without a single collection.");
        }

        /// <summary>Hands every packet straight to the other end.</summary>
        private sealed class Echo : ITransport
        {
            public readonly Echo Other;
            private readonly int _peer;
            public event ReceivePacket Received;
            public event Action<int> Disconnected { add { } remove { } }
            public Echo() => Other = new Echo(this);
            private Echo(Echo other) => (Other, _peer) = (other, 1);
            public void Send(int peer, byte[] packet, int length) => Other.Received?.Invoke(_peer, packet, length);
            public void Drop(int peer) { }
            public void Poll(float dt) { }
            public void Dispose() { }
        }
    }
}
