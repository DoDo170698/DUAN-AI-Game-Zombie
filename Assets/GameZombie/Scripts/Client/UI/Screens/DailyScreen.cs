using System.Collections.Generic;
using System.Linq;
using GameZombie.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace GameZombie.Client
{
    /// <summary>
    /// The run of the day: what is left to do with it, and what the last ones have come to (roguelite-run/04-ui-spec.md section
    /// 7.3). The day may change while it is open.
    /// </summary>
    internal sealed class DailyScreen : GzScreen
    {
        private const long LookMs = 250;

        private readonly GameShell _shell;
        private readonly Label _day, _rules, _shared, _lost, _state, _practice, _next, _scoring, _failed;
        private readonly GzButton _go, _giveUp;
        private readonly ScoreTable _table;
        private (int, DailyState) _shown = (-1, default);

        public DailyScreen(GameShell shell)
        {
            _shell = shell;
            UiKit.KeepWidth(this, hasNarrow: true);
            style.backgroundColor = Palette.Ink;
            if (shell.MenuBackdrop != null) Add(new Backdrop(shell.MenuBackdrop, column: false, still: true));
            UiKit.Plate(UiKit.At(UiKit.Block(this, "gz-edge"), top: 72f), "t-title", UiText.DailyPlate);

            VisualElement board = UiKit.At(UiKit.Block(this, "gz-edge gz-daily__board"), top: 176f);
            UiKit.Block(board, "gz-route__paper").style.rotate = new Rotate(-0.6f);
            VisualElement words = UiKit.Block(board, "gz-board__words");
            _day = UiKit.Text(words, "t-title gz-route__ink");
            _rules = UiKit.Text(words, "t-small is-wrapped gz-route__ink", UiText.DailyRules(DailyRun.Variant.Apply(shell.Config)));
            _shared = UiKit.Text(words, "t-small is-wrapped gz-route__ink", UiText.DailyShared);
            _lost = UiKit.Text(words, "t-body is-wrapped gz-route__ink");
            _state = UiKit.Text(words, "t-body is-bold is-wrapped gz-route__ink");
            _practice = UiKit.Text(words, "t-body is-wrapped gz-route__ink", UiText.DailyPractice);
            _lost.style.marginTop = _state.style.marginTop = 12f;
            _next = UiKit.At(UiKit.Text(words, "t-small gz-route__ink"), left: 0f, bottom: 0f);

            _go = UiKit.Button(this, "", Go, "is-primary", UiSound.Start);
            _giveUp = UiKit.Button(this, UiText.DailyGiveUp, AskGiveUp);
            foreach (string name in new[] { "gz-edge", "gz-daily__go" }) _go.AddToClassList(name);
            foreach (string name in new[] { "gz-edge", "gz-daily__give-up" }) _giveUp.AddToClassList(name);
            FirstFocus = _go;
            Add(_table = new ScoreTable(shell.Config.Run.stages.Count));
            _scoring = UiKit.Text(this, "t-small is-second is-plated is-wrapped gz-daily__under", UiText.Scoring);
            _failed = UiKit.Text(this, "t-body is-danger-text is-plated is-wrapped gz-daily__under", UiText.ScoresFailed);
            UiKit.At(UiKit.Button(this, UiText.Back, shell.Menu.CloseTop, "gz-edge", UiSound.Back), top: 920f, width: 280f);
            Fill();
            schedule.Execute(() => Look()).Every(LookMs);
        }

        private DailyRuns Daily => _shell.Daily;

        /// <returns>True when something else is on the board now.</returns>
        private bool Look()
        {
            _next.text = UiText.DailyNext(Daily.LeftToday);
            if (_shown.Equals((Daily.Today, Daily.State))) return false;
            Fill();
            return true;
        }

        private void Fill()
        {
            int today = Daily.Today, stages = _shell.Config.Run.stages.Count;
            DailyState state = Daily.State;
            DailyRow lost = Daily.Lost;
            _shown = (today, state);
            _day.text = UiText.LongDay(today);
            if (JobCards.AreOn(_shell.Config)) _rules.text = UiText.DailyRules(DailyRun.Variant.Apply(_shell.Config)) + " · " + UiText.JobName(JobCards.SurvivorOf(DailyRun.JobOf(DailyRun.SeedOf(today, RunContent.Version))));
            _next.text = UiText.DailyNext(Daily.LeftToday);
            // Room for one of them. The points of a run of today that is lost are in that line already.
            bool lostToday = lost != null && lost.day == today;
            UiKit.Show(_rules, lost == null);
            // Whoever knows the way it goes needs the room for his points.
            UiKit.Show(_shared, lost == null && state == DailyState.Fresh);
            UiKit.Show(_lost, lost != null);
            if (lost != null) _lost.text = UiText.DailyLost(lost);
            UiKit.Show(_state, !lostToday);
            _state.text = state == DailyState.Fresh ? UiText.DailyFresh : state == DailyState.Waiting ? UiText.DailyWaits(Daily.Waiting, Daily.WaitingStage, stages, today)
                : UiText.DailyDone(Daily.OfToday, stages);
            UiKit.Show(_practice, state == DailyState.Done);
            _go.Title = state == DailyState.Fresh ? UiText.DailyGo : state == DailyState.Waiting ? UiText.DailyGoOn : UiText.DailyAgain;
            bool older = state == DailyState.Waiting && Daily.Waiting.day != today;
            if (!older && focusController?.focusedElement == _giveUp) _go.Focus();
            UiKit.Show(_giveUp, older);
            _giveUp.SetEnabled(older);
            _table.Show(_shell.Profile.Current, today);
            UiKit.Show(_failed, _shell.Profile.Failed);
            UiKit.Show(_scoring, !_shell.Profile.Failed);
        }

        private void Go()
        {
            // Midnight may have come since the player read what the button does.
            if (Look()) return;
            if (Daily.State != DailyState.Waiting) _shell.PlayDaily();
            else if (!_shell.ContinueDaily()) Fill();
        }

        /// <summary>It stands right below "go on", and nothing brings the run back.</summary>
        private void AskGiveUp()
        {
            if (Look() || Daily.Waiting == null) return;
            _shell.Menu.Open(new ConfirmDialog(UiText.DailyGiveUpAsk(Daily.Waiting), UiText.DailyGiveUpNote(Daily.Waiting), UiText.Stay, UiText.DailyGiveUp, _shell.Menu, GiveUp));
        }

        private void GiveUp()
        {
            Daily.GiveUp();
            Fill();
            _go.Focus();
        }

        public override bool TabLeavesLists => true;
        public override bool OnRow(int direction) => focusController?.focusedElement == _table && _table.Scroll(direction);
    }

    /// <summary>The scores of this machine, the newest day first. It takes the focus only while there is more than fits.</summary>
    internal sealed class ScoreTable : VisualElement
    {
        private const int RowsThatFit = 10;
        private const float RowHeight = 56f;

        private readonly int _stages;
        private readonly ScrollView _scroll = new ScrollView(ScrollViewMode.Vertical);
        private readonly Label _none;

        /// <param name="stages">Of a whole run.</param>
        public ScoreTable(int stages)
        {
            _stages = stages;
            foreach (string name in new[] { "gz-list", "gz-scores" }) AddToClassList(name);
            UiKit.Text(this, "t-label gz-scores__title", UiText.Scores);
            VisualElement head = UiKit.Block(this, "gz-row gz-scores__head");
            string[] names = { UiText.ColDay, UiText.ColScore, UiText.ColStages, UiText.ColResult, UiText.ColTime, UiText.ColDownsShort };
            for (int i = 0; i < names.Length; i++) UiKit.Text(head, "t-small is-second " + Columns[i], names[i]);
            _scroll.AddToClassList("gz-scroll");
            _scroll.AddToClassList("gz-scores__rows");
            _scroll.focusable = _scroll.verticalScroller.slider.focusable = false;
            Add(_scroll);
            _none = UiKit.Text(this, "t-body is-second is-center is-wrapped gz-scores__none", UiText.NoScores);
        }

        private static readonly string[] Columns =
            { "gz-scores__day", "gz-scores__score", "gz-scores__stages", "gz-scores__result", "gz-scores__time gz-wide-only", "gz-scores__downs is-right" };

        public void Show(PlayerProfile profile, int today)
        {
            IReadOnlyList<DailyRow> rows = profile.daily;
            DailyRow best = profile.Best;
            _scroll.Clear();
            foreach (DailyRow row in rows)
            {
                VisualElement line = UiKit.Block(_scroll, "gz-row gz-scores__row" + (row.day == today ? " is-today" : ""));
                VisualElement day = UiKit.Block(line, "gz-row " + Columns[0]);
                UiKit.Text(day, "t-button", UiText.ShortDay(row.day, today));
                if (row.day == today) UiKit.Text(day, "t-small", UiText.ScoreToday).style.marginLeft = 6f;
                VisualElement score = UiKit.Block(line, "gz-row " + Columns[1]);
                UiKit.Text(score, "t-button", UiText.Thousands(row.score));
                if (row == best)
                {
                    var star = new GzIcon(Icon.None, 20f);
                    star.Set(Icon.Star, Palette.Warn);
                    star.style.marginLeft = 10f;
                    star.style.marginRight = 4f;
                    score.Add(star);
                    UiKit.Text(score, "t-small is-warn", UiText.ScoreBest);
                }
                UiKit.Text(line, "t-body " + Columns[2], row.stages + "/" + _stages);
                UiKit.Text(line, "t-body " + Columns[3], UiText.DailyResult(row));
                UiKit.Text(line, "t-body " + Columns[4], UiText.Clock(row.seconds));
                UiKit.Text(line, "t-body " + Columns[5], row.downs.ToString());
            }
            UiKit.Show(_none, rows.Count == 0);
            bool scrolls = rows.Count > RowsThatFit;
            focusable = scrolls;
            EnableInClassList("gz-control", scrolls);
        }

        /// <returns>False at the ends, where the arrows go on to the next control.</returns>
        public bool Scroll(int direction)
        {
            Scroller bar = _scroll.verticalScroller;
            float at = Mathf.Clamp(bar.value + direction * RowHeight, bar.lowValue, bar.highValue);
            if (Mathf.Abs(at - bar.value) < 1f) return false;
            bar.value = at;
            return true;
        }
    }
}
