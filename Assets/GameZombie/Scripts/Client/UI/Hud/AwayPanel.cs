using UnityEngine.UIElements;

namespace GameZombie.Client
{
    /// <summary>
    /// Asks whether the player is still there, and says that a bot plays for them meanwhile. It stands in the place of the
    /// large alert and ends above the roads out of a safe room.
    /// </summary>
    internal sealed class AwayPanel : VisualElement
    {
        private readonly VisualElement _box;
        private readonly Label _title, _tip;
        private bool _away;
        private int _seconds;

        public AwayPanel()
        {
            this.StretchToParentSize();
            pickingMode = PickingMode.Ignore;
            _box = UiKit.Block(UiKit.CentredRow(this, 140f), "gz-panel is-solid");
            _box.style.minHeight = 72f;
            _box.style.justifyContent = Justify.Center;
            _box.style.paddingLeft = _box.style.paddingRight = 28f;
            _title = UiKit.Text(_box, "t-button is-warn is-center");
            _tip = UiKit.Text(_box, "t-small is-center");
            UiKit.Show(_box, false);
        }

        public bool Shown => _away || _seconds > 0;

        /// <param name="away">A bot plays.</param>
        /// <param name="seconds">Until a bot takes over, 0 for no warning.</param>
        /// <returns>True when there is something new to say.</returns>
        public bool Set(bool away, int seconds)
        {
            if (away == _away && seconds == _seconds) return false;
            bool news = away && !_away || seconds > 0 && _seconds == 0;
            (_away, _seconds) = (away, seconds);
            UiKit.Show(_box, Shown);
            if (!Shown) return false;
            _title.text = away ? UiText.BotPlaysForYou : UiText.StillThere;
            _tip.text = away ? UiText.AnyKeyToReturn : UiText.BotPlaysIn(seconds);
            return news;
        }
    }
}
