#if QA_RUN
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GameZombie.Client;
using GameZombie.Host;
using GameZombie.Sim;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace GameZombie.Qa
{
    /// <summary>
    /// What needs every stage of the run: whole runs of six bots in the real scenes (CT-03), and the scenes themselves with all 27
    /// ways to open their three doors.
    /// </summary>
    public sealed partial class QaAgent
    {
        private sealed class WholeTrip
        {
            public ulong Seed;
            /// <summary>0 to 2, the kind of night.</summary>
            public byte Night = 1;
            /// <summary>Null once the run is over.</summary>
            public RunCarry Carry;
            public string Result = "";
            public float Seconds;
            public readonly List<object> Stages = new List<object>();
        }

        private string SceneOf(RunCarry carry) => GameShell.SceneOf(RunStage.Of(carry).Plan(Shell.Config.Run));

        /// <summary>Into the scene of a stage the way the game goes there, with the loading screen and the map.</summary>
        private IEnumerator Into(RunCarry carry)
        {
            MatchSession old = Session;
            Shell.Run.Saves = false;
            Shell.Run.StageEnded(MatchResult.StageCleared, carry);
            Shell.LoadStage(Shell.Run.Stage);
            yield return NewSession(old);
        }

        /// <summary>
        /// Six bots, whole runs, as many steps a picture as the machine can. All runs play their first stage, then all their second one,
        /// scene by scene, so the disk is needed as rarely as possible.
        ///   -qa-seeds 1-30        -qa-journal file.jsonl    one line for each run, read by tools/qa/trips.py
        ///   -qa-nights 0,1,2      every seed on each of these nights (build 5.1); the usual night when nothing is said
        ///   -qa-rain 2            only the first two of the seeds in whose runs six bots come through the rain (build 5.1)
        /// </summary>
        private IEnumerator Trips()
        {
            string journal = _args.Text("-qa-journal");
            if (journal != null && File.Exists(journal)) File.Delete(journal);
            yield return Until(() => Shell != null && !Shell.IsLoading, LoadTimeout, "the game");
            _here["switches"] = new Map { ["runs"] = Shell.Config.Run.enabled, ["boss"] = Shell.Config.Boss.enabled, ["set by the test"] = _args.Text("-qa-set") };
            List<WholeTrip> trips = TripsToPlay();
            _here["runs"] = trips.Select(t => t.Seed + " on night " + t.Night).ToList();
            var scenes = new Map();
            _here["matches in each scene"] = scenes;
            for (int stage = 0; stage < Stages; stage++)
                foreach (WholeTrip trip in trips.Where(t => t.Carry != null).OrderBy(t => SceneOf(t.Carry), StringComparer.Ordinal).ToList())
                {
                    RunCarry carry = trip.Carry;
                    string wanted = SceneOf(carry), name = "run " + trip.Seed + NightOf(trip) + ", stage " + (stage + 1) + " in " + wanted + ": ";
                    int errors = _errorCount;
                    yield return Into(carry);
                    _noZombies = false;
                    string scene = SceneManager.GetActiveScene().name;
                    scenes[scene] = Convert.ToInt32(scenes.TryGetValue(scene, out object before) ? before : 0) + 1;
                    if (scene != RunDirector.SceneFor(RunStage.Of(carry).Plan(Shell.Config.Run))) Check("CT-01", name + "the scene of these two pieces is in the build", false, scene);
                    Runner.StartMatch(new MatchSetup { Seed = trip.Seed, HumanPrimary = WeaponId.Pistol, AutoPlay = true, Carry = carry });
                    var stats = new TripStats(Sim);
                    var watch = new Watcher(this);
                    Runner.TickCompleted += stats.Step;
                    yield return Until(() => !Shell.IsLoading, LoadTimeout, "the loading screen to go");
                    float from = Now;
#if QA_PAIRS
                    var dress = new DressWatch(this, DressHere());
                    Runner.TickCompleted += dress.Step;
#endif
#if QA_NEXT
                    NumbersOfTheNight(name.TrimEnd(' ', ':'), trip.Night, RunVariant.EveryCard);
                    bool rains = Trip.Plan.Mark == RouteMark.Rain;
                    float mostRain = 0f;
                    void Rain() => mostRain = Mathf.Max(mostRain, View.Rain);
                    Runner.TickCompleted += Rain;
#endif
                    yield return Advance(1500f, stepsPerFrame: 180);
                    MatchState match = View.Match;
#if QA_NEXT
                    Check("rain", name + (rains ? "it rains, and the noise carries less far" : "it stays dry"),
                        rains ? mostRain >= 1f && Mathf.Approximately(Sim.Context.Noise.RainScale, Shell.Config.Run.rainNoiseScale) : mostRain == 0f, new Vector2(mostRain, Sim.Context.Noise.RainScale));
#endif
                    Map row = stats.Finish(), report = watch.Finish();
                    row["scene"] = scene;
                    row["realSeconds"] = Now - from;
#if QA_PAIRS
                    dress.Finish(name.TrimEnd(' ', ':'), _dressTally);
#endif
                    trip.Stages.Add(row);
                    trip.Seconds += match.Elapsed;
                    trip.Result = match.Phase == MatchPhase.Ended ? match.Result.ToString() : "Stuck in " + match.Phase;
                    trip.Carry = match.Phase == MatchPhase.Ended && match.Result == MatchResult.StageCleared ? Runner.Carry : null;
                    JudgeStage(name, report, _errorCount - errors);
                    if (trip.Carry != null || journal == null) continue;
                    Map line = TripStats.Whole(trip.Seed, trip.Result, trip.Seconds, trip.Stages);
                    line["variant"] = "six bots in the build" + NightOf(trip);
                    line["night"] = (int)trip.Night;
                    line["set"] = _args.Text("-qa-set", "");
                    line["who"] = "";
                    File.AppendAllText(journal, Json.Write(line).Replace("\n", " ") + "\n");
                }
            _here["won"] = trips.Count(t => t.Result == "Won") + " of " + trips.Count;
#if QA_PAIRS
            JudgeTheDress();
#endif
            Check("CT-03", "every run comes to an end by itself", trips.All(t => t.Carry == null && !t.Result.StartsWith("Stuck", StringComparison.Ordinal)), trips.Where(t => t.Result.StartsWith("Stuck", StringComparison.Ordinal)).Select(t => t.Seed + " " + t.Result).ToList());
        }

        private static string NightOf(WholeTrip trip)
        {
#if QA_NEXT
            return trip.Night == RunVariant.Normal ? "" : ", " + UiText.Nights[trip.Night];
#else
            return "";
#endif
        }

        private List<WholeTrip> TripsToPlay()
        {
            IEnumerable<ulong> seeds = Seeds(_args.Text("-qa-seeds", "1-30"));
#if QA_NEXT
            int rainy = Mathf.RoundToInt(_args.Number("-qa-rain", 0f));
            if (rainy > 0) seeds = seeds.Where(RainOnTheWay).Take(rainy);
            List<ulong> chosen = seeds.ToList();
            return _args.Text("-qa-nights", "1").Split(',').Select(byte.Parse).SelectMany(night => chosen.Select(seed => new WholeTrip { Seed = seed, Night = night, Carry = RunCarry.Begin(seed, new RunVariant(night, RunVariant.EveryCard)) })).ToList();
#else
            return seeds.Select(seed => new WholeTrip { Seed = seed, Carry = RunCarry.Begin(seed) }).ToList();
#endif
        }

#if QA_NEXT
        /// <summary>Six bots have no vote, so the dice of the run choose their roads.</summary>
        private bool RainOnTheWay(ulong seed)
        {
            byte choices = 0;
            for (int stage = 1; stage < Stages; stage++)
            {
                if (RunPlanner.Dice(seed, stage).Range(0, 2) == 1) choices |= (byte)(1 << (stage - 1));
                if (RunPlanner.Stage(seed, stage, choices, Shell.Config.Run).Mark == RouteMark.Rain) return true;
            }
            return false;
        }
#endif

        /// <summary>What holds in every match holds in a stage as well. One line for each of them would be hundreds, so only what is wrong is written.</summary>
        private void JudgeStage(string name, Map m, int errors)
        {
            var wrong = new List<string>();
            float Of(string key) => Convert.ToSingle(m[key]);
            if (Of("spawnsInSight") + Of("spawnsTooClose") + Of("ownSeen") + Of("ownNear") + Of("ownWithoutPath") > 0f) wrong.Add("AC-17 a zombie came in sight, too near or without a way to the team: " + Json.Write(m["spawnFaults"]).Replace("\n", " "));
            if (Of("capViolations") > 0f) wrong.Add("AC-19 more zombies than the cap: " + m["maxAlive"]);
            if (Of("longestChaserStillSeconds") > 10f) wrong.Add("AC-20 a hunting zombie stood still: " + Json.Write(m["stills"]).Replace("\n", " "));
            if (Of("longestBotBeyondLeashSeconds") > 15f) wrong.Add("AC-14 a bot stayed beyond the leash for " + m["longestBotBeyondLeashSeconds"] + " s");
            if (Of("healsUnderAttack") > 0f) wrong.Add("AC-13 a bot bandaged itself with a hunter within 3 m: " + Json.Write(m["healsTooClose"]).Replace("\n", " "));
            if (errors > 0) wrong.Add(errors + " errors in the log");
            Check("CT-03", name + "spawns, cap, hunters, leash and log as in every match", wrong.Count == 0, wrong);
#if QA_NEXT
            Check("bots look", name + "no standing bot looks at a wall for more than five seconds", Convert.ToSingle(((Map)m["gaze"])["longest"]) <= 5f, m["gaze"]);
#endif
        }

        // The switches -----------------------------------------------------------------------------------------------------------

        /// <summary>What this build is really set to: everything that is not as the code has it, the switches of the new rules, and what the menu offers.</summary>
        private IEnumerator ShippedConfig()
        {
            yield return Until(() => Shell != null && !Shell.IsLoading && Shell.Menu.Top is MainMenuScreen, LoadTimeout, "the main menu");
            MatchConfig config = Shell.Config;
            _here["switches"] = new Map
            {
                ["roguelite rules"] = config.Roguelite.enabled, ["boss"] = config.Boss.enabled, ["run of four stages"] = config.Run.enabled, ["guards at once"] = config.Specials.Guard.maxAlive,
                ["cards that are dealt"] = Enum.GetValues(typeof(CardId)).Cast<CardId>().Where(c => c != CardId.None && config.Cards.Find(c) != null && config.Cards.Find(c).enabled).Select(c => c.ToString()).ToList(),
                ["the menu offers runs"] = Shell.OffersRuns, ["lines to say"] = Shell.Lines == null ? 0 : ((VoiceBank)Shell.Lines).Count, ["rules of speech"] = Shell.SpeechRules != null,
                ["hash of the rules"] = GameZombie.Net.ConfigHash.Of(config, null).ToString("x16")
            };
            _here["scenes"] = Enumerable.Range(0, SceneManager.sceneCountInBuildSettings).Select(i => Path.GetFileNameWithoutExtension(SceneUtility.GetScenePathByBuildIndex(i))).ToList();
            var other = new List<string>();
            int numbers = 0;
            Differences("", new MatchConfig(), config, other, ref numbers, 0);
            _here["numbers"] = numbers;
            _here["not as in the code"] = other;
            string[] wanted =
            {
                "Stage_P01_P02", "Stage_P02_P01", "Stage_P04_P02", "Stage_P01_P05", "Stage_P03", "Level_M1", "PerfHorde",
#if QA_PAIRS
                "Stage_P06_P02", "Stage_P04_P06", "Stage_P05_P04", "Stage_P05_P01", "Stage_P02_P07", "Stage_P05_P07"
#endif
            };
            var scenes = (List<string>)_here["scenes"];
            Check("build", "the scenes of all stages are in the build", wanted.All(scenes.Contains), scenes);
            Check("build", "boss, run, guard and the five loud and quiet cards are switched on", config.Boss.enabled && config.Run.enabled && config.Specials.Guard.maxAlive > 0 &&
                new[] { CardId.C02, CardId.C03, CardId.C04, CardId.C05, CardId.C06 }.All(c => config.Cards.Find(c).enabled), _here["switches"]);
#if QA_CABLE && QA_CARDS24
            CardDef[] dealt = config.Cards.cards.Where(c => c.enabled).ToArray();
            Check("build", "5.4: the cable and the porter are switched on, and all 24 cards", config.Specials.Cable.maxAlive > 0 && config.Specials.Porter.maxAlive > 0 && dealt.Length == 24 && dealt.Count(c => c.team) == 8,
                new Map { ["cables at once"] = config.Specials.Cable.maxAlive, ["porters at once"] = config.Specials.Porter.maxAlive, ["cards"] = dealt.Length, ["of the team"] = dealt.Count(c => c.team) });
#endif
#if QA_JOBS && QA_PAIRS
            var bank = (VoiceBank)Shell.Lines;
            int said = bank == null ? 0 : Enumerable.Range(0, bank.Count).Count(i => Barks.IsOfTheWheel(bank[i].Bark) && bank[i].Clip != null);
            Check("build", "5.5: the jobs, the new pairs of pieces, the jammed roads and longer warnings are switched on, and all six have a voice for the eight words",
                config.Roguelite.jobs && config.Run.morePairs && config.Run.jamChance > 0f && config.Run.longWarningScale > 1f && said >= 48,
                new Map { ["jobs"] = config.Roguelite.jobs, ["more pairs"] = config.Run.morePairs, ["jam"] = config.Run.jamChance, ["longer warnings"] = config.Run.longWarningScale, ["voices for the wheel"] = said });
#endif
            yield return Shot("config-menu", 0.5f);
        }

        /// <summary>Field by field through everything that the rules keep their numbers in.</summary>
        private static void Differences(string path, object code, object build, List<string> found, ref int numbers, int depth)
        {
            if (code == null || build == null || depth > 7)
            {
                if ((code == null) != (build == null)) found.Add(path + ": " + (code == null ? "nothing" : "something") + " in the code, " + (build == null ? "nothing" : "something") + " in the build");
                return;
            }
            Type type = code.GetType();
            if (type.IsPrimitive || type.IsEnum || type == typeof(string))
            {
                numbers++;
                if (!code.Equals(build)) found.Add(path + ": " + Convert.ToString(code, System.Globalization.CultureInfo.InvariantCulture) + " in the code, " + Convert.ToString(build, System.Globalization.CultureInfo.InvariantCulture) + " in the build");
                return;
            }
            if (code is System.Collections.IList a && build is System.Collections.IList b)
            {
                if (a.Count != b.Count) found.Add(path + ": " + a.Count + " entries in the code, " + b.Count + " in the build");
                for (int i = 0; i < Math.Min(a.Count, b.Count); i++) Differences(path + "[" + i + "]", a[i], b[i], found, ref numbers, depth + 1);
                return;
            }
            if (type.Namespace == null || !type.Namespace.StartsWith("GameZombie", StringComparison.Ordinal)) return;
            for (Type t = type; t != null && t != typeof(object); t = t.BaseType)
                foreach (System.Reflection.FieldInfo field in t.GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.DeclaredOnly))
                {
                    string name = field.Name.StartsWith("<", StringComparison.Ordinal) ? field.Name.Substring(1, field.Name.IndexOf('>') - 1) : field.Name.TrimStart('_');
                    Differences(path.Length > 0 ? path + "." + name : name, field.GetValue(code), field.GetValue(build), found, ref numbers, depth + 1);
                }
        }

        // The scenes -------------------------------------------------------------------------------------------------------------

        /// <summary>
        /// Every scene of a run with every set of doors: a closed gate really shuts the way, an open one opens it, and breaker, door, safe room,
        /// items, cabinets and the places where zombies come from can all be reached. Then the rules of a stage with the physics of one of them.
        /// </summary>
        private IEnumerator StagesOfARun()
        {
            yield return Until(() => Shell != null && !Shell.IsLoading, LoadTimeout, "the game");
            RunConfig config = Shell.Config.Run;
            var wanted = new SortedDictionary<string, SortedDictionary<byte, RunCarry>>(StringComparer.Ordinal);
            for (ulong run = 1; run <= 600; run++)
                for (int stage = 0; stage < Stages; stage++)
                    for (int choices = 0; choices < 1 << stage; choices++)
                    {
                        var carry = new RunCarry { RunSeed = run, Stage = (byte)stage, Choices = (byte)choices };
                        StagePlan plan = RunStage.Of(carry).Plan(config);
                        string scene = RunDirector.SceneFor(plan);
                        if (!wanted.TryGetValue(scene, out SortedDictionary<byte, RunCarry> sets)) wanted[scene] = sets = new SortedDictionary<byte, RunCarry>();
                        if (!sets.ContainsKey(plan.Doors)) sets[plan.Doors] = carry;
                    }
            _here["scenes"] = wanted.ToDictionary(p => p.Key, p => (object)p.Value.Count);
            string only = _args.Text("-qa-only");
            foreach (KeyValuePair<string, SortedDictionary<byte, RunCarry>> scene in wanted)
            {
                if (only != null && !scene.Key.Contains(only)) continue;
                int errors = _errorCount;
                yield return Into(scene.Value.Values.First());
                Listen();
                _noZombies = true;
                yield return Until(() => !Shell.IsLoading, LoadTimeout, "the loading screen to go");
                string here = SceneManager.GetActiveScene().name;
                Check("CT-01", scene.Key + " is in the build", here == scene.Key, here);
                if (here != scene.Key) continue;
                var wrong = new List<string>();
                int done = 0;
                foreach (KeyValuePair<byte, RunCarry> doors in scene.Value)
                {
                    yield return StandStill(doors.Value);
                    var found = new List<string>();
                    yield return DoorsAndWays(found);
                    wrong.AddRange(found.Select(f => DoorNames(doors.Key) + ": " + f));
                    done++;
                }
                Check("CT-01", scene.Key + ": with each of its " + done + " sets of doors the closed gate shuts the way, the open one opens it, and everything can be reached", wrong.Count == 0, new Map { ["sets with something wrong"] = wrong.Select(w => w.Substring(0, 5)).Distinct().Count(), ["what"] = wrong.Take(20).ToList() });
                Check("CT-01", scene.Key + ": the game itself logs no error about the place", _errorCount == errors, _errorCount - errors);
#if QA_PAIRS
                // The cables, washing and dirt of 5.5 are only a picture: nobody may bump into them, and each needs its material or it shows in pink.
                Transform dress = FindAnyObjectByType<LevelDefinition>().transform.Find("Dress");
                if (dress != null)
                {
                    Renderer[] things = dress.GetComponentsInChildren<Renderer>(true);
                    int solid = dress.GetComponentsInChildren<Collider>(true).Length, bare = things.Count(r => r.sharedMaterials.Length == 0 || r.sharedMaterials.Any(m => m == null || m.shader == null || !m.shader.isSupported));
                    Check("looks", scene.Key + ": what dresses the street stops nobody and has all its materials", things.Length > 0 && solid == 0 && bare == 0,
                        new Map { ["renderers"] = things.Length, ["colliders"] = solid, ["without a material"] = bare });
                }
                else _here["dress of " + scene.Key] = "none";
#endif
                yield return PicturesOfTheStage(scene.Key.Substring("Stage_".Length), scene.Value);
            }
            if (only != null) yield break;
            // The rules once more, with the physics and the NavMesh of the real scenes: first what looks at every stage, then what needs only one of them.
            _noZombies = false;
            yield return Into(new RunCarry { RunSeed = 1, Stage = 1 });
            yield return Until(() => !Shell.IsLoading, LoadTimeout, "the loading screen to go");
            var world = new AgentStage(this) { OwnScenes = true };
            yield return new RogueRules(world, "Stands,TakenAlong").Run();
            world.Leave();
            yield return Into(new RunCarry { RunSeed = 1, Stage = 1 });
            yield return Until(() => !Shell.IsLoading, LoadTimeout, "the loading screen to go");
            world = new AgentStage(this);
            yield return new RogueRules(world, "Roads,TheDoor,TheVote,Borrowed,Beaten,ComingAndGoing,AtTheDoor").Run();
            world.Leave();
        }

        private static string DoorNames(byte doors) => "WME"[doors & 3] + "/" + "WME"[doors >> 2 & 3] + "/" + "WME"[doors >> 4 & 3];

        /// <summary>The game loads a scene anew for every stage, so it never takes away what has shut the unused doors of an earlier match in it. Tests start many in one.</summary>
        private static void ForgetTheDoors()
        {
            LevelDefinition level = FindAnyObjectByType<LevelDefinition>();
            if (level == null) return;
            foreach (DoorSpot spot in level.OutOfFirst.Concat(level.IntoSecond).Concat(level.OutOfSecond)) if (spot.Shut != null) spot.Shut.SetActive(false);
        }

        /// <summary>A match of this stage in which nobody does anything.</summary>
        private IEnumerator StandStill(RunCarry carry)
        {
            ForgetTheDoors();
            Runner.StartMatch(new MatchSetup { Seed = 1, HumanPrimary = WeaponId.Rifle, Carry = carry });
            Listen();
            Runner.SetBrain(0, new ScriptBrain(human: true));
            QuietBots();
            Runner.Paused = true;
            yield return Ready();
            yield return Frames(3);
        }

        private IEnumerator DoorsAndWays(List<string> wrong)
        {
            LevelData level = View.Level;
            Vector3 start = level.SurvivorSpawns[0].Position;
            bool last = View.GateCount == 0;
            Vector3 goal = last ? level.RadioPosition : Out.Breaker;
            // What lies behind the gate of the first piece, seen from the start.
            if (!last)
            {
                int gate = Enumerable.Range(0, View.GateCount).First(i => i != Out.GateId);
                Vector3 center = level.Gates[gate].Center;
                if (!HasPath(start, level.Gates[gate].SwitchPosition, out _)) wrong.Add("no way from the start to the switch of the gate");
                if (HasPath(start, goal, out float around)) wrong.Add("the closed gate can be walked around, " + around.ToString("0") + " m to the breaker");
                if (InTheGate(level.Gates[gate], gate).Count == 0) wrong.Add("a body can walk through the closed gate at " + center);
                OpenAtOnce(gate);
                yield return Settled();
                List<string> stops = InTheGate(level.Gates[gate], gate);
                if (stops.Count > 0) wrong.Add("the open gate at " + center + " still stops a body: " + string.Join(", ", stops));
                if (!HasPath(start, goal, out float length)) wrong.Add("no way to the breaker with the gate open, at " + center);
                else if (length < 60f || length > 260f) wrong.Add("the way to the breaker is " + length.ToString("0") + " m long");
                if (HasPath(start, Out.Room.center, out _)) wrong.Add("the safe room can be entered through its closed door");
                if (InTheGate(level.Gates[Out.GateId], Out.GateId).Count == 0) wrong.Add("a body can walk through the closed door of the safe room");
                OpenAtOnce(Out.GateId);
                yield return Settled();
                stops = InTheGate(level.Gates[Out.GateId], Out.GateId);
                if (stops.Count > 0) wrong.Add("the open door of the safe room still stops a body: " + string.Join(", ", stops));
                if (!HasPath(start, Out.Room.center, out _)) wrong.Add("no way into the open safe room");
                foreach ((string what, Vector3 where) in new[] { ("the breaker", Out.Breaker), ("the handle of the door", Out.Door), ("the first board", Out.RoadA), ("the second board", Out.RoadB) })
                    if (!Reach(where, 1.6f)) wrong.Add("no place to stand at " + what);
            }
            else
            {
                foreach ((string what, Vector3 where) in new[] { ("the radio", level.RadioPosition) }.Concat(level.Circles.Select(c => ("switch " + c.Id, c.SwitchPosition))))
                    if (!Reach(where, 1.6f)) wrong.Add("no place to stand at " + what);
                if (!HasPath(start, level.RadioPosition, out _)) wrong.Add("no way to the radio");
                if (!HasPath(start, level.RescueZoneCenter, out _)) wrong.Add("no way to the bus");
                foreach (CircleDef circle in level.Circles) if (!HasPath(start, circle.Center, out _)) wrong.Add("no way into circle " + circle.Id);
            }
            for (int i = 0; i < level.Pickups.Count; i++) if (!HasPath(start, level.Pickups[i].Position, out _)) wrong.Add("no way to item " + i + " at " + level.Pickups[i].Position);
            for (int i = 0; i < level.Cabinets.Count; i++) if (!Reach(level.Cabinets[i].Position, 1.8f)) wrong.Add("no place to stand at cabinet " + i);
            int lost = 0;
            string first = "";
            foreach (ZombieSpawnPoint from in level.ZombieSpawns)
                if (!HasPath(from.Position, goal, out _) && lost++ == 0) first = from.Position.ToString();
            if (lost > 0) wrong.Add(lost + " places from which zombies come have no way to the team, the first at " + first);
        }

        /// <summary>
        /// What stops a body in the middle of a gate: its blocker and its leaf. The paths alone say nothing about that: for three days the first
        /// gate of a stage was open for them while the leaf stood in the way of everybody whose match was stepped by hand.
        /// </summary>
        private static List<string> InTheGate(GateDef gate, int id)
        {
            Vector3 through = gate.Size.x < gate.Size.z ? Vector3.right : Vector3.forward, along = Vector3.Cross(Vector3.up, through);
            LevelDefinition level = FindAnyObjectByType<LevelDefinition>();
            Collider[] own = level.GatePanels[id].GetComponentsInChildren<Collider>(true).Concat(new[] { level.GateBlockers[id] }).ToArray();
            var found = new HashSet<string>();
            foreach (float side in new[] { -1f, 0f, 1f })
            {
                Vector3 foot = gate.Center + Vector3.down * gate.Size.y * 0.5f + along * side * Mathf.Max(0f, (Mathf.Max(gate.Size.x, gate.Size.z) * 0.5f - 0.5f)) - through;
                foreach (RaycastHit hit in Physics.CapsuleCastAll(foot + Vector3.up * 0.4f, foot + Vector3.up * 1.45f, 0.35f, through, 2f, GameLayers.WorldMask | 1 << GameLayers.GateBlocker, QueryTriggerInteraction.Ignore))
                    if (own.Contains(hit.collider)) found.Add(hit.collider.name);
            }
            return found.ToList();
        }

        /// <summary>The NavMesh is cut in the frames after a gate has moved.</summary>
        private static IEnumerator Settled()
        {
            yield return Frames(4);
            yield return Seconds(0.15f);
        }

        /// <summary>A place to stand from which a hand reaches a thing.</summary>
        private bool Reach(Vector3 thing, float hand, int mask = 0)
        {
            if (mask == 0) mask = GateMask();
            Vector3 start = View.Level.SurvivorSpawns[0].Position;
            for (int i = 0; i < 24; i++)
                for (float distance = 0.5f; distance <= hand; distance += 0.3f)
                {
                    Vector3 at = new Vector3(thing.x, start.y, thing.z) + Quaternion.Euler(0f, i * 15f, 0f) * Vector3.forward * distance;
                    if (NavMesh.SamplePosition(at, out NavMeshHit hit, 0.3f, mask) && Flat(hit.position, thing) <= hand && HasPath(start, hit.position, out _, mask)) return true;
                }
            return false;
        }

        /// <summary>The way through a stage as somebody who walks it sees it, and each of the places its doors can be in. A person judges the pictures.</summary>
        private IEnumerator PicturesOfTheStage(string name, SortedDictionary<byte, RunCarry> sets)
        {
            if (_shots == null) yield break;
            // Middle doors first: the whole way.
            byte middle = sets.Keys.OrderBy(d => d == (1 | 1 << 2 | 1 << 4) ? 0 : 1).First();
            yield return StandStill(sets[middle]);
            Runner.Paused = false;
            yield return Seconds(1f);
            for (int id = 0; id < 6; id++) SendAway(id);
            TakeTheCamera();
            LevelData level = View.Level;
            for (int i = 0; i + 1 < level.Route.Count; i++)
            {
                Vector3 from = level.Route[i].Position, to = level.Route[i + 1].Position;
                LookFrom(from + Vector3.up * 1.6f, to + Vector3.up * 1.4f);
                yield return Shot("stage-" + name + "-way-" + i.ToString("00"), 0.3f);
            }
            if (Out.Exists && View.GateCount > 0)
            {
                Vector3 room = Out.Room.center, corner = new Vector3(Out.Room.min.x + 0.6f, 1.7f, Out.Room.min.z + 0.6f), other = new Vector3(Out.Room.max.x - 0.6f, 1.7f, Out.Room.max.z - 0.6f);
                room.y = 1.1f;
                LookFrom(corner, room);
                yield return Shot("stage-" + name + "-room-a", 0.3f);
                LookFrom(other, room);
                yield return Shot("stage-" + name + "-room-b", 0.2f);
                Vector3 boards = (Out.RoadA + Out.RoadB) * 0.5f, back = Vector3.MoveTowards(new Vector3(boards.x, 1.6f, boards.z), new Vector3(room.x, 1.6f, room.z), 1.7f);
                LookFrom(back, boards);
                yield return Shot("stage-" + name + "-boards", 0.2f);
            }
            GiveTheCameraBack();
            // Each place of each door, from the side of the start, closed and open.
            if (View.GateCount == 0) yield break;
            foreach (int place in new[] { 0, 1, 2 })
            {
                byte doors = (byte)(place | place << 2 | place << 4);
                if (!sets.TryGetValue(doors, out RunCarry carry)) continue;
                yield return StandStill(carry);
                Runner.Paused = false;
                yield return Frames(3);
                for (int id = 0; id < 6; id++) SendAway(id);
                TakeTheCamera();
                level = View.Level;
                for (int gate = 0; gate < View.GateCount; gate++)
                {
                    Vector3 center = level.Gates[gate].Center, before = level.Gates[gate].SwitchPosition;
                    // The switch is on the side one comes from.
                    Vector3 way = center - before;
                    way.y = 0f;
                    Vector3 side = Mathf.Abs(way.z) > 0.2f ? Vector3.forward * Mathf.Sign(way.z) : Vector3.forward;
                    Vector3 eye = new Vector3(center.x, 1.6f, center.z) - side * 6f;
                    if (Physics.Linecast(new Vector3(center.x, 1.6f, center.z) - side * 0.6f, eye, out RaycastHit hit, GameLayers.WorldMask)) eye = hit.point + side * 0.3f;
                    LookFrom(eye, new Vector3(center.x, 1.4f, center.z));
                    yield return Shot("stage-" + name + "-door" + gate + "-" + "WME"[place], 0.25f);
                    OpenAtOnce(gate);
                    yield return Shot("stage-" + name + "-door" + gate + "-" + "WME"[place] + "-open", 0.8f);
                }
                GiveTheCameraBack();
            }
        }
    }
}
#endif
