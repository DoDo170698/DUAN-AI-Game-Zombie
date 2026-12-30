using System;
using System.Text;
using GameZombie.Host;
using GameZombie.Net;
using GameZombie.Sim;
using NUnit.Framework;

namespace GameZombie.Tests
{
    /// <summary>The run as every guest of a room has it, in case he is the next host.</summary>
    public class RunOfRoomTests
    {
        private readonly MatchConfig _config = new MatchConfig();

        [Test]
        public void TheNextHostHasTheSameRun()
        {
            RunCarry run = RunSaveTests.Carry();
            RunCarry back = RunSaveStore.Unpack(RunSaveStore.Pack(run, 5ul), 5ul, _config);
            Assert.AreEqual((run.RunSeed, run.Stage, run.Choices, run.Elapsed, run.Kills, run.TeamCards, run.TeamTurns, run.TeamTurnsDone, run.Variant),
                (back.RunSeed, back.Stage, back.Choices, back.Elapsed, back.Kills, back.TeamCards, back.TeamTurns, back.TeamTurnsDone, back.Variant));
            CollectionAssert.AreEqual(run.Team, back.Team);
            Assert.IsNull(RunSaveStore.Pack(null, 5ul), "A match of its own has none.");
            Assert.IsNull(RunSaveStore.Pack(RunCarry.Begin(9ul), 5ul), "Before the first stage everybody knows all there is.");
        }

        /// <summary>One that is too long would not be sent, and then the team ends in the lobby.</summary>
        [Test]
        public void ALongRunFitsIntoAWill()
        {
            RunCarry run = RunSaveTests.Carry();
            (run.Elapsed, run.Kills, run.CardPool, run.TeamCards) = (12345.678f, int.MaxValue, uint.MaxValue, uint.MaxValue);
            object stats = new SurvivorStats();
            foreach (System.Reflection.FieldInfo field in typeof(SurvivorStats).GetFields()) if (field.FieldType == typeof(int)) field.SetValue(stats, 1234567);
            for (int id = 0; id < run.Team.Length; id++)
            {
                run.Team[id] = run.Team[3];
                (run.Team[id].Stats, run.Team[id].Cards) = ((SurvivorStats)stats, uint.MaxValue);
            }
            int bytes = RunSaveStore.Pack(run, ulong.MaxValue).Length;
            TestContext.WriteLine(bytes + " bytes");
            Assert.Less(bytes, RoomWill.MostRunBytes);
        }

        /// <summary>It comes from another machine.</summary>
        [Test]
        public void WhateverIsWrongWithItThereIsNoRun()
        {
            byte[] good = RunSaveStore.Pack(RunSaveTests.Carry(), 5ul);
            Assert.IsNull(RunSaveStore.Unpack(good, 6ul, _config), "Played with other numbers.");
            Assert.IsNull(RunSaveStore.Unpack(null, 5ul, _config));
            Assert.IsNull(RunSaveStore.Unpack(new byte[0], 5ul, _config));
            Assert.IsNull(RunSaveStore.Unpack(new byte[] { 0xff, 0xfe, 0 }, 5ul, _config));
            Assert.IsNull(RunSaveStore.Unpack(new byte[65 * 1024], 5ul, _config));
            for (int length = 1; length < good.Length; length += 97) Assert.IsNull(RunSaveStore.Unpack(good.AsSpan(0, length).ToArray(), 5ul, _config), length + " bytes of it");
            string text = Encoding.UTF8.GetString(good);
            Assert.IsNull(RunSaveStore.Unpack(Encoding.UTF8.GetBytes(text.Replace("\"Stage\":2", "\"Stage\":9")), 5ul, _config));
        }

        [Test]
        public void ItIsNotTheRunHeKeepsForHimself()
        {
            var director = new RunDirector(_config, null);
            RunCarry run = RunSaveTests.Carry();
            director.TakeOver(run);
            Assert.AreSame(run, director.Carry);
            Assert.IsFalse(director.Saves);
            Assert.AreEqual(RunStage.Of(run), director.Stage);
            Assert.Throws<ArgumentNullException>(() => director.TakeOver(null));
        }
    }
}
