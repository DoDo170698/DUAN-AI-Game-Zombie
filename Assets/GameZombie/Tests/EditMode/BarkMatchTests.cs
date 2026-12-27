using System;
using System.Collections.Generic;
using System.Linq;
using GameZombie.Client;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;

namespace GameZombie.Tests
{
    /// <summary>What is said in real matches of bots, with the rules of the game.</summary>
    public class BarkMatchTests
    {
        /// <summary>One pair of ears.</summary>
        private sealed class Ear
        {
            public readonly BarkDirector Director = new BarkDirector(Script, new BarkConfig());
            public readonly List<Utterance> Said = new List<Utterance>();
            private uint _team, _others;

            public void Listen(IMatchView view)
            {
                Director.Update(view);
                Note(Director.Team, ref _team);
                Note(Director.Others, ref _others);
            }

            private void Note(in Utterance newest, ref uint last)
            {
                if (newest.Serial == last) return;
                last = newest.Serial;
                Said.Add(newest);
            }
        }

        private static readonly BarkScript Script = BarkStage.Lines(2, 1.4f);

        private static NetFixture Match(ulong seed) => new NetFixture(seed, crowd: false, invulnerable: false) { KeepHistory = false };

        [Test]
        public void AMatchIsTheSameWhetherTheyTalkOrNot()
        {
            (ulong Hash, int Said) Play(bool talk)
            {
                NetFixture match = Match(5);
                Ear ear = talk ? new Ear() : null;
                ulong hash = 14695981039346656037;
                void Add(float value) => hash = (hash ^ (uint)BitConverter.ToInt32(BitConverter.GetBytes(value), 0)) * 1099511628211;
                match.Seconds(120f, () =>
                {
                    foreach (GameplayEvent e in match.Sim.Events)
                    {
                        Add((float)e.Type);
                        Add(e.ActorId);
                        Add(e.TargetId);
                        Add(e.Position.x);
                        ear?.Director.OnEvent(e, match.View);
                    }
                    ear?.Listen(match.View);
                    for (int id = 0; id < 6; id++)
                    {
                        SurvivorState s = match.Sim.Survivor(id);
                        Add(s.Position.x);
                        Add(s.Position.z);
                        Add(s.Yaw);
                        Add(s.Health);
                    }
                });
                return (hash, talk ? ear.Said.Count : 0);
            }
            (ulong hash, int said) = Play(true);
            Assert.Greater(said, 5);
            Assert.AreEqual(Play(false).Hash, hash);
        }

        /// <summary>
        /// 150 zombies all the time, more than any match has. The crowd also holds one cable and one porter: that is seven more
        /// of those a minute who come, lose their baskets and die, and a few more words.
        /// </summary>
        [TestCase(false, 20f)]
        [TestCase(true, 24f)]
        public void TenMinutesInACrowdAreNotOneLongShout(bool withBoth, float most)
        {
            var match = new NetFixture(change: config =>
            {
                if (!withBoth) config.Specials.Cable.maxAlive = config.Specials.Porter.maxAlive = 0;
            }) { KeepHistory = false };
            var ear = new Ear();
            match.Seconds(600f, () =>
            {
                foreach (GameplayEvent e in match.Sim.Events) ear.Director.OnEvent(e, match.View);
                ear.Listen(match.View);
            });
            Utterance[] team = ear.Said.Where(s => s.Speaker <= Speaker.S6).ToArray(), others = ear.Said.Where(s => s.Speaker > Speaker.S6).ToArray();
            int cuts = 0;
            foreach (Utterance[] lines in new[] { team, others })
            {
                for (int i = 1; i < lines.Length; i++)
                {
                    if (lines[i].Start >= lines[i - 1].End) continue;
                    Assert.GreaterOrEqual(lines[i].Priority - lines[i - 1].Priority, new BarkConfig().cutsFrom, lines[i].Bark + " during " + lines[i - 1].Bark);
                    cuts++;
                }
            }
            Console.WriteLine(team.Length / 10f + " lines a minute, " + cuts + " cut off");
            Assert.That(team.Length / 10f, Is.InRange(8f, most));
        }

        /// <summary>
        /// Everybody's picture of the match is a little different and comes at another time, and the players shoot with guns that
        /// are ahead of all the others. Still they hear the same people say the same things.
        /// </summary>
        [Test]
        public void SixMachinesHearTheSameLines([Values(1, 2, 14, 16)] int seed) => SixMachines((ulong)seed, false);

        /// <summary>Guests are told of these blows before the picture shows them, each of them at another time.</summary>
        [Test]
        public void SixMachinesShoutAtTheSameBlows([Values(1, 2, 3, 4)] int seed) => SixMachines((ulong)seed, true);

        private static void SixMachines(ulong seed, bool driven)
        {
            NetFixture match = Match(seed);
            if (driven) match.BeforeTick = () => DriveApart(match);
            var host = new Ear();
            var guests = new List<(TestClient Client, Ear Ear)>();
            for (int peer = 1; peer < 6; peer++)
            {
                TestClient client = match.Connect(peer, 0.01f * peer, 0.02f + 0.02f * peer, 0.005f * peer, predicts: true, brain: new Wanderer());
                var ear = new Ear();
                guests.Add((client, ear));
                client.Net.GameplayEventRaised += e =>
                {
                    if (client.View != null) ear.Director.OnEvent(e, client.View);
                };
            }
            match.Seconds(150f, () =>
            {
                foreach (GameplayEvent e in match.Sim.Events) host.Director.OnEvent(e, match.View);
                host.Listen(match.View);
                foreach ((TestClient client, Ear ear) in guests) if (client.View != null) ear.Listen(client.View);
            });
            Assert.Greater(host.Said.Count, 12);
            if (driven) Assert.Greater(host.Said.Count(s => s.Bark >= Bark.CableCharge && s.Bark <= Bark.PorterDead), 8);
            float[] same = guests.Select(g => host.Said.Count(a => g.Ear.Said.Any(b => b.Line == a.Line && Math.Abs((long)b.Start - a.Start) <= SimTime.TicksPerSecond)) / (float)host.Said.Count).ToArray();
            Console.WriteLine(host.Said.Count + " lines, the same on the other machines: " + string.Join(" ", same));
            foreach (float share in same) Assert.GreaterOrEqual(share, 0.9f);
            foreach ((TestClient _, Ear ear) in guests) Assert.LessOrEqual(ear.Said.Count, host.Said.Count * 1.1f, "And nothing else.");
        }

        /// <summary>What a cable and a porter tell of themselves, over and over: spawned, warnings and blows, one basket, the other one, dead.</summary>
        private static void DriveApart(NetFixture match)
        {
            uint step = match.Sim.Match.Tick % 1500;
            int who = (int)(match.Sim.Match.Tick / 7 % 6);
            void Tell(GameplayEventType type, SpecialKind kind, int actor, byte param2 = 0, byte? param = null) => match.Sim.Context.Events.Emit(new GameplayEvent
            {
                Type = type, ActorId = actor, TargetId = 140 + (int)kind, Position = match.Sim.Survivor(who).Position + Vector3.forward, Param = param ?? (byte)kind, Param2 = param2
            });
            if (step == 10) Tell(GameplayEventType.SpecialSpawned, SpecialKind.Porter, -1);
            if (step < 1200 && step % 372 == 100) Tell(GameplayEventType.SpecialWindup, SpecialKind.Cable, who);
            if (step < 1200 && step % 372 == 172) for (byte link = 0; link < 3; link++) Tell(GameplayEventType.ShockArc, SpecialKind.Cable, (who + link) % 6, param: link);
            if (step < 1000 && step % 282 == 240) Tell(GameplayEventType.SpecialWindup, SpecialKind.Porter, who);
            if (step < 1050 && step % 282 == 0 && step > 0) for (int i = 0; i < 2; i++) Tell(GameplayEventType.SurvivorThrown, SpecialKind.Porter, (who + i) % 6);
            if (step == 500 || step == 900) Tell(GameplayEventType.SpecialPartBroken, SpecialKind.Porter, who, (byte)(step == 500 ? 1 : 0));
            if (step == 1150) Tell(GameplayEventType.SpecialKilled, SpecialKind.Porter, who);
            if (step == 1300) Tell(GameplayEventType.SpecialKilled, SpecialKind.Cable, who);
        }

        /// <summary>Somebody falls just when he is about to say how badly he is hurt, and the picture of that step never arrives. The word of his fall does.</summary>
        [Test]
        public void NobodySpeaksWhoHasFallenInALostPicture()
        {
            for (ulong seed = 1; seed <= 8; seed++)
            {
                NetFixture match = Match(seed);
                TestClient client = match.Connect(1, delay: 0.05f);
                Ear host = new Ear(), guest = new Ear();
                client.Net.GameplayEventRaised += e =>
                {
                    if (client.View != null) guest.Director.OnEvent(e, client.View);
                };
                void Play(uint until) => match.Ticks((int)(until - match.Sim.Match.Tick), () =>
                {
                    foreach (GameplayEvent e in match.Sim.Events) host.Director.OnEvent(e, match.View);
                    host.Listen(match.View);
                    if (client.View != null) guest.Listen(client.View);
                });
                Play(239);
                match.Sim.Context.Survivors[3].Health = 20;
                Play(257);
                match.Sim.Damage.DamageSurvivor(3, new DamageInfo { Source = DamageSource.Zombie, Amount = 100 });
                client.Down.Cut = true;
                Play(258);
                client.Down.Cut = false;
                Play(480);
                Assert.IsTrue(host.Said.Any(s => s.Bark == Bark.Downed));
                Assert.AreEqual(host.Said.Where(s => s.Start < 440).Select(s => (s.Speaker, s.Line)).ToArray(), guest.Said.Where(s => s.Start < 440).Select(s => (s.Speaker, s.Line)).ToArray(), "Seed " + seed);
            }
        }

        /// <summary>A player who walks along the street, shoots at nothing in particular and has to reload.</summary>
        private sealed class Wanderer : ISurvivorBrain
        {
            private int _step;
            public bool IsHuman => true;
            public void OnAttached(int survivorId) => _step = 37 * survivorId;
            public void OnDetached() { }

            public SurvivorCommand Think(in BrainContext ctx)
            {
                _step++;
                return new SurvivorCommand
                {
                    Yaw = 40f * Mathf.Sin(_step * 0.01f), Move = new Vector2(0f, _step % 600 < 120 ? 1f : 0f),
                    Buttons = _step % 240 < 60 ? CommandButtons.Fire : CommandButtons.None
                };
            }
        }
    }
}
