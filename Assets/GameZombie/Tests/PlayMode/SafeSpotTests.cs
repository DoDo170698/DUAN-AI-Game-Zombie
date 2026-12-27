using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GameZombie.Client;
using GameZombie.Host;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace GameZombie.Tests
{
    /// <summary>
    /// Nobody is safe from zombies on a cupboard, behind a stall or between parked motorbikes. Finds every place beside the
    /// walkable ground that a body gets to by walking, jumping, falling and crouching, and lets zombies loose on it.
    /// </summary>
    public class SafeSpotTests
    {
        private const float Cell = 0.25f;
        /// <summary>A jump of 0.8 m and the step offset, which the character controller also grants in the air. Measured.</summary>
        private const float Climb = 1.15f;
        /// <summary>Cells that one jump bridges, and how far from the ground a chain of jumps is followed.</summary>
        private const int Leap = 8, Depth = 16;
        /// <summary>The search goes this much higher than a zombie strikes: a player who gets up there is safe, and that fails as well.</summary>
        private const float AboveBlows = 1f;
        /// <summary>Closer to the ground than this a zombie simply walks up.</summary>
        private const float BesideGround = 0.5f;
        /// <summary>Places that are tried lie this far apart, closer together where the nearest ground is no place to strike from.</summary>
        private const float Apart = 1.6f, ApartOdd = 0.8f;
        private const float Patience = 15f;
        private const int ZombiesEach = 5;

        private sealed class Stand
        {
            public Vector3 Feet;
            public int X, Z;
            public bool Low, Ground, Reached;
            /// <summary>To the nearest walkable point. Odd: that is far below, too far away or behind something.</summary>
            public float FromGround;
            public bool Odd;
        }

        private sealed class StandingBrain : ISurvivorBrain
        {
            public SurvivorCommand Command;
            public bool IsHuman => true;
            public void OnAttached(int survivorId) { }
            public void OnDetached() { }
            public SurvivorCommand Think(in BrainContext ctx) => Command;
        }

        private readonly StandingBrain[] _brains = new StandingBrain[MatchSimulation.TeamSize];
        private readonly HashSet<int> _hurt = new HashSet<int>();
        private readonly Vector3[] _corners = new Vector3[64];
        private readonly Collider[] _touching = new Collider[1];
        private MatchRunner _runner;
        private LevelDefinition _level;
        private SurvivorConfig _body;
        private List<Stand>[,] _grid;
        private float _highest;

        private MatchSimulation Sim => _runner.Simulation;

        [UnityTest, Timeout(180000)]
        public IEnumerator ZombiesHurtWhoeverStandsBesideTheWalkableGround()
        {
            yield return Load();
            List<Stand> places = Reachable();
            Settle(places);
            places.RemoveAll(p => p.FromGround < BesideGround && !p.Odd);
            List<Stand> left = Spread(places);
            Assert.Greater(left.Count, 20, "The search finds furniture to climb.");

            var safe = new List<string>();
            while (left.Count > 0)
            {
                List<Stand> batch = FarApart(left);
                left.RemoveAll(batch.Contains);
                foreach (int unhurt in Attack(batch))
                    safe.Add(string.Format("({0:0.0}; {1:0.0}; {2:0.0}), {3:0.0} m from the ground{4}", batch[unhurt].Feet.x, batch[unhurt].Feet.y, batch[unhurt].Feet.z,
                        batch[unhurt].FromGround, batch[unhurt].Low ? ", crouched" : ""));
                yield return null;
            }
            Assert.IsEmpty(safe, "Zombies leave a survivor alone at:\n" + string.Join("\n", safe));
        }

        private IEnumerator Load()
        {
            // Between Awake and Start, so the session never starts its own match.
            void RemoveSession(Scene scene, LoadSceneMode mode) => Object.DestroyImmediate(Object.FindAnyObjectByType<MatchSession>());
            SceneManager.sceneLoaded += RemoveSession;
            SceneManager.LoadScene("Level_M1");
            yield return null;
            SceneManager.sceneLoaded -= RemoveSession;

            _runner = Object.FindAnyObjectByType<MatchRunner>();
            _level = Object.FindAnyObjectByType<LevelDefinition>();
            _level.ZombieSpawns = new ZombieSpawnPoint[0];
            _runner.Paused = true;
            _runner.GameplayEventRaised += e =>
            {
                if (e.Type == GameplayEventType.SurvivorDamaged) _hurt.Add(e.TargetId);
            };
            _runner.StartMatch(new MatchSetup { Seed = 7, HumanPrimary = WeaponId.Rifle });
            for (int i = 0; i < _brains.Length; i++) _runner.SetBrain(i, _brains[i] = new StandingBrain());
            _body = Sim.Config.Survivor;
            _highest = Sim.Config.Tech.attackMaxHeightDelta + AboveBlows;
            for (int i = 0; i < Sim.Context.Gates.Length; i++)
            {
                Sim.Context.Gates[i].Mode = GateMode.Open;
                Sim.Context.Gates[i].Progress = 1f;
                Sim.Context.GateWorld.Apply(Sim.Context.Gates[i]);
            }
            // Until then the ground still has no holes where the obstacles stand.
            while (!_runner.Prepared) yield return null;
            _runner.StepTicks(1);
            yield return null;
        }

        // The search ------------------------------------------------------------------------------

        /// <summary>Places beside the walkable ground in the order in which a body gets to them.</summary>
        private List<Stand> Reachable()
        {
            Bounds level = UnityEngine.AI.NavMesh.CalculateTriangulation().vertices.Aggregate(new Bounds(_level.Route[0].Position, Vector3.zero), (all, corner) =>
            {
                all.Encapsulate(corner);
                return all;
            });
            level.Expand(2f);
            int wide = Mathf.CeilToInt(level.size.x / Cell), deep = Mathf.CeilToInt(level.size.z / Cell);
            _grid = new List<Stand>[wide, deep];
            List<Stand> ground = Ground(level.min, wide, deep);
            var beside = new List<Stand>();
            foreach ((int x, int z) in Near(ground))
            {
                List<Stand> rests = Rests(level.min + new Vector3(x * Cell, -level.min.y, z * Cell), x, z);
                // At the edge of the ground a body also rests on the rim of what stands beside it.
                List<Stand> here = _grid[x, z] ??= new List<Stand>();
                if (here.Count > 0) rests.RemoveAll(s => s.Feet.y < here[0].Feet.y + BesideGround);
                here.AddRange(rests);
                beside.AddRange(rests);
            }

            (int X, int Z)[] steps = (from x in Enumerable.Range(-Leap, 2 * Leap + 1) from z in Enumerable.Range(-Leap, 2 * Leap + 1)
                where x * x + z * z <= Leap * Leap orderby x * x + z * z select (x, z)).ToArray();
            IEnumerable<Stand> Around(Stand s) => steps.Select(d => (X: s.X + d.X, Z: s.Z + d.Z))
                .Where(c => c.X >= 0 && c.Z >= 0 && c.X < wide && c.Z < deep && _grid[c.X, c.Z] != null).SelectMany(c => _grid[c.X, c.Z]);

            var reached = new List<Stand>();
            foreach (Stand s in beside)
                if (Around(s).Any(from => from.Ground && CanGo(from.Feet, s.Feet))) reached.Add(s);
            foreach (Stand s in reached) s.Reached = true;
            for (int i = 0; i < reached.Count; i++)
                foreach (Stand s in Around(reached[i]))
                {
                    if (s.Reached || !CanGo(reached[i].Feet, s.Feet)) continue;
                    s.Reached = true;
                    reached.Add(s);
                }
            return reached;
        }

        /// <summary>Everywhere a zombie of the route walks.</summary>
        private List<Stand> Ground(Vector3 corner, int wide, int deep)
        {
            for (int x = 0; x < wide; x++)
            for (int z = 0; z < deep; z++)
            {
                var place = new Vector3(corner.x + x * Cell, 0f, corner.z + z * Cell);
                if (Sim.Context.Nav.TrySample(place, 0.5f, out Vector3 near) && HordeData.FlatDistance(place, near) < 0.15f)
                    _grid[x, z] = new List<Stand> { new Stand { Feet = new Vector3(place.x, near.y, place.z), X = x, Z = z, Ground = true } };
            }

            var ground = new List<Stand>();
            foreach (Stand first in _grid.Cast<List<Stand>>().Where(s => s != null).Select(s => s[0]).ToList())
            {
                if (first.Reached) continue;
                first.Reached = true;
                var piece = new List<Stand> { first };
                for (int i = 0; i < piece.Count; i++)
                    foreach ((int x, int z) in Beside(piece[i].X, piece[i].Z))
                    {
                        if (_grid[x, z] == null || _grid[x, z][0].Reached) continue;
                        _grid[x, z][0].Reached = true;
                        piece.Add(_grid[x, z][0]);
                    }
                // Cells side by side lie on the same piece of ground, so one way decides for all of it.
                if (Sim.Context.Nav.TrySample(first.Feet, 0.5f, out Vector3 start) && Connected(start)) ground.AddRange(piece);
                else foreach (Stand s in piece) _grid[s.X, s.Z] = null;
            }
            return ground;
        }

        private bool Connected(Vector3 point) =>
            Sim.Context.Nav.TryPath(point, _level.RegionAnchors[0], _corners, out _, out bool complete) && complete;

        private IEnumerable<(int X, int Z)> Beside(int x, int z)
        {
            if (x > 0) yield return (x - 1, z);
            if (z > 0) yield return (x, z - 1);
            if (x < _grid.GetLength(0) - 1) yield return (x + 1, z);
            if (z < _grid.GetLength(1) - 1) yield return (x, z + 1);
        }

        /// <summary>The edge of the walkable ground and the cells without it that are within reach of a few jumps.</summary>
        private IEnumerable<(int X, int Z)> Near(List<Stand> ground)
        {
            var seen = new HashSet<(int X, int Z)>(ground.Select(s => (s.X, s.Z)));
            List<(int X, int Z)> ring = ground.Select(s => (s.X, s.Z)).Where(c => Beside(c.X, c.Z).Any(n => !seen.Contains(n))).ToList();
            for (int i = 0; i <= Depth; i++)
            {
                foreach ((int X, int Z) cell in ring) yield return cell;
                ring = ring.SelectMany(c => Beside(c.X, c.Z)).Where(seen.Add).ToList();
            }
        }

        /// <summary>Everywhere in a column where the body comes to rest, also wedged between two things.</summary>
        private List<Stand> Rests(Vector3 column, int x, int z)
        {
            var found = new List<Stand>();
            for (float y = _highest; y > -0.1f;)
            {
                var feet = new Vector3(column.x, y, column.z);
                if (!Fits(feet, _body.crouchCapsuleHeight))
                {
                    y -= 0.15f;
                    continue;
                }
                if (!Sweep(feet, Vector3.down * (y + 0.5f), out RaycastHit floor)) break;
                feet.y -= floor.distance;
                if (floor.normal.y > 0.2f) found.Add(new Stand { Feet = feet, X = x, Z = z, Low = !Fits(feet + Vector3.up * 0.02f, _body.capsuleHeight) });
                y = feet.y - 0.25f;
            }
            return found;
        }

        private bool Fits(Vector3 feet, float height) => Physics.OverlapCapsuleNonAlloc(feet + Vector3.up * (_body.capsuleRadius + 0.02f),
            feet + Vector3.up * (height - _body.capsuleRadius), _body.capsuleRadius, _touching, GameLayers.WorldMask, QueryTriggerInteraction.Ignore) == 0;

        private bool Sweep(Vector3 feet, Vector3 way, out RaycastHit hit) => Physics.CapsuleCast(feet + Vector3.up * _body.capsuleRadius,
            feet + Vector3.up * (_body.crouchCapsuleHeight - _body.capsuleRadius), _body.capsuleRadius, way.normalized, out hit, way.magnitude, GameLayers.WorldMask, QueryTriggerInteraction.Ignore);

        /// <summary>Up, across and down again.</summary>
        private bool CanGo(Vector3 from, Vector3 to)
        {
            if (to.y - from.y > Climb) return false;
            var above = new Vector3(from.x, Mathf.Max(from.y, to.y) + 0.08f, from.z);
            var over = new Vector3(to.x, above.y, to.z);
            return Fits(above, _body.crouchCapsuleHeight) && Fits(over, _body.crouchCapsuleHeight) && !Sweep(above, over - above, out _) &&
                   !Sweep(from + Vector3.up * 0.03f, Vector3.up * (above.y - from.y), out _) && !Sweep(over, Vector3.down * (over.y - to.y - 0.05f), out _);
        }

        /// <summary>The real body slides from an edge to where it stays.</summary>
        private void Settle(List<Stand> places)
        {
            var body = new GameObject("Body") { layer = GameLayers.Survivor }.AddComponent<CharacterMotor>();
            body.Configure(_body);
            foreach (Stand place in places)
            {
                body.Teleport(_level.Route[0].Position);
                body.TrySetCrouched(place.Low);
                body.Teleport(place.Feet + Vector3.up * 0.05f);
                for (int i = 0; i < 20; i++) body.Move(Vector3.down * 0.05f);
                place.Feet = body.Position;
                place.FromGround = Sim.Context.Nav.TrySample(place.Feet, 4f, out Vector3 ground) ? HordeData.FlatDistance(place.Feet, ground) : 9f;
                Vector3 mouth = ground + Vector3.up * 1.35f, eyes = place.Feet + Vector3.up * (place.Low ? _body.crouchEyeHeight : _body.eyeHeight);
                place.Odd = place.FromGround > Sim.Config.Zombie.attackStartRange || place.Feet.y - ground.y > 1f || Physics.Linecast(mouth, eyes, GameLayers.WorldMask);
            }
            Object.DestroyImmediate(body.gameObject);
        }

        /// <summary>One for all places close to it, the hardest to reach first.</summary>
        private static List<Stand> Spread(List<Stand> places)
        {
            var picked = new List<Stand>();
            foreach (Stand place in places.OrderByDescending(p => p.Odd).ThenByDescending(p => p.FromGround).ThenByDescending(p => p.Feet.y))
                if (picked.All(p => Vector3.Distance(p.Feet, place.Feet) > (place.Odd ? ApartOdd : Apart))) picked.Add(place);
            return picked;
        }

        /// <summary>One for each survivor, too far apart for the zombies of one to go for another.</summary>
        private List<Stand> FarApart(List<Stand> places)
        {
            var picked = new List<Stand>();
            foreach (Stand place in places)
                if (picked.Count < _brains.Length && picked.All(p => Vector3.Distance(p.Feet, place.Feet) > 14f)) picked.Add(place);
            return picked;
        }

        // The attack ------------------------------------------------------------------------------

        /// <summary>One survivor per place, all at once. Returns the ones that were never hurt.</summary>
        private IEnumerable<int> Attack(List<Stand> places)
        {
            Stop();
            for (int id = 0; id < _brains.Length; id++)
            {
                _brains[id].Command = new SurvivorCommand { Buttons = id < places.Count && places[id].Low ? CommandButtons.Crouch : CommandButtons.None };
                Put(id, _level.SurvivorSpawns[id].Position);
            }
            _runner.StepTicks(2);
            for (int id = 0; id < places.Count; id++) Put(id, places[id].Feet + Vector3.up * 0.02f);
            _runner.StepTicks(SimTime.TicksPerSecond / 2);
            for (int id = 0; id < places.Count; id++) Assert.Less(Vector3.Distance(Sim.Survivor(id).Position, places[id].Feet), 0.5f, "Stays at " + places[id].Feet);

            for (int id = 0; id < places.Count; id++)
            {
                int alive = 0;
                for (int i = 0; i < 48 && alive < ZombiesEach; i++)
                {
                    Vector3 wanted = places[id].Feet + Quaternion.Euler(0f, i * 47f, 0f) * Vector3.forward * (3f + i % 5);
                    wanted.y = 0f;
                    if (!Sim.Context.Nav.TrySample(wanted, 1f, out Vector3 start) || !Connected(start)) continue;
                    var request = new SpawnRequest { Kind = SpawnKind.Horde, Position = start, Clue = places[id].Feet, HasClue = true, ChaseSpeed = 4.4f, Variant = 1 };
                    if (Sim.Context.Horde.TrySpawn(request, out _)) alive++;
                }
            }

            _hurt.Clear();
            for (float time = 0f; time < Patience && _hurt.Count(id => id < places.Count) < places.Count; time += 0.25f)
            {
                _runner.StepTicks(SimTime.TicksPerSecond / 4);
                for (int id = 0; id < _brains.Length; id++) Sim.Context.Survivors[id].Health = _body.maxHealth;
            }
            return Enumerable.Range(0, places.Count).Where(id => !_hurt.Contains(id)).ToList();
        }

        private void Stop()
        {
            for (int slot = 0; slot < Sim.Zombies.Capacity; slot++)
                if (Sim.Zombies.Get(slot).Mode != ZombieMode.Inactive) Sim.Context.Horde.Despawn(new ZombieHandle((ushort)slot, Sim.Zombies.Get(slot).Generation));
        }

        private void Put(int id, Vector3 position)
        {
            Sim.Context.Motors[id].Teleport(position);
            ref SurvivorState s = ref Sim.Context.Survivors[id];
            s.Position = s.PrevPosition = position;
            s.Velocity = Vector3.zero;
        }
    }
}
