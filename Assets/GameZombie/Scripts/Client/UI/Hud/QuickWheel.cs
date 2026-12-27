using GameZombie.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace GameZombie.Client
{
    /// <summary>
    /// The eight words around the aim, on enamel plates like the numbers of the houses. The middle stays free, for the player
    /// goes on shooting. Draws what QuickWheelLogic says and decides nothing.
    /// </summary>
    internal sealed class QuickWheel : VisualElement
    {
        /// <summary>The plates are wide, so the circle is a little wider than high.</summary>
        private const float Radius = 250f, Wider = 1.15f, PlateWidth = 252f, PlateHeight = 58f;
        private const float RingRadius = 84f, RingWidth = 3f, ArcWidth = 9f, TipTop = 104f, TipWidth = 420f;

        private readonly VisualElement[] _plates = new VisualElement[QuickWords.Count];
        private readonly Label _tip;
        private readonly VisualElement _ring;
        private (int Choice, bool Rests, int Keys) _shown = (-1, false, -1);
        private Vector2 _pointer;
        private QuickWord _choice;

        public QuickWheel()
        {
            UiKit.At(this, 0f, 0f, 0f, 0f);
            pickingMode = PickingMode.Ignore;
            VisualElement middle = UiKit.At(UiKit.Block(this, "gz-words"), width: 0f, height: 0f);
            middle.style.left = middle.style.top = Length.Percent(50f);
            _ring = UiKit.At(UiKit.Block(middle), width: 2f * (RingRadius + ArcWidth), height: 2f * (RingRadius + ArcWidth));
            _ring.style.left = _ring.style.top = -(RingRadius + ArcWidth);
            _ring.generateVisualContent += Draw;
            for (int i = 0; i < _plates.Length; i++)
            {
                QuickWord word = QuickWords.At(i);
                Vector2 way = QuickWheelLogic.Way(word);
                Label label = UiKit.Plate(middle, "t-button is-center", UiText.Word(word));
                VisualElement plate = _plates[i] = label.parent.parent;
                plate.AddToClassList("gz-word");
                UiKit.At(plate, width: PlateWidth, height: PlateHeight);
                plate.style.left = way.x * Radius * Wider - PlateWidth * 0.5f;
                plate.style.top = -way.y * Radius - PlateHeight * 0.5f;
            }
            VisualElement row = UiKit.At(UiKit.Block(middle), top: TipTop, width: TipWidth);
            row.style.left = -TipWidth * 0.5f;
            row.style.alignItems = Align.Center;
            _tip = UiKit.Text(row, "t-small is-plated is-center");
            UiKit.Show(this, false);
        }

        /// <returns>True when another word was chosen just now.</returns>
        public bool Refresh(QuickWheelLogic wheel)
        {
            bool open = wheel != null && wheel.IsOpen;
            UiKit.Show(this, open);
            if (!open)
            {
                _choice = QuickWord.None;
                return false;
            }
            bool rests = wheel.Rest > 0f, turned = UiKit.Changed(ref _pointer, wheel.Pointer), chosen = wheel.Choice != _choice && wheel.Choice != QuickWord.None;
            _choice = wheel.Choice;
            if (UiKit.Changed(ref _shown, ((int)_choice, rests, UiText.KeysVersion)))
            {
                turned = true;
                for (int i = 0; i < _plates.Length; i++)
                {
                    _plates[i].EnableInClassList("is-on", !rests && i == _choice - QuickWord.Go);
                    _plates[i].EnableInClassList("is-resting", rests);
                }
                _tip.text = rests ? UiText.WordsRest : _choice == QuickWord.None ? UiText.WordsPoint : UiText.WordsLetGo;
            }
            if (turned) _ring.MarkDirtyRepaint();
            return chosen;
        }

        private void Draw(MeshGenerationContext context)
        {
            Painter2D p = context.painter2D;
            Vector2 center = _ring.contentRect.center;
            p.lineWidth = RingWidth + 2f;
            p.strokeColor = Palette.Fade(Palette.Ink, 0.6f);
            Circle(p, center);
            p.lineWidth = RingWidth;
            p.strokeColor = Palette.Fade(Palette.Text, 0.7f);
            Circle(p, center);
            // Down is positive here.
            var to = new Vector2(_pointer.x, -_pointer.y);
            if (_choice != QuickWord.None)
            {
                float middle = (_choice - QuickWord.Go) * 360f / QuickWords.Count - 90f, half = 180f / QuickWords.Count;
                p.lineWidth = ArcWidth;
                p.strokeColor = Palette.Warn;
                p.BeginPath();
                p.Arc(center, RingRadius, Angle.Degrees(middle - half), Angle.Degrees(middle + half));
                p.Stroke();
            }
            p.fillColor = _choice == QuickWord.None ? Palette.Text : Palette.Warn;
            p.BeginPath();
            p.Arc(center + to * (RingRadius - 14f), 7f, Angle.Degrees(0f), Angle.Degrees(360f));
            p.Fill();
        }

        private static void Circle(Painter2D p, Vector2 center)
        {
            p.BeginPath();
            p.Arc(center, RingRadius, Angle.Degrees(0f), Angle.Degrees(360f));
            p.Stroke();
        }
    }
}
