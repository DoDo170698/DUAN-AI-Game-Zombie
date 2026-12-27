using System;
using System.Collections;
using System.IO;
using GameZombie.Host;
using GameZombie.Sim;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GameZombie.Client
{
    /// <summary>
    /// The nights, the run of the day, the collection, the points and the picture of a run on the tour. The names of their
    /// pictures begin with Q. A tour plays no runs, so nothing here leads into a level or into a file of the player.
    /// </summary>
    public sealed partial class UiTour
    {
        /// <summary>20:00 on 27/12 in Viet Nam: the pictures of two tours can be compared.</summary>
        private static readonly DateTime Evening = new DateTime(2026, 12, 27, 13, 0, 0, DateTimeKind.Utc);
        private const float BoardPause = 0.3f;

        private DateTime _clock;

        /// <summary>From the menu and back to it, and nothing of it stays.</summary>
        private IEnumerator Replay()
        {
            Func<DateTime> ownClock = _shell.UtcNow;
            DailyRuns ownDaily = _shell.Daily;
            _clock = Evening;
            _shell.UtcNow = () => _clock;
            _shell.StagesRuns = true;
            _shell.ShowMainMenu();
            yield return Shot("Q-01-menu-new");
            yield return Nights();
            yield return Collection();
            yield return RunOfTheDay();
            yield return Addresses();
            yield return Lobby();

            _shell.StagesRuns = false;
            _shell.UtcNow = ownClock;
            _shell.Daily = ownDaily;
            Forget();
            _shell.Choose();
            _shell.ShowMainMenu();
            yield return null;
        }

        /// <summary>The profile of a tour is only in memory. It begins and ends like that of somebody who has never played.</summary>
        private void Forget() => _shell.Profile.Edit(p =>
        {
            p.lastDifficulty = RunVariant.Normal;
            Array.Clear(p.wins, 0, p.wins.Length);
            p.progress = default;
            p.cardsSeen = CardUnlocks.PoolOf(_shell.Config.Cards, default);
            p.daily.Clear();
        });

        private static ChallengeProgress Everything => new ChallengeProgress { Helmets = 5, Speakers = 3, Headshots = 120, CloseKills = 150, Gates = 8, Specials = 12, Finds = 30, Stands = 6, Revives = 10, HurtKills = 40, DownedKills = 10, WatchSeconds = 60 };

        private IEnumerator Nights()
        {
            yield return Press(Key.Enter);
            Check(_shell.Menu.Top is DifficultyScreen, "a run asks for the kind of night first");
            yield return Shot("Q-02-nights-closed");
            // From the mild one, which is offered to whoever has won nothing.
            for (int i = RunVariant.Easy; i < RunVariant.Hard; i++) yield return Press(Key.RightArrow);
            yield return Seconds(BoardPause);
            yield return Press(Key.Enter);
            Check(_shell.Menu.Top is DifficultyScreen, "a hard night is closed to whoever has won none");
            yield return Shot("Q-02-nights-closed-asked");
            yield return Press(Key.Escape);
            Check(_shell.Menu.Top is MainMenuScreen, "Esc goes from the nights back to the menu");
            _shell.Profile.Edit(p => p.wins[RunVariant.Normal] = 1);
            yield return Press(Key.Enter);
            yield return Seconds(BoardPause);
            yield return Shot("Q-02-nights-open");
            yield return Tap(Key.Digit3);
            Check(_shell.Menu.Top is JobScreen && _shell.NextVariant.Difficulty == RunVariant.Hard, "3 takes the hard night");
            yield return Shot("Q-02-opening-hard");
            yield return Press(Key.Escape);
            yield return Press(Key.Escape);
            Check(_shell.Menu.Top is MainMenuScreen, "Esc twice goes back to the menu");
        }

        /// <summary>By the arrows from the first button of the menu, and back to it.</summary>
        private IEnumerator Collection()
        {
            const int Down = 3;
            _shell.Profile.Edit(p => p.progress = new ChallengeProgress { Helmets = 2, Headshots = 87, CloseKills = 149 });
            for (int i = 0; i < Down; i++) yield return Press(Key.DownArrow);
            yield return Press(Key.Enter);
            Check(_shell.Menu.Top is CollectionScreen, "enter opens the collection");
            yield return Shot("Q-03-collection");
            yield return Press(Key.RightArrow);
            yield return Shot("Q-03-collection-locked");
            yield return Press(Key.Escape);
            _shell.Profile.Edit(p => p.progress = Everything);
            yield return Seconds(0.6f);
            yield return Shot("Q-01-menu-new-cards");
            yield return Press(Key.Enter);
            yield return Shot("Q-03-collection-unlocked");
            yield return Press(Key.Escape);
            for (int i = 0; i < Down; i++) yield return Press(Key.UpArrow);
        }

        private IEnumerator RunOfTheDay()
        {
            yield return Press(Key.RightArrow);
            yield return Press(Key.Enter);
            Check(_shell.Menu.Top is DailyScreen, "the arrow to the right leads to the run of the day");
            yield return Shot("Q-04-daily-fresh");
            yield return Press(Key.Escape);
            Check(_shell.Menu.Top is MainMenuScreen, "Esc goes from the run of the day back to the menu");
            if (_options.ShotsFolder != null)
            {
                // A run can only wait in a file, and the one of the player is not for a tour.
                string file = Path.Combine(_options.ShotsFolder, "run-daily.json");
                File.Delete(file);
                _shell.Daily = new DailyRuns(_shell.Profile, new RunDirector(_shell.Config, new RunSaveStore(file, 1ul, _shell.Config)), () => _clock);
                Wait(1);
                _shell.ShowMainMenu();
                yield return Shot("Q-01-menu-daily-waits");
                yield return Show("waiting");
                _clock = Evening.AddHours(4);
                yield return Seconds(0.5f);
                yield return Shot("Q-04-daily-midnight");
                yield return Press(Key.DownArrow);
                yield return Press(Key.Enter);
                Check(_shell.Daily.State == DailyState.Fresh, "giving up the old run leaves the turn of today");
                yield return Shot("Q-04-daily-given-up");
                _shell.Menu.CloseTop();
                Wait(2);
                File.Delete(file);
                _shell.Daily.Check();
                yield return Show("lost");
                _shell.Menu.CloseTop();
            }
            _clock = Evening.AddDays(40);
            _shell.Profile.Edit(p =>
            {
                for (int i = 0; i < PlayerProfile.MostDays; i++)
                    p.Add(new DailyRow
                    {
                        day = DailyRun.DayOf(_clock.AddDays(-i)), version = RunContent.Version, score = 5318 - 431 * (i % 9), stages = i % 9 == 0 ? 4 : i % 4, won = i % 9 == 0, left = i % 5 == 1,
                        seconds = 1590 - 30 * i, downs = i % 13, closed = true
                    });
            });
            yield return Show("full");
            _shell.Menu.CloseTop();
        }

        private IEnumerator Show(string name)
        {
            _shell.Menu.Open(new DailyScreen(_shell));
            yield return Shot("Q-04-daily-" + name);
        }

        /// <summary>A run of today waits before this stage. The stages behind it have not been played, so they brought no points.</summary>
        /// <param name="stage">0 for the first.</param>
        private void Wait(int stage)
        {
            _shell.Choose(daily: true);
            _shell.Daily.Choose();
            _shell.Daily.Begin();
            _shell.Daily.Run.BeginAt(_shell.Daily.Seed, stage + 1, WeaponId.Rifle, DailyRun.Variant);
            RunCarry next = _shell.Daily.Run.Carry;
            _shell.Daily.Run.Saves = true;
            _shell.Daily.Run.StageEnded(MatchResult.StageCleared, next);
            _shell.Daily.Run.Leave();
            _shell.Daily.Check();
            _shell.Choose();
        }

        /// <summary>The room of a host, only for this machine. When another program has the port there are no pictures of it.</summary>
        private IEnumerator Lobby()
        {
            Forget();
            if (!_shell.Rooms.Create(localNetwork: false)) yield break;
            yield return Shot("Q-07-lobby");
            for (int i = 0; i < 3; i++) yield return Press(Key.DownArrow);
            yield return Press(Key.RightArrow);
            Check(_shell.Rooms.Session.Room.Next.Difficulty == RunVariant.Normal, "the host cannot choose a night that is closed to him");
            yield return Shot("Q-07-lobby-closed");
            yield return Press(Key.LeftArrow);
            Check(_shell.Rooms.Session.Room.Next.Difficulty == RunVariant.Easy, "the room hears how hard the night will be");
            yield return Shot("Q-07-lobby-easy");
            _shell.Settings.Edit(s => s.longWarnings = true);
            yield return Seconds(0.3f);
            Check(_shell.Rooms.Session.Room.Next.LongWarnings, "the room hears that the host wants longer warnings");
            yield return Shot("Q-07-lobby-long-warnings");
            _shell.Settings.Edit(s => s.longWarnings = false);
            yield return Press(Key.Escape);
            Check(_shell.Rooms.Session == null, "Esc closes a room without guests");
        }

        /// <summary>The results of the run of the day over the match that stands still, with everything there is to unlock at once, then its picture.</summary>
        private IEnumerator StageResults(MatchSession session)
        {
            Func<DateTime> ownClock = _shell.UtcNow;
            _clock = Evening;
            _shell.UtcNow = () => _clock;
            _shell.StagesRuns = true;
            _shell.Choose(daily: true);
            foreach (bool practice in new[] { false, true })
            {
                // The points of the first one stay, so the second one is for practice.
                Forget(keepScores: practice);
                _shell.Daily.Choose();
                _shell.Daily.Begin();
                Check(_shell.Daily.Practice == practice, "a day has one run that counts");
                _shell.Daily.Run.BeginAt(_shell.Daily.Seed, practice ? 2 : 4, WeaponId.Rifle, DailyRun.Variant);
                RunStage stage = _shell.Daily.Run.Stage;
                _shell.NoteStart(stage);
                _shell.Profile.Edit(p =>
                {
                    p.progress = practice ? new ChallengeProgress { Headshots = 120 } : Everything;
                    p.wins[RunVariant.Normal] = practice ? 0 : 1;
                });
                HudStage end = End(session.Runner.View, won: !practice);
                _shell.Daily.StageEnded(end, 6);
                _shell.Moments.Show(practice ? new Moment[0] : Telling);
                _shell.ShowResults(end, MatchSession.PlayerId, stage);
                string name = practice ? "practice" : "won";
                yield return Seconds(1.5f);
                yield return Shot("Q-05-results-" + name);
                yield return Press(Key.RightArrow);
                yield return Press(Key.Enter);
                Check(_shell.Menu.Top is PictureScreen, "the results lead to the picture of the run");
                yield return Seconds(0.4f);
                yield return Shot("Q-06-picture-" + name);
                yield return Press(Key.Escape);
                for (int i = 0; i < 2; i++) yield return Press(Key.RightArrow);
                yield return Press(Key.Enter);
                Check(_shell.Menu.Top is CollectionScreen, "what was unlocked can be looked at from the results");
                yield return Press(Key.Escape);
                Check(_shell.Menu.Top is ResultsScreen, "Esc goes back to the results");
            }
            _shell.Menu.Clear();
            Forget();
            _shell.Daily.Run.Leave();
            _shell.Choose();
            _shell.StagesRuns = false;
            _shell.UtcNow = ownClock;
        }

        private void Forget(bool keepScores)
        {
            DailyRow[] scores = keepScores ? _shell.Profile.Current.daily.ToArray() : Array.Empty<DailyRow>();
            Forget();
            _shell.Profile.Edit(p => p.daily.AddRange(scores));
        }

        private static HudStage End(IMatchView real, bool won)
        {
            var stage = new HudStage(real);
            (stage.Now.Phase, stage.Now.Result, stage.Now.Reason) = (MatchPhase.Ended, won ? MatchResult.Won : MatchResult.Lost, won ? LossReason.None : LossReason.TeamDown);
            (stage.Now.Elapsed, stage.Now.EscapedCount, stage.Now.ZombiesKilled) = (won ? 412f : 197f, won ? 5 : 0, 731);
            for (int id = 0; id < stage.Survivors.Length; id++)
                stage.Survivors[id].Stats = new SurvivorStats
                {
                    Kills = 80 + 21 * id, TimesDowned = id % 2, RevivesDone = id, ShotsFired = 400, ShotsHit = 300, HelmetsKnocked = id == 3 ? 4 : 0,
                    Outcome = !won || id == 4 ? SurvivorOutcome.Dead : id == 5 ? SurvivorOutcome.LeftBehind : SurvivorOutcome.Escaped
                };
            stage.Give(0, CardId.C01, CardId.C07, CardId.C14, CardId.D1, CardId.D5);
            stage.Give(1, CardId.C08, CardId.C12, CardId.C13);
            stage.Give(2, CardId.C02, CardId.C03, CardId.C04, CardId.C05, CardId.C06);
            return stage;
        }
    }
}
