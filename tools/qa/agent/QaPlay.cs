using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GameZombie.Client;
using GameZombie.Host;
using GameZombie.Sim;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace GameZombie.Qa
{
    /// <summary>Scenarios that play: the whole loop, every control, reviving, idling at switches, every way a match ends.</summary>
    public sealed partial class QaAgent
    {
        // AC-28 taken apart ------------------------------------------------------------------------

        /// <summary>
        /// The live managed heap after a full collection and the assets in memory, always at the first step of a match, match after
        /// match the way a player starts them. What grows from the second match on is kept by somebody.
        /// </summary>
        private IEnumerator Leak()
        {
            int rounds = _args.Whole("-qa-rounds", 9);
            var total = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Total Used Memory");
            var graphics = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Gfx Used Memory");
            yield return AtMenu();
            yield return PressPlay();
            var list = new List<object>();
            _here["rounds"] = list;
            var live = new List<float>();
            var native = new List<float>();
            MatchSession last = null;
            for (int round = 0; round < rounds; round++)
            {
                yield return NewSession(last);
                last = Session;
                _noZombies = false;
                Runner.SetBrain(_me, null);
                yield return Until(() => !Shell.IsLoading, LoadTimeout, "the loading screen to go");
                yield return Until(() => View.Match.Tick >= 1, 10f, "the first step");
                bool paused = Runner.Paused;
                Runner.Paused = true;
                yield return Resources.UnloadUnusedAssets();
                for (int i = 0; i < 3; i++)
                {
                    GC.Collect();
                    GC.WaitForPendingFinalizers();
                    yield return null;
                }
                live.Add(GC.GetTotalMemory(true) / 1048576f);
                native.Add(total.LastValue / 1048576f);
                list.Add(new Map
                {
                    ["round"] = round, ["liveManagedMB"] = live[round], ["totalUsedMB"] = native[round], ["graphicsMB"] = graphics.Valid ? graphics.LastValue / 1048576f : -1f,
                    ["gameObjects"] = Resources.FindObjectsOfTypeAll<GameObject>().Length, ["components"] = Resources.FindObjectsOfTypeAll<Component>().Length,
                    ["textures"] = Resources.FindObjectsOfTypeAll<Texture>().Length, ["renderTextures"] = Resources.FindObjectsOfTypeAll<RenderTexture>().Length,
                    ["meshes"] = Resources.FindObjectsOfTypeAll<Mesh>().Length, ["materials"] = Resources.FindObjectsOfTypeAll<Material>().Length,
                    ["clips"] = Resources.FindObjectsOfTypeAll<AudioClip>().Length, ["scriptableObjects"] = Resources.FindObjectsOfTypeAll<ScriptableObject>().Length
                });
                Runner.Paused = paused;
                yield return Advance(1800f, stepsPerFrame: 120);
                yield return Until(() => Shell.Menu.Contains<ResultsScreen>(), 30f, "the results of round " + round);
                yield return Seconds(0.9f);
                if (round + 1 < rounds) yield return PressPlay();
            }
            total.Dispose();
            graphics.Dispose();
            // The first match creates what all later ones use again.
            float perMatch = (live[rounds - 1] - live[1]) / (rounds - 2), nativePerMatch = (native[rounds - 1] - native[1]) / (rounds - 2);
            _here["managed MB per match"] = perMatch;
            _here["total MB per match"] = nativePerMatch;
            Check("AC-28", "the live managed heap does not grow from match to match (under 0.1 MB)", perMatch < 0.1f, live);
            Check("AC-28", "the memory of the engine does not grow from match to match (under 2 MB)", nativePerMatch < 2f, native);
        }

        // AC-02, AC-26 ----------------------------------------------------------------------------

        /// <summary>
        /// Menu, match, results, and "Chơi lại" again and again, with the seeds the game picks itself. The first match runs with
        /// a picture, the others as fast as they can. qa.py compares the results screen with the log of the game.
        /// </summary>
        private IEnumerator Replay()
        {
            int rounds = _args.Whole("-qa-rounds", 6);
            yield return AtMenu();
            yield return Shot("menu");
            yield return PressPlay();
            var list = new List<object>();
            _here["rounds"] = list;
            MatchSession last = null;
            string firstStart = null;
            int firstObjects = 0;
            for (int round = 0; round < rounds; round++)
            {
                yield return NewSession(last);
                last = Session;
                Listen();
                _noZombies = false;
                var map = new Map { ["round"] = round, ["tickWhenSeen"] = View.Match.Tick, ["seed"] = View.Match.Seed };
                list.Add(map);
                Map before = Beginning();
                // A quick machine is a few steps into the match before we see it.
                uint seen = View.Match.Tick;
                float moved = Enumerable.Range(0, View.SurvivorCount).Max(id => Flat(View.Survivor(id).Position, View.Level.SurvivorSpawns[id].Position));
                int humans = 0;
                float closest = float.MaxValue;
                var offGround = new List<object>();
                for (int id = 0; id < View.SurvivorCount; id++)
                {
                    SurvivorState s = View.Survivor(id);
                    if (s.IsHuman) humans++;
                    for (int other = 0; other < id; other++) closest = Mathf.Min(closest, Vector3.Distance(s.Position, View.Survivor(other).Position));
                    if (!NavMesh.SamplePosition(s.Position, out NavMeshHit ground, 0.4f, GateMask()) || !HasPath(s.Position, View.Level.Route[1].Position, out _)) offGround.Add(s.Position);
                }
                Check("AC-01", "round " + round + ": one player and five bots, nobody inside another, everybody on walkable ground with a way to the first waypoint",
                    View.SurvivorCount == 6 && humans == 1 && closest >= 2f * View.Config.Survivor.capsuleRadius && offGround.Count == 0,
                    new Map { ["survivors"] = View.SurvivorCount, ["humans"] = humans, ["closestPair"] = closest, ["offGround"] = offGround });
                // From here on six bots play, so the match ends by itself.
                Runner.SetBrain(_me, null);
                yield return Until(() => !Shell.IsLoading, LoadTimeout, "the loading screen to go");
                yield return Until(() => View.Match.Tick >= 1, 10f, "the first step");
                map["start"] = before;
                map["objects"] = FindObjectsByType<Transform>(FindObjectsInactive.Include).Length;
                string start = Json.Write(before);
                if (round == 0)
                {
                    firstStart = start;
                    firstObjects = (int)map["objects"];
                }
                bool pristine = Pristine(out string wrong);
                Check("AC-02", "round " + round + ": six healthy survivors, full guns, untouched items, closed gates, no statistics", pristine, wrong);
                Check("AC-02", "round " + round + ": the wanderers of a new match, nothing killed",
                    View.Zombies.AliveCount == AtTheStart() && View.Match.ZombiesKilled == 0, new Vector2(View.Zombies.AliveCount, AtTheStart()));
                Check("AC-02", "round " + round + ": starts exactly like round 0, with a seed of its own",
                    start == firstStart && list.Take(round).All(other => !((Map)other)["seed"].Equals(map["seed"])), start == firstStart ? null : before);
                Check("AC-02", "round " + round + ": everybody stands where the level puts him", moved <= 0.05f + seen * SimTime.TickSeconds * View.Config.Survivor.sprintSpeed, new Vector2(moved, seen));
                Check("AC-02", "round " + round + ": no objects left over from the match before", Mathf.Abs((int)map["objects"] - firstObjects) <= 5, map["objects"]);
                if (round == 0)
                {
                    Runner.SpeedMultiplier = _args.Number("-qa-speed", 10f);
                    yield return Until(() => View.Match.Phase == MatchPhase.Ended, 600f, "the end of round " + round);
                }
                else yield return Advance(1800f, stepsPerFrame: 120);
                yield return Until(() => Shell.Menu.Contains<ResultsScreen>(), 30f, "the results of round " + round);
                yield return Seconds(0.9f);
                map["screen"] = Labels(Shell.Menu.Top).Select(l => l.text).ToList();
                map["truth"] = Outcome();
                List<object> problems = TextProblems(Shell.Menu.Top);
                Check("AC-26", "round " + round + ": every text of the results fits", problems.Count == 0, problems);
#if QA_ROGUE
                CardConfig all = View.Config.Cards;
                int cells = Shell.Menu.Top.Query<CardCell>().ToList().Count, held = Enumerable.Range(0, 6).Sum(id => all.cards.Count(card => (View.Cards.Hand(id).Owned & 1u << (int)card.id) != 0u));
                string teamCards = UiText.TeamCardList(UiText.CardList(View.Cards.Team.Owned, all));
                Check("AC-26", "round " + round + ": the results show every card of everybody, those of the team and a title for each", cells == held && held > 0 && MenuSays(teamCards) &&
                    RunTitles.Choose(Enumerable.Range(0, 6).Select(id => View.Survivor(id).Stats).ToArray()).All(title => MenuSays(UiText.Title(title))), new Map { ["cells"] = cells, ["cards"] = held, ["team"] = teamCards });
#endif
                yield return Shot("results-" + round);
                if (round + 1 < rounds) yield return PressPlay();
            }
            // Up and down belong to the table where it can show cards.
#if QA_ROGUE
            yield return WalkTo(UiText.ToMenu, Key.RightArrow);
#else
            yield return WalkTo(UiText.ToMenu);
#endif
            Check("AC-02", "the keyboard reaches \"Về menu\" on the results", Focused() == UiText.ToMenu, Focused());
            yield return Press(Key.Enter);
            yield return Until(() => !Shell.IsLoading && Shell.Menu.Top is MainMenuScreen, LoadTimeout, "the menu after the results");
            Check("AC-02", "the results lead back to the menu", true);
        }

        private IEnumerator AtMenu()
        {
            yield return Until(() => Shell != null && !Shell.IsLoading, LoadTimeout, "the game");
            if (!(Shell.Menu.Top is MainMenuScreen)) Shell.ToMenu();
            yield return Until(() => !Shell.IsLoading && Shell.Menu.Top is MainMenuScreen, LoadTimeout, "the main menu");
            PlugIn();
            yield return Seconds(0.5f);
        }

        private Map Beginning()
        {
            var team = new List<object>();
            for (int id = 0; id < View.SurvivorCount; id++)
            {
                SurvivorState s = View.Survivor(id);
                team.Add(new Map
                {
                    ["id"] = id, ["life"] = s.Life, ["health"] = s.Health, ["medkits"] = s.Medkits,
                    ["gun"] = s.Primary.Id + " " + s.Primary.Magazine + "/" + s.Primary.Reserve, ["pistol"] = s.Pistol.Magazine,
                    ["stats"] = s.Stats.Kills + s.Stats.Headshots + s.Stats.TimesDowned + s.Stats.RevivesDone + s.Stats.ShotsFired + s.Stats.ShotsHit
                });
            }
            int items = 0;
            for (int i = 0; i < View.PickupCount; i++) if (View.Pickup(i).Available) items++;
            int closed = 0;
            for (int i = 0; i < View.GateCount; i++) if (View.Gate(i).Mode == GateMode.Closed) closed++;
            return new Map { ["team"] = team, ["items"] = items, ["closedGates"] = closed, ["kills"] = View.Match.ZombiesKilled };
        }

        private bool Pristine(out string wrong)
        {
            var problems = new List<string>();
            if (View.SurvivorCount != 6) problems.Add("survivors " + View.SurvivorCount);
            for (int id = 0; id < View.SurvivorCount; id++)
            {
                SurvivorState s = View.Survivor(id);
                WeaponConfig gun = View.Config.Weapons[(int)s.Primary.Id], pistol = View.Config.Weapons[(int)WeaponId.Pistol];
                if (s.Life != LifeState.Healthy || s.Health != View.Config.Survivor.maxHealth) problems.Add(id + " health " + s.Health);
                if (s.Medkits != View.Config.Survivor.startMedkits) problems.Add(id + " medkits " + s.Medkits);
                if (s.Primary.Magazine != gun.magazineSize || s.Primary.Reserve != gun.reserveStart || s.Pistol.Magazine != pistol.magazineSize) problems.Add(id + " ammunition");
                if (s.Stats.Kills + s.Stats.TimesDowned + s.Stats.RevivesDone + s.Stats.ShotsFired != 0) problems.Add(id + " statistics");
            }
            for (int i = 0; i < View.PickupCount; i++) if (!View.Pickup(i).Available && PutOut(i)) problems.Add("item " + i + " is gone");
            for (int i = 0; i < View.GateCount; i++) if (View.Gate(i).Mode != GateMode.Closed) problems.Add("gate " + i + " " + View.Gate(i).Mode);
            wrong = problems.Count > 0 ? string.Join(", ", problems) : null;
            return problems.Count == 0;
        }

        private Map Outcome()
        {
            MatchState match = View.Match;
            var team = new List<object>();
            for (int id = 0; id < View.SurvivorCount; id++)
            {
                SurvivorStats s = View.Survivor(id).Stats;
                team.Add(new Map { ["kills"] = s.Kills, ["downs"] = s.TimesDowned, ["revives"] = s.RevivesDone, ["outcome"] = s.Outcome });
            }
            return new Map
            {
                ["result"] = match.Result, ["reason"] = match.Reason, ["seconds"] = match.Elapsed, ["kills"] = match.ZombiesKilled,
                ["escaped"] = match.EscapedCount, ["seed"] = match.Seed, ["team"] = team
            };
        }

        // AC-03, AC-25 latency --------------------------------------------------------------------

        private IEnumerator Controls()
        {
            yield return Fresh(1, quietBots: true, noZombies: true);
            SurvivorConfig body = View.Config.Survivor;
            Vector3 near = View.Level.Route[Mathf.Min(1, View.Level.Route.Count - 1)].Position;
            FindRoom(near, 12f, 12f, out Vector3 room, out float yaw);
            _here["room"] = room;
            Put(_me, room);
            yield return Face(yaw);
            yield return Shot("controls-start");

            yield return MouseLook();
            yield return Moves(body, room, yaw);
            yield return Guns();
            yield return Shoves();
            yield return Heals(body);
            yield return PausedInput();
            yield return Items(body);
            yield return Mates(body, room, yaw);
            for (int gate = 0; gate < View.GateCount; gate++) yield return Gate(gate);
            yield return Radio();
        }

        private IEnumerator MouseLook()
        {
            float expected = 50f * Session.DegreesPerPixel;
            SurvivorState before = Me;
            _turn = new Vector2(50f, 0f);
            yield return Steps(5);
            float turned = Mathf.DeltaAngle(before.Yaw, Me.Yaw);
            Check("AC-03", "mouse: 50 px to the right turn right by the sensitivity", Mathf.Abs(turned - expected) < 0.1f, new Vector2(turned, expected));
            before = Me;
            _turn = new Vector2(0f, 50f);
            yield return Steps(5);
            Check("AC-03", "mouse: up looks up", Mathf.Abs(before.Pitch - Me.Pitch - expected) < 0.1f, before.Pitch - Me.Pitch);
            yield return Face(Me.Yaw);
        }

        private IEnumerator Moves(SurvivorConfig body, Vector3 room, float yaw)
        {
            yield return Move("W walks forward", room, yaw, Vector3.forward, body.walkSpeed, 1f, Key.W);
            yield return Move("S walks back", room, yaw, Vector3.back, body.walkSpeed * body.backpedalMultiplier, 0.35f, Key.S);
            yield return Move("A steps left", room, yaw, Vector3.left, body.walkSpeed, 0.35f, Key.A);
            yield return Move("D steps right", room, yaw, Vector3.right, body.walkSpeed, 0.35f, Key.D);
            yield return Move("Shift runs", room, yaw, Vector3.forward, body.sprintSpeed, 1f, Key.W, Key.LeftShift);
            yield return Move("Ctrl walks crouched", room, yaw, Vector3.forward, body.crouchSpeed, 1f, Key.W, Key.LeftCtrl);

            Put(_me, room);
            yield return Seconds(0.3f);
            float eyes = Session.Eyes.transform.position.y;
            Hold(Key.LeftCtrl);
            yield return Seconds(0.6f);
            bool down = Me.Crouching;
            float lower = eyes - Session.Eyes.transform.position.y;
            LetGo();
            yield return Seconds(0.6f);
            Check("AC-03", "Ctrl crouches while held and lowers the eyes", down && !Me.Crouching && lower > 0.4f, lower);

            float floor = Me.Position.y, top = floor, pressed = Now, left = -1f;
            Hold(Key.Space);
            for (float until = Now + 1.2f; Now < until;)
            {
                if (left < 0f && Me.Position.y > floor + 0.01f) left = Now - pressed;
                top = Mathf.Max(top, Me.Position.y);
                if (Now - pressed > 0.1f) LetGo();
                yield return null;
            }
            Check("AC-03", "Space jumps as high as configured and lands", Mathf.Abs(top - floor - body.jumpHeight) < 0.15f && Me.Grounded, new Vector2(top - floor, body.jumpHeight));
            _here["jumpLatencyMs"] = left * 1000f;
        }

        private IEnumerator Move(string what, Vector3 room, float yaw, Vector3 direction, float speed, float seconds, params Key[] keys)
        {
            LetGo();
            Put(_me, room);
            yield return Face(yaw);
            float pressed = Now, reacted = -1f;
            Hold(keys);
            for (float until = Now + 0.25f; Now < until;)
            {
                if (reacted < 0f && Flat(Me.Position, room) > 0.005f) reacted = Now - pressed;
                yield return null;
            }
            Vector3 from = Me.Position;
            float t = View.Match.Elapsed;
            yield return Seconds(seconds);
            Vector3 moved = Quaternion.Euler(0f, -Me.Yaw, 0f) * (Me.Position - from);
            float measured = new Vector2(moved.x, moved.z).magnitude / Mathf.Max(0.01f, View.Match.Elapsed - t);
            LetGo();
            yield return Seconds(0.25f);
            Check("AC-03", what, Vector3.Dot(moved.normalized, direction) > 0.97f && Mathf.Abs(measured - speed) < speed * 0.12f,
                new Map { ["metresPerSecond"] = measured, ["expected"] = speed, ["firstMoveMs"] = reacted * 1000f });
        }

        private IEnumerator Guns()
        {
            WeaponConfig rifle = View.Config.Weapons[(int)Me.Primary.Id];
            int from = _events.Count, magazine = Me.Primary.Magazine;
            float pressed = Now, shotAt = -1f, hudAt = -1f;
            _left = true;
            for (float until = Now + 0.6f; Now < until;)
            {
                if (shotAt < 0f && Count(GameplayEventType.ShotFired, from, e => e.ActorId == _me) > 0) shotAt = Now;
                if (shotAt >= 0f && hudAt < 0f && HudTexts().Contains(Me.Primary.Magazine.ToString()) && Me.Primary.Magazine < magazine) hudAt = Now;
                yield return null;
            }
            _left = false;
            yield return Seconds(0.15f);
            int shots = Count(GameplayEventType.ShotFired, from, e => e.ActorId == _me);
            Check("AC-03", "left mouse button fires and uses ammunition", shots > 1 && Me.Primary.Magazine == magazine - shots,
                new Map { ["shots"] = shots, ["firstShotMs"] = (shotAt - pressed) * 1000f, ["roundsPerMinute"] = rifle.roundsPerMinute });
            Check("AC-25", "the magazine on the HUD follows within 0.2 s", hudAt >= 0f && hudAt - shotAt <= 0.2f, (hudAt - shotAt) * 1000f);

            Camera camera = Session.Eyes.GetComponent<Camera>();
            float wide = camera.fieldOfView;
            _right = true;
            yield return Seconds(0.6f);
            bool aimed = Me.Aiming && Me.AdsProgress > 0.99f;
            float narrow = camera.fieldOfView;
            yield return Shot("controls-aim");
            _right = false;
            yield return Seconds(0.6f);
            Check("AC-03", "right mouse button aims", aimed && narrow < wide - 3f && Me.AdsProgress < 0.01f, new Vector2(wide, narrow));
#if QA_SIGHTCLICK
            string aim = Shell.Devices.Keys[KeyAction.Aim];
            yield return RawTap(aim);
            yield return Seconds(0.6f);
            bool stays = Session.SightsUp && Me.AdsProgress > 0.99f;
            yield return RawTap(aim);
            yield return Seconds(0.6f);
            Check("AC-03", "one click aims, and the next one ends it", stays && !Session.SightsUp && Me.AdsProgress < 0.01f, stays);
#endif

            from = _events.Count;
            int reserve = Me.Primary.Reserve, missing = rifle.magazineSize - Me.Primary.Magazine;
            yield return Tap(Key.R);
            bool started = Count(GameplayEventType.ReloadStarted, from, e => e.ActorId == _me) == 1, says = HudSays(UiText.Reloading);
            yield return Until(() => Count(GameplayEventType.ReloadFinished, from, e => e.ActorId == _me) > 0, 8f, "the reload");
            yield return Frames(2);
            Check("AC-03", "R reloads: full magazine, the reserve pays for it", started && Me.Primary.Magazine == rifle.magazineSize && Me.Primary.Reserve == reserve - missing,
                Me.Primary.Magazine + "/" + Me.Primary.Reserve);
            Check("AC-25", "the HUD says that the gun is reloading", says);

            yield return Tap(Key.Digit2);
            yield return Seconds(0.1f);
            bool pistol = Me.Active == WeaponSlot.Pistol;
            yield return Until(() => Me.EquipLeft <= 0f, 3f, "the pistol");
            from = _events.Count;
            _left = true;
            yield return Seconds(0.08f);
            _left = false;
            yield return Seconds(0.2f);
            bool fired = Count(GameplayEventType.ShotFired, from, e => e.ActorId == _me && e.Param == (byte)WeaponId.Pistol) >= 1;
            yield return Tap(Key.Digit1);
            yield return Seconds(0.1f);
            Check("AC-03", "2 takes the pistol, which fires, and 1 takes the primary gun", pistol && fired && Me.Active == WeaponSlot.Primary);
            _scroll = 120f;
            yield return Seconds(0.3f);
            bool scrolled = Me.Active == WeaponSlot.Pistol;
            _scroll = -120f;
            yield return Seconds(0.3f);
            Check("AC-03", "the mouse wheel changes the gun, and back", scrolled && Me.Active == WeaponSlot.Primary);
            yield return Until(() => Me.EquipLeft <= 0f, 3f, "the primary gun");
        }

        private IEnumerator Shoves()
        {
            int from = _events.Count;
            yield return Tap(Key.F);
            yield return Seconds(0.1f);
            Check("AC-03", "F shoves", Count(GameplayEventType.Shoved, from, e => e.ActorId == _me) == 1);
            yield return Tap(Key.F);
            yield return Seconds(0.1f);
            Check("AC-33", "a second shove during the cooldown does nothing", Count(GameplayEventType.Shoved, from, e => e.ActorId == _me) == 1);
        }

        private IEnumerator Heals(SurvivorConfig body)
        {
            Restore(_me);
            Hurt(_me, 70);
            float t = Now, shown = -1f;
            yield return Try(() => HudTexts().Contains("30"), 0.5f, (ok, s) => shown = ok ? s : -1f);
            Quick("lost health", shown);
            int from = _events.Count;
            Hold(Key.Digit4);
            yield return Seconds(1f);
            bool busy = Me.Action == HoldAction.HealSelf, says = HudSays(UiText.Doing(HoldAction.HealSelf, 0));
            LetGo();
            yield return Seconds(0.2f);
            Check("AC-34", "letting go of 4 too early keeps health and medkit", busy && Me.Health == 30 && Me.Medkits == 1 && Me.Action == HoldAction.None, Me.Health);
            Check("AC-25", "the HUD shows the held action", says);
            t = View.Match.Elapsed;
            Hold(Key.Digit4);
            yield return Until(() => Count(GameplayEventType.Healed, from, e => e.TargetId == _me) > 0, 6f, "healing");
            float took = View.Match.Elapsed - t;
            LetGo();
            yield return Seconds(0.1f);
            Check("AC-03", "holding 4 heals and uses one medkit", Me.Health == 30 + body.medkitHealAmount && Me.Medkits == 0 && Mathf.Abs(took - body.medkitUseSeconds) < 0.2f, took);
            Hurt(_me, 30);
            from = _events.Count;
            yield return Tap(Key.Digit4, 0.3f);
            Check("AC-25", "4 without a medkit is answered on screen", Count(GameplayEventType.CommandRejected, from, e => e.ActorId == _me) == 1 && HudSays(Word("Không có túi cứu thương", "No medkit")));
            Restore(_me);
        }

        /// <summary>Everything is pressed while the pause menu is open; nothing may reach the match.</summary>
        private IEnumerator PausedInput()
        {
            yield return Seconds(1.6f);
            yield return Tap(Key.Escape);
            yield return Seconds(0.2f);
            Check("AC-03", "Esc opens the pause menu and stops the match", Shell.Menu.Top is PauseScreen && Runner.Paused);
            SurvivorState before = Me;
            uint tick = View.Match.Tick;
            int from = _events.Count;
            Hold(Key.W, Key.LeftShift, Key.R, Key.F, Key.E, Key.Digit2, Key.Digit4, Key.LeftCtrl);
            _left = _right = true;
            for (float until = Now + 1f; Now < until;)
            {
                _turn = new Vector2(30f, 10f);
                yield return null;
            }
            LetGo();
            yield return Frames(3);
            bool still = Shell.Menu.Top is PauseScreen;
            Check("AC-03", "while paused no input reaches the match", still && View.Match.Tick == tick && Me.Position == before.Position && Me.Yaw == before.Yaw && Me.Pitch == before.Pitch &&
                Me.Primary.Magazine == before.Primary.Magazine && Me.Active == before.Active && Me.Medkits == before.Medkits && _events.Count == from, View.Match.Tick - tick);
            // The button is still down when the menu closes.
            _left = true;
            yield return Frames(3);
            from = _events.Count;
            yield return Tap(Key.Escape);
            yield return Seconds(0.6f);
            bool closed = Shell.Menu.Count == 0 && !Runner.Paused;
            int shots = Count(GameplayEventType.ShotFired, from, e => e.ActorId == _me);
            bool turned = Mathf.Abs(Mathf.DeltaAngle(before.Yaw, Me.Yaw)) > 0.05f;
            _left = false;
            yield return Seconds(0.1f);
            _left = true;
            yield return Seconds(0.2f);
            _left = false;
            int later = Count(GameplayEventType.ShotFired, from, e => e.ActorId == _me);
            Check("AC-03", "Esc resumes; the click that was held in the menu does not fire, the next one does", closed && shots == 0 && later > 0, new Vector2(shots, later));
            Check("AC-03", "the view does not jump when the match resumes", !turned, Mathf.DeltaAngle(before.Yaw, Me.Yaw));
            Session.SendMessage("OnApplicationFocus", false, SendMessageOptions.DontRequireReceiver);
            yield return Frames(3);
            _here["pauseOnFocusLoss"] = Shell.Menu.Top is PauseScreen;
            if (Shell.Menu.Top is PauseScreen) yield return Tap(Key.Escape);
            yield return Seconds(0.2f);
        }

        private bool StandBeside(Vector3 point, float distance, out Vector3 spot)
        {
            int mask = GateMask();
            for (int step = 0; step < 24; step++)
            {
                Vector3 wanted = point + Quaternion.Euler(0f, step * 15f, 0f) * Vector3.back * distance;
                wanted.y = 0f;
                if (NavMesh.SamplePosition(wanted, out NavMeshHit hit, 0.35f, mask) && Flat(hit.position, point) < distance + 0.3f)
                {
                    spot = hit.position;
                    return true;
                }
            }
            spot = point;
            return false;
        }

        private IEnumerator Items(SurvivorConfig body)
        {
            foreach (PickupKind kind in new[] { PickupKind.AmmoBox, PickupKind.Medkit })
            {
                int item = -1, other = -1;
                Vector3 spot = default, otherSpot = default;
                for (int i = 0; i < View.PickupCount; i++)
                {
                    if (View.Pickup(i).Kind != kind || !View.Pickup(i).Available || !StandBeside(View.Pickup(i).Position, 1.1f, out Vector3 place)) continue;
                    if (item < 0)
                    {
                        item = i;
                        spot = place;
                    }
                    else if (other < 0)
                    {
                        other = i;
                        otherSpot = place;
                    }
                }
                if (item < 0 || other < 0)
                {
                    Check("AC-03", kind + ": two items can be reached on foot", false);
                    continue;
                }
                Restore(_me);
                Sim.Context.Survivors[_me].Medkits = 0;
                Sim.Context.Survivors[_me].Primary.Reserve = 10;
                Put(_me, spot);
                yield return FacePoint(View.Pickup(item).Position);
                yield return Seconds(0.2f);
                bool prompt = HudSays(UiText.Prompt(InteractKind.Pickup, item, View));
                yield return Shot("controls-pickup-" + kind);
                yield return Tap(Key.E);
                yield return Seconds(0.1f);
                bool got = kind == PickupKind.Medkit ? Me.Medkits == 1 : Me.Primary.Reserve == 10 + View.Config.Weapons[(int)Me.Primary.Id].boxRounds;
                Check("AC-03", "E picks up: " + kind, got && !View.Pickup(item).Available, View.Pickup(item).Position);
                Check("AC-25", "the HUD offers to pick up: " + kind, prompt);

                Restore(_me);
                Sim.Context.Survivors[_me].Primary.Reserve = View.Config.Weapons[(int)Me.Primary.Id].reserveMax;
                Put(_me, otherSpot);
                yield return FacePoint(View.Pickup(other).Position);
                yield return Seconds(0.2f);
                bool full = HudSays(kind == PickupKind.Medkit ? UiText.RejectMedkitFull : UiText.RejectAmmoFull);
                yield return Tap(Key.E);
                yield return Seconds(0.1f);
                Check("AC-06", "a full survivor leaves the item and is told why: " + kind, View.Pickup(other).Available && full);
                // The refusal covers the next prompt for 1.5 s.
                yield return Seconds(1.7f);
            }
            Restore(_me);
        }

        private IEnumerator Mates(SurvivorConfig body, Vector3 room, float yaw)
        {
            Restore(_me);
            Restore(1);
            Put(_me, room);
            Put(1, room + Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * 1.2f);
            yield return Seconds(0.2f);
            Hurt(1, 1000);
            float shown = -1f;
            yield return Try(() => HudTexts().Any(t => t.StartsWith(Word("GỤC ", "DOWN "))), 0.5f, (ok, s) => shown = ok ? s : -1f);
            Quick("a downed teammate", shown);
            yield return FacePoint(View.Survivor(1).Position + Vector3.up * 0.3f);
            yield return Seconds(0.2f);
            bool prompt = HudSays(UiText.Prompt(InteractKind.Revive, 1, View));
            yield return Shot("controls-revive");
            int from = _events.Count;
            Hold(Key.E);
            yield return Seconds(1.5f);
            bool busy = Me.Action == HoldAction.Revive && Me.ActionProgress > 0.2f;
            LetGo();
            yield return Seconds(0.2f);
            Check("AC-09", "letting go of E stops the revive and loses the progress", busy && Me.Action == HoldAction.None && View.Survivor(1).Life == LifeState.Downed && View.Survivor(1).ReviverId < 0);
            Hold(Key.E);
            yield return Until(() => Me.Action == HoldAction.Revive, 2f, "the revive to begin");
            float t = View.Match.Elapsed;
            yield return Until(() => Count(GameplayEventType.SurvivorRevived, from) > 0, 8f, "the revive");
            float took = View.Match.Elapsed - t;
            LetGo();
            yield return Seconds(0.1f);
            Check("AC-03", "holding E revives a teammate", prompt && View.Survivor(1).Life == LifeState.Healthy && View.Survivor(1).Health == body.revivedHealth && Mathf.Abs(took - body.reviveSeconds) < 0.2f, took);

            prompt = HudSays(UiText.Prompt(InteractKind.HealOther, 1, View));
            from = _events.Count;
            Hold(Key.E);
            yield return Until(() => Count(GameplayEventType.Healed, from, e => e.TargetId == 1 && e.ActorId == _me) > 0, 8f, "healing the teammate");
            LetGo();
            yield return Seconds(0.1f);
            Check("AC-03", "holding E heals a teammate with one's own medkit", prompt && View.Survivor(1).Health == Mathf.Min(100, body.revivedHealth + body.medkitHealAmount) && Me.Medkits == 0, View.Survivor(1).Health);
            Restore(1);
            Put(1, View.Level.SurvivorSpawns[1].Position);
        }

        private IEnumerator Gate(int id)
        {
            GateDef gate = View.Level.Gates[id];
            Restore(_me);
            if (!StandBeside(gate.SwitchPosition, 1f, out Vector3 spot))
            {
                Check("AC-31", "gate " + id + ": the switch can be reached", false, gate.SwitchPosition);
                yield break;
            }
            // Too far away first.
            StandBeside(gate.SwitchPosition, 4f, out Vector3 far);
            Put(_me, far);
            yield return FacePoint(gate.SwitchPosition);
            Hold(Key.E);
            yield return Seconds(2.2f);
            LetGo();
            Check("AC-31", "gate " + id + ": holding E from " + Flat(far, gate.SwitchPosition).ToString("0.0") + " m does nothing", View.Gate(id).Mode == GateMode.Closed);
            Put(_me, spot);
            yield return FacePoint(gate.SwitchPosition);
            yield return Seconds(0.2f);
            bool prompt = HudSays(UiText.Prompt(InteractKind.OpenGate, id, View));
            yield return Shot("controls-gate" + (id + 1) + "-switch");
            Hold(Key.E);
            // A card may shorten it to half a second.
            yield return Seconds(CardRules.HoldSeconds(View, 0, HoldAction.OpenGate) * 0.4f);
            float held = Me.Action == HoldAction.OpenGate ? Me.ActionProgress : 0f;
            string state = Describe();
            LetGo();
            yield return Seconds(1f);
            Check("AC-31", "gate " + id + ": letting go too early does nothing", held > 0.1f && View.Gate(id).Mode == GateMode.Closed && Me.Action == HoldAction.None, new object[] { held, state });
            Hold(Key.E);
            yield return Until(() => View.Gate(id).Mode != GateMode.Closed, 5f, "gate " + id + " to react");
            LetGo();
            float shown = -1f;
            yield return Try(() => HudTexts().Any(t => t.StartsWith(Word("Cổng mở sau", "Gate opens in"))), 0.5f, (ok, s) => shown = ok ? s : -1f);
            Check("AC-03", "gate " + id + ": holding E at the switch opens it", prompt);
            Quick("gate " + id + ": the countdown", shown);
            // Pressing again must not start over.
            yield return Seconds(1.5f);
            float progress = View.Gate(id).Progress;
            Hold(Key.E);
            yield return Seconds(2f);
            LetGo();
            Check("AC-31", "gate " + id + ": pressing again does not start over", View.Gate(id).Progress > progress, new Vector2(progress, View.Gate(id).Progress));
            Vector3 front = gate.Center + Vector3.back * 2.5f;
            front.y = 0f;
            Put(_me, front);
            yield return Face(0f);
            Hold(Key.W, Key.LeftShift);
            float furthest = float.MinValue;
            yield return Advance(60f, () =>
            {
                if (View.Gate(id).Mode != GateMode.Open) furthest = Mathf.Max(furthest, Me.Position.z - gate.Center.z);
                return View.Gate(id).Mode == GateMode.Open;
            }, stepsPerFrame: 1);
            LetGo();
            Check("AC-31", "gate " + id + ": nobody passes before it is open", furthest < 0f, furthest);
            yield return Shot("controls-gate" + (id + 1) + "-open");
            Hold(Key.W);
            yield return Seconds(1.5f);
            LetGo();
            Check("AC-31", "gate " + id + ": the player walks through once it is open", Me.Position.z > gate.Center.z + 0.5f, Me.Position.z - gate.Center.z);
        }

        private IEnumerator Radio()
        {
            if (!StandBeside(View.Level.RadioPosition, 1f, out Vector3 spot))
            {
                Check("AC-22", "the radio can be reached", false, View.Level.RadioPosition);
                yield break;
            }
            // The item nearest to the radio first: a player who looks at it by accident takes it with the same key.
            int item = Enumerable.Range(0, View.PickupCount).Where(i => View.Pickup(i).Available && StandBeside(View.Pickup(i).Position, 1.1f, out _))
                .OrderBy(i => Flat(View.Pickup(i).Position, View.Level.RadioPosition)).First();
            Restore(_me);
            Sim.Context.Survivors[_me].Medkits = 0;
            Sim.Context.Survivors[_me].Primary.Reserve = 10;
            StandBeside(View.Pickup(item).Position, 1.1f, out Vector3 beside);
            Put(_me, beside);
            yield return FacePoint(View.Pickup(item).Position);
            yield return Seconds(0.3f);
            Hold(Key.E);
            yield return Seconds(0.4f);
            bool taken = !View.Pickup(item).Available;
            Put(_me, spot);
            yield return FacePoint(View.Level.RadioPosition);
            yield return Seconds(View.Config.Rescue.radioHoldSeconds + 1f);
            // One press does one thing. Whether the player is told so is a matter of taste, so it is only written down.
            _here["radio with the key still down from taking an item"] = new Map
            {
                ["item"] = View.Pickup(item).Kind, ["metresFromRadio"] = Flat(View.Pickup(item).Position, View.Level.RadioPosition), ["taken"] = taken, ["called"] = View.Match.Phase == MatchPhase.Holdout
            };
            LetGo();
            yield return Seconds(0.3f);
            bool waiting = View.Match.Phase != MatchPhase.Holdout;
            bool prompt = HudSays(UiText.Prompt(InteractKind.CallRescue, 0, View));
            yield return Shot("controls-radio");
            Hold(Key.E);
            bool called = false;
            yield return Try(() => View.Match.Phase == MatchPhase.Holdout, 5f, (ok, s) => called = ok);
            Check("AC-22", "after taking an item with E, letting go and pressing again calls the rescue", taken && waiting && called, Describe());
            if (!called) yield break;
            LetGo();
            float shown = -1f, first = View.Match.PhaseTimeLeft;
            yield return Try(() => HudTexts().Any(t => t.StartsWith(Word("Cứu hộ đến sau", "Rescue in"))), 0.5f, (ok, s) => shown = ok ? s : -1f);
            Check("AC-03", "holding E at the radio calls the rescue", prompt);
            Quick("the holdout clock", shown);
            yield return Seconds(1f);
            Hold(Key.E);
            yield return Seconds(2.6f);
            LetGo();
            Check("AC-22", "calling again does not reset the clock", View.Match.PhaseTimeLeft < first - 3f, new Vector2(first, View.Match.PhaseTimeLeft));
        }

        // AC-10 -----------------------------------------------------------------------------------

        /// <summary>Twenty times somebody goes down somewhere on the real level, with a free way and no zombie near.</summary>
        private IEnumerator ReviveTrials()
        {
            yield return Fresh(7, noZombies: true);
            int trials = _args.Whole("-qa-trials", 20);
            var random = new System.Random(7);
            var list = new List<object>();
            _here["trials"] = list;
            int began = 0, finished = 0;
            for (int trial = 0; trial < trials; trial++)
            {
                RouteNode node = View.Level.Route[random.Next(View.Level.Route.Count)];
                for (int id = 0; id < 6; id++) Restore(id);
                for (int id = 0; id < 6; id++)
                {
                    Vector3 place = node.Position;
                    for (int attempt = 0; attempt < 60; attempt++)
                    {
                        var wanted = new Vector3(node.Position.x + (float)random.NextDouble() * 24f - 12f, 0f, node.Position.z + (float)random.NextDouble() * 24f - 12f);
                        if (!NavMesh.SamplePosition(wanted, out NavMeshHit hit, 1f, GateMask()) || !HasPath(hit.position, node.Position, out float length) || length > 20f) continue;
                        place = hit.position;
                        break;
                    }
                    Put(id, place);
                }
                yield return Advance(1f);
                int victim = trial % 2 == 0 ? 0 : 1 + random.Next(5), from = _events.Count;
                float t = View.Match.Elapsed;
                Vector3 fell = View.Survivor(victim).Position;
                Hurt(victim, 1000);
                yield return Advance(90f, () => View.Survivor(victim).Life != LifeState.Downed, stepsPerFrame: 30);
                bool started = First(GameplayEventType.ReviveStarted, from, out GameplayEvent begin, e => e.TargetId == victim);
                bool up = First(GameplayEventType.SurvivorRevived, from, out GameplayEvent end, e => e.TargetId == victim);
                if (started) began++;
                if (up) finished++;
                list.Add(new Map
                {
                    ["trial"] = trial, ["victim"] = victim, ["at"] = fell, ["startedAfter"] = started ? SimTime.ToSeconds(begin.Tick) - t : -1f,
                    ["upAfter"] = up ? SimTime.ToSeconds(end.Tick) - t : -1f, ["life"] = View.Survivor(victim).Life
                });
            }
            Check("AC-10", "a bot begins the revive in at least 95 % of " + trials + " trials on the real level", began >= Mathf.CeilToInt(trials * 0.95f),
                new Map { ["began"] = began, ["finished"] = finished });
        }

        // AC-32 -----------------------------------------------------------------------------------

        private IEnumerator IdleAtSwitches()
        {
            yield return Fresh(1, noZombies: true);
            float seconds = _args.Number("-qa-idle", 60f);
            var places = new List<(string Name, Vector3 Point)>();
            for (int i = 0; i < View.GateCount; i++) places.Add(("the switch of gate " + (i + 1), View.Level.Gates[i].SwitchPosition));
            places.Add(("the radio", View.Level.RadioPosition));
            foreach ((string name, Vector3 point) in places)
            {
                foreach (bool downed in new[] { false, true })
                {
                    for (int id = 0; id < 6; id++)
                    {
                        Restore(id);
                        StandBeside(point, 1f + id * 0.5f, out Vector3 spot);
                        Put(id, spot);
                    }
                    int from = _events.Count;
                    float nearest = float.MaxValue;
                    yield return Advance(seconds, () =>
                    {
                        if (downed && Me.Life == LifeState.Healthy)
                        {
                            Sim.Context.Survivors[_me].Stats.TimesDowned = 0;
                            Sim.Context.Survivors[_me].InvulnerableLeft = 0f;
                            Hurt(_me, 1000);
                        }
                        for (int id = 1; id < 6; id++) nearest = Mathf.Min(nearest, Flat(View.Survivor(id).Position, point));
                        return false;
                    }, stepsPerFrame: 30);
                    int touched = Count(GameplayEventType.GateActivated, from) + Count(GameplayEventType.RescueCalled, from);
                    Check("AC-32", "bots leave " + name + " alone for " + seconds + " s while the player is " + (downed ? "downed" : "standing there"), touched == 0,
                        new Map { ["nearestBotMetres"] = nearest, ["revives"] = Count(GameplayEventType.SurvivorRevived, from), ["player"] = Me.Life });
                }
            }
            // The other half of the rule: a dead player stops nobody.
            for (int id = 0; id < 6; id++)
            {
                Restore(id);
                Put(id, View.Level.SurvivorSpawns[id].Position);
            }
            yield return Kill(_me);
            int start = _events.Count;
            yield return Advance(120f, () => Count(GameplayEventType.GateActivated, start) > 0);
            Check("AC-32", "after the player died the bots go on and open the first gate", Count(GameplayEventType.GateActivated, start) > 0, View.Match.Elapsed);
        }

        private IEnumerator Kill(int id)
        {
            Hurt(id, 1000);
            for (int i = 0; i < 60 && View.Survivor(id).Life != LifeState.Dead; i++)
            {
                // One point at a time is slower than a bot that comes to help.
                Hurt(id, 1000);
                yield return null;
            }
        }

        // AC-22, AC-23, AC-24 ---------------------------------------------------------------------

        private IEnumerator Endings()
        {
            yield return AtMenu();
            yield return PressPlay();
            yield return NewSession(null);

            // Everybody goes down in the same step.
            yield return Adopt(3, quietBots: true, noZombies: true);
            float shown = 0f;
            for (int id = 0; id < 6; id++) Hurt(id, 1000);
            yield return Try(() => Shell.Menu.Top is ResultsScreen, 5f, (ok, s) => shown = ok ? s : 99f);
            Check("AC-23", "all six down: the loss is shown within 2 s", shown <= 2f && View.Match.Reason == LossReason.TeamDown, shown);
            yield return ResultsPicture("end-team-down", UiText.TeamDown);

            // Boarding with everybody inside closes early and wins.
            yield return Boarding(id => true);
            yield return Shot("end-boarding", 0.5f);
            yield return Advance(40f);
            float open = OpenFor();
            Check("AC-22", "six in the zone: it closes early and everybody escapes", View.Match.Result == MatchResult.Won && View.Match.EscapedCount == 6 && open < 6f,
                new Map { ["openSeconds"] = open, ["escaped"] = View.Match.EscapedCount });
            yield return ResultsPicture("end-won-6", UiText.Won);

            // One living survivor outside keeps the zone open for the full time.
            yield return Boarding(id => id != 3);
            yield return Advance(40f);
            open = OpenFor();
            Check("AC-22", "one healthy survivor outside: the zone stays open for its full time, then the others win",
                View.Match.Result == MatchResult.Won && View.Match.EscapedCount == 5 && Mathf.Abs(open - View.Config.Rescue.boardingSeconds) < 0.1f,
                new Map { ["openSeconds"] = open, ["escaped"] = View.Match.EscapedCount });
            yield return ResultsPicture("end-won-5", UiText.Won);

            yield return Boarding(id => false);
            yield return Advance(40f);
            Check("AC-23", "nobody in the zone when it closes: lost", View.Match.Result == MatchResult.Lost && View.Match.Reason == LossReason.ZoneEmpty, View.Match.Reason);
            yield return ResultsPicture("end-zone-empty", UiText.ZoneEmpty);

            // Only downed people inside: nobody is healthy, so nobody drives away.
            yield return Boarding(id => id < 2);
            for (int id = 0; id < 2; id++) Hurt(id, 1000);
            yield return Advance(40f, () =>
            {
                for (int id = 0; id < 2; id++) if (View.Survivor(id).Life == LifeState.Downed) Sim.Context.Survivors[id].BleedoutLeft = 20f;
                return false;
            }, stepsPerFrame: 30);
            Check("AC-23", "only downed survivors in the zone when it closes: lost", View.Match.Result == MatchResult.Lost && View.Match.Reason == LossReason.ZoneEmpty, View.Match.Reason);
            yield return Until(() => Shell.Menu.Top is ResultsScreen, 5f, "the results");
            yield return Seconds(0.8f);

            // Both in one step: the zone closes with people inside, but they all fall in that very step.
            yield return Boarding(id => id != 3);
            bool struck = false;
            MatchSimulation sim = Sim;
            void Strike()
            {
                if (struck || sim.Match.Phase != MatchPhase.Boarding || sim.Match.PhaseTimeLeft > SimTime.TickSeconds * 1.5f) return;
                struck = true;
                for (int id = 0; id < 6; id++) Hurt(id, 1000);
            }
            Runner.TickCompleted += Strike;
            yield return Advance(40f);
            Runner.TickCompleted -= Strike;
            Check("AC-23", "the team falls in the step in which the zone closes: lost", struck && View.Match.Result == MatchResult.Lost, View.Match.Reason);
            yield return Until(() => Shell.Menu.Top is ResultsScreen, 5f, "the results");
            yield return Seconds(0.8f);

            // The player dies, the bots play on.
            yield return Again(quietBots: false, noZombies: false);
            yield return Kill(_me);
            Check("AC-24", "the player died while bots are healthy", Me.Life == LifeState.Dead && View.Match.Phase != MatchPhase.Ended);
            float watching = -1f;
            yield return Try(() => Session.Hud.Context.Spectating, 5f, (ok, s) => watching = ok ? s : -1f);
            Check("AC-24", "the camera follows a teammate within 3 s", watching >= 0f && watching <= 3f, watching);
            yield return Shot("end-spectating", 0.6f);
            int who = Session.Hud.Context.WatchedId;
            yield return Seconds(0.6f);
            _left = true;
            yield return Seconds(0.1f);
            _left = false;
            yield return Seconds(0.2f);
            int next = Session.Hud.Context.WatchedId;
            _right = true;
            yield return Seconds(0.1f);
            _right = false;
            yield return Seconds(0.2f);
            Check("AC-24", "left and right click change the teammate", next != who && Session.Hud.Context.WatchedId == who, new Vector2(who, next));
            yield return Advance(1800f, stepsPerFrame: 120);
            yield return Until(() => Shell.Menu.Top is ResultsScreen, 30f, "the end of a match without the player");
            Check("AC-24", "the bots go on without the player", View.Match.Elapsed > 60f && View.Match.ZombiesKilled > 20, Outcome());
            yield return Shot("end-after-player-died", 0.8f);
        }

        /// <summary>A new match up to the moment the bus is there, with the chosen ones inside the zone.</summary>
        private IEnumerator Boarding(Func<int, bool> inside)
        {
            yield return Again();
            yield return CallRescue();
            for (int id = 0; id < 6; id++) PutInZone(id, inside(id));
            yield return Advance(300f, () => View.Match.Phase == MatchPhase.Boarding, stepsPerFrame: 30);
        }

        /// <summary>How long the rescue zone was open.</summary>
        private float OpenFor() =>
            First(GameplayEventType.RescueArrived, 0, out GameplayEvent opened) && First(GameplayEventType.MatchEnded, 0, out GameplayEvent ended) ? Between(opened, ended) : -1f;

        private IEnumerator ResultsPicture(string name, string title)
        {
            yield return Until(() => Shell.Menu.Top is ResultsScreen, 5f, "the results");
            yield return Seconds(0.8f);
            List<string> texts = Labels(Shell.Menu.Top).Select(l => l.text).ToList();
            List<object> problems = TextProblems(Shell.Menu.Top);
            Check("AC-26", name + ": the title says how it ended and every text fits", texts.Contains(title) && problems.Count == 0, problems.Count > 0 ? problems : (object)texts);
            yield return Shot(name);
        }

        /// <summary>"Chơi lại" on the results.</summary>
        private IEnumerator Again(bool quietBots = true, bool noZombies = true)
        {
            MatchSession old = Session;
            yield return PressPlay();
            yield return NewSession(old);
            yield return Adopt(3, quietBots, noZombies);
        }

        private IEnumerator CallRescue()
        {
            StandBeside(View.Level.RadioPosition, 1f, out Vector3 spot);
            Put(_me, spot);
            yield return FacePoint(View.Level.RadioPosition);
            Hold(Key.E);
            yield return Until(() => View.Match.Phase == MatchPhase.Holdout, 10f, "the holdout");
            LetGo();
            float expected = Mathf.Clamp(View.Config.Rescue.rescueEarliestArrival - View.Match.Elapsed, View.Config.Rescue.holdoutMin, View.Config.Rescue.holdoutMax);
            if (Mathf.Abs(View.Match.HoldoutSeconds - expected) > 1.5f) Check("AC-22", "the holdout lasts as long as designed", false, new Vector2(View.Match.HoldoutSeconds, expected));
        }

        private void PutInZone(int id, bool inside)
        {
            Vector3 center = View.Level.RescueZoneCenter;
            Vector3 wanted = center + Quaternion.Euler(0f, id * 60f, 0f) * Vector3.forward * (inside ? 2.5f : View.Config.Rescue.rescueZoneRadius + 3f);
            Put(id, NavMesh.SamplePosition(wanted, out NavMeshHit hit, 3f, NavMesh.AllAreas) ? hit.position : wanted);
        }

        // As a player starts it -------------------------------------------------------------------

        /// <summary>No automation switch at all: settings.json, the pause on focus loss and Quit are the real ones.</summary>
        private IEnumerator LikeAPlayer()
        {
            string file = SettingsStore.DefaultPath;
            _here["settingsFile"] = file;
            _here["settingsExisted"] = File.Exists(file);
            yield return Until(() => Shell != null && !Shell.IsLoading && Shell.Menu.Top is MainMenuScreen, LoadTimeout, "the main menu");
            _here["secondsToMenu"] = Now;
            _here["window"] = new Map
            {
                ["mode"] = Screen.fullScreenMode, ["width"] = Screen.width, ["height"] = Screen.height, ["screen width"] = Screen.currentResolution.width,
                ["screen height"] = Screen.currentResolution.height, ["position"] = (Vector2)Screen.mainWindowPosition
            };
            if (Screen.fullScreen) Check("AC-02", "the game fills the screen", Screen.width == Screen.currentResolution.width && Screen.height == Screen.currentResolution.height, _here["window"]);
            PlugIn();
            yield return Seconds(0.5f);
            yield return Shot("player-menu");
            yield return Press(Key.UpArrow);
            yield return WalkTo(UiText.Settings);
            yield return Press(Key.Enter);
            Check("AC-02", "the settings open from the menu", Shell.Menu.Top is SettingsScreen, Shell.Menu.Top.GetType().Name);
            yield return WalkToRow(UiText.GraphicsQuality);
            string tier = GraphicsTierApplier.CurrentName;
            yield return Press(Key.LeftArrow);
            yield return Seconds(0.3f);
            Check("options", "the graphics row changes the quality at once", GraphicsTierApplier.CurrentName != tier && GraphicsTierApplier.CurrentName == Shell.Settings.Current.qualityTier.ToString().ToLowerInvariant(),
                tier + " to " + GraphicsTierApplier.CurrentName);
            yield return Shot("player-settings");
            yield return Press(Key.Escape);
            yield return WalkTo(PlayButton, Key.UpArrow);
            Check("AC-02", "the menu has a button for a match on its own", Focused() == PlayButton, Focused());
            float clicked = Now;
            yield return PressPlay();
            yield return Until(() => Session != null && View != null && !Shell.IsLoading, LoadTimeout, "the level");
            _here["secondsToMatch"] = Now - clicked;
            Session.Controls.RestrictTo(Mine);
            if (Shell.Menu.Top is PauseScreen) Shell.Menu.CloseTop();
            Check("AC-15", "the match begins with a machete and a pistol", Me.Primary.Id == WeaponId.Machete && Me.Pistol.Id == WeaponId.Pistol, Me.Primary.Id + " " + Me.Pistol.Id);
            Check("options", "a player gets no more pictures than the screen shows (VSync or a limit)", QualitySettings.vSyncCount > 0 || Application.targetFrameRate > 0,
                new Vector2(QualitySettings.vSyncCount, Application.targetFrameRate));
            yield return Shot("player-match", 1f);
            Session.SendMessage("OnApplicationFocus", false, SendMessageOptions.DontRequireReceiver);
            yield return Frames(3);
            Check("AC-03", "losing the focus pauses the match", Shell.Menu.Top is PauseScreen && Runner.Paused);
            yield return Seconds(0.2f);
            Check("AC-02", "settings.json is written beside the game and nowhere else", File.Exists(file), file);
            _here["settings"] = File.Exists(file) ? File.ReadAllText(file) : null;
            // S-04: a file that cannot be written. The page must say so, and the choice still counts for this session.
            File.SetAttributes(file, FileAttributes.ReadOnly);
            bool Told() => Labels(Shell.Menu.Top).Any(l => l.text == UiText.SaveFailed);
            yield return Press(Key.DownArrow);
            yield return Press(Key.Enter);
            float speed = Shell.Settings.Current.mouseSensitivity;
            yield return Press(Key.RightArrow);
            yield return Seconds(0.3f);
            bool told = Told(), kept = !Mathf.Approximately(Shell.Settings.Current.mouseSensitivity, speed);
            yield return Shot("player-settings-locked");
            File.SetAttributes(file, FileAttributes.Normal);
            yield return Press(Key.LeftArrow);
            yield return Seconds(0.3f);
            Check("AC-25", "S-04: a settings file that cannot be written is said on the page, the choice still counts, and later it is written again",
                told && kept && !Told() && File.ReadAllText(file) == Shell.Settings.Current.ToJson(), new Map { ["told"] = told, ["kept"] = kept, ["said later"] = Told() });
            yield return Press(Key.Escape);
            yield return Press(Key.UpArrow);
            for (int i = 0; i < 2; i++) yield return Press(Key.DownArrow);
            yield return Press(Key.Enter);
            yield return Press(Key.RightArrow);
            yield return Press(Key.Enter);
            yield return Until(() => !Shell.IsLoading && Shell.Menu.Top is MainMenuScreen, LoadTimeout, "the menu after giving up");
            Check("AC-02", "giving up leads to the menu", true);
        }

        /// <summary>"Chơi" of a build without runs. With them the match on its own has a button below.</summary>
        private string PlayButton
        {
            get
            {
#if QA_RUN
                if (Shell.OffersRuns) return UiText.Single;
#endif
                return UiText.Play;
            }
        }

        /// <summary>The words on the control that has the focus of the keyboard.</summary>
        private string Focused() =>
            Shell.Menu.Top.focusController.focusedElement is VisualElement element ? string.Join(" ", Labels(element).Select(l => l.text)) + (element is TextElement self ? self.text : "") : "nothing";

        private IEnumerator WalkTo(string text, Key key = Key.DownArrow)
        {
            var trail = new List<string>();
            // The spaces of a button that keep a number with its unit are no difference.
            bool There()
            {
                trail.Add(Plain(Focused()));
                return trail[trail.Count - 1] == Plain(text);
            }
            for (int i = 0; i < 12; i++)
            {
                if (There()) yield break;
                yield return Press(key);
            }
            if (There()) yield break;
#if QA_NEXT
            // Since build 5.1 two buttons share a row at the bottom of the main menu.
            for (int i = 0; i < 12 && Shell.Menu.Top is MainMenuScreen; i++)
            {
                yield return Press(Key.RightArrow);
                if (There()) yield break;
                yield return Press(Key.LeftArrow);
                yield return Press(key == Key.UpArrow ? Key.DownArrow : Key.UpArrow);
            }
#endif
            Debug.Log("QA: no way to \"" + Plain(text) + "\" on " + Shell.Menu.Top?.GetType().Name + ", only to " + string.Join(" | ", trail));
        }

        /// <summary>Down to a row of the settings, whatever stands above it.</summary>
        private IEnumerator WalkToRow(string title)
        {
            bool There()
            {
                var row = Shell.Menu.Top.focusController.focusedElement as VisualElement;
                while (row != null && !row.ClassListContains("gz-setting")) row = row.parent;
                return row != null && Labels(row).Any(l => l.text == title);
            }
            for (int i = 0; i < 20 && !There(); i++) yield return Press(Key.DownArrow);
            if (!There()) throw new InvalidOperationException("No way down to the row " + title);
        }

        /// <summary>The second start: what the first one saved is still there, and "Thoát" ends the game.</summary>
        private IEnumerator StoredSettings()
        {
            yield return Until(() => Shell != null && !Shell.IsLoading && Shell.Menu.Top is MainMenuScreen, LoadTimeout, "the main menu");
            _here["secondsToMenu"] = Now;
            _here["settings"] = Shell.Settings.Current.ToJson();
            _here["quality"] = GraphicsTierApplier.CurrentName;
            PlugIn();
            yield return Seconds(0.5f);
            yield return Shot("stored-menu");
            yield return WalkTo(UiText.Quit);
            string focused = Focused();
            _here["pressed"] = focused;
            _here["completed"] = _report["completed"] = true;
            Application.quitting += () => _here["quitByItself"] = true;
            Application.quitting += Write;
            Write();
            yield return Press(Key.Enter);
            yield return Seconds(5f);
            Check("AC-02", "\"Thoát\" ends the game", false, focused);
        }
    }
}
