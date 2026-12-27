#if QA_JOBS
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GameZombie.Client;
using GameZombie.Host;
using GameZombie.Sim;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UIElements;

namespace GameZombie.Qa
{
    /// <summary>
    /// Build 5.5, who the player is (04-game-design.md of the roguelite run, section 5.1): the page of the six jobs in both languages and
    /// at every size, the way through it with keys and mouse, a match as somebody else than Tâm, the second card that a won run opens,
    /// and the run of the day, where everybody is the same one. The rules of the cards are checked by Rogue55.cs.
    /// </summary>
    public sealed partial class QaAgent
    {
        /// <summary>From the design, by survivor.</summary>
        private static readonly CardId[] FirstCards = { CardId.C15, CardId.C06, CardId.C09, CardId.C12, CardId.C01, CardId.C13 };
        private static readonly CardId[] SecondCards = { CardId.C08, CardId.C07, CardId.C10, CardId.C16, CardId.C03, CardId.C14 };

        private JobScreen JobPage => Shell.Menu.Top as JobScreen;
        private int JobShown => JobPage == null ? -1 : (int)Inside(JobPage, "_job");
        private JobScreen.Row[] JobRows => (JobScreen.Row[])Inside(JobPage, "_rows");
        private JobScreen.CardChoice[] JobChoices => (JobScreen.CardChoice[])Inside(JobPage, "_cards");
        private VisualElement OnThePage => Shell.Menu.Top?.focusController?.focusedElement as VisualElement;

        private bool PageSays(string text) => MenuTexts().Any(t => string.Equals(t, Plain(text), StringComparison.OrdinalIgnoreCase));

        /// <summary>One job on the page: who does it, both cards, and what the second one asks for.</summary>
        private void SaysTheJob(int id, bool second, List<string> wrong)
        {
            CardId own = JobCards.Card(Shell.Config, id), other = JobCards.Card(Shell.Config, id, true);
            string who = InEnglish ? "en " : "vi ";
            if (own != FirstCards[id] || other != SecondCards[id]) wrong.Add(id + " has " + own + " and " + other);
            if (JobShown != id) wrong.Add("job " + JobShown + " is shown instead of " + id);
            foreach (string text in new[] { UiText.JobName(id), UiText.Character(id), UiText.Card(own), UiText.Card(other) })
                if (!PageSays(text)) wrong.Add(who + id + " does not say \"" + text + "\"");
            if (PageSays(UiText.JobCardLocked(id)) == second || JobChoices[1].IsFree != second || !JobChoices[0].IsFree) wrong.Add(who + id + ": the second card is " + (JobChoices[1].IsFree ? "open" : "locked"));
        }

        private IEnumerator EveryJobOnThePage(string name, bool second, bool pictures)
        {
            var wrong = new List<string>();
            var problems = new List<object>();
            for (int id = 0; id < JobCards.Count; id++)
            {
                JobRows[id].Focus();
                yield return Seconds(0.15f);
                SaysTheJob(id, second, wrong);
                foreach (object problem in TextProblems(Shell.Menu.Top)) problems.Add(new Map { ["job"] = id, ["what"] = problem });
                if (pictures) yield return Shot("S-" + name + "-" + id, 0.1f);
            }
            Check("JOBS", name + ": every job shows its person and its two cards, and the second one " + (second ? "can be taken" : "says what it wants"), wrong.Count == 0, wrong);
            Check("AC-25", name + ": every text of all six jobs fits, stays in the window and overlaps nothing", problems.Count == 0, problems.Take(12).ToList());
        }

        /// <summary>The body, the eyes, the HUD and the cards belong to the survivor of the job, and to nobody else.</summary>
        private void PlaysAs(string name, int id, bool second)
        {
            var wrong = new List<string>();
            if (_me != id) wrong.Add("the session plays " + _me);
            if (Session.Hud.PlayerId != id) wrong.Add("the HUD is the one of " + Session.Hud.PlayerId);
            for (int other = 0; other < View.SurvivorCount; other++)
            {
                if (View.Survivor(other).IsHuman != (other == id)) wrong.Add(UiText.Character(other) + (other == id ? " is a bot" : " is a person"));
                uint wanted = CardOffers.Bit(JobCards.Card(Shell.Config, other, other == id && second)), has = View.Cards.Hand(other).Owned;
                if (has != wanted) wrong.Add(UiText.Character(other) + " has " + CardsIn(has) + " instead of " + CardsIn(wanted));
            }
            float eyes = Vector3.Distance(Session.Eyes.transform.position, SurvivorGeometry.EyePosition(View.Survivor(id), View.Config.Survivor));
            if (eyes > 0.4f) wrong.Add("the camera is " + eyes.ToString("0.00") + " m from the eyes of " + UiText.Character(id));
            List<string> hud = HudTexts();
            for (int other = 0; other < View.SurvivorCount; other++)
                if (hud.Contains(UiText.Name(other)) == (other == id)) wrong.Add("the list of the team " + (other == id ? "has the player himself, " : "lacks ") + UiText.Character(other));
            Check("JOBS", name, wrong.Count == 0, wrong);
        }

        /// <summary>His keys move and fire the survivor of the job; whoever had been Tâm before is a bot like the others.</summary>
        private IEnumerator HandsAreHis(string name)
        {
            FindRoom(Me.Position, 8f, 10f, out Vector3 room, out float yaw);
            Put(_me, room);
            yield return Face(yaw);
            int fired = _events.Count;
            Vector3 stood = Me.Position;
            Hold(Key.W);
            _left = true;
            yield return Seconds(0.5f);
            LetGo();
            yield return Seconds(0.2f);
            Check("JOBS", name + ": the keys walk and shoot for him", Flat(Me.Position, stood) > 0.8f && Count(GameplayEventType.ShotFired, fired, e => e.ActorId == _me) > 0,
                new Map { ["metres"] = Flat(Me.Position, stood), ["his shots"] = Count(GameplayEventType.ShotFired, fired, e => e.ActorId == _me) });
        }

        /// <summary>From the job page into the match, with the zombies away.</summary>
        private IEnumerator IntoTheMatch(MatchSession old)
        {
            yield return NewSession(old);
            yield return Until(() => !Shell.IsLoading, LoadTimeout, "the loading screen to go");
            Session.Controls.RestrictTo(Mine);
            _playsOn = true;
            Listen();
            _noZombies = true;
            yield return Ready();
            yield return Seconds(0.5f);
        }

        // The page and a match on its own ------------------------------------------------------------------------------------------

        private IEnumerator Jobs()
        {
            yield return TheMenu();
            PlayerProfile me = Shell.Profile.Current;
            Check("JOBS", "a new player is Tâm the worker with his first card, and no job has its second one", Shell.HasJobs && me.lastJob == 0 && !me.lastSecond && !Enumerable.Range(0, JobCards.Count).Any(me.HasSecondCard), me.ToJson());

            // Every job in both languages and at every size.
            foreach (GameLanguage language in new[] { GameLanguage.Vi, GameLanguage.En })
            {
                Shell.Speak(language);
                yield return Seconds(0.3f);
                foreach (Vector2Int size in Sizes)
                {
                    yield return Resize(size);
                    Shell.Menu.Open(new JobScreen(Shell));
                    yield return Seconds(0.4f);
                    yield return EveryJobOnThePage("jobs-" + language.ToString().ToLowerInvariant() + "-" + Screen.width + "x" + Screen.height, second: false, pictures: size == Sizes[0]);
                    yield return Shot("S-jobs-" + language.ToString().ToLowerInvariant() + "-" + Screen.width + "x" + Screen.height, 0.1f);
                    Shell.Menu.CloseTop();
                }
                yield return Resize(Sizes[0]);
            }
            Shell.Speak(_args.Text("-gz-language") == "en" ? GameLanguage.En : GameLanguage.Vi);
            yield return Seconds(0.3f);

            // The second half of a double click must not choose.
            Shell.PlayAs(true);
            yield return null;
            JobScreen page = JobPage;
            _keys.Add(Key.Digit1);
            yield return Frames(3);
            _keys.Remove(Key.Digit1);
            yield return Frames(3);
            Check("JOBS", "a key in the first quarter of a second chooses nothing", page != null && Shell.Menu.Top == page && !Shell.IsLoading, Shell.Menu.Top?.GetType().Name);
            if (page != null && Shell.Menu.Top == page) yield return Press(Key.Escape);
            Check("JOBS", "Esc goes back to the menu", Shell.Menu.Top is MainMenuScreen, Shell.Menu.Top?.GetType().Name);

            // With the keys to Linh, whose second card is locked.
            yield return WalkTo(UiText.Single);
            yield return Press(Key.Enter);
            yield return Seconds(0.4f);
            Check("JOBS", "\"" + UiText.Single + "\" asks for the job, and Enter would take the first card of the last one", JobPage != null && JobShown == 0 && OnThePage == JobChoices[0], new Map { ["page"] = Shell.Menu.Top?.GetType().Name, ["focus"] = Focused() });
            yield return Press(Key.LeftArrow);
            bool row = OnThePage == JobRows[0];
            for (int i = 0; i < 4; i++) yield return Press(Key.DownArrow);
            Check("JOBS", "left leads to the jobs, and whoever stands on one sees its cards at once", row && JobShown == 4 && OnThePage == JobRows[4] && PageSays(UiText.Card(CardId.C01)), new Map { ["on the row"] = row, ["job"] = JobShown, ["focus"] = Focused() });
            yield return Press(Key.Enter);
            Check("JOBS", "Enter on a job goes on to its card and does not begin yet", JobPage != null && OnThePage == JobChoices[0] && !Shell.IsLoading, Focused());
            yield return Press(Key.RightArrow);
            bool onSecond = OnThePage == JobChoices[1];
            yield return Press(Key.Enter);
            yield return Seconds(0.2f);
            bool loud = JobPage != null && JobPage.Query(className: "is-loud").ToList().Any(Shown);
            yield return Shot("S-jobs-locked");
            yield return Tap(Key.Digit2);
            yield return Seconds(0.3f);
            Check("JOBS", "a locked card begins nothing, neither with Enter nor with 2; the line that says why gets louder", onSecond && loud && JobPage != null && !Shell.IsLoading && me.lastJob == 0, new Map { ["on it"] = onSecond, ["louder"] = loud, ["page"] = Shell.Menu.Top?.GetType().Name });
            MatchSession old = Session;
            yield return Tap(Key.Digit1);
            yield return IntoTheMatch(old);
            Check("JOBS", "the profile keeps who he was", me.lastJob == 4 && !me.lastSecond, me.lastJob + " " + me.lastSecond);
            PlaysAs("as Linh: body, eyes, HUD and cards are hers, and the five others are bots with the first cards of their jobs", 4, second: false);
            yield return Shot("jobs-as-linh", 0.3f);
            yield return HandsAreHis("as Linh");

            // Lost, and once more.
            yield return LostAndOnceMore(4);

            // With the mouse to Hạnh.
            _notClickable.Clear();
            yield return ToTheMenu();
            yield return ClickOn(UiText.Single);
            yield return Seconds(0.4f);
            yield return ClickOn(UiText.JobName(1));
            yield return Seconds(0.2f);
            bool shown = JobPage != null && JobShown == 1;
            _here["a click on a row"] = shown ? "chooses the job" : "did nothing; a made-up click moves no focus";
            if (!shown && JobPage != null)
            {
                JobRows[1].Focus();
                yield return Seconds(0.2f);
            }
            old = Session;
            yield return ClickOn(UiText.Card(FirstCards[1]));
            bool loads = Shell.IsLoading || Session != old;
            Check("JOBS", "a click on the card begins the match", loads && _notClickable.Count == 0, _notClickable.ToList());
            if (!loads) yield return Tap(Key.Digit1);
            yield return IntoTheMatch(old);
            PlaysAs("as Hạnh, chosen with the mouse", 1, second: false);

            // The second card of somebody who has won as Khoa.
            yield return ToTheMenu();
            Shell.Profile.Edit(p => p.jobWins[2] = 1);
            Shell.PlayAs(true);
            yield return Seconds(0.4f);
            Check("JOBS", "the page begins with the job of the last time", JobPage != null && JobShown == 1, JobShown);
            JobRows[2].Focus();
            yield return Seconds(0.2f);
            var wrong = new List<string>();
            SaysTheJob(2, second: true, wrong);
            Check("JOBS", "after a win as Khoa his second card is open, and before the first run of the evening nothing is called new", wrong.Count == 0 && !JobPage.Query(className: "gz-job__new").ToList().Any(Shown), wrong);
            yield return Judge("jobs-second-open");
            old = Session;
            yield return Tap(Key.Digit2);
            yield return IntoTheMatch(old);
            PlaysAs("as Khoa with his second card", 2, second: true);
            yield return ToTheMenu();
            Shell.PlayAs(true);
            yield return Seconds(0.4f);
            Check("JOBS", "the next time his second card has the focus", JobPage != null && JobShown == 2 && me.lastSecond && OnThePage == JobChoices[1], Focused());
            // A job whose second card is not his yet: the first one again.
            yield return Press(Key.LeftArrow);
            yield return Press(Key.LeftArrow);
            yield return Press(Key.DownArrow);
            yield return Press(Key.RightArrow);
            Check("JOBS", "and for a job that has none yet the first one", JobShown == 3 && OnThePage == JobChoices[0], new Map { ["job"] = JobShown, ["focus"] = Focused() });
            yield return Press(Key.Escape);
        }

        /// <summary>The player dies in a run and takes over a bot: eyes, keys and HUD go with him, whoever he was before.</summary>
        private IEnumerator DeadAndBackAgain()
        {
            int was = _me;
            yield return Kill(was);
            float offered = -1f;
            yield return Try(() => HudSays(UiText.TakeBody), 40f, (ok, s) => offered = ok ? s : -1f);
            Check("JOBS", UiText.Character(was) + " is dead, and the player is offered another body", offered >= 0f, HudTexts());
            if (offered < 0f) yield break;
            yield return Tap(Key.E);
            yield return Seconds(0.8f);
            int now = Session.Hud.PlayerId;
            Check("JOBS", "then he goes on in the body of a bot, and " + UiText.Character(was) + " stays dead", now != was && View.Survivor(now).IsHuman && View.Survivor(now).Life == LifeState.Healthy && View.Survivor(was).Life == LifeState.Dead, new Map { ["offered after"] = offered, ["was"] = was, ["is now"] = now });
            _me = now;
            yield return HandsAreHis("in the body of " + UiText.Character(now));
            yield return Shot("jobs-another-body", 0.2f);
        }

        /// <summary>The end of a match and "Chơi lại": the results mark him, and the page of the jobs begins with who he was.</summary>
        private IEnumerator LostAndOnceMore(int job)
        {
            for (int id = 0; id < View.SurvivorCount; id++) if (View.Survivor(id).Life != LifeState.Dead) yield return Kill(id);
            yield return Until(() => Shell.Menu.Top is ResultsScreen, 30f, "the results");
            yield return Seconds(1f);
            int[] marked = Enumerable.Range(0, View.SurvivorCount).Where(id => MenuHas(UiText.Name(id) + UiText.You)).ToArray();
            Check("JOBS", "the results call him and nobody else \"" + UiText.You.Trim() + "\"", marked.Length == 1 && marked[0] == job, new Map { ["marked"] = marked, ["job"] = job });
            yield return Judge("jobs-results");
            yield return Press(Key.Enter);
            yield return Seconds(0.4f);
            Check("JOBS", "\"Chơi lại\" asks for the job again and begins with the last one", JobPage != null && JobShown == job && OnThePage == JobChoices[0], new Map { ["page"] = Shell.Menu.Top?.GetType().Name, ["job"] = JobShown });
            yield return Press(Key.Escape);
        }

        // A run ---------------------------------------------------------------------------------------------------------------------

        private IEnumerator JobsInARun()
        {
            yield return TheMenu();
            Shell.StagesRuns = true;
            Shell.Profile.Edit(p => { p.lastJob = 5; p.lastSecond = false; });
            Shell.ShowMainMenu();
            yield return Seconds(0.5f);
            yield return WalkTo(UiText.Run(Stages));
            yield return Press(Key.Enter);
            yield return Seconds(0.4f);
            yield return Tap(Key.Digit1);
            yield return Seconds(0.4f);
            Check("JOBS", "a run asks for the night and then for the job", JobPage != null && JobShown == 5, Shell.Menu.Top?.GetType().Name);
            MatchSession old = Session;
            yield return Tap(Key.Digit1);
            yield return IntoTheMatch(old);
            PlaysAs("the first stage of a run as Vinh", 5, second: false);
            Check("JOBS", "the run knows who the player is", Shell.Run.Carry != null && Shell.Run.Carry.Player == 5, Shell.Run.Carry?.Player);
            yield return DeadAndBackAgain();

            // The last stage of a run that is won in his job. It is begun in the middle, so his seat is written into it by hand.
            MatchSession before = Session;
            Shell.Choose();
            Shell.Run.BeginAt(5, Stages, WeaponId.Rifle, new RunVariant(RunVariant.Easy, Shell.OwnCards));
            Shell.Run.Carry.Player = 5;
            Shell.LoadStage(Shell.Run.Stage);
            yield return Arrive(before, Stages - 1);
            Check("JOBS", "a later stage puts him into the same body", _me == 5 && Session.Hud.PlayerId == 5 && View.Survivor(5).IsHuman && !View.Survivor(0).IsHuman, _me);
            yield return PlayedByAPerson();
            yield return Until(() => Shell.Menu.Top is ResultsScreen, 15f, "the results");
            float shown = -1f;
            yield return Try(() => MenuTexts().Any(t => t.StartsWith(Word("Mở khóa:", "Unlocked:"), StringComparison.Ordinal)), 25f, (ok, s) => shown = ok ? s : -1f);
            PlayerProfile me = Shell.Profile.Current;
            bool won = View.Match.Result == MatchResult.Won;
            // Only a start without options counts what was played; "jobsfiles" does that one.
            _here["counts what is played"] = me.jobWins[5];
            if (won && me.jobWins[5] > 0) SecondCardIsNews(5, shown);
            else Shell.Profile.Edit(p => p.jobWins[5] = 1);
            yield return Judge("jobs-run-results");
            Check("JOBS", "a won run as Vinh is his: the results mark him", won && MenuHas(UiText.Name(5) + UiText.You), new Map { ["result"] = View.Match.Result, ["says"] = MenuTexts().Take(20).ToList() });
            yield return PictureOfTheTrip("jobs-picture");

            // The page for the next run calls it new.
            yield return ToTheMenu();
            Shell.PlayAs(false);
            yield return Seconds(0.4f);
            if (Shell.Menu.Top is ConfirmDialog)
            {
                yield return Press(Key.RightArrow);
                yield return Press(Key.Enter);
                yield return Seconds(0.3f);
            }
            if (Shell.Menu.Top is DifficultyScreen) yield return Tap(Key.Digit1);
            yield return Seconds(0.4f);
            Check("JOBS", "the page for the next run has a stamp on the card that the last one has opened", JobPage != null && JobShown == 5 && JobChoices[1].IsFree && JobPage.Query(className: "gz-job__new").ToList().Any(Shown) && MenuHas(UiText.NewJobCard), MenuTexts());
            yield return JudgeAtAllSizes("jobs-new-card");
            yield return Press(Key.Escape);

            // The day: everybody is the same one, with both cards, and the own job stays what it was.
            Shell.UtcNow = () => Fixed;
            Shell.Profile.Edit(p => (p.lastJob, p.lastSecond) = (5, false));
            Shell.PlayDaily();
            yield return Seconds(0.4f);
            int today = JobCards.SurvivorOf(DailyRun.JobOf(DailyRun.SeedOf(FixedDay, RunContent.Version)));
            Check("JOBS", "the run of the day has one job for everybody and both of its cards, whatever has been won", JobPage != null && JobShown == today && JobRows.All(r => r == null) && JobChoices[1].IsFree && MenuHas(UiText.TodayAllAre) && PageSays(UiText.JobName(today)),
                new Map { ["job"] = JobShown, ["of the seed"] = today, ["says"] = MenuTexts() });
            yield return JudgeAtAllSizes("jobs-of-the-day");
            old = Session;
            yield return Tap(Key.Digit2);
            yield return IntoTheMatch(old);
            PlaysAs("the run of the day as " + UiText.Character(today) + " with the second card", today, second: true);
            Check("JOBS", "his own job is still the one he had chosen himself", me.lastJob == 5 && !me.lastSecond, me.lastJob + " " + me.lastSecond);
            yield return ToTheMenu();
            Shell.StagesRuns = false;
        }

        private void SecondCardIsNews(int job, float shown) =>
            Check("JOBS", "the first run won in a job opens its second card, and the results say so", Shell.UnlockedJob == job && shown >= 0f && MenuTexts().Any(t => t.Contains(Plain(UiText.JobCardOpened(job, SecondCards[job])))), new Map { ["job"] = Shell.UnlockedJob, ["shown after"] = shown, ["says"] = MenuTexts() });

        /// <summary>
        /// A start without options, so what is played goes into profile.json: a last stage won as Bảy opens his second card, for good.
        /// qa.py puts the files away before and after.
        /// </summary>
        private IEnumerator JobsInTheFile()
        {
            yield return TheMenu();
            MatchSession before = Session;
            Shell.Profile.Edit(p => (p.lastJob, p.lastSecond) = (3, false));
            Shell.Choose();
            Shell.Run.Saves = true;
            Shell.Run.BeginAt(5, Stages, WeaponId.Rifle, new RunVariant(RunVariant.Easy, Shell.OwnCards));
            Shell.Run.Carry.Player = 3;
            Shell.LoadStage(Shell.Run.Stage);
            yield return Arrive(before, Stages - 1);
            yield return PlayedByAPerson();
            yield return Until(() => Shell.Menu.Top is ResultsScreen, 15f, "the results");
            float shown = -1f;
            yield return Try(() => MenuTexts().Any(t => t.StartsWith(Word("Mở khóa:", "Unlocked:"), StringComparison.Ordinal)), 25f, (ok, s) => shown = ok ? s : -1f);
            PlayerProfile me = Shell.Profile.Current;
            Check("JOBS", "a run won as Bảy counts for Bảy alone", View.Match.Result == MatchResult.Won && me.jobWins.SequenceEqual(new[] { 0, 0, 0, 1, 0, 0 }), new Map { ["result"] = View.Match.Result, ["wins"] = string.Join(" ", me.jobWins) });
            SecondCardIsNews(3, shown);
            yield return JudgeAtAllSizes("jobs-opened");
            string written = System.IO.File.ReadAllText(ProfilePath);
            PlayerProfile read = PlayerProfile.Parse(written, 0u, out bool complete);
            Check("JOBS", "profile.json has it as well", complete && read != null && read.jobWins[3] == 1 && read.lastJob == 3, written);
        }
    }
}
#endif
