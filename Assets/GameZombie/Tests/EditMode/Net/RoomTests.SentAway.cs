using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using GameZombie.Net;
using GameZombie.Sim;
using NUnit.Framework;

namespace GameZombie.Tests
{
    /// <summary>The host asks a guest to leave.</summary>
    public partial class RoomTests
    {
        private static TestRoom WithMaiAndVinh(out Player mai, out Player vinh)
        {
            var room = new TestRoom();
            mai = room.Enter("Mai");
            vinh = room.Enter("Vinh");
            room.Run(0.3f);
            return room;
        }

        [Test]
        public void WhoIsSentAwayKnowsWhyAndABotGoesOnAtOnce()
        {
            TestRoom room = WithMaiAndVinh(out Player mai, out Player vinh);
            room.StartMatch();
            room.Follow(mai);
            room.Follow(vinh);
            room.Run(1f);
            Assert.IsTrue(room.Stage.Sim.Survivor(1).IsHuman && room.Stage.Sim.Survivor(2).IsHuman);
            var before = new RoomState();
            before.CopyFrom(vinh.Room.Room);

            Assert.IsTrue(room.Host.SendAway("Mai"));
            Assert.IsFalse(room.Stage.Sim.Survivor(1).IsHuman);
            Assert.AreEqual((SeatHolder.Bot, 2), (room.Seats[1].Holder, room.Host.State.People));
            room.Run(0.1f);
            Assert.AreEqual((RoomClientState.Refused, RejectCode.SentAway), (mai.Room.State, mai.Room.RejectCode));
            Assert.AreEqual((RoomClientState.Inside, ClientState.Playing, true), (vinh.Room.State, vinh.Room.Match.State, room.Stage.Sim.Survivor(2).IsHuman), "Nothing happens to the others.");
            var news = new List<RoomNews>();
            RoomNews.Compare(before, vinh.Room.Room, 2, news);
            Assert.AreEqual((RoomNewsKind.Left, "Mai"), (news.Single().Kind, news.Single().Name), "And they are not told who wanted it.");
            Assert.AreEqual(SeatHolder.Bot, vinh.Room.Room.Seats[1].Holder);
        }

        [Test]
        public void TheTicketOpensNothingUntilTheGameIsOver()
        {
            TestRoom room = WithMaiAndVinh(out Player mai, out Player vinh);
            Player Back()
            {
                Player again = room.Enter("Mai", ticket: mai.Room.Ticket);
                room.Run(0.3f);
                return again;
            }
            var run = new RunStage(7ul, 0, 0);
            room.Host.StartMatch(run);
            Assert.IsTrue(room.Host.SendAway("Mai"));
            Player refused = Back();
            Assert.AreEqual((RoomClientState.Refused, RejectCode.SentAway, 2), (refused.Room.State, refused.Room.RejectCode, room.Host.State.People));
            room.Host.StartMatch(new RunStage(7ul, 1, 0));
            Assert.AreEqual(RejectCode.SentAway, Back().Room.RejectCode, "The next stage is the same game.");
            room.Host.ReturnToLobby();
            Assert.AreEqual(RoomClientState.Inside, Back().Room.State);

            // Out of the lobby: the ban is for the game that comes. After it the host may start another one without a lobby.
            Player mine = room.Players.Last();
            Assert.IsTrue(room.Host.SendAway("Mai"));
            room.Run(0.1f);
            Assert.AreEqual(RejectCode.SentAway, mine.Room.RejectCode);
            mai = mine;
            room.Host.StartMatch(run);
            Assert.AreEqual(RejectCode.SentAway, Back().Room.RejectCode);
            room.Host.StartMatch(new RunStage(8ul, 0, 0));
            Assert.AreEqual(RoomClientState.Inside, Back().Room.State);
            Assert.AreEqual((RoomClientState.Inside, 2), (vinh.Room.State, vinh.Room.Seat));

            // Nobody else pays for it: a newcomer has no ticket at all.
            Assert.IsTrue(room.Host.SendAway("Mai"));
            Player other = room.Enter("Sơn");
            room.Run(0.3f);
            Assert.AreEqual((RoomClientState.Inside, 3), (other.Room.State, room.Host.State.People));
        }

        [Test]
        public void OnlyGuestsWhoAreThereAreSentAway()
        {
            TestRoom room = WithMaiAndVinh(out Player mai, out Player vinh);
            Assert.IsFalse(room.Host.SendAway("Lan"), "Not the host.");
            Assert.IsFalse(room.Host.SendAway(null), "Not a bot.");
            Assert.IsFalse(room.Host.SendAway("Sơn"));
            Assert.AreEqual(3, room.Host.State.People);
            vinh.Room.Dispose();
            room.Run(0.1f);
            Assert.IsFalse(room.Host.SendAway("Vinh"), "Gone by himself while the host was asked if he is sure.");

            // The line has been broken for so long that the host has forgotten it. The seat still waits, and that ends now.
            room.StartMatch();
            mai.Line.Cut = true;
            room.Run(31f);
            Assert.AreEqual(SeatHolder.Away, room.Seats[1].Holder);
            Assert.IsTrue(room.Host.SendAway("Mai"));
            Assert.AreEqual(SeatHolder.Bot, room.Seats[1].Holder);
            Player again = room.Enter("Mai", ticket: mai.Room.Ticket);
            room.Run(0.3f);
            Assert.AreEqual(RejectCode.SentAway, again.Room.RejectCode);
        }

        /// <summary>The level is there, the match is not: refusals of a match must not swallow the one of the room.</summary>
        [Test]
        public void WhoIsStillLoadingIsSentAwayAsWell()
        {
            TestRoom room = WithMaiAndVinh(out Player mai, out Player vinh);
            room.Host.StartMatch();
            room.Stage = new NetFixture(crowd: false);
            room.Follow(mai);
            Assert.AreEqual(ClientState.Connecting, mai.Room.Match.State);
            Assert.IsTrue(room.Host.SendAway("Mai"));
            room.Run(0.1f);
            Assert.AreEqual((RoomClientState.Refused, RejectCode.SentAway), (mai.Room.State, mai.Room.RejectCode));
        }

        /// <summary>A transport that says nothing for a while, and nobody notices.</summary>
        private sealed class Gagged : ITransport
        {
            private readonly ITransport _inner;
            public bool Quiet;
            public Gagged(ITransport inner) => _inner = inner;
            public event ReceivePacket Received { add => _inner.Received += value; remove => _inner.Received -= value; }
            public event Action<int> Disconnected { add => _inner.Disconnected += value; remove => _inner.Disconnected -= value; }
            public void Send(int peer, byte[] packet, int length) { if (!Quiet) _inner.Send(peer, packet, length); }
            public void Poll(float dt) => _inner.Poll(dt);
            public void Drop(int peer) => _inner.Drop(peer);
            public void Dispose() => _inner.Dispose();
        }

        [Test]
        public void EveryWordOfItMayGetLostOverUdp([Values(false, true)] bool lost)
        {
            var gagged = new Gagged(UdpTransport.Host(0, out int port));
            using var host = new RoomHost(gagged, 7ul, new BotConfig(), "Lan", WeaponId.Rifle);
            using var mai = new RoomClient(UdpTransport.Join("127.0.0.1:" + port), 7ul, "Mai", WeaponId.Rifle);
            void Until(RoomClient client, RoomClientState state)
            {
                for (float t = 0f; t < 4f && client.State != state; t += 0.01f)
                {
                    host.Update(0.01f);
                    client.Update(0.01f);
                    Thread.Sleep(1);
                }
                Assert.AreEqual(state, client.State);
            }
            Until(mai, RoomClientState.Inside);
            ulong ticket = mai.Ticket;

            gagged.Quiet = lost;
            Assert.IsTrue(host.SendAway("Mai"));
            gagged.Quiet = false;
            // The host does not know this address any more. It asks for the proof, and then the ticket speaks for itself.
            Until(mai, RoomClientState.Refused);
            Assert.AreEqual((RejectCode.SentAway, 1), (mai.RejectCode, host.State.People));
            using var again = new RoomClient(UdpTransport.Join("127.0.0.1:" + port), 7ul, "Mai", WeaponId.Rifle, ticket);
            Until(again, RoomClientState.Refused);
            Assert.AreEqual(RejectCode.SentAway, again.RejectCode);
        }

        [TestCase("192.168.1.20", "192.168.1.20:27015", true)]
        [TestCase("192.168.1.20:27015", " 192.168.1.20", true)]
        [TestCase("192.168.1.20:27016", "192.168.1.20", false)]
        [TestCase("192.168.1.21", "192.168.1.20", false)]
        [TestCase("192.168.1.20", null, false)]
        [TestCase(null, null, false)]
        public void TheSameHostHasTwoNames(string one, string other, bool same) => Assert.AreEqual(same, UdpTransport.IsSameAddress(one, other));
    }
}
