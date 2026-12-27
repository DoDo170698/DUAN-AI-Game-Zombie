using UnityEngine;
using UnityEngine.UIElements;

namespace GameZombie.Client
{
    /// <summary>What else is where the subtitles stand.</summary>
    internal enum SubtitlePlace { Hud, Spectating, Cards, Results }

    /// <summary>
    /// H17: what is being said, low in the middle. The team has the lower place, the loudspeakers, the radio and the boss the
    /// one above it, so a line never moves because somebody else speaks. Each has one row, however small the window is.
    /// </summary>
    internal sealed class SubtitlePanel : VisualElement
    {
        /// <summary>Clear of the panels of the player's health and ammunition.</summary>
        private const float SideMargin = 416f, Widest = 992f;
        private const float RowHeight = 38f, RowGap = 4f, FaceSize = 48f, TextMargin = 14f, FadeInSeconds = 0.12f, FadeOutSeconds = 0.2f;

        private sealed class Row
        {
            private readonly VisualElement _box;
            private readonly Portrait _face = new Portrait(FaceSize);
            private readonly Label _label;
            private readonly SubtitlePages _pages = new SubtitlePages();
            private Speaker _speaker;
            private uint _shown;
            private int _page;
            private float _room, _alpha;

            public Row(VisualElement parent)
            {
                _box = UiKit.Block(parent, "gz-panel gz-row");
                _box.style.maxWidth = Widest;
                _box.style.minHeight = RowHeight;
                _box.style.marginTop = RowGap;
                _box.style.opacity = 0f;
                _box.Add(_face);
                _label = UiKit.Text(_box, "t-body is-center is-wrapped");
                _label.enableRichText = true;
                _label.style.flexShrink = 1f;
                _label.style.marginLeft = _label.style.marginRight = TextMargin;
                _label.style.marginTop = _label.style.marginBottom = 4f;
            }

            /// <param name="room">For the whole row.</param>
            /// <returns>True while there is anything to see.</returns>
            public bool Refresh(in Subtitle line, float room, float dt)
            {
                if (line.IsUp && UiKit.Changed(ref _shown, line.Serial))
                {
                    _speaker = line.Speaker;
                    _face.Set((int)_speaker);
                    _room = room - 2f * TextMargin - (_face.IsUp ? FaceSize : 0f);
                    _pages.Set(line.Text, Fits);
                    _page = -1;
                }
                if (line.IsUp && UiKit.Changed(ref _page, _pages.At(line.Share))) _label.text = UiText.Subtitle(_speaker, _pages[_page]);
                float alpha = Mathf.MoveTowards(_alpha, line.IsUp ? 1f : 0f, dt / (line.IsUp ? FadeInSeconds : FadeOutSeconds));
                if (UiKit.Changed(ref _alpha, alpha)) _box.style.opacity = alpha;
                return alpha > 0f;
            }

            /// <summary>What cannot be measured is taken to fit; it would go on in the next row.</summary>
            private bool Fits(string words) =>
                !(_label.MeasureTextSize(UiText.Subtitle(_speaker, words), 0f, MeasureMode.Undefined, 0f, MeasureMode.Undefined).x > _room - 1f);
        }

        private readonly Row _others, _team;
        private int _place = -1;

        public SubtitlePanel()
        {
            UiKit.At(this, left: SideMargin, right: SideMargin);
            pickingMode = PickingMode.Ignore;
            style.alignItems = Align.Center;
            _others = new Row(this);
            _team = new Row(this);
        }

        /// <param name="speech">Null shows nothing.</param>
        public void Refresh(BarkVoices speech, SubtitlePlace place, float dt) => Refresh(speech?.Team ?? default, speech?.Others ?? default, place, dt);

        public void Refresh(in Subtitle team, in Subtitle others, SubtitlePlace place, float dt)
        {
            if (UiKit.Changed(ref _place, (int)place))
            {
                // Above the line about who is watched, below the buttons of the results, and between the large alert and the aim
                // while the cards lie below. Two rows with their faces just fit there.
                bool high = place == SubtitlePlace.Cards;
                style.top = high ? 206f : new StyleLength(StyleKeyword.Auto);
                style.bottom = high ? new StyleLength(StyleKeyword.Auto) : place == SubtitlePlace.Spectating ? 76f : place == SubtitlePlace.Results ? 12f : 0f;
            }
            float room = parent.resolvedStyle.width - 2f * SideMargin;
            room = room > 0f ? Mathf.Min(room, Widest) : Widest;
            bool any = _team.Refresh(team, room, dt);
            any |= _others.Refresh(others, room, dt);
            UiKit.Show(this, any);
        }
    }
}
