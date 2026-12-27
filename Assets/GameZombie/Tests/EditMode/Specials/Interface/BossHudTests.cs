using System;
using System.Linq;
using GameZombie.Client;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;

namespace GameZombie.Tests
{
    /// <summary>What the HUD tells the team to do about Bầu Sô, as far as it needs no picture.</summary>
    public class BossHudTests
    {
        private static readonly Vector3 Nowhere = new Vector3(0f, 0f, 200f);

        /// <summary>Three circles in a row, 20 m apart, each with its switch 7 m to the north.</summary>
        private static HudStage Stage()
        {
            var match = new MatchFixture();
            LevelData level = match.Level.Copy();
            level.Circles = Enumerable.Range(0, 3).Select(i => new CircleDef
            {
                Id = i, Center = new Vector3(i * 20f, 0f, 100f), SwitchPosition = new Vector3(i * 20f, 1.2f, 107f)
            }).ToArray();
            var stage = new HudStage(match.Sim) { Level = level };
            for (int id = 0; id < stage.SurvivorCount; id++) stage.Place(id, level.Circles[0].Center);
            stage.AddBoss(Nowhere);
            return stage;
        }

        private static void Move(HudStage stage, Vector3 him)
        {
            BossState before = stage.Fight;
            CircleState[] circles = stage.Circles;
            stage.AddBoss(him, before.Act, before.Stage, 1f, before.ActLeft, before.LouderId);
            stage.Circles = circles;
            stage.Fight.HintCircle = before.HintCircle;
        }

        private static void Set(HudStage stage, int circle, CircleMode mode, float left = 0f) => stage.Circles[circle] = new CircleState { Mode = mode, Left = left };

        private static void All(HudStage stage, CircleMode mode, float left = 0f)
        {
            for (int i = 0; i < stage.CircleCount; i++) Set(stage, i, mode, left);
        }

        [Test]
        public void AStandWithoutHimKeepsItsClock()
        {
            var match = new MatchFixture();
            var stage = new HudStage(match.Sim);
            stage.OpenGates();
            stage.Now.Phase = MatchPhase.Holdout;
            Assert.AreEqual(Goal.Holdout, new ObjectiveTracker().Evaluate(stage, 0));
            Assert.IsFalse(BossGuide.Comes(stage));

            // Between the call and the moment he drives in.
            match.Sim.Config.Roguelite.enabled = match.Sim.Config.Boss.enabled = true;
            stage.Circles = new CircleState[3];
            Assert.AreEqual(Goal.BossComes, new ObjectiveTracker().Evaluate(stage, 0));
            stage.AddBoss(Nowhere, BossAct.Arriving);
            Assert.AreEqual(Goal.BossComes, new ObjectiveTracker().Evaluate(stage, 0));
            stage.Now.Phase = MatchPhase.Boarding;
            Assert.AreEqual(Goal.Board, new ObjectiveTracker().Evaluate(stage, 0));
        }

        [Test]
        public void TheGoalLeadsThroughOneRound()
        {
            HudStage stage = Stage();
            var tracker = new ObjectiveTracker();
            Vector3 ring = stage.Level.Circles[0].Center;
            void Expect(Goal goal, int circle, string why, int id = 0)
            {
                Assert.AreEqual(goal, tracker.Evaluate(stage, id), why);
                Assert.AreEqual(circle, tracker.Boss.Circle, why);
            }
            Expect(Goal.BossLure, 0, "He is far away.");
            Move(stage, ring + Vector3.forward * 9.5f);
            Expect(Goal.BossLure, 0, "Not there yet.");
            Move(stage, ring + Vector3.forward * 8.5f);
            Expect(Goal.BossSwitch, 0, "He is about to step into it.");
            Move(stage, ring + Vector3.forward * 10.5f);
            Expect(Goal.BossSwitch, 0, "One step back changes nothing.");
            Move(stage, ring + Vector3.forward * 11.5f);
            Expect(Goal.BossLure, 0, "He has gone again.");

            Move(stage, ring);
            stage.Fight.LouderId = 0;
            Expect(Goal.BossKeep, 0, "He would follow this one out of the circle.");
            Expect(Goal.BossSwitch, 0, "Somebody else has to go.", id: 1);
            for (int id = 1; id < stage.SurvivorCount; id++) stage.Survivors[id].Life = LifeState.Downed;
            Expect(Goal.BossSwitch, 0, "There is nobody else.");

            Set(stage, 0, CircleMode.Powered, 10f);
            Set(stage, 1, CircleMode.Cooling, 30f);
            Set(stage, 2, CircleMode.Cooling, 30f);
            Move(stage, Nowhere);
            Expect(Goal.BossLit, 0, "The lights are on and he is elsewhere.");
            stage.Fight.Act = BossAct.WaveWindup;
            Expect(Goal.BossLit, 0, "His wave changes nothing.");
            stage.Fight.Act = BossAct.Shorted;
            Expect(Goal.BossShoot, -1, "He is open.");
            stage.Fight.Act = BossAct.Roaming;
            Set(stage, 0, CircleMode.Powered, 1.5f);
            Expect(Goal.BossHold, -1, "These lights have shorted him once and will not do it again.");
            All(stage, CircleMode.Cooling, 12f);
            Expect(Goal.BossHold, -1, "None can be switched on.");
            All(stage, CircleMode.Ready);
            Expect(Goal.BossLure, 0, "And once more.");
            Set(stage, 0, CircleMode.Powered, 10f);
            Expect(Goal.BossLit, 0, "New power counts again.");
            stage.Fight.Act = BossAct.Dying;
            Expect(Goal.BossDown, -1, "It is over.");
        }

        [Test]
        public void ItLeadsToTheNearestCircleThatWorksWithoutJumping()
        {
            HudStage stage = Stage();
            var guide = new BossGuide();
            int At(float x)
            {
                stage.Place(0, new Vector3(x, 0f, 100f));
                Assert.AreEqual(Goal.BossLure, guide.Evaluate(stage, 0));
                return guide.Circle;
            }
            Assert.AreEqual(0, At(9f));
            Assert.AreEqual(0, At(11f), "Hardly nearer to the next one.");
            Assert.AreEqual(1, At(12f));
            Assert.AreEqual(1, At(9f), "And hardly nearer to the first.");
            Set(stage, 1, CircleMode.Burnt);
            Assert.AreEqual(0, At(9f));
            Assert.AreEqual(2, At(25f), "The one beside the player is burnt.");
            stage.Fight.HintCircle = 0;
            Assert.AreEqual(0, At(40f), "The match knows better where he is.");
            stage.Fight.HintCircle = 1;
            Assert.AreEqual(2, At(40f), "But not to one that does not work.");
        }

        [Test]
        public void EveryStepOfTheFightHasWordsAndAPlace()
        {
            HudStage stage = Stage();
            string[] words = Enum.GetValues(typeof(Goal)).Cast<Goal>().Where(ObjectiveTracker.IsBoss).Select(UiText.Objective).ToArray();
            Assert.AreEqual(8, words.Length);
            CollectionAssert.AllItemsAreUnique(words);
            Assert.IsTrue(words.All(w => w.Length > 5 && w.Length <= 37), "They stand on one plate: " + words.OrderByDescending(w => w.Length).First());
            foreach (Goal goal in new[] { Goal.BossLure, Goal.BossKeep, Goal.BossLit, Goal.BossSwitch, Goal.BossShoot, Goal.BossDown })
            {
                Assert.IsTrue(ObjectiveTracker.Target(stage, goal, out Vector3 place, out Icon icon, circle: 1), goal.ToString());
                Assert.AreNotEqual(Icon.None, icon, goal.ToString());
                if (goal <= Goal.BossLit) Assert.AreEqual(20f, place.x, 1e-3f, goal.ToString());
            }
            foreach (Goal goal in new[] { Goal.BossComes, Goal.BossHold }) Assert.IsFalse(ObjectiveTracker.Target(stage, goal, out _, out _), goal.ToString());
            // The goals of an ordinary match and of a stage must not have moved into the fight.
            Assert.IsFalse(new[] { Goal.InZone, Goal.GateGo, Goal.Holdout, Goal.Stand, Goal.None }.Any(ObjectiveTracker.IsBoss));
        }

        [Test]
        public void TheSwitchSaysWhyItDoesNothing()
        {
            Assert.AreEqual("Bật cầu dao", UiText.SwitchOf(CircleMode.Ready, 0));
            Assert.AreEqual("Vòng này đang có điện, còn 7 giây", UiText.SwitchOf(CircleMode.Powered, 7));
            Assert.AreEqual("Cầu dao đang nguội, còn 12 giây", UiText.SwitchOf(CircleMode.Cooling, 12));
            Assert.AreEqual("Cầu dao này cháy rồi", UiText.SwitchOf(CircleMode.Burnt, 0));
            Assert.AreEqual("Bật cầu dao", UiText.Prompt(InteractKind.ThrowSwitch, 0, Stage()));
            Assert.AreEqual("Đang bật cầu dao", UiText.Doing(HoldAction.ThrowSwitch, 0));
            Assert.IsNotNull(UiText.Reject(RejectReason.HoldsBreath, InteractKind.None), "Whoever cannot whistle is told why.");
        }

        [Test]
        public void NamesFitIntoTheSentences()
        {
            Assert.AreEqual("Theo bạn", UiText.Follows(2, 2));
            Assert.AreEqual("Theo " + UiText.Name(3), UiText.Follows(3, 2));
            Assert.AreEqual("Đang nghe…", UiText.Follows(-1, 2));
            Assert.AreEqual("Bạn đã bật cầu dao", UiText.NoticeSwitch(0, 0));
            Assert.AreEqual(UiText.Name(4) + " đã bật cầu dao", UiText.NoticeSwitch(4, 0));
            Assert.AreEqual("Ông Gác phát hiện bạn!", UiText.NoticeGuard(0, 0));
            Assert.AreEqual("Ông Gác phát hiện " + UiText.Name(1) + "!", UiText.NoticeGuard(1, 0));
        }

        [Test]
        public void ThePlayerIsRemindedOfHimOnlyUntilHeIsBeaten()
        {
            // The hint about a kind is kept in the settings; a kind the settings do not know would come back every time.
            foreach (SpecialKind kind in new[] { SpecialKind.Guard, SpecialKind.Showman })
            {
                GameSettings settings = GameSettings.Parse("{\"specialsLearned\":" + (1 << (int)kind) + "}", out _);
                Assert.AreEqual(1 << (int)kind, settings.specialsLearned, kind.ToString());
                Assert.IsNotEmpty(UiText.SpecialHints[(int)kind]);
            }
        }
    }
}
