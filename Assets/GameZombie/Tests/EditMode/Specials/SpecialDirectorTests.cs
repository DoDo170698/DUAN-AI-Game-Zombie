using System.Collections.Generic;
using System.Linq;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;

namespace GameZombie.Tests
{
    /// <summary>Which special zombies come, and when. The team stands still among alcoves that zombies come out of.</summary>
    public class SpecialDirectorTests
    {
        /// <summary>The director of the specials on its own, so that the test decides what the match is going through.</summary>
        private sealed class Stage
        {
            public readonly MatchFixture Match = DirectorTests.Arena(before: f => f.Config.Roguelite.enabled = false);
            public readonly SpecialDirector Director;
            public readonly SpawnQueue Queue;
            public readonly List<(SpecialKind Kind, float At)> Came = new List<(SpecialKind, float)>();
            public PacingPhase Phase = PacingPhase.BuildUp;
            /// <summary>Only what the director is told. The match itself never gets that far.</summary>
            private MatchPhase _match = MatchPhase.Advancing;
            /// <summary>Otherwise every special is gone as soon as it has come.</summary>
            public bool Stay;

            public Stage(int helmets, int speakers, ulong seed = 1, SpecialNight others = null)
            {
                others ??= new SpecialNight();
                others.helmets = helmets;
                others.speakers = speakers;
                Match.Config.Specials.nights = new[] { others };
                Match.Config.Director.initialWanderers = 0;
                Match.Config.Director.openingGraceSeconds = 100000f;
                SimContext context = Match.Sim.Context;
                context.Match.Seed = seed;
                Queue = new SpawnQueue(context, Match.Sim, new SpawnResolver(context));
                Director = new SpecialDirector(context, Match.Sim, Queue, new SpawnResolver(context));
            }

            public float Now => Match.Sim.Match.Elapsed;

            public void Seconds(float seconds)
            {
                for (int i = Mathf.RoundToInt(seconds * SimTime.TicksPerSecond); i > 0; i--)
                {
                    Match.Ticks(1);
                    Assert.AreEqual(MatchPhase.Advancing, Match.Sim.Match.Phase);
                    Match.Sim.Context.Match.Phase = _match;
                    Director.Tick(Phase, SimTime.TickSeconds);
                    Match.Sim.Context.Match.Phase = MatchPhase.Advancing;
                    foreach (GameplayEvent e in Match.Sim.Events)
                    {
                        if (e.Type != GameplayEventType.SpecialSpawned) continue;
                        Came.Add(((SpecialKind)e.Param, Now));
                        if (!Stay) Match.RealHorde.Despawn(Match.Handle(e.TargetId));
                    }
                }
            }

            public void Pass(PacingPhase phase, float seconds)
            {
                Phase = phase;
                Seconds(seconds);
            }

            public void Stand(MatchPhase phase)
            {
                _match = phase;
                Phase = PacingPhase.Holdout;
            }

            public int Count(SpecialKind kind) => Came.Count(c => c.Kind == kind);
        }

        [Test]
        public void TheNightIsThePlanOfTheSeedAndNeverCostsMoreThanTenPoints()
        {
            var config = new MatchConfig();
            for (ulong seed = 0; seed < 200; seed++)
            {
                SpecialPlan plan = SpecialPlan.Choose(seed, config);
                Assert.LessOrEqual(plan.Helmets + 3 * plan.Speakers + 3 * plan.Mannequins + 3 * plan.Cables + 4 * plan.Porters, 10);
                Assert.LessOrEqual(plan.Cables + plan.Porters, 1);
                Assert.LessOrEqual(plan.Mannequins, config.Specials.Mannequin.maxAlive);
                if (seed >= 20) continue;
                var stage = new Stage(plan.Helmets, plan.Speakers, seed);
                Assert.AreEqual(plan.Helmets, stage.Director.Waiting.Count(k => k == SpecialKind.Helmet));
                Assert.AreEqual(plan.Speakers, stage.Director.Waiting.Count(k => k == SpecialKind.Speaker));
                if (plan.Helmets > 0 && plan.Speakers > 0) Assert.AreNotEqual(stage.Director.Waiting[0], stage.Director.Waiting[1], "Every kind shows itself on the way.");
                CollectionAssert.AreEqual(stage.Director.Waiting, new Stage(plan.Helmets, plan.Speakers, seed).Director.Waiting);
            }
            Assert.AreEqual(2, Enumerable.Range(1, 20).Select(seed => new Stage(1, 1, (ulong)seed).Director.Waiting[0]).Distinct().Count(), "Either may be the first.");
        }

        [Test]
        public void TheFirstOfAKindComesInAQuietMomentAndHasTheStreetForItself([Values(PacingPhase.BuildUp, PacingPhase.Rest)] PacingPhase quiet)
        {
            var stage = new Stage(1, 1);
            stage.Pass(PacingPhase.Opening, 40f);
            stage.Pass(PacingPhase.Peak, 40f);
            Assert.IsEmpty(stage.Came);
            Assert.AreEqual(0u, stage.Queue.HoldHordeUntil);

            float start = stage.Now;
            stage.Pass(quiet, 14f);
            (SpecialKind first, float at) = stage.Came.Single();
            Assert.AreEqual(12f, at - start, 0.5f);
            Assert.AreEqual(at + 20f, SimTime.ToSeconds(stage.Queue.HoldHordeUntil), 0.05f);
            stage.Pass(quiet, 45f);
            Assert.AreEqual(2, stage.Came.Count);
            Assert.AreNotEqual(first, stage.Came[1].Kind);
            Assert.GreaterOrEqual(stage.Came[1].At - at, 25f);
            Assert.AreEqual(stage.Came[1].At + 20f, SimTime.ToSeconds(stage.Queue.HoldHordeUntil), 0.05f);
            stage.Pass(PacingPhase.BuildUp, 60f);
            Assert.AreEqual(2, stage.Came.Count);
        }

        [Test]
        public void ARestStaysOneOnceTheTeamKnowsTheKind()
        {
            var stage = new Stage(4, 0);
            stage.Pass(PacingPhase.Rest, 14f);
            Assert.AreEqual(1, stage.Came.Count);
            stage.Pass(PacingPhase.Rest, 120f);
            Assert.AreEqual(1, stage.Came.Count);
            stage.Pass(PacingPhase.BuildUp, 46f);
            Assert.AreEqual(2, stage.Came.Count);
        }

        [Test]
        public void TheFirstOfAKindWaitsUntilFewAreAfterTheTeam()
        {
            var stage = new Stage(3, 0);
            stage.Match.Sim.Context.Debug.Invulnerable = true;
            int[] slots = Enumerable.Range(0, 7).Select(i => stage.Match.Spawn(new Vector3(i * 3f, 0f, 6f), 4.4f, 180f)).ToArray();
            stage.Seconds(30f);
            Assert.AreEqual(7, slots.Count(s => stage.Match.Z(s).TargetSurvivorId >= 0));
            Assert.IsEmpty(stage.Came);
            stage.Match.RealHorde.Despawn(stage.Match.Handle(slots[0]));
            stage.Seconds(1f);
            Assert.AreEqual(1, stage.Came.Count);

            for (int i = 0; i < 6; i++) stage.Match.Spawn(new Vector3(i * 3f, 0f, 7f), 4.4f, 180f);
            stage.Seconds(46f);
            Assert.AreEqual(2, stage.Came.Count, "Everybody knows that kind by now.");
        }

        [Test]
        public void WhatIsOrderedMeanwhileComesAfterwards()
        {
            var stage = new Stage(1, 0);
            stage.Seconds(13f);
            Assert.AreEqual(1, stage.Came.Count);
            stage.Queue.Add(new SpawnOrder { Kind = SpawnKind.Group, Count = 4, Directions = 1 });
            void Run(float seconds)
            {
                for (int i = 0; i < seconds * SimTime.TicksPerSecond; i++)
                {
                    stage.Seconds(SimTime.TickSeconds);
                    stage.Queue.Tick(SimTime.TickSeconds);
                }
            }
            Run(18f);
            Assert.AreEqual(4, stage.Queue.PendingCount);
            Run(4f);
            Assert.AreEqual(0, stage.Queue.PendingCount);
            Assert.AreEqual(4, stage.Match.RealHorde.AliveCount);
        }

        [Test]
        public void ASpeakerSparesATeamInTroubleButAHelmetDoesNot()
        {
            var stage = new Stage(0, 1);
            stage.Match.Down(4);
            stage.Match.Down(5);
            stage.Seconds(25f);
            Assert.IsEmpty(stage.Came, "Two are down.");
            foreach (int id in new[] { 4, 5 })
            {
                stage.Match.Sim.Context.Survivors[id].Life = LifeState.Healthy;
                stage.Match.Sim.Context.Survivors[id].Health = 100;
            }
            stage.Match.Down(3);
            float down = stage.Now;
            stage.Seconds(17f);
            Assert.AreEqual(15f, stage.Came.Count == 1 ? stage.Came[0].At - down : -1f, 0.5f, "One is down, which only counts for a while.");

            stage = new Stage(1, 0);
            stage.Match.Down(4);
            stage.Match.Down(5);
            stage.Seconds(14f);
            Assert.AreEqual(1, stage.Came.Count);
        }

        [Test]
        public void TheRestIsKeptForTheLastStandAndOnlyWhatTheTeamHasMet()
        {
            var stage = new Stage(4, 2);
            stage.Seconds(400f);
            Assert.AreEqual((2, 1), (stage.Count(SpecialKind.Helmet), stage.Count(SpecialKind.Speaker)));
            Assert.AreEqual(3, stage.Director.KeptForTheStand);
            stage.Stand(MatchPhase.Holdout);
            stage.Seconds(150f);
            Assert.AreEqual((4, 2), (stage.Count(SpecialKind.Helmet), stage.Count(SpecialKind.Speaker)));

            stage = new Stage(4, 2);
            stage.Stand(MatchPhase.Holdout);
            stage.Seconds(150f);
            Assert.IsEmpty(stage.Came, "The last stand is no place to learn something new.");

            stage = new Stage(4, 2);
            stage.Seconds(400f);
            stage.Stand(MatchPhase.Boarding);
            stage.Seconds(60f);
            Assert.AreEqual(3, stage.Came.Count, "Who runs for the lorry has enough to do.");
        }

        /// <summary>Whatever has come stays, and stands still where it has come out.</summary>
        private static Stage Standing(SpecialNight night, ulong seed)
        {
            var stage = new Stage(0, 0, seed, night) { Stay = true };
            stage.Match.Sim.Context.Debug.Invulnerable = true;
            stage.Match.Config.Specials.Cable.chaseSpeed = stage.Match.Config.Specials.Porter.chaseSpeed = 0.001f;
            stage.Match.Config.Zombie.stuckRemoveSeconds = 100000f;
            return stage;
        }

        /// <summary>Where there is no room to step aside, one of the two waits for the death of the other.</summary>
        [Test]
        public void ACableAndAPorterNeverShareANarrowStreet()
        {
            var firsts = new HashSet<SpecialKind>();
            for (ulong seed = 1; seed <= 8; seed++)
            {
                Stage stage = Standing(new SpecialNight { cables = 1, porters = 1 }, seed);
                stage.Seconds(120f);
                firsts.Add(stage.Came.Single().Kind);
                stage.Match.RealHorde.Despawn(stage.Match.Handle(stage.Match.Sim.Specials.Get(0).Slot));
                stage.Seconds(2f);
                CollectionAssert.AreEquivalent(new[] { SpecialKind.Cable, SpecialKind.Porter }, stage.Came.Select(c => c.Kind));
            }
            Assert.AreEqual(2, firsts.Count, "Either may be the first.");
        }

        [Test]
        public void OfTheNewKindsOnlyOneIsAliveAtATime([Values(SpecialKind.Cable, SpecialKind.Porter)] SpecialKind kind)
        {
            Stage stage = Standing(kind == SpecialKind.Cable ? new SpecialNight { cables = 2 } : new SpecialNight { porters = 2 }, 3);
            stage.Seconds(60f);
            stage.Stand(MatchPhase.Holdout);
            stage.Seconds(60f);
            Assert.AreEqual(1, stage.Count(kind));
            stage.Match.RealHorde.Despawn(stage.Match.Handle(stage.Match.Sim.Specials.Get(0).Slot));
            stage.Seconds(2f);
            Assert.AreEqual(2, stage.Count(kind));
        }

        [Test]
        public void ASecondSpeakerWaitsUntilTheFirstIsGone()
        {
            var stage = new Stage(0, 2) { Stay = true };
            stage.Match.Sim.Context.Debug.Invulnerable = true;
            stage.Seconds(60f);
            stage.Stand(MatchPhase.Holdout);
            stage.Seconds(60f);
            Assert.AreEqual(1, stage.Came.Count);
            stage.Match.RealHorde.Despawn(stage.Match.Handle(stage.Match.Sim.Specials.Get(0).Slot));
            stage.Seconds(2f);
            Assert.AreEqual(2, stage.Came.Count);
        }

        /// <summary>The whole match this time: the mannequins of the layout, passed by a team that looks the other way.</summary>
        [Test]
        public void MannequinsStandInTheMarketFromTheStartAndComeOneAfterTheOther()
        {
            MatchFixture m = DirectorTests.Arena(before: f =>
            {
                f.Config.Roguelite.enabled = true;
                f.Config.Specials.nights = new[] { new SpecialNight { mannequins = 2 } };
                f.Level.MannequinSpots = Enumerable.Range(0, 6).Select(i => new MannequinSpot { Position = new Vector3(i * 5f, 0f, -4f), Yaw = i * 30f }).ToArray();
                // The team is there already.
                f.Config.Director.spawnMinDistance = 1f;
            });
            m.Config.Director.initialWanderers = 0;
            m.Config.Director.difficultyCurve = new[] { new DifficultyPoint(0f, 0f, 1f, 30f, 1f) };
            m.Sim.Context.Debug.Invulnerable = true;
            m.Ticks(2);
            byte[] live = m.Sim.Context.Layout.LiveMannequins;
            Assert.AreEqual(2, live.Length);
            for (int i = 0; i < 2; i++)
            {
                Assert.AreEqual((SpecialKind.Mannequin, SpecialPhase.Dormant), (m.Sim.Specials.Get(i).Kind, m.Sim.Specials.Get(i).Phase));
                ZombieState zombie = m.Z(m.Sim.Specials.Get(i).Slot);
                Assert.AreEqual((m.Level.MannequinSpots[live[i]].Position, m.Level.MannequinSpots[live[i]].Yaw), (zombie.Position, zombie.Yaw));
            }
            m.Seconds(24f);
            Assert.AreEqual(0, m.Count(GameplayEventType.SpecialRevealed), "Nothing happens while the match opens.");
            m.Seconds(3f);
            Assert.AreEqual(1, m.Count(GameplayEventType.SpecialRevealed), "One, and the other keeps still.");
            Assert.AreEqual(m.Last(GameplayEventType.SpecialRevealed).Tick + 1200f, m.Sim.PacingSystem.Queue.HoldHordeUntil, 2f);
            m.Seconds(17f);
            Assert.AreEqual(1, m.Count(GameplayEventType.SpecialRevealed));
            m.Seconds(3f);
            Assert.AreEqual(2, m.Count(GameplayEventType.SpecialRevealed));
        }

        [Test]
        public void MannequinsKeepStillWhileTheTeamRestsOrIsInTrouble()
        {
            MatchFixture Passed(System.Action<MatchFixture> change)
            {
                MatchFixture m = DirectorTests.Arena(before: f =>
                {
                    f.Config.Roguelite.enabled = true;
                    f.Config.Specials.nights = new[] { new SpecialNight { mannequins = 2 } };
                    f.Level.MannequinSpots = new[] { new MannequinSpot { Position = new Vector3(-5f, 0f, -4f) }, new MannequinSpot { Position = new Vector3(5f, 0f, -4f) } };
                    f.Config.Director.spawnMinDistance = 1f;
                });
                m.Config.Director.initialWanderers = 0;
                m.Config.Director.openingGraceSeconds = 1f;
                m.Config.Director.difficultyCurve = new[] { new DifficultyPoint(0f, 0f, 1f, 30f, 1f) };
                change(m);
                return m;
            }

            MatchFixture match = Passed(m => { });
            match.Seconds(3f);
            Assert.AreEqual(1, match.Count(GameplayEventType.SpecialRevealed));

            match = Passed(m => m.Config.Director.buildUpMaxSeconds = m.Config.Director.peakMaxSeconds = 0.4f);
            match.Config.Director.restMaxSeconds = match.Config.Director.restMinSeconds = 60f;
            match.Place(0, new Vector3(0f, 0f, 20f));
            match.Seconds(4f);
            Assert.AreEqual(PacingPhase.Rest, match.Sim.Pacing);
            match.Place(0, Vector3.zero);
            match.Sim.Context.Debug.Invulnerable = true;
            match.Seconds(40f);
            Assert.AreEqual(PacingPhase.Rest, match.Sim.Pacing);
            Assert.AreEqual(1, match.Count(GameplayEventType.SpecialRevealed), "No second one during a rest.");

            match = Passed(m => { });
            match.Down(4);
            match.Down(5);
            match.Seconds(14f);
            Assert.AreEqual(0, match.Count(GameplayEventType.SpecialRevealed), "Not while two are down.");
        }
    }
}
