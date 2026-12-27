using System.Linq;
using GameZombie.Net;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;

namespace GameZombie.Tests
{
    /// <summary>A guest whose game was changed. He may spoil his own evening, but not that of the others.</summary>
    public partial class RoomTests
    {
        /// <summary>The host asks this after every packet of somebody who has not touched anything for a while.</summary>
        [TestCase(uint.MaxValue)]
        [TestCase(uint.MaxValue - 1u)]
        [TestCase(1u << 31)]
        [Timeout(20000)]
        public void TheLastNumberThereIsDoesNotStopTheHost(uint number)
        {
            var brain = new RemoteBrain(new NetSettings());
            brain.OnAttached(1);
            var packet = new InputPacket { NewestCommand = number, Count = 3 };
            Assert.IsTrue(brain.Receive(packet));
            Assert.IsFalse(brain.Stirs(default), "Nobody has touched a key.");
            brain = new RemoteBrain(new NetSettings());
            brain.OnAttached(1);
            packet.Commands[2].Buttons = CommandButtons.Jump;
            Assert.IsTrue(brain.Receive(packet));
            Assert.IsTrue(brain.Stirs(default));
        }

        /// <summary>Muting goes by this number: a name passes to somebody else.</summary>
        [Test]
        public void EverybodyIsTheSamePersonForAsLongAsTheRoomIsOpen()
        {
            var room = new TestRoom();
            Player mai = room.Enter("Mai"), vinh = room.Enter("Vinh");
            room.Run(0.5f);
            ushort lan = room.Seats[0].Person, first = room.Seats[1].Person, second = room.Seats[2].Person;
            CollectionAssert.AllItemsAreUnique(new ushort[] { 0, lan, first, second });
            CollectionAssert.AreEqual(room.Seats.Select(seat => seat.Person), vinh.Room.Room.Seats.Select(seat => seat.Person));

            ulong ticket = mai.Room.Ticket;
            mai.Room.Dispose();
            room.Players.Remove(mai);
            room.Run(0.5f);
            Assert.AreEqual(0, room.Seats[1].Person);
            Player other = room.Enter("Mai");
            room.Run(0.5f);
            Assert.AreEqual("Mai", room.Seats[other.Room.Seat].Name);
            ushort stranger = room.Seats[other.Room.Seat].Person;
            CollectionAssert.DoesNotContain(new[] { lan, first, second }, stranger);
            Player back = room.Enter("Mai", ticket: ticket);
            room.Run(0.5f);
            Assert.AreEqual(("Mai 2", first), (room.Seats[back.Room.Seat].Name, room.Seats[back.Room.Seat].Person));
            // Once more, with the ticket he has now.
            ticket = back.Room.Ticket;
            back.Room.Dispose();
            room.Players.Remove(back);
            room.Run(0.5f);
            back = room.Enter("Mai", ticket: ticket);
            room.Run(0.5f);
            Assert.AreEqual(first, room.Seats[back.Room.Seat].Person);
        }

        /// <summary>Every new start costs the host half a megabyte.</summary>
        [Test]
        public void WhoStartsAnewAllTheTimeHasToWait()
        {
            var room = new TestRoom();
            Player mai = room.Enter("Mai"), vinh = room.Enter("Vinh");
            room.Run(0.5f);
            room.StartMatch();
            room.Follow(mai);
            room.Follow(vinh);
            room.Run(1f);
            SnapshotSender last = room.Host.Match.SenderOf(1);
            int starts = 0;
            var data = new byte[NetProtocol.MaxPacketBytes];
            uint session = 1u;
            room.Run(10f, () =>
            {
                var hello = new Hello { Version = NetProtocol.Version, ConfigHash = ConfigHash.Of(room.Stage.Config, room.Stage.Level), Ticket = session, Session = session++, Round = room.Host.State.Round };
                mai.Line.Send(0, data, NetProtocol.Seal(data, hello.Write(data)));
                SnapshotSender now = room.Host.Match.SenderOf(1);
                if (now != null && now != last) starts++;
                last = now;
            });
            Assert.That(starts, Is.InRange(1, 15));
            Assert.AreEqual(ClientState.Playing, vinh.Room.Match.State);
        }

        /// <summary>Real packets of a match with something else in them: they get much farther than noise, on either side.</summary>
        [TestCase(1, false)]
        [TestCase(1, true)]
        [TestCase(2, false)]
        [TestCase(2, true)]
        [TestCase(3, false)]
        [TestCase(3, true)]
        [Timeout(120000)]
        public void ForgedPacketsStopNeitherTheHostNorAGuest(int seed, bool ofHost)
        {
            var stage = new NetFixture((ulong)seed, level: NetFixture.CreateBossStreet()) { KeepHistory = false };
            var random = new System.Random(seed);
            void Forge(byte[] data, int length)
            {
                if (random.Next(3) == 0) return;
                for (int i = random.Next(1, 4); i > 0; i--)
                    if (random.Next(2) == 0 && length > 5)
                    {
                        // The numbers in front, close to where they end or anywhere.
                        uint number = random.Next(2) == 0 ? uint.MaxValue - (uint)random.Next(3) : (uint)random.Next();
                        System.BitConverter.GetBytes(number).CopyTo(data, random.Next(1, System.Math.Min(20, length - 3)));
                    }
                    else data[random.Next(1, length)] = (byte)random.Next(256);
            }
            TestClient honest = stage.Connect(2, predicts: true);
            for (int life = 0; life < 12; life++)
            {
                TestClient other = stage.Connect(1, predicts: true);
                stage.Seconds(1f);
                (ofHost ? other.Down : other.Up).Forge = Forge;
                stage.Seconds(5f, () =>
                {
                    other.Brain.Command = new SurvivorCommand { Move = new Vector2(0f, 1f), Yaw = random.Next(360), Buttons = (CommandButtons)random.Next(1 << 12) };
                    if (other.View == null) return;
                    for (int id = 0; id < 6; id++)
                    {
                        float at = other.View.Survivor(id).Position.sqrMagnitude;
                        Assert.IsFalse(float.IsNaN(at) || float.IsInfinity(at));
                    }
                });
                stage.Host.Disconnect(1);
            }
            Assert.AreEqual(ClientState.Playing, honest.Net.State);
            for (int id = 0; id < 6; id++) Assert.IsFalse(float.IsNaN(stage.Sim.Survivor(id).Position.sqrMagnitude));
        }

        [Test]
        [Timeout(20000)]
        public void TheLastNumberDoesNotStopThePredictionEither()
        {
            var stage = new NetFixture(crowd: false);
            FlatWorld world = stage.Connect(1, predicts: true).World;
            var prediction = new SelfPrediction(stage.Sim, world, new FakeMotor(world), 1);
            var raised = new System.Collections.Generic.List<GameplayEvent>();
            for (uint number = uint.MaxValue - 5u; number != 0u; number++) prediction.Step(number, new SurvivorCommand { Move = new Vector2(0f, 1f) }, raised);
            SurvivorState host = stage.Sim.Survivor(1);
            host.IsHuman = true;
            prediction.Confirm(uint.MaxValue - 3u, host);
            Assert.IsTrue(prediction.Active);
            Assert.Greater(Vector3.Distance(host.Position, prediction.State.Position), 0f, "The commands after that one ran again.");
        }

        [Test]
        public void AHostThatStartsAnewAllTheTimeCostsAGuestLittle()
        {
            var stage = new NetFixture(crowd: false);
            TestClient guest = stage.Connect(1);
            byte[] answer = null;
            guest.Down.Forge = (data, length) =>
            {
                if (data[0] == (byte)PacketKind.Accept) answer = data.ToArray();
            };
            stage.Seconds(1f);
            Assert.AreEqual(ClientState.Playing, guest.Net.State);
            uint line = 0u;
            SnapshotReceiver last = guest.Net.Receiver;
            int starts = 0;
            stage.Seconds(5f, () =>
            {
                for (int i = 0; i < 5; i++)
                {
                    var reader = new BitReader(answer, answer.Length);
                    var accept = new Accept();
                    reader.Read(8);
                    Assert.IsTrue(accept.Read(ref reader, 6));
                    accept.Line += ++line;
                    var data = new byte[64];
                    guest.Net.Receive(data, NetProtocol.Seal(data, accept.Write(data)));
                    if (guest.Net.Receiver != last) starts++;
                    last = guest.Net.Receiver;
                }
            });
            Assert.That(starts, Is.InRange(1, 6));
            guest.Down.Forge = null;
            stage.Seconds(3f);
            Assert.AreEqual(ClientState.Playing, guest.Net.State);
        }

        /// <summary>The other way round: the host is the liar. Each of these waits for a moment or an event that never comes.</summary>
        [Test]
        public void EventsThatNeverComeFillNoMemory([Values(false, true)] bool future)
        {
            var stage = new NetFixture(crowd: false);
            WorldLayout layout = WorldLayout.Of(stage.Level, 6, 150);
            var receiver = new EventReceiver(layout);
            var data = new byte[NetProtocol.MaxPacketBytes];
            var told = new System.Collections.Generic.List<GameplayEvent>();
            for (uint packet = 1; packet <= 400; packet++)
            {
                var writer = new BitWriter(data);
                uint newest = packet * 100u;
                writer.WriteVar(newest);
                for (uint i = 0; i < 40; i++)
                {
                    writer.Write(true);
                    writer.WriteVar(i);
                    writer.Write(true);
                    writer.WriteVar(future ? 1u : 7u);
                    EventCodec.Write(writer, new GameplayEvent { Type = GameplayEventType.ReloadStarted, Tick = future ? 1000000u : 1u, ActorId = -1 }, future ? 1000000u : 1u);
                }
                writer.Write(false);
                var reader = new BitReader(data, writer.Bytes);
                receiver.Read(ref reader, future ? 1000000u : 1u);
                Assert.IsFalse(reader.Failed || writer.Overflow);
                receiver.Accept();
                receiver.Release(5u, told);
            }
            Assert.AreEqual(EventReceiver.MostPending, receiver.Waiting);
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [Timeout(120000)]
        public void PacketsOfAnyContentHurtNobodyElse(int seed)
        {
            var room = new Talkers(mortal: false);
            room.StartMatch();
            var random = new System.Random(seed);
            Player liar = room.Room.Players[0];
            var data = new byte[NetProtocol.MaxPacketBytes];
            var input = new InputPacket();
            uint Number() => random.Next(4) == 0 ? uint.MaxValue - (uint)random.Next(3) : random.Next(2) == 0 ? (uint)random.Next(4000) : (uint)random.Next() * 2u;
            int Forge()
            {
                switch (random.Next(4))
                {
                    case 0:
                        input.Count = random.Next(InputPacket.MaxCommands + 1);
                        (input.NewestSnapshot, input.EarlierSnapshots, input.NewestCommand, input.SeenTick) = (Number(), Number(), Number(), Number());
                        for (int i = 0; i < input.Count; i++)
                            input.Commands[i] = new SurvivorCommand
                            {
                                Move = new Vector2(random.Next(-1, 2), random.Next(-1, 2)), Yaw = random.Next(360), Pitch = random.Next(-90, 90), Buttons = (CommandButtons)random.Next(1 << 12), SelectWeapon = (WeaponSlot)random.Next(4),
                                InteractKind = (InteractKind)random.Next(16), InteractTargetId = random.Next(-1, 511), Voice = (byte)random.Next(256), Card = (CardAction)random.Next(8), CardOffer = (byte)random.Next(16)
                            };
                        return input.Write(data);
                    case 1:
                        VoicePacket voice = room.Packet(1, (byte)random.Next(256));
                        (voice.Body, voice.Manner, voice.Number, voice.Time) = (random.Next(6), (VoiceManner)random.Next(3), (ushort)random.Next(65536), (ushort)random.Next(65536));
                        voice.Data = Enumerable.Range(0, voice.Length).Select(_ => (byte)random.Next(256)).ToArray();
                        return voice.Write(data);
                    default:
                        random.NextBytes(data);
                        // Any kind but the one for going.
                        do data[0] = (byte)random.Next(1, (int)PacketKind.Voice + 1); while (data[0] == (byte)PacketKind.Bye);
                        return random.Next(1, 250);
                }
            }
            var streams = Enumerable.Range(0, 6).Select(_ => new VoiceStream()).ToArray();
            var sound = new float[1024];
            double now = 0.0;
            for (int i = 0; i < 2400; i++, now += Frame)
            {
                liar.Line.Send(0, data, NetProtocol.Seal(data, Forge()));
                room.Run(Frame);
                foreach (VoicePacket packet in room.Heard[2]) streams[packet.Seat].Add(packet, now);
                foreach (VoiceStream stream in streams)
                {
                    System.Array.Fill(sound, 1f);
                    stream.Read(sound, 2, 48000, now);
                    Assert.IsTrue(sound.All(sample => sample >= -1f && sample <= 1f));
                }
                room.Forget();
            }
            for (int seat = 2; seat < 6; seat++)
            {
                Player other = room.Room.Players[seat - 1];
                Assert.AreEqual((RoomClientState.Inside, ClientState.Playing, seat), (other.Room.State, other.Room.Match.State, other.Room.Seat));
                Assert.IsTrue(room.Room.Seats[seat].IsPresent);
                Assert.IsFalse(float.IsNaN(room.Room.Stage.Sim.Survivor(seat).Position.sqrMagnitude));
            }
            Assert.AreEqual("0", room.WhoHears(3, Whisper).Substring(0, 1), "The host still passes voices on.");
        }
    }
}
