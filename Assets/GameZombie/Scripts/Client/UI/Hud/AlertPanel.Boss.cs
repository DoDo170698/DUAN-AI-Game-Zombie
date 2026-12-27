using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>What the team has to hear about Bầu Sô, Ông Gác and the marks of the others.</summary>
    internal sealed partial class AlertPanel
    {
        /// <summary>The zombie whose whistle the alert counts down, -1 for none.</summary>
        private int _whistler = -1;

        private UiSound OnBossEvent(in GameplayEvent e, int playerId, IMatchView view)
        {
            switch (e.Type)
            {
                // He, his chorus and the whistle are loud enough without a sound of the interface.
                case GameplayEventType.BossArrived:
                    Alert(UiText.AlertBossHere, Icon.Loud, Palette.Danger, true);
                    PointTo(e.Position);
                    return UiSound.None;
                case GameplayEventType.BossChorus:
                    Alert(UiText.AlertBossChorus, Icon.Horde, Palette.Danger, true);
                    return UiSound.None;
                case GameplayEventType.BossShorted:
                    Alert(UiText.AlertBossShorted, Icon.Crack, Palette.Warn, false);
                    return UiSound.Notice;
                case GameplayEventType.BossSpeakerBroken when e.Param < BossConfig.Stages:
                    Alert(UiText.AlertSpeakerBroken(BossConfig.Stages - e.Param), Icon.Loud, Palette.Text, false, crossed: true);
                    return UiSound.Notice;
                case GameplayEventType.BossKilled:
                    Alert(UiText.AlertBossDead, Icon.Bus, Palette.Action, false);
                    return UiSound.Notice;
                case GameplayEventType.SwitchThrown:
                    AddNotice(UiText.NoticeSwitch(e.ActorId, playerId), Icon.Lamp, Palette.Warn, false);
                    return UiSound.Notice;
                case GameplayEventType.SwitchBurnt when view != null:
                    AddNotice(UiText.NoticeSwitchBurnt(CirclesLeft(view, e.TargetId)), Icon.Crack, Palette.Danger, true);
                    return UiSound.Notice;
                case GameplayEventType.GuardAlerted:
                    AddNotice(UiText.NoticeGuard(e.ActorId, playerId), Icon.Eye, Palette.Danger, e.ActorId == playerId);
                    return UiSound.Danger;
                case GameplayEventType.GuardWhistleStarted:
                    Alert(UiText.AlertWhistle, Icon.Loud, Palette.Danger, true);
                    PointTo(e.Position);
                    _alertLeft = _alertWhole = e.Value;
                    _whistler = e.TargetId;
                    return UiSound.None;
                case GameplayEventType.GuardWhistleEnded when e.Param != 0:
                    EndWhistle(e.TargetId);
                    return UiSound.Notice;
                case GameplayEventType.GuardWhistleEnded:
                    _whistler = -1;
                    Alert(view == null ? UiText.AlertHorde : UiText.AlertWhistled(view.Config.Specials.guardCallDirections), Icon.Horde, Palette.Danger, true);
                    return UiSound.None;
                case GameplayEventType.MarkPlaced when e.ActorId == playerId: return UiSound.Click;
                case GameplayEventType.MarkPlaced when e.Param2 != 0: return UiSound.Notice;
                default: return UiSound.None;
            }
        }

        /// <summary>Somebody took his breath away, or his life, before he was done.</summary>
        private void EndWhistle(int slot)
        {
            if (_whistler < 0 || slot != _whistler) return;
            _whistler = -1;
            Alert(UiText.AlertWhistleCut, Icon.Loud, Palette.Action, false, crossed: true);
        }

        private void PointTo(Vector3 position)
        {
            _pointing = true;
            _hordePosition = position;
        }

        /// <summary>The picture may be older than the event.</summary>
        private static int CirclesLeft(IMatchView view, int burnt)
        {
            int left = 0;
            for (int i = 0; i < view.Boss.CircleCount; i++) if (i != burnt && view.Boss.Circle(i).Mode != CircleMode.Burnt) left++;
            return left;
        }
    }
}
