using System;
using GameZombie.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace GameZombie.Client
{
    /// <summary>H4 and H5: what to do now, and the clock or gate that goes with it.</summary>
    internal sealed class ObjectivePanel : VisualElement
    {
        private const float FlashSeconds = 0.6f;
        private const int LastSeconds = 10;

        private readonly ObjectiveTracker _tracker = new ObjectiveTracker();
        private readonly VisualElement _plate, _panel;
        private readonly Label _goal, _clock, _zone;
        private readonly GzIcon _icon;
        private readonly GzBar _bar;
        private float _flashLeft;
        private int _keys = UiText.KeysVersion;
        private (Goal, int) _clockShown = (Goal.None, -1);
        private (int, int) _zoneShown = (-1, -1);
        private (Goal, int, int) _stageShown = (Goal.None, -1, -1);

        public event Action GoalChanged;
        public Goal Goal { get; private set; }

        public ObjectivePanel()
        {
            UiKit.At(this, 0f, 0f, 0f);
            pickingMode = PickingMode.Ignore;
            VisualElement top = UiKit.CentredRow(this, 0f);
            _goal = UiKit.Plate(top, "t-button");
            _plate = _goal.parent;
            _plate.parent.style.alignSelf = Align.Center;
            VisualElement row = UiKit.CentredRow(this, 64f);
            _panel = UiKit.Block(row, "gz-panel is-solid");
            _panel.style.height = 68f;
            _panel.style.paddingLeft = _panel.style.paddingRight = 20f;
            VisualElement line = UiKit.Block(_panel, "gz-row");
            line.style.flexGrow = 1f;
            line.style.justifyContent = Justify.Center;
            _icon = new GzIcon(Icon.Gate, 28f);
            _icon.style.marginRight = 12f;
            line.Add(_icon);
            _clock = UiKit.Text(line, "t-number");
            _zone = UiKit.Text(line, "t-small");
            _zone.style.marginLeft = 28f;
            _bar = new GzBar(8f);
            _bar.style.marginBottom = 8f;
            _panel.Add(_bar);
        }

        public void Refresh(HudContext hud)
        {
            IMatchView view = hud.View;
            Goal goal = _tracker.Evaluate(view, hud.WatchedId);
            hud.GoalCircle = _tracker.Boss.Circle;
            if (goal != Goal || _keys != UiText.KeysVersion)
            {
                _keys = UiText.KeysVersion;
                bool first = Goal == Goal.None, same = goal == Goal;
                // In the fight with the boss the words change with every step he takes; the plate lights up, but it does not ring.
                bool rings = !first && goal != Goal && goal != Goal.None && !(ObjectiveTracker.IsBoss(goal) && ObjectiveTracker.IsBoss(Goal));
                Goal = goal;
                _goal.text = UiText.Objective(goal);
                UiKit.Show(_plate.parent, goal != Goal.None);
                _flashLeft = first ? 0f : same ? _flashLeft : FlashSeconds;
                if (rings) GoalChanged?.Invoke();
            }
            _flashLeft -= hud.Dt;
            Color border = _flashLeft > 0f ? Palette.Warn : Palette.Text;
            _plate.style.borderTopColor = _plate.style.borderBottomColor = _plate.style.borderLeftColor = _plate.style.borderRightColor = border;

            if (RefreshStage(view, goal)) return;
            // Nobody waits for a clock while he is there, and his bar stands in its place.
            bool down = goal == Goal.BossDown, comes = goal == Goal.BossComes && view.Match.PhaseTimeLeft > 0f;
            if (ObjectiveTracker.IsFight(goal) && !comes)
            {
                UiKit.Show(_panel, false);
                return;
            }
            RescueConfig rescue = view.Config.Rescue;
            bool gate = goal == Goal.Gate1Wait || goal == Goal.Gate2Wait || goal == Goal.GateWait;
            bool boarding = view.Match.Phase == MatchPhase.Boarding, holdout = view.Match.Phase == MatchPhase.Holdout;
            UiKit.Show(_panel, gate || boarding || holdout);
            if (!gate && !boarding && !holdout) return;
            float left, whole, fill;
            if (gate)
            {
                int id = goal == Goal.Gate2Wait ? 1 : 0;
                float progress = view.Gate(id).Progress;
                whole = TeamCardRules.GateSeconds(view, id);
                left = (1f - progress) * whole;
                fill = progress;
                _icon.Set(Icon.Gate, Palette.Text, progress);
            }
            else
            {
                left = down ? view.Boss.State.ActLeft : view.Match.PhaseTimeLeft;
                whole = down ? view.Config.Boss.rescueDelaySeconds : holdout ? view.Match.HoldoutSeconds : rescue.boardingSeconds;
                fill = whole > 0f ? left / whole : 0f;
            }
            int seconds = Mathf.Max(0, Mathf.CeilToInt(left));
            bool last = boarding && seconds <= LastSeconds;
            if (UiKit.Changed(ref _clockShown, (goal, seconds)))
            {
                _clock.text = gate ? UiText.GateOpensIn(seconds) : comes ? UiText.BossIn(seconds) : holdout ? UiText.RescueIn(seconds) : UiText.LeavesIn(seconds);
                _clock.EnableInClassList("is-danger-text", last);
                UiKit.Show(_icon, gate);
                UiKit.Show(_zone, boarding);
                _panel.style.width = boarding ? 600f : 440f;
            }
            _clock.style.opacity = last ? hud.Pulse : 1f;
            _bar.Set(fill, last ? Palette.Danger : gate ? Palette.Action : Palette.Text);
            if (!boarding) return;
            int inside = 0, alive = 0;
            for (int i = 0; i < view.SurvivorCount; i++)
            {
                ref readonly SurvivorState s = ref view.Survivor(i);
                if (s.Life == LifeState.Dead) continue;
                alive++;
                if (RescueZone.Contains(view, s.Position)) inside++;
            }
            if (UiKit.Changed(ref _zoneShown, (inside, alive))) _zone.text = UiText.ZoneCount(inside, alive);
        }

        /// <summary>The door, who is still outside, and the clocks of the safe room.</summary>
        /// <returns>False when the panel shows something of an ordinary match.</returns>
        private bool RefreshStage(IMatchView view, Goal goal)
        {
            if (goal < Goal.Stand) return false;
            ref readonly RunViewState run = ref view.Run.State;
            int outside = 0;
            for (int bits = run.Outside; bits != 0; bits &= bits - 1) outside++;
            bool stand = goal == Goal.Stand, waits = goal == Goal.EnterRoom || goal == Goal.WaitForTeam, votes = goal == Goal.PickRoad && run.VoteLeft >= 0f;
            // Only a player alone has a safe room without a clock, and then the team card has its own.
            bool room = goal >= Goal.PickRoad, card = room && !votes && run.SafeLeft < 0f && view.Cards.Team.VoteLeft >= 0f;
            float left = stand ? view.Match.PhaseTimeLeft : votes ? run.VoteLeft : card ? view.Cards.Team.VoteLeft : run.SafeLeft;
            float whole = stand ? view.Match.HoldoutSeconds : votes ? view.Config.Run.routeVoteSeconds
                : card ? view.Config.Roguelite.aloneVoteWarnSeconds : view.Config.Run.safeRoomMaxSeconds;
            bool clock = stand || room && left >= 0f;
            UiKit.Show(_panel, clock || waits);
            UiKit.Show(_bar, clock);
            UiKit.Show(_icon, false);
            UiKit.Show(_zone, false);
            int seconds = clock ? Mathf.CeilToInt(left) : 0;
            if (UiKit.Changed(ref _stageShown, (goal, seconds, outside)))
            {
                _panel.style.width = 440f;
                _clock.style.opacity = 1f;
                _clock.EnableInClassList("is-danger-text", false);
                _clock.text = waits ? UiText.StillOutside(outside) : stand ? UiText.DoorOpensIn(seconds) : votes ? UiText.RoadClosesIn(seconds) : card ? UiText.TeamCardClosesIn(seconds) : UiText.GoesOnIn(seconds);
            }
            if (clock) _bar.Set(whole > 0f ? left / whole : 0f, Palette.Text);
            return true;
        }
    }
}
