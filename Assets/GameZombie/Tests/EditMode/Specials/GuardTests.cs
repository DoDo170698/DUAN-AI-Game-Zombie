using System.Linq;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;

namespace GameZombie.Tests
{
    /// <summary>Ông Gác: his round, what gives somebody away, the whistle and how to stop it.</summary>
    public class GuardTests
    {
        private static readonly GuardPath Round = new GuardPath { A = new Vector3(0f, 0f, 20f), B = new Vector3(14f, 0f, 20f), C = new Vector3(14f, 0f, 34f) };

        /// <summary>Survivor 0 far behind him, where nothing gives him away.</summary>
        private static MatchFixture Match(System.Action<MatchFixture> change = null, params int[] others)
        {
            MatchFixture match = SpecialKit.Match(m =>
            {
                m.Level.GuardPaths = new[] { Round };
                m.Config.Specials.Guard.maxAlive = 1;
                change?.Invoke(m);
            }, others.Append(0).ToArray());
            match.Place(0, new Vector3(0f, 0f, -40f));
            return match;
        }

        /// <summary>One that stands still at the start of his round and looks along +z.</summary>
        private static int Standing(MatchFixture match, Vector3 position)
        {
            match.Config.Specials.guardStopSeconds = 100000f;
            match.Level.GuardPaths = new[] { new GuardPath { A = position, B = position, C = position } };
            return match.Special(SpecialKind.Guard, position, 0f);
        }

        private static int Whistles(MatchFixture match) => match.Count(GameplayEventType.GuardWhistleStarted);

        private static void UntilHeWhistles(MatchFixture match, float seconds = 5f)
        {
            for (int i = 0; i < seconds * 60 && Whistles(match) == 0; i++) match.Ticks(1);
            Assert.AreEqual(1, Whistles(match));
        }

        [Test]
        public void HeWalksHisRoundThereAndBackAndLooksAroundAtEveryStop()
        {
            MatchFixture match = Match();
            int slot = match.Special(SpecialKind.Guard, Round.A, 90f);
            var stops = new System.Collections.Generic.List<int>();
            Vector3[] points = { Round.A, Round.B, Round.C };
            float fastest = 0f, widest = 0f;
            for (int i = 0; i < 60 * 80; i++)
            {
                Vector3 before = match.Z(slot).Position;
                match.Ticks(1);
                ZombieState zombie = match.Z(slot);
                fastest = Mathf.Max(fastest, HordeData.FlatDistance(before, zombie.Position) * 60f);
                Assert.AreEqual(SpecialPhase.Patrol, match.Sp(slot).Phase);
                Assert.IsTrue(zombie.Mode == ZombieMode.Idle || zombie.Mode == ZombieMode.Wander);
                Assert.AreEqual(-1, zombie.TargetSurvivorId);
                if (zombie.Mode != ZombieMode.Idle) continue;
                int stop = System.Array.FindIndex(points, p => HordeData.FlatDistance(p, zombie.Position) < 0.6f);
                Assert.GreaterOrEqual(stop, 0, "He stops only at the ends of his round.");
                if (stops.Count == 0 || stops[stops.Count - 1] != stop) stops.Add(stop);
                widest = Mathf.Max(widest, Mathf.Abs(Mathf.DeltaAngle(zombie.Yaw, 90f)));
            }
            CollectionAssert.AreEqual(new[] { 0, 1, 2, 1, 0 }, stops.Take(5));
            Assert.AreEqual(1.4f, fastest, 0.05f);
            Assert.Greater(widest, 40f, "The torch goes from side to side.");
            Assert.AreEqual(0, match.Count(GameplayEventType.ZombieAlerted));
        }

        [Test]
        public void HalfASecondInHisLightAndHeBlowsTheWhistleThatBringsTwelve()
        {
            MatchFixture match = Match(m =>
            {
                m.Level.ZombieSpawns = Enumerable.Range(0, 24).Select(i => new ZombieSpawnPoint
                {
                    Position = SurvivorGeometry.Forward(i * 15f, 0f) * 45f, Group = (byte)(i / 4)
                }).ToArray();
                m.Config.Director.initialWanderers = 0;
                m.Config.Director.openingGraceSeconds = 100000f;
            });
            int slot = Standing(match, new Vector3(0f, 0f, -18f));
            match.Place(0, Vector3.zero);
            match.Seconds(0.4f);
            Assert.AreEqual(0, Whistles(match));
            match.Seconds(0.3f);
            GameplayEvent started = match.Last(GameplayEventType.GuardWhistleStarted);
            Assert.AreEqual((slot, 0, 1.5f), (started.TargetId, started.ActorId, started.Value));
            Assert.AreEqual(1, match.Count(GameplayEventType.GuardAlerted));
            Assert.AreEqual((SpecialPhase.Alerted, 0), (match.Sp(slot).Phase, match.Z(slot).TargetSurvivorId));
            Vector3 stood = match.Z(slot).Position;
            match.Seconds(1.2f);
            Assert.AreEqual(0, match.Count(GameplayEventType.GuardWhistleEnded));
            Assert.Less(HordeData.FlatDistance(stood, match.Z(slot).Position), 0.2f, "He needs his breath for the whistle.");
            match.Seconds(0.3f);
            GameplayEvent ended = match.Last(GameplayEventType.GuardWhistleEnded);
            Assert.AreEqual((slot, (byte)0, 12), (ended.TargetId, ended.Param, ended.Amount));
            Assert.AreEqual(SpecialPhase.Active, match.Sp(slot).Phase);
            match.Seconds(4f);
            GameplayEvent horde = match.Last(GameplayEventType.HordeStarted);
            Assert.AreEqual((12, (byte)2), (horde.Amount, horde.Param), "From two sides.");
            Assert.AreEqual(12, match.Log.Count(e => e.Type == GameplayEventType.ZombieSpawned && e.Param == (byte)SpawnKind.Horde));
            Assert.Greater(HordeData.FlatDistance(stood, match.Z(slot).Position), 8f, "Then he comes himself.");
        }

        [TestCase(0f, 0f, 19f, false, true)]
        [TestCase(0f, 0f, 21f, false, false)]
        [TestCase(5f, 0f, 15f, false, true)]
        [TestCase(8f, 0f, 15f, false, false)]
        [TestCase(0f, 0f, -5f, false, false)]
        [TestCase(0f, 0f, -3f, false, true)]
        [TestCase(0f, 0f, 9f, true, true)]
        [TestCase(0f, 0f, 11f, true, false)]
        [TestCase(0f, 0f, -3f, true, false)]
        public void HeSeesWhoeverIsInHisLightOrRightNextToHim(float x, float y, float z, bool crouches, bool seen)
        {
            MatchFixture match = Match();
            Standing(match, Vector3.zero);
            // It stands with its back to him, so no push of theirs moves anybody.
            if (crouches) match.Hold(0, CommandButtons.Crouch);
            match.Seconds(0.5f);
            match.Place(0, new Vector3(x, y, z));
            // Shorter than the first turn of his torch would take.
            match.Seconds(0.9f);
            Assert.AreEqual(seen ? 1 : 0, Whistles(match));
        }

        [Test]
        public void AWallHidesAndSoDoesHoldingOnesBreath()
        {
            MatchFixture match = Match();
            Standing(match, Vector3.zero);
            match.World.Walls.Add(new Bounds(new Vector3(0f, 2f, 5f), new Vector3(20f, 4f, 0.5f)));
            match.Place(0, new Vector3(0f, 0f, 9f));
            match.Seconds(2f);
            Assert.AreEqual(0, Whistles(match));
            match.World.Walls.Clear();
            match.Seconds(0.7f);
            Assert.AreEqual(1, Whistles(match));

            match = CardKit.Field(WeaponId.Rifle, 0);
            match.Give(0, CardId.C06);
            match.Hold(0, CommandButtons.Crouch);
            match.Seconds(2.2f);
            Assert.IsTrue(match.Hand(0).Hidden);
            Standing(match, new Vector3(0f, 0f, -7f));
            match.Seconds(3f);
            Assert.AreEqual(0, Whistles(match));
        }

        [TestCase(1.4f, true)]
        [TestCase(1.6f, false)]
        public void AVoiceIsEnoughEvenBehindHisBack(float share, bool heard)
        {
            MatchFixture match = Match();
            const byte Loud = 200;
            Standing(match, Vector3.zero);
            float radius = CardRules.VoiceRadius(match.Sim, 0, VoiceScale.Step(match.Config.Survivor, Loud));
            match.Place(0, new Vector3(0f, 0f, -radius * share));
            match.Brains[0].Command.Voice = Loud;
            match.Seconds(1f);
            Assert.AreEqual(heard ? 1 : 0, Whistles(match));
        }

        [Test]
        public void AShotOnlyMakesHimLookAndThenHeWalksOnForAWhile()
        {
            MatchFixture match = Match(m => m.Config.Weapons[(int)WeaponId.Rifle].magazineSize = 1000);
            int slot = Standing(match, Vector3.zero);
            match.Sim.Context.Survivors[0].Primary.Magazine = 1000;
            match.Place(0, new Vector3(0f, 0f, -30f));
            match.Brains[0].Command.Yaw = 90f;
            match.Hold(0, CommandButtons.Fire);
            match.Seconds(1f);
            Assert.AreEqual(180f, match.Z(slot).Yaw, 3f);
            Assert.AreEqual(0, Whistles(match));
            match.Seconds(4f);
            Assert.AreNotEqual(180f, match.Z(slot).Yaw, "He has a round to walk.");
            match.Seconds(4f);
            Assert.AreEqual(180f, match.Z(slot).Yaw, 3f);
            Assert.AreEqual((0, SpecialPhase.Patrol), (Whistles(match), match.Sp(slot).Phase));
        }

        [Test]
        public void GT01_APushAlwaysCutsTheWhistle()
        {
            for (int tick = 1; tick < 90; tick += 4)
            {
                MatchFixture match = Match();
                int slot = Standing(match, new Vector3(0f, 0f, -1.4f));
                match.Place(0, Vector3.zero);
                UntilHeWhistles(match);
                match.Ticks(tick);
                match.Push(0, slot);
                match.Seconds(2f);
                GameplayEvent ended = match.Last(GameplayEventType.GuardWhistleEnded);
                Assert.AreEqual((1, (byte)1, 0), (match.Count(GameplayEventType.GuardWhistleEnded), ended.Param, ended.Amount), "After " + tick + " steps.");
                Assert.AreEqual(0, match.Count(GameplayEventType.HordeStarted));
                Assert.AreEqual(SpecialPhase.Active, match.Sp(slot).Phase);
            }
        }

        [TestCase(HitZone.Head, 5, true)]
        [TestCase(HitZone.Body, 60, true)]
        [TestCase(HitZone.Body, 20, false)]
        public void SoDoesAnyHitThatMakesHimStagger(HitZone zone, int amount, bool cuts)
        {
            MatchFixture match = Match();
            int slot = Standing(match, Vector3.zero);
            match.Place(0, new Vector3(0f, 0f, 10f));
            UntilHeWhistles(match);
            match.Ticks(20);
            match.Shoot(0, slot, zone, amount);
            match.Seconds(1.6f);
            Assert.AreEqual(cuts ? 1 : 0, match.Last(GameplayEventType.GuardWhistleEnded).Param);
        }

        [Test]
        public void GT01_NoSecondWhistleWithinTwentyFiveSeconds([Values(true, false)] bool cut)
        {
            MatchFixture match = Match(m =>
            {
                m.Config.Specials.Guard.health = 1000000;
                m.Config.Survivor.maxHealth = 1000000;
            });
            match.Sim.Context.Survivors[0].Health = 1000000;
            int slot = Standing(match, new Vector3(0f, 0f, -1.4f));
            match.Place(0, Vector3.zero);
            UntilHeWhistles(match);
            float first = match.Sim.Match.Elapsed;
            if (cut) match.Push(0, slot);
            while (match.Sim.Match.Elapsed < first + 24.9f)
            {
                match.Ticks(1);
                Assert.AreEqual(1, Whistles(match));
            }
            match.Seconds(3f);
            Assert.AreEqual(2, Whistles(match), "He still chases somebody and has breath again.");
        }

        [Test]
        public void WhoeverHurtsHimOnHisRoundIsFoundOut([Values(true, false)] bool push)
        {
            MatchFixture match = Match(null, 1);
            int slot = Standing(match, Vector3.zero);
            match.Place(0, new Vector3(0f, 0f, 30f));
            match.Place(1, new Vector3(0f, 0f, push ? -1.4f : -30f));
            match.Hold(1, CommandButtons.Crouch);
            if (push)
            {
                match.LookAt(1, Vector3.zero);
                match.Hold(1, CommandButtons.Crouch | CommandButtons.Shove);
                match.Ticks(1);
                match.Hold(1, CommandButtons.Crouch);
            }
            else match.Shoot(1, slot, HitZone.Body, 20);
            match.Seconds(1.2f);
            Assert.AreEqual((1, 1), (Whistles(match), match.Last(GameplayEventType.GuardAlerted).ActorId));
        }

        [Test]
        public void WhenEverybodyIsGoneHeGoesBackToHisRound()
        {
            MatchFixture match = Match(m => m.Config.Specials.guardStopSeconds = 1f);
            int slot = match.Special(SpecialKind.Guard, Round.A, 180f);
            match.Place(0, new Vector3(0f, 0f, 5f));
            UntilHeWhistles(match);
            match.Seconds(3f);
            Assert.AreEqual(SpecialPhase.Active, match.Sp(slot).Phase);
            match.Place(0, new Vector3(0f, 0f, -60f));
            match.Seconds(20f);
            Assert.AreEqual(SpecialPhase.Patrol, match.Sp(slot).Phase);
            bool[] seen = new bool[3];
            for (int i = 0; i < 60 * 40; i++)
            {
                match.Ticks(1);
                for (int stop = 0; stop < 3; stop++) seen[stop] |= HordeData.FlatDistance(match.Z(slot).Position, stop == 0 ? Round.A : stop == 1 ? Round.B : Round.C) < 0.6f;
            }
            CollectionAssert.AreEqual(new[] { true, true, true }, seen);
            Assert.AreEqual(1, Whistles(match));
        }

        [Test]
        public void ABurstOfNoiseOnlyHoldsHimUp()
        {
            MatchFixture match = Match(m => m.Config.Specials.guardStopSeconds = 0.5f);
            int slot = match.Special(SpecialKind.Guard, Round.A, 90f);
            match.Seconds(3f);
            match.RealHorde.StunAround(match.Z(slot).Position, 5f, 2f);
            match.Seconds(1f);
            Assert.AreEqual(ZombieMode.Stagger, match.Z(slot).Mode);
            float nearest = float.MaxValue;
            for (int i = 0; i < 60 * 12; i++)
            {
                match.Ticks(1);
                nearest = Mathf.Min(nearest, HordeData.FlatDistance(match.Z(slot).Position, Round.B));
            }
            Assert.AreEqual((SpecialPhase.Patrol, 0), (match.Sp(slot).Phase, Whistles(match)));
            Assert.Less(nearest, 0.6f, "He goes on to where he was going.");
        }

        [Test]
        public void DeadBeforeHeCouldCallIsTheRightWay([Values(true, false)] bool inTime)
        {
            MatchFixture match = Match();
            int slot = Standing(match, Vector3.zero);
            match.Place(0, new Vector3(0f, 0f, 10f));
            UntilHeWhistles(match);
            match.Seconds(inTime ? 1f : 2f);
            Assert.AreEqual(DamageResult.Killed, match.Shoot(0, slot, HitZone.Body, 100000));
            match.Ticks(1);
            Assert.AreEqual(inTime ? 1 : 0, match.Last(GameplayEventType.SpecialKilled).Param2);
            match.Seconds(2f);
            Assert.AreEqual(inTime ? 0 : 1, match.Count(GameplayEventType.GuardWhistleEnded));
        }

        [Test]
        public void C04_OnHisRoundHeHasNotSeenAnybodyYet()
        {
            MatchFixture match = Match();
            int slot = Standing(match, Vector3.zero);
            match.Seconds(1f);
            Assert.IsTrue(CardRules.IsUnaware(match.Z(slot)));
            match.Place(0, new Vector3(0f, 0f, 10f));
            UntilHeWhistles(match);
            Assert.IsFalse(CardRules.IsUnaware(match.Z(slot)));
        }

        /// <summary>Beside his round. The horde comes out of it too.</summary>
        private static readonly Vector3 Alcove = new Vector3(30f, 0f, 40f);

        /// <summary>Where the guards of a match are half a second after its start, with walls in front of some of the places.</summary>
        private static MatchFixture Begin(int maxAlive, out int[] slots, params Vector3[] hidden)
        {
            MatchFixture match = DirectorTests.Arena(walls: false, before: f =>
            {
                f.Level.GuardPaths = new[] { Round };
                f.Level.ZombieSpawns = f.Level.ZombieSpawns.Append(new ZombieSpawnPoint { Group = 6, Position = Alcove }).ToArray();
                f.Config.Specials.Guard.maxAlive = maxAlive;
                f.Config.Specials.nights = new[] { new SpecialNight { guards = 1 } };
                foreach (Vector3 stop in hidden) f.World.Walls.Add(new Bounds(stop + new Vector3(0f, 2f, -2f), new Vector3(6f, 4f, 1f)));
            });
            match.Seconds(0.5f);
            slots = Enumerable.Range(0, match.Sim.Specials.Capacity).Where(i => match.Sim.Specials.Get(i).Kind == SpecialKind.Guard)
                .Select(i => (int)match.Sim.Specials.Get(i).Slot).ToArray();
            return match;
        }

        [TestCase(1, 1)]
        [TestCase(0, 0)]
        public void TheSeedPutsHimOnARoundOfTheLevel(int maxAlive, int guards)
        {
            MatchFixture match = Begin(maxAlive, out int[] slots);
            Assert.AreEqual((guards, guards), (match.Sim.Context.Layout.LiveGuards.Length, slots.Length));
        }

        /// <summary>The team stands at z = 0, so C is the farthest of his stops and A and B are equally near.</summary>
        [Test]
        public void HeBeginsWhereNobodyInTheTeamCanSeeHim()
        {
            void BeginsAt(Vector3 stop, Vector3 next, params Vector3[] hidden)
            {
                MatchFixture match = Begin(1, out int[] slots, hidden);
                ZombieState guard = match.Z(slots.Single());
                Assert.Less(HordeData.FlatDistance(guard.Position, stop), 0.5f);
                Assert.Less(Vector3.Angle(SurvivorGeometry.Forward(guard.Yaw, 0f), next - stop), 51f, "He looks around where he is going to walk.");
            }
            BeginsAt(Round.C, Round.B);
            BeginsAt(Round.C, Round.B, Round.A, Round.B, Round.C);
            BeginsAt(Round.A, Round.B, Round.A);
            BeginsAt(Round.B, Round.C, Round.B);

            // All of his round lies open.
            MatchFixture open = Begin(1, out int[] his, Alcove);
            Assert.Less(HordeData.FlatDistance(open.Z(his.Single()).Position, Alcove), 1.5f);
            open.Seconds(3f);
            Assert.Less(HordeData.FlatDistance(open.Z(his[0]).Position, Round.C), HordeData.FlatDistance(Alcove, Round.C) - 1.5f, "He goes to his round at once.");

            MatchFixture walk = Begin(1, out int[] one);
            walk.Seconds(walk.Config.Specials.guardStopSeconds + 2f);
            Assert.Less(HordeData.FlatDistance(walk.Z(one[0]).Position, Round.B), HordeData.FlatDistance(Round.C, Round.B) - 1f, "From there he walks his round.");
        }
    }
}
