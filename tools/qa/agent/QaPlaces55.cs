#if QA_PAIRS && QA_BUS && QA_FLINCH && QA_POSES
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GameZombie.Client;
using GameZombie.Host;
using GameZombie.Sim;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GameZombie.Qa
{
    /// <summary>
    /// Build 5.5, what stands and moves in the town: the vehicles of a jammed road in every scene that has them, the rescue coach that
    /// comes through the gate when the stand is over, and what a hit does to the body of a zombie. The new pairs of pieces themselves are
    /// walked through by "stages". A person judges the pictures.
    /// </summary>
    public sealed partial class QaAgent
    {
        // A jammed road -----------------------------------------------------------------------------------------------------------

        /// <summary>-qa-only P06: these scenes alone. -qa-sets 3: so many ways to open the doors in each. -qa-walks 1: so many matches of six bots in each.</summary>
        private IEnumerator JammedRoads()
        {
            yield return Until(() => Shell != null && !Shell.IsLoading, LoadTimeout, "the game");
            RunConfig config = Shell.Config.Run;
            var jams = new SortedDictionary<string, SortedDictionary<byte, RunCarry>>(StringComparer.Ordinal);
            int offers = 0, jammed = 0, both = 0;
            var elsewhere = new List<string>();
            for (ulong run = 1; run <= 900; run++)
                for (int stage = 1; stage < Stages; stage++)
                    for (int choices = 0; choices < 1 << stage; choices++)
                    {
                        if ((choices >> stage - 1 & 1) == 0)
                        {
                            (StagePlan a, StagePlan b) = RunPlanner.Offer(run, stage, (byte)choices, config);
                            int here = (a.Mark == RouteMark.Jam ? 1 : 0) + (b.Mark == RouteMark.Jam ? 1 : 0);
                            if (stage < Stages - 1) (offers, jammed, both) = (offers + 1, jammed + (here > 0 ? 1 : 0), both + (here > 1 ? 1 : 0));
                            else if (here > 0) elsewhere.Add("run " + run + ", the last stage");
                        }
                        var carry = new RunCarry { RunSeed = run, Stage = (byte)stage, Choices = (byte)choices };
                        StagePlan plan = RunStage.Of(carry).Plan(config);
                        if (plan.Mark != RouteMark.Jam) continue;
                        string scene = RunDirector.SceneFor(plan);
                        if (!jams.TryGetValue(scene, out SortedDictionary<byte, RunCarry> sets)) jams[scene] = sets = new SortedDictionary<byte, RunCarry>();
                        if (!sets.ContainsKey(plan.Doors)) sets[plan.Doors] = carry;
                    }
            float share = offers == 0 ? 0f : (float)jammed / offers;
            _here["scenes with a jam"] = jams.ToDictionary(p => p.Key, p => (object)p.Value.Count);
            Check("JAM", "about " + config.jamChance + " of the offers into the second and the third stage have one jammed road, never both, and the last stage has none",
                Mathf.Abs(share - config.jamChance) < 0.06f && both == 0 && elsewhere.Count == 0, new Map { ["share"] = share, ["offers"] = offers, ["both"] = both, ["elsewhere"] = elsewhere.Take(5).ToList() });

            string only = _args.Text("-qa-only");
            int most = _args.Whole("-qa-sets", 3), walks = _args.Whole("-qa-walks", 0);
            foreach (KeyValuePair<string, SortedDictionary<byte, RunCarry>> scene in jams)
            {
                if (only != null && !scene.Key.Contains(only)) continue;
                int errors = _errorCount;
                yield return Into(scene.Value.Values.First());
                Listen();
                _noZombies = true;
                yield return Until(() => !Shell.IsLoading, LoadTimeout, "the loading screen to go");
                string here = SceneManager.GetActiveScene().name;
                Check("JAM", scene.Key + " is in the build", here == scene.Key, here);
                if (here != scene.Key) continue;
                LevelDefinition level = FindAnyObjectByType<LevelDefinition>();
                var wrong = new List<string>();
                int step = Mathf.Max(1, scene.Value.Count / Mathf.Max(1, most)), done = 0;
                foreach (KeyValuePair<byte, RunCarry> doors in scene.Value.Where((_, i) => i % step == 0).Take(most).ToList())
                {
                    yield return StandStill(doors.Value);
                    var found = new List<string>();
                    if (level.Jam == null || !level.Jam.activeInHierarchy) found.Add("no vehicles stand there");
                    else if (level.Jam.transform.childCount < 4) found.Add("only " + level.Jam.transform.childCount + " vehicles");
                    // The boxes in them, and a way to each.
                    foreach (PickupState box in level.JamBoxes.Take(config.jamAmmoBoxes))
                    {
                        bool lies = false;
                        for (int i = 0; i < View.PickupCount && !lies; i++) lies = View.Pickup(i).Available && View.Pickup(i).Kind == PickupKind.AmmoBox && Flat(View.Pickup(i).Position, box.Position) < 0.4f;
                        if (!lies) found.Add("no box at " + box.Position);
                        // Many lie behind the first gate, which is still shut here: what counts is the way once it is open.
                        else if (!Reach(box.Position, 1.7f, UnityEngine.AI.NavMesh.AllAreas)) found.Add("nobody can stand at the box at " + box.Position);
                    }
                    yield return DoorsAndWays(found);
                    wrong.AddRange(found.Select(f => DoorNames(doors.Key) + ": " + f));
                    done++;
                }
                Check("JAM", scene.Key + ": with its vehicles there (" + done + " sets of doors) both boxes can be reached, the closed gate shuts the way, the open one opens it", wrong.Count == 0 && done > 0, wrong.Take(12).ToList());
                yield return PicturesOfTheJam(scene.Key.Substring("Stage_".Length), scene.Value.Values.First(), level);
                for (int walk = 0; walk < walks; walk++) yield return WalkThroughTheJam(scene.Key, scene.Value.Values.ElementAt(walk % scene.Value.Count));
                Check("JAM", scene.Key + ": the game itself logs no error about the place", _errorCount == errors, _errorCount - errors);
            }
        }

        private IEnumerator PicturesOfTheJam(string name, RunCarry carry, LevelDefinition level)
        {
            if (_shots == null || level.Jam == null) yield break;
            yield return StandStill(carry);
            Runner.Paused = false;
            yield return Seconds(0.8f);
            for (int id = 0; id < 6; id++) SendAway(id);
            TakeTheCamera();
            int taken = 0;
            foreach (Transform vehicle in level.Jam.transform)
            {
                if (taken == 3) break;
                Vector3 middle = vehicle.position + Vector3.up * 0.9f;
                if (!SeeFrom(middle, 7f, out Vector3 eye) && !SeeFrom(middle, 4.5f, out eye)) continue;
                LookFrom(eye, middle);
                yield return Shot("jam-" + name + "-" + ++taken, 0.3f);
            }
            GiveTheCameraBack();
        }

        private IEnumerator WalkThroughTheJam(string scene, RunCarry carry)
        {
            ForgetTheDoors();
            _noZombies = false;
            _mine.Clear();
            int errors = _errorCount;
            Runner.StartMatch(new MatchSetup { Seed = carry.RunSeed, HumanPrimary = WeaponId.Rifle, AutoPlay = true, Carry = carry });
            var watch = new Watcher(this);
            yield return Advance(1500f, stepsPerFrame: 180);
            MatchState match = View.Match;
            Map report = watch.Finish();
            _here["six bots in the jam of " + scene] = new Map { ["phase"] = match.Phase, ["result"] = match.Result, ["seconds"] = match.Elapsed };
            JudgeStage("six bots in the jam of " + scene + ": ", report, _errorCount - errors);
            Check("JAM", "six bots come to an end in the jam of " + scene, match.Phase == MatchPhase.Ended, match.Phase + " after " + match.Elapsed.ToString("0") + " s");
            _noZombies = true;
        }

        // The rescue coach --------------------------------------------------------------------------------------------------------

        private Transform Coach(RescueBus bus) => (Transform)Inside(bus, "_coach");

        /// <summary>A match on its own up to the bus and beyond, in the level of the first builds, whose yard the last stage has as well.</summary>
        private IEnumerator RescueCoachComes()
        {
            yield return Until(() => Shell != null && !Shell.IsLoading, LoadTimeout, "the game");
            // With the boss it comes when he is dead, and not by the clock.
            Changes.Apply(Shell.Config, "Boss.enabled=0");
            yield return Fresh(5, quietBots: true, noZombies: true);
            for (int gate = 0; gate < View.GateCount; gate++) OpenAtOnce(gate);
            yield return Settled();
            RescueBus bus = FindObjectsByType<RescueBus>(FindObjectsInactive.Include).FirstOrDefault();
            Check("BUS", "the yard has its gate and its coach", bus != null);
            if (bus == null) yield break;
            Vector3 zone = View.Level.RescueZoneCenter;
            Check("BUS", "neither has a collider: nobody is pushed or stopped by a picture", bus.GetComponentsInChildren<Collider>(true).Length == 0, bus.GetComponentsInChildren<Collider>(true).Select(c => c.name).Take(8).ToList());
            Check("BUS", "before the call the gate is shut and no coach is there", !Coach(bus).gameObject.activeInHierarchy && float.IsPositiveInfinity(RescueBusTrack.SecondsLeft(View)), RescueBusTrack.SecondsLeft(View));
            yield return CallRescue();
            for (int id = 0; id < 6; id++) if (id != _me) PutInZone(id, true);
            yield return Advance(600f, () => View.Match.Phase != MatchPhase.Holdout || View.Match.PhaseTimeLeft < 9f, stepsPerFrame: 30);
            bool early = Coach(bus).gameObject.activeInHierarchy;
            // The player stands in the zone and looks to the gate, like everybody who waits for it.
            Put(_me, zone + new Vector3(-3f, 0f, -4f));
            yield return FacePoint(bus.Gate);
            int from = _events.Count;
            var pictures = new Queue<float>(new[] { 6.4f, 5f, 3.6f, 2.6f, 1.4f, 0.5f, -0.4f, -3f });
            float stood = float.NaN, opened = float.NaN;
            var track = new List<string>();
            Vector3 stop = RescueBusTrack.Coming(-5f).Position, last = Vector3.positiveInfinity;
            float jump = 0f;
            for (float until = Now + 25f; pictures.Count > 0 && Now < until;)
            {
                for (int id = 0; id < 6; id++) Restore(id);
                float left = RescueBusTrack.SecondsLeft(View);
                Vector3 at = Coach(bus).localPosition;
                bool there = Coach(bus).gameObject.activeInHierarchy;
                if (there && float.IsNaN(opened)) opened = left;
                if (there && !float.IsPositiveInfinity(last.x)) jump = Mathf.Max(jump, (at - last).magnitude - Time.unscaledDeltaTime * 9f);
                last = there ? at : Vector3.positiveInfinity;
                if (there && float.IsNaN(stood) && Flat(at, stop) < 0.05f) stood = left;
                if (left <= pictures.Peek())
                {
                    track.Add(left.ToString("0.0") + " s: " + (there ? "at " + at.ToString("0.0") : "not there"));
                    yield return Shot("bus-" + track.Count + "-" + pictures.Dequeue().ToString("0.0", System.Globalization.CultureInfo.InvariantCulture), 0f);
                }
                yield return null;
            }
            bool arrived = First(GameplayEventType.RescueArrived, from, out _);
            _here["the coach"] = track;
            Check("BUS", "nothing of it shows nine seconds before the end of the stand; then the gate opens, and the coach stands at it when the zone opens", !early && arrived && opened > 6f && opened < 7.3f && Mathf.Abs(stood) < 0.5f,
                new Map { ["there too early"] = early, ["arrived"] = arrived, ["gate opens at"] = opened, ["stands at"] = stood, ["way"] = track });
            Check("BUS", "it never jumps on its way", jump < 0.35f, jump);
            // The one place a coach could be in the way: between the zone and the gate.
            Check("BUS", "the whole of it stands behind the wall of the yard", stop.z - RescueBusTrack.Nose >= RescueBusTrack.Face - 0.01f, stop);

            // Aboard: it leaves when the match is won.
            for (int id = 0; id < 6; id++) PutInZone(id, true);
            yield return Until(() => { for (int id = 0; id < 6; id++) if (View.Match.Phase != MatchPhase.Ended) Restore(id); return View.Match.Phase == MatchPhase.Ended; }, 60f, "the end of the match");
            Vector3 stands = Coach(bus).localPosition;
            float furthest = 0f;
            bool gone = false;
            for (float until = Now + 9f; Now < until && !gone;)
            {
                gone = !Coach(bus).gameObject.activeInHierarchy;
                furthest = Mathf.Max(furthest, Flat(Coach(bus).localPosition, stands));
                yield return null;
            }
            Check("BUS", "after the win it backs out, also behind the results", View.Match.Result == MatchResult.Won && (gone || furthest > 8f), new Map { ["result"] = View.Match.Result, ["metres"] = furthest, ["gone"] = gone });
        }

        // What a hit does to a body -----------------------------------------------------------------------------------------------

        private void Strike(ZombieHandle zombie, HitZone zone, WeaponId weapon, float height, float aside, int amount)
        {
            Vector3 feet = Seen(zombie).Position, way = Seen(zombie).Position - View.Survivor(_me).Position;
            way.y = 0f;
            way.Normalize();
            Sim.Damage.DamageZombie(zombie, new DamageInfo { Source = DamageSource.Survivor, SourceId = 0, Weapon = weapon, Zone = zone, Amount = amount, Point = feet + Vector3.up * height + Vector3.Cross(Vector3.up, way) * aside, Direction = way });
        }

        private IEnumerator FlinchesOnFilm()
        {
            yield return Fresh(AskedSeed, quietBots: true, noZombies: true);
            for (int id = 0; id < 6; id++) SendAway(id);
            float most = LongestWay(18f);
            FindTheShaper();
            TakeTheCamera();
            var wrong = new List<string>();
            var report = new Map();
            foreach ((string name, HitZone zone, WeaponId weapon, float height, float aside, int amount) in new[]
                     {
                         ("chest", HitZone.Body, WeaponId.Rifle, 1.3f, 0f, 20), ("shoulder", HitZone.Body, WeaponId.Rifle, 1.35f, 0.18f, 20), ("head", HitZone.Head, WeaponId.Pistol, 1.6f, 0f, 10), ("leg", HitZone.Body, WeaponId.Rifle, 0.5f, 0.1f, 20)
                     })
            {
                NoZombies();
                Place(0, Ahead(0f), _roomYaw);
                ZombieHandle zombie = NewZombie(Ahead(4f), _roomYaw + 180f, 1);
                yield return Seconds(0.7f);
                Vector3 at = Seen(zombie).Position;
                void FromBeside() => LookFrom(Beside(at, _roomYaw + 90f, 2.3f, 1.4f), at + Vector3.up * 1.05f);
                FromBeside();
                yield return Frames(3);
                int slot = zombie.Slot, head = _shaper.Head, chest = _shaper.Chest;
                float before = _shaper.Flinches.Count, most_ = 0f, started = -1f, ended = -1f;
                // How far the head goes from where the clip has it: against the same body one frame earlier.
                Vector3 quiet = _shaper.OnBone(slot, head, Vector3.up * 1.6f), quietChest = _shaper.OnBone(slot, chest, Vector3.up * 1.3f);
                float headMoved = 0f, chestMoved = 0f, hit = Now;
                Strike(zombie, zone, weapon, height, aside, amount);
                while (Now - hit < 1.2f && ended < 0f)
                {
                    yield return null;
                    bool moves = _shaper.Flinches.Count > 0;
                    if (moves && started < 0f) started = Now - hit;
                    if (!moves && started >= 0f) ended = Now - hit;
                    headMoved = Mathf.Max(headMoved, Vector3.Distance(quiet, _shaper.OnBone(slot, head, Vector3.up * 1.6f)));
                    chestMoved = Mathf.Max(chestMoved, Vector3.Distance(quietChest, _shaper.OnBone(slot, chest, Vector3.up * 1.3f)));
                    most_ = Mathf.Max(most_, _shaper.Flinches.Count);
                }
                report[name] = new Map { ["starts after"] = started, ["over after"] = ended, ["head"] = headMoved, ["chest"] = chestMoved, ["alive"] = Alive(zombie) };
                if (before > 0) wrong.Add(name + ": it moves before anybody has hit it");
                if (started < 0f || started > 0.12f) wrong.Add(name + ": the body gives way after " + started.ToString("0.00") + " s");
                if (ended < 0f) wrong.Add(name + ": it still moves after 1.2 s");
                if (Mathf.Max(headMoved, chestMoved) < 0.02f) wrong.Add(name + ": nobody would see it, " + (Mathf.Max(headMoved, chestMoved) * 100f).ToString("0.0") + " cm");
                yield return Seconds(0.5f);
                Strike(zombie, zone, weapon, height, aside, amount);
                yield return Strip("film-flinch-" + name, 0.4f, FromBeside, 2);
            }
            _here["flinches"] = report;
            Check("FLINCH", "a body that is hit gives way within 0.12 s, visibly, and stands as before within 1.2 s", wrong.Count == 0, new Map { ["wrong"] = wrong, ["all"] = report });

            // A whole crowd at once: at most 32 of them, and the frame stays whole.
            NoZombies();
            var crowd = new List<ZombieHandle>();
            for (int i = 0; i < 40; i++) crowd.Add(NewZombie(Ahead(4f + i / 8 * 1.2f, (i % 8 - 3.5f) * 0.9f), _roomYaw + 180f, i));
            LookFrom(Ahead(0f) + Vector3.up * 1.6f, Ahead(Mathf.Min(most, 6f)) + Vector3.up);
            yield return Seconds(0.6f);
            int alive = crowd.Count(Alive), errors = _errorCount;
            foreach (ZombieHandle zombie in crowd.Where(Alive)) Strike(zombie, HitZone.Body, WeaponId.Shotgun, 1.3f, 0f, 5);
            int atOnce = 0;
            for (int i = 0; i < 20; i++)
            {
                yield return null;
                atOnce = Mathf.Max(atOnce, _shaper.Flinches.Count);
            }
            yield return Shot("film-flinch-crowd", 0f);
            Check("FLINCH", "when a whole crowd is hit at once, no more than " + ZombieFlinch.Most + " bodies are worked out in a frame and nothing breaks", atOnce > 10 && atOnce <= ZombieFlinch.Most && _errorCount == errors, new Map { ["hit"] = alive, ["at once"] = atOnce });
            NoZombies();
            GiveTheCameraBack();
        }
    }
}
#endif
