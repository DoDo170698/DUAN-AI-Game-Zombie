using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using GameZombie.Net;
using GameZombie.Sim;
using NUnit.Framework;

namespace GameZombie.Tests
{
    /// <summary>The host goes, by himself or with his line, and the others play on with a new one.</summary>
    public class SuccessionTests
    {
        private const float Frame = 1f / 60f;
        private const ulong Rules = 7ul;

        /// <summary>One player's machine: the host of a room, a guest in it, or somebody who looks for the next host.</summary>
        private sealed class Machine : IRoomSearch
        {
            public Village World;
            public string Name;
            public RoomHost Host;
            public RoomClient Guest;
            public Succession Change;
            public Wire Line;
            /// <summary>Crashed: nothing goes on here any more.</summary>
            public bool Off;
            /// <summary>Its network is broken.</summary>
            public bool Cut;
            public bool Mine;
            public float LostAt, FoundAt;
            public SuccessionStep Step;
            public NetFixture Stage;
            private float _looks;
            private Machine _found;

            public RoomState Room => Host != null ? Host.State : Guest.Room;
            public int Seat => Host != null ? Host.State.HostSeat : Guest.Seat;
            public SeatHolder HolderOf(string name) => Room.Seats.Single(seat => seat.Name == name).Holder;

            // It takes a moment until somebody is found.
            void IRoomSearch.Update(float dt)
            {
                _found = World.Machines.Find(other => other != this && other.Host != null && !other.Off && !other.Cut && !Cut && other.Host.Reign >= Change.LeastReign);
                _looks = _found == null ? 0f : _looks + dt;
            }
            bool IRoomSearch.IsFound => _looks > 1.5f;
            bool IRoomSearch.IsConnected => !Cut;
            bool IRoomSearch.IsAnswered => _looks > 0.5f;
            bool IRoomSearch.HasNoWay => World.NoWay && _looks > 0.5f;
            void IDisposable.Dispose() { }

            public Machine Found => _found;
            public void Forget() => _looks = 0f;
        }

        /// <summary>All machines of a room in one clock. They do what the game does with a room, but for the pictures.</summary>
        private sealed class Village
        {
            public readonly List<Machine> Machines = new List<Machine>();
            public bool NoWay;
            public float Now;
            private readonly Dictionary<Wire, Dictionary<int, Wire>> _lines = new Dictionary<Wire, Dictionary<int, Wire>>();
            private int _next = 1;

            public Village(params string[] names)
            {
                foreach (string name in names) Add(name);
                Run(2f);
            }

            public Machine this[string name] => Machines.Find(machine => machine.Name == name);

            public Machine Add(string name)
            {
                var machine = new Machine { World = this, Name = name };
                Machines.Add(machine);
                if (Machines.Count == 1) machine.Host = new RoomHost(Open(machine), Rules, name) { Code = "K7XM4QPT" };
                else Enter(machine, Machines[0], 0ul);
                return machine;
            }

            private Wire Open(Machine machine)
            {
                var lines = new Dictionary<int, Wire>();
                machine.Line = new Wire { Cut = machine.Cut, Other = peer => lines.TryGetValue(peer, out Wire line) ? line : null };
                _lines[machine.Line] = lines;
                return machine.Line;
            }

            private void Enter(Machine machine, Machine host, ulong ticket)
            {
                Wire to = host.Line;
                machine.Line = new Wire { Number = _next++, Cut = machine.Cut, Other = _ => to };
                _lines[to][machine.Line.Number] = machine.Line;
                machine.Guest = new RoomClient(machine.Line, Rules, machine.Name, ticket);
            }

            public void Cut(Machine machine, bool cut = true) => machine.Cut = machine.Line.Cut = cut;

            /// <summary>Somebody who is in no room any more comes in with his ticket.</summary>
            public void Come(Machine machine, Machine host, ulong ticket)
            {
                (machine.Host, machine.Change) = (null, null);
                Enter(machine, host, ticket);
            }

            /// <summary>What the host does before every stage.</summary>
            public static byte[] Pack(RunStage run) => new[] { run.Stage, (byte)42 };

            public void StartMatch(Machine host, RunStage run, ulong seed = 0ul)
            {
                host.Host.StartMatch(run, seed, run.Stage > 0 ? Pack(run) : null);
                host.Stage = new NetFixture(crowd: false);
                host.Host.OpenMatch(host.Stage.Sim, host.Stage.Sim.SetBrain);
            }

            public void Run(float seconds)
            {
                for (int i = 0; i < seconds / Frame; i++)
                {
                    Now += Frame;
                    foreach (Machine machine in Machines) if (!machine.Off) Update(machine);
                }
            }

            private void Update(Machine machine)
            {
                if (machine.Host != null)
                {
                    machine.Host.Update(Frame);
                    if (machine.Host.Match == null) return;
                    machine.Stage.Sim.Tick();
                    machine.Host.AfterTick();
                    return;
                }
                if (machine.Change == null)
                {
                    machine.Guest.Update(Frame);
                    if (machine.Guest.State != RoomClientState.Closed && machine.Guest.State != RoomClientState.Lost) return;
                    machine.LostAt = Now;
                    machine.Forget();
                    machine.Change = new Succession(machine.Guest.Will, machine.Guest.Room, machine.Guest.Seat, machine.Guest.State == RoomClientState.Closed) { Search = machine };
                }
                if (machine.Step == SuccessionStep.Lost) return;
                machine.Step = machine.Change.Update(Frame);
                if (machine.Step == SuccessionStep.Mine)
                {
                    Succession change = machine.Change;
                    machine.Change = null;
                    machine.Mine = true;
                    machine.FoundAt = Now;
                    machine.Host = new RoomHost(Open(machine), Rules, change.Will, change.Last, change.Seat, change.HostLeft, change.OwnReign);
                    if (change.Last.Phase == RoomPhase.Match) StartMatch(machine, change.Last.Run, change.Will.Seed);
                }
                else if (machine.Step == SuccessionStep.Found)
                {
                    machine.Change = null;
                    machine.FoundAt = Now;
                    Enter(machine, machine.Found, machine.Guest.Ticket);
                }
            }
        }

        private static string Names(Machine machine) => string.Join(" ", machine.Room.Seats.Select(seat => seat.Name ?? "-"));

        [Test]
        public void EveryGuestHasTheWillAndItSaysWhatTheRoomIs()
        {
            var village = new Village("Lan", "Mai", "Vinh", "Sơn");
            Machine lan = village["Lan"], mai = village["Mai"];
            foreach (Machine guest in village.Machines.Skip(1)) Assert.AreEqual("K7XM4QPT", guest.Guest.Will.Code);
            Assert.AreEqual(4, mai.Guest.Will.People.Count);
            CollectionAssert.AreEqual(new[] { false, true, true, true }, mai.Guest.Will.People.Select(person => person.IsHeir));
            Assert.AreEqual("Mai", lan.Host.Heir, "Who came first is the first.");

            village.StartMatch(lan, new RunStage(99ul, 2, 1), 5ul);
            village.Run(1.5f);
            CollectionAssert.AreEqual(Village.Pack(new RunStage(99ul, 2, 1)), mai.Guest.Will.Run);
            Assert.AreEqual(5ul, mai.Guest.Will.Seed);

            // Hard to reach is the last choice, however early he came.
            mai.Guest.IsHard = true;
            village.Run(2.5f);
            Assert.AreEqual("Vinh", lan.Host.Heir);
            CollectionAssert.AreEqual(new[] { "Vinh", "Sơn", "Mai" },
                village["Sơn"].Guest.Will.People.Where(person => person.IsHeir).Select(person => lan.Room.Seats.Single(seat => seat.Person == person.Number).Name));

            // Nobody can come in with what the will says of the others.
            foreach (RoomWill.Person person in mai.Guest.Will.People) Assert.IsFalse(village.Machines.Skip(1).Any(guest => guest.Guest.Ticket == person.Mark) || lan.Host.OwnTicket == person.Mark);
            lan.Host.ReturnToLobby();
            village.Run(2f);
            Assert.IsNull(mai.Guest.Will.Run);
        }

        /// <summary>Everybody in his house shares his router, so whoever is elsewhere is the better host.</summary>
        [Test]
        public void TheHouseOfAHostWhoIsHardToReachComesLast()
        {
            var village = new Village("Lan", "Mai", "Vinh");
            Machine lan = village["Lan"], mai = village["Mai"];
            lan.Host.NearAddressOf = peer => peer == mai.Line.Number ? IPAddress.Parse("192.168.1.7") : null;
            Assert.AreEqual("Mai", lan.Host.Heir);
            lan.Host.IsHard = true;
            Assert.AreEqual("Vinh", lan.Host.Heir);
            village.Run(2.5f);
            Assert.AreEqual(mai.Room.Seats[2].Person, village["Vinh"].Guest.Will.People.First(person => person.IsHeir).Number, "The guests hear of it.");
        }

        /// <summary>A new host who reads the results has a room, but the match in it is only what his guests remember.</summary>
        [Test]
        public void NobodyNewComesIntoAMatchThatIsOver()
        {
            var village = new Village("Lan", "Mai");
            Machine lan = village["Lan"], mai = village["Mai"];
            lan.Host.StartMatch(new RunStage(1ul, 1, 0));
            lan.Host.IsOver = true;
            Machine vinh = village.Add("Vinh");
            village.Run(1f);
            Assert.AreEqual((RoomClientState.Refused, RejectCode.MatchOver), (vinh.Guest.State, vinh.Guest.RejectCode));
            village.Come(mai, lan, mai.Guest.Ticket);
            village.Run(1f);
            Assert.AreEqual(RoomClientState.Inside, mai.Guest.State, "Who was in it comes back.");
            lan.Host.ReturnToLobby();
            village.Come(vinh, lan, 0ul);
            village.Run(1f);
            Assert.AreEqual((RoomClientState.Inside, false), (vinh.Guest.State, lan.Host.IsOver));
        }

        [Test]
        public void AWillSurvivesLossRepetitionAndMixedParts()
        {
            var random = new SimRandom(3ul, RandomStream.Bot);
            var parts = new WillParts();
            var run = new byte[RoomWill.MostRunBytes];
            for (int i = 0; i < run.Length; i++) run[i] = (byte)random.Range(0, 256);
            RoomWill Make(byte reign)
            {
                var will = new RoomWill { RoomId = 0xDEADBEEF, Reign = reign, Code = "K7XM4QPT", Seed = ulong.MaxValue, Run = run };
                for (int i = 0; i < 6; i++) will.People.Add(new RoomWill.Person { Number = (ushort)(60000 + i), Mark = ulong.MaxValue - (ulong)i, IsHeir = i > 0, Near = i == 2 ? IPAddress.Parse("192.168.1.7") : null });
                for (int i = 0; i < 32; i++) will.SentAway.Add((ulong)i + 1ul);
                return will;
            }
            byte[] first = new byte[RoomWill.MostBytes], second = new byte[RoomWill.MostBytes], packet = new byte[NetProtocol.MaxPacketBytes];
            int firstLength = Make(1).Write(first), secondLength = Make(2).Write(second);
            Assert.AreEqual(firstLength, secondLength);
            Assert.Greater(RoomWill.PartsOf(firstLength), 7);
            RoomWill whole = null;
            int packets = 0;
            for (; whole == null || whole.Reign != 2; packets++)
            {
                Assert.Less(packets, 5000);
                // The old will is still on its way while the new one comes, but only at first.
                bool old = packets < 40 && random.Range(0, 2) == 0;
                int part = random.Range(0, RoomWill.PartsOf(firstLength));
                int length = RoomWill.WritePart(packet, old ? (byte)1 : (byte)2, old ? first : second, firstLength, part);
                Assert.LessOrEqual(length + NetProtocol.ChecksumBytes + SealedLine.ExtraBytes + 48, 1280, "A packet fits through every network with IPv6.");
                if (random.Range(0, 3) == 0) continue;
                whole = parts.Add(packet, length, out _) ?? whole;
            }
            Assert.AreEqual((0xDEADBEEFu, "K7XM4QPT", ulong.MaxValue, 6, 32), (whole.RoomId, whole.Code, whole.Seed, whole.People.Count, whole.SentAway.Count));
            CollectionAssert.AreEqual(run, whole.Run);
            Assert.AreEqual((60002, "192.168.1.7"), ((int)whole.People[2].Number, whole.People[2].Near.ToString()));

            // Whatever a host says, a guest does not break.
            for (int round = 0; round < 20000; round++)
            {
                int length = random.Range(0, 1010);
                for (int i = 0; i < length; i++) packet[i] = (byte)random.Range(0, 256);
                if (round % 2 == 0 && length > 5) (packet[2], packet[3], packet[4]) = (0, (byte)(length - 5), (byte)(length - 5 >> 8));
                Assert.DoesNotThrow(() => parts.Add(packet, length, out _));
            }
        }

        [Test]
        public void TheHostLeavesAndTheNextOneBeginsTheStageAgainWithEverybody()
        {
            var village = new Village("Lan", "Mai", "Vinh", "Sơn");
            Machine lan = village["Lan"], mai = village["Mai"], vinh = village["Vinh"];
            vinh.Guest.Choose(5, true);
            village.Run(1f);
            var run = new RunStage(1234ul, 3, 5, new RunVariant(2, 77u));
            village.StartMatch(lan, run);
            village.Run(3f);
            string names = Names(vinh);
            byte round = mai.Room.Round;

            lan.Host.Dispose();
            lan.Off = true;
            village.Run(0.1f);
            Assert.IsTrue(mai.Mine, "The first in line does not wait for anybody.");
            Assert.AreEqual((RoomPhase.Match, (byte)(round + 1), 1), (mai.Room.Phase, mai.Room.Round, (int)mai.Host.Reign));
            Assert.AreEqual((1234ul, 3, 5), (mai.Room.Run.Seed, (int)mai.Room.Run.Stage, (int)mai.Room.Run.Choices));
            Assert.IsTrue(mai.Host.Holds, "The match waits until the others are back.");
            village.Run(3f);
            foreach (string name in new[] { "Vinh", "Sơn" })
            {
                Machine guest = village[name];
                Assert.AreEqual((RoomClientState.Inside, (byte)(round + 1)), (guest.Guest.State, guest.Room.Round));
                Assert.AreEqual(SeatHolder.Person, mai.HolderOf(name));
            }
            Assert.AreEqual((5, 1), (vinh.Seat, mai.Seat));
            Assert.AreEqual(names.Replace("Lan", "-"), Names(mai), "Everybody has his seat, and a bot the one of the old host.");
            Assert.AreEqual("K7XM4QPT", mai.Host.Code);
            Assert.AreEqual(vinh.Guest.Will.Reign, 1);

        }

        [Test]
        public void TheOldHostComesBackToHisSurvivor([Values(false, true)] bool said)
        {
            var village = new Village("Lan", "Mai", "Vinh");
            Machine lan = village["Lan"], mai = village["Mai"];
            village.StartMatch(lan, new RunStage(1234ul, 1, 0));
            village.Run(2f);
            ulong ticket = lan.Host.OwnTicket;
            if (said) lan.Host.Dispose();
            lan.Off = true;
            village.Run(18f);
            Assert.IsTrue(mai.Mine);
            Assert.AreEqual(said ? SeatHolder.Bot : SeatHolder.Away, mai.Room.Seats[0].Holder);
            lan.Host = null;
            lan.Off = false;
            village.Come(lan, mai, ticket);
            village.Run(1f);
            Assert.AreEqual((RoomClientState.Inside, 0, "Lan"), (lan.Guest.State, lan.Seat, mai.Room.Seats[0].Name));
            Assert.AreEqual(3, mai.Room.People);
            Assert.AreEqual("Vinh", mai.Host.Heir, "Who comes back is not the first in line again.");
        }

        [Test]
        public void AHostWhoVanishesIsReplacedAfterAWhile()
        {
            var village = new Village("Lan", "Mai", "Vinh");
            Machine lan = village["Lan"], mai = village["Mai"], vinh = village["Vinh"];
            village.StartMatch(lan, default, 555ul);
            village.Run(2f);
            lan.Off = true;
            float then = village.Now;
            village.Run(14f);
            Assert.IsFalse(mai.Mine, "His line may heal.");
            village.Run(4f);
            Assert.IsTrue(mai.Mine);
            Assert.That(mai.FoundAt - then, Is.InRange(14f, 16.5f));
            Assert.AreEqual(RoomClientState.Inside, vinh.Guest.State);
            Assert.AreEqual(555ul, vinh.Guest.Will.Seed, "A match on its own has the same seed again.");
            Assert.IsTrue(vinh.Room.Phase == RoomPhase.Match && !vinh.Room.Run.Exists);
        }

        [Test]
        public void WhenTheFirstInLineIsGoneTooTheSecondFollows()
        {
            var village = new Village("Lan", "Mai", "Vinh", "Sơn");
            Machine lan = village["Lan"], vinh = village["Vinh"], son = village["Sơn"];
            village.StartMatch(lan, new RunStage(1ul, 0, 0));
            village.Run(2f);
            village["Mai"].Off = true;
            lan.Host.Dispose();
            lan.Off = true;
            float then = village.Now;
            village.Run(20f);
            Assert.IsTrue(vinh.Mine && !son.Mine);
            Assert.That(vinh.FoundAt - then, Is.InRange(11.9f, 12.5f));
            Assert.AreEqual(2, vinh.Host.Reign, "Higher than the first in line would have had.");
            Assert.AreEqual((RoomClientState.Inside, SeatHolder.Away), (son.Guest.State, vinh.HolderOf("Mai")));
            // Nobody waits for him for ever.
            Assert.IsTrue(vinh.Host.Holds);
            village.Run(RoomHost.ReturnSeconds);
            Assert.IsFalse(vinh.Host.Holds);
        }

        [Test]
        public void ABrokenLineOfAGuestLeadsBackToTheOldHost()
        {
            var village = new Village("Lan", "Mai", "Vinh");
            Machine lan = village["Lan"], mai = village["Mai"];
            village.StartMatch(lan, new RunStage(1ul, 1, 0));
            village.Run(2f);
            village.Cut(mai);
            village.Run(40f);
            Assert.IsFalse(mai.Mine, "Whoever reaches nobody does not become a host.");
            Assert.AreEqual(SeatHolder.Away, lan.HolderOf("Mai"));
            village.Cut(mai, false);
            village.Run(4f);
            Assert.AreEqual((RoomClientState.Inside, 1, SeatHolder.Person), (mai.Guest.State, mai.Seat, lan.HolderOf("Mai")));
            Assert.AreEqual(0, mai.Guest.Will.Reign);

            // He stays away for good: he is told so and not left waiting.
            village.Cut(mai);
            village.Run(52f);
            Assert.AreEqual((SuccessionStep.Lost, false), (mai.Step, mai.Mine));
        }

        [Test]
        public void ALobbyOpensAgainAndKeepsNobodysSeatForLong()
        {
            var village = new Village("Lan", "Mai", "Vinh", "Sơn");
            Machine lan = village["Lan"], mai = village["Mai"], vinh = village["Vinh"];
            vinh.Guest.Choose(4, true);
            village.Run(1f);
            village["Sơn"].Off = true;
            lan.Host.Dispose();
            lan.Off = true;
            village.Run(4f);
            Assert.AreEqual((RoomPhase.Lobby, 1, 4), (mai.Room.Phase, mai.Seat, vinh.Seat));
            Assert.AreEqual(2, mai.Room.People);
            Assert.AreEqual(SeatHolder.Away, mai.HolderOf("Sơn"));
            village.Run(RoomHost.ReturnSeconds);
            Assert.AreEqual("- Mai - - Vinh -", Names(vinh));
            mai.Host.StartMatch(new RunStage(2ul, 0, 0));
            village.Run(1f);
            Assert.AreEqual(RoomPhase.Match, vinh.Room.Phase);
        }

        [Test]
        public void TheRoomGoesOnFromHostToHostUntilOneIsLeft()
        {
            var village = new Village("Lan", "Mai", "Vinh", "Sơn", "Khoa", "Tí");
            village.StartMatch(village["Lan"], new RunStage(1ul, 2, 0));
            village.Run(2f);
            string[] order = { "Lan", "Mai", "Vinh", "Sơn", "Khoa" };
            for (int i = 0; i < order.Length; i++)
            {
                Machine host = village[order[i]];
                Assert.IsNotNull(host.Host, order[i]);
                Assert.AreEqual((i, 6 - i), ((int)host.Host.Reign, host.Room.People));
                Assert.AreEqual(2, host.Room.Run.Stage);
                host.Host.Dispose();
                host.Off = true;
                village.Run(5f);
            }
            Machine last = village["Tí"];
            Assert.IsTrue(last.Mine, "The last one plays on with the bots.");
            Assert.AreEqual((1, 5), (last.Room.People, last.Seat));
            village.Run(1f);
            Assert.IsFalse(last.Host.Holds, "Nobody is left to wait for.");
        }

        [Test]
        public void WhoWasSentAwayStaysAwayFromTheNextHostToo()
        {
            var village = new Village("Lan", "Mai", "Vinh", "Sơn");
            Machine lan = village["Lan"], mai = village["Mai"], son = village["Sơn"];
            village.StartMatch(lan, new RunStage(1ul, 1, 0));
            ulong ticket = son.Guest.Ticket;
            Assert.IsTrue(lan.Host.SendAway("Sơn"));
            son.Off = true;
            village.Run(2f);
            lan.Host.Dispose();
            lan.Off = true;
            village.Run(3f);
            Assert.IsTrue(mai.Mine);
            son.Off = false;
            village.Come(son, mai, ticket);
            village.Run(1f);
            Assert.AreEqual((RoomClientState.Refused, RejectCode.SentAway), (son.Guest.State, son.Guest.RejectCode));
            mai.Host.ReturnToLobby();
            village.Come(son, mai, ticket);
            village.Run(1f);
            Assert.AreEqual(RoomClientState.Inside, son.Guest.State);
        }

        /// <summary>With real sockets on this machine, and without a code: nothing goes to the Internet.</summary>
        [Test]
        public void ANewHostInTheLocalNetworkIsFoundByTheNumberOfTheRoom()
        {
            using UdpTransport first = UdpTransport.Host(0, out int port);
            var old = new RoomHost(first, Rules, "Lan");
            first.AnswerStranger = old.AnswerQuery;
            var will = new RoomWill { RoomId = 0u };
            var last = new RoomState();
            last.Seats[1] = new RoomSeat { Holder = SeatHolder.Person, Name = "Mai", Person = 2 };
            // Its number is a secret of the room until somebody asks.
            var finder = new RoomFinder(Rules, port, broadcasts: false);
            for (int i = 0; i < 40 && finder.Rooms.Count == 0; i++, System.Threading.Thread.Sleep(5))
            {
                finder.Update(0.1f);
                old.Update(0.1f);
            }
            will.RoomId = finder.Rooms.Single().Id;
            finder.Dispose();
            old.Update(0f);

            UdpTransport second = null;
            for (int next = port + 1; second == null && next < port + RoomSearch.Ports; next++)
                try { second = UdpTransport.Host(next); }
                catch (System.Net.Sockets.SocketException) { }
            if (second == null) Assert.Ignore("Every port nearby is taken.");
            using (second)
            {
                var after = new Succession(will, last, 1, true);
                using var search = new RoomSearch(after, Rules, port, null, wasNear: true, localNetwork: false, online: false);
                IRoomSearch state = search;
                RoomHost heir = null;
                for (int i = 0; i < 400 && !state.IsFound; i++, System.Threading.Thread.Sleep(2))
                {
                    if (i == 50)
                    {
                        Assert.IsFalse(state.IsFound, "The old host is still there, and he is not meant.");
                        heir = new RoomHost(second, Rules, will, last, 1, true, 1);
                        second.AnswerStranger = heir.AnswerQuery;
                    }
                    old.Update(0.05f);
                    heir?.Update(0.05f);
                    search.Update(0.05f);
                }
                Assert.IsTrue(state.IsFound);
                Assert.AreEqual("127.0.0.1:" + second.LocalPort, search.Address);
                Assert.IsNull(search.LineKey);
                search.Line.Dispose();
            }
        }

        [Test]
        public void ANewHostWhomNobodyReachesIsToldApartFromNone()
        {
            var village = new Village("Lan", "Mai", "Vinh");
            Machine lan = village["Lan"], vinh = village["Vinh"];
            village.StartMatch(lan, new RunStage(1ul, 1, 0));
            village.Run(2f);
            village.NoWay = true;
            lan.Host.Dispose();
            lan.Off = true;
            village.Run(3f);
            Assert.AreEqual((SuccessionStep.Lost, true, false), (vinh.Step, vinh.Change.HasNoWay, vinh.Mine));
        }
    }
}
