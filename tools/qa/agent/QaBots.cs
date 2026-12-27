using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using GameZombie.Client;
using GameZombie.Host;
using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Qa
{
    /// <summary>Whole matches of six bots, one seed after the other, and checks that watch any match from outside.</summary>
    public sealed partial class QaAgent
    {
        /// <summary>
        /// -qa-seeds 1-12       the matches of every variant, played as fast as the machine can
        /// -qa-variants file    one variant per line: name | changed values | pace | idle. Without it: the game as it is
        ///     changed values   see Changes: Holdout.finalWaveSize=40; curve.hordeSize*1.2; Cards.C14=0
        ///     pace             100,230,380: nobody opens gate 1, gate 2 or calls the rescue earlier, like a team that explores
        ///     who              idle: the player stands at the start and never fires (CB-04); person wait=0 items=0: see Person
        /// -qa-journal prefix   the game's own JSON lines go to prefix-(variant).jsonl
        /// </summary>
        private IEnumerator Bots()
        {
            string file = _args.Text("-qa-variants"), journal = _args.Text("-qa-journal");
            string[] lines = file != null ? File.ReadAllLines(file).Where(l => l.Trim().Length > 0 && l[0] != '#').ToArray() : new[] { "base" };
            var variants = new List<object>();
            _here["variants"] = variants;
            foreach (string line in lines)
            {
                string[] parts = line.Split('|').Select(p => p.Trim()).Concat(new[] { "", "", "" }).ToArray();
                string name = parts[0], set = parts[1], pace = parts[2], idle = parts[3];
                float[] times = pace.Length > 0 ? pace.Split(',').Select(t => float.Parse(t, CultureInfo.InvariantCulture)).ToArray() : null;
                var list = new List<object>();
                variants.Add(new Map { ["name"] = name, ["set"] = set, ["pace"] = pace, ["idle"] = idle, ["matches"] = list });
                foreach (ulong seed in Seeds(_args.Text("-qa-seeds", "1-12")))
                {
                    yield return Reload();
                    Override(View.Config, set);
                    Runner.StartMatch(new MatchSetup { Seed = seed, HumanPrimary = WeaponId.Rifle, AutoPlay = true });
                    if (times != null)
                        for (int id = 0; id < View.SurvivorCount; id++) Runner.SetBrain(id, new PacedBot(new BotBrain(Sim.Bots, View.Config.Bot, id), times));
                    if (idle.StartsWith("person")) Runner.SetBrain(0, new Person(Sim, 0, idle));
                    else if (idle.Length > 0) Runner.SetBrain(0, new ScriptBrain(human: true));
                    _noZombies = false;
                    MatchLogger logger = journal != null ? new MatchLogger(Runner, journal + "-" + name + ".jsonl") : null;
                    var watch = new Watcher(this);
                    yield return Until(() => !Shell.IsLoading, LoadTimeout, "the loading screen to go");
                    float from = Now;
                    yield return Advance(1500f, stepsPerFrame: 180);
                    logger?.Dispose();
                    Map report = watch.Finish();
                    report["realSeconds"] = Now - from;
                    list.Add(report);
                    Judge(report, name == "base" ? "" : name + ", ");
                    Write();
                }
                Override(View.Config, "");
            }
        }

        /// <summary>
        /// Beside a run that needs nothing from us, for example one of six machines in a room. Without a window nothing holds the game
        /// back, and it would take a whole processor core: -qa-fps 60. Never in a measurement of speed.
        /// </summary>
        private IEnumerator Beside()
        {
            Map here = _here;
#if QA_NEXT
            var listener = new Listener();
            here["said"] = listener.Said;
#endif
            long frames = 0;
            float from = Now;
            Application.quitting += () =>
            {
                here["pictures per second"] = frames / Mathf.Max(0.001f, Now - from);
                here["completed"] = _report["completed"] = true;
                Write();
            };
            _limit = float.MaxValue;
            while (true)
            {
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = _args.Whole("-qa-fps", 60);
                AudioListener.volume = 0f;
                frames++;
#if QA_NEXT
                listener.Listen(Shell == null ? null : Shell.Speech);
#endif
                yield return null;
            }
        }

        /// <summary>Beside -gz-walkthrough or -gz-autoplay. That run decides when the game quits.</summary>
        private IEnumerator MonitorOnly()
        {
            var watchers = new List<Watcher>();
            Map here = _here;
            Application.quitting += () =>
            {
                here["matches"] = watchers.Select(w => (object)w.Finish()).ToList();
                foreach (object report in (List<object>)here["matches"]) Judge((Map)report);
                here["completed"] = _report["completed"] = true;
                Write();
            };
            _limit = float.MaxValue;
            // For a look at the first minute only.
            float stop = _args.Number("-qa-stop", 0f);
            MatchRunner last = null;
            while (true)
            {
                MatchSession session = Session;
                if (session != null && session.Runner != last && session.Runner.View != null)
                {
                    last = session.Runner;
                    watchers.Add(new Watcher(this));
                    // For the scripted player only, whose hands follow the clock of the game. The pictures get rarer, the match stays the same.
                    float speed = _args.Number("-qa-timescale", 1f);
                    if (speed > 1f) Time.timeScale = last.SpeedMultiplier = speed;
                }
                // Everything is mixed as always, but nobody has to listen to half an hour of shooting.
                AudioListener.volume = 0f;
                if (stop > 0f && last != null && last.View.Match.Elapsed >= stop) Application.Quit(0);
                yield return null;
            }
        }

#if QA_ROGUE
        /// <summary>
        /// PF-02, beside -gz-perf -gz-view horde-close: how many draw calls the horde takes in the worst scene of the game, and
        /// whether all three kinds of special zombies are in it. The report of the game has the pictures per second.
        /// </summary>
        private IEnumerator HordeDrawCalls()
        {
            Map here = _here;
            MatchRunner runner = null;
            ZombieRenderer horde = null;
            long frames = 0, calls = 0;
            int most = 0;
            var seen = new long[(int)SpecialKind.Mannequin + 1];
            var least = new[] { 999, 999, 999, 999 };
            Application.quitting += () =>
            {
                here["frames"] = frames;
                here["drawCallsAverage"] = frames > 0 ? (double)calls / frames : -1.0;
                Check("PF-02", "the horde of the worst scene never needs more than 110 draw calls", frames > 0 && most <= 110, most);
                here["specialsAverage"] = seen.Skip(1).Select(n => frames > 0 ? (double)n / frames : 0.0).ToList();
                Check("PF-02", "all three kinds of special zombies are in the scene the whole time", frames > 0 && least.Skip(1).All(n => n >= 1), least.Skip(1).ToList());
                here["completed"] = _report["completed"] = true;
                Write();
            };
            _limit = float.MaxValue;
            while (true)
            {
                yield return new WaitForEndOfFrame();
                if (runner == null) runner = FindAnyObjectByType<MatchRunner>();
                if (horde == null) horde = FindAnyObjectByType<ZombieRenderer>();
                // The first ten seconds are the warm-up of the measurement.
                if (runner == null || horde == null || runner.View == null || runner.View.Match.Elapsed < 10f) continue;
                frames++;
                calls += horde.DrawCalls;
                most = Mathf.Max(most, horde.DrawCalls);
                var now = new int[4];
                for (int i = 0; i < runner.View.Specials.Capacity; i++)
                {
                    int kind = (int)runner.View.Specials.Get(i).Kind;
                    if (kind > 0 && kind < now.Length) now[kind]++;
                }
                for (int kind = 1; kind < now.Length; kind++)
                {
                    seen[kind] += now[kind];
                    least[kind] = Mathf.Min(least[kind], now[kind]);
                }
            }
        }
#endif

        /// <summary>The criteria that hold for every match, whoever plays it.</summary>
        private void Judge(Map m, string variant = "")
        {
            string match = variant + "seed " + m["seed"] + ": ";
            int Int(string key) => Convert.ToInt32(m[key]);
            float Float(string key) => Convert.ToSingle(m[key]);
            Check("AC-14", match + "no bot stays beyond the leash for more than 15 s, the fight with the boss apart", Float("longestBotBeyondLeashSeconds") <= 15f, m["longestBotBeyondLeashSeconds"] + " s, " + m["longestBotBeyondLeashWas"] + ", with the boss " + m["withTheBossToo"] + " s");
            Check("AC-17", match + "no spawn in sight, too near or without a way to the team (rules of the game and our own check)",
                Int("spawnsInSight") + Int("spawnsTooClose") + Int("ownSeen") + Int("ownNear") + Int("ownWithoutPath") == 0, m["spawnFaults"]);
            var parts = ((List<string>)m["phases"]).Select(p => p.Split(' ')).ToList();
            var phases = parts.Select(p => p[1]).ToList();
            bool whole = phases.Contains("BuildUp") && phases.Contains("Peak") && phases.Contains("Rest");
            // Whoever runs straight to the radio calls a horde with each gate and leaves no time for a build-up; a match that is
            // lost early may end before its first rest. Neither is a fault of the director.
            float route = parts.Where(p => p[1] == "Holdout").Select(p => float.Parse(p[0], CultureInfo.InvariantCulture)).DefaultIfEmpty(Float("seconds")).First();
            Check("AC-18", match + "build-up, peak and rest, and no horde during a rest", (whole || route < 150f) && Int("hordesStartedInRest") == 0, m["phases"]);
            Check("AC-19", match + "never more zombies alive than the cap", Int("capViolations") == 0, m["maxAlive"]);
            Check("AC-20", match + "no hunting zombie stands still for 10 s", Float("longestChaserStillSeconds") <= 10f, m["stills"]);
#if QA_NEXT
            Check("bots look", match + "no standing bot looks at a wall for more than five seconds", System.Convert.ToSingle(((Map)m["gaze"])["longest"]) <= 5f, m["gaze"]);
#endif
            Check("AC-32", match + "bots leave gates and radio to a living player", Int("botGateOrRadioWithHuman") == 0, m["botGateOrRadioWithHuman"]);
            Check("AC-13", match + "no bot starts to bandage itself with a hunter within 3 m", Int("healsUnderAttack") == 0, m["healsTooClose"]);
        }

        private static IEnumerable<ulong> Seeds(string text)
        {
            foreach (string part in text.Split(','))
            {
                string[] ends = part.Split('-');
                ulong last = ulong.Parse(ends[ends.Length - 1]);
                for (ulong seed = ulong.Parse(ends[0]); seed <= last; seed++) yield return seed;
            }
        }

        private readonly Dictionary<string, object> _original = new Dictionary<string, object>();

        /// <summary>
        /// Changes values in the memory of this run; the files of the game stay as they are. The loaded config is shared by
        /// every match of the run, so everything goes back to its first value before the next change.
        /// </summary>
        private void Override(MatchConfig config, string changes)
        {
            Changes.Undo(config, _original);
            Changes.Apply(config, changes, _original);
        }

        private sealed class PacedBot : ISurvivorBrain
        {
            private readonly ISurvivorBrain _bot;
            private readonly float[] _times;
            public PacedBot(ISurvivorBrain bot, float[] times) { _bot = bot; _times = times; }
            public bool IsHuman => false;
            public void OnAttached(int survivorId) => _bot.OnAttached(survivorId);
            public void OnDetached() => _bot.OnDetached();
            public SurvivorCommand Think(in BrainContext ctx)
            {
                SurvivorCommand command = _bot.Think(ctx);
                int step = command.InteractKind == InteractKind.OpenGate ? command.InteractTargetId : command.InteractKind == InteractKind.CallRescue ? 2 : -1;
                if (step < 0 || ctx.View.Match.Elapsed >= _times[Mathf.Min(step, _times.Length - 1)]) return command;
                command.InteractKind = InteractKind.None;
                command.Buttons &= ~CommandButtons.Interact;
                return command;
            }
        }

        /// <summary>The game's own monitor, and checks of our own that are written from the requirements instead of from the code.</summary>
        private sealed class Watcher
        {
            private readonly QaAgent _agent;
            private readonly MatchRunner _runner;
            private readonly MatchSimulation _sim;
            private readonly MatchMonitor _monitor;
            private readonly StillWatch _stills;
#if QA_NEXT
            private readonly GazeWatch _gazes;
#endif
            private readonly List<object> _faults = new List<object>();
            private readonly List<float> _healDistances = new List<float>();
            private readonly List<string> _healsTooClose = new List<string>();
            private readonly List<string> _downs = new List<string>(), _playerHeals = new List<string>();
            // Pictures that took longer than 0.1 s, with the last thing that happened: what a player feels as a hitch.
            private readonly List<string> _hitches = new List<string>();
            private int _seen, _near, _withoutPath, _humanFiring, _botInTheWay, _frame, _frames, _dollsInSight;
            /// <summary>Every event of the match in one number: two matches with the same number were the same match. Events that only
            /// the roguelite rules know are left out, so a build without them can be compared with one that has them switched off.</summary>
            private ulong _hash = 14695981039346656037UL;
#if QA_ROGUE
            private readonly RogueStats _stats;
#endif
            private string _last = "start";
            private Map _done;
            private readonly float[] _away = new float[6];
            private float _longestAway;
            private string _awayWas = "";

            public Watcher(QaAgent agent)
            {
                _agent = agent;
                _runner = agent.Runner;
                _sim = _runner.Simulation;
                _monitor = new MatchMonitor(_runner);
                _stills = new StillWatch(agent, _sim);
#if QA_NEXT
                _gazes = new GazeWatch(_sim);
#endif
#if QA_ROGUE
                _stats = new RogueStats(_sim);
#endif
                _runner.GameplayEventRaised += OnEvent;
                _runner.TickCompleted += OnTick;
            }

            public Map Finish()
            {
                if (_done != null) return _done;
                MatchReport r = _monitor.Report;
                if (string.IsNullOrEmpty(r.result)) _monitor.Finish();
                float team = 0f;
                for (int id = 0; id < _sim.SurvivorCount; id++) team += _sim.Survivor(id).Stats.Kills;
                SurvivorState me = _sim.Survivor(0);
                _done = new Map
                {
                    ["hash"] = _hash.ToString("x16"), ["seed"] = r.seed, ["result"] = r.result, ["reason"] = r.reason, ["seconds"] = r.seconds, ["holdoutSeconds"] = r.holdoutSeconds, ["escaped"] = r.escaped,
                    ["kills"] = r.kills, ["spawned"] = r.spawned, ["maxAlive"] = r.maxAlive, ["capViolations"] = r.capViolations, ["spawnsInSight"] = r.spawnsInSight - _dollsInSight,
                    ["spawnsTooClose"] = r.spawnsTooClose, ["nearestSpawn"] = r.nearestSpawn, ["ownSeen"] = _seen, ["dollsInSightAtTheStart"] = _dollsInSight, ["ownNear"] = _near, ["ownWithoutPath"] = _withoutPath,
                    ["spawnFaults"] = _faults, ["hordesStartedInRest"] = r.hordesStartedInRest, ["peakCycles"] = r.peakCycles, ["phases"] = r.phases, ["gatesOpened"] = r.gatesOpened,
                    ["downs"] = r.downs, ["revives"] = r.revives, ["deaths"] = r.deaths, ["botWarps"] = r.botWarps, ["longestBotDistance"] = r.longestBotDistance,
                    ["longestBotBeyondLeashSeconds"] = _longestAway, ["longestBotBeyondLeashWas"] = _awayWas, ["withTheBossToo"] = r.longestBotBeyondLeashSeconds, ["longestChaserStillSeconds"] = _stills.Longest,
                    ["longestStillOnPurposeSeconds"] = _stills.LongestOnPurpose, ["longestChaserStillByTheGame"] = r.longestChaserStillSeconds, ["stills"] = _stills.Report(),
                    ["botGateOrRadioWithHuman"] = r.botGateOrRadioWithHuman, ["botShotsHitPercent"] = r.botShotsHitPercent, ["healsUnderAttack"] = _healDistances.Count(d => d < 3f),
                    ["healDistances"] = _healDistances, ["healsTooClose"] = _healsTooClose, ["downsOf"] = _downs, ["playerBandagedBots"] = _playerHeals, ["killsOfPlayerPercent"] = team > 0f ? 100f * _sim.Survivor(0).Stats.Kills / team : 0f,
                    ["botInLineOfFirePercent"] = _humanFiring > 0 ? 100f * _botInTheWay / _humanFiring : -1f, ["droppedSteps"] = _runner.DroppedTicks,
                    ["playerAt"] = me.Position, ["playerToRadio"] = SurvivorGeometry.ReachDistance(me, _sim.Level.RadioPosition, _sim.Config.Survivor), ["pictures"] = _frames, ["hitches"] = _hitches
                };
#if QA_ROGUE
                _done["rogue"] = _stats.Finish();
#endif
#if QA_NEXT
                _done["gaze"] = _gazes.Report();
#endif
                return _done;
            }

            private void Add(float value) => _hash = (_hash ^ (uint)BitConverter.SingleToInt32Bits(value)) * 1099511628211UL;

            private void Add(in GameplayEvent e)
            {
                if (e.Type > GameplayEventType.MatchEnded) return;
                Add((int)e.Type);
                Add(e.ActorId);
                Add(e.TargetId);
                Add(e.Amount);
                Add(e.Param);
                Add(e.Position.x);
                Add(e.Position.z);
                Add(e.Value);
            }

            private void OnEvent(GameplayEvent e)
            {
                if (_runner.Simulation != _sim) return;
                Add(e);
                if (e.Type != GameplayEventType.ZombieSpawned) _last = e.Type.ToString();
                if (e.Type == GameplayEventType.ZombieSpawned) AuditSpawn(e);
                else if (e.Type == GameplayEventType.HealStarted && e.ActorId == e.TargetId && !_sim.Survivor(e.ActorId).IsHuman) Bandages(e.ActorId);
                else if (e.Type == GameplayEventType.HealStarted && e.ActorId == 0 && e.TargetId != 0 && _sim.Survivor(0).IsHuman) _playerHeals.Add(Mathf.RoundToInt(_sim.Match.Elapsed) + " s, bot " + e.TargetId + ", " + NearSwitch(_sim.Survivor(0).Position));
                else if (e.Type == GameplayEventType.SurvivorDowned) _downs.Add(Mathf.RoundToInt(_sim.Match.Elapsed) + " " + e.TargetId);
            }

            /// <summary>CB-15: how often a bot stands within 1 m of the line in which the player fires.</summary>
            private void OnTick()
            {
#if QA_ROGUE
                if (_runner.Simulation == _sim) _stats.Step();
#endif
                if (_runner.Simulation == _sim && Time.frameCount != _frame)
                {
                    _frame = Time.frameCount;
                    if (_frames++ > 0 && Time.unscaledDeltaTime > 0.1f) _hitches.Add(_sim.Match.Elapsed.ToString("0.0") + " s: " + Mathf.RoundToInt(Time.unscaledDeltaTime * 1000f) + " ms after " + _last);
                }
                if (_runner.Simulation != _sim || _sim.Match.Phase == MatchPhase.Ended) return;
                _stills.Step();
#if QA_NEXT
                _gazes.Step();
#endif
                WatchTheLeash();
                if (_sim.Match.Tick % 30 != 0) return;
                SurvivorState me = _sim.Survivor(0);
                if (!me.IsHuman || me.Life == LifeState.Dead || !_sim.Context.Runtime[0].Held(CommandButtons.Fire)) return;
                _humanFiring++;
                Vector3 forward = Quaternion.Euler(0f, me.Yaw, 0f) * Vector3.forward;
                for (int id = 1; id < _sim.SurvivorCount; id++)
                {
                    SurvivorState bot = _sim.Survivor(id);
                    if (bot.Life != LifeState.Healthy) continue;
                    Vector3 to = bot.Position - me.Position;
                    to.y = 0f;
                    float ahead = Vector3.Dot(to, forward);
                    if (ahead <= 0f || ahead > 15f || (to - forward * ahead).magnitude > 1f) continue;
                    _botInTheWay++;
                    return;
                }
            }

            /// <summary>AC-14 the way the game counts it, but without the time of the boss: he spreads the bots over his whole yard, and they are meant to go.</summary>
            private void WatchTheLeash()
            {
                int anchor = _sim.Bots.Board.AnchorId;
#if QA_RUN
                bool spread = _sim.Boss.State.Act != BossAct.None;
#else
                bool spread = false;
#endif
                for (int id = 0; id < _sim.SurvivorCount; id++)
                {
                    SurvivorState bot = _sim.Survivor(id);
                    bool counts = !spread && anchor >= 0 && id != anchor && !bot.IsHuman && bot.Life == LifeState.Healthy && bot.Action != HoldAction.Revive && _sim.Bots.Board.ReviveTarget[id] < 0;
                    _away[id] = counts && Flat(bot.Position, _sim.Survivor(anchor).Position) > _sim.Config.Bot.botLeashDistance ? _away[id] + SimTime.TickSeconds : 0f;
                    if (_away[id] <= _longestAway) continue;
                    _longestAway = _away[id];
                    _awayWas = "bot " + id + " until " + _sim.Match.Elapsed.ToString("0") + " s, " + Flat(bot.Position, _sim.Survivor(anchor).Position).ToString("0") + " m from " + anchor;
                }
            }

            private string NearSwitch(Vector3 from)
            {
                for (int i = 0; i < _sim.Level.Gates.Count; i++) if (Flat(_sim.Level.Gates[i].SwitchPosition, from) < 2.5f) return "at gate " + (i + 1);
                return Flat(_sim.Level.RadioPosition, from) < 2.5f ? "at the radio" : "elsewhere";
            }

            /// <summary>AC-13: how near the next hunter is when a bot begins with itself. A frozen Ma-nơ-canh hunts nobody.</summary>
            private void Bandages(int bot)
            {
                float distance = NearestHunter(_sim.Survivor(bot).Position, out int slot);
                _healDistances.Add(distance);
                if (distance >= 3f) return;
                ZombieState zombie = _sim.Zombies.Get(slot);
                string who = "ordinary";
#if QA_ROGUE
                int special = _sim.Specials.IndexOf(slot);
                if (special >= 0) who = _sim.Specials.Get(special).Kind + " " + _sim.Specials.Get(special).Phase + ", watchers " + _sim.Specials.Get(special).Watchers;
#endif
                _healsTooClose.Add(_sim.Match.Elapsed.ToString("0.0") + " s, bot " + bot + " with " + _sim.Survivor(bot).Health + " health at " + _sim.Survivor(bot).Position + ", hunter " + slot + " (" + who + ", " + zombie.Mode + ", after " + zombie.TargetSurvivorId + ") " + distance.ToString("0.00") + " m away at " + zombie.Position);
            }

            private float NearestHunter(Vector3 from, out int slot)
            {
                float best = 999f;
                slot = -1;
                for (int i = 0; i < _sim.Zombies.Capacity; i++)
                {
                    ZombieState z = _sim.Zombies.Get(i);
                    // Whoever has no target hunts nobody: a Ma-nơ-canh that is watched stands still in the mode of a hunter.
                    if (z.TargetSurvivorId < 0 || z.Mode != ZombieMode.Chase && z.Mode != ZombieMode.WaitTurn && z.Mode != ZombieMode.Attack || Vector3.Distance(z.Position, from) >= best) continue;
                    best = Vector3.Distance(z.Position, from);
                    slot = i;
                }
                return best;
            }

            private void AuditSpawn(in GameplayEvent e)
            {
                Vector3 nearest = default;
                float best = float.MaxValue, most = 0f;
                bool seen = false;
                string by = "";
                for (int id = 0; id < _sim.SurvivorCount; id++)
                {
                    SurvivorState s = _sim.Survivor(id);
                    if (s.Life == LifeState.Dead) continue;
                    float distance = Vector3.Distance(s.Position, e.Position);
                    if (distance < best)
                    {
                        best = distance;
                        nearest = s.Position;
                    }
                    if (!Sees(s, e.Position)) continue;
                    seen = true;
                    float share = VisibleShare(s, e.Position);
                    most = Mathf.Max(most, share);
                    by += (by.Length > 0 ? ", " : "") + id + (s.IsHuman ? " (player)" : "") + " at " + s.Position.ToString("F2") + " yaw " + s.Yaw.ToString("F0") + " pitch " + s.Pitch.ToString("F0") + " sees " +
                          (share * 100f).ToString("F1") + " %";
                }
                // A bot that was brought back in this very step, after the zombie had been placed, says nothing about the spawn.
                foreach (GameplayEvent other in _sim.Events) if (other.Type == GameplayEventType.BotWarped) return;
                bool path = (SpawnKind)e.Param == SpawnKind.Initial || _agent.HasPath(e.Position, nearest, out _);
                bool near = best < _sim.Config.Director.spawnMinDistance - 0.02f;
#if QA_NEXT
                // One that stands among the other dolls of a shop before the first picture may be seen: that is its trick. Only the
                // distance counts for it (seat G, 27/12).
                int special = _sim.Specials.IndexOf(e.TargetId);
                if ((SpawnKind)e.Param == SpawnKind.Initial && special >= 0 && _sim.Specials.Get(special).Kind == SpecialKind.Mannequin)
                {
                    if (VisibilityCheck.AnyoneSees(_sim, _sim.Context.World, e.Position)) _dollsInSight++;
                    seen = false;
                }
#endif
                if (seen) _seen++;
                if (near) _near++;
                if (!path) _withoutPath++;
                if ((seen || near || !path) && _faults.Count < 20)
                    _faults.Add(new Map { ["t"] = _sim.Match.Elapsed, ["kind"] = (SpawnKind)e.Param, ["at"] = e.Position, ["nearest"] = best, ["seen"] = seen, ["path"] = path, ["share"] = most, ["by"] = by });
            }

            /// <summary>How much of the outline of a standing zombie is not covered: legs, trunk with arms, head, in a grid of 3 cm.</summary>
            private float VisibleShare(in SurvivorState s, Vector3 feet)
            {
                Vector3 eye = SurvivorGeometry.EyePosition(s, _sim.Config.Survivor), across = Vector3.Cross(Vector3.up, feet - eye).normalized;
                int all = 0, open = 0;
                for (float height = 0.04f; height < 1.75f; height += 0.06f)
                {
                    float half = height < 0.8f ? 0.17f : height < 1.48f ? 0.24f : 0.11f;
                    for (float x = -half; x <= half + 0.001f; x += 0.03f)
                    {
                        all++;
                        if (!Physics.Linecast(eye, feet + Vector3.up * height + across * x, GameLayers.WorldMask, QueryTriggerInteraction.Ignore)) open++;
                    }
                }
                return (float)open / all;
            }

            private bool Sees(in SurvivorState s, Vector3 feet)
            {
                Vector3 eye = SurvivorGeometry.EyePosition(s, _sim.Config.Survivor);
                Quaternion back = Quaternion.Inverse(Quaternion.Euler(s.Pitch, s.Yaw, 0f));
                // The widest picture the game shows: 60 degrees high and 2.4 times as wide. Bots: their view when somebody spectates.
                float halfHeight = Mathf.Tan(30f * Mathf.Deg2Rad);
                float halfWidth = s.IsHuman ? halfHeight * 2.4f : Mathf.Tan(_sim.Config.Director.botSpawnViewAngle * 0.5f * Mathf.Deg2Rad);
                Vector3 across = Vector3.Cross(Vector3.up, feet - eye).normalized;
                for (int i = 0; i < 9; i++)
                {
                    Vector3 point = feet + Vector3.up * (i / 3 == 0 ? 0.2f : i / 3 == 1 ? 0.9f : 1.7f) + across * ((i % 3 - 1) * 0.25f);
                    Vector3 local = back * (point - eye);
                    if (local.z <= 0f || Mathf.Abs(local.x) > local.z * halfWidth || Mathf.Abs(local.y) > local.z * halfHeight) continue;
                    if (!Physics.Linecast(eye, point, GameLayers.WorldMask, QueryTriggerInteraction.Ignore)) return true;
                }
                return false;
            }
        }
    }
}
