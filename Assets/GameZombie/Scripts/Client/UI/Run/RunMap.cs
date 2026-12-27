using GameZombie.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace GameZombie.Client
{
    /// <summary>The map of a run: what lies behind the team, where it is, the road it takes now and who waits at the end. As wide as its parent.</summary>
    internal sealed class RunMap : VisualElement
    {
        private readonly VisualElement _here;
        private readonly VisualElement[] _roads = new VisualElement[RunMapLayout.Roads.Length];
        private readonly VisualElement[] _places = new VisualElement[RunMapLayout.Spots.Length], _done = new VisualElement[RunMapLayout.Spots.Length];
        private readonly string[] _placeClasses = new string[RunMapLayout.Spots.Length];
        private int _current = -1;
        private float _grown = -1f;

        public RunMap()
        {
            pickingMode = PickingMode.Ignore;
            // A share of the width of the parent, so the height always follows the width.
            style.paddingTop = Length.Percent(100f * RunMapLayout.Height / RunMapLayout.Width);
            VisualElement sheet = UiKit.Block(this, "gz-run-map");
            sheet.StretchToParentSize();
            for (int i = 0; i < _roads.Length; i++)
            {
                // The window opens from left to right; the ink behind it stays where it is.
                Rect place = RunMapLayout.Roads[i];
                _roads[i] = Put(sheet, "gz-run-window", place.x, place.y, place.width, place.height);
                UiKit.At(UiKit.Block(_roads[i], "gz-run-road-" + i), left: 0f, top: 0f, bottom: 0f);
            }
            PutMark(sheet, "gz-run-boss", RunMapLayout.Boss, RunMapLayout.BossSize);
            for (int i = 0; i < _done.Length; i++)
            {
                _places[i] = PutMark(sheet, "gz-run-place", RunMapLayout.Spots[i], RunMapLayout.PlaceSize);
                _done[i] = PutMark(sheet, "gz-run-done", RunMapLayout.Spots[i], RunMapLayout.DoneSize);
            }
            _here = PutMark(sheet, "gz-run-here", RunMapLayout.Starts[0], RunMapLayout.HereSize);
        }

        /// <param name="stage">Must fit the map.</param>
        /// <param name="won">The whole way lies behind the team.</param>
        public void Show(RunStage stage, RunConfig config, bool won)
        {
            int behind = won ? RunMapLayout.StageCount : stage.Stage;
            for (int i = 0; i < _roads.Length; i++) Open(i, i < behind ? 1f : 0f);
            for (int i = 0; i < _places.Length; i++)
            {
                // Nobody has chosen what comes after this stage.
                int of = i / 2;
                StagePlan plan = of <= stage.Stage ? RunPlanner.Stage(stage.Seed, of, stage.Choices, config) : default;
                string name = PlaceClass(i % 2 == 0 ? plan.First : plan.Second);
                if (_placeClasses[i] != null) _places[i].RemoveFromClassList(_placeClasses[i]);
                _places[i].AddToClassList(_placeClasses[i] = name);
                UiKit.Show(_done[i], of < behind);
            }
            _current = won ? -1 : stage.Stage;
            _grown = 0f;
            UiKit.Show(_here, !won);
            Vector2 start = RunMapLayout.Starts[stage.Stage];
            Move(_here, start, RunMapLayout.HereSize);
        }

        /// <summary>How much of the road of this stage is drawn, 0 to 1.</summary>
        public void Grow(float share)
        {
            share = Mathf.Clamp01(share);
            if (_current < 0 || share == _grown) return;
            _grown = share;
            Open(_current, share);
        }

        private void Open(int road, float share)
        {
            VisualElement window = _roads[road];
            UiKit.Show(window, share > 0.01f);
            if (share <= 0.01f) return;
            window.style.width = Length.Percent(100f * share * RunMapLayout.Roads[road].width / RunMapLayout.Width);
            window[0].style.width = Length.Percent(100f / share);
        }

        internal static string PlaceClass(RoutePiece piece) => piece == RoutePiece.None ? "gz-run-place-unknown" : "gz-run-place-" + (int)piece;

        private static VisualElement PutMark(VisualElement sheet, string classes, Vector2 center, float size) =>
            Put(sheet, "gz-run-mark " + classes, center.x - size * 0.5f, center.y - size * 0.5f, size, size);

        private static VisualElement Put(VisualElement sheet, string classes, float x, float y, float width, float height)
        {
            VisualElement element = UiKit.Block(sheet, classes);
            element.style.position = Position.Absolute;
            element.style.left = Length.Percent(100f * x / RunMapLayout.Width);
            element.style.top = Length.Percent(100f * y / RunMapLayout.Height);
            element.style.width = Length.Percent(100f * width / RunMapLayout.Width);
            element.style.height = Length.Percent(100f * height / RunMapLayout.Height);
            return element;
        }

        private static void Move(VisualElement mark, Vector2 center, float size)
        {
            mark.style.left = Length.Percent(100f * (center.x - size * 0.5f) / RunMapLayout.Width);
            mark.style.top = Length.Percent(100f * (center.y - size * 0.5f) / RunMapLayout.Height);
        }
    }
}
