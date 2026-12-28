using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using GameZombie.Net;
using GameZombie.Sim;
using NUnit.Framework;

namespace GameZombie.Tests
{
    /// <summary>Rooms: who gets in, who sits where, and what is left when lines break.</summary>
    public partial class RoomTests
    {
        private const float Frame = 1f / 60f;

        private sealed class Player { public Wire Line; public RoomClient Room; public ScriptedBrain Brain; }

        private sealed class TestRoom
        {
            public readonly Wire Line = new Wire();
            public readonly RoomHost Host;
            public readonly List<Player> Players = new List<Player>();
            public NetFixture Stage;
            public bool Mortal;
            private readonly Dictionary<int, Wire> _lines = new Dictionary<int, Wire>();
            private int _next = 1;

            public TestRoom(string name = "Lan")
            {
                Line.Other = peer => _lines.TryGetValue(peer, out Wire line) ? line : null;
                Host = new RoomHost(Line, 7ul, name);
            }

            public Player Enter(string name, ulong ticket = 0ul, ulong rules = 7ul)
            {
                var player = new Player { Line = new Wire { Other = _ => Line } };
                Attach(player);
                player.Room = new RoomClient(player.Line, rules, name, ticket);
                Players.Add(player);
                return player;
            }

            /// <summary>The same player shows up under another address.</summary>
            public void Attach(Player player)
            {
                _lines.Remove(player.Line.Number);
                _lines[player.Line.Number = _next++] = player.Line;
            }

            /// <summary>What a client machine does when a match is announced.</summary>
            public void Follow(Player player)
            {
                Run(0.05f);
                player.Room.Match = new NetClient(Stage.Config, Stage.Level, (packet, length) => player.Line.Send(0, packet, length), player.Room.Ticket, round: player.Room.Room.Round);
                player.Room.Match.SetLocalBrain(player.Brain = new ScriptedBrain { Human = true });
            }

            public void StartMatch()
            {
                Host.StartMatch();
                Stage = new NetFixture(crowd: false, invulnerable: !Mortal);
                Host.OpenMatch(Stage.Sim, Stage.Sim.SetBrain);
            }

            public void Run(float seconds, Action afterEach = null)
            {
                for (int i = 0; i < seconds / Frame; i++)
                {
                    Host.Update(Frame);
                    if (Host.Match != null)
                    {
                        Stage.Sim.Tick();
                        foreach (GameplayEvent e in Stage.Sim.Events) Host.OnGameplayEvent(e);
                        Host.AfterTick();
                    }
                    foreach (Player player in Players)
                    {
                        player.Room.Update(Frame);
                        player.Room.Match?.Update(Frame);
                    }
                    afterEach?.Invoke();
                }
            }

            public RoomSeat[] Seats => Host.State.Seats;
        }

        [TestCase(null, "Người chơi")]
        [TestCase("", "Người chơi")]
        [TestCase(" \t\r\n ", "Người chơi")]
        [TestCase("  Hùng  ", "Hùng")]
        [TestCase("Lan\nHost\0", "Lan Host")]
        [TestCase("<color=red>Mai</color>", "Mai")]
        [TestCase("<<b>b>Mai<</b>/b>", "Mai")]
        [TestCase("<size=999", "size=999")]
        [TestCase("a\u202Eb\u200Bc\uFEFFd", "abcd")]
        [TestCase("Z\u0335\u0321\u0316\u0317algo", "Z\u0335\u0321algo")]
        [TestCase("\uD83D\uDE00Vinh", "Vinh")]
        [TestCase("a\u0301\u0301\u0301\u0301b", null)]
        [TestCase("Ba\u0309y", null)]
        [TestCase("WWWWWWWWWWWWWWWWWWWWWWWW", "WWWWWWWWWWWWWWWW")]
        [TestCase("<b></b>", "Người chơi")]
        public void ADirtyNameIsCleaned(string raw, string expected)
        {
            string clean = PlayerName.Clean(raw);
            // Two of them come out differently where the system knows the joined letters and where it does not.
            if (expected != null) Assert.AreEqual(expected, clean);
            else Assert.That(clean, Is.EqualTo("Bảy") | Is.EqualTo("Ba\u0309y") | Is.EqualTo("a\u0301\u0301b") | Is.EqualTo("á\u0301\u0301b"));
            Assert.AreEqual(clean, PlayerName.Clean(clean));
        }

        [Test]
        public void AnyTextBecomesAShortCleanName()
        {
            var random = new SimRandom(5, RandomStream.Bot);
            for (int round = 0; round < 3000; round++)
            {
                var text = new char[random.Range(0, 80)];
                for (int i = 0; i < text.Length; i++) text[i] = round % 2 == 0 ? (char)random.Range(0, 65536) : "<>b/ =\u0301a\uD83D"[random.Range(0, 9)];
                string name = PlayerName.Clean(new string(text));
                Assert.That(name.Length, Is.InRange(1, PlayerName.MaxLength));
                Assert.AreEqual(name, PlayerName.Clean(name));
                Assert.IsFalse(name.Any(c => c < ' ' || c == '<' || c == '>'), name);
            }
        }

        [Test]
        public void PlayersMeetInTheLobbyAndTheirChoicesReachTheMatch()
        {
            var room = new TestRoom("Hùng");
            Player first = room.Enter("Hùng"), second = room.Enter("Mai<b>");
            room.Run(1f);
            Assert.AreEqual(RoomClientState.Inside, first.Room.State);
            Assert.AreEqual(3, room.Host.State.People);
            CollectionAssert.AreEqual(new[] { "Hùng", "Hùng 2", "Mai" }, room.Seats.Take(3).Select(seat => seat.Name));
            Assert.AreEqual((1, 2), (first.Room.Seat, second.Room.Seat));
            Assert.IsFalse(room.Seats[2].Ready);
            second.Room.Ready = true;
            first.Room.Choose(1, true);
            Assert.IsTrue(room.Host.Choose(0, true));
            room.Run(0.1f);
            Assert.IsTrue(first.Room.Room.Seats[2].Ready);
            CollectionAssert.AreEqual(new[] { true, true, false }, second.Room.Room.Seats.Take(3).Select(seat => seat.SecondCard), "Everybody sees the card of the others.");

            room.StartMatch();
            var config = new MatchConfig();
            config.Roguelite.jobs = true;
            CardId[] cards = Enumerable.Range(0, 6).Select(id => JobCards.Card(config, id, room.Seats[id].SecondCard)).ToArray();
            CollectionAssert.AreEqual(new[] { CardId.C08, CardId.C07, CardId.C09, CardId.C12, CardId.C01, CardId.C13 }, cards);
            var match = new MatchFixture(new MatchSetup { StartCards = Array.ConvertAll(cards, card => new StartCard { Card = card }) }, beforeStart: m => m.Config.Roguelite.jobs = true);
            CollectionAssert.AreEqual(cards.Select(CardKit.Bit), Enumerable.Range(0, 6).Select(id => match.Hand(id).Owned));
            Assert.Throws<ArgumentException>(() => new MatchFixture(new MatchSetup { StartCards = new StartCard[5] }));
            room.Run(0.1f);
            Assert.AreEqual((RoomPhase.Match, 1), (first.Room.Room.Phase, (int)first.Room.Room.Round));
        }

        [Test]
        public void ARoomRefusesOthersWithAReason()
        {
            var room = new TestRoom();
            for (int i = 0; i < 5; i++) room.Enter("Bạn " + i);
            Player tooMany = room.Enter("Sáu"), other = room.Enter("Khác", rules: 8ul);
            room.Run(0.5f);
            Assert.AreEqual(6, room.Host.State.People);
            Assert.AreEqual((RoomClientState.Refused, RejectCode.Full), (tooMany.Room.State, tooMany.Room.RejectCode));
            Assert.AreEqual((RoomClientState.Refused, RejectCode.Config), (other.Room.State, other.Room.RejectCode));
            CollectionAssert.IsSubsetOf(new[] { tooMany.Line.Number, other.Line.Number }, room.Line.Dropped, "A refused player costs the host nothing more.");

            var oldBuild = new Wire { Other = _ => room.Line };
            room.Enter("x");
            room.Attach(new Player { Line = oldBuild });
            var packet = new byte[256];
            byte[] answer = null;
            oldBuild.Received += (peer, data, length) => answer = data;
            var writer = new BitWriter(packet);
            writer.Write((uint)PacketKind.Enter, 8);
            writer.Write(NetProtocol.Magic, 32);
            writer.Write(NetProtocol.Version + 1u, 16);
            oldBuild.Send(0, packet, NetProtocol.Seal(packet, writer.Bytes));
            room.Host.Update(Frame);
            oldBuild.Poll(0f);
            Assert.AreEqual(new[] { (byte)PacketKind.Reject, (byte)RejectCode.Version }, answer.Take(2));

            // The match is decided: a newcomer waits, a player who was in it may come back.
            room = new TestRoom { Mortal = true };
            Player played = room.Enter("Mai");
            room.Run(0.3f);
            room.StartMatch();
            for (int id = 0; id < 6; id++) room.Stage.Sim.Damage.DamageSurvivor(id, new DamageInfo { Source = DamageSource.Zombie, Amount = 1000 });
            room.Run(1f);
            Assert.AreEqual(MatchPhase.Ended, room.Stage.Sim.Match.Phase);
            Player late = room.Enter("Vinh"), again = room.Enter("Mai", ticket: played.Room.Ticket);
            room.Run(0.5f);
            Assert.AreEqual((RoomClientState.Refused, RejectCode.MatchOver), (late.Room.State, late.Room.RejectCode));
            Assert.AreEqual((RoomClientState.Inside, played.Room.Seat), (again.Room.State, again.Room.Seat));
        }

        [Test]
        public void ATicketLeadsBackToTheSameSurvivorAndAnOldOneToAnyFreeSeat()
        {
            var room = new TestRoom();
            Player mai = room.Enter("Mai"), vinh = room.Enter("Vinh");
            room.Run(0.3f);
            room.StartMatch();
            room.Follow(vinh);
            room.Run(1f);
            Assert.IsTrue(room.Stage.Sim.Survivor(vinh.Room.Seat).IsHuman);

            vinh.Room.Dispose();
            room.Run(0.1f);
            Assert.AreEqual(SeatHolder.Bot, room.Seats[2].Holder);
            Assert.IsFalse(room.Stage.Sim.Survivor(2).IsHuman, "The bot has the body at once.");
            Player stranger = room.Enter("Khoa", ticket: 12345ul);
            room.Run(0.2f);
            Assert.AreEqual(RoomClientState.Inside, stranger.Room.State);
            Assert.AreNotEqual(12345ul, stranger.Room.Ticket, "A ticket of another room is worth nothing.");
            Assert.AreNotEqual(vinh.Room.Ticket, stranger.Room.Ticket);
            stranger.Room.Dispose();
            room.Run(0.1f);
            Player back = room.Enter("Vinh", ticket: vinh.Room.Ticket);
            room.Run(0.2f);
            Assert.AreEqual(2, back.Room.Seat);

            // The game crashed and starts again before the host noticed anything.
            mai.Line.Cut = true;
            Player maiAgain = room.Enter("Mai", ticket: mai.Room.Ticket);
            room.Run(0.2f);
            Assert.AreEqual(1, maiAgain.Room.Seat);
            Assert.AreEqual("Mai", room.Seats[1].Name);
            Assert.AreEqual(3, room.Host.State.People);
            room.Run(31f);
            Assert.AreEqual(3, room.Host.State.People, "The old line of the player takes nothing along when it runs out.");
        }

        [Test]
        public void ABrokenLineHealsByItselfForTenSeconds([Values(false, true)] bool newAddress)
        {
            var room = new TestRoom();
            Player player = room.Enter("Mai");
            room.Run(0.3f);
            room.StartMatch();
            room.Follow(player);
            room.Run(6f);
            Assert.AreEqual(ClientState.Playing, player.Room.Match.State);
            var before = new RoomState();
            before.CopyFrom(room.Host.State);
            var news = new List<RoomNews>();

            player.Line.Cut = true;
            room.Run(8f);
            Assert.AreEqual(SeatHolder.Away, room.Seats[1].Holder);
            Assert.IsFalse(room.Stage.Sim.Survivor(1).IsHuman);
            Assert.That(player.Room.Silence, Is.InRange(7.9f, 8.1f));
            RoomNews.Compare(before, room.Host.State, 0, news);
            Assert.AreEqual((RoomNewsKind.LostLine, "Mai"), (news.Single().Kind, news.Single().Name));

            player.Line.Cut = false;
            if (newAddress) room.Attach(player);
            before.CopyFrom(room.Host.State);
            room.Run(2.5f);
            RoomNews.Compare(before, room.Host.State, 0, news);
            Assert.AreEqual(RoomNewsKind.CameBack, news.Single().Kind);
            Assert.AreEqual(ClientState.Playing, player.Room.Match.State);
            Assert.IsTrue(room.Stage.Sim.Survivor(1).IsHuman);
            Assert.That(room.Stage.Sim.Match.Tick - player.Room.Match.View.Match.Tick, Is.LessThan(30));
            player.Brain.Command.Voice = 200;
            room.Run(0.5f);
            Assert.AreEqual(200, room.Host.Match.BrainOf(player.Line.Number).LastCommand.Voice);

            player.Line.Cut = true;
            room.Run(11f);
            Assert.AreEqual(RoomClientState.Lost, player.Room.State);
            Player again = room.Enter("Mai", ticket: player.Room.Ticket);
            room.Run(0.3f);
            Assert.AreEqual(1, again.Room.Seat);
        }

        [Test]
        public void ANewcomerGetsTheSeatOfABrokenLineOnlyWhenNoBotIsLeft()
        {
            var room = new TestRoom();
            for (int i = 0; i < 4; i++) room.Enter("Bạn " + i);
            room.Run(0.3f);
            room.StartMatch();
            room.Follow(room.Players[1]);
            room.Run(1f);
            room.Players[1].Line.Cut = true;
            room.Run(12f);
            Assert.AreEqual(SeatHolder.Away, room.Seats[2].Holder);
            Player first = room.Enter("A"), second = room.Enter("B"), third = room.Enter("C");
            room.Run(0.3f);
            Assert.AreEqual((5, 2), (first.Room.Seat, second.Room.Seat));
            Assert.AreEqual(RejectCode.Full, third.Room.RejectCode);
            Assert.AreEqual("B", room.Seats[2].Name);
        }

        [Test]
        public void TheHostLeavesAndEverybodyKnowsAtOnceOrAfterTenSeconds()
        {
            var room = new TestRoom();
            Player told = room.Enter("Mai"), cut = room.Enter("Vinh");
            room.Run(0.3f);
            cut.Line.Cut = true;
            room.Host.Dispose();
            room.Run(0.1f);
            Assert.AreEqual(RoomClientState.Closed, told.Room.State);
            Assert.AreEqual(RoomClientState.Inside, cut.Room.State);
            room.Run(10.1f);
            Assert.AreEqual(RoomClientState.Lost, cut.Room.State);
        }

        [Test]
        public void TheSameRoomPlaysMatchAfterMatch()
        {
            var room = new TestRoom();
            Player player = room.Enter("Mai");
            room.Run(0.3f);
            ulong ticket = player.Room.Ticket;
            for (int round = 1; round <= 3; round++)
            {
                player.Room.Ready = true;
                room.Host.StartMatch();
                room.Run(0.1f);
                Assert.AreEqual(round, player.Room.Room.Round);
                room.Stage = new NetFixture((ulong)round, crowd: false);
                // This player's machine is faster than the host's.
                room.Follow(player);
                room.Run(12f);
                Assert.AreEqual(ClientState.Connecting, player.Room.Match.State, "It waits while the room is alive.");
                room.Host.OpenMatch(room.Stage.Sim, room.Stage.Sim.SetBrain);
                room.Run(1f);
                Assert.AreEqual((ulong)round, player.Room.Match.View.Match.Seed);
                Assert.IsTrue(room.Stage.Sim.Survivor(1).IsHuman);
                Assert.AreEqual((1, ticket), (player.Room.Seat, player.Room.Ticket));
            }
            NetClient last = player.Room.Match;
            room.Host.ReturnToLobby();
            room.Run(0.7f);
            Assert.AreEqual(RoomPhase.Lobby, player.Room.Room.Phase);
            Assert.IsFalse(player.Room.Ready);
            Assert.IsFalse(room.Seats[1].Ready);

            // A client that missed the change goes on asking for the old match and must not land in the new one.
            room.StartMatch();
            room.Run(3f);
            Assert.AreSame(last, player.Room.Match);
            Assert.AreEqual(0, room.Host.GuestsInMatch);
        }

        [Test]
        public void ALevelThatIsLoadedAgainStartsFromNothingAndOldNewsIsIgnored()
        {
            var room = new TestRoom();
            Player player = room.Enter("Mai");
            room.Run(0.3f);
            room.StartMatch();
            room.Follow(player);
            room.Run(3f);
            room.Follow(player);
            room.Run(1f);
            Assert.AreEqual(ClientState.Playing, player.Room.Match.State);
            Assert.That(room.Stage.Sim.Match.Tick - player.Room.Match.View.Match.Tick, Is.LessThan(30));
            Assert.IsTrue(room.Stage.Sim.Survivor(1).IsHuman);

            var old = new RoomState();
            old.Seats[1] = new RoomSeat { Holder = SeatHolder.Person, Name = "Cũ" };
            var packet = new byte[1024];
            room.Line.Send(player.Line.Number, packet, NetProtocol.Seal(packet, RoomPacket.Write(packet, old, 1u, 5ul, 1, null)));
            player.Room.Update(0f);
            Assert.AreEqual((RoomPhase.Match, "Mai"), (player.Room.Room.Phase, player.Room.Room.Seats[1].Name));
        }

        [Test]
        public void NoiseNeverBreaksARoom()
        {
            var room = new TestRoom();
            Player player = room.Enter("Mai");
            room.Run(0.3f);
            room.StartMatch();
            room.Follow(player);
            var random = new SimRandom(11, RandomStream.Bot);
            var noise = new byte[400];
            var stranger = new Player { Line = new Wire { Other = _ => room.Line } };
            room.Attach(stranger);
            VoiceStream ofHost = new VoiceStream(), ofPlayer = new VoiceStream();
            var sound = new float[2048];
            double now = 0.0;
            room.Host.Heard += (in VoicePacket packet) => ofHost.Add(packet, now);
            player.Room.Heard += (in VoicePacket packet) => ofPlayer.Add(packet, now);
            room.Run(5f, () =>
            {
                foreach (Wire from in new[] { stranger.Line, player.Line, room.Line })
                {
                    int length = random.Range(1, VoicePacket.MostBytes);
                    for (int i = 0; i < length; i++) noise[i] = (byte)random.Range(0, 256);
                    // Half of it with a valid kind and checksum.
                    if (random.Range(0, 2) == 0)
                    {
                        noise[0] = random.Range(0, 3) == 0 ? (byte)PacketKind.Voice : (byte)random.Range(1, 14);
                        if (noise[0] == (byte)PacketKind.Bye || from == room.Line && noise[0] == (byte)PacketKind.Reject) continue;
                        // Every other voice could be a real one, but for what it says.
                        if (noise[0] == (byte)PacketKind.Voice && random.Range(0, 2) == 0)
                        {
                            noise[1] = (byte)(from == room.Line ? 0 : 1);
                            noise[2] &= 7;
                            noise[VoicePacket.HeaderBytes + 2] %= 100;
                            length = VoicePacket.MostBytes - NetProtocol.ChecksumBytes;
                        }
                        length = NetProtocol.Seal(noise, length);
                    }
                    from.Send(from == room.Line ? player.Line.Number : 0, noise, length);
                }
                now += Frame;
                ofHost.Read(sound, 2, 48000, now);
                ofPlayer.Read(sound, 2, 48000, now);
            });
            Assert.Greater(ofHost.Received, 5);
            Assert.Greater(ofPlayer.Received, 5);
            Assert.LessOrEqual(room.Host.State.People, 6);
            foreach (RoomSeat seat in room.Seats) if (seat.Name != null) Assert.AreEqual(seat.Name, PlayerName.Clean(seat.Name));
        }

        [Test]
        public void VoiceTravelsWithTheCommandAndSilenceIsFree()
        {
            int Size(byte voice)
            {
                var packet = new InputPacket { Count = 8, NewestCommand = 20 };
                for (int i = 0; i < 8; i++) packet.Commands[i] = new SurvivorCommand { Yaw = 10f, Voice = (byte)(voice == 0 ? 0 : voice - i / 4) };
                var data = new byte[256];
                int length = packet.Write(data);
                var reader = new BitReader(data, length);
                reader.Read(8);
                var copy = new InputPacket();
                Assert.IsTrue(copy.Read(ref reader));
                for (int i = 0; i < 8; i++) Assert.AreEqual(packet.Commands[i].Voice, copy.Commands[i].Voice);
                return length;
            }
            int silent = Size(0), loud = Size(255);
            Assert.That(loud - silent, Is.InRange(1, 4));
            Assert.AreEqual(255, InputPacket.Rounded(new SurvivorCommand { Voice = 255 }).Voice);
        }

        // Real sockets, on this machine only ----------------------------------------------------------

        private static void Pump(float seconds, params Action[] ends)
        {
            for (float t = 0f; t < seconds; t += 0.01f)
            {
                foreach (Action end in ends) end();
                Thread.Sleep(5);
            }
        }

        [Test]
        public void ARoomIsFoundEnteredAndClosedOverUdp()
        {
            UdpTransport socket = UdpTransport.Host(0, out int port);
            using var host = new RoomHost(socket, 7ul, "Lan");
            socket.AnswerStranger = host.AnswerQuery;
            using var finder = new RoomFinder(7ul, port, broadcasts: false);
            using var other = new RoomFinder(8ul, port, broadcasts: false);
            Pump(0.5f, () => host.Update(0.01f), () => finder.Update(0.01f), () => other.Update(0.01f));
            FoundRoom found = finder.Rooms.Single();
            Assert.AreEqual(("127.0.0.1:" + port, "Lan", 1, false, false, false), (found.Address, found.HostName, found.People, found.Fighting, found.Full, found.OtherVersion));
            Assert.IsTrue(other.Rooms.Single().OtherVersion);
            Assert.AreEqual(0, socket.PeerCount, "Looking for a room leaves no trace at the host.");

            using var client = new RoomClient(UdpTransport.Join(found.Address), 7ul, "Mai");
            Pump(1f, () => host.Update(0.01f), () => client.Update(0.01f), () => finder.Update(0.05f));
            Assert.AreEqual(RoomClientState.Inside, client.State);
            Assert.AreEqual(2, found.People);
            Assert.That(client.RoundTrip, Is.LessThan(0.1f));
            host.Dispose();
            Pump(0.2f, () => client.Update(0.01f));
            Assert.AreEqual(RoomClientState.Closed, client.State);
            for (int i = 0; i < 80; i++) finder.Update(0.1f);
            Assert.IsEmpty(finder.Rooms, "A room that is silent disappears.");
        }

        [Test]
        public void AMatchInARoomRunsOverUdpWithABadLine()
        {
            using var host = new RoomHost(new PoorLine(UdpTransport.Host(0, out int port), 0.03f, 0.05f, 0.01f, 1), 7ul, "Lan");
            var stage = new NetFixture(crowd: false);
            var lines = new List<MeteredLine>();
            var rooms = new List<RoomClient>();
            for (int i = 0; i < 5; i++)
            {
                lines.Add(new MeteredLine(new PoorLine(UdpTransport.Join("127.0.0.1:" + port), 0.03f, 0.05f, 0.01f, i + 2)));
                rooms.Add(new RoomClient(lines[i], 7ul, "Bạn"));
            }
            void Run(float seconds)
            {
                var clock = System.Diagnostics.Stopwatch.StartNew();
                for (int step = 0; step < seconds * 60f; step++)
                {
                    host.Update(Frame);
                    if (host.Match != null)
                    {
                        stage.Sim.Tick();
                        foreach (GameplayEvent e in stage.Sim.Events) host.OnGameplayEvent(e);
                        host.AfterTick();
                    }
                    foreach (RoomClient room in rooms)
                    {
                        room.Update(Frame);
                        room.Match?.Update(Frame);
                    }
                    while (clock.Elapsed.TotalSeconds < (step + 1) * Frame) Thread.Sleep(1);
                }
            }
            Run(1.5f);
            Assert.AreEqual(6, host.State.People);
            host.StartMatch();
            host.OpenMatch(stage.Sim, stage.Sim.SetBrain);
            Run(0.6f);
            for (int i = 0; i < 5; i++)
            {
                RoomClient room = rooms[i];
                MeteredLine line = lines[i];
                room.Match = new NetClient(stage.Config, stage.Level, (packet, length) => line.Send(0, packet, length), room.Ticket, round: room.Room.Round);
                room.Match.SetLocalBrain(new ScriptedBrain { Human = true });
            }
            Run(4f);
            foreach (RoomClient room in rooms)
            {
                Assert.AreEqual((ClientState.Playing, room.Seat), (room.Match.State, room.Match.SurvivorId));
                Assert.IsTrue(stage.Sim.Survivor(room.Seat).IsHuman);
                Assert.That(room.RoundTrip, Is.InRange(0.05f, 0.2f));
                Assert.That(room.Match.Loss, Is.InRange(0.001f, 0.2f));
                Assert.That(stage.Sim.Match.Tick - room.Match.View.Match.Tick, Is.LessThan(30));
                room.Dispose();
            }
            Run(0.3f);
            Assert.AreEqual(1, host.State.People);
        }

        [Test]
        public void AStrangerCostsTheHostNothing()
        {
            using UdpTransport host = UdpTransport.Host(0, out int port);
            var room = new RoomHost(host, 7ul, "Lan");
            host.AnswerStranger = room.AnswerQuery;
            int arrived = 0;
            host.Received += (peer, packet, length) => arrived++;
            var target = new IPEndPoint(IPAddress.Loopback, port);
            var sockets = new List<Socket>();
            Socket Open()
            {
                var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp) { ReceiveTimeout = 300 };
                socket.Bind(new IPEndPoint(IPAddress.Loopback, 0));
                sockets.Add(socket);
                return socket;
            }
            byte[] Ask(Socket socket, byte[] question)
            {
                socket.SendTo(question, target);
                Thread.Sleep(20);
                host.Poll(0.01f);
                Thread.Sleep(10);
                if (socket.Available == 0) return null;
                var answer = new byte[2048];
                int length = socket.Receive(answer);
                return answer.Take(length).ToArray();
            }

            Socket first = Open();
            for (int length = 1; length < 12; length++) Assert.IsNull(Ask(first, new byte[length]), "Too short to be worth an answer.");
            host.Poll(1f);
            byte[] proof = Ask(first, new byte[12]);
            Assert.AreEqual(12, proof.Length);
            var query = new byte[512];
            int queryLength = Discovery.WriteQuery(query, 5u);
            byte[] info = Ask(first, query.Take(queryLength).ToArray());
            Assert.That(info.Length, Is.InRange(13, queryLength));
            Assert.AreEqual((0, 0), (host.PeerCount, arrived));

            // A number belongs to one address and is worthless anywhere else.
            Ask(Open(), proof);
            Assert.AreEqual(0, host.PeerCount);
            byte[] forged = proof.ToArray();
            forged[7] ^= 1;
            Ask(first, forged);
            Assert.AreEqual(0, host.PeerCount);
            Ask(first, proof);
            Assert.AreEqual(1, host.PeerCount);
            Ask(first, new byte[30]);
            Assert.AreEqual(1, arrived);

            // Too many packets from one address, and too many lines.
            host.Poll(1f);
            int before = host.DroppedPackets;
            for (int i = 0; i < 400; i++) first.SendTo(new byte[30], target);
            Thread.Sleep(50);
            host.Poll(0.01f);
            Assert.That(arrived, Is.LessThanOrEqualTo(UdpTransport.PacketsPerSecond + 2));
            Assert.That(host.DroppedPackets - before, Is.GreaterThan(250));
            for (int i = 0; i < 12; i++)
            {
                host.Poll(1.1f);
                Socket next = Open();
                byte[] number = Ask(next, new byte[12]);
                if (number == null) continue;
                Ask(next, number);
                for (int more = 0; more < 3; more++) Ask(next, new byte[30]);
            }
            Assert.AreEqual(UdpTransport.PeersPerAddress, host.PeerCount);
            int answers = 0;
            Socket flood = Open();
            host.Poll(1.1f);
            for (int i = 0; i < 100; i++) flood.SendTo(new byte[12], target);
            Thread.Sleep(50);
            host.Poll(0.01f);
            Thread.Sleep(50);
            for (var rest = new byte[64]; flood.Available > 0; answers++) flood.Receive(rest);
            Assert.That(answers, Is.InRange(1, UdpTransport.StrangerPacketsPerSecond));
            host.Poll(31f);
            Assert.AreEqual(0, host.PeerCount, "Silent lines are forgotten.");
            foreach (Socket socket in sockets) socket.Dispose();
        }

        [TestCase("192.168.1.20", true)]
        [TestCase(" 10.0.0.5:27016 ", true)]
        [TestCase("", false)]
        [TestCase("192.168.1", false)]
        [TestCase("192.168.1.256", false)]
        [TestCase("192.168.1.20:", false)]
        [TestCase("192.168.1.20:0", false)]
        [TestCase("192.168.1.20:70000", false)]
        [TestCase("1.2.3.4:5:6", false)]
        [TestCase("0.0.0.0", false)]
        [TestCase("255.255.255.255", false)]
        [TestCase("224.0.0.1", false)]
        [TestCase("phong-cua-lan.vn", false)]
        [TestCase("0x7f.0.0.1", false)]
        public void OnlyRealAddressesAreAccepted(string text, bool accepted) => Assert.AreEqual(accepted, UdpTransport.IsAddress(text));
    }
}
