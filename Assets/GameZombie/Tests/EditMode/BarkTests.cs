using System;
using System.Collections.Generic;
using System.Linq;
using GameZombie.Client;
using GameZombie.Net;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace GameZombie.Tests
{
    /// <summary>Who says what and when. Needs no sound and no engine.</summary>
    public class BarkTests
    {
        private static uint Ticks(float seconds) => SimTime.ToTicks(seconds);
        private static bool IsOfTheTeam(Utterance said) => said.Speaker <= Speaker.S6;

        [Test]
        public void EveryOccasionHasOneRule()
        {
            IReadOnlyList<BarkRule> rules = new BarkConfig().rules;
            foreach (Bark bark in Enum.GetValues(typeof(Bark))) Assert.AreEqual(bark == Bark.None || Barks.IsOfTheWheel(bark) ? 0 : 1, rules.Count(r => r.bark == bark), bark.ToString());
            foreach (BarkRule rule in rules)
            {
                Assert.That(rule.priority, Is.InRange(0, BarkConfig.Urgent), rule.bark.ToString());
                Assert.That(rule.chance, Is.InRange(0.1f, 1f), rule.bark.ToString());
                Assert.That(rule.restSeconds >= 0f && rule.ownRestSeconds >= 0f && rule.waitSeconds >= 0f, rule.bark.ToString());
            }
        }

        /// <summary>The builder leaves an asset alone that is there already.</summary>
        [Test]
        public void AnAssetFromBeforeKnowsTheRulesOfNewOccasions()
        {
            var old = new BarkConfig();
            var rules = (BarkRule[])old.rules;
            int last = Array.FindIndex(rules, r => r.bark == Bark.CableCharge);
            rules[last] = default;
            Assert.AreEqual(new BarkConfig().rules[last], old.RuleOf(Bark.CableCharge));
        }

        // One at a time -----------------------------------------------------------------------------------

        [Test]
        public void SomebodyWhoSpeaksFinishesFirst()
        {
            var stage = new BarkStage();
            stage.Happens(GameplayEventType.PickupTaken, actor: 0, param: (byte)PickupKind.AmmoBox);
            stage.Seconds(0.5f);
            stage.Happens(GameplayEventType.GateActivated, actor: 1);
            stage.Seconds(4f);
            Assert.AreEqual(new[] { Bark.FoundAmmo, Bark.GateOpening }, stage.Heard);
            Assert.AreEqual(stage.Said[0].End + Ticks(stage.Talk.gapSeconds), stage.Said[1].Start);
        }

        [Test]
        public void WhatHasToBeHeardCutsSmallThingsOff()
        {
            var stage = new BarkStage();
            stage.Happens(GameplayEventType.PickupTaken, actor: 0, param: (byte)PickupKind.AmmoBox);
            stage.Seconds(0.5f);
            stage.Fall(3);
            stage.Seconds(1f);
            Assert.AreEqual(new[] { Bark.FoundAmmo, Bark.Downed }, stage.Heard);
            Assert.Less(stage.Said[1].Start, stage.Said[0].End);
        }

        [Test]
        public void SmallThingsAreForgottenRatherThanSaidLate()
        {
            var stage = new BarkStage(BarkStage.Lines(seconds: 3f));
            stage.Put(0, new Vector3(0f, 0f, 5f), ZombieMode.Chase);
            stage.Happens(GameplayEventType.GateActivated, actor: 1);
            stage.Seconds(1.2f);
            stage.Happens(GameplayEventType.ReloadStarted, actor: 0, param: (byte)WeaponId.Rifle);
            stage.Seconds(5f);
            Assert.AreEqual(new[] { Bark.GateOpening }, stage.Said.Where(IsOfTheTeam).Select(s => s.Bark).ToArray());
        }

        /// <summary>The harder the fight the more there is to say, but not without a pause.</summary>
        [TestCase(PacingPhase.BuildUp, GameplayEventType.ReloadStarted, 1.4f, true)]
        [TestCase(PacingPhase.Peak, GameplayEventType.ReloadStarted, 1.4f, false)]
        [TestCase(PacingPhase.Peak, GameplayEventType.ReloadStarted, 4f, true)]
        [TestCase(PacingPhase.Peak, GameplayEventType.GateActivated, 1.4f, true)]
        public void InACrowdSmallNewsLeavesSomeAir(PacingPhase pacing, GameplayEventType next, float later, bool isSaid)
        {
            var stage = new BarkStage { Pace = pacing };
            stage.Put(0, new Vector3(0f, 0f, 5f), ZombieMode.Chase);
            stage.Happens(GameplayEventType.PickupTaken, actor: 0, param: (byte)PickupKind.AmmoBox);
            stage.Seconds(later);
            stage.Happens(next, actor: 1, param: (byte)WeaponId.Rifle);
            stage.Seconds(5f);
            Assert.AreEqual(isSaid ? 2 : 1, stage.Said.Count(IsOfTheTeam), string.Join(", ", stage.Heard));
        }

        [Test]
        public void TheRadioAndTheTeamSpeakAtTheSameTime()
        {
            var stage = new BarkStage { Now = { Phase = MatchPhase.Holdout, HoldoutSeconds = 120f, PhaseTimeLeft = 120f } };
            stage.Fall(3);
            stage.Happens(GameplayEventType.RescueCalled, actor: 0);
            stage.Seconds(0.5f);
            Assert.AreEqual(Bark.Downed, stage.Director.Team.Bark);
            Assert.AreEqual(Bark.RadioAnswer, stage.Director.Others.Bark);
        }

        /// <summary>Everything at random for ten minutes: every rule about two lines still holds.</summary>
        [Test]
        public void WhateverHappensNobodyTalksOverHisMates([Values(1, 2, 3)] int seed)
        {
            var stage = new BarkStage(BarkStage.Lines(3, 2f), certain: false, seed: (ulong)seed);
            stage.BringTheBoss();
            var random = new System.Random(seed);
            var types = (GameplayEventType[])Enum.GetValues(typeof(GameplayEventType));
            var silentAt = new List<(uint Tick, int Id)>();
            for (int step = 0; step < 6000; step++)
            {
                GameplayEventType type = types[random.Next(types.Length)];
                if (type == GameplayEventType.MatchEnded) continue;
                if (random.Next(20) == 0) stage.Pace = (PacingPhase)random.Next(5);
                if (random.Next(20) == 0) stage.Now.Phase = random.Next(3) > 0 ? MatchPhase.Advancing : MatchPhase.Holdout;
                if (random.Next(20) == 0) stage.Showman.Act = (BossAct)random.Next(6);
                int who = random.Next(6);
                stage.Team[who].Position = new Vector3(random.Next(60), 0f, random.Next(60));
                stage.Team[who].Life = (LifeState)Math.Max(0, random.Next(9) - 6);
                stage.Team[who].Health = stage.Team[who].Life == LifeState.Healthy ? random.Next(1, 101) : 0;
                stage.Put(random.Next(150), new Vector3(random.Next(60), 0f, random.Next(60)), (ZombieMode)random.Next(4));
                var before = stage.Team.Select(s => s.Life).ToArray();
                int said = stage.Said.Count;
                stage.Happens(type, random.Next(6), random.Next(6), (byte)random.Next(1, 4), new Vector3(random.Next(60), 0f, random.Next(60)), random.Next(30));
                stage.Ticks(6);
                foreach (Utterance line in stage.Said.Skip(said).Where(IsOfTheTeam))
                {
                    LifeState life = before[(int)line.Speaker];
                    Assert.That(life == LifeState.Healthy || life == LifeState.Downed && (line.Bark == Bark.HelpMe || line.Bark == Bark.Thanks), line.Speaker + " says " + line.Bark + " and is " + life);
                }
            }
            Assert.That(stage.Said.Count, Is.InRange(100, 600));
            var last = new Dictionary<(Speaker, Bark), Utterance>();
            foreach (IGrouping<bool, Utterance> channel in stage.Said.GroupBy(IsOfTheTeam))
            {
                Utterance[] lines = channel.ToArray();
                for (int i = 1; i < lines.Length; i++)
                {
                    bool cut = lines[i].Start < lines[i - 1].End;
                    if (cut) Assert.GreaterOrEqual(lines[i].Priority - lines[i - 1].Priority, stage.Talk.cutsFrom, lines[i].Bark + " cuts " + lines[i - 1].Bark);
                    else Assert.GreaterOrEqual(lines[i].Start, lines[i - 1].End + Ticks(stage.Talk.gapSeconds));
                }
            }
            foreach (Utterance line in stage.Said)
            {
                if (last.TryGetValue((line.Speaker, line.Bark), out Utterance before) && line.Start - before.Start < Ticks(stage.Talk.lineRestSeconds))
                    Assert.AreNotEqual(before.Line, line.Line, line.Speaker + " says the same about " + line.Bark + " twice in a row.");
                last[(line.Speaker, line.Bark)] = line;
            }
            foreach (Utterance small in stage.Said.Where(s => s.Priority == 0))
                Assert.IsFalse(stage.Said.Any(s => s.Serial < small.Serial && s.End > small.Start), "Small talk waits for silence.");
        }

        // Who ---------------------------------------------------------------------------------------------

        [Test]
        public void WhoeverIsNearestSpeaks()
        {
            var stage = new BarkStage();
            for (int id = 0; id < 6; id++) stage.Team[id].Position = new Vector3(20f * id, 0f, 0f);
            stage.Happens(GameplayEventType.HordeWarning, at: new Vector3(63f, 0f, 0f));
            stage.Seconds(1f);
            Assert.AreEqual(Speaker.S4, stage.Said.Single().Speaker);
        }

        [Test]
        public void SomebodyWhoHasJustSpokenLeavesItToTheOthers()
        {
            var stage = new BarkStage();
            stage.Happens(GameplayEventType.PickupTaken, actor: 2, param: (byte)PickupKind.AmmoBox, at: stage.Team[2].Position);
            stage.Seconds(3f);
            stage.Happens(GameplayEventType.PickupTaken, actor: 2, param: (byte)PickupKind.Medkit, at: stage.Team[2].Position);
            stage.Seconds(3f);
            Assert.AreEqual(new[] { Bark.FoundAmmo, Bark.FoundMedkit }, stage.Said.Where(IsOfTheTeam).Select(s => s.Bark).ToArray());
            Assert.AreEqual(Speaker.S3, stage.Said[0].Speaker);
            Assert.AreNotEqual(Speaker.S3, stage.Said[1].Speaker);
        }

        [Test]
        public void ABotBesideThePlayerSpeaksRatherThanThePlayer()
        {
            for (ulong seed = 1; seed <= 20; seed++)
            {
                var stage = new BarkStage(seed: seed);
                stage.Team[0].IsHuman = true;
                for (int id = 2; id < 6; id++) stage.Team[id].Position = new Vector3(40f, 0f, id);
                // Right in front of the player, and then in front of those who are far away from him.
                stage.Happens(GameplayEventType.HordeWarning, at: Vector3.zero);
                stage.Seconds(1f);
                Assert.AreEqual(Speaker.S2, stage.Said.Single().Speaker);
            }
        }

        [Test]
        public void ThePlayerSpeaksWhenNobodyElseCan()
        {
            var stage = new BarkStage();
            stage.Team[0].IsHuman = true;
            for (int id = 1; id < 5; id++) stage.Team[id].Life = LifeState.Dead;
            stage.Team[5].Life = LifeState.Downed;
            stage.Happens(GameplayEventType.HordeWarning, at: stage.Team[4].Position);
            stage.Seconds(1f);
            Assert.AreEqual(Speaker.S1, stage.Said.Single().Speaker);
        }

        [Test]
        public void OfHimselfThePlayerSpeaksHalfAsOften()
        {
            int Reloads(bool human)
            {
                int said = 0;
                for (ulong seed = 1; seed <= 400; seed++)
                {
                    var stage = new BarkStage(certain: true, seed: seed);
                    stage.Talk.playerShare = new BarkConfig().playerShare;
                    stage.Team[2].IsHuman = human;
                    stage.Put(0, stage.Team[2].Position, ZombieMode.Chase);
                    stage.Happens(GameplayEventType.ReloadStarted, actor: 2, param: (byte)WeaponId.Rifle);
                    stage.Seconds(0.5f);
                    said += stage.Said.Count;
                }
                return said;
            }
            Assert.AreEqual(400, Reloads(false));
            Assert.That(Reloads(true), Is.InRange(170, 230));
        }

        // Which -------------------------------------------------------------------------------------------

        [Test]
        public void NobodyRepeatsHimselfAsLongAsHeKnowsSomethingElse()
        {
            var stage = new BarkStage(BarkStage.Lines(4, 1f));
            stage.Put(0, new Vector3(0f, 0f, 5f), ZombieMode.Chase);
            for (int i = 0; i < 24; i++)
            {
                stage.Happens(GameplayEventType.ZombieKilled, actor: 0);
                stage.Happens(GameplayEventType.ReloadStarted, actor: 0, param: (byte)WeaponId.Rifle, amount: i);
                stage.Seconds(17f);
            }
            int[] lines = stage.Of(Bark.Reload).Select(s => s.Line).ToArray();
            Assert.AreEqual(24, lines.Length);
            for (int i = 3; i < lines.Length; i++) Assert.AreEqual(4, lines.Skip(i - 3).Take(4).Distinct().Count(), "Four times within three minutes, and he knows four.");
        }

        /// <summary>One machine has missed the beginning. That must not make it say something else for the rest of the match.</summary>
        [Test]
        public void SomebodyWhoComesLateSoonHearsTheSameAsTheOthers()
        {
            BarkScript script = BarkStage.Lines(4, 1f);
            BarkStage early = new BarkStage(script, seed: 9), late = new BarkStage(script, seed: 9);
            void Reload(BarkStage stage, int i)
            {
                stage.Put(0, new Vector3(0f, 0f, 5f), ZombieMode.Chase);
                stage.Happens(GameplayEventType.ZombieKilled, actor: 0);
                stage.Happens(GameplayEventType.ReloadStarted, actor: 0, param: (byte)WeaponId.Rifle, amount: i);
                stage.Seconds(100f);
            }
            for (int i = 0; i < 3; i++) Reload(early, i);
            late.Now.Tick = early.Now.Tick;
            early.Said.Clear();
            for (int i = 3; i < 23; i++)
            {
                Reload(early, i);
                Reload(late, i);
            }
            Assert.AreEqual(20, late.Of(Bark.Reload).Length);
            Assert.AreEqual(early.Of(Bark.Reload).Skip(5).Select(s => s.Line).ToArray(), late.Of(Bark.Reload).Skip(5).Select(s => s.Line).ToArray());
        }

        [Test]
        public void NobodyCallsForSomebodyWhoIsNotThere()
        {
            // S1 can call S2 by name, or anybody.
            BarkScript script = BarkStage.Lines(3, 1f, (Speaker.S1, Bark.HelpMe, 2), (Speaker.S1, Bark.HelpMe, 0));
            var together = new BarkStage(script);
            together.Fall(0);
            together.Seconds(14f);
            Assert.AreEqual(new[] { 0, 1 }, together.Of(Bark.HelpMe).Select(s => together.NumberOf(s)).OrderBy(n => n).ToArray());

            var alone = new BarkStage(script);
            alone.Team[1].Life = LifeState.Dead;
            alone.Fall(0);
            alone.Seconds(14f);
            Assert.AreEqual(new[] { 1, 1 }, alone.Of(Bark.HelpMe).Select(s => alone.NumberOf(s)).ToArray());
        }

        [Test]
        public void WhoeverIsCalledByNameAnswers()
        {
            BarkScript script = BarkStage.Lines(3, 1f, (Speaker.S1, Bark.HelpMe, 5));
            for (ulong seed = 1; seed <= 10; seed++)
            {
                var stage = new BarkStage(script, seed: seed);
                stage.Talk.answerShare = 0f;
                stage.Fall(0);
                stage.Seconds(6f);
                Assert.AreEqual(new[] { Bark.Downed, Bark.HelpMe, Bark.Answer }, stage.Said.Where(IsOfTheTeam).Select(s => s.Bark).ToArray());
                Assert.AreEqual(Speaker.S5, stage.Said.Last(IsOfTheTeam).Speaker);
            }
            var far = new BarkStage(script);
            far.Talk.answerShare = 0f;
            far.Team[4].Position = new Vector3(60f, 0f, 0f);
            far.Fall(0);
            far.Seconds(6f);
            Assert.IsEmpty(far.Of(Bark.Answer), "He is too far away to be of any help.");
        }

        [Test]
        public void SomebodyMayAnswerTheNewsOfAHorde()
        {
            var stage = new BarkStage();
            stage.Happens(GameplayEventType.HordeWarning, at: Vector3.zero);
            stage.Seconds(4f);
            Assert.AreEqual(new[] { Bark.HordeComing, Bark.Answer }, stage.Heard);
            Assert.AreNotEqual(stage.Said[0].Speaker, stage.Said[1].Speaker);
        }

        [Test]
        public void WhatIsHeardOnceInARunIsSharedOutToItsStages()
        {
            BarkScript script = BarkStage.Lines(2, 1f);
            var told = new List<int>();
            for (byte number = 0; number < 4; number++)
            {
                // Another match with another seed on every machine and in every stage, but the same run.
                var stage = new BarkStage(script, seed: 50ul + number) { Journey = { Stage = number, StageCount = 4, Seed = 7, SafeLeft = -1f, VoteLeft = -1f } };
                stage.Seconds(600f);
                int[] jokes = stage.Of(Bark.Joke).Select(s => s.Line).ToArray();
                Assert.AreEqual(3, jokes.Length, "12 jokes for 4 stages.");
                told.AddRange(jokes);
            }
            Assert.AreEqual(12, told.Distinct().Count());
        }

        // When --------------------------------------------------------------------------------------------

        [Test]
        public void AReloadIsWorthAWordOnlyInAFight()
        {
            var stage = new BarkStage();
            stage.Happens(GameplayEventType.ReloadStarted, actor: 0, param: (byte)WeaponId.Rifle);
            stage.Seconds(1f);
            Assert.IsEmpty(stage.Said);
            stage.Put(0, new Vector3(0f, 0f, 14f), ZombieMode.Chase);
            stage.Happens(GameplayEventType.ReloadStarted, actor: 0, param: (byte)WeaponId.Rifle);
            stage.Seconds(1f);
            Assert.AreEqual(new[] { Bark.Reload }, stage.Heard);
        }

        [Test]
        public void BesideAGuardWhoHasNoticedNothingPeopleWhisper()
        {
            var stage = new BarkStage();
            stage.Put(0, 3, SpecialKind.Guard, new Vector3(4f, 0f, 20f), SpecialPhase.Patrol);
            stage.Seconds(4.8f);
            Assert.AreEqual(new[] { Bark.SeeGuard, Bark.QuietNow }, stage.Heard);
            stage.Happens(GameplayEventType.PickupTaken, actor: 0, param: (byte)PickupKind.AmmoBox);
            stage.Happens(GameplayEventType.GateActivated, actor: 1);
            stage.Happens(GameplayEventType.ReloadStarted, actor: 2, param: (byte)WeaponId.Rifle);
            stage.Seconds(5f);
            Assert.AreEqual(2, stage.Said.Count(IsOfTheTeam));
            // Life and death are worth the risk.
            stage.Fall(3);
            stage.Seconds(5f);
            Assert.AreEqual(1, stage.Of(Bark.Downed).Length);
            Assert.AreEqual(1, stage.Of(Bark.HelpMe).Length);
            stage.Team[3] = stage.Team[2];
            stage.Known[0].Phase = SpecialPhase.Alerted;
            stage.Seconds(1f);
            stage.Happens(GameplayEventType.GateActivated, actor: 1);
            stage.Seconds(3f);
            Assert.AreEqual(1, stage.Of(Bark.GateOpening).Length, "Now he knows anyway.");
        }

        [Test]
        public void ManySleepersMakePeopleWhisperAndOneThatIsAwakeDoesNot()
        {
            var stage = new BarkStage();
            for (int i = 0; i < 3; i++) stage.Put(i, new Vector3(3f * i, 0f, 12f), ZombieMode.Wander);
            stage.Happens(GameplayEventType.ZombieKilled, actor: 0);
            stage.Seconds(5f);
            Assert.IsEmpty(stage.Of(Bark.QuietNow), "They have just been shooting.");
            stage.Seconds(5f);
            Assert.AreEqual(1, stage.Of(Bark.QuietNow).Length);

            var awake = new BarkStage();
            for (int i = 0; i < 3; i++) awake.Put(i, new Vector3(3f * i, 0f, 12f), ZombieMode.Wander);
            awake.Put(3, new Vector3(0f, 0f, 15f), ZombieMode.Chase);
            awake.Seconds(20f);
            Assert.IsEmpty(awake.Of(Bark.QuietNow));
        }

        [Test]
        public void JokesNeedPeace()
        {
            var stage = new BarkStage();
            stage.Seconds(24f);
            Assert.IsEmpty(stage.Of(Bark.Joke));
            stage.Seconds(4f);
            Assert.AreEqual(1, stage.Of(Bark.Joke).Length);
            // The next one takes longer than a fight ago.
            stage.Happens(GameplayEventType.ZombieAttack, target: 0);
            stage.Seconds(24f);
            Assert.AreEqual(1, stage.Of(Bark.Joke).Length);

            var down = new BarkStage();
            down.Fall(2);
            down.Seconds(60f);
            Assert.IsEmpty(down.Of(Bark.Joke), "Nobody jokes while somebody bleeds.");

            var crowd = new BarkStage { Pace = PacingPhase.Peak };
            crowd.Seconds(60f);
            Assert.IsEmpty(crowd.Of(Bark.Joke));

            // It hits nobody, but nobody jokes either.
            var swept = new BarkStage();
            for (int i = 0; i < 3; i++)
            {
                swept.Seconds(20f);
                Porter(swept, GameplayEventType.PorterSweep);
            }
            Assert.IsEmpty(swept.Of(Bark.Joke));
        }

        [Test]
        public void TwoPeopleAreRelievedWhenAWaveIsOver()
        {
            var stage = new BarkStage();
            stage.Seconds(1f);
            void Turns(PacingPhase pacing)
            {
                stage.Pace = pacing;
                stage.Happens(GameplayEventType.PacingChanged, param: (byte)pacing);
            }
            Turns(PacingPhase.Peak);
            stage.Seconds(20f);
            Assert.IsEmpty(stage.Of(Bark.Relief));
            Turns(PacingPhase.Rest);
            stage.Seconds(14f);
            Assert.AreEqual(2, stage.Of(Bark.Relief).Length);
            Assert.AreNotEqual(stage.Of(Bark.Relief)[0].Speaker, stage.Of(Bark.Relief)[1].Speaker);
            Turns(PacingPhase.BuildUp);
            stage.Seconds(14f);
            Assert.AreEqual(2, stage.Of(Bark.Relief).Length, "Only what comes after a wave is a relief.");
        }

        [Test]
        public void SomebodyOnTheGroundCallsUntilSomebodyComes()
        {
            var stage = new BarkStage();
            stage.Fall(3);
            stage.Seconds(2f);
            Assert.AreEqual(new[] { Bark.Downed }, stage.Heard);
            Assert.AreNotEqual(Speaker.S4, stage.Said[0].Speaker, "The others see him fall.");
            stage.Seconds(23f);
            Utterance[] calls = stage.Of(Bark.HelpMe);
            Assert.AreEqual(3, calls.Length);
            Assert.IsTrue(calls.All(c => c.Speaker == Speaker.S4));
            Assert.That(SimTime.ToSeconds(calls[2].Start - calls[1].Start), Is.InRange(8f, 10.5f));
            stage.Team[3].ReviverId = 1;
            stage.Happens(GameplayEventType.ReviveStarted, actor: 1, target: 3);
            stage.Seconds(20f);
            Assert.AreEqual(3, stage.Of(Bark.HelpMe).Length);
            Assert.AreEqual(Speaker.S2, stage.Of(Bark.Reviving).Single().Speaker);
        }

        [Test]
        public void TheOneBroughtBackSaysThanks()
        {
            var stage = new BarkStage();
            stage.Fall(3);
            stage.Seconds(4f);
            stage.Team[3].Life = LifeState.Healthy;
            stage.Team[3].Health = 30;
            stage.Happens(GameplayEventType.SurvivorRevived, actor: 1, target: 3);
            stage.Seconds(5f);
            Assert.AreEqual(Speaker.S2, stage.Of(Bark.Revived).Single().Speaker);
            Assert.AreEqual(Speaker.S4, stage.Of(Bark.Thanks).Single().Speaker);
        }

        [Test]
        public void TheLastOneOnHisFeetKnowsIt()
        {
            var stage = new BarkStage();
            for (int id = 0; id < 4; id++) stage.Team[id].Life = LifeState.Dead;
            stage.Fall(5);
            stage.Seconds(1f);
            Assert.AreEqual(Bark.LastAlive, stage.Said.Single().Bark);
            Assert.AreEqual(Speaker.S5, stage.Said.Single().Speaker);
        }

        [Test]
        public void AWoundIsNewsOnceUntilItIsDressed()
        {
            var stage = new BarkStage();
            stage.Team[2].Health = 20;
            stage.Seconds(100f);
            Assert.AreEqual(1, stage.Of(Bark.LowHealth).Length);
            stage.Team[2].Health = 100;
            stage.Seconds(1f);
            stage.Team[2].Health = 20;
            stage.Seconds(3f);
            Assert.AreEqual(2, stage.Of(Bark.LowHealth).Length);
        }

        [Test]
        public void SomebodySaysThatHisBulletsRunOutAndThatTheyAreGone()
        {
            var stage = new BarkStage();
            stage.Team[4].Primary.Magazine = 20;
            stage.Team[4].Primary.Reserve = 0;
            stage.Seconds(3f);
            Assert.AreEqual(Speaker.S5, stage.Of(Bark.LowAmmo).Single().Speaker);
            stage.Seconds(10f);
            stage.Team[4].Primary.Magazine = 0;
            stage.Seconds(3f);
            Assert.AreEqual(Speaker.S5, stage.Of(Bark.OutOfAmmo).Single().Speaker);
        }

        [Test]
        public void WhoeverHasBulletsFlyPastHimComplains()
        {
            var stage = new BarkStage();
            // S1 looks along the row of his mates.
            stage.Team[0].Yaw = 90f;
            for (int i = 0; i < 4; i++)
            {
                stage.Team[0].Primary.Magazine -= 3;
                stage.Seconds(0.5f);
            }
            stage.Seconds(1f);
            Assert.AreEqual(1, stage.Of(Bark.FriendlyFire).Length);
            Assert.AreNotEqual(Speaker.S1, stage.Of(Bark.FriendlyFire)[0].Speaker);

            var past = new BarkStage();
            for (int i = 0; i < 4; i++)
            {
                past.Team[0].Primary.Magazine -= 3;
                past.Seconds(0.5f);
            }
            past.Seconds(1f);
            Assert.IsEmpty(past.Of(Bark.FriendlyFire), "Straight ahead there is nobody.");

            // Where a packet was lost, a bullet shows one look later.
            var guest = new BarkStage { Team = { [0] = { Yaw = 90f } } };
            foreach (int fired in new[] { 2, 4, 3, 3 })
            {
                guest.Team[0].Primary.Magazine -= fired;
                guest.Seconds(0.5f);
            }
            guest.Seconds(1f);
            Assert.AreEqual(stage.Of(Bark.FriendlyFire)[0].Line, guest.Of(Bark.FriendlyFire).Single().Line);
        }

        [Test]
        public void AHelmetIsPointedOutByWhoeverHasItBeforeHisEyes()
        {
            var stage = new BarkStage { Team = { [3] = { Yaw = 180f } } };
            for (int id = 0; id < 6; id++) if (id != 3) stage.Team[id].Yaw = 0f;
            stage.Put(0, 7, SpecialKind.Helmet, new Vector3(6f, 0f, -18f));
            stage.Seconds(2f);
            Assert.AreEqual(Speaker.S4, stage.Of(Bark.SeeHelmet).Single().Speaker);
            stage.Seconds(60f);
            Assert.AreEqual(1, stage.Of(Bark.SeeHelmet).Length, "The same one is no news.");

            var wall = new BarkStage();
            wall.Director.Sees = (eye, at) => false;
            wall.Put(0, 7, SpecialKind.Helmet, new Vector3(6f, 0f, 18f));
            wall.Seconds(10f);
            Assert.IsEmpty(wall.Of(Bark.SeeHelmet));
        }

        // The cable and the porter ------------------------------------------------------------------------

        private static Bark[] TheTeam(BarkStage stage) => stage.Said.Where(IsOfTheTeam).Select(s => s.Bark).ToArray();

        [TestCase(SpecialKind.Cable, SpecialPhase.Dying, Bark.SeeCable)]
        [TestCase(SpecialKind.Porter, SpecialPhase.Broken, Bark.SeePorter)]
        public void SomebodySaysWhatItIsAsLongAsItIsADanger(SpecialKind kind, SpecialPhase over, Bark bark)
        {
            foreach (SpecialPhase phase in new[] { SpecialPhase.Active, over })
            {
                var stage = new BarkStage();
                stage.Put(0, 7, kind, new Vector3(6f, 0f, 15f), phase);
                stage.Seconds(40f);
                Assert.AreEqual(phase == over ? 0 : 1, stage.Of(bark).Length, phase.ToString());
            }
        }

        [Test]
        public void EveryKindIsNewsTheFirstTime()
        {
            var stage = new BarkStage();
            SpecialKind[] kinds = { SpecialKind.Helmet, SpecialKind.Speaker, SpecialKind.Cable, SpecialKind.Porter };
            for (int i = 0; i < kinds.Length; i++)
            {
                stage.Put(i, 10 + i, kinds[i], new Vector3(6f, 0f, 15f));
                stage.Seconds(4f);
            }
            foreach (Bark bark in new[] { Bark.SeeHelmet, Bark.SeeSpeaker, Bark.SeeCable, Bark.SeePorter }) Assert.AreEqual(BarkConfig.Urgent, stage.Of(bark).Single().Priority, bark.ToString());
        }

        [Test]
        public void AWarningComesAtOnceOrNotAtAll([Values(SpecialKind.Cable, SpecialKind.Porter)] SpecialKind kind)
        {
            Bark bark = kind == SpecialKind.Cable ? Bark.CableCharge : Bark.PorterWindup;
            var stage = new BarkStage();
            stage.Happens(GameplayEventType.PickupTaken, actor: 0, param: (byte)PickupKind.AmmoBox);
            stage.Seconds(0.5f);
            uint begins = stage.Now.Tick;
            stage.Happens(GameplayEventType.SpecialWindup, actor: 4, target: 7, param: (byte)kind, at: stage.Team[4].Position);
            stage.Seconds(3f);
            Assert.AreEqual(new[] { Bark.FoundAmmo, bark }, TheTeam(stage));
            Assert.LessOrEqual(stage.Of(bark)[0].Start, begins + Ticks(0.1f));

            var busy = new BarkStage();
            busy.Happens(GameplayEventType.HordeWarning);
            busy.Seconds(1.5f);
            busy.Happens(GameplayEventType.SpecialWindup, actor: 4, target: 7, param: (byte)kind);
            busy.Seconds(5f);
            Assert.AreEqual(1, busy.Of(Bark.HordeComing).Length);
            Assert.IsEmpty(busy.Of(bark), "The blow has come and gone.");
        }

        [Test]
        public void WhoeverTheCableAimsAtWarnsTheOthersUnlessItIsDead()
        {
            for (int id = 0; id < 6; id++)
            {
                var stage = new BarkStage();
                stage.Happens(GameplayEventType.SpecialWindup, actor: id, target: 7, param: (byte)SpecialKind.Cable);
                stage.Seconds(3f);
                Assert.AreEqual((Speaker)id, stage.Of(Bark.CableCharge).Single().Speaker);
            }
            var dead = new BarkStage();
            dead.Happens(GameplayEventType.SpecialWindup, actor: 2, target: 7, param: (byte)SpecialKind.Cable, param2: 1);
            dead.Seconds(3f);
            Assert.IsEmpty(dead.Said);
        }

        /// <summary>Also when he has just warned the others.</summary>
        [Test]
        public void OneOfAllWhoAreHitCriesOut()
        {
            var stage = new BarkStage();
            stage.Happens(GameplayEventType.SpecialWindup, actor: 4, target: 7, param: (byte)SpecialKind.Cable);
            stage.Seconds(1.2f);
            for (byte link = 0; link < 4; link++) stage.Happens(GameplayEventType.ShockArc, actor: 4 - link, target: 7, param: link);
            stage.Seconds(3f);
            Assert.AreEqual(new[] { (Speaker.S5, Bark.CableCharge), (Speaker.S5, Bark.Shocked) }, stage.Said.Select(s => (s.Speaker, s.Bark)).ToArray());

            var swept = new BarkStage();
            for (int id = 2; id < 5; id++) swept.Happens(GameplayEventType.SurvivorThrown, actor: id, target: 8);
            swept.Seconds(5f);
            Assert.That(swept.Said.Single(IsOfTheTeam).Speaker, Is.InRange(Speaker.S3, Speaker.S5));
            Assert.AreEqual(Bark.Thrown, swept.Said[0].Bark);
        }

        private static void Porter(BarkStage stage, GameplayEventType type, byte basket = 0) => stage.Happens(type, actor: 1, target: 7, param: (byte)SpecialKind.Porter, param2: basket);

        [Test]
        public void OneBasketIsNotBoth()
        {
            var stage = new BarkStage();
            for (byte first = 0; first < 2; first++)
            {
                // The second porter gets the place of the first one. It comes when the first is no longer the news, and sweeps, or
                // somebody would joke.
                stage.Seconds(first * 95f);
                stage.Said.Clear();
                Porter(stage, GameplayEventType.SpecialSpawned);
                Porter(stage, GameplayEventType.PorterSweep);
                Porter(stage, GameplayEventType.SpecialPartBroken, first);
                stage.Seconds(6f);
                Porter(stage, GameplayEventType.SpecialPartBroken, (byte)(1 - first));
                stage.Seconds(8f);
                Porter(stage, GameplayEventType.SpecialKilled);
                stage.Seconds(8f);
                Assert.AreEqual(new[] { Bark.BasketBroken, Bark.BasketsGone, Bark.PorterDead }, TheTeam(stage));
            }

            // One that got stuck where nobody saw it is gone without a word.
            var stuck = new BarkStage();
            for (byte basket = 0; basket < 2; basket++)
            {
                Porter(stuck, GameplayEventType.SpecialSpawned);
                Porter(stuck, GameplayEventType.SpecialPartBroken, basket);
                stuck.Seconds(65f);
            }
            Assert.AreEqual(2, stuck.Of(Bark.BasketBroken).Count());
            Assert.IsEmpty(stuck.Of(Bark.BasketsGone));

            var both = new BarkStage();
            for (byte basket = 0; basket < 2; basket++) Porter(both, GameplayEventType.SpecialPartBroken, basket);
            both.Seconds(5f);
            Assert.AreEqual(new[] { Bark.BasketsGone }, TheTeam(both));

            var dead = new BarkStage();
            for (byte basket = 0; basket < 2; basket++) Porter(dead, GameplayEventType.SpecialPartBroken, basket);
            Porter(dead, GameplayEventType.SpecialKilled);
            dead.Seconds(5f);
            Assert.AreEqual(new[] { Bark.PorterDead }, TheTeam(dead), "Nobody is left to be pushed.");
        }

        [Test]
        public void SomebodyWhoComesLateSeesWhichBasketIsGone()
        {
            var stage = new BarkStage();
            stage.Put(0, 7, SpecialKind.Porter, new Vector3(6f, 0f, -15f));
            stage.Known[0].OtherPartHealth = 120;
            stage.Ticks(1);
            Porter(stage, GameplayEventType.SpecialPartBroken, 1);
            stage.Seconds(4f);
            Assert.AreEqual(new[] { Bark.BasketsGone }, TheTeam(stage));
        }

        // Places ------------------------------------------------------------------------------------------

        [Test]
        public void TheWardTellsItsStoryByPlaces()
        {
            var stage = new BarkStage { Journey = { Stage = 1, StageCount = 4, SafeLeft = -1f, VoteLeft = -1f } };
            stage.Place.Exit = new StageExit { Breaker = new Vector3(0f, 0f, 60f), Door = new Vector3(0f, 0f, 90f), Room = new Bounds(new Vector3(0f, 1f, 95f), new Vector3(10f, 4f, 10f)) };
            int[] Told() => stage.Of(Bark.Announce).Select(s => stage.NumberOf(s)).ToArray();
            stage.Seconds(10f);
            Assert.AreEqual(new[] { 3 }, Told());
            stage.Doors[0].Mode = GateMode.Open;
            stage.Happens(GameplayEventType.GateOpened, target: 0);
            stage.Seconds(10f);
            Assert.AreEqual(new[] { 3, 4 }, Told());
            stage.Doors[1].Mode = GateMode.Open;
            stage.Happens(GameplayEventType.GateOpened, target: 1);
            stage.Seconds(60f);
            Assert.AreEqual(new[] { 3, 4 }, Told());
            stage.Team[5].Position = new Vector3(0f, 0f, 40f);
            stage.Seconds(5f);
            Assert.AreEqual(new[] { 3, 4, 5 }, Told());
        }

        [Test]
        public void SomebodyWhoComesLateMissesWhatHasBeenTold()
        {
            var stage = new BarkStage { Now = { Tick = 9000 }, Journey = { Stage = 0, StageCount = 4, SafeLeft = -1f, VoteLeft = -1f } };
            stage.Place.Exit = new StageExit { Breaker = new Vector3(0f, 0f, 300f) };
            stage.Doors[0].Mode = GateMode.Open;
            stage.Seconds(10f);
            stage.Happens(GameplayEventType.GateOpened, target: 1);
            stage.Seconds(10f);
            Assert.IsEmpty(stage.Of(Bark.Announce));
        }

        [Test]
        public void TheDoorIsOpenedEnteredAndShut()
        {
            var stage = new BarkStage { Now = { Phase = MatchPhase.Holdout, HoldoutSeconds = 60f, PhaseTimeLeft = 14f }, Journey = { Stage = 0, StageCount = 4, SafeLeft = -1f, VoteLeft = -1f } };
            stage.Place.Exit = new StageExit { Breaker = Vector3.zero, Door = new Vector3(0f, 0f, 20f), Room = new Bounds(new Vector3(0f, 1f, 25f), new Vector3(10f, 4f, 10f)) };
            stage.Seconds(2f);
            Assert.AreEqual(new[] { Bark.AlmostThere }, stage.Said.Where(IsOfTheTeam).Select(s => s.Bark).ToArray());
            (stage.Now.PhaseTimeLeft, stage.Journey.DoorProgress) = (0f, 1f);
            stage.Seconds(3f);
            Assert.IsEmpty(stage.Of(Bark.SafeRoom));
            stage.Team[1].Position = new Vector3(0f, 0f, 22f);
            stage.Seconds(4f);
            Assert.AreEqual(Speaker.S2, stage.Of(Bark.SafeRoom).Single().Speaker);
            Assert.IsEmpty(stage.Of(Bark.CloseTheDoor));
            for (int id = 2; id < 5; id++) stage.Team[id].Position = new Vector3(id - 3f, 0f, 24f);
            stage.Seconds(4f);
            Assert.AreEqual(1, stage.Of(Bark.CloseTheDoor).Length);
        }

        // The boss ----------------------------------------------------------------------------------------

        [Test]
        public void TheFightAgainstTheBossIsToldInItsOrder()
        {
            var stage = new BarkStage { Now = { Phase = MatchPhase.Holdout }, Pace = PacingPhase.Holdout };
            stage.BringTheBoss();
            void Turns(BossAct act, byte number, GameplayEventType type)
            {
                stage.Said.Clear();
                (stage.Showman.Act, stage.Showman.Stage) = (act, number);
                stage.Happens(type, param: number, at: new Vector3(20f, 0f, 0f));
            }
            stage.Happens(GameplayEventType.RescueCalled, actor: 0);
            stage.Seconds(8f);
            Assert.AreEqual(new[] { 1 }, stage.Of(Bark.RadioAnswer).Select(s => stage.NumberOf(s)).ToArray(), "The one about the music.");

            Turns(BossAct.Arriving, 1, GameplayEventType.BossArrived);
            stage.Seconds(3f);
            stage.Showman.Act = BossAct.Roaming;
            stage.Seconds(13f);
            Assert.AreEqual(new[] { Bark.RadioWait, Bark.Greeting, Bark.SeeShowman, Bark.SeeShowman }, stage.Heard);
            Assert.AreNotEqual(stage.Said[2].Speaker, stage.Said[3].Speaker);

            Turns(BossAct.Shorted, 1, GameplayEventType.BossShorted);
            stage.Seconds(2f);
            Assert.AreEqual(new[] { Bark.Hurt, Bark.BossShoot }, stage.Heard);

            Turns(BossAct.Roaming, 1, GameplayEventType.BossSpeakerBroken);
            stage.Seconds(8f);
            Assert.AreEqual(new[] { Bark.SpeakerDown, Bark.Rage, Bark.BossEnraged }, stage.Heard.Take(3).ToArray());
            stage.Seconds(4f);
            Assert.AreEqual(1, stage.Of(Bark.RadioHalf).Length);

            Turns(BossAct.Dying, 3, GameplayEventType.BossKilled);
            stage.Seconds(9f);
            Assert.AreEqual(new[] { Bark.Death, Bark.BossDead, Bark.BossDead }, stage.Heard.Where(b => b != Bark.RadioWait).ToArray());
            Assert.AreEqual(Speaker.S6, stage.Of(Bark.BossDead)[0].Speaker, "He built the speakers.");
        }

        [Test]
        public void TheBossAnswersHisCreditorsOnce()
        {
            var stage = new BarkStage { Now = { Phase = MatchPhase.Holdout }, Pace = PacingPhase.Holdout, Showman = { Act = BossAct.Roaming, Stage = 1 } };
            stage.BringTheBoss();
            // Of all his taunts only this one speaks of money.
            void Lure(int id)
            {
                stage.Happens(GameplayEventType.WhistleBlown, actor: id, at: stage.Team[id].Position);
                stage.Seconds(31f);
            }
            Lure(0);
            Assert.AreEqual(Speaker.S1, stage.Of(Bark.BossLure).Single().Speaker);
            Assert.IsFalse(stage.Of(Bark.Taunt).Any(s => stage.NumberOf(s) == 2));
            Lure(4);
            Lure(5);
            Assert.AreEqual(new[] { Speaker.S1, Speaker.S5, Speaker.S6 }, stage.Of(Bark.BossLure).Select(s => s.Speaker).ToArray());
            Utterance debt = stage.Of(Bark.Taunt).Single(s => stage.NumberOf(s) == 2);
            Assert.That(SimTime.ToSeconds(debt.Start - stage.Of(Bark.BossLure)[1].Start), Is.InRange(1.5f, 4f));
        }

        [Test]
        public void TheLastWordComesAfterTimeHasStopped()
        {
            var lost = new BarkStage { Now = { Phase = MatchPhase.Holdout, HoldoutSeconds = 100f, PhaseTimeLeft = 90f } };
            lost.Happens(GameplayEventType.RescueCalled, actor: 0);
            lost.Seconds(0.5f);
            Assert.AreEqual(Bark.RadioAnswer, lost.Director.Others.Bark);
            lost.Now.Phase = MatchPhase.Ended;
            lost.Happens(GameplayEventType.MatchEnded, param: (byte)MatchResult.Lost);
            Assert.AreEqual(Bark.RadioLost, lost.Director.Others.Bark);

            var won = new BarkStage { Now = { Phase = MatchPhase.Boarding } };
            won.BringTheBoss();
            won.Seconds(1f);
            won.Now.Phase = MatchPhase.Ended;
            won.Happens(GameplayEventType.MatchEnded, param: (byte)MatchResult.Won);
            Assert.AreEqual(11, won.NumberOf(won.Director.Others));

            var next = new BarkStage { Now = { Phase = MatchPhase.SafeRoom } };
            next.Seconds(1f);
            next.Now.Phase = MatchPhase.Ended;
            next.Happens(GameplayEventType.MatchEnded, param: (byte)MatchResult.StageCleared);
            Assert.AreEqual(0u, next.Director.Others.Serial);
        }

        // Machines ----------------------------------------------------------------------------------------

        /// <summary>One machine draws every step, another one a picture now and then, and both say the same at the same step.</summary>
        [Test]
        public void SlowMachinesSayTheSame()
        {
            var random = new System.Random(5);
            var types = new[]
            {
                GameplayEventType.PickupTaken, GameplayEventType.HordeWarning, GameplayEventType.ZombieKilled, GameplayEventType.GateActivated, GameplayEventType.CabinetOpened,
                GameplayEventType.CardTaken, GameplayEventType.ReviveStarted, GameplayEventType.SurvivorDied, GameplayEventType.HealStarted, GameplayEventType.SpecialRevealed
            };
            var story = Enumerable.Range(0, 150).Select(i => new GameplayEvent
            {
                Type = types[random.Next(types.Length)], Tick = (uint)(120 + 200 * i + random.Next(200)), ActorId = random.Next(6), TargetId = random.Next(6),
                Param = (byte)random.Next(3), Position = new Vector3(random.Next(20), 0f, random.Next(20))
            }).ToArray();

            Utterance[] Play(Func<int> frame)
            {
                var stage = new BarkStage(certain: false, seed: 3);
                stage.Put(0, new Vector3(4f, 0f, 10f), ZombieMode.Wander);
                stage.Ticks(1);
                for (int next = 0; stage.Now.Tick < 32000;)
                {
                    stage.Now.Tick += (uint)frame();
                    for (; next < story.Length && story[next].Tick <= stage.Now.Tick; next++)
                        stage.Happens(story[next].Type, story[next].ActorId, story[next].TargetId, story[next].Param, story[next].Position, tick: story[next].Tick);
                    stage.See();
                }
                return stage.Said.ToArray();
            }

            Utterance[] smooth = Play(() => 1), slow = Play(() => random.Next(1, 7));
            Assert.Greater(smooth.Length, 50);
            Assert.AreEqual(smooth.Select(s => (s.Start, s.Speaker, s.Line)).ToArray(), slow.Select(s => (s.Start, s.Speaker, s.Line)).ToArray());
        }

        /// <summary>Between two of them a guest only guesses.</summary>
        [Test]
        public void WhatIsSaidFollowsTheStepsOfThePictures()
        {
            Assert.AreEqual(new NetSettings().SnapshotEveryTicks, BarkDirector.PictureTicks);
            var stage = new BarkStage(BarkStage.Lines(3, 1.43f));
            for (int i = 0; i < 40; i++)
            {
                stage.Happens(i % 2 == 0 ? GameplayEventType.HordeWarning : GameplayEventType.PickupTaken, actor: i % 6);
                stage.Ticks(101);
            }
            Assert.Greater(stage.Said.Count, 10);
            foreach (Utterance said in stage.Said) Assert.AreEqual((0u, 0u), (said.Start % BarkDirector.PictureTicks, said.End % BarkDirector.PictureTicks), said.Bark.ToString());
        }

        /// <summary>A guest knows to a centimetre where people stand. If the host took it more exactly, it would now and then pick somebody else.</summary>
        [Test]
        public void TheHostMeasuresNoFinerThanItsGuests()
        {
            var random = new System.Random(4);
            float Sent(float metres) => Mathf.RoundToInt(metres * 100f) * 0.01f;
            for (ulong seed = 1; seed <= 300; seed++)
            {
                BarkStage host = new BarkStage(seed: seed), guest = new BarkStage(seed: seed);
                for (int id = 0; id < 6; id++)
                {
                    // Everybody on the edge between two bands.
                    float far = host.Talk.nearBand * random.Next(1, 4) + 0.02f * ((float)random.NextDouble() - 0.5f), angle = 6.28f * (float)random.NextDouble();
                    Vector3 at = host.Team[id].Position = new Vector3(far * Mathf.Sin(angle), 0f, far * Mathf.Cos(angle));
                    guest.Team[id].Position = new Vector3(Sent(at.x), 0f, Sent(at.z));
                }
                foreach (BarkStage stage in new[] { host, guest })
                {
                    stage.Happens(GameplayEventType.HordeWarning, at: Vector3.zero);
                    stage.Seconds(1f);
                }
                Assert.AreEqual(host.Said.Single().Speaker, guest.Said.Single().Speaker, "Seed " + seed);
            }
        }

        /// <summary>The packet with the fall was lost and came again. That one shout is late, and nothing else.</summary>
        [Test]
        public void LateNewsDelaysNothingButItself()
        {
            Utterance[] Play(int late)
            {
                var stage = new BarkStage();
                uint fell = stage.Now.Tick;
                stage.Team[3].Life = LifeState.Downed;
                stage.Happens(GameplayEventType.GateActivated, actor: 1);
                stage.Ticks(late);
                stage.Happens(GameplayEventType.SurvivorDowned, target: 3, at: stage.Team[3].Position, tick: fell);
                stage.Ticks(1200 - late);
                return stage.Said.Where(IsOfTheTeam).ToArray();
            }
            Utterance[] inTime = Play(0), late = Play(25);
            Assert.AreEqual(new[] { Bark.Downed, Bark.GateOpening, Bark.HelpMe }, late.Take(3).Select(s => s.Bark).ToArray());
            Assert.That(late[0].Start - inTime[0].Start, Is.InRange(10u, 25u));
            Assert.AreEqual(inTime.Skip(1).Select(s => (s.Start, s.Speaker, s.Line)).ToArray(), late.Skip(1).Select(s => (s.Start, s.Speaker, s.Line)).ToArray());
        }

        /// <summary>Guests are told of a blow before their picture gets there. If they shouted then, the line might be free for one and not for the other.</summary>
        [Test]
        public void NewsBeforeItsTimeIsSaidInTime([Values(SpecialKind.Cable, SpecialKind.Porter)] SpecialKind kind)
        {
            (uint, Speaker, int)[] Play(uint at, uint early)
            {
                var stage = new BarkStage();
                stage.Happens(GameplayEventType.GateActivated, actor: 1);
                stage.Ticks((int)(at - early - stage.Now.Tick));
                stage.Happens(GameplayEventType.SpecialWindup, actor: 4, target: 7, param: (byte)kind, tick: at);
                stage.Ticks(240);
                return stage.Said.Where(IsOfTheTeam).Select(s => (s.Start, s.Speaker, s.Line)).ToArray();
            }
            var counts = new HashSet<int>();
            for (uint at = 230; at < 260; at++)
            {
                (uint, Speaker, int)[] host = Play(at, 0);
                counts.Add(host.Length);
                foreach (uint early in new uint[] { 1, 5, 12 }) Assert.AreEqual(host, Play(at, early), early + " steps before " + at);
            }
            Assert.AreEqual(2, counts.Count, "Too early for some of them, in time for the others.");
        }

        [Test]
        public void ALongBreakIsNotCaughtUpWith()
        {
            var stage = new BarkStage();
            stage.Fall(3);
            stage.Seconds(3f);
            stage.Now.Tick += 60 * 60 * 30;
            stage.Said.Clear();
            stage.Ticks(1);
            Assert.LessOrEqual(stage.Said.Count, 2);
            stage.Seconds(20f);
            Assert.That(stage.Of(Bark.HelpMe).Length, Is.InRange(1, 3));
        }

        [Test]
        public void TalkingAllocatesNothing()
        {
            var stage = new BarkStage(certain: false);
            stage.BringTheBoss();
            for (int i = 0; i < 20; i++) stage.Put(i, new Vector3(i, 0f, 12f), ZombieMode.Wander);
            BarkDirector director = stage.Director;
            GameplayEventType[] blows = { GameplayEventType.SpecialWindup, GameplayEventType.ShockArc, GameplayEventType.SurvivorThrown, GameplayEventType.SpecialPartBroken, GameplayEventType.SpecialKilled };
            void Play(uint from)
            {
                for (uint tick = from; tick < from + 6000; tick++)
                {
                    stage.Now.Tick = tick;
                    if (tick % 97 == 0) director.OnEvent(new GameplayEvent { Type = (GameplayEventType)(tick / 97 % 60), Tick = tick, ActorId = (int)(tick % 6), TargetId = (int)(tick % 5), Param = 1 }, stage);
                    if (tick % 89 == 0) director.OnEvent(new GameplayEvent { Type = blows[tick / 89 % blows.Length], Tick = tick, ActorId = (int)(tick % 6), TargetId = 7, Param = (byte)(tick / 89 % 8), Param2 = (byte)(tick / 89 % 2) }, stage);
                    director.Update(stage);
                }
            }
            Play(100);
            uint said = director.Team.Serial;
            Assert.That(() => Play(6100), Is.Not.AllocatingGCMemory());
            Assert.Greater(director.Team.Serial, said + 5);
        }
    }
}
