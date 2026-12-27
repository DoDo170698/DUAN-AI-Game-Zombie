using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using GameZombie.Client;
using GameZombie.Host;
using GameZombie.Sim;
using UnityEngine;
using UnityEngine.AI;

namespace GameZombie.Qa
{
    /// <summary>
    /// Why zombies leave somebody alone at a place the fuzz scenario found: what he stands on, which region and walkable point
    /// the horde thinks he has, and what every zombie does second by second.
    /// </summary>
    public sealed partial class QaAgent
    {
        private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

        private void OpenAllGates()
        {
            MatchSimulation sim = Sim;
            for (int i = 0; i < sim.Context.Gates.Length; i++)
            {
                sim.Context.Gates[i].Mode = GateMode.Open;
                sim.Context.Gates[i].Progress = 1f;
                sim.Context.GateWorld.Apply(sim.Context.Gates[i]);
            }
        }

        /// <summary>-qa-at "x,y,z;x,y,z": the places. -qa-stay: seconds at each.</summary>
        private IEnumerator Spots()
        {
            var places = new List<Vector3>();
            foreach (string part in (_args.Text("-qa-at") ?? "40.4985,0.485,118.5155;18.2811,0.485,31.0938;14.9035,0.1929,143.1548").Split(';'))
            {
                float[] n = part.Split(',').Select(t => float.Parse(t, CultureInfo.InvariantCulture)).ToArray();
                places.Add(new Vector3(n[0], n[1], n[2]));
            }
            float stay = _args.Whole("-qa-stay", 40);
            yield return Fresh(AskedSeed, quietBots: true, noZombies: true);
            OpenAllGates();
            MatchSimulation sim = Sim;
            object horde = sim.Context.Horde;
            var data = (HordeData)horde.GetType().GetField("_data", Hidden).GetValue(horde);
            var regions = (NavRegions)horde.GetType().GetField("_regions", Hidden).GetValue(horde);
            _lens = Session.Eyes.transform;
            HideHud();
            foreach (WeaponViewModel gun in FindObjectsByType<WeaponViewModel>()) foreach (Renderer shown in gun.GetComponentsInChildren<Renderer>()) shown.enabled = false;
            var lamp = new GameObject("QA lamp").AddComponent<Light>();
            lamp.type = LightType.Point;
            lamp.range = 25f;
            lamp.intensity = 60f;
            var results = new List<object>();
            _here["places"] = results;
            Vector3 away = View.Level.SurvivorSpawns[0].Position;
            foreach (Vector3 place in places)
            {
                var entry = new Map { ["place"] = place };
                results.Add(entry);
                string name = "spot-" + results.Count;
                _noZombies = true;
                yield return Frames(3);
                for (int id = 0; id < 6; id++) Restore(id);
                for (int id = 1; id < 6; id++) Put(id, place.z > 80f ? away : View.Level.RescueZoneCenter + Vector3.right * id * 0.8f);
                Put(_me, place);
                yield return Advance(1.2f, stepsPerFrame: 6);
                entry["after a second"] = Me.Position;
                entry["stands on"] = Physics.Raycast(Me.Position + Vector3.up * 0.3f, Vector3.down, out RaycastHit ground, 2f, GameLayers.WorldMask) ? Way(ground.collider.transform) : "nothing";
                entry["beside"] = Physics.OverlapSphere(Me.Position + Vector3.up, 1.2f, GameLayers.WorldMask).Select(c => Way(c.transform)).Distinct().Take(12).Cast<object>().ToList();
                entry["region"] = regions.OfSurvivor(0);
                entry["walkable point the horde heads for"] = data.SurvivorGoals[0];
                foreach (float reach in new[] { 0.5f, 1f, 2f, 3f })
                {
                    bool found = NavMesh.SamplePosition(Me.Position, out NavMeshHit hit, reach, NavMesh.AllAreas);
                    entry["walkable within " + reach.ToString(CultureInfo.InvariantCulture)] = found
                        ? new Map { ["at"] = hit.position, ["away"] = Flat(hit.position, Me.Position), ["way to the start"] = HasPath(hit.position, View.Level.Route[0].Position, out _) }
                        : (object)"none";
                }

                _noZombies = false;
                var spawned = new List<object>();
                for (int i = 0; i < 40 && spawned.Count < 6; i++)
                {
                    Vector3 wanted = place + Quaternion.Euler(0f, i * 47f, 0f) * Vector3.forward * (3f + i % 4);
                    wanted.y = 0f;
                    if (!NavMesh.SamplePosition(wanted, out NavMeshHit hit, 1f, NavMesh.AllAreas) || !HasPath(hit.position, View.Level.Route[0].Position, out _)) continue;
                    var request = new SpawnRequest { Kind = SpawnKind.Horde, Position = hit.position, Clue = Me.Position, HasClue = true, ChaseSpeed = 4.4f, Variant = 1 };
                    if (!sim.Context.Horde.TrySpawn(request, out _)) continue;
                    HasPath(hit.position, data.SurvivorGoals[0], out float way);
                    spawned.Add(new Map { ["at"] = hit.position, ["metres on foot"] = way, ["sees the player"] = sim.Context.World.HasLineOfSight(hit.position + Vector3.up * 1.6f, sim.Context.Eye(0)) });
                }
                entry["spawned"] = spawned;
                var seconds = new List<object>();
                entry["seconds"] = seconds;
                bool Hurt() => Me.Health < 100 || Me.Life != LifeState.Healthy;
                float began = View.Match.Elapsed;
                int from = _events.Count;
                for (int second = 1; second <= stay && !Hurt(); second++)
                {
                    yield return Advance(1f, Hurt, stepsPerFrame: 6);
                    var all = new List<(float Distance, string Text)>();
                    for (int slot = 0; slot < HordeData.Capacity; slot++)
                    {
                        if (!data.IsAlive(slot)) continue;
                        ZombieState z = data.States[slot];
                        ZombieMind m = data.Minds[slot];
                        float distance = Vector3.Distance(z.Position, Me.Position);
                        all.Add((distance, string.Format(CultureInfo.InvariantCulture, "{0} {1:0.0} m at ({2:0.0} {3:0.0} {4:0.0}){5}{6} region {7} lost {8:0.0} target {9}",
                            z.Mode, distance, z.Position.x, z.Position.y, z.Position.z, m.TargetSeen ? " sees" : "", m.HasAttackSlot ? " slot" : "", m.Region, m.LostTime, z.TargetSurvivorId)));
                    }
                    if (second <= 6 || second % 5 == 0) seconds.Add(second + " s, " + all.Count + " alive: " + string.Join(" | ", all.OrderBy(a => a.Distance).Take(4).Select(a => a.Text)));
                }
                entry["hurt"] = Hurt();
                entry["hurt after"] = View.Match.Elapsed - began;
                entry["attacks begun on the player"] = Count(GameplayEventType.ZombieAttack, from, e => e.TargetId == _me);
                entry["zombies removed"] = Count(GameplayEventType.ZombieRemoved, from);

                Runner.Paused = true;
                Session.Eyes.enabled = false;
                lamp.transform.position = Me.Position + new Vector3(0f, 4.5f, 0f);
                Transform body = _lens;
                Vector3 side = Quaternion.Euler(0f, Me.Yaw, 0f) * Vector3.back;
                LookFrom(Me.Position + new Vector3(0f, 6.5f, 0f) + side * 0.6f, Me.Position);
                yield return Shot(name + "-above", 0.8f);
                for (int turn = 0; turn < 4; turn++)
                {
                    LookFrom(Me.Position + Vector3.up * 1.6f, Me.Position + Vector3.up * 1.2f + Quaternion.Euler(0f, turn * 90f, 0f) * Vector3.forward);
                    yield return Shot(name + "-eyes-" + turn * 90, 0.5f);
                }
                Session.Eyes.enabled = true;
                Runner.Paused = false;
            }
            Check("fairness", "zombies hurt somebody standing at each of these places", results.Cast<Map>().All(r => (bool)r["hurt"]), results.Cast<Map>().Select(r => (object)new Map { ["place"] = r["place"], ["hurt"] = r["hurt"], ["after"] = r["hurt after"] }).ToList());
        }

        private static string Way(Transform thing)
        {
            string way = thing.name;
            for (Transform up = thing.parent; up != null && way.Length < 90; up = up.parent) way = up.name + "/" + way;
            return way;
        }
    }
}
