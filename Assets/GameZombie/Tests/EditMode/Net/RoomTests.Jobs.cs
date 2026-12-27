using System.Linq;
using GameZombie.Net;
using GameZombie.Sim;
using NUnit.Framework;

namespace GameZombie.Tests
{
    /// <summary>Everybody may choose who he is in the lobby: the seat of a bot, and with it its job.</summary>
    public partial class RoomTests
    {
        [Test]
        public void InTheLobbyEverybodyMayTakeTheSeatOfABot()
        {
            TestRoom room = WithMaiAndVinh(out Player mai, out Player vinh);
            mai.Room.Weapon = WeaponId.Shotgun;
            mai.Room.Choose(4, true);
            room.Run(0.3f);
            Assert.AreEqual((4, "Mai", WeaponId.Shotgun, true), (mai.Room.Seat, room.Seats[4].Name, room.Seats[4].Weapon, room.Seats[4].SecondCard));
            Assert.AreEqual((SeatHolder.Bot, false), (room.Seats[1].Holder, room.Seats[1].SecondCard));
            Assert.AreEqual((3, true), (room.Host.State.People, vinh.Room.Room.Seats[4].SecondCard), "The others see it.");

            Assert.IsTrue(room.Host.Choose(5, true));
            room.Run(0.3f);
            Assert.AreEqual((5, 5, "Lan"), (room.Host.State.HostSeat, vinh.Room.Room.HostSeat, vinh.Room.Room.HostName));
            Assert.AreEqual(SeatHolder.Bot, room.Seats[0].Holder);
            Assert.IsFalse(room.Host.Choose(4, false), "Mai is there.");
            Assert.IsFalse(room.Host.SendAway("Lan"));

            // The first seat is a seat like any other now.
            Player son = room.Enter("Sơn");
            room.Run(0.3f);
            Assert.AreEqual((0, RoomClientState.Inside), (son.Room.Seat, son.Room.State));
            room.StartMatch();
            foreach (Player player in room.Players) room.Follow(player);
            room.Run(1f);
            CollectionAssert.AreEquivalent(new[] { 4, 2, 0 }, room.Players.Select(player => player.Room.Match.SurvivorId));
            for (int id = 0; id < 6; id++) Assert.AreEqual(new[] { 0, 2, 4 }.Contains(id), room.Stage.Sim.Survivor(id).IsHuman, "survivor " + id);
        }

        [Test]
        public void ASeatThatIsTakenIsNotGivenLaterEither()
        {
            TestRoom room = WithMaiAndVinh(out Player mai, out Player vinh);
            int before = mai.Room.Seat;
            mai.Room.Choose(vinh.Room.Seat, true);
            room.Run(0.3f);
            Assert.AreEqual((before, false), (mai.Room.Seat, room.Seats[before].SecondCard), "Neither the seat nor the card that belongs to it.");
            int free = vinh.Room.Seat;
            vinh.Room.Dispose();
            room.Players.Remove(vinh);
            room.Run(2f);
            Assert.AreEqual(before, mai.Room.Seat);
            mai.Room.Choose(free, true);
            room.Run(0.3f);
            Assert.AreEqual((free, true), (mai.Room.Seat, room.Seats[free].SecondCard), "Asked again it is free.");
            mai.Room.Choose(free, false);
            room.Run(0.3f);
            Assert.IsFalse(room.Seats[free].SecondCard);
        }

        [Test]
        public void ANewcomerGetsTheSurvivorHeWantsWhileABotHasIt()
        {
            TestRoom room = WithMaiAndVinh(out Player mai, out _);
            Player son = room.Enter("Sơn"), tam = room.Enter("Tâm");
            son.Room.Choose(5, false);
            tam.Room.Choose(mai.Room.Seat, true);
            room.Run(0.5f);
            Assert.AreEqual(5, son.Room.Seat);
            Assert.AreEqual(RoomClientState.Inside, tam.Room.State);
            Assert.AreNotEqual(mai.Room.Seat, tam.Room.Seat);

            // While a match runs everybody stays who he is, and so does the host.
            room.StartMatch();
            son.Room.Choose(3, true);
            Assert.IsFalse(room.Host.Choose(3, false));
            room.Run(0.5f);
            Assert.AreEqual((5, 0), (son.Room.Seat, room.Host.State.HostSeat));
        }

        [Test]
        public void WhoHasMovedComesBackToTheSameSurvivor()
        {
            TestRoom room = WithMaiAndVinh(out Player mai, out _);
            mai.Room.Choose(5, false);
            room.Run(0.3f);
            room.StartMatch();
            mai.Line.Cut = true;
            room.Run(5f);
            Player again = room.Enter("Mai", ticket: mai.Room.Ticket);
            room.Run(0.3f);
            Assert.AreEqual((5, RoomClientState.Inside), (again.Room.Seat, again.Room.State));
        }

        [Test]
        public void ThePacketsCarryItAndAWrongSeatIsRefused()
        {
            var packet = new byte[NetProtocol.MaxPacketBytes];
            var room = new RoomState { HostSeat = 3 };
            room.Seats[3] = new RoomSeat { Holder = SeatHolder.Person, Name = "Lan", SecondCard = true };
            var read = new RoomState();
            bool Read()
            {
                var writer = new BitWriter(packet);
                room.Write(writer);
                var reader = new BitReader(packet, writer.Bytes);
                return read.Read(ref reader);
            }
            Assert.IsTrue(Read());
            Assert.AreEqual((3, "Lan", true, false), (read.HostSeat, read.HostName, read.Seats[3].SecondCard, read.Seats[2].SecondCard));
            foreach (int seat in new[] { 6, 7 })
            {
                room.HostSeat = seat;
                Assert.IsFalse(Read());
            }
            foreach ((byte wish, bool right) in new[] { ((byte)5, true), ((byte)6, false), (Enter.NoWish, true) })
            {
                int length = new Enter { Version = NetProtocol.Version, Name = "Mai", Wish = wish, SecondCard = true }.Write(packet);
                var reader = new BitReader(packet, length);
                reader.Read(8);
                var enter = new Enter();
                Assert.AreEqual(right, enter.Read(ref reader));
                if (right) Assert.AreEqual((wish, true), (enter.Wish, enter.SecondCard));
            }
        }

        [Test]
        public void WhoChangesSeatsHasNeitherLeftNorJoined()
        {
            var before = new RoomState();
            var after = new RoomState();
            before.Seats[0] = after.Seats[0] = new RoomSeat { Holder = SeatHolder.Person, Name = "Lan" };
            before.Seats[1] = after.Seats[4] = new RoomSeat { Holder = SeatHolder.Person, Name = "Mai" };
            var news = new System.Collections.Generic.List<RoomNews>();
            RoomNews.Compare(before, after, 0, news);
            Assert.AreEqual((1, RoomNewsKind.Moved, 4, "Mai"), (news.Count, news[0].Kind, news[0].Seat, news[0].Name));
        }
    }
}
