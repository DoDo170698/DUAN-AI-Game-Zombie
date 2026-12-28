using System;
using System.Collections.Generic;
using System.Linq;
using GameZombie.Net;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;

namespace GameZombie.Tests
{
    /// <summary>
    /// A boss fight as far as the packets are concerned: every act, circles, marks and people who are thrown about, by the
    /// clock and without the rules of the boss.
    /// </summary>
    internal sealed class BossPlay
    {
        private readonly NetFixture _match;
        private BossState _boss = new BossState { Act = BossAct.Arriving, Stage = 1, ActLeft = 2f, ChorusLeft = 10f, SpeakerHealth = 1500, LouderId = -1, HintCircle = -1 };
        private SimRandom _random = new SimRandom(11, RandomStream.Bot);
        private int _tick;
        /// <summary>Of the match, when the last warning was given.</summary>
        public uint WarnedAt;
        public int Waves, Thrown;
        /// <summary>-1 throws anybody.</summary>
        public int Victim = -1;

        public BossPlay(NetFixture match)
        {
            _match = match;
            match.BeforeTick = Tick;
            match.View.Stage = _boss;
        }

        private void Tick()
        {
            const float dt = SimTime.TickSeconds;
            SimContext ctx = _match.Sim.Context;
            _tick++;
            _boss.Slot = (ushort)Alive(0);
            _boss.ActLeft = Mathf.Max(0f, _boss.ActLeft - dt);
            _boss.ChorusLeft = Mathf.Max(0f, _boss.ChorusLeft - dt);
            for (int i = 0; i < _match.View.MarkStates.Length; i++)
            {
                ref MarkState mark = ref _match.View.MarkStates[i];
                mark.Left = Mathf.Max(0f, mark.Left - dt);
                bool gone = mark.Kind == MarkKind.Zombie && (ctx.Horde.Get(mark.Slot).Mode == ZombieMode.Inactive || ctx.Horde.Get(mark.Slot).Generation != mark.Generation);
                if (mark.Left <= 0f || gone) mark = default;
            }
            for (int i = 0; i < _match.View.Circles.Length; i++)
            {
                ref CircleState circle = ref _match.View.Circles[i];
                if ((circle.Left = Mathf.Max(0f, circle.Left - dt)) > 0f || circle.Mode == CircleMode.Ready || circle.Mode == CircleMode.Burnt) continue;
                circle = circle.Mode == CircleMode.Powered ? new CircleState { Mode = CircleMode.Cooling, Left = 5f } : default;
            }

            if (_boss.Act != BossAct.Shorted && _tick % 360 == 200)
            {
                WarnedAt = _match.Sim.Match.Tick + 1;
                float angle = _random.Range(0f, 6f);
                (_boss.Act, _boss.ActLeft, _boss.WaveDirection) = (BossAct.WaveWindup, 0.7f, new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)));
                Emit(GameplayEventType.BossWaveWindup, value: 0.7f, direction: _boss.WaveDirection);
            }
            else if (_boss.Act == BossAct.WaveWindup && _boss.ActLeft <= 0f)
            {
                Waves++;
                for (int id = Victim < 0 ? _tick % 2 : Victim; id < 6; id += Victim < 0 ? 2 : 6)
                {
                    Thrown++;
                    ctx.Survivors[id].Push = _boss.WaveDirection * 10f;
                    ctx.Survivors[id].PushLeft = 0.4f;
                }
                Emit(GameplayEventType.BossWave, amount: 3, direction: _boss.WaveDirection);
                Roam();
            }
            if (_tick % 1200 == 600)
            {
                int circle = _tick / 1200 % 3;
                _match.View.Circles[circle] = new CircleState { Mode = CircleMode.Powered, Left = 10f };
                (_boss.Act, _boss.ActLeft, _boss.HintCircle) = (BossAct.Shorted, 4f, -1);
                Emit(GameplayEventType.SwitchThrown, circle, value: 10f);
                Emit(GameplayEventType.BossShorted, value: 4f);
            }
            if (_boss.Act == BossAct.Shorted)
            {
                if (_tick % 6 == 0) _boss.SpeakerHealth = Mathf.Max(0, _boss.SpeakerHealth - 31);
                if (_boss.ActLeft <= 0f) Roam();
                if (_boss.ActLeft <= 0f && _boss.Stage < 3) (_boss.Stage, _boss.SpeakerHealth) = ((byte)(_boss.Stage + 1), 1500);
            }
            else if (_boss.Act == BossAct.Arriving && _boss.ActLeft <= 0f) Roam();
            if (_boss.ChorusLeft <= 0f)
            {
                _boss.ChorusLeft = 30f;
                Emit(GameplayEventType.BossChorus, amount: 24, value: 30f);
            }
            if (_tick % 40 == 0)
            {
                _boss.LouderId = _random.Range(-1, 6);
                int owner = _random.Range(0, 6), slot = Alive(_random.Range(0, ctx.Horde.Capacity));
                var mark = new MarkState { Kind = (MarkKind)_random.Range(1, 4), Called = _tick % 80 == 0, Left = 6f };
                if (mark.Kind == MarkKind.Zombie && ctx.Horde.Get(slot).Mode == ZombieMode.Inactive) mark.Kind = MarkKind.Place;
                if (mark.Kind == MarkKind.Zombie) (mark.Slot, mark.Generation) = ((ushort)slot, ctx.Horde.Get(slot).Generation);
                if (mark.Kind == MarkKind.Pickup) mark.Slot = (ushort)_random.Range(0, _match.Sim.PickupCount);
                if (mark.Kind == MarkKind.Place) mark.Position = new Vector3(_random.Range(-40f, 40f), 0.1f, _random.Range(-40f, 90f));
                _match.View.MarkStates[owner] = mark;
                ctx.Events.Emit(new GameplayEvent { Type = GameplayEventType.MarkPlaced, ActorId = owner, TargetId = -1, Param = (byte)mark.Kind, Param2 = 1 });
            }
            foreach (int id in new[] { 1, 4 })
            {
                ref HandState hand = ref ctx.Cards.HandOf(id);
                hand.SteadyLeft = _tick % 500 == 0 ? 3f : Mathf.Max(0f, hand.SteadyLeft - dt);
                hand.LidCooldownLeft = _tick % 700 == 0 ? 8f : Mathf.Max(0f, hand.LidCooldownLeft - dt);
                hand.Hidden = _tick / 400 % 2 == 1;
            }
            _match.View.Stage = _boss;
        }

        private void Roam()
        {
            _boss.Act = BossAct.Roaming;
            _boss.ActLeft = 0f;
        }

        private int Alive(int from)
        {
            IZombieHordeView horde = _match.Sim.Zombies;
            for (int i = 0; i < horde.Capacity; i++) if (horde.Get((from + i) % horde.Capacity).Mode != ZombieMode.Inactive) return (from + i) % horde.Capacity;
            return 0;
        }

        private void Emit(GameplayEventType type, int target = 0, int amount = 0, float value = 0f, Vector3 direction = default) => _match.Sim.Context.Events.Emit(new GameplayEvent
        {
            Type = type, ActorId = -1, TargetId = target, Amount = amount, Value = value, Direction = direction, Param = _boss.Stage, Position = new Vector3(3f, 0f, 30f)
        });
    }

    /// <summary>NT-01: the boss, circles, marks and people who are thrown, on other machines.</summary>
    public class BossNetTests
    {
        private static NetFixture Match(int zombies = 0, NetSettings settings = null)
        {
            var match = new NetFixture(crowd: zombies > 0, settings: settings, level: NetFixture.CreateBossStreet(), change: config =>
            {
                if (zombies > 0) config.Director.hardMaxAlive = zombies;
            });
            return match;
        }

        /// <summary>At a snapshot step.</summary>
        private static void AssertSame(NetFixture.Truth truth, IMatchView view)
        {
            const float step = 0.018f;
            BossState expected = truth.Boss, shown = view.Boss.State;
            // The picture may already show the next warning; then the rest of the act is not from this step.
            if (shown.Act != BossAct.WaveWindup || expected.Act == BossAct.WaveWindup)
            {
                Assert.AreEqual(expected.Act, shown.Act);
                Assert.AreEqual(expected.ActLeft, shown.ActLeft, step);
                if (expected.Act == BossAct.WaveWindup) Assert.Less(Vector3.Angle(expected.WaveDirection, shown.WaveDirection), 1f);
            }
            Assert.AreEqual((expected.Stage, expected.Slot, expected.SpeakerHealth, expected.LouderId, expected.HintCircle), (shown.Stage, shown.Slot, shown.SpeakerHealth, shown.LouderId, shown.HintCircle));
            Assert.AreEqual(expected.ChorusLeft, shown.ChorusLeft, step);
            Assert.AreEqual(truth.Circles.Length, view.Boss.CircleCount);
            for (int id = 0; id < truth.Circles.Length; id++)
            {
                Assert.AreEqual(truth.Circles[id].Mode, view.Boss.Circle(id).Mode);
                Assert.AreEqual(truth.Circles[id].Left, view.Boss.Circle(id).Left, step);
            }
            for (int id = 0; id < 6; id++)
            {
                MarkState mark = truth.Marks[id], seen = view.Marks.Of(id);
                // It died in this very step, after the mark was looked at.
                if (mark.Kind == MarkKind.Zombie && (truth.Zombies[mark.Slot].Mode == ZombieMode.Inactive || truth.Zombies[mark.Slot].Generation != mark.Generation)) mark = default;
                Assert.AreEqual((mark.Kind, mark.Called, mark.Slot, mark.Generation), (seen.Kind, seen.Called, seen.Slot, seen.Generation));
                Assert.AreEqual(mark.Left, seen.Left, step);
                Vector3 place = mark.Kind == MarkKind.Zombie ? truth.Zombies[mark.Slot].Position : mark.Kind == MarkKind.Pickup ? truth.Pickups[mark.Slot].Position : mark.Position;
                Assert.Less(Vector3.Distance(place, seen.Position), 0.02f);
                Assert.AreEqual(truth.Survivors[id].PushLeft, view.Survivor(id).PushLeft, step);
                Assert.Less(Vector3.Distance(truth.Survivors[id].Push, view.Survivor(id).Push), 0.02f);
                Assert.AreEqual(truth.Hands[id].SteadyLeft, view.Cards.Hand(id).SteadyLeft, step);
                Assert.AreEqual(truth.Hands[id].Hidden, view.Cards.Hand(id).Hidden);
                Assert.AreEqual(truth.Hands[id].LidCooldownLeft, view.Cards.Hand(id).LidCooldownLeft, step);
            }
        }

        [Test]
        public void TheBossItsCirclesAndTheMarksLookTheSameOnEveryMachine()
        {
            NetFixture match = Match(40, new NetSettings { MaxPacketBytes = 4000 });
            var play = new BossPlay(match);
            TestClient client = match.Connect(1, plays: false);
            var seen = new HashSet<string>();
            int compared = 0;
            match.Seconds(70f, () =>
            {
                if (client.View == null || client.View.Match.Tick % 3 != 0 || client.View.Match.Tick < 30) return;
                AssertSame(match.History[(int)client.View.Match.Tick], client.View);
                compared++;
                seen.Add(client.View.Boss.State.Act.ToString());
                seen.Add("stage " + client.View.Boss.State.Stage);
                for (int id = 0; id < 3; id++) seen.Add(client.View.Boss.Circle(id).Mode.ToString());
                for (int id = 0; id < 6; id++)
                {
                    seen.Add("mark " + client.View.Marks.Of(id).Kind);
                    if (client.View.Survivor(id).PushLeft > 0f) seen.Add("push");
                }
            });
            Assert.Greater(compared, 1200);
            CollectionAssert.IsSupersetOf(seen, new[]
            {
                "Roaming", "WaveWindup", "Shorted", "stage 1", "stage 2", "stage 3", "Ready", "Powered", "Cooling", "mark None", "mark Zombie", "mark Pickup", "mark Place", "push"
            });
            foreach (GameplayEventType type in new[] { GameplayEventType.BossWaveWindup, GameplayEventType.BossWave, GameplayEventType.BossChorus, GameplayEventType.SwitchThrown, GameplayEventType.BossShorted, GameplayEventType.MarkPlaced })
            {
                int raised = match.Events.Count(e => e.Type == type), arrived = client.Events.Count(e => e.Type == type);
                Assert.That(arrived, Is.InRange(raised - 1, raised), type.ToString());
            }
            Assert.Greater(play.Waves, 5);
        }

        /// <summary>The state brings everything; what is over is not told again. The first packets hold a whole fight and still fit.</summary>
        [Test]
        public void WhoeverJoinsTheFightLateSeesItAtOnce()
        {
            NetFixture match = Match(90);
            new BossPlay(match);
            match.Seconds(33f);
            TestClient client = match.Connect(1, 0.05f, 0.075f, 0.02f, plays: false);
            int waited = 0;
            while (client.View == null && waited++ < 60) match.Ticks(1);
            Assert.Less(waited, 60);
            int checks = 0;
            match.Seconds(1f, () =>
            {
                uint tick = client.View.Match.Tick;
                if (tick % 3 != 0 || client.Net.Receiver.Get(client.Net.Receiver.Newest).Tick < tick) return;
                NetFixture.Truth truth = match.History[(int)tick];
                Assert.AreEqual((truth.Boss.Stage, truth.Boss.SpeakerHealth), (client.View.Boss.State.Stage, client.View.Boss.State.SpeakerHealth));
                for (int id = 0; id < 3; id++) Assert.AreEqual(truth.Circles[id].Mode, client.View.Boss.Circle(id).Mode);
                checks++;
            });
            Assert.Greater(checks, 5);
            Assert.Greater(client.View.Zombies.AliveCount, 80);
            Assert.IsFalse(client.Events.Any(e => e.Type == GameplayEventType.BossArrived || e.Type == GameplayEventType.SwitchThrown), "Old news.");
            Assert.LessOrEqual(client.Down.Largest, match.Settings.MaxPacketBytes);
        }

        /// <summary>From nothing to the most every field can hold: what always goes first must leave room for the zombies.</summary>
        [Test]
        public void TheFullestWorldFitsOnePacket()
        {
            // As many finds as LootPlacer lays out in a stage at the most.
            const int Finds = 44;
            var layout = new WorldLayout(6, 2, 40 + Finds, 150, LevelData.DropSlots, WorldLayout.MostCircles, Finds);
            var world = new int[layout.Length];
            foreach (Block block in layout.Blocks)
                for (int i = 0; i < block.Count; i++)
                    for (int field = 0; field < block.Schema.Count; field++) world[block.At(i) + field] = block.Schema.Fields[field].Mask;
            for (int i = 0; i < WorldLayout.MostSpecials; i++) world[layout.SpecialAt(i) + SpecialField.Slot] = i;
            // The stage of the boss has no safe room.
            Array.Clear(world, layout.RunAt, WorldLayout.Run.Count);
            for (int id = 0; id < layout.FirstFind; id++) world[layout.PickupAt(id)] = 1;
            for (int id = layout.FirstFind; id < layout.Pickups; id++)
            {
                world[layout.PickupAt(id)] = 7 << 5 | FindCode.Last;
                Assert.IsTrue(FindNet.IsValid(world[layout.PickupAt(id)]));
            }
            var data = new byte[4096];
            var sender = new SnapshotSender(layout, new NetSettings());
            for (int i = 0; i < 40; i++) sender.Events.Add(new GameplayEvent { Type = GameplayEventType.BossWave, ActorId = 1, Position = Vector3.one, Direction = Vector3.one * 9f, Value = 0.3f, Amount = 9 });
            for (int slot = 0; slot < 150; slot++)
                for (int field = 0; field < WorldLayout.Zombie.Count; field++) world[layout.ZombieAt(slot) + field] = WorldLayout.Zombie.Fields[field].Mask;
            int length = sender.Write(data, 1, world, 1) + NetProtocol.ChecksumBytes;
            Console.WriteLine("everything new at once: " + length + " B, the world without zombies " + sender.LastSurvivorBits / 8 + " B, zombies that wait " + sender.LastDeferred);
            Assert.LessOrEqual(length, 1200);
            // The speaker, the stash, the clocks of the cards and the second basket took the room of three, what the six have found on the way
            // that of three more. Only the first packet of whoever joins is as full as this, and only while so many events wait.
            Assert.LessOrEqual(sender.LastDeferred, 150 - 2);

            // Nobody has answered yet, so the whole world goes out again, but after a few packets no event waits any more.
            for (uint packet = 2; packet <= 10; packet++)
            {
                length = sender.Write(data, packet, world, 1) + NetProtocol.ChecksumBytes;
                Assert.LessOrEqual(length, 1200, "Packet " + packet);
            }
            Assert.Less(sender.LastEventBits, 32);
            Console.WriteLine("without events: " + length + " B, zombies that wait " + sender.LastDeferred);
            Assert.LessOrEqual(sender.LastDeferred, 150 - 30);
        }

        [Test]
        public void ABossThatCannotBeIsRefused()
        {
            NetFixture match = Match();
            new BossPlay(match);
            match.Ticks(120);
            WorldLayout layout = WorldLayout.Of(match.Level, 6, 150);
            var world = new int[layout.Length];
            bool IsValid(Action<int[]> change)
            {
                WorldQuantizer.Fill(match.View, layout, world);
                change(world);
                return BossQuantizer.IsValid(world, layout);
            }
            Assert.IsTrue(IsValid(w => { }));
            Assert.IsFalse(IsValid(w => w[layout.BossAt + BossField.Act] = (int)BossAct.Dying + 1));
            Assert.IsFalse(IsValid(w => w[layout.BossAt + BossField.Stage] = 0));
            Assert.IsFalse(IsValid(w => w[layout.BossAt + BossField.Slot] = 150));
            Assert.IsFalse(IsValid(w => w[layout.BossAt + BossField.Louder] = 7));
            Assert.IsFalse(IsValid(w => (w[layout.MarkAt(5) + MarkField.Kind], w[layout.MarkAt(5) + MarkField.Slot]) = ((int)MarkKind.Zombie, 150)));
            Assert.IsFalse(IsValid(w => (w[layout.MarkAt(5) + MarkField.Kind], w[layout.MarkAt(5) + MarkField.Slot]) = ((int)MarkKind.Pickup, layout.Pickups)));

            var data = new byte[256];
            bool Reads(GameplayEvent e)
            {
                var writer = new BitWriter(data);
                EventCodec.Write(writer, e, 5);
                var reader = new BitReader(data, writer.Bytes);
                EventCodec.Read(ref reader, 5, layout);
                return !reader.Failed;
            }
            foreach (GameplayEvent wrong in new[]
                     {
                         new GameplayEvent { Type = GameplayEventType.SwitchThrown, TargetId = 3 }, new GameplayEvent { Type = GameplayEventType.SwitchBurnt, TargetId = -1 },
                         new GameplayEvent { Type = GameplayEventType.BossSpeakerBroken, Param = 4 }, new GameplayEvent { Type = GameplayEventType.BossKilled, ActorId = 6 },
                         new GameplayEvent { Type = GameplayEventType.MarkPlaced, Param = 4 }, new GameplayEvent { Type = GameplayEventType.MarkPlaced, Param = 1, TargetId = 150 },
                         new GameplayEvent { Type = GameplayEventType.GuardAlerted, TargetId = -1 }, new GameplayEvent { Type = (GameplayEventType)Enum.GetValues(typeof(GameplayEventType)).Length }
                     })
                Assert.IsFalse(Reads(wrong), wrong.Type.ToString());
            Assert.IsTrue(Reads(new GameplayEvent { Type = GameplayEventType.BossKilled, ActorId = 2, TargetId = 149, Param = 3 }));
        }

        /// <summary>
        /// The warning is on the screen while there is still time on the host, although the picture itself is behind, and it
        /// comes to its end when the wave does.
        /// </summary>
        [TestCase(0.075f, 0f)]
        [TestCase(0.15f, 0f)]
        [TestCase(0.15f, 0.1f)]
        public void TheWarningOfAWaveComesInTime(float delay, float loss)
        {
            NetFixture match = Match(40);
            var play = new BossPlay(match);
            TestClient client = match.Connect(1, loss, delay, 0.02f, plays: false);
            match.Seconds(2f);
            uint shown = 0;
            int heard = client.Events.Count(e => e.Type == GameplayEventType.BossWaveWindup), waves = 0;
            var left = new List<float>();
            float atWave = 0f, before = 0f;
            match.Seconds(60f, () =>
            {
                BossState boss = client.View.Boss.State;
                if (boss.Act == BossAct.WaveWindup && play.WarnedAt != shown)
                {
                    shown = play.WarnedAt;
                    left.Add(0.7f - (match.Sim.Match.Tick - shown) * SimTime.TickSeconds);
                    heard++;
                    // When both packets with the event get lost, the state is faster.
                    if (loss == 0f) Assert.AreEqual(heard, client.Events.Count(e => e.Type == GameplayEventType.BossWaveWindup), "Seen and heard together.");
                }
                int now = client.Events.Count(e => e.Type == GameplayEventType.BossWave);
                if (now > waves) atWave = Mathf.Max(atWave, before);
                (waves, before) = (now, boss.Act == BossAct.WaveWindup ? boss.ActLeft : 0f);
            });
            Console.WriteLine("one way " + delay + " s, loss " + loss + ": left on the host " + left.Min().ToString("0.00") + " to " + left.Max().ToString("0.00") + " s, fan ends " + atWave.ToString("0.00") + " s before the wave");
            Assert.Greater(left.Count, 6);
            Assert.AreEqual(heard, client.Events.Count(e => e.Type == GameplayEventType.BossWaveWindup), "Told once each.");
            // Each lost packet costs a twentieth of a second.
            Assert.GreaterOrEqual(left.OrderBy(v => v).ElementAt(loss > 0f ? left.Count / 3 : 0), 0.45f);
            Assert.GreaterOrEqual(left.Min(), 0.35f);
            Assert.Less(atWave, 0.06f);
        }

        /// <summary>Nobody can foresee being thrown, so there is one correction for each time and no more.</summary>
        [TestCase(0.075f)]
        [TestCase(0.15f)]
        public void BeingThrownIsCorrectedOnce(float delay)
        {
            NetFixture match = Match();
            TestClient client = match.Connect(1, 0f, delay, 0.01f, predicts: true);
            match.Seconds(2f);
            int self = client.Net.SurvivorId;
            var play = new BossPlay(match) { Victim = self };
            int before = client.Net.Prediction.Corrections;
            float away = 0f;
            match.Seconds(40f, () =>
            {
                client.Brain.Command.Yaw = match.Now * 40f;
                client.Brain.Command.Move = new Vector2(0f, 1f);
                away = Mathf.Max(away, match.Sim.Survivor(self).PushLeft);
            });
            client.Brain.Command.Move = default;
            match.Seconds(1f);
            int corrections = client.Net.Prediction.Corrections - before;
            Console.WriteLine("one way " + delay + " s: thrown " + play.Thrown + " times, corrected " + corrections + " times, at most " + (client.Net.Prediction.LargestCorrection * 100f).ToString("0") + " cm");
            Assert.Greater(play.Thrown, 4);
            Assert.Greater(away, 0.3f);
            Assert.LessOrEqual(corrections, play.Thrown + 2);
            Assert.Less(Vector3.Distance(match.Sim.Survivor(self).Position, client.Net.Prediction.State.Position), 0.05f);
        }

        /// <summary>Six machines, 90 zombies that never rest, and the whole fight: half of the packets below 1000 bytes and none above 1200.</summary>
        [TestCase(0f)]
        [TestCase(0.1f)]
        public void AFightKeepsToThePacketBudget(float loss)
        {
            NetFixture match = Match(90);
            match.KeepHistory = false;
            new BossPlay(match);
            for (int peer = 1; peer <= 5; peer++) match.Connect(peer, loss, 0.075f, 0.03f);
            var sizes = new List<int>();
            var before = new int[6];
            float t = 0f;
            match.Seconds(1f);
            foreach (KeyValuePair<int, TestClient> pair in match.Clients) before[pair.Key] = pair.Value.Down.Bytes;
            match.Seconds(60f, () =>
            {
                t += SimTime.TickSeconds;
                foreach (KeyValuePair<int, TestClient> pair in match.Clients)
                {
                    pair.Value.Brain.Command = new SurvivorCommand { Yaw = 200f * Mathf.Sin(t + pair.Key), Move = new Vector2(Mathf.Sin(t), Mathf.Cos(t)), Buttons = (CommandButtons)((int)(t * 4f) % 2) | ((int)t % 3 == 0 ? CommandButtons.Mark : 0) };
                    int size = pair.Value.Down.Bytes - before[pair.Key];
                    before[pair.Key] = pair.Value.Down.Bytes;
                    if (size > 0) sizes.Add(size);
                }
            });
            sizes.Sort();
            Console.WriteLine("loss " + loss + ": median " + sizes[sizes.Count / 2] + " B, 95 % below " + sizes[sizes.Count * 95 / 100] + " B, largest " + sizes[sizes.Count - 1] + " B, down " +
                (match.Clients.Values.Average(c => c.Down.Bytes) / 60f / 1024f).ToString("0.0") + " KB/s, up " + (match.Clients.Values.Average(c => c.Up.Bytes) / 60f / 1024f).ToString("0.00") + " KB/s");
            Assert.LessOrEqual(sizes[sizes.Count / 2], 1000);
            Assert.LessOrEqual(match.Clients.Values.Max(c => c.Down.Largest), 1200);
            Assert.LessOrEqual(match.Clients.Values.Max(c => c.Up.Largest), NetProtocol.MaxClientPacketBytes);
            foreach (TestClient client in match.Clients.Values) Assert.IsTrue(client.Net.Prediction == null && client.Net.State == ClientState.Playing);
        }
    }
}
