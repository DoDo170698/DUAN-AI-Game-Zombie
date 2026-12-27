using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using GameZombie.Net;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;

namespace GameZombie.Tests
{
    /// <summary>What a player on another machine feels: moving and shooting at once, and hitting what is on the screen.</summary>
    public class NetPlayTests
    {
        /// <summary>Walks, turns, sprints, jumps and crouches, always differently.</summary>
        private static SurvivorCommand Dance(float time) => new SurvivorCommand
        {
            Yaw = 120f * Mathf.Sin(time * 1.7f), Pitch = 15f * Mathf.Sin(time * 2.3f), Move = new Vector2(Mathf.Sin(time * 0.9f), Mathf.Cos(time * 0.7f)),
            Buttons = (time % 3f < 1.2f ? CommandButtons.Sprint : CommandButtons.None) | (time % 2.5f < 0.1f ? CommandButtons.Jump : CommandButtons.None) |
                      (time % 5f > 4f ? CommandButtons.Crouch : CommandButtons.None)
        };

        [TestCase(0.05f, 0f, 0f, false)]
        [TestCase(0.05f, 0f, 0f, true)]
        [TestCase(0.05f, 0.05f, 0.02f, true)]
        [TestCase(0.15f, 0.2f, 0.05f, true)]
        public void TheOwnBodyMovesAtOnceAndAgreesWithTheHost(float delay, float loss, float jitter, bool teammates)
        {
            var match = new NetFixture(crowd: false);
            // Only teammates who stand in the way are somewhere else on the host than on the screen.
            for (int other = 2; other < 6 && !teammates; other++) match.Sim.Context.Survivors[other].Life = LifeState.Dead;
            if (!teammates) match.Sim.Context.Survivors[0].Life = LifeState.Dead;
            TestClient client = match.Connect(1, loss, delay, jitter, predicts: true);
            match.Seconds(2f);
            Assert.IsTrue(client.Net.Prediction.Active);
            int id = client.Net.SurvivorId;
            var hostAt = new Dictionary<uint, Vector3>();
            var clientAt = new Dictionary<uint, Vector3>();
            float time = 0f, longestStep = 0f;
            Vector3 shown = client.View.Survivor(id).Position;
            match.Seconds(20f, () =>
            {
                hostAt[match.Host.BrainOf(1).LastUsed] = match.Sim.Survivor(id).Position;
                clientAt[client.Net.CommandNumber] = client.Net.Prediction.State.Position;
                Vector3 now = client.View.Survivor(id).Position;
                longestStep = Mathf.Max(longestStep, Vector3.Distance(now, shown));
                shown = now;
                client.Brain.Command = Dance(time += SimTime.TickSeconds);
            });
            float[] errors = hostAt.Where(p => clientAt.ContainsKey(p.Key)).Select(p => Vector3.Distance(p.Value, clientAt[p.Key])).ToArray();
            Console.WriteLine("delay " + delay + ", loss " + loss + ": mean " + errors.Average() * 100f + " cm, worst " + errors.Max() * 100f + " cm, corrections " +
                              client.Net.Prediction.Corrections + ", largest step on screen " + longestStep * 100f + " cm");
            Assert.Greater(errors.Length, 1000);
            Assert.Less(errors.Average(), loss > 0.1f ? 0.15f : loss > 0f || teammates ? 0.08f : 0.01f);
            Assert.Less(longestStep, loss > 0.1f ? 0.5f : 0.25f, "The view jumped.");
            if (!teammates) Assert.LessOrEqual(client.Net.Prediction.Corrections, 2);

            // From standing to moving on the client's screen within the next two steps, long before the host can know.
            client.Brain.Command = new SurvivorCommand();
            match.Seconds(1f);
            Vector3 still = client.View.Survivor(id).Position;
            client.Brain.Command = new SurvivorCommand { Move = new Vector2(0f, 1f) };
            match.Ticks(3);
            Assert.Greater(Vector3.Distance(still, client.View.Survivor(id).Position), 0.02f);
        }

        /// <summary>On his own screen a player is ahead of the match. What has to come out the same everywhere is read from the shared picture.</summary>
        [Test]
        public void InTheSharedPictureThePlayerIsWhereTheOthersSeeHim()
        {
            var match = new NetFixture(crowd: false);
            TestClient client = match.Connect(1, 0.05f, 0.06f, 0.02f, predicts: true);
            match.Seconds(3f);
            var picture = (RemoteMatchView)client.View;
            int id = client.Net.SurvivorId, known = picture.KnownCount, compared = 0;
            uint from = picture.Match.Tick;
            var told = new List<(GameplayEventType, uint)>();
            float time = 0f, lead = 0f;
            match.Seconds(20f, () =>
            {
                SurvivorCommand command = Dance(time += SimTime.TickSeconds);
                if (time % 2f < 1f) command.Buttons |= CommandButtons.Fire;
                if (time % 4f > 3.9f) command.Buttons |= CommandButtons.Reload;
                client.Brain.Command = command;
                for (; known < picture.KnownCount; known++)
                {
                    told.Add((picture.Known(known).Type, picture.Known(known).Tick));
                    Assert.LessOrEqual(picture.Known(known).Tick, picture.Match.Tick);
                }
                // Between two snapshots it is a guess.
                if (picture.SnapshotTick != picture.Match.Tick) return;
                SurvivorState truth = match.History[(int)picture.Match.Tick].Survivors[id], shared = picture.Shared.Survivor(id);
                Assert.Less(Vector3.Distance(truth.Position, shared.Position), 0.01f);
                Assert.AreEqual((truth.Life, truth.Health, truth.Primary.Magazine, truth.Primary.Reserve), (shared.Life, shared.Health, shared.Primary.Magazine, shared.Primary.Reserve));
                lead = Mathf.Max(lead, Vector3.Distance(truth.Position, picture.Survivor(id).Position));
                compared++;
            });
            Assert.Greater(compared, 300);
            Assert.Greater(lead, 0.3f, "What he sees himself.");
            // He has heard himself reload. The word of the host still comes, once and at its own step.
            uint until = picture.Match.Tick - 60;
            (GameplayEventType, uint)[] done = match.Events.Where(e => e.ActorId == id && SelfPrediction.Predicts(e.Type) && EventCodec.DeliveryOf(e.Type) == EventDelivery.Reliable &&
                                                                       e.Tick > from && e.Tick <= until).Select(e => (e.Type, e.Tick)).ToArray();
            Assert.Greater(done.Count(e => e.Item1 == GameplayEventType.ReloadStarted), 3);
            Assert.AreEqual(done, told.Where(e => e.Item2 <= until).ToArray());
        }

        [Test]
        public void TheOwnGunFiresAtOnceAndOnlyOnce()
        {
            var match = new NetFixture(crowd: false);
            TestClient client = match.Connect(1, 0.05f, 0.1f, 0.02f, predicts: true);
            match.Seconds(2f);
            int id = client.Net.SurvivorId;
            client.Events.Clear();
            match.Events.Clear();
            client.Brain.Command = new SurvivorCommand { Pitch = -40f, Buttons = CommandButtons.Fire };
            match.Ticks(3);
            Assert.IsTrue(client.Events.Any(e => e.Type == GameplayEventType.ShotFired && e.ActorId == id), "The shot waits for the host.");
            Assert.IsFalse(match.Events.Any(e => e.Type == GameplayEventType.ShotFired && e.ActorId == id));
            int magazine = client.View.Survivor(id).Primary.Magazine;
            Assert.Less(magazine, match.Sim.Survivor(id).Primary.Magazine);

            // Empties two magazines; every shot, reload and dry click sounds once on the client too.
            match.Seconds(8f);
            client.Brain.Command = new SurvivorCommand();
            match.Seconds(1f);
            foreach (GameplayEventType type in new[] { GameplayEventType.ShotFired, GameplayEventType.BulletImpact, GameplayEventType.ReloadStarted, GameplayEventType.ReloadFinished })
            {
                int host = match.Events.Count(e => e.Type == type && e.ActorId == id), own = client.Events.Count(e => e.Type == type && e.ActorId == id);
                Assert.Greater(host, 0, type.ToString());
                Assert.AreEqual(host, own, Mathf.Max(1, host / 20), type.ToString());
            }
            Assert.AreEqual(match.Sim.Survivor(id).Primary.Magazine, client.View.Survivor(id).Primary.Magazine);
        }

        [Test]
        public void ABotTakesTheBodyAndPredictionStopsUntilThePlayerIsBack()
        {
            var match = new NetFixture(crowd: false);
            TestClient client = match.Connect(1, 0f, 0.05f, predicts: true);
            match.Seconds(2f);
            client.Up.Cut = true;
            match.Seconds(4f);
            int id = client.Net.SurvivorId;
            Assert.IsFalse(client.Net.Prediction.Active);
            Assert.IsFalse(client.View.Survivor(id).IsHuman);
            Assert.Less(Vector3.Distance(match.Sim.Survivor(id).Position, client.View.Survivor(id).Position), 1.5f);
            client.Up.Cut = false;
            match.Seconds(1f);
            Assert.IsTrue(client.Net.Prediction.Active);
        }

        // Shots into the past ----------------------------------------------------------------------

        [TestCase(0, 0, true)]
        [TestCase(10, 0, false)]
        [TestCase(10, 10, true)]
        [TestCase(15, 15, true)]
        [TestCase(40, 40, false)]
        [TestCase(15, 100000, true)]
        [TestCase(0, -500, true)]
        [TestCase(10, -500, false)]
        public void AShotHitsWhatThePlayerSawUpToAQuarterSecondAgo(int aimedTicksBack, int claimedTicksBack, bool hits)
        {
            var match = new MatchFixture(realHorde: true);
            for (int id = 1; id < 6; id++) match.Place(id, new Vector3(200f, 0f, 5f * id));
            match.Place(0, new Vector3(-10f, 0f, -80f));
            // Runs across, too far away to notice the player.
            int slot = match.Spawn(new Vector3(-20f, 0f, -50f), 4.4f, clue: new Vector3(60f, 0f, -50f));
            var path = new List<Vector3>();
            for (int i = 0; i < 120; i++)
            {
                match.Ticks(1);
                path.Add(match.Z(slot).Position);
            }
            Assert.Greater(Vector3.Distance(path[path.Count - 1], path[path.Count - 11]), 0.7f, "The zombie has to run.");
            Vector3 aim = path[path.Count - 1 - aimedTicksBack] + Vector3.up * 1f - SurvivorGeometry.EyePosition(match.S(0), match.Config.Survivor);
            uint now = match.Sim.Match.Tick;
            // Claiming the future or the time before the match must not help either.
            uint claimed = claimedTicksBack == 0 ? 0u : claimedTicksBack > now ? 1u : (uint)(now - claimedTicksBack);
            match.Sim.Context.Survivors[0].AdsProgress = 1f;
            match.Brains[0].Command = new SurvivorCommand
            {
                Tick = claimed, Yaw = Mathf.Atan2(aim.x, aim.z) * Mathf.Rad2Deg, Pitch = -Mathf.Atan2(aim.y, new Vector2(aim.x, aim.z).magnitude) * Mathf.Rad2Deg,
                Buttons = CommandButtons.Fire | CommandButtons.Aim
            };
            match.Log.Clear();
            match.Ticks(1);
            Assert.AreEqual(1, match.Count(GameplayEventType.ShotFired));
            Assert.AreEqual(hits, match.Count(GameplayEventType.ZombieHit) > 0);
        }

        /// <summary>Aims at the zombie that runs most across the view, where a late picture matters most.</summary>
        private sealed class CrossingShooter : ISurvivorBrain
        {
            private int _tick;
            public bool IsHuman => true;
            public void OnAttached(int survivorId) { }
            public void OnDetached() { }

            public SurvivorCommand Think(in BrainContext ctx)
            {
                SurvivorState self = ctx.View.Survivor(ctx.SelfId);
                Vector3 eye = SurvivorGeometry.EyePosition(self, ctx.View.Config.Survivor), aim = Vector3.forward;
                float best = 0.03f;
                for (int slot = 0; slot < ctx.View.Zombies.Capacity; slot++)
                {
                    ZombieState z = ctx.View.Zombies.Get(slot);
                    Vector3 to = Vector3.Lerp(z.PrevPosition, z.Position, 0.5f) + Vector3.up - eye;
                    float across = Vector3.Cross(z.Position - z.PrevPosition, to.normalized).magnitude;
                    if (z.Mode == ZombieMode.Inactive || to.magnitude < 8f || to.magnitude > 30f || across <= best) continue;
                    best = across;
                    aim = to;
                }
                return new SurvivorCommand
                {
                    Yaw = Mathf.Atan2(aim.x, aim.z) * Mathf.Rad2Deg - self.RecoilYaw,
                    Pitch = -Mathf.Atan2(aim.y, new Vector2(aim.x, aim.z).magnitude) * Mathf.Rad2Deg - self.RecoilPitch,
                    Buttons = CommandButtons.Aim | (best > 0.03f && self.AdsProgress >= 1f && ++_tick % 20 == 0 ? CommandButtons.Fire : CommandButtons.None)
                };
            }
        }

        /// <summary>The whole way: a client shoots at its own late picture of a running crowd.</summary>
        [Test]
        public void ALatePictureHardlyCostsHits()
        {
            float Share(float delay, bool compensates)
            {
                int fired = 0, hit = 0;
                for (ulong seed = 1; seed <= 4; seed++)
                {
                    var match = new NetFixture(seed) { KeepHistory = false };
                    TestClient client = match.Connect(1, 0f, delay, 0.005f, predicts: true, brain: new CrossingShooter());
                    client.Up.ForgetsTime = !compensates;
                    match.Seconds(60f);
                    SurvivorStats stats = match.Sim.Survivor(client.Net.SurvivorId).Stats;
                    fired += stats.ShotsFired;
                    hit += stats.ShotsHit;
                }
                Assert.Greater(fired, 200);
                return hit / (float)fired;
            }
            float near = Share(0f, true), far = Share(0.05f, true), without = Share(0.05f, false);
            Console.WriteLine("hits: same machine " + near.ToString("0.000") + ", 100 ms round trip " + far.ToString("0.000") + ", the same without compensation " + without.ToString("0.000"));
            Assert.Greater(far, near - 0.03f);
            // In a crowd many shots that miss their target hit the next one, so the misses tell more than the hits.
            Assert.Greater(1f - without, 3f * (1f - far));
        }

        // Unfriendly clients -----------------------------------------------------------------------

        [Test]
        public void AFloodIsDroppedAndTheOthersPlayOn()
        {
            var match = new NetFixture(crowd: false);
            TestClient honest = match.Connect(1), loud = match.Connect(2);
            match.Seconds(1f);
            var data = new byte[4096];
            var packet = new InputPacket { NewestSnapshot = uint.MaxValue, EarlierSnapshots = uint.MaxValue, Count = 15 };
            uint number = 1000000;
            int before = match.Host.DroppedPackets;
            match.Seconds(2f, () =>
            {
                for (int i = 0; i < 50; i++)
                {
                    packet.NewestCommand = number += 7;
                    match.Host.Receive(2, data, NetProtocol.Seal(data, packet.Write(data)));
                    // Kinds only the host may send, and one that is far too long.
                    data[0] = (byte)PacketKind.Snapshot;
                    match.Host.Receive(2, data, NetProtocol.Seal(data, 100));
                    match.Host.Receive(2, data, 4000);
                    match.Host.Receive(100 + i, data, 100);
                }
            });
            Assert.Greater(match.Host.DroppedPackets - before, 11000);
            Assert.AreEqual(2, match.Host.PeerCount);
            Assert.AreEqual(ClientState.Playing, honest.Net.State);
            Assert.IsTrue(match.Sim.Survivor(honest.Net.SurvivorId).IsHuman);
            Assert.AreEqual(0, match.Host.BrainOf(1).SilentTicks);
        }

        // Real sockets -----------------------------------------------------------------------------

        [Test]
        public void TwoClientsPlayOverUdpWithABadLine()
        {
            var match = new NetFixture(crowd: true);
            using var hostLine = new PoorLine(UdpTransport.Host(0, out int port), 0.03f, 0.05f, 0.01f);
            var host = new NetHost(match.Sim, match.Sim.SetBrain, hostLine.Send, 0, match.Settings);
            hostLine.Received += host.Receive;
            hostLine.Disconnected += host.Disconnect;
            var clients = new List<NetClient>();
            var lines = new List<ITransport>();
            for (int i = 0; i < 2; i++)
            {
                var line = new PoorLine(UdpTransport.Join("127.0.0.1:" + port), 0.03f, 0.05f, 0.01f, i + 2);
                var client = new NetClient(match.Config, match.Level, (data, length) => line.Send(0, data, length), settings: match.Settings);
                client.SetLocalBrain(new WanderingShooter());
                line.Received += (peer, data, length) => client.Receive(data, length);
                clients.Add(client);
                lines.Add(line);
            }
            var watch = Stopwatch.StartNew();
            for (int tick = 0; tick < 180; tick++)
            {
                hostLine.Poll(SimTime.TickSeconds);
                match.Sim.Tick();
                foreach (GameplayEvent e in match.Sim.Events) host.OnGameplayEvent(e);
                host.AfterTick();
                for (int i = 0; i < 2; i++)
                {
                    lines[i].Poll(SimTime.TickSeconds);
                    clients[i].Update(SimTime.TickSeconds);
                }
                while (watch.Elapsed.TotalSeconds < tick * SimTime.TickSeconds) Thread.Sleep(1);
            }
            foreach (NetClient client in clients)
            {
                Assert.AreEqual(ClientState.Playing, client.State);
                Assert.IsTrue(match.Sim.Survivor(client.SurvivorId).IsHuman);
                Assert.AreEqual(150, client.View.Zombies.AliveCount, 5);
                Assert.Greater(match.Sim.Survivor(client.SurvivorId).Stats.ShotsFired, 0);
            }
            foreach (ITransport line in lines) line.Dispose();
            Assert.Throws<ArgumentException>(() => UdpTransport.Join("somewhere"));
            Assert.Throws<ArgumentException>(() => UdpTransport.Join("127.0.0.1:99999"));
        }
    }
}
