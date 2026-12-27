using UnityEngine;
using UnityEngine.UIElements;

namespace GameZombie.Client
{
    /// <summary>A bad line, and the countdown when nothing arrives any more (coop-network/04-ui-spec.md section 4). A good line shows nothing.</summary>
    internal sealed class LinePanel : VisualElement
    {
        private readonly VisualElement _sign, _bars, _lost;
        private readonly Label _signText, _lostText;
        private LineQuality _shown;
        private int _seconds = -1;

        public LinePanel()
        {
            this.StretchToParentSize();
            pickingMode = PickingMode.Ignore;
            _sign = UiKit.At(UiKit.Block(this, "gz-panel gz-row"), right: 0f, top: 804f, height: 44f);
            _sign.style.paddingLeft = 12f;
            _signText = UiKit.Text(_sign, "t-small");
            _bars = UiKit.Block(_sign);
            _bars.style.width = _bars.style.height = 44f;
            _bars.generateVisualContent += DrawBars;
            VisualElement box = _lost = UiKit.Block(UiKit.CentredRow(this, 140f), "gz-panel is-solid gz-row");
            box.style.height = 64f;
            box.style.paddingLeft = box.style.paddingRight = 28f;
            _lostText = UiKit.Text(box, "t-button is-warn");
            UiKit.Show(_sign, false);
            UiKit.Show(_lost, false);
        }

        /// <summary>The countdown takes the place of the large alert.</summary>
        public bool Reconnecting => _seconds >= 0;

        /// <param name="reconnectSeconds">-1 while packets arrive.</param>
        public void Set(LineQuality quality, int reconnectSeconds)
        {
            if (quality != _shown)
            {
                _shown = quality;
                _signText.text = quality == LineQuality.Bad ? UiText.LineBad : UiText.LineWeak;
                UiKit.Show(_sign, quality != LineQuality.Good);
                _bars.MarkDirtyRepaint();
            }
            if (reconnectSeconds == _seconds) return;
            _seconds = reconnectSeconds;
            _lostText.text = UiText.Reconnecting(reconnectSeconds);
            UiKit.Show(_lost, reconnectSeconds >= 0);
        }

        private void DrawBars(MeshGenerationContext context)
        {
            Painter2D p = context.painter2D;
            int full = _shown == LineQuality.Bad ? 1 : 2;
            Color colour = _shown == LineQuality.Bad ? Palette.Danger : Palette.Warn;
            for (int i = 0; i < 3; i++)
            {
                float left = 9f + i * 10f, height = 8f + i * 8f;
                p.fillColor = i < full ? colour : Palette.Fade(Palette.Line, 0.5f);
                p.BeginPath();
                p.MoveTo(new Vector2(left, 34f));
                p.LineTo(new Vector2(left, 34f - height));
                p.LineTo(new Vector2(left + 6f, 34f - height));
                p.LineTo(new Vector2(left + 6f, 34f));
                p.ClosePath();
                p.Fill();
            }
        }
    }
}
