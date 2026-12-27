using System;
using System.Collections.Generic;
using System.Linq;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace GameZombie.Tests
{
    /// <summary>How the voice in the commands becomes noise and what zombies make of it (roguelite-run/04-game-design.md section 4.1).</summary>
    public class VoiceTests
    {
        private const byte Whisper = 40, Talk = 140, Shout = 255;

        private MatchFixture _m;
        private readonly List<NoiseEvent> _heard = new List<NoiseEvent>();
        private readonly List<int> _heardAt = new List<int>();

        [SetUp]
        public void SetUp()
        {
            _heard.Clear();
            _heardAt.Clear();
            _m = new MatchFixture();
            _m.Sim.Context.Horde = new Ears(this, _m.Sim.Context);
        }

        private void Say(byte level, float seconds, int id = 0)
        {
            _m.Brains[id].Command.Voice = level;
            _m.Seconds(seconds);
        }

        [TestCase(0, VoiceLoudness.Silent, 0f)]
        [TestCase(1, VoiceLoudness.Whisper, 8f)]
        [TestCase(79, VoiceLoudness.Whisper, 8f)]
        [TestCase(80, VoiceLoudness.Talk, 16f)]
        [TestCase(199, VoiceLoudness.Talk, 16f)]
        [TestCase(200, VoiceLoudness.Shout, 28f)]
        [TestCase(255, VoiceLoudness.Shout, 28f)]
        public void TheLevelDecidesHowFarAVoiceCarries(int level, VoiceLoudness step, float radius)
        {
            SurvivorConfig config = _m.Config.Survivor;
            Assert.AreEqual(step, VoiceScale.Step(config, (byte)level));
            Assert.AreEqual(radius, VoiceScale.Radius(config, step));
            Say((byte)level, 1f);
            Assert.AreEqual(level > 0, _heard.Count > 0);
            foreach (NoiseEvent noise in _heard)
            {
                Assert.AreEqual(radius, noise.Radius);
                Assert.AreEqual(0, noise.SourceSurvivorId);
                Assert.AreEqual(_m.S(0).Position, noise.Position);
            }
        }

        [Test]
        public void OneNoiseEveryHalfSecondHoweverLongTheTalk()
        {
            Say(Talk, 10f);
            Assert.AreEqual(20, _heard.Count);
            Assert.LessOrEqual(_heardAt[0], 10, "The first one follows the first word at once.");
            for (int i = 1; i < _heardAt.Count; i++) Assert.AreEqual(30, _heardAt[i] - _heardAt[i - 1]);
        }

        [Test]
        public void AShortCryIsHeardOnceAndAtItsLoudest()
        {
            // The mouth opens, shouts and closes again, all within a tenth of a second.
            Say(Whisper, 0.03f);
            Say(Shout, 0.03f);
            Say(Whisper, 0.03f);
            Say(0, 2f);
            Assert.AreEqual(28f, _heard.Single().Radius);
        }

        [TestCase(0.2f)]
        [TestCase(0.45f)]
        [TestCase(0.6f)]
        [TestCase(1f)]
        public void AWordAfterAPauseIsNotCutShort(float pause)
        {
            Say(Talk, 0.15f);
            Say(0, pause);
            Say(Whisper, 0.05f);
            Say(Shout, 0.1f);
            Say(0, 2f);
            CollectionAssert.AreEqual(new[] { 16f, 28f }, _heard.Select(n => n.Radius));
            Assert.GreaterOrEqual(_heardAt[1] - _heardAt[0], 30);
        }

        [Test]
        public void TheDownedCallForHelpAndTheDeadAreSilent()
        {
            _m.Down(0);
            Say(Shout, 1f);
            Assert.AreEqual(LifeState.Downed, _m.S(0).Life);
            Assert.AreEqual(2, _heard.Count);
            Say(0, 1f);
            _heard.Clear();

            // Dies in the middle of a word that nobody has heard yet.
            Say(Shout, 0.05f);
            _m.Kill(0);
            Say(Shout, 3f);
            Assert.AreEqual(LifeState.Dead, _m.S(0).Life);
            CollectionAssert.IsEmpty(_heard);
        }

        [Test]
        public void OnlyPlayersHaveAVoice()
        {
            Say(Shout, 2f, id: 1);
            CollectionAssert.IsEmpty(_heard, "Survivor 1 belongs to a bot.");
            Say(Shout, 0.1f, id: 0);
            _m.Sim.SetBrain(0, null);
            _m.Seconds(2f);
            CollectionAssert.IsEmpty(_heard, "The bot that takes over does not finish the word.");
        }

        [Test]
        public void SeveralPlayersAreHeardEachFromTheirOwnPlace()
        {
            _m.Brains[3].Human = true;
            _m.Sim.SetBrain(3, null);
            _m.Sim.SetBrain(3, _m.Brains[3]);
            _m.Brains[3].Command.Voice = Whisper;
            Say(Shout, 0.2f);
            CollectionAssert.AreEquivalent(new[] { (0, 28f), (3, 8f) }, _heard.Select(n => (n.SourceSurvivorId, n.Radius)));
            foreach (NoiseEvent noise in _heard) Assert.AreEqual(_m.S(noise.SourceSurvivorId).Position, noise.Position);
        }

        [Test]
        public void EveryLevelPassesTheSanitizerButNotFromTheDeadOrABot()
        {
            var human = new SurvivorState { Life = LifeState.Healthy, IsHuman = true };
            for (int level = 0; level <= 255; level++)
                Assert.AreEqual(level, CommandSanitizer.Clean(new SurvivorCommand { Voice = (byte)level }, human, 1).Voice);
            human.Life = LifeState.Downed;
            Assert.AreEqual(Shout, CommandSanitizer.Clean(new SurvivorCommand { Voice = Shout }, human, 1).Voice);
            human.Life = LifeState.Dead;
            Assert.AreEqual(0, CommandSanitizer.Clean(new SurvivorCommand { Voice = Shout }, human, 1).Voice);
            var bot = new SurvivorState { Life = LifeState.Healthy };
            Assert.AreEqual(0, CommandSanitizer.Clean(new SurvivorCommand { Voice = Shout }, bot, 1).Voice);
        }

        [Test]
        public void BrokenVoiceNumbersAreReported()
        {
            var cases = new Dictionary<string, Action<SurvivorConfig>>
            {
                ["voiceWhisperLevel"] = c => c.voiceWhisperLevel = 0,
                ["voiceTalkLevel"] = c => c.voiceTalkLevel = 201,
                ["voiceShoutLevel"] = c => c.voiceShoutLevel = 256,
                ["voiceWhisperRadius"] = c => c.voiceWhisperRadius = 17f,
                ["voiceTalkRadius"] = c => c.voiceTalkRadius = 29f,
                ["voiceShoutRadius"] = c => c.voiceShoutRadius = float.NaN,
                ["voiceNoiseInterval"] = c => c.voiceNoiseInterval = 0f
            };
            foreach (KeyValuePair<string, Action<SurvivorConfig>> item in cases)
            {
                var config = new MatchConfig();
                item.Value(config.Survivor);
                var errors = new List<string>();
                ConfigValidator.Validate(config, errors);
                Assert.IsTrue(errors.Any(e => e.Contains(item.Key)), item.Key);
            }
        }

        // Zombies ---------------------------------------------------------------------------------

        /// <summary>One player, everybody else far away. The zombies are blind, so only their ears matter.</summary>
        private static MatchFixture Horde()
        {
            var match = new MatchFixture(realHorde: true, beforeStart: m => m.Config.Zombie.visionRange = 0.1f);
            for (int id = 1; id < 6; id++) match.Place(id, new Vector3(id * 5f, 0f, -200f));
            match.Place(0, new Vector3(100f, 0f, 0f));
            return match;
        }

        [TestCase(Whisper, 7f, 9f)]
        [TestCase(Talk, 15f, 17f)]
        [TestCase(Shout, 27f, 29f)]
        public void ZombiesWithinTheRadiusComeToTheSpeaker(byte level, float inside, float outside)
        {
            MatchFixture match = Horde();
            Vector3 speaker = match.S(0).Position;
            int near = match.Spawn(speaker + Vector3.right * inside), far = match.Spawn(speaker + Vector3.right * outside);
            match.Ticks(5);
            match.Brains[0].Command.Voice = level;
            match.Ticks(10);
            Assert.AreEqual(ZombieMode.Investigate, match.Z(near).Mode);
            Assert.AreEqual(speaker, match.Z(near).LastKnownPosition);
            Assert.AreNotEqual(ZombieMode.Investigate, match.Z(far).Mode);

            GameplayEvent alert = match.Log.Single(e => e.Type == GameplayEventType.ZombieAlerted);
            Assert.AreEqual(0, alert.ActorId);
            Assert.AreEqual(near, alert.TargetId);
            Assert.AreEqual((byte)NoiseKind.Voice, alert.Param);
        }

        [Test]
        public void TheSpeakerIsToldEveryTimeAZombieComesAndNotWhileItIsOnItsWay()
        {
            MatchFixture match = Horde();
            int slot = match.Spawn(match.S(0).Position + Vector3.right * 14f);
            match.Ticks(5);
            match.Brains[0].Command.Voice = Talk;
            match.Seconds(1.5f);
            Assert.AreEqual(1, match.Count(GameplayEventType.ZombieAlerted), "It is already coming.");

            match.Brains[0].Command.Voice = 0;
            for (int i = 0; i < 60 * 30 && match.Z(slot).Mode == ZombieMode.Investigate; i++) match.Ticks(1);
            Assert.AreNotEqual(ZombieMode.Investigate, match.Z(slot).Mode, "It finds nobody and calms down.");
            match.Brains[0].Command.Voice = Talk;
            match.Ticks(10);
            Assert.AreEqual(2, match.Count(GameplayEventType.ZombieAlerted));
            Assert.AreEqual((byte)NoiseKind.Voice, match.Last(GameplayEventType.ZombieAlerted).Param);
        }

        [Test]
        public void OtherNoisesAreNotTakenForAVoice()
        {
            MatchFixture match = Horde();
            match.Spawn(match.S(0).Position + Vector3.right * 14f);
            match.Ticks(5);
            match.Sim.Noise.Emit(new NoiseEvent { Kind = NoiseKind.Gunshot, Position = match.S(0).Position, Radius = 30f, SourceSurvivorId = 0 });
            match.Seconds(1f);
            GameplayEvent alert = match.Log.Single(e => e.Type == GameplayEventType.ZombieAlerted);
            Assert.AreEqual(-1, alert.ActorId);
            Assert.AreEqual(0, alert.Param);
        }

        // Reproducible ----------------------------------------------------------------------------

        /// <summary>Two minutes with the real horde and bots. The voice changes by a fixed pattern, or stays silent.</summary>
        private static ulong Play(bool speaks, Action<SurvivorConfig> change = null)
        {
            var match = new MatchFixture(new MatchSetup { Seed = 11 }, realHorde: true, beforeStart: m =>
            {
                change?.Invoke(m.Config.Survivor);
                m.Level.ZombieSpawns = Enumerable.Range(0, 24).Select(i => new ZombieSpawnPoint
                {
                    Position = new Vector3(40f * Mathf.Cos(i * Mathf.PI / 12f), 0f, 40f * Mathf.Sin(i * Mathf.PI / 12f)), Group = (byte)(i / 4)
                }).ToArray();
            });
            for (int id = 1; id < 6; id++) match.Sim.SetBrain(id, null);
            match.Sim.Context.Debug.Invulnerable = true;
            for (int i = 0; i < 20; i++) match.Spawn(new Vector3(-30f + i * 3f, 0f, -14f), yaw: 180f);
            ulong hash = 14695981039346656037ul;
            void Add(float value) => hash = unchecked((hash ^ (uint)BitConverter.SingleToInt32Bits(value)) * 1099511628211ul);
            for (int tick = 0; tick < 60 * 120; tick++)
            {
                match.Brains[0].Command.Voice = speaks ? (byte)(tick / 50 % 4 * 85) : (byte)0;
                match.Ticks(1);
                foreach (GameplayEvent e in match.Sim.Events)
                {
                    Add((int)e.Type);
                    Add(e.ActorId);
                    Add(e.TargetId);
                    Add(e.Param);
                }
                for (int i = 0; i < 6; i++) Add(match.S(i).Position.x + match.S(i).Position.z);
                for (int i = 0; i < match.RealHorde.Capacity; i++) Add(match.Z(i).Position.x + match.Z(i).Position.z);
            }
            return hash;
        }

        [Test]
        public void TheSameVoiceGivesTheSameMatchAndSilenceLeavesNoTrace()
        {
            ulong silent = Play(false);
            Assert.AreEqual(silent, Play(false, c => c.voiceWhisperRadius = c.voiceTalkRadius = c.voiceShoutRadius = 200f), "Nobody spoke.");
            ulong spoken = Play(true);
            Assert.AreEqual(spoken, Play(true));
            Assert.AreNotEqual(silent, spoken);
        }

        [Test]
        public void SpeakingAllocatesNothing()
        {
            MatchFixture match = Horde();
            for (int i = 0; i < 100; i++) match.Spawn(match.S(0).Position + new Vector3(14f + i / 10, 0f, i % 10 - 5f));
            match.Brains[0].Command.Voice = Shout;
            for (int i = 0; i < 300; i++) match.Sim.Tick();
            Assert.That(() => { for (int i = 0; i < 120; i++) match.Sim.Tick(); }, Is.Not.AllocatingGCMemory());
        }

        /// <summary>Writes down what a horde would hear, without the footsteps.</summary>
        private sealed class Ears : IZombieHordeCombat
        {
            private readonly VoiceTests _test;
            private readonly SimContext _ctx;
            private readonly EmptyHorde _empty = new EmptyHorde();

            public Ears(VoiceTests test, SimContext ctx)
            {
                _test = test;
                _ctx = ctx;
            }

            public void Tick(uint tick, float dt)
            {
                for (int i = 0; i < _ctx.Noise.Count; i++)
                {
                    if (_ctx.Noise[i].Kind != NoiseKind.Voice) continue;
                    _test._heard.Add(_ctx.Noise[i]);
                    _test._heardAt.Add((int)tick);
                }
            }

            public int UndisturbedCount => 0;
            public int Capacity => 0;
            public int AliveCount => 0;
            public ref readonly ZombieState Get(int slot) => ref _empty.Get(slot);
            public bool TrySpawn(in SpawnRequest request, out ZombieHandle handle) => _empty.TrySpawn(request, out handle);
            public void Despawn(ZombieHandle handle) { }
            public int QueryRadius(Vector3 center, float radius, int[] slots) => 0;
            public DamageResult ApplyDamage(ZombieHandle zombie, in DamageInfo info) => DamageResult.Ignored;
            public void ApplyShove(ZombieHandle zombie, Vector3 direction, float knockback, float stunSeconds) { }
            public int RaycastNearest(Vector3 origin, Vector3 dir, float maxDist, out HitZone zone, out float dist) =>
                _empty.RaycastNearest(origin, dir, maxDist, out zone, out dist);
            public int RaycastNearest(Vector3 origin, Vector3 dir, float maxDist, int[] ignoredSlots, int ignoredCount,
                out HitZone zone, out float dist) => _empty.RaycastNearest(origin, dir, maxDist, out zone, out dist);
        }
    }
}
