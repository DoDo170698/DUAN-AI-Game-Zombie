using UnityEngine;
using UnityEngine.UIElements;

namespace GameZombie.Client
{
    /// <summary>
    /// H18: the captions of <see cref="SoundCaptions"/>, at the right edge above the cards of the player. The arrow points to where the sound is:
    /// up is ahead, down is behind.
    /// </summary>
    internal sealed class SoundCaptionPanel : VisualElement
    {
        /// <summary>Clear of the row of cards, and of the cards on offer when they are open.</summary>
        private const float Top = 484f, RowHeight = 40f, RowGap = 4f, Widest = 480f;

        private sealed class Row
        {
            public readonly VisualElement Box;
            public readonly GzIcon Arrow = new GzIcon(Icon.Arrow, 24f);
            public readonly Label Words;
            public int Shown;

            public Row(VisualElement parent)
            {
                Box = UiKit.Block(parent, "gz-panel gz-row gz-heard");
                Box.style.minHeight = RowHeight;
                Box.style.marginTop = RowGap;
                Box.Add(Arrow);
                Words = UiKit.Text(Box, "t-body");
            }
        }

        private readonly Row[] _rows = new Row[SoundCaptions.Rows];

        public SoundCaptionPanel()
        {
            UiKit.At(this, right: 0f, top: Top, width: Widest, height: SoundCaptions.Rows * (RowHeight + RowGap));
            pickingMode = PickingMode.Ignore;
            style.alignItems = Align.FlexEnd;
            style.justifyContent = Justify.FlexEnd;
            for (int i = 0; i < _rows.Length; i++)
            {
                _rows[i] = new Row(this);
                UiKit.Show(_rows[i].Box, false);
            }
        }

        /// <param name="captions">Null shows none.</param>
        public void Refresh(HudContext hud, SoundCaptions captions)
        {
            int count = captions == null ? 0 : captions.Count;
            for (int i = 0; i < _rows.Length; i++)
            {
                Row row = _rows[i];
                UiKit.Show(row.Box, i < count);
                if (i >= count) continue;
                ref readonly SoundCaptions.Line line = ref captions[i];
                bool warns = SoundCaptions.Warns(line.Sound);
                if (UiKit.Changed(ref row.Shown, (int)line.Sound))
                {
                    row.Words.text = UiText.Heard(line.Sound);
                    row.Words.EnableInClassList("is-warn", warns);
                    row.Words.EnableInClassList("is-bold", warns);
                }
                row.Arrow.Set(Icon.Arrow, warns ? Palette.Warn : Palette.Text, angle: hud.Bearing(line.Place));
            }
        }
    }
}
