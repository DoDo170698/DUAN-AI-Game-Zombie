using System.Collections.Generic;
using System.Linq;
using GameZombie.Client;
using GameZombie.Net;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;

namespace GameZombie.Tests
{
    /// <summary>The loudspeakers of the karaoke: what they do in a match, who switches them on, and what the others hear of it.</summary>
    public sealed class KaraokeTests
    {
        /// <summary>The middle of the first room. The hand goes to a point 2 m south of it, and the second room is 100 m away.</summary>
        private static readonly Vector3 Room = new Vector3(0f, 0f, -40f);

        private static KaraokeDef Set(int id, Vector3 room) => new KaraokeDef
        {
            Id = id, Room = room, Stand = room + new Vector3(0f, 0f, -1.2f), Switch = room + new Vector3(0f, 1.1f, -2f), Speaker = room + new Vector3(1f, 1.6f, -2f)
        };

        private static KaraokeDef[] TwoRooms => new[] { Set(0, Room), Set(1, Room + new Vector3(100f, 0f, 0f)) };

        private static MatchFixture Match(bool realHorde = false) => CardKit.Calm(realHorde: realHorde, change: f => f.Level.Karaoke = TwoRooms);

        private static void Press(MatchFixture m, int set = 0, int id = 0)
        {
            m.Place(id, m.Level.Karaoke[set].Stand);
            m.Brains[id].Command.Yaw = 180f;
            m.HoldInteract(id, InteractKind.StartKaraoke, set);
            m.Ticks(1);
            m.Release(id);
        }

        [Test]
        public void EachOnePlaysOneSongAndIsBroken()
        {
            MatchFixture m = Match();
            m.Seconds(0.1f);
            Press(m);
            Assert.AreEqual(KaraokeMode.Playing, m.Sim.Karaoke.Speaker(0).Mode);
            Assert.AreEqual(12f, m.Sim.Karaoke.Speaker(0).Left, 0.1f);
            GameplayEvent told = m.Last(GameplayEventType.KaraokeStarted);
            Assert.AreEqual((0, 0, 12f), (told.ActorId, told.TargetId, told.Value));
            Assert.AreEqual(m.Level.Karaoke[0].Speaker, told.Position);
            m.Seconds(11.5f);
            Assert.AreEqual(KaraokeMode.Playing, m.Sim.Karaoke.Speaker(0).Mode);
            m.Seconds(0.6f);
            Assert.AreEqual((KaraokeMode.Broken, 0f), (m.Sim.Karaoke.Speaker(0).Mode, m.Sim.Karaoke.Speaker(0).Left));
            Press(m);
            Assert.AreEqual((KaraokeMode.Broken, 1), (m.Sim.Karaoke.Speaker(0).Mode, m.Count(GameplayEventType.KaraokeStarted)));
            Press(m, 1);
            Assert.AreEqual((KaraokeMode.Playing, 2), (m.Sim.Karaoke.Speaker(1).Mode, m.Count(GameplayEventType.KaraokeStarted)));
        }

        [Test]
        public void TheKeyFindsItOnlyWhileItWorks()
        {
            MatchFixture m = Match();
            m.Seconds(0.1f);
            m.Place(0, m.Level.Karaoke[0].Stand);
            m.Sim.Context.Survivors[0].Yaw = 180f;
            Assert.IsTrue(InteractionQuery.FindFocus(m.Sim, 0, out InteractKind kind, out int target));
            Assert.AreEqual((InteractKind.StartKaraoke, 0), (kind, target));
            Press(m);
            m.Sim.Context.Survivors[0].Yaw = 180f;
            Assert.IsFalse(InteractionQuery.FindFocus(m.Sim, 0, out _, out _));
            foreach (int wrong in new[] { -1, 2, 255 })
                Assert.IsFalse(InteractionRules.Check(m.Sim, 0, InteractKind.StartKaraoke, wrong, 1000f, out _), "There is no set " + wrong + ".");
        }

        [Test]
        public void WhoeverHuntsSomebodyLeavesHimForTheMusic()
        {
            MatchFixture m = Match(realHorde: true);
            for (int id = 2; id < 6; id++) m.Kill(id);
            m.Place(0, Room + new Vector3(-25f, 0f, 0f));
            m.Place(1, m.Level.Karaoke[0].Stand);
            int hunter = m.Spawn(Room + new Vector3(-12f, 0f, 0f), yaw: 270f), close = m.Spawn(Room + new Vector3(-22f, 0f, 0f), yaw: 270f);
            m.Seconds(0.6f);
            Assert.AreEqual((0, 0), (m.Z(hunter).TargetSurvivorId, m.Z(close).TargetSurvivorId));
            Press(m, id: 1);
            m.Place(1, Room + new Vector3(300f, 0f, 0f));
            m.Seconds(0.6f);
            Assert.AreEqual((ZombieMode.Investigate, -1), (m.Z(hunter).Mode, m.Z(hunter).TargetSurvivorId));
            Assert.AreEqual(0, m.Z(close).TargetSurvivorId, "Nobody turns away from somebody who stands right in front of him.");
            Assert.AreEqual(Room, m.Z(hunter).LastKnownPosition, "They come to the middle of the room and not to the wall with the box.");
            m.Seconds(5f);
            Assert.Less(HordeData.FlatDistance(Room, m.Z(hunter).Position), 5f);
        }

        /// <summary>The noise is an ordinary one: it goes further than the pull on those who are busy, and it moves only those who are not.</summary>
        [Test]
        public void ItsNoiseCallsThoseWhoHaveNobody()
        {
            MatchFixture m = Match(realHorde: true);
            for (int id = 1; id < 6; id++) m.Kill(id);
            Press(m);
            m.Place(0, Room + new Vector3(0f, 0f, -200f));
            int idle = m.Spawn(Room + new Vector3(0f, 0f, -40f), kind: SpawnKind.Initial), away = m.Spawn(Room + new Vector3(0f, 0f, -52f), kind: SpawnKind.Initial);
            m.Seconds(1f);
            Assert.AreEqual((ZombieMode.Investigate, Room), (m.Z(idle).Mode, m.Z(idle).LastKnownPosition));
            Assert.AreNotEqual(ZombieMode.Investigate, m.Z(away).Mode);
        }

        [Test]
        public void RainTakesFromItWhatItTakesFromEveryNoise()
        {
            MatchFixture m = Match();
            m.Sim.Context.Noise.RainScale = 0.5f;
            Press(m);
            NoiseEvent music = m.Horde.Heard.First(n => n.Position == Room);
            Assert.AreEqual((NoiseKind.Other, -1), (music.Kind, music.SourceSurvivorId));
            Assert.AreEqual(m.Config.Gear.karaokeNoiseRadius * 0.5f, music.Radius, 0.01f);
        }

        // Bots -----------------------------------------------------------------------------------------------------------

        /// <summary>The team around a place beside the first room, a player among them, and a crowd on its way to them.</summary>
        private static MatchFixture Pressed(Vector3 team, int zombies)
        {
            MatchFixture m = Match(realHorde: true);
            m.Seconds(0.1f);
            for (int id = 0; id < 6; id++) m.Place(id, team + SurvivorGeometry.Forward(60f * id, 0f) * (id == 0 ? 0f : 3f));
            for (int id = 1; id < 6; id++) m.Sim.SetBrain(id, null);
            for (int i = 0; i < zombies; i++) m.Spawn(team + SurvivorGeometry.Forward(180f + (i - zombies * 0.5f) * 4f, 0f) * (24f + i % 3 * 2f), kind: SpawnKind.Horde, clue: team);
            return m;
        }

        private static int StartedWithin(MatchFixture m, float seconds)
        {
            for (int i = 0; i < seconds * SimTime.TicksPerSecond; i++)
            {
                m.Ticks(1);
                for (int id = 0; id < 6; id++) m.Sim.Context.Survivors[id].Health = 100;
            }
            return m.Count(GameplayEventType.KaraokeStarted);
        }

        [Test]
        public void ABotSwitchesOneOnThatIsAwayFromTheTeam()
        {
            MatchFixture m = Pressed(Room + new Vector3(8.5f, 0f, 0f), 40);
            Assert.AreEqual(1, StartedWithin(m, 8f));
            Assert.Greater(m.Last(GameplayEventType.KaraokeStarted).ActorId, 0);
        }

        [Test]
        public void ButNotForAFewAndNotRightBesideTheTeam()
        {
            Assert.AreEqual(0, StartedWithin(Pressed(Room + new Vector3(8.5f, 0f, 0f), 6), 5f), "Six are no crowd.");
            Assert.AreEqual(0, StartedWithin(Pressed(Room + new Vector3(3f, 0f, 0f), 40), 5f), "It would call them to the team.");
        }

        // The line --------------------------------------------------------------------------------------------------------

        private static NetFixture Room6(ulong seed = 3)
        {
            LevelData level = NetFixture.CreateRogueStreet();
            level.Karaoke = TwoRooms;
            return new NetFixture(seed, crowd: false, level: level);
        }

        [Test]
        public void EveryMachineSeesAndHearsTheSameSong()
        {
            NetFixture match = Room6();
            TestClient early = match.Connect(1, loss: 0.1f, delay: 0.05f, jitter: 0.02f);
            match.Seconds(3f);
            Assert.AreEqual((2, KaraokeMode.Ready), (early.View.Karaoke.Count, early.View.Karaoke.Speaker(1).Mode));
            match.Sim.Context.Karaoke.Start(1, 2);
            match.Seconds(2f);
            TestClient late = match.Connect(2, delay: 0.03f);
            match.Seconds(3f);
            foreach (TestClient client in new[] { early, late })
            {
                Assert.AreEqual((KaraokeMode.Ready, KaraokeMode.Playing), (client.View.Karaoke.Speaker(0).Mode, client.View.Karaoke.Speaker(1).Mode));
                Assert.AreEqual(7f, client.View.Karaoke.Speaker(1).Left, 0.4f);
                Assert.AreEqual(KaraokeMode.Playing, ((RemoteMatchView)client.View).Shared.Karaoke.Speaker(1).Mode);
            }
            GameplayEvent told = early.Events.Single(e => e.Type == GameplayEventType.KaraokeStarted);
            Assert.AreEqual((2, 1, 12f), (told.ActorId, told.TargetId, told.Value));
            match.Seconds(8f);
            foreach (TestClient client in new[] { early, late }) Assert.AreEqual(KaraokeMode.Broken, client.View.Karaoke.Speaker(1).Mode);
        }

        [Test]
        public void WrongNumbersFromTheLineAreThrownAway()
        {
            NetFixture match = Room6();
            match.Ticks(2);
            WorldLayout layout = WorldLayout.Of(match.Level, 6, 150);
            var world = new int[layout.Length];
            WorldQuantizer.Fill(match.Sim, layout, world);
            Assert.IsTrue(KaraokeQuantizer.IsValid(world, layout));
            world[layout.KaraokeAt(1) + KaraokeField.Mode] = 3;
            Assert.IsFalse(KaraokeQuantizer.IsValid(world, layout));

            var data = new byte[256];
            bool Reads(int actor, int target, float seconds)
            {
                var writer = new BitWriter(data);
                EventCodec.Write(writer, new GameplayEvent { Type = GameplayEventType.KaraokeStarted, ActorId = actor, TargetId = target, Value = seconds }, 5);
                var reader = new BitReader(data, writer.Bytes);
                EventCodec.Read(ref reader, 5, layout);
                return !reader.Failed;
            }
            Assert.IsTrue(Reads(1, 1, 12f));
            Assert.IsFalse(Reads(-1, 1, 12f) || Reads(6, 1, 12f) || Reads(1, 2, 12f) || Reads(1, -1, 12f) || Reads(1, 1, 0f));
        }

        // Light and words -------------------------------------------------------------------------------------------------

        /// <summary>Fewer than three flashes in a second hurt nobody; whoever asked for none gets none.</summary>
        [Test]
        public void TheLightOfTheRoomFollowsTheBeatAndDiesWithTheBox()
        {
            foreach (bool calm in new[] { false, true })
            {
                int rises = 0;
                bool rising = false;
                for (float t = 1f; t < 10.5f; t += 0.01f)
                {
                    float now = KaraokeView.Strength(t, 12f, calm), change = now - KaraokeView.Strength(t - 0.01f, 12f, calm);
                    Assert.That(now, Is.InRange(0.3f, 1f));
                    if (change > 0.0001f && !rising) rises++;
                    rising = change > 0.0001f;
                    Color before = KaraokeView.Colour(t - 0.01f, 3, calm), after = KaraokeView.Colour(t, 3, calm);
                    if (calm) Assert.Less(Mathf.Abs(before.r - after.r) + Mathf.Abs(before.g - after.g) + Mathf.Abs(before.b - after.b), 0.06f);
                }
                Assert.AreEqual(calm ? 0 : 16, rises, 1);
                Assert.AreEqual(0f, KaraokeView.Strength(0f, 12f, calm));
                Assert.AreEqual(0f, KaraokeView.Strength(12f, 12f, calm));
                Assert.Greater(KaraokeView.Strength(11f, 12f, calm), KaraokeView.Strength(11.6f, 12f, calm));
            }
        }

        [Test]
        public void TheKeyAndTheNewsSayWhatItIs()
        {
            bool before = UiText.English;
            try
            {
                foreach (bool english in new[] { false, true })
                {
                    UiText.English = english;
                    StringAssert.Contains("karaoke", UiText.Prompt(InteractKind.StartKaraoke, 0, null));
                    StringAssert.Contains("karaoke", UiText.NoticeKaraoke(2, 0));
                    Assert.AreNotEqual(UiText.NoticeKaraoke(2, 0), UiText.NoticeKaraoke(0, 0));
                }
            }
            finally
            {
                UiText.English = before;
            }
        }

        [Test]
        public void ALevelHasEightOfThemAtMostInOrder()
        {
            List<string> Errors(params KaraokeDef[] sets)
            {
                LevelData level = MatchFixture.CreateLevel();
                level.Karaoke = sets;
                var errors = new List<string>();
                LevelValidator.Validate(level, errors);
                return errors;
            }
            Assert.IsEmpty(Errors(Enumerable.Range(0, 8).Select(i => Set(i, Room)).ToArray()));
            Assert.AreEqual(1, Errors(Enumerable.Range(0, 9).Select(i => Set(i, Room)).ToArray()).Count);
            Assert.AreEqual(1, Errors(Set(1, Room)).Count);
            Assert.AreEqual(1, Errors(Set(0, new Vector3(float.NaN, 0f, 0f))).Count);
        }
    }
}
