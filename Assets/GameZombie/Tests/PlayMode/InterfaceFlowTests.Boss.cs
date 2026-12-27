using System.Collections;
using System.Linq;
using GameZombie.Client;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace GameZombie.Tests
{
    /// <summary>Bầu Sô, Ông Gác and marks on the screen (roguelite-run/04-game-design.md sections 5.3 and 6). Leaves a picture of each for the eye.</summary>
    public partial class InterfaceFlowTests
    {
        /// <summary>Of a screen 1080 units high: nothing may stand in the way of the aim.</summary>
        private const float FreeAroundTheAim = 180f;

        private Vector3 Ahead => Vector3.ProjectOnPlane(_session.Eyes.transform.forward, Vector3.up).normalized;

        /// <summary>The player stands at the switch of the first of three circles and looks across it, whatever the level has.</summary>
        private HudStage AtTheCircles()
        {
            Transform eyes = _session.Eyes.transform;
            Vector3 feet = Runner.View.Survivor(0).Position, right = Vector3.Cross(Vector3.up, Ahead);
            LevelData level = Runner.View.Level.Copy();
            level.Circles = Enumerable.Range(0, 3).Select(i => new CircleDef
            {
                Id = i, SwitchPosition = eyes.position + eyes.forward * 1.2f + right * (20f * i), Center = feet + Ahead * 8f + right * (20f * i)
            }).ToArray();
            level.BossSpawn = feet - Ahead * 30f;
            var stage = new HudStage(Runner.View) { Level = level };
            stage.OpenGates();
            return stage;
        }

        private Label Line(string text)
        {
            Label line = _session.Hud.Root.Query<Label>().ToList().FirstOrDefault(l => l.text == text && Visible(l));
            Assert.IsNotNull(line, "Not on the screen: " + text);
            return line;
        }

        private static bool IsWhole(Label line) =>
            line.MeasureTextSize(line.text, 0f, VisualElement.MeasureMode.Undefined, 0f, VisualElement.MeasureMode.Undefined).x <= line.contentRect.width + 1f;

        [UnityTest]
        public IEnumerator TheBossPanelFitsBetweenTheGoalAndTheAim([Values(false, true)] bool compact, [Values(false, true)] bool english)
        {
            _english = english;
            yield return Load();
            Runner.Paused = true;
            CombatHud hud = _session.Hud;
            yield return Compact(hud.Root, compact);
            HudStage stage = AtTheCircles();
            CircleDef ring = stage.Level.Circles[0];
            var panel = hud.Root.Q<BossPanel>();
            hud.Staged = stage;
            yield return null;
            yield return null;
            Assert.IsFalse(Visible(panel), "There is no boss yet.");

            float unit = hud.Root.worldBound.height / 1080f;
            void Fits(string alert)
            {
                Rect screen = hud.Root.worldBound, box = panel.Q(className: "gz-panel").worldBound, sign = panel.Q(className: "gz-boss-name").worldBound;
                Rect goal = Line(UiText.Objective(hud.Root.Q<ObjectivePanel>().Goal)).parent.worldBound, loud = Line(alert).parent.worldBound;
                Assert.IsTrue(Visible(panel));
                Assert.GreaterOrEqual(box.yMin, goal.yMax - unit, "The panel covers the goal.");
                Assert.GreaterOrEqual(loud.yMin, box.yMax - unit, "The alert covers the panel.");
                Assert.Less(loud.yMax, screen.center.y - FreeAroundTheAim * unit, "The circle around the aim stays free.");
                Assert.IsTrue(box.xMin >= screen.xMin && box.xMax <= screen.xMax && goal.xMin >= screen.xMin && goal.xMax <= screen.xMax);
                Assert.IsTrue(HasPicture(panel.Q(className: "gz-boss-name")), "No name");
                VisualElement[] lamps = panel.Query(className: "gz-lamp").ToList().ToArray();
                Assert.AreEqual(3, lamps.Length);
                foreach (VisualElement lamp in lamps)
                {
                    Assert.IsTrue(Visible(lamp) && HasPicture(lamp), "A lamp without a picture");
                    Assert.IsTrue(lamp.worldBound.xMin >= sign.xMax && lamp.worldBound.xMax <= box.xMax);
                }
                foreach (Label label in panel.Query<Label>().ToList().Where(Visible))
                {
                    Assert.IsTrue(IsWhole(label), label.text + " is cut off.");
                    Assert.IsTrue(label.worldBound.xMax <= sign.xMin + unit || label.worldBound.xMin >= sign.xMax - unit, label.text + " covers the name.");
                    Assert.LessOrEqual(label.worldBound.xMax, box.xMax);
                }
            }

            hud.OnGameplayEvent(new GameplayEvent { Type = GameplayEventType.BossArrived, ActorId = -1, Position = stage.Level.BossSpawn });
            for (int id = 0; id < stage.SurvivorCount; id++)
            {
                stage.AddBoss(ring.Center, louder: id);
                stage.Survivors[id].IsHuman = id == 0;
                yield return null;
                yield return null;
                Assert.IsTrue(Shows(UiText.Follows(id, 0)));
                Fits(UiText.AlertBossHere);
            }
            string size = compact ? "-720p" : "";
            yield return Picture(Shell, "boss-at-circle" + size);

            stage.AddBoss(ring.Center, BossAct.Shorted, 2, 0.6f, stage.Config.Boss.shortedSeconds * 0.7f, 3);
            stage.Circles[0] = new CircleState { Mode = CircleMode.Powered, Left = 8.1f };
            stage.Circles[1] = stage.Circles[2] = new CircleState { Mode = CircleMode.Cooling, Left = 28.1f };
            hud.OnGameplayEvent(new GameplayEvent { Type = GameplayEventType.BossShorted, ActorId = 2, Param = 2, Value = stage.Config.Boss.shortedSeconds });
            yield return null;
            yield return null;
            Assert.IsTrue(Shows(UiText.Objective(Goal.BossShoot)) && Shows("9") && Shows("29"));
            Fits(UiText.AlertBossShorted);
            yield return Picture(Shell, "boss-shorted" + size);

            stage.AddBoss(stage.Level.BossSpawn, stage: 3, health: 0.3f, louder: 4);
            stage.Circles[0] = new CircleState { Mode = CircleMode.Cooling, Left = 12.1f };
            stage.Circles[1] = new CircleState { Mode = CircleMode.Burnt };
            stage.Circles[2] = new CircleState { Mode = CircleMode.Cooling, Left = 12.1f };
            hud.OnGameplayEvent(new GameplayEvent { Type = GameplayEventType.BossSpeakerBroken, ActorId = 0, Param = 2 });
            hud.OnGameplayEvent(new GameplayEvent { Type = GameplayEventType.SwitchBurnt, ActorId = 0, TargetId = 1 });
            yield return null;
            yield return null;
            Assert.IsTrue(Shows(UiText.Objective(Goal.BossHold)) && Shows(UiText.NoticeSwitchBurnt(2)));
            Fits(UiText.AlertSpeakerBroken(1));
            yield return Picture(Shell, "boss-circles-cooling" + size);

            stage.AddBoss(ring.Center, BossAct.Dying, 3, 0f, 6f);
            hud.OnGameplayEvent(new GameplayEvent { Type = GameplayEventType.BossKilled, ActorId = 0, Param = 3 });
            yield return null;
            yield return null;
            Assert.IsFalse(Visible(panel), "He is dead.");
            Assert.IsTrue(Shows(UiText.AlertBossDead) && Shows(UiText.Objective(Goal.BossDown)));
            yield return Picture(Shell, "boss-down" + size);
        }

        [UnityTest]
        public IEnumerator TheSwitchSaysWhatItDoesAndWhen()
        {
            yield return Load();
            Runner.Paused = true;
            CombatHud hud = _session.Hud;
            HudStage stage = AtTheCircles();
            stage.Circles = new CircleState[3];
            hud.Staged = stage;
            yield return null;
            yield return null;
            Assert.IsFalse(Shows(UiText.SwitchOf(CircleMode.Ready, 0)), "Without him the lights are only lights.");

            stage.AddBoss(stage.Level.Circles[0].Center, louder: 2);
            yield return null;
            yield return null;
            Assert.IsTrue(Shows(UiText.Objective(Goal.BossSwitch)) && Shows(UiText.SwitchOf(CircleMode.Ready, 0)));
            yield return Picture(Shell, "switch-ready");
            foreach ((CircleMode mode, float left) in new[] { (CircleMode.Powered, 7.2f), (CircleMode.Cooling, 21.5f), (CircleMode.Cooling, 20.4f), (CircleMode.Burnt, 0f) })
            {
                stage.Circles[0] = new CircleState { Mode = mode, Left = left };
                yield return null;
                yield return null;
                Assert.IsTrue(Shows(UiText.SwitchOf(mode, Mathf.CeilToInt(left))), mode + " " + left);
            }
            yield return Picture(Shell, "switch-burnt");

            stage.Circles[0] = default;
            stage.Survivors[0].Action = HoldAction.ThrowSwitch;
            stage.Survivors[0].ActionProgress = 0.5f;
            yield return null;
            yield return null;
            Assert.IsTrue(Shows("Đang bật cầu dao"));
            yield return Picture(Shell, "switch-thrown");
        }

        [UnityTest]
        public IEnumerator TheWhistleOfTheGuardCountsDownUntilItIsCut()
        {
            yield return Load();
            Runner.Paused = true;
            CombatHud hud = _session.Hud;
            float windup = Runner.View.Config.Specials.Guard.windupSeconds;
            Vector3 place = Runner.View.Survivor(0).Position + Ahead * 4f;
            var stage = new HudStage(Runner.View);
            int slot = stage.AddSpecial(SpecialKind.Guard, place);
            hud.Staged = stage;
            yield return new WaitForSecondsRealtime(0.8f);
            Assert.IsTrue(Shows(UiText.SpecialHints[(int)SpecialKind.Guard]), "What he does is said before he does it.");

            GameplayEvent Tells(GameplayEventType type, byte param = 0) =>
                new GameplayEvent { Type = type, ActorId = 0, TargetId = slot, Param = param, Value = windup, Position = place };
            hud.OnGameplayEvent(Tells(GameplayEventType.GuardAlerted));
            hud.OnGameplayEvent(Tells(GameplayEventType.GuardWhistleStarted));
            yield return null;
            yield return null;
            Assert.IsTrue(Shows(UiText.AlertWhistle) && Shows(UiText.NoticeGuard(0, 0)));
            yield return Picture(Shell, "guard-whistles");
            hud.OnGameplayEvent(Tells(GameplayEventType.GuardWhistleEnded, 1));
            yield return null;
            yield return null;
            Assert.IsTrue(Shows(UiText.AlertWhistleCut) && !Shows(UiText.AlertWhistle));
            hud.OnGameplayEvent(Tells(GameplayEventType.GuardWhistleEnded));
            yield return null;
            yield return null;
            Assert.IsTrue(Shows(UiText.AlertWhistled(Runner.View.Config.Specials.guardCallDirections)));
            yield return Picture(Shell, "guard-called");
        }

        [UnityTest]
        public IEnumerator CalledMarksHaveAPlaceEvenBehindTheBack()
        {
            yield return Load();
            Runner.Paused = true;
            CombatHud hud = _session.Hud;
            Vector3 feet = Runner.View.Survivor(0).Position;
            var stage = new HudStage(Runner.View);
            hud.Staged = stage;
            yield return null;
            yield return null;
            Assert.IsFalse(Shows(UiText.DownedMarker(1, 12)));

            stage.Mark(1, stage.AddSpecial(SpecialKind.Helmet, feet - Ahead * 12f), true, 4f);
            stage.Mark(2, stage.AddSpecial(SpecialKind.Speaker, feet - Ahead * 14f), true, 3f);
            stage.Mark(0, stage.AddSpecial(SpecialKind.Helmet, feet + Ahead * 5f), false, 2f);
            yield return null;
            yield return null;
            Rect screen = hud.Root.worldBound;
            Rect first = Line(UiText.DownedMarker(1, 12)).worldBound, second = Line(UiText.DownedMarker(2, 14)).worldBound;
            foreach (Rect line in new[] { first, second }) Assert.IsTrue(line.xMin >= 0f && line.xMax <= screen.xMax && line.yMin > screen.center.y && line.yMax < screen.yMax);
            Assert.IsFalse(first.Overlaps(second), "Two marks behind the player stand side by side.");
            yield return Picture(Shell, "marks");

            stage.Marked[1] = stage.Marked[2] = default;
            yield return null;
            yield return null;
            Assert.IsFalse(Shows(UiText.DownedMarker(1, 12)) || Shows(UiText.DownedMarker(2, 14)));
        }
    }
}
