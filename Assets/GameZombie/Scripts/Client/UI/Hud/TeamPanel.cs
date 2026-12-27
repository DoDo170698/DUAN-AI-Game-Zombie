using System;
using GameZombie.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace GameZombie.Client
{
    /// <summary>H3: the five teammates, always in the order of their ids.</summary>
    internal sealed class TeamPanel : VisualElement
    {
        private enum Mood { None, Fine, Low, Downed, Reviving, Dead }
        private enum Speech { Unknown, None, Silent, Near, Radio }

        private sealed class Row
        {
            public VisualElement Box;
            public GzIcon Icon, Arrow, Voice;
            public Portrait Face;
            public Label Name, Bot, State;
            public GzBar Bar;
            public Mood Shown = Mood.None;
            public Speech Speaks;
            public (int, int) Numbers;
            public bool Watched, Leaving;
        }

        // Sits right above the player's own panel. A teammate who is fine needs a name and a bar only, so the row is short
        // and the view stays free; a row grows when it has something to say.
        private const float RowHeight = 38f, RowGap = 4f, CalmWidth = 188f, AboveOwnPanel = 152f;

        private readonly Row[] _rows = new Row[6];
        // Every downing starts with a different time, so the bar needs the first value of each.
        private readonly float[] _bleedoutFull = new float[6];

        public TeamPanel()
        {
            UiKit.At(this, left: 0f, bottom: AboveOwnPanel - RowGap);
            style.alignItems = Align.FlexStart;
        }

        /// <summary>While the microphone is on, its panel stands between this one and the player's own.</summary>
        public void StandAbove(bool microphone)
        {
            float bottom = microphone ? VoicePanel.Bottom + VoicePanel.Height : AboveOwnPanel - RowGap;
            if (style.bottom.value.value != bottom) style.bottom = bottom;
        }

        public void Refresh(HudContext hud)
        {
            for (int id = 0; id < hud.View.SurvivorCount; id++)
            {
                ref readonly SurvivorState mate = ref hud.View.Survivor(id);
                _bleedoutFull[id] = mate.Life == LifeState.Downed ? Mathf.Max(_bleedoutFull[id], mate.BleedoutLeft) : 0f;
                if (id == hud.PlayerId) continue;
                Refresh(_rows[id] ??= CreateRow(id), mate, id, hud);
            }
        }

        public float BleedoutShare(in SurvivorState survivor) =>
            _bleedoutFull[survivor.Id] > 0f ? survivor.BleedoutLeft / _bleedoutFull[survivor.Id] : 1f;

        private Row CreateRow(int id)
        {
            var row = new Row { Box = UiKit.Block(this, "gz-panel gz-row") };
            row.Box.style.height = RowHeight;
            row.Box.style.minWidth = CalmWidth;
            row.Box.style.marginBottom = RowGap;
            row.Box.style.paddingLeft = 6f;
            row.Box.style.paddingRight = 8f;
            row.Box.style.borderLeftWidth = row.Box.style.borderRightWidth = 4f;
            row.Box.Add(row.Face = new Portrait(RowHeight));
            row.Face.style.marginLeft = -6f;
            row.Face.style.marginRight = 6f;
            row.Face.Set(id);
            row.Icon = new GzIcon(Icon.Healthy, 22f);
            row.Box.Add(row.Icon);
            row.Name = UiKit.Text(row.Box, "t-small is-bold", UiText.Name(id));
            row.Name.AddToClassList("gz-name");
            row.Name.style.marginLeft = 8f;
            row.Name.style.flexGrow = 1f;
            // The waves of the microphone need some room on the right.
            row.Voice = new GzIcon(Icon.Mic, 18f);
            row.Voice.style.marginLeft = 8f;
            row.Voice.style.marginRight = 8f;
            row.Box.Add(row.Voice);
            row.Bot = UiKit.Text(row.Box, "t-small gz-tag", UiText.Bot);
            row.Bot.style.marginLeft = 8f;
            UiKit.Show(row.Bot, false);
            row.State = UiKit.Text(row.Box, "t-small is-right");
            row.State.style.marginLeft = 14f;
            row.Name.style.whiteSpace = row.State.style.whiteSpace = WhiteSpace.NoWrap;
            row.Arrow = new GzIcon(Icon.Arrow, 18f);
            row.Arrow.style.marginLeft = 6f;
            row.Box.Add(row.Arrow);
            row.Bar = UiKit.At(new GzBar(4f), left: 0f, right: 0f, bottom: 0f);
            row.Box.Add(row.Bar);
            return row;
        }

        /// <summary>The word beside a name: a bot plays, or soon will because the player touches nothing.</summary>
        internal static void Tag(Label tag, bool leaving)
        {
            tag.text = leaving ? UiText.LeavingTag : UiText.Bot;
            StyleColor colour = leaving ? Palette.Warn : new StyleColor(StyleKeyword.Null);
            tag.style.color = tag.style.borderLeftColor = tag.style.borderRightColor = tag.style.borderTopColor = tag.style.borderBottomColor = colour;
        }

        private void Refresh(Row row, in SurvivorState mate, int id, HudContext hud)
        {
            Mood mood = mate.Life == LifeState.Dead ? Mood.Dead
                : mate.Life == LifeState.Downed ? mate.ReviverId >= 0 ? Mood.Reviving : Mood.Downed
                : mate.Health < hud.Feel.lowHealthThreshold ? Mood.Low : Mood.Fine;
            // In a room somebody may take over this survivor at any time.
            string name = UiText.Name(id);
            if (row.Name.text != name) row.Name.text = name;
            bool leaving = UiText.IsLeaving(id);
            if (UiKit.Changed(ref row.Leaving, leaving)) Tag(row.Bot, leaving);
            bool bot = UiText.IsBot(id);
            UiKit.Show(row.Bot, leaving || bot);
            // A person's row keeps the place free, so that it does not become wider with every word.
            Speech speech = (hud.SpeakNear >> id & 1) != 0 ? Speech.Near : (hud.SpeakByRadio >> id & 1) != 0 ? Speech.Radio : bot || UiText.Room == null ? Speech.None : Speech.Silent;
            if (speech != row.Speaks)
            {
                row.Speaks = speech;
                UiKit.Show(row.Voice, speech != Speech.None);
                row.Voice.style.visibility = speech == Speech.Silent ? Visibility.Hidden : Visibility.Visible;
                row.Voice.Set(speech == Speech.Radio ? Icon.Radio : Icon.Mic, Palette.Action, progress: 2f / 3f);
            }
            if (mood != row.Shown)
            {
                row.Shown = mood;
                row.Name.style.maxWidth = mood == Mood.Fine ? 200f : 120f;
                row.Numbers = (-1, -1);
                Icon icon = mood == Mood.Dead ? Icon.Dead : mood == Mood.Reviving ? Icon.Reviving : mood == Mood.Downed ? Icon.Downed : Icon.Healthy;
                row.Icon.Set(icon, mood == Mood.Dead ? Palette.Line : mood == Mood.Reviving ? Palette.Action
                    : mood == Mood.Downed ? Palette.Danger : mood == Mood.Low ? Palette.Warn : Palette.Text);
                row.State.text = mood == Mood.Dead ? UiText.MateDead : mood == Mood.Reviving ? UiText.MateReviving
                    : mood == Mood.Low ? UiText.MateLowHealth : "";
                row.Box.style.opacity = mood == Mood.Dead ? 0.55f : 1f;
                row.Box.style.borderLeftColor = mood == Mood.Downed ? Palette.Danger : Color.clear;
                UiKit.Show(row.Arrow, mood == Mood.Downed);
                UiKit.Show(row.Bar, mood != Mood.Dead);
            }
            if (row.Watched != (hud.Spectating && hud.WatchedId == id))
            {
                row.Watched = !row.Watched;
                row.Box.style.borderRightColor = row.Watched ? Palette.Text : Color.clear;
            }
            row.Icon.style.opacity = mood == Mood.Downed ? hud.Pulse : 1f;
            switch (mood)
            {
                case Mood.Downed:
                    if (UiKit.Changed(ref row.Numbers, (Mathf.CeilToInt(mate.BleedoutLeft), hud.Metres(mate.Position))))
                        row.State.text = UiText.MateDowned(row.Numbers.Item1, row.Numbers.Item2);
                    row.Arrow.Set(Icon.Arrow, Palette.Text, angle: hud.Bearing(mate.Position));
                    row.Bar.Set(BleedoutShare(mate), Palette.Danger);
                    break;
                case Mood.Reviving:
                    row.Bar.Set(hud.View.Survivor(mate.ReviverId).ActionProgress, Palette.Action);
                    break;
                case Mood.Fine:
                case Mood.Low:
                    float health = (float)mate.Health / hud.View.Config.Survivor.maxHealth;
                    row.Bar.Set(health, mood == Mood.Low ? Palette.Danger : mate.Health <= hud.Hud.healthWarnThreshold ? Palette.Warn : Palette.Text, hud.Dt);
                    break;
            }
        }
    }
}
