using System.Collections;
using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>Bầu Sô, Ông Gác and marks on the tour.</summary>
    public sealed partial class UiTour
    {
        private IEnumerator StageBoss(MatchSession session)
        {
            IMatchView real = session.Runner.View;
            CombatHud hud = session.Hud;
            // A level without circles has no place for him.
            if (real.Level.Circles.Count == 0) yield break;
            CircleDef ring = real.Level.Circles[0];
            BossConfig config = real.Config.Boss;
            HudStage With(Vector3 him, BossAct act = BossAct.Roaming, int stage = 1, float health = 1f, float actLeft = 0f, int louder = -1)
            {
                var s = new HudStage(real);
                s.OpenGates();
                Vector3 way = ring.Center - ring.SwitchPosition;
                way.y = 0f;
                // The player stands at the switch and looks across the circle.
                s.Place(0, new Vector3(ring.SwitchPosition.x, ring.Center.y, ring.SwitchPosition.z) + way.normalized * 1.2f);
                s.Survivors[0].Yaw = Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg;
                s.Survivors[0].Pitch = 0f;
                s.AddBoss(him, act, stage, health, actLeft, louder);
                return s;
            }
            GameplayEvent Event(GameplayEventType type, int actor = -1, int target = 0, byte param = 0, float value = 0f) =>
                new GameplayEvent { Type = type, ActorId = actor, TargetId = target, Param = param, Value = value, Position = real.Level.BossSpawn };

            HudStage stage = With(real.Level.BossSpawn, BossAct.Arriving, actLeft: 2f);
            hud.OnGameplayEvent(Event(GameplayEventType.BossArrived));
            yield return Pose(hud, stage, "R-10-boss-arrives");
            stage = With(real.Level.BossSpawn, louder: 0);
            stage.Place(0, real.Level.BossSpawn);
            yield return Pose(hud, stage, "R-10-boss-lure");
            yield return Seconds(6f);
            yield return Pose(hud, With(ring.Center, louder: 2), "R-10-boss-at-circle");
            stage = With(ring.Center, louder: 0);
            stage.Survivors[0].Action = HoldAction.ThrowSwitch;
            stage.Survivors[0].ActionProgress = 0.6f;
            yield return Pose(hud, stage, "R-10-boss-throwing");
            stage = With(real.Level.BossSpawn, louder: 3);
            stage.Circles[0] = new CircleState { Mode = CircleMode.Powered, Left = 7.2f };
            stage.Circles[1] = stage.Circles[2] = new CircleState { Mode = CircleMode.Cooling, Left = 27.2f };
            hud.OnGameplayEvent(Event(GameplayEventType.SwitchThrown, 2));
            yield return Pose(hud, stage, "R-10-boss-lit");
            stage = With(ring.Center, BossAct.Shorted, 2, 0.62f, config.shortedSeconds * 0.7f, 3);
            stage.Circles[0] = new CircleState { Mode = CircleMode.Powered, Left = 6.1f };
            stage.Circles[1] = stage.Circles[2] = new CircleState { Mode = CircleMode.Cooling, Left = 26.1f };
            hud.OnGameplayEvent(Event(GameplayEventType.BossShorted, 2, param: 2, value: config.shortedSeconds));
            yield return Pose(hud, stage, "R-10-boss-shorted");
            stage = With(real.Level.BossSpawn, stage: 3, health: 0.4f, louder: 4);
            stage.Circles[0] = new CircleState { Mode = CircleMode.Cooling, Left = 11.4f };
            stage.Circles[1] = new CircleState { Mode = CircleMode.Burnt };
            stage.Circles[2] = new CircleState { Mode = CircleMode.Cooling, Left = 11.4f };
            hud.OnGameplayEvent(Event(GameplayEventType.BossSpeakerBroken, 0, param: 2));
            hud.OnGameplayEvent(Event(GameplayEventType.SwitchBurnt, 0, 1));
            yield return Pose(hud, stage, "R-10-boss-cooling-and-burnt");
            stage = With(ring.Center, BossAct.Dying, 3, 0f, 6f);
            hud.OnGameplayEvent(Event(GameplayEventType.BossKilled, 0, param: 3));
            yield return Pose(hud, stage, "R-10-boss-down");
        }

        private IEnumerator StageGuardAndMarks(MatchSession session)
        {
            IMatchView real = session.Runner.View;
            CombatHud hud = session.Hud;
            Transform eyes = session.Eyes.transform;
            Vector3 feet = real.Survivor(0).Position, ahead = Vector3.ProjectOnPlane(eyes.forward, Vector3.up).normalized, right = Vector3.Cross(Vector3.up, ahead);
            GameplayEvent Guard(GameplayEventType type, int slot, byte param = 0) =>
                new GameplayEvent { Type = type, ActorId = 0, TargetId = slot, Param = param, Value = real.Config.Specials.Guard.windupSeconds, Position = feet + ahead * 9f };

            var s = new HudStage(real);
            int guard = s.AddSpecial(SpecialKind.Guard, feet + ahead * 9f);
            hud.Staged = s;
            yield return Seconds(0.8f);
            hud.OnGameplayEvent(Guard(GameplayEventType.GuardAlerted, guard));
            hud.OnGameplayEvent(Guard(GameplayEventType.GuardWhistleStarted, guard));
            yield return Shot("R-11-guard-whistles", wait: false);
            hud.OnGameplayEvent(Guard(GameplayEventType.GuardWhistleEnded, guard, 1));
            yield return Pose(hud, s, "R-11-guard-cut");
            hud.OnGameplayEvent(Guard(GameplayEventType.GuardWhistleEnded, guard));
            yield return Pose(hud, s, "R-11-guard-finished");
            yield return Seconds(HintSeconds);

            s = new HudStage(real);
            s.Mark(1, s.AddSpecial(SpecialKind.Helmet, feet + ahead * 6f + right * 2f), true, 4.5f);
            s.Mark(2, s.AddSpecial(SpecialKind.Speaker, feet - ahead * 12f), true, 2f);
            s.Mark(0, s.AddSpecial(SpecialKind.Helmet, feet + ahead * 7f - right * 2.5f), false, 1.5f);
            hud.OnGameplayEvent(new GameplayEvent { Type = GameplayEventType.MarkPlaced, ActorId = 0, Param = (byte)MarkKind.Zombie });
            yield return Pose(hud, s, "R-12-marks");
        }
    }
}
