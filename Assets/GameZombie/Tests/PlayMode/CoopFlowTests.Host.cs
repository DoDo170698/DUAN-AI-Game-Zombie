using System;
using System.Collections;
using GameZombie.Client;
using GameZombie.Host;
using GameZombie.Net;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace GameZombie.Tests
{
    /// <summary>The host goes, and the room goes on with the player of this machine. The host has no picture, and nothing leaves this machine.</summary>
    public partial class CoopFlowTests
    {
        private RoomHost _lan;

        /// <summary>The player of this machine sits in the lobby of Lan and has all he needs in case she goes.</summary>
        private IEnumerator EnterRoomOfLan()
        {
            _lan = new RoomHost(new SealedLine(UdpTransport.Host(0, out int port), true), _shell.Rooms.RulesHash, "Lan");
            _shell.Menu.Open(new CoopScreen(_shell));
            _shell.Rooms.Join("127.0.0.1:" + port, "Lan");
            yield return WithLan(() => _shell.Menu.Top is LobbyScreen && _shell.Rooms.Session.Client.Will != null, "the lobby", 5f);
        }

        private IEnumerator WithLan(Func<bool> done, string what, float seconds = 180f) => Until(() =>
        {
            _lan.Update(Time.unscaledDeltaTime);
            return done();
        }, what, seconds);

        /// <summary>Lan calls a match, and she is gone as soon as its level is there.</summary>
        private IEnumerator LoseLanInAMatch(RunStage stage, ulong seed, byte[] run)
        {
            _lan.StartMatch(stage, seed, run);
            yield return WithLan(() => !_shell.IsLoading && Match != null && _shell.Rooms.Session.Client.Will.Seed == seed && _shell.Rooms.Session.Client.Will.Run?.Length == run?.Length, "the level is there");
            MatchSession before = Match;
            int seat = _shell.Rooms.Session.Seat;
            _lan.Dispose();
            yield return Until(() => !_shell.IsLoading && Match != null && Match != before && Match.Runner.View != null, "the match begins once more");
            Assert.IsTrue(_shell.Rooms.Session.IsHost);
            Assert.AreEqual((seat, SeatHolder.Person, 1), (_shell.Rooms.Session.Seat, Seat(seat).Holder, _shell.Rooms.Session.Room.People));
            yield return Until(() => !Match.Runner.Held && Match.Runner.View.Match.Tick > 0u && _shell.Menu.Count == 0, "it waits for nobody", 10f);
            Assert.IsTrue(Match.Runner.View.Survivor(seat).IsHuman);
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator TheLobbyStaysWhenItsHostLeaves()
        {
            yield return EnterRoomOfLan();
            int seat = _shell.Rooms.Session.Seat;
            _lan.Dispose();
            yield return Until(() => _shell.Menu.Top is MessageBox, "the room has a new host", 3f);
            yield return null;
            Assert.IsTrue(MenuSays(UiText.YouAreHostTitle) && MenuSays(UiText.YouAreHostNote));
            yield return InterfaceFlowTests.Picture(_shell, "coop-new-host");
            Assert.IsTrue(_shell.Rooms.Session.IsHost);
            Assert.AreEqual((seat, 1), (_shell.Rooms.Session.Seat, _shell.Rooms.Session.Room.People));
            Assert.IsTrue(_shell.Menu.OnPausePressed());
            Assert.IsInstanceOf<LobbyScreen>(_shell.Menu.Top);
            // Friends come to the same place as before.
            _guest = new RoomClient(_line = LineTo(_shell.Rooms.Session.Address), _shell.Rooms.RulesHash, "Mai");
            yield return Until(() => _shell.Rooms.Session.Room.People == 2, "another guest comes in", 5f);
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator AMatchBeginsOnceMoreWhenItsHostLeaves()
        {
            yield return EnterRoomOfLan();
            yield return LoseLanInAMatch(default, 77ul, null);
            Assert.AreEqual(77ul, Match.Runner.View.Match.Seed);
            Assert.IsNull(_shell.Run.Carry);
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator ARunGoesOnFromTheStartOfItsStageWhenTheHostLeaves()
        {
            _shell.Config.Run.enabled = true;
            yield return EnterRoomOfLan();
            var hers = new RunDirector(_shell.Config, null);
            hers.BeginAt(77ul, 2, WeaponId.Pistol);
            hers.Carry.Kills = 512;
            yield return LoseLanInAMatch(hers.Stage, 0ul, RunSaveStore.Pack(hers.Carry, _shell.Rooms.RulesHash));
            RunCarry carry = Match.Runner.Simulation.Context.Stage.Before;
            Assert.AreEqual((77ul, 1, hers.Carry.Choices, 512), (carry.RunSeed, (int)carry.Stage, carry.Choices, carry.Kills));
            Assert.AreEqual(hers.Plan.Seed, Match.Runner.View.Match.Seed);
            Assert.IsFalse(_shell.Run.Saves, "It is the run of a room, not his own.");
        }
    }
}
