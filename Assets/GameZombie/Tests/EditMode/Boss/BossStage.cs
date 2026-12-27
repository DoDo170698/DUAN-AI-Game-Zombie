using System;
using System.Linq;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;

namespace GameZombie.Tests
{
    /// <summary>
    /// The last stand on an endless floor: three circles, a team that only does what the test says, no cards, and nobody but the
    /// boss. He comes in where the test wants him.
    /// </summary>
    internal sealed class BossStage
    {
        public const int Caller = 0;
        /// <summary>Where the team waits. Nobody there is near enough for his wave, and the nearest one to him is the caller.</summary>
        public static readonly Vector3 Radio = new Vector3(0f, 0f, 40f);

        public readonly MatchFixture M;

        public BossStage(Vector3 bossSpawn, ulong seed = 1, bool unhurt = true, Action<MatchFixture> change = null, RunCarry carry = null, SpecialKind only = SpecialKind.None)
        {
            M = new MatchFixture(new MatchSetup { Seed = seed, HumanPrimary = WeaponId.Rifle, Debug = new DebugOptions { Invulnerable = unhurt, OnlySpecial = only }, Carry = carry }, true, m =>
            {
                m.Level.Gates = new GateDef[0];
                m.Level.RegionAnchors = new[] { new Vector3(0f, 0f, 5f) };
                m.Level.RadioPosition = Radio + new Vector3(1f, 1f, 0f);
                m.Level.RescueZoneCenter = Radio;
                m.Level.SurvivorSpawns = Enumerable.Range(0, 6).Select(i => new SpawnPose { Position = Radio + new Vector3(0f, 0f, -2f * i) }).ToArray();
                m.Level.Circles = new[] { Ring(0, -15f, 60f), Ring(1, 15f, 60f), Ring(2, 0f, 80f) };
                m.Level.BossSpawn = bossSpawn;
                m.Config.Boss.enabled = true;
                // Nobody fights on the way here, and nothing is said to be left there.
                m.Config.Boss.wayZombies = 0;
                foreach (StageNumbers stage in m.Config.Run.stages) stage.wayZombies = 0;
                m.Config.Cards.cards = m.Config.Cards.cards.Select(c =>
                    new CardDef { id = c.id, group = c.group, rarity = c.rarity, team = c.team, botRefuses = c.botRefuses, enabled = false }).ToArray();
                change?.Invoke(m);
            });
        }

        public static CircleDef Ring(int id, float x, float z) =>
            new CircleDef { Id = id, Center = new Vector3(x, 0f, z), SwitchPosition = new Vector3(x, 1f, z + 7f) };

        /// <summary>The match with the boss walking about.</summary>
        public static BossStage WithHim(Vector3 bossSpawn, ulong seed = 1, bool unhurt = true, Action<MatchFixture> change = null, RunCarry carry = null)
        {
            var stage = new BossStage(bossSpawn, seed, unhurt, change, carry);
            stage.Call();
            stage.WaitFor(BossAct.Roaming, 10f);
            return stage;
        }

        /// <summary>From here on everybody plays by himself, except the listed ones.</summary>
        public void LetThemPlay(params int[] players)
        {
            for (int id = 0; id < 6; id++) if (!players.Contains(id)) M.Sim.SetBrain(id, null);
        }

        public BossDuty DutyOf(int id) => M.Sim.Bots.Boss.DutyOf(id);
        /// <summary>The one bot with this part, or -1.</summary>
        public int Holder(BossDuty duty)
        {
            int[] holders = Enumerable.Range(0, 6).Where(id => DutyOf(id) == duty).ToArray();
            Assert.LessOrEqual(holders.Length, 1);
            return holders.Length == 0 ? -1 : holders[0];
        }

        public BossSystem Boss => M.Sim.Context.Boss;
        public BossConfig Config => M.Config.Boss;
        public BossState State => M.Sim.Boss.State;
        public Vector3 Feet => M.Z(State.Slot).Position;
        public CircleState Circle(int id) => M.Sim.Boss.Circle(id);

        /// <summary>Survivor 0 uses the radio.</summary>
        public void Call()
        {
            M.HoldInteract(Caller, InteractKind.CallRescue, 0);
            for (int i = 0; i < 600 && M.Sim.Match.Phase != MatchPhase.Holdout; i++) M.Ticks(1);
            Assert.AreEqual(MatchPhase.Holdout, M.Sim.Match.Phase);
            M.Release(Caller);
        }

        public void WaitFor(BossAct act, float seconds)
        {
            for (int i = 0; i < seconds * 60f && State.Act != act; i++) M.Ticks(1);
            Assert.AreEqual(act, State.Act);
        }

        public void Sound(int id, float radius, NoiseKind kind = NoiseKind.Voice) =>
            M.Sim.Noise.Emit(new NoiseEvent { Kind = kind, Radius = radius, Position = M.S(id).Position, SourceSurvivorId = id });

        /// <summary>One shot at one of his speakers, counted from the top. Returns what the open one lost.</summary>
        public int Shoot(int speaker, int amount, int by = 2)
        {
            Vector3 aim = BossSpeakers.Center(Feet, M.Z(State.Slot).Yaw, speaker), eye = aim - SurvivorGeometry.Forward(M.Z(State.Slot).Yaw, 0f) * 6f;
            Vector3 way = (aim - eye).normalized;
            int slot = M.RealHorde.RaycastNearest(eye, way, 20f, out HitZone zone, out float distance);
            Assert.AreEqual(((int)State.Slot, HitZone.Part), (slot, zone));
            int before = State.SpeakerHealth, stage = State.Stage;
            M.Sim.Damage.DamageZombie(M.Handle(slot), new DamageInfo
            {
                Source = DamageSource.Survivor, SourceId = by, Weapon = WeaponId.Rifle, Zone = zone, Amount = amount, Point = eye + way * distance, Direction = way
            });
            return State.Stage == stage && State.Act != BossAct.Dying ? before - State.SpeakerHealth : before;
        }

        public int OpenSpeaker => State.Stage - 1;

        /// <summary>Gives power to the circle he stands in, and he feels it.</summary>
        public void Short(int circle, int by = 1)
        {
            Assert.IsTrue(Boss.ThrowSwitch(circle, by));
            M.Ticks(1);
            Assert.AreEqual(BossAct.Shorted, State.Act);
        }
    }
}
