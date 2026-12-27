using System.Collections.Generic;
using System.Linq;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;

namespace GameZombie.Tests
{
    /// <summary>The rules of Bầu Sô: when he comes, whom he hears, what a circle does to him, and how he is beaten (BT-01 to BT-05).</summary>
    public class BossFightTests
    {
        private const float Step = 1.5f / 60f;
        private static readonly Vector3 InFirst = new Vector3(-15f, 0f, 60f), Far = new Vector3(0f, 0f, 120f);

        // When he comes ----------------------------------------------------------------------------------------------------

        [Test]
        public void HeOnlyComesWithBothKeysAndWhereThereAreCircles()
        {
            Assert.IsNotNull(new BossStage(Far).Boss);
            Assert.IsNull(new BossStage(Far, change: m => m.Config.Boss.enabled = false).Boss);
            Assert.IsNull(new BossStage(Far, change: m => m.Config.Roguelite.enabled = false).Boss);
            Assert.IsNull(new BossStage(Far, change: m => m.Level.Circles = new CircleDef[0]).Boss);
            Assert.IsFalse(new MatchConfig().Boss.enabled, "Off until the lead switches him on.");
        }

        [Test]
        public void HeDrivesInAfterTheCallAndTheStandHasNoClock()
        {
            var stage = new BossStage(Far);
            stage.Call();
            stage.M.Seconds(stage.Config.arrivalDelaySeconds - 0.1f);
            Assert.AreEqual(BossAct.None, stage.State.Act);
            stage.M.Seconds(0.2f);
            Assert.AreEqual((BossAct.Arriving, 1), (stage.State.Act, (int)stage.State.Stage));
            Assert.AreEqual(1, stage.M.Count(GameplayEventType.BossArrived));
            Vector3 entrance = stage.Feet;
            stage.M.Seconds(stage.Config.arrivalSeconds - 0.3f);
            Assert.AreEqual(entrance, stage.Feet, "He turns the music up before he moves.");
            stage.WaitFor(BossAct.Roaming, 1f);
            stage.M.Seconds(stage.M.Config.Rescue.holdoutMax + 60f);
            Assert.AreEqual(MatchPhase.Holdout, stage.M.Sim.Match.Phase);
        }

        [Test]
        public void HeComesAfterThoseWhoWereLeftBehind()
        {
            var stage = new BossStage(Far, change: m =>
            {
                m.Config.Boss.wayZombies = 50;
                m.Config.Director.leftBehindWave = 24;
                m.Config.Director.leftBehindWaveSeconds = 20f;
            });
            stage.Call();
            GameplayEvent call = stage.M.Last(GameplayEventType.RescueCalled);
            Assert.AreEqual((2, 40f), (call.Amount, call.Value));
            Assert.AreEqual(40f, stage.M.Sim.Match.PhaseTimeLeft, 0.05f, "The screen can show when he comes.");
            stage.M.Seconds(40f + stage.Config.arrivalDelaySeconds - 0.1f);
            Assert.AreEqual((BossAct.None, MatchPhase.Holdout), (stage.State.Act, stage.M.Sim.Match.Phase));
            stage.M.Seconds(0.2f);
            Assert.AreEqual(BossAct.Arriving, stage.State.Act);
        }

        [Test]
        public void TheBusComesSevenSecondsAfterHeIsDead()
        {
            var stage = Beaten(out _);
            Assert.AreEqual(1, stage.M.Count(GameplayEventType.BossKilled));
            Assert.AreEqual(BossAct.Dying, stage.State.Act);
            stage.M.Seconds(stage.Config.rescueDelaySeconds - 0.2f);
            Assert.AreEqual(MatchPhase.Holdout, stage.M.Sim.Match.Phase);
            stage.M.Seconds(0.3f);
            Assert.AreEqual(MatchPhase.Boarding, stage.M.Sim.Match.Phase);
            Assert.AreEqual(1, stage.M.Count(GameplayEventType.RescueArrived));
            stage.M.Seconds(60f);
            Assert.AreEqual((MatchPhase.Ended, MatchResult.Won), (stage.M.Sim.Match.Phase, stage.M.Sim.Match.Result));
        }

        /// <summary>The stand must not wait for a boss who is not there any more.</summary>
        [Test]
        public void WhoeverTakesHimOutOfTheMatchHasBeatenHim()
        {
            var stage = BossStage.WithHim(Far);
            stage.M.RealHorde.Despawn(stage.M.Handle(stage.State.Slot));
            stage.M.Seconds(stage.Config.rescueDelaySeconds + 0.2f);
            Assert.AreEqual(1, stage.M.Count(GameplayEventType.BossKilled));
            Assert.AreEqual(MatchPhase.Boarding, stage.M.Sim.Match.Phase);
        }

        // Whom he hears ----------------------------------------------------------------------------------------------------

        /// <summary>He stands at the far end, survivors 1 and 2 are equally far away from him.</summary>
        private static BossStage Listening()
        {
            var stage = BossStage.WithHim(Far, change: m => m.Config.Boss.speed = new[] { 0.01f, 0.01f, 0.01f });
            stage.M.Place(1, new Vector3(-20f, 0f, 100f));
            stage.M.Place(2, new Vector3(20f, 0f, 100f));
            return stage;
        }

        private static int LouderAfter(BossStage stage, params (int Id, float Radius, NoiseKind Kind)[] sounds)
        {
            foreach ((int id, float radius, NoiseKind kind) in sounds) stage.Sound(id, radius, kind);
            stage.M.Ticks(1);
            return stage.State.LouderId;
        }

        [Test]
        public void AWhistleIsLouderThanARifleAtTheSameDistance()
        {
            var stage = Listening();
            float shout = CardRules.VoiceRadius(stage.M.Sim, 2, VoiceLoudness.Shout), shot = stage.M.Config.Weapons[(int)WeaponId.Rifle].noiseRadius;
            Assert.AreEqual(2, LouderAfter(stage, (1, shot, NoiseKind.Gunshot), (2, shout, NoiseKind.Voice)));
            // Twenty shots are not louder than one.
            for (int i = 0; i < 20; i++) Assert.AreEqual(2, LouderAfter(stage, (1, shot, NoiseKind.Gunshot)));
            stage.M.Seconds(stage.Config.hearingWindowSeconds);
            Assert.AreEqual(1, LouderAfter(stage, (1, shot, NoiseKind.Gunshot)), "The whistle is forgotten.");
        }

        [Test]
        public void SomebodyElseHasToBeClearlyLouder()
        {
            var stage = Listening();
            Assert.AreEqual(1, LouderAfter(stage, (1, 20f, NoiseKind.Voice)));
            Assert.AreEqual(1, LouderAfter(stage, (2, 23f, NoiseKind.Voice)));
            Assert.AreEqual(2, LouderAfter(stage, (2, 25f, NoiseKind.Voice)));
        }

        [Test]
        public void NobodyOnTheGroundDrawsHim()
        {
            var stage = BossStage.WithHim(Far, unhurt: false);
            stage.M.Place(1, new Vector3(-20f, 0f, 100f));
            stage.M.Place(2, new Vector3(20f, 0f, 100f));
            Assert.AreEqual(1, LouderAfter(stage, (1, 25f, NoiseKind.Voice), (2, 15f, NoiseKind.Voice)));
            stage.M.Down(1);
            stage.M.Ticks(1);
            Assert.AreEqual(2, stage.State.LouderId);
        }

        [Test]
        public void WhenAllAreSilentHeGoesForTheNearest()
        {
            var stage = Listening();
            stage.M.Place(3, new Vector3(0f, 0f, 95f));
            Assert.AreEqual(1, LouderAfter(stage, (1, 25f, NoiseKind.Voice)));
            stage.M.Seconds(stage.Config.silenceSeconds - 0.2f);
            Assert.AreEqual(1, stage.State.LouderId, "He keeps to the last one he heard for a while.");
            stage.M.Seconds(0.4f);
            Assert.AreEqual(3, stage.State.LouderId);
        }

        // The circles ------------------------------------------------------------------------------------------------------

        [Test]
        public void AllCirclesHangOnOneFuseAndTheOneThatWasUsedRestsLonger()
        {
            var stage = BossStage.WithHim(Far);
            BossConfig config = stage.Config;
            Assert.IsTrue(stage.Boss.ThrowSwitch(0, 1));
            Assert.AreEqual((CircleMode.Powered, config.circlePoweredSeconds), (stage.Circle(0).Mode, stage.Circle(0).Left));
            for (int other = 1; other < 3; other++)
            {
                Assert.IsFalse(stage.Boss.ThrowSwitch(other, 1));
                Assert.AreEqual(CircleMode.Cooling, stage.Circle(other).Mode);
                Assert.AreEqual(config.circlePoweredSeconds + config.circleCooldownSeconds, stage.Circle(other).Left, Step);
            }
            stage.M.Seconds(config.circlePoweredSeconds + config.circleCooldownSeconds - 0.1f);
            Assert.AreEqual((CircleMode.Cooling, CircleMode.Cooling), (stage.Circle(1).Mode, stage.Circle(2).Mode));
            stage.M.Seconds(0.2f);
            Assert.AreEqual((CircleMode.Ready, CircleMode.Ready), (stage.Circle(1).Mode, stage.Circle(2).Mode));
            Assert.AreEqual(config.circleRestSeconds, stage.Circle(0).Left, 0.2f);
            stage.M.Seconds(config.circleRestSeconds);
            Assert.AreEqual(CircleMode.Ready, stage.Circle(0).Mode);
            Assert.AreEqual(1, stage.M.Count(GameplayEventType.SwitchThrown) + stage.M.Sim.Events.Count(e => e.Type == GameplayEventType.SwitchThrown));
        }

        [Test]
        public void OnePressShortsHimOnce()
        {
            var stage = BossStage.WithHim(InFirst);
            KeepAt(stage, 1, InFirst);
            stage.Short(0);
            Assert.AreEqual(1, stage.M.Last(GameplayEventType.BossShorted).ActorId, "It is the work of the one at the switch.");
            stage.WaitFor(BossAct.Roaming, stage.Config.shortedSeconds + 0.1f);
            Assert.AreEqual(CircleMode.Powered, stage.Circle(0).Mode);
            stage.M.Seconds(1f);
            Assert.AreEqual(1, stage.M.Count(GameplayEventType.BossShorted));
        }

        [Test]
        public void HeStandsStillWhileHeIsShorted()
        {
            var stage = BossStage.WithHim(InFirst);
            stage.Short(0);
            Vector3 at = stage.Feet;
            for (float left = stage.Config.shortedSeconds - 0.2f; left > 0f; left -= 0.5f)
            {
                stage.Sound(3, 60f);
                stage.M.Seconds(0.5f);
                if (stage.State.Act == BossAct.Shorted) Assert.AreEqual(at, stage.Feet);
            }
            Assert.AreEqual(0, stage.M.Count(GameplayEventType.BossWave));
            stage.M.Seconds(1.5f);
            Assert.Greater((stage.Feet - at).magnitude, 1f, "Then he goes on.");
        }

        // The speakers -----------------------------------------------------------------------------------------------------

        [Test]
        public void ASpeakerOnlyBreaksWhileHeIsShorted()
        {
            var stage = BossStage.WithHim(Far);
            int whole = stage.Config.speakerHealth[0];
            Assert.AreEqual(whole, stage.State.SpeakerHealth);
            Assert.AreEqual(Mathf.RoundToInt(200 * stage.Config.shieldedDamageScale), stage.Shoot(0, 200));
            Assert.AreEqual(0, stage.Shoot(1, 5000), "It is not the turn of the second one.");
            Assert.AreEqual(0, stage.Shoot(2, 5000));
            stage.Shoot(0, 1000000);
            Assert.AreEqual((1, 1), ((int)stage.State.Stage, stage.State.SpeakerHealth));
            Assert.AreEqual(0, stage.M.Count(GameplayEventType.BossSpeakerBroken));
        }

        /// <summary>However many guns there are: nobody skips a part of the fight.</summary>
        [Test]
        public void OneShortTakesOnlyItsShare()
        {
            var stage = BossStage.WithHim(InFirst);
            KeepAt(stage, 1, InFirst);
            int whole = stage.Config.speakerHealth[0], share = Mathf.CeilToInt(whole * stage.Config.shortedMaxShare);
            stage.Short(0);
            Assert.AreEqual(Mathf.RoundToInt(100 * stage.Config.shortedDamageScale), stage.Shoot(0, 100));
            stage.Shoot(0, 1000000);
            Assert.AreEqual((whole - share, BossAct.Roaming), (stage.State.SpeakerHealth, stage.State.Act), "He comes to at once.");
            Assert.AreEqual(1, stage.M.Sim.Events.Count(e => e.Type == GameplayEventType.BossShorted));
        }

        /// <summary>
        /// The best team there could be: he always stands in a circle, the switch is pressed as soon as it can be, and every short
        /// takes all it can take. Even so every part of the fight has its chorus and its waves (order of the lead, 26/12 22:57).
        /// </summary>
        [Test]
        public void NobodySkipsAPartOfTheFight()
        {
            var stage = Beaten(out float seconds);
            var perStage = new (int Shorts, int Choruses, int Waves)[BossConfig.Stages];
            int part = 0;
            foreach (GameplayEvent e in stage.M.Log)
            {
                if (part == BossConfig.Stages) break;
                if (e.Type == GameplayEventType.BossShorted) perStage[part].Shorts++;
                if (e.Type == GameplayEventType.BossChorus) perStage[part].Choruses++;
                if (e.Type == GameplayEventType.BossWave) perStage[part].Waves++;
                if (e.Type != GameplayEventType.BossSpeakerBroken) continue;
                part++;
                Assert.AreEqual(part, e.Param, "Broken so far, with this one.");
            }
            Assert.AreEqual(BossConfig.Stages, part);
            foreach (var (shorts, choruses, waves) in perStage)
            {
                Assert.AreEqual(2, shorts);
                Assert.GreaterOrEqual(choruses, 1);
                Assert.GreaterOrEqual(waves, 1);
            }
            Assert.GreaterOrEqual(seconds, 150f, "Nobody beats him faster than the fuse allows.");
        }

        [Test]
        public void TheCircleHeStandsInBurnsAndOneAlwaysStays()
        {
            var stage = Beaten(out _);
            GameplayEvent[] burnt = stage.M.Log.Where(e => e.Type == GameplayEventType.SwitchBurnt).ToArray();
            Assert.AreEqual(stage.Config.burntCircles[2], burnt.Length);
            Assert.AreEqual(CircleMode.Burnt, stage.Circle(burnt[0].TargetId).Mode);
            Assert.IsFalse(stage.Boss.ThrowSwitch(burnt[0].TargetId, 1));

            var all = Beaten(out _, m => m.Config.Boss.burntCircles = new[] { 0, 3, 3 });
            Assert.AreEqual(1, Enumerable.Range(0, 3).Count(i => all.Circle(i).Mode != CircleMode.Burnt));
        }

        [Test]
        public void AmmunitionFallsOutOfABrokenSpeaker()
        {
            var stage = Beaten(out _, m => m.Level.Pickups = Enumerable.Range(0, LevelData.DropSlots).Select(id => new PickupState { Id = id, Kind = PickupKind.AmmoHalf }).ToArray(), 1);
            PickupState[] boxes = Enumerable.Range(0, stage.M.Sim.PickupCount).Select(i => stage.M.Sim.Pickup(i)).Where(p => p.Available).ToArray();
            Assert.AreEqual(stage.Config.speakerAmmoDrops, boxes.Length);
            foreach (PickupState box in boxes) Assert.AreEqual(1.8f, HordeData.FlatDistance(box.Position, stage.Feet), 0.1f);
            Assert.Greater((boxes[0].Position - boxes[1].Position).magnitude, 3f, "One on each side.");
        }

        // The wave ---------------------------------------------------------------------------------------------------------

        [Test]
        public void HeWarnsBeforeEveryWave()
        {
            var stage = BossStage.WithHim(Far, change: m => m.Config.Boss.waveCount = new[] { 2, 2, 2 });
            KeepAt(stage, 1, Far + new Vector3(0f, 0f, -4f));
            stage.M.Seconds(20f);
            float[] warned = Times(stage, GameplayEventType.BossWaveWindup), struck = Times(stage, GameplayEventType.BossWave);
            Assert.GreaterOrEqual(struck.Length, 4);
            for (int i = 0; i < struck.Length; i++)
                Assert.AreEqual(i % 2 == 0 ? stage.Config.waveWarningSeconds : stage.Config.waveGapSeconds, struck[i] - warned[i], Step);
            Assert.AreEqual(stage.Config.waveInterval[0], warned[2] - warned[1], 0.7f);
        }

        /// <summary>BT-05: the lights take the sound out of the air.</summary>
        [Test]
        public void NobodyInAPoweredCircleFeelsTheWave()
        {
            // He stands outside the ring; one survivor inside it, one next to it, one behind him.
            Vector3 him = new Vector3(-6f, 0f, 60f), inside = new Vector3(-11f, 0f, 60f), beside = new Vector3(-9.5f, 0f, 62f), behind = new Vector3(-2f, 0f, 60f);
            var stage = BossStage.WithHim(him, unhurt: false, change: m => m.Config.Boss.closestDistance = 4.9f);
            stage.M.Place(1, inside);
            stage.M.Place(2, beside);
            stage.M.Place(3, behind);
            stage.Sound(1, 60f);
            stage.WaitFor(BossAct.WaveWindup, 8f);
            Assert.IsTrue(stage.Boss.ThrowSwitch(0, 4));
            stage.M.Seconds(stage.Config.waveWarningSeconds + 0.1f);
            Assert.AreEqual(1, stage.M.Count(GameplayEventType.BossWave));
            Assert.AreEqual(1, stage.M.Last(GameplayEventType.BossWave).Amount);
            int full = stage.M.Config.Survivor.maxHealth;
            Assert.AreEqual((full, full - stage.Config.waveDamage, full), (stage.M.S(1).Health, stage.M.S(2).Health, stage.M.S(3).Health));
            stage.M.Seconds(0.5f);
            Assert.AreEqual(0f, HordeData.FlatDistance(inside, stage.M.S(1).Position), 0.01f);
            Assert.AreEqual(stage.Config.wavePushDistance, HordeData.FlatDistance(beside, stage.M.S(2).Position), 0.3f);
        }

        [Test]
        public void AWallStopsTheWave()
        {
            var stage = BossStage.WithHim(Far, unhurt: false, change: m => m.World.Walls.Add(new Bounds(Far + new Vector3(3f, 2f, -2.5f), new Vector3(3f, 4f, 0.4f))));
            stage.M.Place(1, Far + new Vector3(0f, 0f, -5f));
            stage.M.Place(2, Far + new Vector3(3f, 0f, -4f));
            stage.Sound(1, 60f);
            stage.WaitFor(BossAct.WaveWindup, 8f);
            stage.M.Seconds(stage.Config.waveWarningSeconds + 0.1f);
            int full = stage.M.Config.Survivor.maxHealth;
            Assert.AreEqual((full - stage.Config.waveDamage, full), (stage.M.S(1).Health, stage.M.S(2).Health));
        }

        // The chorus -------------------------------------------------------------------------------------------------------

        private static int[] Choruses(BossStage stage) => stage.M.Log.Where(e => e.Type == GameplayEventType.BossChorus).Select(e => e.Amount).ToArray();

        /// <summary>He is blind: whoever keeps quiet or lies on the ground does not count.</summary>
        [Test]
        public void HeCallsAsManyAsHeHears()
        {
            for (int heard = 0; heard <= 6; heard++)
            {
                var stage = BossStage.WithHim(Far, unhurt: false);
                // The call itself was heard too, but that is long ago by then.
                stage.M.Seconds(stage.Config.firstChorusSeconds - 1f);
                stage.M.Log.Clear();
                Quiet(stage);
                for (int id = 0; id < heard; id++) stage.Sound(id, 10f, NoiseKind.Footstep);
                stage.M.Seconds(1.1f);
                Assert.AreEqual(Mathf.RoundToInt(stage.Config.chorusSize[0] * stage.Config.chorusShare[Mathf.Max(0, heard - 1)]), Choruses(stage).Single(), heard + " heard");
            }
            var fallen = BossStage.WithHim(Far, unhurt: false);
            fallen.M.Seconds(fallen.Config.firstChorusSeconds - 1f);
            for (int id = 0; id < 6; id++) fallen.Sound(id, 10f, NoiseKind.Footstep);
            fallen.M.Ticks(1);
            fallen.M.Down(4);
            fallen.M.Down(5);
            fallen.M.Log.Clear();
            fallen.M.Seconds(1.1f);
            Assert.AreEqual(Mathf.RoundToInt(fallen.Config.chorusSize[0] * fallen.Config.chorusShare[3]), Choruses(fallen).Single());
        }

        [Test]
        public void HeCallsMoreAtTheEndOfARun()
        {
            var stage = BossStage.WithHim(Far, unhurt: false, carry: new RunCarry { RunSeed = 3, Stage = (byte)(new RunConfig().stages.Count - 1) });
            stage.M.Seconds(stage.Config.firstChorusSeconds - 1f);
            for (int id = 0; id < 6; id++) stage.Sound(id, 10f, NoiseKind.Footstep);
            stage.M.Seconds(1.1f);
            Assert.AreEqual(Mathf.RoundToInt(stage.Config.chorusSize[0] * stage.Config.runChorusScale), Choruses(stage).Single());
        }

        /// <summary>Nobody has been heard for as long as he remembers it.</summary>
        private static void Quiet(BossStage stage)
        {
            float left = stage.State.ChorusLeft;
            Assert.Greater(left, 0f);
            stage.M.Sim.Context.Match.Tick += SimTime.ToTicks(stage.Config.chorusHeardSeconds + 1f);
        }

        [Test]
        public void AVeryLongFightGetsHarder()
        {
            var stage = BossStage.WithHim(Far);
            for (int i = 0; i < 330; i++)
            {
                for (int id = 0; id < 6; id++) stage.Sound(id, 5f, NoiseKind.Footstep);
                stage.M.Seconds(1f);
            }
            int[] sizes = Choruses(stage);
            int whole = stage.Config.chorusSize[0];
            Assert.AreEqual(whole, sizes[0]);
            Assert.AreEqual(whole, sizes[5], "212 s");
            Assert.AreEqual(Mathf.RoundToInt(whole * 1.25f), sizes[6], "252 s");
            Assert.AreEqual(Mathf.RoundToInt(whole * 1.5f), sizes[7], "292 s");
        }

        // Helpers ----------------------------------------------------------------------------------------------------------

        private static float[] Times(BossStage stage, GameplayEventType type) => stage.M.Log.Where(e => e.Type == type).Select(e => SimTime.ToSeconds(e.Tick)).ToArray();

        /// <summary>Somebody stands next to him, so that he stays where he is.</summary>
        private static void KeepAt(BossStage stage, int id, Vector3 place) => stage.M.Place(id, place + new Vector3(0f, 0f, -1.5f));

        /// <summary>The best team there could be. All circles lie where he stands.</summary>
        private static BossStage Beaten(out float seconds, System.Action<MatchFixture> change = null, int speakers = BossConfig.Stages)
        {
            var stage = BossStage.WithHim(InFirst, change: m =>
            {
                m.Level.Circles = new[] { BossStage.Ring(0, -15f, 60f), BossStage.Ring(1, -15f, 60f), BossStage.Ring(2, -15f, 60f) };
                change?.Invoke(m);
            });
            KeepAt(stage, 1, InFirst);
            float start = stage.M.Sim.Match.Elapsed;
            for (int i = 0; i < 60 * 600 && stage.M.Count(GameplayEventType.BossSpeakerBroken) < speakers; i++)
            {
                if (stage.State.Act == BossAct.Shorted) stage.Shoot(stage.OpenSpeaker, 1000000);
                else for (int circle = 0; circle < 3; circle++) if (stage.Boss.ThrowSwitch(circle, 2)) break;
                stage.M.Ticks(1);
            }
            Assert.AreEqual(speakers, stage.M.Count(GameplayEventType.BossSpeakerBroken));
            seconds = stage.M.Sim.Match.Elapsed - start;
            return stage;
        }
    }
}
