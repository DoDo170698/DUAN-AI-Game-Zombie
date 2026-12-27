#if QA_RUN
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using GameZombie.Client;
using GameZombie.Sim;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

namespace GameZombie.Qa
{
    /// <summary>
    /// Pictures of the levels for a person to look at, after their light was baked again or beside those of an older build (qa.py compare).
    /// Two builds with the same level take them from the same places, with the same doors and never in the rain:
    ///   -qa-scene Stage_P01_P05,Level_M1   the scenes; "all" is every one that a player can come to
    ///   -qa-things St_Sign_Bia,...         pieces of the level to look at from the front, 3 and 7 metres away
    ///   -qa-every 8                        metres between two pictures on the way from the start to the end
    /// Nothing is judged here except that the scene is there and the things stand in it.
    /// </summary>
    public sealed partial class QaAgent
    {
        private IEnumerator Views()
        {
            yield return Until(() => Shell != null && !Shell.IsLoading, LoadTimeout, "the game");
            var ways = new SortedDictionary<string, RunCarry>(StringComparer.Ordinal) { ["Level_M1"] = null };
            byte Rank(byte doors) => (byte)(doors == (1 | 1 << 2 | 1 << 4) ? 0 : doors + 1);
            // The middle doors when there are any, and a road that promises nothing special: so both builds show the same.
            for (ulong seed = 1; seed < 400; seed++)
                for (byte stage = 0; stage < Stages; stage++)
                    for (int choices = 0; choices < 1 << stage; choices++)
                    {
                        var tried = new RunCarry { RunSeed = seed, Stage = stage, Choices = (byte)choices };
                        StagePlan plan = RunStage.Of(tried).Plan(Shell.Config.Run);
                        if (plan.Mark != RouteMark.Familiar) continue;
                        string scene = SceneOf(tried);
                        if (!ways.TryGetValue(scene, out RunCarry best) || Rank(plan.Doors) < Rank(RunStage.Of(best).Plan(Shell.Config.Run).Doors)) ways[scene] = tried;
                    }
            string wanted = _args.Text("-qa-scene", "Stage_P01_P05");
            foreach (string scene in wanted == "all" ? ways.Keys.ToArray() : wanted.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
            {
                Check("views", "a player can come to " + scene, ways.ContainsKey(scene), string.Join(" ", ways.Keys));
                if (ways.TryGetValue(scene, out RunCarry carry)) yield return ViewsOf(scene, carry);
            }
        }

        private IEnumerator ViewsOf(string scene, RunCarry carry)
        {
            // "view-P01_P05-", "view-M1-"
            string name = "view-" + scene.Substring(scene.IndexOf('_') + 1) + "-";
            if (carry == null) yield return Fresh(1, quietBots: true, noZombies: true);
            else yield return PlayStage(carry, 1, quietBots: true, noZombies: true, safe: true);
            string here = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            Check("views", scene + " is what the game loads", here == scene, here);
            _here[scene] = carry == null ? (object)"a match of its own" : new Map { ["run"] = carry.RunSeed, ["stage"] = carry.Stage + 1, ["choices"] = carry.Choices, ["doors"] = DoorNames(View.Run.State.Plan.Doors) };
            yield return Seconds(1f);
            yield return Shot(name + "start-with-hud", 0.5f);
            for (int id = 0; id < 6; id++) SendAway(id);
            TakeTheCamera();
            _lens.GetComponent<Camera>().fieldOfView = 75f;
            // A closed gate ends the way. The door of the safe room stays shut, as it is until the stand is over.
            for (int gate = 0; gate < View.GateCount; gate++) if (!Out.Exists || gate != Out.GateId) OpenAtOnce(gate);
            yield return Settled();

            // Along the way that the bots walk, from the start to the last point of the route.
            var corners = new List<Vector3> { View.Level.SurvivorSpawns[0].Position };
            var path = new NavMeshPath();
            foreach (RouteNode node in View.Level.Route)
                if (NavMesh.CalculatePath(corners[corners.Count - 1], node.Position, NavMesh.AllAreas, path)) corners.AddRange(path.corners.Skip(1));
            float every = _args.Number("-qa-every", 8f), left = 0f;
            var places = new List<Vector3>();
            for (int i = 1; i < corners.Count; i++)
            {
                float length = Vector3.Distance(corners[i - 1], corners[i]);
                for (float at = left; at < length; at += every) places.Add(Vector3.Lerp(corners[i - 1], corners[i], at / length));
                left = Mathf.Max(0f, every - (length - left) % every);
            }
            for (int i = 0; i + 1 < places.Count; i++)
            {
                LookFrom(places[i] + Vector3.up * EyeHeight, places[i + 1] + Vector3.up * 1.35f);
                yield return Shot(name + "way-" + (i + 1).ToString("00"), 0.35f);
            }
            _here[scene + ", places on the way"] = places.Select(p => (object)p.ToString("F1", CultureInfo.InvariantCulture)).ToList();

            // The pieces that were asked for.
            var things = new List<string>();
            foreach (string thing in _args.Text("-qa-things", "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var seen = new List<Vector3>();
                foreach (MeshRenderer renderer in FindObjectsByType<MeshRenderer>().Where(r => r.name.Contains(thing) || r.transform.parent != null && r.transform.parent.name.Contains(thing)))
                {
                    Vector3 middle = renderer.bounds.center;
                    // Every level of detail is a renderer of its own.
                    if (seen.Any(p => (p - middle).sqrMagnitude < 0.25f)) continue;
                    seen.Add(middle);
                    foreach (float distance in new[] { 3f, 7f })
                    {
                        // Both faces: a sign across the street is read by whoever comes and by whoever goes.
                        foreach (int side in new[] { 1, -1 })
                        {
                            Vector3 way = renderer.bounds.size.x < renderer.bounds.size.z ? Vector3.right : Vector3.forward, foot = middle + way * side * distance;
                            foot.y = 0f;
                            if (!NavMesh.SamplePosition(foot, out NavMeshHit hit, 1.5f, NavMesh.AllAreas) || Physics.Linecast(hit.position + Vector3.up * EyeHeight, middle, Host.GameLayers.WorldMask)) continue;
                            LookFrom(hit.position + Vector3.up * EyeHeight, middle);
                            yield return Shot(name + thing + "-" + seen.Count + (side > 0 ? "a" : "b") + "-" + Mathf.RoundToInt(distance) + "m", 0.35f);
                        }
                    }
                }
                if (seen.Count > 0) _here[scene + ", " + thing] = seen.Select(p => (object)p.ToString("F2", CultureInfo.InvariantCulture)).ToList();
                things.Add(thing + ": " + seen.Count);
            }
            if (things.Count > 0) _here[scene + ", things"] = string.Join(", ", things);
            GiveTheCameraBack();
        }

        // Pictures for somebody who wants to see the game (lead, 27/12 15:50) -----------------------------------------------

        /// <summary>
        /// What a player sees at its best: the menu in English, then with everything of the HUD the market, the pharmacy, the boss and the
        /// safe room, each with the team and a horde at work. Several pictures of each, a person takes one. Nothing is judged.
        /// </summary>
        private IEnumerator BestPictures()
        {
            yield return Until(() => Shell != null && !Shell.IsLoading && Shell.Menu.Top != null, LoadTimeout, "the menu");
#if QA_LANG
            bool english = InEnglish;
            Shell.Speak(GameLanguage.En);
            yield return Seconds(1.5f);
            yield return Shot("best-1-menu-en");
            Shell.Speak(english ? GameLanguage.En : GameLanguage.Vi);
#endif
            yield return Seconds(1f);
            yield return Shot("best-1-menu");

            // The market, from its first stalls, and the pharmacy in it.
            RunCarry market = null;
            for (ulong seed = 1; seed < 400 && market == null; seed++)
                foreach (byte stage in new byte[] { 0, 1, 2 })
                {
                    var tried = new RunCarry { RunSeed = seed, Stage = stage };
                    if (market == null && RunStage.Of(tried).Plan(Shell.Config.Run).Mark == RouteMark.Familiar && SceneOf(tried) == "Stage_P01_P02") market = tried;
                }
            if (market != null)
            {
                yield return PlayStage(market, 1, quietBots: true, noZombies: false, safe: true);
                for (int gate = 0; gate < View.GateCount; gate++) if (!Out.Exists || gate != Out.GateId) OpenAtOnce(gate);
                yield return Settled();
                yield return Fight("best-2-market", new Vector3(-1.75f, 0f, 71.4f), 0f, new Rect(-10f, 82f, 18f, 18f));
                MeshRenderer sign = FindObjectsByType<MeshRenderer>().Where(r => r.name.Contains("NhaThuoc") || r.transform.parent != null && r.transform.parent.name.Contains("NhaThuoc")).OrderByDescending(r => r.bounds.size.sqrMagnitude).FirstOrDefault();
                _here["pharmacy"] = sign == null ? "no sign of a pharmacy in this scene" : sign.bounds.center.ToString("F1", CultureInfo.InvariantCulture);
                if (sign != null)
                {
                    Vector3 middle = sign.bounds.center;
                    var places = new List<(float Free, Vector3 Foot)>();
                    for (int step = 0; step < 24; step++)
                        foreach (float distance in new[] { 6f, 8f, 10f })
                        {
                            Vector3 foot = middle + Facing(step * 15f) * distance;
                            foot.y = 0f;
                            if (!NavMesh.SamplePosition(foot, out NavMeshHit hit, 0.8f, NavMesh.AllAreas) || Physics.Linecast(hit.position + Vector3.up * EyeHeight, middle + (hit.position - middle).normalized * 0.3f, Host.GameLayers.WorldMask)) continue;
                            // Seen as much from the front as possible.
                            Vector3 face = sign.bounds.size.x < sign.bounds.size.z ? Vector3.right : Vector3.forward, way = Vector3.ProjectOnPlane(hit.position - middle, Vector3.up).normalized;
                            places.Add((Mathf.Abs(Vector3.Dot(face, way)) + distance * 0.02f, hit.position));
                        }
                    foreach ((float _, Vector3 foot) in places.OrderByDescending(p => p.Free).Take(1))
                    {
                        Vector3 way = Vector3.ProjectOnPlane(middle - foot, Vector3.up);
                        float yaw = Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg;
                        yield return Fight("best-3-pharmacy", foot, yaw, new Rect(middle.x - 5f, Mathf.Min(middle.z, foot.z) - 1f, 10f, Mathf.Abs(middle.z - foot.z) + 2f), 12, -6f);
                    }
                }
            }

            // The boss in front of the bus station.
            yield return PlayStage(new RunCarry { RunSeed = 5, Stage = (byte)(Stages - 1) }, 1, quietBots: true, noZombies: false, safe: true);
            StandBeside(View.Level.RadioPosition, 1f, out Vector3 spot);
            Put(0, spot);
            yield return FacePoint(View.Level.RadioPosition);
            int from = _events.Count;
            Hold(Key.E);
            yield return Until(() => View.Match.Phase == MatchPhase.Holdout, 10f, "the call");
            LetGo();
            yield return Until(() => Count(GameplayEventType.BossArrived, from) > 0, 20f, "the arrival of the boss");
            yield return Until(() => TheBoss.Act == BossAct.Roaming, 10f, "the boss to walk");
            Vector3 yard = OnTheFloor((Ring(0).Center + Ring(1).Center + Ring(2).Center) / 3f);
            FindRoom(yard, 10f, 20f, out _room, out _roomYaw);
            WakeBots();
            foreach (float metres in new[] { 7f, 9f, 12f })
            {
                _pin = (OnTheFloor(_room + Facing(_roomYaw) * metres), _roomYaw + 180f);
                Put(0, _room);
                yield return Face(_roomYaw);
                yield return FacePoint(HisBody.Position + Vector3.up * 1.5f);
                yield return Tap(Key.T);
                _left = true;
                yield return Seconds(0.7f);
                for (int i = 1; i <= 2; i++) yield return Shot("best-4-boss-" + metres.ToString("0") + "m-" + i, 0.9f);
                _left = false;
            }
            _pin = null;

            // Everybody in the safe room.
            if (market != null)
            {
                yield return PlayStage(market, 1, quietBots: true, noZombies: true, safe: true);
                yield return IntoTheSafeRoom();
                yield return Seconds(2f);
                Bounds room = Out.Room;
                int n = 0;
                foreach ((float x, float z) in new[] { (-1f, -1f), (1f, 1f), (-1f, 1f), (1f, -1f) })
                {
                    Vector3 corner = OnTheFloor(room.center + new Vector3(x * Mathf.Max(0f, room.extents.x - 0.7f), 0f, z * Mathf.Max(0f, room.extents.z - 0.7f)));
                    if (!room.Contains(new Vector3(corner.x, room.center.y, corner.z))) continue;
                    Put(0, corner);
                    yield return FacePoint(new Vector3(room.center.x, 1.4f, room.center.z));
                    yield return Shot("best-5-safe-room-" + ++n, 0.6f);
                }
            }
        }

        /// <summary>The player and his five in front of a horde that comes at them; he shoots, and so do they.</summary>
        /// <param name="horde">On the floor: x and z.</param>
        private IEnumerator Fight(string name, Vector3 at, float yaw, Rect horde, int zombies = 34, float shift = 0f)
        {
            Vector3 me = OnTheFloor(at);
            Put(0, me);
            (float Ahead, float Right)[] team = { (4.6f, -2.2f), (4.9f, 2.4f), (3.2f, -3.4f), (3.4f, 3.7f), (6.4f, 0.9f) };
            Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
            QuietBots();
            for (int id = 1; id < 6; id++) Put(id, OnTheFloor(me + turn * new Vector3(team[id - 1].Right, 0f, team[id - 1].Ahead)));
            yield return Face(yaw);
            var dice = new System.Random(5);
            int there = 0;
            for (int tries = 0; tries < zombies * 6 && there < zombies; tries++)
            {
                var wanted = new Vector3(horde.xMin + (float)dice.NextDouble() * horde.width, 0f, horde.yMin + (float)dice.NextDouble() * horde.height);
                if (!NavMesh.SamplePosition(wanted, out NavMeshHit hit, 0.7f, NavMesh.AllAreas) || Flat(hit.position, me) < 7f + shift * 0.5f) continue;
                Vector3 way = me - hit.position;
                var request = new SpawnRequest { Kind = SpawnKind.Horde, Position = hit.position, Yaw = Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg, ChaseSpeed = 3.6f + (float)dice.NextDouble() * 1.4f, Variant = (byte)(there % 3), HasClue = true, Clue = me };
                if (Sim.Context.Horde.TrySpawn(request, out ZombieHandle handle)) there++;
            }
            yield return Seconds(0.8f);
            WakeBots();
            _left = true;
            for (int i = 1; i <= 4; i++) yield return Shot(name + "-" + i, i == 1 ? 0.5f : 0.8f);
            _left = false;
            for (int id = 1; id < 6; id++) SendAway(id);
            QuietBots();
            _noZombies = true;
            yield return Seconds(0.2f);
            _noZombies = false;
        }

        /// <summary>The lobby of a room with whoever is in it. Started with -gz-host.</summary>
        private IEnumerator BestRoom()
        {
            yield return Until(() => Shell != null && Shell.Rooms.Session != null && Shell.Menu.Top is LobbyScreen, LoadTimeout, "the lobby");
            yield return Seconds(2f);
            yield return Shot("best-6-lobby");
        }
    }
}
#endif
