using System.Collections.Generic;
using GameZombie.Net;
using GameZombie.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace GameZombie.Client
{
    /// <summary>
    /// Section 4.4, with titles and cards (roguelite-run/04-ui-spec.md section 5), and at the end of a run with its points, its
    /// picture and what the player has unlocked (section 7). Copies its numbers when it opens; the match may end after that.
    /// </summary>
    internal sealed class ResultsScreen : GzScreen
    {
        private const long LockMs = 500, UnlockedMs = 600, SpeechMs = 100, WaitsForMs = 250;
        private const int MostPictures = 3;
        private const int WholeTeam = -1;
        /// <summary>The team did not get to the end of its last road.</summary>
        private const float LostRoad = 0.5f;
        private const float RowHeight = 72f;
        private static readonly float[] Widths = { 370f, 260f, 120f, 110f, 110f, 230f };
        /// <summary>A full hand may use the left part of the column behind it, whose numbers stand at the right.</summary>
        private const float HandWidth = 304f;

        private readonly VisualElement[] _rows;
        private readonly string[] _cards;
        /// <summary>The points of the run of the day, or the cards of the team.</summary>
        private readonly string _teamLine;
        private readonly Label _cardNames;
        private readonly int _playerId;
        private int _row = WholeTeam;

        /// <param name="stage">What the match was a stage of.</param>
        public ResultsScreen(GameShell shell, IMatchView view, int playerId, RunStage stage)
        {
            // The host may go while everybody reads this, and then the buttons are others.
            Again = () => new ResultsScreen(shell, view, playerId, stage);
            style.backgroundColor = new Color(Palette.Ink.r, Palette.Ink.g, Palette.Ink.b, 0.94f);
            style.alignItems = Align.Center;
            MatchState match = view.Match;
            bool won = match.Result == MatchResult.Won;
            VisualElement page = UiKit.Block(this);
            page.style.width = 1200f;
            bool hasMap = RunMapLayout.Fits(stage, view.Config.Run), daily = stage.Exists && shell.PlaysDaily, practice = daily && shell.Daily.Practice;
            if (practice) UiKit.Plate(UiKit.At(UiKit.Block(page), left: 0f, top: 28f), "t-label", UiText.PracticePlate);
            // The longest titles would reach under the map.
            UiKit.At(UiKit.Text(page, hasMap && !won ? "t-title" : "t-display", won ? UiText.Won : match.Reason == LossReason.TeamDown ? UiText.TeamDown : UiText.ZoneEmpty), left: 0f, top: hasMap && !won ? 124f : 84f);
            UiKit.At(UiKit.Text(page, "t-title is-second", won ? UiText.EscapedCount(match.EscapedCount) : UiText.TotalKills(match.ZombiesKilled)), left: 0f, top: 204f);

            if (hasMap)
            {
                VisualElement frame = UiKit.At(UiKit.Block(page), right: 0f, top: 20f, width: 500f);
                var map = new RunMap();
                frame.Add(map);
                map.Show(stage, view.Config.Run, won);
                map.Grow(LostRoad);
            }
            CardConfig cards = view.Config.Cards;
            _playerId = playerId;
            _rows = new VisualElement[view.SurvivorCount];
            _cards = new string[view.SurvivorCount];
            _teamLine = daily ? UiText.ScoreParts(shell.Daily.Score, practice) : UiText.TeamCardList(UiText.CardList(view.Cards.Team.Owned, cards));
            var stats = new SurvivorStats[view.SurvivorCount];
            var hands = new uint[view.SurvivorCount];
            for (int id = 0; id < stats.Length; id++) (stats[id], hands[id]) = (view.Survivor(id).Stats, view.Cards.Hand(id).Owned);
            float cardSize = CardCell.SizeFor(hands, cards, HandWidth);
            RunTitle[] titles = RunTitles.Choose(stats);

            VisualElement table = UiKit.At(UiKit.Block(page), left: 0f, top: 280f, width: 1200f);
            VisualElement head = UiKit.Block(table, "gz-row");
            head.style.height = 48f;
            Cells(head, "t-label is-second", null, UiText.ColName, UiText.ColCards, UiText.ColKills, UiText.ColDowns, UiText.ColRevives, UiText.ColOutcome);
            for (int id = 0; id < _rows.Length; id++)
            {
                int who = id;
                ref readonly SurvivorState s = ref view.Survivor(id);
                _cards[id] = UiText.CardList(UiText.Name(id), UiText.CardList(hands[id], cards));
                VisualElement row = _rows[id] = UiKit.Block(table, "gz-row", picked: true);
                row.style.height = RowHeight;
                row.style.borderTopWidth = 1f;
                row.style.borderTopColor = Palette.Fade(Palette.Line, 0.35f);
                row.RegisterCallback<PointerEnterEvent>(_ => Select(who));
                row.RegisterCallback<PointerLeaveEvent>(_ => Select(WholeTeam));
                VisualElement name = UiKit.Block(null), hand = UiKit.Block(null, "gz-row");
                UiKit.Text(name, "t-button gz-name", UiText.Name(id) + (id == playerId ? UiText.You : UiText.IsBot(id) ? " · " + UiText.Bot : ""));
                VisualElement title = UiKit.Block(name, "gz-row");
                var star = new GzIcon(Icon.None, 18f);
                star.Set(Icon.Star, Palette.Warn);
                star.style.marginRight = 6f;
                title.Add(star);
                UiKit.Text(title, "t-small is-warn", UiText.Title(titles[id]));
                CardCell.Lay(hand, hands[id], cards, cardSize);
                if (hands[id] == 0u) UiKit.Text(hand, "t-button is-second", UiText.None);
                Cells(row, "t-button", new[] { name, hand }, null, null, s.Stats.Kills.ToString(), s.Stats.TimesDowned.ToString(), s.Stats.RevivesDone.ToString(),
                    UiText.Outcome(s.Stats.Outcome));
                if (id == playerId)
                {
                    VisualElement mark = UiKit.At(UiKit.Block(row), left: 0f, top: 0f, bottom: 0f, width: 4f);
                    mark.style.backgroundColor = Palette.Text;
                }
                var icon = new GzIcon(Icon.None, 28f);
                icon.Set(s.Stats.Outcome == SurvivorOutcome.Escaped ? Icon.Bus : s.Stats.Outcome == SurvivorOutcome.LeftBehind ? Icon.Downed : Icon.Dead, Palette.Text2);
                UiKit.At(icon, right: 16f, top: 22f);
                row.Add(icon);
            }
            List<Moment> moments = shell.Moments.Best();
            bool tells = moments.Count > 0;
            _cardNames = UiKit.At(UiKit.Text(page, daily ? "t-body gz-score-line" : "t-body"), left: 16f, top: tells ? 766f : 776f);
            Select(WholeTeam);
            // Of the whole way, as far as this machine knows.
            double before = stage.Exists ? System.Math.Max(0d, shell.SecondsBefore) : 0d;
            Label time = UiKit.At(UiKit.Text(page, "t-number", UiText.MatchTime((int)(before + match.Elapsed))), top: tells ? 808f : 820f);
            UiKit.At(UiKit.Text(page, "t-number is-second", view.Run.State.StageCount > 0 ? UiText.RunSeed(view.Run.State) : UiText.MatchSeed(match.Seed)), right: 16f, top: tells ? 850f : 820f);
            // The moments take the left side, and the time goes to the seed.
            if (tells)
            {
                time.style.right = 16f;
                Tell(page, moments);
            }
            else time.style.left = 16f;

            VisualElement buttons = UiKit.At(UiKit.Block(page, "gz-row"), left: 0f, top: 896f, width: 1200f);
            buttons.style.justifyContent = Justify.Center;
            RoomSession room = shell.Rooms.Session;
            if (room == null || room.IsHost)
            {
                // After midnight the next run of the day is another one.
                string again = !daily ? UiText.PlayAgain : shell.Daily.Day == shell.Daily.Today ? UiText.DailyAgain : UiText.Daily;
                Offer(buttons, again, shell.Play, "is-primary", UiSound.Start).style.width = daily ? 360f : ButtonWidth;
                if (room != null) Offer(buttons, UiText.BackToLobby, shell.Rooms.ReturnToLobby);
            }
            else
            {
                Label waiting = UiKit.Text(buttons, "t-button is-second", UiText.WaitingForHost);
                waiting.style.marginRight = 48f;
                // The host may be another one by now, or somebody is just taking his place.
                schedule.Execute(() => waiting.text = shell.Rooms.WaitsFor).Every(WaitsForMs);
            }
            if (stage.Exists)
            {
                string ownName = shell.Settings.Current.playerName;
                TripSummary trip = TripSummary.Of(view, stage, playerId, titles, ownName == PlayerName.Default ? null : ownName, shell.SecondsBefore, daily ? shell.Daily : null, shell.Daily.Today);
                trip.Moments = moments;
                Offer(buttons, UiText.TripPicture, () => shell.Menu.Open(new PictureScreen(shell, trip)));
            }
            if (room == null) Offer(buttons, UiText.ToMenu, shell.ToMenu);
            else Offer(buttons, room.GoodBye, shell.AbandonMatch);
            var offers = buttons.Query<GzButton>().ToList();
            FirstFocus = offers[0];
            offers[offers.Count - 1].style.marginRight = 0f;
            // The last words of the match go on under the results.
            var subtitles = new SubtitlePanel();
            Add(subtitles);
            schedule.Execute(timer => subtitles.Refresh(shell.Speech, SubtitlePlace.Results, timer.deltaTime / 1000f)).Every(16);
            // Somebody may still be firing when this appears.
            foreach (GzButton offer in offers) offer.SetEnabled(false);
            schedule.Execute(() =>
            {
                foreach (GzButton offer in offers) offer.SetEnabled(true);
                if (shell.Menu.Top == this) offers[0].Focus();
            }).StartingIn(LockMs);
            ShowUnlocked(page, shell);
        }

        /// <summary>When, who and what: up to three lines, so that somebody who has recorded the run knows where to look.</summary>
        private void Tell(VisualElement page, List<Moment> moments)
        {
            VisualElement lines = UiKit.At(UiKit.Block(page), left: 16f, top: 802f, width: 880f);
            foreach (Moment moment in moments)
            {
                VisualElement line = UiKit.Block(lines, "gz-row gz-moment");
                UiKit.Text(line, "t-small is-bold is-warn gz-moment__time", UiText.Clock(moment.At));
                UiKit.Text(line, "t-small gz-name gz-moment__words", UiText.MomentLine(moment, _playerId));
            }
        }

        private const float ButtonWidth = 280f;
        private static GzButton Offer(VisualElement row, string text, System.Action clicked, string classes = "", UiSound sound = UiSound.Click)
        {
            GzButton button = UiKit.Button(row, text, clicked, classes, sound);
            button.style.width = ButtonWidth;
            button.style.marginRight = 24f;
            return button;
        }

        /// <summary>Below the buttons: what has become the player's on this way. The cards can be looked at from here.</summary>
        private static void ShowUnlocked(VisualElement page, GameShell shell)
        {
            (uint cards, bool hard) = shell.Unlocked;
            int job = shell.UnlockedJob;
            if (cards == 0u && !hard && job < 0) return;
            var strip = new VisualElement();
            strip.AddToClassList("gz-unlocked");
            page.Add(UiKit.At(strip, left: 0f, top: 984f));
            var names = new List<string>();
            CardId first = CardId.None;
            foreach (CardDef card in shell.Config.Cards.cards)
            {
                if ((cards & CardOffers.Bit(card.id)) == 0u) continue;
                if (first == CardId.None) first = card.id;
                if (names.Count < MostPictures) strip.Add(new CardCell(card, 44f));
                names.Add(UiText.Card(card.id));
            }
            if (job >= 0)
            {
                CardId second = JobCards.Card(shell.Config, job, true);
                if (names.Count < MostPictures) strip.Add(new CardCell(shell.Config.Cards.Find(second), 44f));
                names.Add(UiText.JobCardOpened(job, second));
            }
            if (hard) names.Add(UiText.Nights[RunVariant.Hard]);
            if (cards == 0u && job < 0)
            {
                var star = new GzIcon(Icon.None, 32f);
                star.Set(Icon.Star, Palette.Warn);
                strip.Add(star);
            }
            UiKit.Text(strip, "t-body is-bold gz-name gz-unlocked__names", shell.Profile.Failed ? UiText.UnlockedNotSaved : UiText.Unlocked(names));
            UiKit.Text(strip, "t-small is-second gz-unlocked__when", UiText.FromNextRun);
            if (cards != 0u)
            {
                strip.focusable = true;
                strip.AddToClassList("gz-control");
                UiKit.Text(strip, "t-button", UiText.Look);
                System.Action look = () =>
                {
                    UiSoundEvent.Send(strip, UiSound.Click);
                    shell.Menu.Open(new CollectionScreen(shell, first));
                };
                strip.RegisterCallback<ClickEvent>(_ => look());
                strip.RegisterCallback<NavigationSubmitEvent>(_ => look());
            }
            strip.style.visibility = Visibility.Hidden;
            strip.SetEnabled(false);
            // The last words of the match stand in the same place, and they go first.
            strip.schedule.Execute(() =>
            {
                bool speaks = shell.Speech != null && (shell.Speech.Team.IsUp || shell.Speech.Others.IsUp);
                if (!speaks && !strip.enabledSelf)
                {
                    strip.SetEnabled(true);
                    UiSoundEvent.Send(strip, UiSound.Notice);
                }
                strip.style.visibility = speaks ? Visibility.Hidden : Visibility.Visible;
            }).StartingIn(UnlockedMs).Every(SpeechMs);
        }

        public override bool ClosesOnEscape => false;

        /// <summary>Up and down go through the rows and the line for the whole team; left and right belong to the buttons.</summary>
        public override bool OnRow(int direction)
        {
            int count = _rows.Length + 1;
            Select((_row + 1 + direction + count) % count - 1);
            UiSoundEvent.Send(this, UiSound.Hover);
            return true;
        }

        /// <summary>Names the cards of one survivor, or of the whole team.</summary>
        private void Select(int row)
        {
            _row = row;
            _cardNames.text = row == WholeTeam ? _teamLine : _cards[row];
            for (int id = 0; id < _rows.Length; id++)
                _rows[id].style.backgroundColor = id == row ? Palette.Fade(Palette.Line, 0.3f) : id == _playerId ? Palette.Surface : Color.clear;
        }

        /// <param name="blocks">What stands in the first columns instead of a text; null for texts everywhere.</param>
        private static void Cells(VisualElement row, string classes, VisualElement[] blocks, params string[] texts)
        {
            for (int i = 0; i < texts.Length; i++)
            {
                VisualElement cell = blocks != null && i < blocks.Length ? blocks[i] : UiKit.Text(null, classes + (i > 1 && i < 5 ? " is-right" : ""), texts[i]);
                row.Add(cell);
                cell.style.width = Widths[i];
                if (i == 0) cell.style.paddingLeft = 16f;
                if (i == 5) cell.style.paddingLeft = 40f;
            }
        }
    }

    /// <summary>Section 4.6. Stays in front while scenes change below it.</summary>
    internal sealed class LoadingScreen : GzScreen
    {
        /// <summary>The way into a stage stays at least this long, however fast the level is there.</summary>
        public const float MapSeconds = 3f;
        /// <summary>First the road is drawn on the map, then the map makes way for the place it leads to.</summary>
        private const float RoadDelay = 0.5f, RoadSeconds = 1.4f, PlaceDelay = 2f, PlaceSeconds = 0.4f;
        /// <summary>The place is dim behind the map and clear without it. Every text has a plate of its own.</summary>
        private const float MapShade = 0.6f, PlaceShade = 0.15f;

        private readonly ShutterArt _shutter = new ShutterArt();
        private readonly VisualElement _plain, _travel, _sheet;
        private readonly Texture2D _common;
        private readonly Texture2D[] _places;
        private readonly Backdrop _picture;
        private readonly RunMap _map = new RunMap();
        private readonly GzBar _mapBar = new GzBar(8f);
        private readonly Label _mapTitle, _mapNote, _mapPrice, _mapNight;
        private readonly GzBar _bar = new GzBar(8f);
        private readonly Label _title, _note;
        private float _since, _progress;
        private bool _hasMap, _hasPicture;

        /// <param name="common">What the rolling shutter uncovers as it goes up, and what stands in for a place without a picture; may be missing.</param>
        /// <param name="places">The places a stage leads to, by <see cref="RoutePiece"/>. All of them may be missing.</param>
        public LoadingScreen(Texture2D common, Texture2D[] places)
        {
            (_common, _places) = (common, places);
            style.backgroundColor = Palette.Ink;
            style.alignItems = Align.Center;
            Add(_picture = new Backdrop(common, column: false, still: true));
            _shutter.StretchToParentSize();
            Add(_shutter);
            VisualElement column = _plain = UiKit.At(UiKit.Block(this), top: 340f, width: 760f);
            column.style.alignItems = Align.Center;
            VisualElement box = UiKit.Block(column, "gz-panel");
            box.style.width = 560f;
            box.style.paddingLeft = box.style.paddingRight = 40f;
            box.style.paddingTop = 16f;
            box.style.paddingBottom = 28f;
            box.style.marginBottom = 40f;
            _title = UiKit.Text(box, "t-title is-center", UiText.Loading);
            _note = UiKit.Text(box, "t-body is-second is-center is-wrapped");
            _bar.style.marginTop = 12f;
            box.Add(_bar);
            UiKit.Controls(column);

            _travel = UiKit.Block(this);
            _travel.StretchToParentSize();
            _mapTitle = UiKit.Text(UiKit.CentredRow(_travel, 48f), "t-title is-plated");
            _sheet = UiKit.Block(UiKit.CentredRow(_travel, 124f));
            _sheet.style.width = Length.Percent(94f);
            _sheet.style.maxWidth = 1500f;
            _sheet.Add(_map);
            VisualElement words = UiKit.Block(UiKit.CentredRow(_travel, 880f), "gz-panel");
            words.style.alignItems = Align.Center;
            words.style.paddingLeft = words.style.paddingRight = 28f;
            words.style.paddingTop = 8f;
            words.style.paddingBottom = 16f;
            _mapNote = UiKit.Text(words, "t-label");
            _mapPrice = UiKit.Text(words, "t-body is-second");
            _mapNight = UiKit.Text(words, "t-body is-second");
            _mapBar.style.width = 560f;
            _mapBar.style.marginTop = 20f;
            words.Add(_mapBar);
            UiKit.Show(_travel, false);
            schedule.Execute(Rise).Every(16);
        }

        public override bool ClosesOnEscape => false;

        /// <summary>Pictures and tests set another one.</summary>
        internal System.Func<float> Clock { get; set; } = () => Time.unscaledTime;

        /// <param name="note">Null for none.</param>
        public void Say(string title, string note) => Say(title, note, _common);

        private void Say(string title, string note, Texture2D picture)
        {
            _title.text = title;
            _note.text = note ?? "";
            UiKit.Show(_note, note != null);
            Begin(false, picture);
        }

        /// <summary>On the way into a stage of a run: the map, and behind it the place its road leads to.</summary>
        /// <param name="note">What else there is to know, or null.</param>
        public void SayStage(RunStage stage, RunConfig config, string note)
        {
            StagePlan plan = stage.Plan(config);
            Texture2D place = PictureOf(RunMapLayout.PlaceOf(stage, config));
            if (!RunMapLayout.Fits(stage, config))
            {
                Say(UiText.Stage(plan.Index, config.stages.Count), UiText.Road(plan) + (note == null ? "" : "\n" + note), place);
                return;
            }
            _mapTitle.text = UiText.Stage(plan.Index, config.stages.Count);
            _mapNote.text = plan.Index == 0 ? UiText.Way(plan) : UiText.Road(plan);
            // Nobody has chosen the first road.
            _mapPrice.text = plan.Index == 0 ? "" : UiText.RoadRisk(plan.Mark, config) + ". " + UiText.RoadGain(plan.Mark, config) + ".";
            _mapNight.text = note ?? "";
            UiKit.Show(_mapNight, note != null);
            UiKit.Show(_mapPrice, plan.Index > 0);
            _map.Show(stage, config, won: false);
            Begin(true, place);
        }

        private Texture2D PictureOf(RoutePiece piece)
        {
            Texture2D place = _places != null && (int)piece < _places.Length ? _places[(int)piece] : null;
            return place != null ? place : _common;
        }

        private void Begin(bool map, Texture2D picture)
        {
            _since = Clock();
            (_hasMap, _hasPicture) = (map, picture != null);
            _picture.Picture = picture;
            _picture.Shade = Backdrop.Dimmed;
            UiKit.Show(_picture, _hasPicture);
            UiKit.Show(_travel, map);
            UiKit.Show(_plain, !map);
            UiKit.Show(_shutter, !map);
        }

        public void SetProgress(float progress)
        {
            _bar.Set(progress, Palette.Text);
            _mapBar.Set(progress, Palette.Text);
            _progress = progress;
            Rise();
        }

        /// <summary>Half of the shutter goes up at once: a slow disk reports its first progress only after seconds.</summary>
        private void Rise()
        {
            float seen = Clock() - _since;
            if (!_hasMap)
            {
                _shutter.Open = Mathf.Max(_progress, Mathf.SmoothStep(0f, 0.5f, seen / 0.8f)) * (_hasPicture ? 1f : 0.25f);
                return;
            }
            _map.Grow(Mathf.SmoothStep(0f, 1f, (seen - RoadDelay) / RoadSeconds));
            float place = _hasPicture ? Mathf.SmoothStep(0f, 1f, (seen - PlaceDelay) / PlaceSeconds) : 0f;
            _sheet.style.opacity = 1f - place;
            _picture.Shade = Mathf.Lerp(MapShade, PlaceShade, place);
        }
    }
}
