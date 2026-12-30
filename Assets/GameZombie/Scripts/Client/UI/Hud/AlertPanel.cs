using GameZombie.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace GameZombie.Client
{
    /// <summary>H6 and H7: one large alert, and short lines about the team.</summary>
    internal sealed partial class AlertPanel : VisualElement
    {
        private const float AlertSeconds = 3f, KeepImportantSeconds = 2f, BotCardsSeconds = 10f;

        private sealed class Notice
        {
            public VisualElement Box;
            public GzIcon Icon;
            public Label Text;
            public float Left;
            public bool Important;
        }

        private readonly VisualElement _alert, _lines;
        private readonly GzIcon _alertIcon, _arrow;
        private readonly Label _alertText;
        private readonly Notice[] _notices;
        private readonly float _noticeSeconds;
        private readonly GzBar _alertBar;
        private float _alertLeft, _alertWhole, _botCardsLeft;
        private Vector3 _hordePosition;
        private bool _pointing, _blockTold, _coverTold;

        public AlertPanel(HudConfig config)
        {
            UiKit.At(this, 0f, 0f, 0f);
            pickingMode = PickingMode.Ignore;
            _noticeSeconds = config.noticeSeconds;
            _alert = UiKit.Block(UiKit.CentredRow(this, 144f), "gz-panel is-solid gz-row");
            _alert.style.height = 56f;
            _alert.style.paddingLeft = _alert.style.paddingRight = 24f;
            _alertIcon = new GzIcon(Icon.Horde, 32f);
            _alertIcon.style.marginRight = 14f;
            _alert.Add(_alertIcon);
            _alertText = UiKit.Text(_alert, "t-button");
            _arrow = new GzIcon(Icon.Arrow);
            _arrow.style.marginLeft = 14f;
            _alert.Add(_arrow);
            _alertBar = UiKit.At(new GzBar(6f), left: 0f, right: 0f, bottom: 0f);
            _alert.Add(_alertBar);
            UiKit.Show(_alert, false);

            _lines = UiKit.At(UiKit.Block(this), top: 0f, right: 0f);
            _lines.style.alignItems = Align.FlexEnd;
            _notices = new Notice[config.noticeMaxLines];
            for (int i = 0; i < _notices.Length; i++)
            {
                var notice = new Notice { Box = UiKit.Block(_lines, "gz-panel gz-row") };
                notice.Box.style.height = 44f;
                notice.Box.style.marginBottom = 6f;
                notice.Box.style.paddingLeft = notice.Box.style.paddingRight = 14f;
                notice.Icon = new GzIcon();
                notice.Icon.style.marginRight = 10f;
                notice.Box.Add(notice.Icon);
                notice.Text = UiKit.Text(notice.Box, "t-small");
                UiKit.Show(notice.Box, false);
                _notices[i] = notice;
            }
        }

        /// <summary>The large alert is on the screen.</summary>
        public bool Alerting => _alertLeft > 0f;
        /// <summary>Something about the player himself stands in the place of the large alert.</summary>
        public bool GivesWay { get; set; }

        /// <param name="view">Null before the first picture of the match.</param>
        /// <returns>The interface sound the event deserves.</returns>
        public UiSound OnEvent(in GameplayEvent e, int playerId, IMatchView view)
        {
            if (e.Type == GameplayEventType.SpecialKilled && e.Param == (byte)SpecialKind.Guard) EndWhistle(e.TargetId);
            switch (e.Type)
            {
                case GameplayEventType.CabinetOpened:
                    Alert(UiText.AlertCabinet, Icon.Cabinet, Palette.Text, false);
                    return UiSound.Notice;
                case GameplayEventType.TeamCardTaken when view != null && view.Config.Cards.Find((CardId)e.Param) is CardDef card:
                    AddNotice(UiText.NoticeTeamCard(card.id), Icon.Loud + (int)card.group, Palette.Text, false);
                    return UiSound.Notice;
                // All bots pick at about the same time: one line for all of them.
                case GameplayEventType.CardTaken when view != null && e.ActorId >= 0 && !view.Survivor(e.ActorId).IsHuman:
                    if (_botCardsLeft > 0f) return UiSound.None;
                    _botCardsLeft = BotCardsSeconds;
                    AddNotice(UiText.NoticeBotCards, Icon.Tick, Palette.Text2, false);
                    return UiSound.Notice;
                // Somebody took a part of a hit. Whose health goes and whose does not says enough after the first time.
                case GameplayEventType.HitBlocked when e.Param == 1 && !_coverTold && (e.ActorId == playerId || e.Param2 == playerId):
                    _coverTold = true;
                    AddNotice(e.ActorId == playerId ? UiText.NoticeCovered(e.Param2) : UiText.NoticeCovering(e.ActorId), Icon.Close, Palette.Text, false);
                    return UiSound.Notice;
                case GameplayEventType.HitBlocked when e.Param == 0 && e.ActorId == playerId && !_blockTold:
                    _blockTold = true;
                    AddNotice(UiText.NoticeBlocked, Icon.Close, Palette.Text, false);
                    return UiSound.Notice;
                // The boss has an alert of his own.
                case GameplayEventType.SpecialKilled when e.ActorId >= 0 && e.Param != (byte)SpecialKind.Showman:
                    AddNotice(UiText.NoticeSpecialKilled(e.ActorId, (SpecialKind)e.Param, playerId), Icon.Target, Palette.Text, false);
                    return UiSound.Notice;
                case GameplayEventType.SpecialPartBroken when e.Param == (byte)SpecialKind.Speaker:
                    Alert(UiText.AlertSpeaker, Icon.Horde, Palette.Text, false, crossed: true);
                    if (view != null) _alertLeft = _alertWhole = view.Config.Specials.burstStunSeconds;
                    return UiSound.Notice;
                // The victim is the target; an actor of -1 means nobody did it.
                case GameplayEventType.SurvivorDowned when e.TargetId != playerId:
                    AddNotice(UiText.NoticeDowned(e.TargetId), Icon.Downed, Palette.Danger, true);
                    return UiSound.Danger;
                case GameplayEventType.SurvivorDied when e.TargetId != playerId:
                    AddNotice(UiText.NoticeDied(e.TargetId), Icon.Dead, Palette.Text2, true);
                    return UiSound.Danger;
                case GameplayEventType.SurvivorRevived:
                    AddNotice(UiText.NoticeRevived(e.ActorId, e.TargetId, playerId), Icon.Reviving, Palette.Action, false);
                    return UiSound.Notice;
                case GameplayEventType.HealStarted when e.TargetId == playerId && e.ActorId != playerId:
                    AddNotice(UiText.NoticeHealingYou(e.ActorId), Icon.Medkit, Palette.Text, false);
                    return UiSound.Notice;
                case GameplayEventType.GateOpened:
                    Alert(view != null && view.Level.Exit.Exists && view.Level.Exit.GateId >= 0 ? UiText.GateIsOpen : UiText.GateOpened(e.TargetId), Icon.Gate, Palette.Text, false);
                    return UiSound.Notice;
                case GameplayEventType.HordeWarning:
                    Alert(UiText.AlertHorde, Icon.Horde, Palette.Danger, true);
                    // With several directions the position is only the largest group, so no arrow pretends otherwise.
                    _pointing = e.Param == 1;
                    _hordePosition = e.Position;
                    return UiSound.None;
                // One event for every side; the signs at the edge of the screen show where each of them is.
                case GameplayEventType.BellRung when e.Param == 0:
                    Alert(UiText.AlertBell(Mathf.CeilToInt(e.Value), e.Param2), Icon.Horde, Palette.Warn, false);
                    _pointing = e.Param2 == 1;
                    _hordePosition = e.Position;
                    return UiSound.None;
                case GameplayEventType.HornStarted:
                    AddNotice(UiText.NoticeHorn(e.ActorId, playerId), Icon.Loud, Palette.Warn, false);
                    return UiSound.None;
                case GameplayEventType.KaraokeStarted:
                    AddNotice(UiText.NoticeKaraoke(e.ActorId, playerId), Icon.Loud, Palette.Warn, false);
                    return UiSound.None;
                case GameplayEventType.StashTaken:
                    AddNotice(UiText.NoticeStash(e.ActorId, playerId, e.Amount), Icon.Horde, Palette.Warn, false);
                    return UiSound.Notice;
                case GameplayEventType.RescueCalled:
                    Alert(view == null || !BossGuide.Comes(view) ? UiText.AlertRescueCalled : e.Amount > 0 ? UiText.AlertBossCalledLeftBehind : UiText.AlertBossCalled,
                        Icon.Radio, Palette.Text, false);
                    return UiSound.Notice;
                case GameplayEventType.StageHoldStarted:
                    Alert(e.Amount > 0 ? UiText.AlertStandLeftBehind : UiText.AlertStand, Icon.Horde, Palette.Text, false);
                    return UiSound.Notice;
                case GameplayEventType.SafeDoorOpened:
                    Alert(UiText.AlertSafeDoor, Icon.Gate, Palette.Action, false);
                    return UiSound.Notice;
                // Everybody feels better all at once; only numbers in a corner would tell why.
                case GameplayEventType.SafeDoorClosed:
                    Alert(UiText.AlertRest, Icon.Medkit, Palette.Action, false);
                    return UiSound.Notice;
                case GameplayEventType.RouteChosen when view != null:
                    AddNotice(UiText.NoticeRoad(e.Param == 0 ? view.Run.State.OfferA : view.Run.State.OfferB), Icon.Tick, Palette.Text, false);
                    return UiSound.Notice;
                case GameplayEventType.SurvivorReturned:
                    AddNotice(UiText.NoticeReturned(e.ActorId, (CardId)e.Param), Icon.Healthy, Palette.Action, true);
                    return UiSound.Notice;
                case GameplayEventType.RescueArrived:
                    Alert(UiText.AlertRescueArrived, Icon.Bus, Palette.Action, false);
                    return UiSound.Notice;
                default: return OnBossEvent(e, playerId, view);
            }
        }

        public void Tell(string text, bool good) => AddNotice(text, good ? Icon.Healthy : Icon.Downed, good ? Palette.Action : Palette.Warn, false);
        public void Announce(string text) => Alert(text, Icon.Healthy, Palette.Text, false);

        public void Refresh(HudContext hud)
        {
            _alertLeft -= hud.Dt;
            _botCardsLeft -= hud.Dt;
            UiKit.Show(_alert, _alertLeft > 0f && !GivesWay);
            UiKit.Show(_alertBar, _alertWhole > 0f);
            if (_alertWhole > 0f) _alertBar.Set(_alertLeft / _alertWhole, Palette.Text);
            UiKit.Show(_arrow, _pointing);
            if (_alertLeft > 0f && _pointing) _arrow.Set(Icon.Arrow, Palette.Text, angle: hud.Bearing(_hordePosition));
            foreach (Notice notice in _notices)
            {
                if (notice.Left <= 0f) continue;
                notice.Left -= hud.Dt;
                notice.Box.style.opacity = Mathf.Clamp01(notice.Left / 0.2f);
                if (notice.Left <= 0f) UiKit.Show(notice.Box, false);
            }
        }

        private void Alert(string text, Icon icon, Color color, bool danger, bool crossed = false)
        {
            _alertLeft = AlertSeconds;
            _alertWhole = 0f;
            _pointing = false;
            _alertText.text = text;
            _alertText.EnableInClassList("is-danger-text", danger);
            _alertText.style.fontSize = danger ? 28f : new StyleLength(StyleKeyword.Null);
            _alertIcon.Set(icon, color, crossed: crossed);
        }

        private void AddNotice(string text, Icon icon, Color color, bool important)
        {
            // Oldest line first, but a downed or dead teammate stays readable for a while.
            Notice chosen = null, fallback = _notices[0];
            foreach (Notice notice in _notices)
            {
                if (notice.Left < fallback.Left) fallback = notice;
                bool kept = notice.Important && notice.Left > _noticeSeconds - KeepImportantSeconds;
                if (!kept && (chosen == null || notice.Left < chosen.Left)) chosen = notice;
            }
            chosen ??= fallback;
            chosen.Text.text = text;
            chosen.Icon.Set(icon, color);
            chosen.Left = _noticeSeconds;
            chosen.Important = important;
            chosen.Box.style.opacity = 1f;
            chosen.Box.SendToBack();
            UiKit.Show(chosen.Box, true);
        }
    }
}
