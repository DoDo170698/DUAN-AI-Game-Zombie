using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>
    /// What to do about Bầu Sô now, as one survivor sees it (roguelite-run/04-game-design.md section 6.5): draw him into a ring
    /// of lights, give it power, and shoot the speaker that is open.
    /// </summary>
    internal sealed class BossGuide
    {
        private const int None = -1;
        // He is at a circle once he is this near to its edge. A little more has to change before the words do.
        private const float NearEdge = 4f, FarEdge = 6f, SameCircle = 3f;

        private int _spent, _his = None, _lure = None;

        /// <summary>The circle the goal is about, -1 when it is about none.</summary>
        public int Circle { get; private set; } = None;

        /// <summary>The stand of this match ends with him and not with a clock.</summary>
        public static bool Comes(IMatchView view) => view.Boss.State.Act != BossAct.None || view.Boss.CircleCount > 0 &&
            view.Config.Roguelite.enabled && view.Config.Boss.enabled && !RunRules.LeadsToSafeRoom(view);

        public Goal Evaluate(IMatchView view, int survivorId)
        {
            ref readonly BossState boss = ref view.Boss.State;
            Circle = None;
            NoteCircles(view, boss.Act);
            switch (boss.Act)
            {
                case BossAct.None:
                case BossAct.Arriving: return Goal.BossComes;
                case BossAct.Shorted: return Goal.BossShoot;
                case BossAct.Dying: return Goal.BossDown;
            }
            Circle = Lit(view);
            if (Circle >= 0) return Goal.BossLit;
            Circle = _his = HisCircle(view, view.Zombies.Get(boss.Slot).Position);
            // Who has him behind him cannot walk to the switch without taking him along.
            if (Circle >= 0) return boss.LouderId == survivorId && SomebodyElseStands(view, survivorId) ? Goal.BossKeep : Goal.BossSwitch;
            Circle = _lure = Next(view, boss.HintCircle, view.Survivor(survivorId).Position);
            return Circle >= 0 ? Goal.BossLure : Goal.BossHold;
        }

        /// <summary>One switch shorts him once: while its lights are still on afterwards there is nothing more to get from them.</summary>
        private void NoteCircles(IMatchView view, BossAct act)
        {
            for (int i = 0; i < view.Boss.CircleCount; i++)
            {
                if (view.Boss.Circle(i).Mode != CircleMode.Powered) _spent &= ~(1 << i);
                else if (act == BossAct.Shorted) _spent |= 1 << i;
            }
        }

        private int Lit(IMatchView view)
        {
            for (int i = 0; i < view.Boss.CircleCount; i++)
                if (view.Boss.Circle(i).Mode == CircleMode.Powered && (_spent & 1 << i) == 0) return i;
            return None;
        }

        /// <summary>The one he is in or almost in, if it can be switched on.</summary>
        private int HisCircle(IMatchView view, Vector3 his)
        {
            int nearest = None;
            float best = float.MaxValue, radius = view.Config.Boss.circleRadius;
            for (int i = 0; i < view.Boss.CircleCount; i++)
            {
                if (view.Boss.Circle(i).Mode != CircleMode.Ready) continue;
                float distance = Flat(view.Level.Circles[i].Center, his);
                if (distance >= best || distance > radius + (i == _his ? FarEdge : NearEdge)) continue;
                best = distance;
                nearest = i;
            }
            return nearest;
        }

        /// <summary>The one the match points out, otherwise the nearest that can be switched on.</summary>
        private int Next(IMatchView view, int hint, Vector3 from)
        {
            if (hint >= 0 && hint < view.Boss.CircleCount && view.Boss.Circle(hint).Mode == CircleMode.Ready) return hint;
            int nearest = None;
            float best = float.MaxValue;
            for (int i = 0; i < view.Boss.CircleCount; i++)
            {
                if (view.Boss.Circle(i).Mode != CircleMode.Ready) continue;
                float distance = Flat(view.Level.Circles[i].Center, from) - (i == _lure ? SameCircle : 0f);
                if (distance >= best) continue;
                best = distance;
                nearest = i;
            }
            return nearest;
        }

        private static bool SomebodyElseStands(IMatchView view, int survivorId)
        {
            for (int id = 0; id < view.SurvivorCount; id++) if (id != survivorId && view.Survivor(id).Life == LifeState.Healthy) return true;
            return false;
        }

        private static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;
    }
}
