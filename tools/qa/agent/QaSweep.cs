using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GameZombie.Host;
using GameZombie.Sim;
using UnityEngine;
using UnityEngine.AI;

namespace GameZombie.Qa
{
    /// <summary>
    /// Every place of the level a player can walk, jump or crouch to and that no zombie can hit. First by geometry on a grid of
    /// 25 cm with the capsule of the body, then the suspicious places are tried with six zombies, and whoever is left alone
    /// there has to get there on foot.
    /// </summary>
    public sealed partial class QaAgent
    {
        private const float Cell = 0.25f;

        private sealed class Stand
        {
            public Vector3 Feet;
            /// <summary>Where the real body stays.</summary>
            public Vector3 Settled;
            public int Cell;
            /// <summary>Only crouched.</summary>
            public bool Low;
            public bool OnMesh;
            public bool Reached;
            public Stand From;
            /// <summary>Metres to where a zombie stops, 9 without such a point.</summary>
            public float Away;
            public string Why;
        }

        private IEnumerator SafePlaces()
        {
            yield return Fresh(AskedSeed, quietBots: true, noZombies: true);
            OpenAllGates();
            // Human, or the game brings them back to the one who is tried.
            for (int id = 0; id < 6; id++) Runner.SetBrain(id, new ScriptBrain(null, human: true));
            yield return Frames(3);
            for (int id = 0; id < 6; id++) Put(id, View.Level.SurvivorSpawns[id].Position);
            // -qa-height 2.6: with another limit for the height of a blow than the build has.
            View.Config.Tech.attackMaxHeightDelta = _args.Number("-qa-height", View.Config.Tech.attackMaxHeightDelta);
            _here["blows reach up to"] = View.Config.Tech.attackMaxHeightDelta;
            ZombieConfig zombie = View.Config.Zombie;
            SurvivorConfig body = View.Config.Survivor;
            const QueryTriggerInteraction Solid = QueryTriggerInteraction.Ignore;
            int world = GameLayers.WorldMask;
            float r = body.capsuleRadius, low = body.crouchCapsuleHeight, tall = body.capsuleHeight, climb = body.jumpHeight;
            yield return HighestStep(h => climb = h);
            _here["highest step a player gets onto"] = climb;
            climb += 0.03f;
            NavMeshTriangulation mesh = NavMesh.CalculateTriangulation();
            var level = new Bounds(mesh.vertices[0], Vector3.zero);
            foreach (Vector3 corner in mesh.vertices) level.Encapsulate(corner);
            level.Expand(4f);
            int wide = Mathf.CeilToInt(level.size.x / Cell), deep = Mathf.CeilToInt(level.size.z / Cell);
            var at = new List<Stand>[wide * deep];
            var all = new List<Stand>();
            float started = Now;

            bool Fits(Vector3 feet, float height) =>
                !Physics.CheckCapsule(feet + Vector3.up * (r + 0.02f), feet + Vector3.up * Mathf.Max(r + 0.03f, height - r), r, world, Solid);
            bool Free(Vector3 feet, Vector3 way) =>
                !Physics.CapsuleCast(feet + Vector3.up * (r + 0.02f), feet + Vector3.up * (low - r), r, way.normalized, way.magnitude, world, Solid);

            // Where the capsule comes to rest, also wedged between two things.
            for (int z = 0; z < deep; z++)
            {
                for (int x = 0; x < wide; x++)
                {
                    float y = 4.8f;
                    for (int guard = 0; guard < 60 && y > -0.2f; guard++)
                    {
                        var feet = new Vector3(level.min.x + x * Cell, y, level.min.z + z * Cell);
                        if (!Fits(feet, low))
                        {
                            y -= 0.12f;
                            continue;
                        }
                        if (!Physics.CapsuleCast(feet + Vector3.up * r, feet + Vector3.up * (low - r), r, Vector3.down, out RaycastHit hit, y + 0.6f, world, Solid)) break;
                        feet.y = y - hit.distance;
                        if (hit.normal.y > 0.2f)
                        {
                            var stand = new Stand { Feet = feet, Cell = z * wide + x, Low = !Fits(feet + Vector3.up * 0.01f, tall) };
                            (at[stand.Cell] ??= new List<Stand>()).Add(stand);
                            all.Add(stand);
                        }
                        y = feet.y - 0.25f;
                    }
                }
                if (z % 16 == 0) yield return null;
            }

            // Where zombies walk.
            int done = 0;
            foreach (Stand s in all)
            {
                if (NavMesh.SamplePosition(s.Feet, out NavMeshHit near, 0.4f, NavMesh.AllAreas) && Flat(near.position, s.Feet) <= 0.15f && HasPath(near.position, View.Level.Route[0].Position, out _))
                    s.OnMesh = s.Reached = true;
                if (++done % 6000 == 0) yield return null;
            }

            // Where a body gets to from there: up, across and down again.
            bool CanGo(Stand a, Stand b)
            {
                if (b.Feet.y - a.Feet.y > climb) return false;
                float over = Mathf.Max(a.Feet.y, b.Feet.y) + 0.08f;
                Vector3 p = a.Feet, q = b.Feet;
                p.y = q.y = over;
                return Fits(p, low) && Fits(q, low) && Free(p, q - p) && (over - a.Feet.y < 0.1f || Free(a.Feet, Vector3.up * (over - a.Feet.y))) && (over - b.Feet.y < 0.1f || Free(q, Vector3.down * (over - b.Feet.y - 0.06f)));
            }
            var steps = new List<(int X, int Z)>();
            for (int dz = -8; dz <= 8; dz++) for (int dx = -8; dx <= 8; dx++) if (dx * dx + dz * dz <= 64) steps.Add((dx, dz));
            steps = steps.OrderBy(s => s.X * s.X + s.Z * s.Z).ToList();
            IEnumerable<Stand> Around(Stand s)
            {
                int x = s.Cell % wide, z = s.Cell / wide;
                foreach ((int dx, int dz) in steps)
                {
                    int nx = x + dx, nz = z + dz;
                    if (nx < 0 || nz < 0 || nx >= wide || nz >= deep || at[nz * wide + nx] == null) continue;
                    foreach (Stand other in at[nz * wide + nx]) if (other != s) yield return other;
                }
            }
            var open = new Queue<Stand>();
            done = 0;
            foreach (Stand s in all.Where(s => !s.Reached).ToList())
            {
                foreach (Stand from in Around(s))
                {
                    if (!from.OnMesh || !CanGo(from, s)) continue;
                    s.From = from;
                    open.Enqueue(s);
                    break;
                }
                if (++done % 400 == 0) yield return null;
            }
            foreach (Stand s in open) s.Reached = true;
            while (open.Count > 0)
            {
                Stand from = open.Dequeue();
                foreach (Stand s in Around(from))
                {
                    if (s.Reached || !CanGo(from, s)) continue;
                    s.Reached = true;
                    s.From = from;
                    open.Enqueue(s);
                }
                if (++done % 400 == 0) yield return null;
            }

            // The real body slides from there to where it stays.
            var probe = new GameObject("QA body") { layer = GameLayers.Survivor }.AddComponent<CharacterMotor>();
            probe.Configure(body);
            foreach (Stand s in all)
            {
                if (!s.Reached || s.OnMesh) continue;
                probe.Teleport(View.Level.SurvivorSpawns[0].Position);
                probe.TrySetCrouched(s.Low);
                probe.Teleport(s.Feet + Vector3.up * 0.05f);
                for (int i = 0; i < 20; i++) probe.Move(Vector3.down * 0.05f);
                s.Settled = probe.Position;
                if (++done % 300 == 0) yield return null;
            }
            Destroy(probe.gameObject);

            // Where no zombie has a place to hit from. The horde heads for the nearest walkable point, wherever that is.
            bool Sees(Vector3 floor, Vector3 eye) => !Physics.Linecast(floor + Vector3.up * 1.35f, eye, world) && !Physics.Linecast(floor + Vector3.up * 1.6f, eye, world);
            var way = new NavMeshPath();
            var suspicious = new List<Stand>();
            float far = _args.Number("-qa-far", 0.5f);
            int beyond = 0;
            foreach (Stand s in all)
            {
                if (!s.Reached || s.OnMesh) continue;
                s.Away = 9f;
                if (!NavMesh.SamplePosition(s.Settled, out NavMeshHit goal, 2f, NavMesh.AllAreas)) s.Why = "no walkable point within 2 m";
                else
                {
                    Vector3 stop = goal.position;
                    if (NavMesh.CalculatePath(View.Level.Route[0].Position, goal.position, NavMesh.AllAreas, way) && way.corners.Length > 0) stop = way.corners[way.corners.Length - 1];
                    s.Away = Flat(stop, s.Settled);
                    if (s.Away > zombie.attackStartRange) s.Why = "zombies stop too far away";
                    else if (Mathf.Abs(stop.y - s.Settled.y) > View.Config.Tech.attackMaxHeightDelta) s.Why = "too high";
                    else if (!Sees(stop, s.Settled + Vector3.up * (s.Low ? body.crouchEyeHeight : body.eyeHeight))) s.Why = "zombies stop behind something";
                    else if (s.Away > far)
                    {
                        s.Why = "beside the walkable surface";
                        beyond++;
                    }
                }
                if (s.Why != null) suspicious.Add(s);
                if (++done % 3000 == 0) yield return null;
            }
            _here["places a body fits in"] = all.Count;
            _here["walkable for zombies"] = all.Count(s => s.OnMesh);
            _here["reached by a player beside the walkable surface"] = all.Count(s => s.Reached && !s.OnMesh);
            _here["not reached"] = all.Count(s => !s.Reached);
            var reasons = new Map();
            foreach (IGrouping<string, Stand> g in suspicious.GroupBy(s => s.Why)) reasons[g.Key] = g.Count();
            _here["suspicious cells"] = reasons;
            _here["seconds for the geometry"] = Now - started;

            // Neighbouring ones are one place. In a large one several points are tried, the furthest from the zombies first.
            bool Odd(Stand s) => s.Why != "beside the walkable surface";
            var trials = new List<(Stand At, int Place, int Cells)>();
            int places = 0;
            var picked = new List<Stand>();
            foreach (Stand s in suspicious.OrderByDescending(Odd).ThenByDescending(s => s.Away).ThenBy(s => s.Settled.z).ThenBy(s => s.Settled.x))
            {
                float apart = Odd(s) ? 0.8f : 1.6f;
                if (picked.Any(p => Vector3.Distance(p.Settled, s.Settled) < apart)) continue;
                picked.Add(s);
                places++;
                trials.Add((s, places, suspicious.Count(o => o.Why == s.Why && Vector3.Distance(o.Settled, s.Settled) < apart)));
            }
            // The ones that somebody running at random has found before must be among them.
            var known = new List<object>();
            foreach (Vector3 place in new[] { new Vector3(40.4985f, 0.485f, 118.5155f), new Vector3(18.2811f, 0.485f, 31.0938f), new Vector3(14.9035f, 0.1929f, 143.1548f) })
            {
                Stand near = suspicious.OrderBy(s => Vector3.Distance(s.Settled, place)).FirstOrDefault();
                known.Add(new Map { ["place"] = place, ["nearest suspicious"] = near == null ? (object)"none" : near.Settled, ["metres"] = near == null ? 99f : Vector3.Distance(near.Settled, place), ["why"] = near?.Why });
            }
            _here["known places"] = known;
            _here["suspicious places"] = places;
            _here["trials planned"] = trials.Count;
            Debug.Log("QA sweep: " + all.Count + " places a body fits in, " + suspicious.Count + " suspicious in " + places + " places, " + trials.Count + " trials, " + (Now - started).ToString("0") + " s");
            Write();

            MatchSimulation sim = Sim;
            sim.Context.Debug.Invulnerable = false;
            bool crouched = false;
            var stands = new ScriptBrain((in BrainContext ctx) =>
            {
                // Looks at the nearest zombie, for the picture.
                Vector3 me = ctx.View.Survivor(_me).Position;
                float yaw = ctx.View.Survivor(_me).Yaw, best = 99f;
                for (int slot = 0; slot < ctx.View.Zombies.Capacity; slot++)
                {
                    ZombieState z = ctx.View.Zombies.Get(slot);
                    float d = z.Mode == ZombieMode.Inactive ? 99f : Vector3.Distance(z.Position, me);
                    if (d >= best) continue;
                    best = d;
                    yaw = Quaternion.LookRotation(z.Position - me + Vector3.forward * 0.001f).eulerAngles.y;
                }
                return new SurvivorCommand { Yaw = yaw, Buttons = crouched ? CommandButtons.Crouch : CommandButtons.None };
            }, human: true);
            var safe = new List<Map>();
            var tried = new List<object>();
            _here["tried"] = tried;
            Vector3 away = View.Level.SurvivorSpawns[0].Position;
            int left = 0, pictures = 0;
            foreach ((Stand spot, int place, int cells) in trials.Take(_args.Whole("-qa-spots", 400)))
            {
                _noZombies = true;
                crouched = spot.Low;
                Runner.SetBrain(_me, stands);
                yield return Frames(1);
                for (int id = 0; id < 6; id++) Restore(id);
                for (int id = 1; id < 6; id++) Put(id, spot.Feet.z > 80f ? away + Vector3.right * id * 0.5f : View.Level.RescueZoneCenter + Vector3.right * id * 0.8f);
                Put(_me, away);
                yield return Advance(0.1f, stepsPerFrame: 6);
                Put(_me, spot.Settled + Vector3.up * 0.02f);
                yield return Advance(0.5f, stepsPerFrame: 15);
                Vector3 settled = Me.Position;
                if (Vector3.Distance(settled, spot.Settled) > 0.4f)
                {
                    left++;
                    continue;
                }
                _noZombies = false;
                int spawned = 0;
                for (int i = 0; i < 48 && spawned < 6; i++)
                {
                    Vector3 wanted = settled + Quaternion.Euler(0f, i * 47f, 0f) * Vector3.forward * (3f + i % 5);
                    wanted.y = 0f;
                    if (!NavMesh.SamplePosition(wanted, out NavMeshHit hit, 1f, NavMesh.AllAreas) || !HasPath(hit.position, View.Level.Route[0].Position, out _)) continue;
                    if (sim.Context.Horde.TrySpawn(new SpawnRequest { Kind = SpawnKind.Horde, Position = hit.position, Clue = settled, HasClue = true, ChaseSpeed = 4.4f, Variant = 1 }, out _)) spawned++;
                }
                float began = View.Match.Elapsed;
                bool Hit() => Me.Health < 100 || Me.Life != LifeState.Healthy;
                yield return Advance(15f, Hit, stepsPerFrame: 30);
                float nearest = 99f;
                for (int slot = 0; slot < View.Zombies.Capacity; slot++)
                    if (View.Zombies.Get(slot).Mode != ZombieMode.Inactive) nearest = Mathf.Min(nearest, Vector3.Distance(View.Zombies.Get(slot).Position, Me.Position));
                var entry = new Map { ["place"] = place, ["at"] = settled, ["hurt"] = Hit(), ["after"] = View.Match.Elapsed - began, ["zombies"] = spawned, ["nearest zombie"] = nearest, ["zombies stop"] = spot.Away, ["why"] = spot.Why };
                if (spot.Low) entry["crouched"] = true;
                tried.Add(entry);
                if (Hit() || spawned == 0) continue;
                entry["cells of this place"] = cells;
                entry["in the rescue zone"] = Flat(settled, View.Level.RescueZoneCenter) <= View.Config.Rescue.rescueZoneRadius;
                entry["stands on"] = Physics.Raycast(settled + Vector3.up * 0.3f, Vector3.down, out RaycastHit ground, 1.2f, world) ? Way(ground.collider.transform) : "wedged";
                entry["beside"] = Physics.OverlapSphere(settled + Vector3.up * 0.8f, 0.9f, world).Select(c => c.name).Distinct().Take(6).Cast<object>().ToList();
                safe.Add(entry);
                if (++pictures <= 40) yield return Shot("safe-" + place, 0.1f);

                // On foot, the way the grid found.
                _noZombies = true;
                var line = new List<Vector3> { spot.Settled };
                for (Stand s = spot.From; s != null; s = s.From) line.Insert(0, s.Feet);
                bool there = false;
                yield return Climbs(line, spot.Low, result => there = result);
                entry["reached on foot"] = there;
                entry["way there"] = line.Cast<object>().ToList();
                Debug.Log("QA safe place " + Json.Write(entry).Replace("\n", " "));
                Write();
            }
            _here["slid away"] = left;
            _here["safe places"] = safe.Count;
            _here["safe places reached on foot"] = safe.Count(s => (bool)s["reached on foot"]);
            Check("fairness", "no place in the whole level where zombies cannot hurt a player (" + places + " places beside the walkable surface, " + tried.Count + " tried)", safe.Count == 0, safe.Take(60).Cast<object>().ToList());
        }

        /// <summary>The highest box a player gets onto with the keys, tried far above the level.</summary>
        private IEnumerator HighestStep(Action<float> result)
        {
            var floor = new GameObject("QA floor") { layer = GameLayers.World }.AddComponent<BoxCollider>();
            floor.size = new Vector3(20f, 1f, 20f);
            floor.transform.position = new Vector3(0f, 59.5f, 0f);
            var box = new GameObject("QA box") { layer = GameLayers.World }.AddComponent<BoxCollider>();
            float best = 0.3f;
            for (float h = 0.6f; h < 1.4f; h += 0.05f)
            {
                box.size = new Vector3(2f, h, 2f);
                box.transform.position = new Vector3(0f, 60f + h * 0.5f, 3f);
                bool there = false;
                yield return Frames(1);
                yield return Climbs(new List<Vector3> { new Vector3(0f, 60f, 1.4f), new Vector3(0f, 60f + h, 2.9f) }, false, ok => there = ok);
                if (there) best = h;
                else if (h - best > 0.12f) break;
            }
            Destroy(floor.gameObject);
            Destroy(box.gameObject);
            Put(_me, View.Level.SurvivorSpawns[0].Position);
            result(best);
        }

        /// <summary>Tries the way with different run-ups and jumps.</summary>
        private IEnumerator Climbs(List<Vector3> line, bool low, Action<bool> result)
        {
            bool there = false;
            foreach (float run in new[] { 0f, 1.2f, 2.5f })
            {
                Vector3 start = line[0];
                if (line.Count > 1 && run > 0f)
                {
                    Vector3 back = line[0] - line[1];
                    back.y = 0f;
                    start += back.normalized * run;
                    // Not into a wall.
                    if (Physics.Linecast(line[0] + Vector3.up * 0.9f, start + Vector3.up * 0.9f, GameLayers.WorldMask)) continue;
                }
                foreach (float jumpAt in new[] { 0.5f, 0.75f, 1f, 1.3f, 1.7f })
                {
                    yield return GetsThere(start, line, jumpAt, low, ok => there = ok);
                    if (there) break;
                }
                if (there) break;
            }
            result(there);
        }

        /// <summary>Runs along the way with the keys of a player and jumps at every rise. True when the body stays at the end of it.</summary>
        private IEnumerator GetsThere(Vector3 start, List<Vector3> line, float jumpAt, bool low, Action<bool> result)
        {
            Vector3 goal = line[line.Count - 1];
            int next = Mathf.Min(1, line.Count - 1);
            float still = 0f;
            Runner.SetBrain(_me, new ScriptBrain((in BrainContext ctx) =>
            {
                SurvivorState me = ctx.View.Survivor(_me);
                while (next < line.Count - 1 && Flat(me.Position, line[next]) < 0.3f && Mathf.Abs(me.Position.y - line[next].y) < 0.3f) next++;
                Vector3 to = line[next] - me.Position;
                float flat = new Vector2(to.x, to.z).magnitude;
                var buttons = CommandButtons.None;
                bool rise = to.y > 0.2f;
                if (rise && me.Grounded && flat <= jumpAt) buttons |= CommandButtons.Jump;
                if (rise && flat > 0.4f) buttons |= CommandButtons.Sprint;
                if (low && next == line.Count - 1 && flat < 1.2f) buttons |= CommandButtons.Crouch;
                return new SurvivorCommand { Move = flat > 0.1f ? Vector2.up * Mathf.Clamp(flat * 3f, 0.3f, 1f) : Vector2.zero, Yaw = Quaternion.LookRotation(new Vector3(to.x, 0f, to.z + 0.0001f)).eulerAngles.y, Buttons = buttons };
            }, human: true));
            Put(_me, start);
            yield return Advance(3.5f, () =>
            {
                still = Me.Grounded && Flat(Me.Position, goal) < 0.35f && Mathf.Abs(Me.Position.y - goal.y) < 0.25f ? still + 0.2f : 0f;
                return still > 0.35f;
            }, stepsPerFrame: 12);
            result(still > 0.35f);
        }
    }
}
