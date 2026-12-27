#if QA_RUN
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using GameZombie.Client;
using GameZombie.Host;
using GameZombie.Net;
using GameZombie.Sim;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace GameZombie.Qa
{
    /// <summary>
    /// A run of four stages in the real game, started the way a player starts it: menu, map, breaker, door, roads and cards with the
    /// keys, the kept run, the results. The rules themselves are in RogueTrip.cs. "trip" is the first start of the game, "tripagain"
    /// the second one, which finds the run that the first one left behind.
    /// </summary>
    public sealed partial class QaAgent
    {
        private RunViewState Trip => View.Run.State;
        private StageExit Out => View.Level.Exit;
        private LoadingScreen Curtain => (LoadingScreen)typeof(GameShell).GetField("_loadingScreen", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(Shell);
        private static string KeptRun => Path.Combine(Path.GetDirectoryName(SettingsStore.DefaultPath), "run.json");
        /// <summary>What the first start of the game has left for the second one to compare.</summary>
        private static string KeptTruth => KeptRun + ".qa";
        private int Stages => Shell.Config.Run.stages.Count;
        /// <summary>What the menu calls a run that was kept in the first safe room. The kind of night stands there since build 5.1.</summary>
        private string GoOn(int night = 1) =>
#if QA_NEXT
            Plain(UiText.ContinueRun(night, 1, Stages));
#else
            Plain(UiText.ContinueRun(1, Stages));
#endif

        // From start to start -----------------------------------------------------------------------------------------------

        private IEnumerator TripFromTheMenu()
        {
            if (File.Exists(KeptRun)) File.Delete(KeptRun);
            yield return Until(() => Shell != null && !Shell.IsLoading && Shell.Menu.Top is MainMenuScreen, LoadTimeout, "the main menu");
            PlugIn();
            _here["runs are offered"] = Shell.OffersRuns;
            _here["scenes"] = Enumerable.Range(0, SceneManager.sceneCountInBuildSettings).Select(i => Path.GetFileNameWithoutExtension(SceneUtility.GetScenePathByBuildIndex(i))).ToList();
            _here["switches"] = new Map { ["runs"] = Shell.Config.Run.enabled, ["boss"] = Shell.Config.Boss.enabled, ["set by the test"] = _args.Text("-qa-set") };
            if (!Shell.OffersRuns) throw new InvalidOperationException("The menu offers no runs. Give -qa-set Run.enabled=1 to try them all the same.");
            yield return Seconds(0.6f);
            Check("run UI", "without a kept run the menu begins with the run, and offers a match on its own below", Plain(Focused()) == Plain(UiText.Run(Stages)) && MenuSays(Plain(UiText.Single)) && !MenuSays(Word("Chơi tiếp", "Continue")), MenuTexts());
            yield return Judge("trip-menu");

            // The first stage ---------------------------------------------------------------------------------------------
            yield return Press(Key.Enter);
            yield return PassTheNight();
            Check("run UI", "a run begins with three cards as well", AtTheStartingCards, Shell.Menu.Top?.GetType().Name);
            MatchSession old = Session;
            yield return TakeFirstCard();
            yield return Arrive(old, 0);
            uint opening = View.Cards.Hand(_me).Owned;
            Check("run UI", "the first stage has the card of the menu", CardOffersOf(opening) == 1, opening);
            yield return StageWithTheKeys("one", pictures: true);
            RunCarry carry = Runner.Carry;
            Check("CT-02", "a cleared stage carries the team over", carry != null && carry.Stage == 1, View.Match.Result);
            old = Session;
            yield return Arrive(old, 1);
            Same("in the second stage", carry);
            Check("run save", "between two stages the run lies beside the settings", File.Exists(KeptRun) && new FileInfo(KeptRun).Length < 64 * 1024, File.Exists(KeptRun) ? new FileInfo(KeptRun).Length : -1);
            string kept = File.Exists(KeptRun) ? File.ReadAllText(KeptRun) : null;

            // Giving up in the second stage ---------------------------------------------------------------------------------
            yield return LeaveTheRun(UiText.LeaveRunKept, "trip-leave");
            Check("run UI", "the menu then offers to go on, and that has the focus", Plain(Focused()) == GoOn(), Focused());
            Check("run save", "leaving in the middle of a stage keeps the run of the last safe room", File.Exists(KeptRun) && File.ReadAllText(KeptRun) == kept);
            yield return Judge("trip-menu-kept");

            // A match on its own leaves the kept run alone.
            yield return WalkTo(UiText.Single);
            old = Session;
            yield return PressPlay();
            yield return NewSession(old);
            yield return Until(() => !Shell.IsLoading, LoadTimeout, "the loading screen to go");
            Check("run UI", "a match on its own is no stage of a run", !Session.Stage.Exists && Trip.StageCount == 0 && SceneManager.GetActiveScene().name == GameShell.MatchScene, SceneManager.GetActiveScene().name);
            Session.Controls.RestrictTo(Mine);
            yield return ToTheMenu();
            Check("run save", "a match on its own leaves the kept run alone", File.Exists(KeptRun) && Plain(Focused()) == GoOn(), Focused());

            // A new run asks first.
            yield return WalkTo(UiText.Run(Stages));
            yield return Press(Key.Enter);
            Check("run UI", "a new run asks before it throws the kept one away", Shell.Menu.Top is ConfirmDialog && MenuSays(UiText.NewRunAsk) && MenuSays(UiText.NewRunNote) && Focused() == UiText.Stay, MenuTexts());
            yield return Judge("trip-new-run");
            yield return Press(Key.Enter);
            Check("run UI", "\"Ở lại\" keeps it", Shell.Menu.Top is MainMenuScreen && File.Exists(KeptRun));

            // Going on ------------------------------------------------------------------------------------------------------
            yield return WalkTo(GoOn(), Key.UpArrow);
            old = Session;
            yield return Press(Key.Enter);
            yield return Arrive(old, 1);
            Same("after \"Chơi tiếp\"", carry);
            Check("run save", "a kept run can be continued once", !File.Exists(KeptRun));
            yield return LeaveTheRun(UiText.LeaveRunLost, "trip-leave-lost");
            Check("run UI", "without a safe room since then there is nothing to go on with", !MenuSays(Word("Chơi tiếp", "Continue")) && Plain(Focused()) == Plain(UiText.Run(Stages)), MenuTexts());

            yield return BrokenFiles(kept);
            yield return LostRun();
            yield return WonRun();

            // For the second start of the game.
            Shell.ToMenu();
            yield return Until(() => !Shell.IsLoading && Shell.Menu.Top is MainMenuScreen, LoadTimeout, "the menu");
            File.WriteAllText(KeptRun, kept);
            File.WriteAllText(KeptTruth, kept);
        }

        /// <summary>Since build 5.1 a run asks for the kind of night before the cards. The mild one has the focus until a run is won, the usual one stands to the right of it.</summary>
        private IEnumerator PassTheNight()
        {
#if QA_NEXT
            if (!(Shell.Menu.Top is DifficultyScreen)) yield break;
            yield return Judge("trip-nights");
            yield return Press(Key.RightArrow);
            Check("replay UI", "one step to the right of the mild night is the usual one", Focused().Contains(UiText.Nights[RunVariant.Normal]), Focused());
            yield return Press(Key.Enter);
#else
            yield break;
#endif
        }

        /// <summary>The game was closed and started again.</summary>
        private IEnumerator TripAfterARestart()
        {
            yield return Until(() => Shell != null && !Shell.IsLoading && Shell.Menu.Top is MainMenuScreen, LoadTimeout, "the main menu");
            PlugIn();
            yield return Seconds(0.6f);
            Check("CT-02", "after a restart of the game the menu offers to go on", Plain(Focused()) == GoOn(), MenuTexts());
            var store = new RunSaveStore(KeptTruth, ConfigHash.Of(Shell.Config, null), Shell.Config);
            RunCarry carry = store.Peek();
            Check("run save", "the file is still a run of these rules", carry != null, store.FoundBroken);
            if (carry == null) yield break;
            MatchSession old = Session;
            yield return Press(Key.Enter);
            yield return Arrive(old, 1);
            Same("after a restart of the game", carry);
            Check("run save", "the file is gone once the run goes on", !File.Exists(KeptRun));
            // Two matches with the same carry are the same match.
            ulong first = Fingerprint(carry), second = Fingerprint(carry);
            Check("CT-02", "the kept run always leads to the same match", first == second, first.ToString("x16"));
            File.Delete(KeptTruth);
            yield return ToTheMenu();
        }

        /// <summary>Thirty seconds of six bots.</summary>
        private ulong Fingerprint(RunCarry carry)
        {
            Runner.StartMatch(new MatchSetup { Carry = carry, AutoPlay = true });
            Runner.Paused = true;
            ulong hash = 14695981039346656037ul;
            Runner.StepTicks(1800);
            for (int id = 0; id < View.SurvivorCount; id++)
            {
                SurvivorState s = View.Survivor(id);
                foreach (float value in new[] { s.Position.x, s.Position.z, s.Yaw, s.Health, s.Primary.Magazine, s.Primary.Reserve }) hash = unchecked((hash ^ (uint)value.GetHashCode()) * 1099511628211ul);
            }
            return unchecked((hash ^ (uint)View.Match.ZombiesKilled) * 1099511628211ul);
        }

        // Pieces ------------------------------------------------------------------------------------------------------------

        private List<string> MenuTexts() => Labels(Shell.Menu.Top).Select(l => Plain(l.text)).ToList();
        private static int CardOffersOf(uint cards)
        {
            int count = 0;
            for (; cards != 0u; cards &= cards - 1u) count++;
            return count;
        }

        /// <summary>The loading screen on the way into a stage, and the first look at it.</summary>
        private IEnumerator Arrive(MatchSession old, int stage)
        {
            string name = "stage " + (stage + 1);
            yield return Until(() => Shell.IsLoading, 15f, "the loading screen into " + name);
            float from = Now;
            // Half a second later the road begins to grow.
            yield return Seconds(1.6f);
            LoadingScreen curtain = Curtain;
            bool still = Shell.IsLoading;
            List<string> says = Labels(curtain).Select(l => Plain(l.text)).ToList();
#if QA_NEXT
            _wayThere = says;
#endif
            List<object> problems = TextProblems(curtain);
            bool map = curtain.Query<RunMap>().ToList().Any(Shown);
            yield return Shot("trip-map-" + (stage + 1), 0f);
#if QA_NEXT
            // Two seconds after its beginning the map gives way to a picture of the place.
            yield return Until(() => Now - from >= 2.6f, 5f, "the picture of the place");
            bool place = Shell.IsLoading;
            yield return Shot("trip-place-" + (stage + 1), 0f);
            _here["still on the way at 2.6 s, " + name] = place;
#endif
            yield return NewSession(old);
            float seconds = Now - from;
            yield return Until(() => !Shell.IsLoading, LoadTimeout, "the loading screen to go");
            _here["seconds into " + name] = Now - from;
            Check("run UI", name + ": the way there shows the map, the number of the stage and where it leads for at least 2.5 s, and every text fits",
                still && map && seconds >= Mathf.Min(LoadingScreen.MapSeconds - 0.1f, 2.5f) && says.Contains(Plain(UiText.Stage(stage, Stages))) && problems.Count == 0,
                new Map { ["seconds"] = seconds, ["map"] = map, ["says"] = says, ["problems"] = problems });
            Session.Controls.RestrictTo(Mine);
            _playsOn = true;
            yield return Frames(2);
            Listen();
            _events.Clear();
            StagePlan plan = Trip.Plan;
            string scene = SceneManager.GetActiveScene().name;
            Check("CT-01", name + ": the match is that stage of the run, in the scene of its two pieces", Session.Stage.Exists && Trip.Stage == stage && Trip.StageCount == Stages && scene == RunDirector.SceneFor(plan),
                new Map { ["scene"] = scene, ["wanted"] = RunDirector.SceneFor(plan), ["stage"] = Trip.Stage, ["of"] = Trip.StageCount, ["doors"] = plan.Doors });
            yield return Ready();
            yield return Shot("trip-begin-" + (stage + 1), 0.6f);
            List<string> hud = HudTexts();
            Goal first = stage + 1 == Stages ? Goal.Radio : Out.GateId > 0 ? Goal.GateGo : Goal.Gate1Go;
            Check("run UI", name + ": the HUD says what to do first", hud.Any(t => Plain(t) == Plain(UiText.Objective(first))), hud);
        }

        /// <summary>Everybody has what the safe room gave him.</summary>
        private void Same(string when, RunCarry carry)
        {
            var wrong = new List<string>();
            for (int id = 0; id < View.SurvivorCount; id++)
            {
                SurvivorState s = View.Survivor(id);
                CarriedSurvivor c = carry.Team[id];
                HandState hand = View.Cards.Hand(id);
                if (s.Life != LifeState.Healthy || Mathf.Abs(s.Health - c.Health) > 0.01f) wrong.Add(id + " has " + s.Health + " health instead of " + c.Health);
                if (s.Medkits != c.Medkits) wrong.Add(id + " has " + s.Medkits + " medkits instead of " + c.Medkits);
                if (s.Primary.Id != c.Primary.Id || s.Primary.Magazine + s.Primary.Reserve != c.Primary.Magazine + c.Primary.Reserve) wrong.Add(id + " has " + s.Primary.Id + " " + s.Primary.Magazine + "/" + s.Primary.Reserve + " instead of " + c.Primary.Id + " " + c.Primary.Magazine + "/" + c.Primary.Reserve);
                if (hand.Owned != c.Cards) wrong.Add(id + " has cards " + hand.Owned + " instead of " + c.Cards);
            }
            if (View.Cards.Team.Owned != carry.TeamCards) wrong.Add("the team has cards " + View.Cards.Team.Owned + " instead of " + carry.TeamCards);
            if (Trip.Seed != carry.RunSeed || Trip.Stage != carry.Stage) wrong.Add("stage " + Trip.Stage + " of run " + Trip.Seed);
            Check("CT-02", when + " everybody has the health, medkits, ammunition and cards he left the safe room with", wrong.Count == 0, wrong);
        }

        private IEnumerator LeaveTheRun(string note, string picture)
        {
            yield return Seconds(0.3f);
            _playsOn = false;
            // With the window in front, Esc pauses. Without it the game may have paused by itself in this very frame.
            if (!(Shell.Menu.Top is PauseScreen)) yield return Tap(Key.Escape, 0.06f);
            yield return Until(() => Shell.Menu.Top is PauseScreen, 3f, "the pause");
            yield return Seconds(0.2f);
            yield return WalkTo(UiText.LeaveRun);
            yield return Press(Key.Enter);
            Check("run UI", "leaving a run says what becomes of it", Shell.Menu.Top is ConfirmDialog && MenuSays(UiText.LeaveRunAsk) && MenuSays(Plain(note)) && Focused() == UiText.Stay, MenuTexts());
            yield return Judge(picture);
            yield return Press(Key.RightArrow);
            yield return Press(Key.Enter);
            yield return Until(() => !Shell.IsLoading && Shell.Menu.Top is MainMenuScreen, LoadTimeout, "the menu after leaving the run");
            yield return Seconds(0.5f);
        }

        /// <summary>Without a word about how.</summary>
        private IEnumerator ToTheMenu()
        {
            Shell.AbandonMatch();
            yield return Until(() => !Shell.IsLoading && Shell.Menu.Top is MainMenuScreen, LoadTimeout, "the menu");
            yield return Seconds(0.5f);
        }

        // One stage ---------------------------------------------------------------------------------------------------------

        /// <summary>Gate, breaker, door, roads and cards with the keys. What lies between them is jumped over, and no zombie is in the way.</summary>
        private IEnumerator StageWithTheKeys(string which, bool pictures)
        {
            _noZombies = true;
            QuietBots();
            yield return Frames(3);
            if (Out.GateId > 0) yield return Gate(0);

            // The breaker.
            StandBeside(Out.Breaker, 1f, out Vector3 spot);
            Put(_me, spot);
            yield return FacePoint(Out.Breaker);
            yield return Seconds(0.2f);
            bool asked = HudSays(UiText.Prompt(InteractKind.HoldBreaker, 0, View));
            string alert = UiText.AlertStand;
#if QA_BEHIND
            // Nobody has fought on the way: that is said before, and it costs time.
            int behind = LeftBehind.Waves(View);
            if (behind > 0) alert = UiText.AlertStandLeftBehind;
            string longer = Word("thủ thêm ", "") + UiText.Clock(Mathf.CeilToInt(behind * View.Config.Director.leftBehindWaveSeconds)) + Word(" vì bầy bị bỏ lại", " longer for the horde you skipped");
            Check("LB HUD", "stage " + which + ": at the breaker stands how much longer the stand will be for those who ran past the zombies", behind == 0 ? !HudSays(Word("bị bỏ lại", "horde you skipped")) : HudSays(longer), new Map { ["waves"] = behind, ["wanted"] = longer, ["hud"] = HudTexts() });
            List<object> crowded = TextProblems(Session.Hud.Root);
            Check("AC-24", "stage " + which + ": the prompt at the breaker fits", crowded.Count == 0, crowded);
#endif
            if (pictures) yield return Shot("trip-breaker");
            Hold(Key.E);
            yield return Until(() => View.Match.Phase == MatchPhase.Holdout, 10f, "the stand after the breaker");
            LetGo();
            float shown = -1f;
            yield return Try(() => HudSays(alert) && HudTexts().Any(t => t.StartsWith(Word("Cửa mở sau", "Door opens in"), StringComparison.Ordinal)), 1f, (ok, s) => shown = ok ? s : -1f);
            Check("run UI", "stage " + which + ": E at the breaker starts the stand, and the HUD says so with the time until the door opens", asked && shown >= 0f, new Map { ["prompt"] = asked, ["after"] = shown, ["hud"] = HudTexts() });
            Quick("the stand after the breaker", shown);
            if (pictures) yield return Shot("trip-stand", 0.6f);
            float hold = View.Match.HoldoutSeconds, began = View.Match.Elapsed;

            // Somebody stands in the doorway of the door while it opens.
            int opened = _events.Count;
            yield return Advance(hold + 5f, () => Count(GameplayEventType.SafeDoorOpened, opened) > 0);
            Check("run rules", "stage " + which + ": the door opens when the time is over", Count(GameplayEventType.SafeDoorOpened, opened) == 1, new Vector2(View.Match.Elapsed - began, hold));
            yield return Try(() => HudSays(UiText.AlertSafeDoor), 1f, (ok, s) => shown = ok ? s : -1f);
            Quick("the open door of the safe room", shown);
            if (Out.GateId >= 0)
            {
                Vector3 door = View.Level.Gates[Out.GateId].Center;
                StandBeside(door, 4f, out spot);
                Put(_me, spot);
                yield return FacePoint(door);
                yield return Until(() => View.Gate(Out.GateId).Mode == GateMode.Open, 10f, "the roller door to be up");
                if (pictures) yield return Shot("trip-door-open", 0.3f);
            }

            // One is still outside.
            for (int id = 0; id < 5; id++) Put(id, InTheRoomOf(id));
            Put(5, OutsideTheRoom());
            StandBeside(Out.Door, 0.9f, out spot, inside: true);
            Put(_me, spot);
            yield return FacePoint(Out.Door);
            yield return Seconds(0.3f);
            bool refused = HudSays(UiText.StillOutside(1)) && HudSays(Word("Chưa đóng được, còn người ở ngoài", "Not yet, someone is still outside"));
            Check("run UI", "stage " + which + ": as long as one is outside the HUD says so and the door stays open", refused, HudTexts());
            Check("run UI", "stage " + which + ": and it does not ask to hold the key for a door that waits", !HudTexts().Contains(UiText.Hold), HudTexts());
            if (pictures) yield return Shot("trip-one-outside");
            Hold(Key.E);
            yield return Seconds(1f);
            LetGo();
            bool open = View.Match.Phase == MatchPhase.Holdout || View.Match.Phase != MatchPhase.SafeRoom;
            Put(5, InTheRoomOf(5));
            yield return Seconds(0.3f);
            Check("run UI", "stage " + which + ": E does not shut anybody out, and with all inside it says \"Đóng cửa\"", open && HudSays(UiText.Prompt(InteractKind.CloseSafeDoor, 0, View)) && HudSays(UiText.Objective(Goal.ShutDoor)), HudTexts());
            Hold(Key.E);
            if (pictures && Out.GateId >= 0) yield return Doorstep();
            yield return Until(() => View.Match.Phase == MatchPhase.SafeRoom, 10f, "the door of the safe room to be shut");
            if (pictures && Out.GateId >= 0) for (int i = 0; i < 4; i++) yield return Shot("trip-doorstep-" + (i + 1), i * 0.08f);
            LetGo();
            _mine.Clear();
            // The room waits for the cards of everybody, and only their own brains take some.
            WakeBots();
            yield return SafeRoomWithTheKeys(which, pictures);
        }

        /// <summary>Zombies step over the sill while the door is about to fall: what becomes of them in front of everybody (L-23, L-24)? Pictures only.</summary>
        private IEnumerator Doorstep()
        {
            Vector3 sill = View.Level.Gates[Out.GateId].Center, into = Out.Room.center - sill;
            sill.y = into.y = 0f;
            into = into.normalized;
            yield return FacePoint(sill + Vector3.up * 1.2f);
            // The key is held for two seconds; so late nobody is hit any more.
            yield return Seconds(1.2f);
            for (int i = 0; i < 3; i++)
            {
                Vector3 wanted = sill + into * (0.2f + 0.3f * i) + Vector3.Cross(Vector3.up, into) * (i - 1) * 1.1f;
                if (!UnityEngine.AI.NavMesh.SamplePosition(wanted, out UnityEngine.AI.NavMeshHit hit, 0.6f, UnityEngine.AI.NavMesh.AllAreas)) continue;
                var request = new SpawnRequest { Kind = SpawnKind.Initial, Position = hit.position, Yaw = Quaternion.LookRotation(into).eulerAngles.y, ChaseSpeed = 4.4f, Variant = (byte)i };
                if (Sim.Context.Horde.TrySpawn(request, out ZombieHandle zombie)) _mine.Add((zombie.Slot, zombie.Generation));
            }
            yield return Shot("trip-doorstep-0", 0.05f);
        }

        private Vector3 InTheRoomOf(int id)
        {
            Bounds room = Out.Room;
            Vector3 wanted = new Vector3(room.center.x + (id % 3 - 1) * 1.4f, 0f, room.center.z + (id < 3 ? -0.8f : 0.8f));
            return UnityEngine.AI.NavMesh.SamplePosition(wanted, out UnityEngine.AI.NavMeshHit hit, 2f, UnityEngine.AI.NavMesh.AllAreas) ? hit.position : wanted;
        }

        private Vector3 OutsideTheRoom()
        {
            Vector3 wanted = Out.Breaker;
            StandBeside(wanted, 1f, out Vector3 spot);
            return spot;
        }

        /// <summary>A place to stand near a point, on the side of the room if it must be inside.</summary>
        private void StandBeside(Vector3 point, float distance, out Vector3 spot, bool inside)
        {
            Vector3 center = Out.Room.center, best = InTheRoomOf(0);
            float least = float.MaxValue;
            for (int i = 0; i < 24; i++)
            {
                Vector3 wanted = new Vector3(point.x, 0f, point.z) + Quaternion.Euler(0f, i * 15f, 0f) * Vector3.forward * distance;
                if (!UnityEngine.AI.NavMesh.SamplePosition(wanted, out UnityEngine.AI.NavMeshHit hit, 0.4f, UnityEngine.AI.NavMesh.AllAreas)) continue;
                if (inside && !Out.Room.Contains(hit.position + Vector3.up)) continue;
                float score = Flat(hit.position, center);
                if (score >= least) continue;
                least = score;
                best = hit.position;
            }
            spot = best;
        }

        private IEnumerator SafeRoomWithTheKeys(string which, bool pictures)
        {
            yield return Seconds(0.6f);
            Check("run UI", "stage " + which + ": in the safe room the HUD asks for a road", HudSays(UiText.Objective(Goal.PickRoad)), HudTexts());
            // At the counter, where both boards can be read.
            Vector3 middle = (Out.RoadA + Out.RoadB) * 0.5f;
            StandBeside(middle, 1.3f, out Vector3 spot, inside: true);
            Put(_me, spot);
            yield return FacePoint(middle);
            yield return Seconds(0.4f);
            StagePlan a = Trip.OfferA, b = Trip.OfferB;
            var missing = new List<string>();
            foreach (StagePlan road in new[] { a, b })
                foreach (string words in new[] { UiText.Mark(road.Mark), UiText.Way(road), UiText.RoadRisk(road.Mark, View.Config.Run), UiText.RoadGain(road.Mark, View.Config.Run) })
                    if (!HudTexts().Any(t => Plain(t) == Plain(words))) missing.Add(words);
            List<object> problems = TextProblems(Session.Hud.Root);
            Check("run UI", "stage " + which + ": both boards on the counter can be read: name, places, risk and gain", missing.Count == 0 && problems.Count == 0 && a.Mark != b.Mark, new Map { ["missing"] = missing, ["problems"] = problems });
            if (pictures) yield return Shot("trip-boards");
            yield return FacePoint(Out.RoadA);
            yield return Seconds(0.2f);
            bool prompt = HudTexts().Any(t => Plain(t) == Plain(UiText.Prompt(InteractKind.TakeRoad, 0, View)));
            int voted = _events.Count;
            yield return Tap(Key.E);
            float shown = -1f;
            yield return Try(() => HudSays(UiText.RoadVotes(0, true)) || HudTexts().Any(t => Plain(t) == Plain(UiText.NoticeRoad(a))), 1f, (ok, s) => shown = ok ? s : -1f);
            Check("run UI", "stage " + which + ": E on a board takes that road", prompt && shown >= 0f && Trip.Road == 1, new Map { ["prompt"] = prompt, ["after"] = shown, ["road"] = Trip.Road, ["hud"] = HudTexts() });
            if (pictures) yield return Shot("trip-voted", 0.1f);
            yield return Seconds(0.3f);

            // Every open card with the keys: Tab, unless the board has opened by itself, then 1 as often as there is a turn, own ones and those of the team.
            Check("run UI", "stage " + which + ": then it asks for the cards", View.Match.Phase == MatchPhase.Ended || HudSays(UiText.Objective(Goal.PickCards)) || View.Cards.Hand(_me).Turns == 0, HudTexts());
            int took = 0;
            for (int i = 0; i < 12 && View.Match.Phase != MatchPhase.Ended; i++)
            {
                HandState hand = View.Cards.Hand(_me);
                bool own = hand.Turns > 0, team = View.Cards.Team.Offer.Number != 0 && View.Match.Phase == MatchPhase.SafeRoom;
                if (!own && !team)
                {
                    yield return Seconds(0.3f);
                    continue;
                }
                // On a long frame a short press counts as holding the key, and the board closes with it: then once more, as anybody would.
                for (int press = 0; press < 3 && !Session.Hud.Context.BoardOpen; press++)
                {
                    yield return Tap(Key.Tab, 0.06f);
                    yield return Seconds(0.3f);
                }
                if (!own && Board.Page != BoardPage.Vote)
                {
                    _scroll = -120f;
                    yield return Seconds(0.3f);
                }
                // The board that opens by itself does not take a key at once.
                yield return Seconds(0.5f);
                if (pictures && took == 0) yield return Shot("trip-cards");
                if (pictures && !own) yield return Shot("trip-cards-of-the-team");
                yield return Tap(Key.Digit1);
                took++;
                yield return Seconds(1.1f);
                // Nobody has to look for the second vote: the board goes on to it by itself.
                if (own && View.Cards.Hand(_me).Turns == 0 && View.Cards.Team.Offer.Number != 0 && View.Match.Phase == MatchPhase.SafeRoom)
                    Check("run UI", "stage " + which + ": after the own card the open board goes on to the card of the team", Session.Hud.Context.BoardOpen && Board.Page == BoardPage.Vote, new Map { ["open"] = Session.Hud.Context.BoardOpen, ["page"] = Board.Page });
            }
            yield return Try(() => View.Match.Phase == MatchPhase.Ended, 12f, (ok, s) => shown = ok ? s : -1f);
            Check("run rules", "stage " + which + ": alone, the stage ends as soon as road and cards are chosen", shown >= 0f && View.Match.Result == MatchResult.StageCleared, new Map { ["after"] = shown, ["result"] = View.Match.Result, ["cards taken"] = took, ["turns left"] = View.Cards.Hand(_me).Turns, ["team offer"] = View.Cards.Team.Offer.Number });
        }

        // Ends ----------------------------------------------------------------------------------------------------------------

        private IEnumerator BrokenFiles(string kept)
        {
            foreach ((string what, string text) in new[] { ("nonsense", "{ not a run"), ("nothing", ""), ("a run of other rules", kept?.Replace("\"contentHash\": \"", "\"contentHash\": \"0")), ("a stage that does not exist", kept?.Replace("\"Stage\": 1", "\"Stage\": 9")), ("half a file", kept?.Substring(0, kept.Length / 2)) })
            {
                if (text == null) continue;
                int errors = _errorCount;
                File.WriteAllText(KeptRun, text);
                Shell.ShowMainMenu();
                yield return Seconds(0.4f);
                Check("run save", "run.json with " + what + ": the menu says so once, offers no continuation and logs no error", MenuSays(Plain(UiText.RunBroken)) && !MenuSays(Word("Chơi tiếp", "Continue")) && !File.Exists(KeptRun) && _errorCount == errors, MenuTexts());
                if (what == "nonsense") yield return Judge("trip-menu-broken");
            }
            Shell.ShowMainMenu();
            yield return Seconds(0.3f);
            Check("run save", "the next time the menu does not mention it any more", !MenuSays(Plain(UiText.RunBroken)));
        }

        /// <summary>The whole team dies in the second stage.</summary>
        private IEnumerator LostRun()
        {
            MatchSession old = Session;
            Shell.Run.BeginAt(77, 2, WeaponId.Rifle);
            Shell.LoadStage(Shell.Run.Stage);
            yield return Arrive(old, 1);
            Runner.SetBrain(_me, new ScriptBrain(human: true));
            QuietBots();
            for (int id = 0; id < View.SurvivorCount; id++) Hurt(id, 1000);
            yield return Until(() => Shell.Menu.Top is ResultsScreen, 10f, "the results of a lost run");
            yield return Seconds(0.9f);
            Check("run UI", "a lost run shows how far it came: map, stage and seed of the run", Shell.Menu.Top.Query<RunMap>().ToList().Any(Shown) && MenuSays(UiText.TeamDown) && MenuSays(Plain(UiText.RunSeed(Trip))), MenuTexts());
            yield return Judge("trip-lost");
            yield return Press(Key.Enter);
            yield return Seconds(0.4f);
            Check("run UI", "\"Chơi lại\" after a lost run begins another one with three cards", AtTheStartingCards && Shell.PlaysRuns, Shell.Menu.Top?.GetType().Name);
            yield return Press(Key.Escape);
        }

        /// <summary>The same without the checks on the way, from the menu.</summary>
        private IEnumerator WonRunUpToTheResults()
        {
            Runner.StartMatch(new MatchSetup { Carry = RunShortcut.To(5, Stages, WeaponId.Rifle, Shell.Config, RunVariant.Usual), AutoPlay = true, Debug = new DebugOptions { Invulnerable = true, InfiniteReserve = true } });
            yield return Ready();
            for (int id = 0; id < View.SurvivorCount; id++) FillHand(id);
            yield return Advance(1500f, stepsPerFrame: 120);
            yield return Until(() => Shell.Menu.Top is ResultsScreen, 10f, "the results of a won run");
            yield return Seconds(0.9f);
        }

        /// <summary>The last stage, by six bots that cannot die and have ammunition without end, up to the results.</summary>
        private IEnumerator WonRun()
        {
            MatchSession old = Session;
            Shell.Run.BeginAt(5, Stages, WeaponId.Rifle);
            RunCarry carry = Shell.Run.Carry;
            Shell.LoadStage(Shell.Run.Stage);
            yield return Arrive(old, Stages - 1);
            _noZombies = false;
            Runner.StartMatch(new MatchSetup { Carry = carry, AutoPlay = true, Debug = new DebugOptions { Invulnerable = true, InfiniteReserve = true } });
            yield return Ready();
            for (int id = 0; id < View.SurvivorCount; id++) FillHand(id);
            yield return Advance(1500f, stepsPerFrame: 120);
            Check("CT-03", "the last stage of the scene of the bus station can be won", View.Match.Result == MatchResult.Won, new Map { ["result"] = View.Match.Result, ["reason"] = View.Match.Reason, ["seconds"] = View.Match.Elapsed, ["boss"] = Count(GameplayEventType.BossKilled) });
            yield return Until(() => Shell.Menu.Top is ResultsScreen, 10f, "the results of a won run");
            yield return Seconds(0.9f);
            Check("run UI", "a won run shows the whole way on the map", Shell.Menu.Top.Query<RunMap>().ToList().Any(Shown) && (View.Match.Result != MatchResult.Won || MenuSays(UiText.Won)) && MenuSays(Plain(UiText.RunSeed(Trip))), MenuTexts());
            yield return Judge("trip-won");
#if QA_NEXT
            // With the seven cards everybody has by then.
            yield return PictureOfTheTrip("trip-won-picture");
#endif
        }
    }
}
#endif
