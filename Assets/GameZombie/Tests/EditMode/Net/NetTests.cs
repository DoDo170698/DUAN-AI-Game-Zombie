using System;
using System.Collections.Generic;
using System.Linq;
using GameZombie.Net;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;

namespace GameZombie.Tests
{
    /// <summary>The network layer without a network: packets, a bad line, and players who come and go.</summary>
    public class NetTests
    {
        [Test]
        public void BitsAndDifferencesComeBackUnchanged()
        {
            var random = new SimRandom(3, RandomStream.Bot);
            var data = new byte[4096];
            var writer = new BitWriter(data);
            var written = new List<(uint Value, int Bits)>();
            for (int i = 0; i < 1500; i++)
            {
                int bits = random.Range(1, 33);
                uint value = bits == 32 ? random.NextUInt() : random.NextUInt() & ((1u << bits) - 1u);
                written.Add((value, bits));
                if (i % 2 == 0) writer.Write(value, bits);
                else writer.WriteVar(value);
            }
            Assert.IsFalse(writer.Overflow);
            var reader = new BitReader(data, writer.Bytes);
            for (int i = 0; i < written.Count; i++) Assert.AreEqual(written[i].Value, i % 2 == 0 ? reader.Read(written[i].Bits) : reader.ReadVar());
            Assert.IsFalse(reader.Failed);

            foreach (Schema schema in new[]
                     {
                         WorldLayout.Match, WorldLayout.Survivor, WorldLayout.Zombie, WorldLayout.Gate, WorldLayout.Hand, WorldLayout.Team, WorldLayout.Special, WorldLayout.Drop,
                         WorldLayout.Boss, WorldLayout.Circle, WorldLayout.Mark
                     })
            foreach (Field field in schema.Fields)
                for (int i = 0; i < 400; i++)
                {
                    int known = (int)random.NextUInt() & field.Mask;
                    int now = (i % 2 == 0 ? known + random.Range(-300, 300) : (int)random.NextUInt()) & field.Mask;
                    if (known == now) continue;
                    writer.Reset();
                    DeltaCodec.WriteValue(writer, field, known, now);
                    reader = new BitReader(data, writer.Bytes);
                    Assert.AreEqual(now, DeltaCodec.ReadValue(ref reader, field, known));
                }
        }

        /// <summary>A calm line: at every snapshot step the client shows what the host had, up to rounding.</summary>
        [Test]
        public void AClientSeesTheHostsMatchWithinRounding()
        {
            // Room for everything, so that no zombie waits for the next packet.
            var match = new NetFixture(settings: new NetSettings { MaxPacketBytes = 4000 }, level: NetFixture.CreateRogueStreet());
            TestClient client = match.Connect(1, plays: false);
            int compared = 0;
            match.Seconds(20f, () =>
            {
                if (client.View == null || client.View.Match.Tick % 3 != 0 || client.View.Match.Tick < 30) return;
                IMatchView view = client.View;
                NetFixture.Truth truth = match.History[(int)view.Match.Tick];
                Assert.AreEqual(truth.Match.Phase, view.Match.Phase);
                Assert.AreEqual(truth.Match.ZombiesKilled, view.Match.ZombiesKilled);
                Assert.AreEqual(truth.Match.PhaseTimeLeft, view.Match.PhaseTimeLeft, 0.017f);
                Assert.AreEqual(truth.Match.Elapsed, view.Match.Elapsed, 1e-3f);
                for (int id = 0; id < 6; id++) AssertSame(truth.Survivors[id], view.Survivor(id));
                RogueNetTests.AssertSame(truth, view);
                int alive = 0;
                for (int slot = 0; slot < view.Zombies.Capacity; slot++)
                {
                    ZombieState expected = truth.Zombies[slot], shown = view.Zombies.Get(slot);
                    Assert.AreEqual(expected.Mode, shown.Mode);
                    if (expected.Mode == ZombieMode.Inactive) continue;
                    alive++;
                    Assert.AreEqual(expected.Generation, shown.Generation);
                    Assert.AreEqual(expected.Variant, shown.Variant);
                    Assert.AreEqual(expected.TargetSurvivorId, shown.TargetSurvivorId);
                    Assert.Less(Vector3.Distance(expected.Position, shown.Position), 0.01f);
                    Assert.LessOrEqual(Mathf.Abs(Mathf.DeltaAngle(expected.Yaw, shown.Yaw)), 0.72f);
                    Assert.AreEqual(expected.ModeTime, shown.ModeTime, 0.02f);
                    Assert.AreEqual(expected.Speed, shown.Speed, 0.051f);
                }
                Assert.AreEqual(alive, view.Zombies.AliveCount);
                compared++;
            });
            Assert.Greater(compared, 300);
            Assert.Greater(match.Sim.Match.ZombiesKilled, 20);
        }

        internal static void AssertSame(in SurvivorState expected, in SurvivorState shown)
        {
            Assert.Less(Vector3.Distance(expected.Position, shown.Position), 0.01f);
            Assert.Less(Vector3.Distance(expected.Velocity, shown.Velocity), 0.01f);
            Assert.Less(Mathf.Abs(Mathf.DeltaAngle(expected.Yaw, shown.Yaw)), 0.01f);
            Assert.AreEqual(expected.Pitch, shown.Pitch, 0.01f);
            Assert.AreEqual((expected.IsHuman, expected.Life, expected.Grounded, expected.Crouching, expected.Aiming, expected.Health, expected.Medkits),
                (shown.IsHuman, shown.Life, shown.Grounded, shown.Crouching, shown.Aiming, shown.Health, shown.Medkits));
            Assert.AreEqual((expected.Active, expected.Primary.Id, expected.Primary.Magazine, expected.Primary.Reserve, expected.Pistol.Id, expected.Pistol.Magazine, expected.Pistol.Reserve),
                (shown.Active, shown.Primary.Id, shown.Primary.Magazine, shown.Primary.Reserve, shown.Pistol.Id, shown.Pistol.Magazine, shown.Pistol.Reserve));
            Assert.AreEqual((expected.Primary.Rounds, expected.Primary.RoundsLeft, expected.Primary.Silenced, expected.Pistol.Rounds, expected.Pistol.RoundsLeft, expected.Pistol.Silenced),
                (shown.Primary.Rounds, shown.Primary.RoundsLeft, shown.Primary.Silenced, shown.Pistol.Rounds, shown.Pistol.RoundsLeft, shown.Pistol.Silenced));
            Assert.AreEqual((expected.Armor, expected.Throwable, expected.Throwables), (shown.Armor, shown.Throwable, shown.Throwables));
            Assert.AreEqual(expected.BoostLeft, shown.BoostLeft, 0.018f);
            Assert.AreEqual((expected.Reloading, expected.Action, expected.ActionTargetId, expected.ReviverId),
                (shown.Reloading, shown.Action, shown.ActionTargetId, shown.ReviverId));
            Assert.AreEqual(expected.Primary.Cooldown, shown.Primary.Cooldown, 0.018f);
            Assert.AreEqual(expected.ReloadLeft, shown.ReloadLeft, 0.018f);
            Assert.AreEqual(expected.EquipLeft, shown.EquipLeft, 0.018f);
            Assert.AreEqual(expected.ShoveCooldown, shown.ShoveCooldown, 0.018f);
            Assert.AreEqual(expected.BleedoutLeft, shown.BleedoutLeft, 0.018f);
            Assert.AreEqual(expected.AdsProgress, shown.AdsProgress, 0.01f);
            Assert.AreEqual(expected.SpreadDeg, shown.SpreadDeg, 0.03f);
            Assert.AreEqual(expected.RecoilPitch, shown.RecoilPitch, 0.03f);
            Assert.AreEqual(expected.RecoilYaw, shown.RecoilYaw, 0.03f);
            Assert.AreEqual(expected.ActionProgress, shown.ActionProgress, 0.01f);
            SurvivorStats stats = expected.Stats;
            // The time spent watching is only shown in whole seconds.
            stats.WatchTicks -= stats.WatchTicks % SimTime.TicksPerSecond;
            Assert.AreEqual(stats, shown.Stats);
        }

        [TestCase(0f, 0.15f, 0.03f, 0f)]
        [TestCase(0.05f, 0.15f, 0.05f, 0f)]
        [TestCase(0.2f, 0.15f, 0.05f, 0f)]
        [TestCase(0.05f, 0.02f, 0.2f, 0.1f)]
        public void ABadLineKeepsThePictureAndTheOrderOfEvents(float loss, float delay, float jitter, float repeat)
        {
            var match = new NetFixture();
            TestClient client = match.Connect(1, loss, delay, jitter, repeat);
            match.Seconds(3f);
            Assert.AreEqual(ClientState.Playing, client.Net.State);
            uint joined = client.View.Match.Tick;
            var error = new PictureError();
            uint lastTick = 0;
            match.Seconds(30f, () =>
            {
                Assert.GreaterOrEqual(client.View.Match.Tick, lastTick, "The picture went back in time.");
                lastTick = client.View.Match.Tick;
                error.Compare(match, client);
            });
            Console.WriteLine("loss " + loss + ", delay " + delay + ", jitter " + jitter + ": " + error + ", view delay " + client.Net.ViewDelay + " s");
            Assert.Less(error.Mean, 0.05);
            Assert.Less(error.Worst, 1.5f);
            Assert.Less(error.PutBack, 30, "A few moments in half a minute.");
            Assert.Less(error.WorstSurvivor, 1f);
            Assert.Less(error.Missing, error.Seen * 0.02);
            AssertReliableEvents(match, client, joined, lastTick - 90);
        }

        /// <summary>Everything the player must hear about arrives once and in the host's order.</summary>
        private static void AssertReliableEvents(NetFixture match, TestClient client, uint from, uint to)
        {
            List<string> Important(IEnumerable<GameplayEvent> events, bool urgent) => events
                .Where(e => EventCodec.DeliveryOf(e.Type) == EventDelivery.Reliable && e.Tick > from && e.Tick <= to && EventReceiver.IsUrgent(e) == urgent)
                .Select(e => e.Tick + " " + e.Type + " " + e.ActorId + " " + e.TargetId + " " + e.Amount + " " + e.Param + " " + e.Param2).ToList();
            List<string> expected = Important(match.Events, false);
            Assert.Greater(expected.Count, 50);
            CollectionAssert.AreEqual(expected, Important(client.Events, false));
            // A charge is told before it is shown, so it overtakes the others. Among themselves they keep their order too.
            CollectionAssert.AreEqual(Important(match.Events, true), Important(client.Events, true));
        }

        [Test]
        public void APlayerTakesOverABotMidMatchAndGivesItBack()
        {
            var match = new NetFixture();
            match.Seconds(10f);
            Assert.IsFalse(match.Sim.Survivor(1).IsHuman);

            TestClient client = match.Connect(1, 0.05f, 0.05f, 0.02f);
            match.Seconds(2f);
            int id = client.Net.SurvivorId;
            Assert.AreEqual(match.Host.SurvivorOf(1), id);
            Assert.AreNotEqual(0, id, "The host's own survivor was given away.");
            Assert.IsTrue(match.Sim.Survivor(id).IsHuman);
            Assert.IsTrue(client.View.Survivor(id).IsHuman);
            Assert.AreEqual(match.Sim.Match.Seed, client.View.Match.Seed);
            Assert.Greater(client.View.Match.Tick, 600u);
            Assert.AreEqual(150, client.View.Zombies.AliveCount, 5);

            // The body does what the far player's brain says.
            client.Brain.Command = new SurvivorCommand { Yaw = 90f, Pitch = 10f, Move = new Vector2(0f, 1f), Buttons = CommandButtons.Sprint };
            match.Seconds(1f);
            Vector3 before = match.Sim.Survivor(id).Position;
            match.Seconds(1f);
            Assert.AreEqual(90f, match.Sim.Survivor(id).Yaw, 0.01f);
            Assert.Greater(match.Sim.Survivor(id).Position.x - before.x, 2f);

            client.Net.Leave();
            match.Seconds(0.5f);
            Assert.AreEqual(0, match.Host.PeerCount);
            Assert.IsFalse(match.Sim.Survivor(id).IsHuman);

            // Someone else, then the first player again: the ticket leads back to the same survivor.
            ulong ticket = client.Net.Ticket;
            TestClient back = match.Connect(2, ticket: ticket);
            match.Seconds(1f);
            Assert.AreEqual(id, back.Net.SurvivorId);
            Assert.IsTrue(match.Sim.Survivor(id).IsHuman);
        }

        [Test]
        public void ASilentPlayerIsHeldThenStandsThenBecomesABotAndMayReturn()
        {
            var match = new NetFixture(crowd: false);
            TestClient client = match.Connect(1);
            client.Brain.Command = new SurvivorCommand { Move = new Vector2(0f, 1f), Buttons = CommandButtons.Fire };
            match.Seconds(2f);
            int id = client.Net.SurvivorId;
            RemoteBrain brain = match.Host.BrainOf(1);
            client.Up.Cut = true;
            match.Ticks(10);
            Assert.AreEqual(CommandButtons.Fire, match.Sim.Context.Runtime[id].Command.Buttons);
            match.Ticks(20);
            Assert.AreEqual(CommandButtons.None, match.Sim.Context.Runtime[id].Command.Buttons);
            Assert.AreEqual(0f, match.Sim.Context.Runtime[id].Command.Move.y);
            Assert.IsTrue(match.Sim.Survivor(id).IsHuman);
            match.Ticks(170);
            Assert.GreaterOrEqual(brain.SilentTicks, 180);
            Assert.IsFalse(match.Sim.Survivor(id).IsHuman);
            Assert.AreEqual(1, match.Host.PeerCount, "The seat stays reserved.");
            client.Up.Cut = false;
            match.Seconds(1f);
            Assert.IsTrue(match.Sim.Survivor(id).IsHuman);
            client.Up.Cut = client.Down.Cut = true;
            match.Seconds(11f);
            Assert.AreEqual(0, match.Host.PeerCount);
            Assert.AreEqual(ClientState.Lost, client.Net.State);
            Assert.IsFalse(match.Sim.Survivor(id).IsHuman);
        }

        /// <summary>Three of four packets lost in the worst places still bring every command, once and in order.</summary>
        [Test]
        public void CommandsSurviveLostPackets()
        {
            var settings = new NetSettings();
            var brain = new RemoteBrain(settings);
            var view = new NetFixture(crowd: false).Sim;
            var data = new byte[1024];
            var used = new List<float>();
            var packet = new InputPacket();
            var context = new BrainContext(view, 1, SimTime.TickSeconds);
            int largest = 0;
            for (uint number = 2; number <= 1200; number += 2)
            {
                if (number / 2 % 4 == 0)
                {
                    packet.NewestCommand = number;
                    packet.Count = settings.CommandsPerPacket;
                    for (int i = 0; i < packet.Count; i++)
                        packet.Commands[i] = new SurvivorCommand { Yaw = (number - (uint)(packet.Count - 1 - i)) * 0.25f, Move = new Vector2(0f, 1f), Buttons = CommandButtons.Sprint };
                    int length = NetProtocol.Seal(data, packet.Write(data));
                    largest = Math.Max(largest, length);
                    Assert.IsTrue(NetProtocol.TryOpen(data, length, out PacketKind kind, out BitReader reader));
                    Assert.AreEqual(PacketKind.Input, kind);
                    var received = new InputPacket();
                    Assert.IsTrue(received.Read(ref reader));
                    Assert.IsTrue(brain.Receive(received));
                }
                for (int i = 0; i < 2; i++)
                {
                    int silent = brain.SilentTicks;
                    SurvivorCommand command = brain.Think(context);
                    if (brain.SilentTicks == 0) used.Add(command.Yaw / 0.25f);
                    else Assert.AreEqual(silent + 1, brain.SilentTicks);
                }
            }
            for (int i = 1; i < used.Count; i++) Assert.AreEqual(used[i - 1] + 1f, used[i], 0.05f);
            Assert.Greater(used.Count, 1150);
            Assert.Less(largest, 64);
        }

        [Test]
        public void ATapIsNotLostWhenTheQueueShrinks()
        {
            var brain = new RemoteBrain(new NetSettings());
            var view = new NetFixture(crowd: false).Sim;
            var context = new BrainContext(view, 1, SimTime.TickSeconds);
            var packet = new InputPacket { Count = 1 };
            int taps = 0;
            // A pile of commands arrives at once; every tenth holds a tap of one step.
            for (uint number = 1; number <= 40; number++)
            {
                packet.NewestCommand = number;
                packet.Commands[0] = new SurvivorCommand { Buttons = number % 10 == 0 ? CommandButtons.Shove : CommandButtons.None };
                brain.Receive(packet);
            }
            for (uint number = 41; number <= 2400; number++)
            {
                if ((brain.Think(context).Buttons & CommandButtons.Shove) != 0) taps++;
                packet.NewestCommand = number;
                packet.Commands[0] = new SurvivorCommand { Buttons = number % 10 == 0 ? CommandButtons.Shove : CommandButtons.None };
                brain.Receive(packet);
            }
            Assert.LessOrEqual(brain.Depth, 4);
            Assert.AreEqual(2400 / 10, taps, 1);
        }

        [Test]
        public void TheHostRefusesOtherVersionsOtherRulesAndASeventhPlayer()
        {
            var match = new NetFixture(crowd: false);
            for (int peer = 1; peer <= 6; peer++) match.Connect(peer);
            match.Seconds(1f);
            CollectionAssert.AreEquivalent(new[] { 1, 2, 3, 4, 5 }, match.Clients.Values.Where(c => c.Net.State == ClientState.Playing).Select(c => c.Net.SurvivorId));
            Assert.AreEqual(ClientState.Rejected, match.Clients.Values.Single(c => c.Net.State != ClientState.Playing).Net.State);

            match = new NetFixture(crowd: false);
            var other = new MatchConfig();
            other.Weapons[1].damage++;
            TestClient cheater = match.Connect(1, config: other);
            match.Seconds(1f);
            Assert.AreEqual((ClientState.Rejected, RejectCode.Config), (cheater.Net.State, cheater.Net.RejectCode));

            byte[] answer = null;
            var host = new NetHost(match.Sim, match.Sim.SetBrain, (peer, data, count) => answer = data.Take(count).ToArray(), 0);
            var packet = new byte[256];
            int length = new Hello { Version = NetProtocol.Version + 1, ConfigHash = ConfigHash.Of(match.Config, match.Level) }.Write(packet);
            host.Receive(9, packet, NetProtocol.Seal(packet, length));
            Assert.AreEqual(((byte)PacketKind.Reject, (byte)RejectCode.Version), (answer[0], answer[1]));
            Assert.AreEqual(0, host.PeerCount);
        }

        /// <summary>Small packets: nothing grows past the limit, and far zombies wait but not for long.</summary>
        [Test]
        public void ASmallBudgetIsKeptAndNoZombieIsForgotten()
        {
            var match = new NetFixture(settings: new NetSettings { MaxPacketBytes = 700, EventBytesPerPacket = 200 });
            TestClient client = match.Connect(1, 0.05f, 0.05f, 0.02f);
            match.Seconds(3f);
            var stale = new int[150];
            int worst = 0, deferred = 0;
            uint last = 0;
            match.Seconds(20f, () =>
            {
                deferred += match.Host.SenderOf(1).LastDeferred;
                Snapshot newest = client.Net.Receiver.Get(client.Net.Receiver.Newest);
                if (newest.Sequence == last) return;
                last = newest.Sequence;
                for (int slot = 0; slot < 150; slot++) worst = Math.Max(worst, stale[slot] = newest.Fresh[slot] ? 0 : stale[slot] + 1);
            });
            Assert.LessOrEqual(client.Down.Largest, 700);
            Assert.Greater(deferred, 0, "The budget was never short, so this test shows nothing.");
            Assert.Less(worst, 20);
        }

        [Test]
        public void DamagedPacketsAreDroppedAndNothingBreaks()
        {
            var match = new NetFixture(level: NetFixture.CreateBossStreet());
            new BossPlay(match);
            TestClient client = match.Connect(1);
            match.Sim.Context.Cards.OpenCabinet(0, 0);
            match.Seconds(2f);
            var random = new SimRandom(5, RandomStream.Bot);
            byte[] snapshot = null, input = null;
            var data = new byte[4096];
            // Real packets for both directions; then bits flip, ends go missing, and noise comes in between.
            WorldLayout layout = WorldLayout.Of(match.Level, 6, 150);
            var world = new int[layout.Length];
            for (int round = 0; round < 4000; round++)
            {
                if (round % 200 == 0)
                {
                    match.Ticks(3);
                    WorldQuantizer.Fill(match.View, layout, world);
                    var sender = new SnapshotSender(layout, new NetSettings());
                    foreach (GameplayEvent e in match.Events.Skip(match.Events.Count - 20)) sender.Events.Add(e);
                    snapshot = data.Take(sender.Write(data, match.Sim.Match.Tick, world, 1)).ToArray();
                    var commands = new InputPacket { NewestSnapshot = 5, NewestCommand = 90, Count = 8 };
                    commands.Commands[4] = new SurvivorCommand { Card = CardAction.Take1, CardOffer = 1 };
                    input = data.Take(commands.Write(data)).ToArray();
                }
                byte[] source = round % 2 == 0 ? snapshot : input;
                Array.Copy(source, data, source.Length);
                int length = source.Length;
                for (int flips = random.Range(1, 6); flips > 0; flips--) data[random.Range(1, length)] ^= (byte)(1 << random.Range(0, 8));
                if (round % 5 == 0) length = random.Range(1, length);
                if (round % 7 == 0) for (int i = 1; i < length; i++) data[i] = (byte)random.NextUInt();
                // Half of them carry a correct checksum, so the readers themselves are tested as well.
                if (random.Value01() < 0.5f) length = NetProtocol.Seal(data, length);
                match.Host.Receive(round % 3, data, length);
                client.Net.Receive(data, length);
                client.Net.Update(0f);
                if (round % 20 == 0) match.Host.AfterTick();
            }
            client.Net.Receive(null, 0);
            client.Net.Receive(new byte[3], 3);
            client.Net.Receive(new byte[4], 5000);

            // A line that damages every tenth packet only loses them.
            match = new NetFixture();
            client = match.Connect(1, 0f, 0.05f, 0.02f);
            client.Up.Damage = client.Down.Damage = 0.1f;
            var error = new PictureError();
            match.Seconds(10f, () => error.Compare(match, client));
            Assert.Less(error.Mean, 0.05);
        }
    }
}
