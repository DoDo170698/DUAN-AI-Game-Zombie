using GameZombie.Host;
using GameZombie.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace GameZombie.Client
{
    /// <summary>
    /// The way to the circles of Bầu Sô, and what the others point at: a called mark can be seen through walls and says whose it
    /// is, one without a word is only a small sign for those who have the place in sight.
    /// </summary>
    internal sealed partial class MarkerLayer
    {
        // Above the head of an ordinary zombie, of the boss, and above a box on the ground.
        private const float OverHead = 2f, OverShowman = 3.4f, OverItem = 0.4f, ChestOfZombie = 1.2f;
        private const float MarkSize = 40f, CalledLift = 52f, SilentSize = 26f, SilentLift = 20f, NearOpacity = 0.55f, AimedOpacity = 0.35f;
        /// <summary>A mark on a wall must not be hidden by that wall.</summary>
        private const float OffTheWall = 0.3f;

        private readonly Marker[] _called = new Marker[6];
        private readonly GzIcon[] _silent = new GzIcon[6];

        private void CreateMarks()
        {
            for (int i = 0; i < _called.Length; i++)
            {
                Add(_silent[i] = UiKit.At(new GzIcon(Icon.Mark, SilentSize), 0f, 0f));
                _silent[i].Set(Icon.Mark, Palette.Text);
                UiKit.Show(_silent[i], false);
                Add(_called[i] = new Marker(MarkSize, 24f));
                UiKit.Show(_called[i], false);
            }
        }

        private void PointToFight(HudContext hud, Goal goal, Icon icon, Vector3 target, float quiet)
        {
            ref readonly BossState boss = ref hud.View.Boss.State;
            BossConfig config = hud.View.Config.Boss;
            int metres = hud.Metres(target);
            if (goal == Goal.BossShoot) _goal.Count(icon, Palette.Warn, Palette.Warn, boss.ActLeft / config.shortedSeconds, Mathf.CeilToInt(boss.ActLeft), metres);
            else if (goal == Goal.BossLit)
            {
                ref readonly CircleState circle = ref hud.View.Boss.Circle(hud.GoalCircle);
                _goal.Count(icon, Palette.Action, Palette.Action, circle.Left / config.circlePoweredSeconds, Mathf.CeilToInt(circle.Left), metres);
            }
            else
            {
                bool now = goal != Goal.BossLure || boss.HintCircle == hud.GoalCircle;
                Color color = now ? Palette.Warn : Palette.Text;
                _goal.Set(icon, color, color, -1f, -1, metres);
            }
            Put(_goal, hud, target, quiet, atHand: metres <= AtHandMetres);
        }

        private void RefreshMarks(HudContext hud)
        {
            for (int id = 0; id < _called.Length; id++)
            {
                MarkState mark = id < hud.View.SurvivorCount ? hud.View.Marks.Of(id) : default;
                bool any = mark.Kind != MarkKind.None, called = any && mark.Called;
                Vector3 at = any ? Above(hud.View, mark) : default;
                UiKit.Show(_called[id], called);
                if (called)
                {
                    Icon icon = mark.Kind == MarkKind.Zombie ? Icon.Target : mark.Kind == MarkKind.Place ? Icon.Mark
                        : hud.View.Pickup(mark.Slot).Kind == PickupKind.Medkit ? Icon.Medkit : hud.View.Pickup(mark.Slot).Kind == PickupKind.Gun ? Icon.Mark : Icon.Ammo;
                    _called[id].Set(icon, Palette.Text, Palette.Of((Speaker)id), mark.Left / hud.View.Config.Roguelite.markCalledSeconds, id == hud.PlayerId ? -1 : id, hud.Metres(at));
                    _called[id].Hush(Put(_called[id], hud, at, hud.Watched.AdsProgress > 0.5f ? AimedOpacity : NearOpacity, lift: CalledLift, stays: true));
                }
                bool silent = any && !called && InSight(hud, at, mark.Kind);
                if (silent)
                {
                    Vector2 position = Project(hud.Camera, at, out bool behind);
                    silent = !behind && position.x > ScreenMargin && position.y > ScreenMargin && position.x < layout.width - ScreenMargin && position.y < layout.height - ScreenMargin;
                    _silent[id].style.translate = new Translate(position.x - SilentSize * 0.5f, position.y - SilentSize * 0.5f - SilentLift);
                }
                UiKit.Show(_silent[id], silent);
            }
        }

        /// <summary>The picture of a zombie moves on between two reports of the match.</summary>
        private static Vector3 Above(IMatchView view, in MarkState mark)
        {
            if (mark.Kind == MarkKind.Pickup) return mark.Position + Vector3.up * OverItem;
            if (mark.Kind != MarkKind.Zombie) return mark.Position;
            ref readonly ZombieState zombie = ref view.Zombies.Get(mark.Slot);
            bool there = zombie.Mode != ZombieMode.Inactive && zombie.Generation == mark.Generation;
            bool boss = view.Boss.State.Act != BossAct.None && view.Boss.State.Slot == mark.Slot;
            return (there ? zombie.Position : mark.Position) + Vector3.up * (boss ? OverShowman : OverHead);
        }

        private static bool InSight(HudContext hud, Vector3 at, MarkKind kind)
        {
            Vector3 eye = hud.Camera.transform.position;
            if (kind == MarkKind.Zombie) at += Vector3.up * (ChestOfZombie - OverHead);
            else at = Vector3.MoveTowards(at, eye, OffTheWall);
            return !Physics.Linecast(eye, at, GameLayers.WorldMask);
        }
    }
}
