#if QA_NEXT
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GameZombie.Client;
using GameZombie.Sim;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GameZombie.Qa
{
    /// <summary>What the bots look at, which is the first thing players notice about them.</summary>
    public sealed partial class QaAgent
    {
        /// <summary>
        /// A bot that stands and looks at a wall. The same measure as the bench of the seat that made them: slower than 0.3 m/s, nothing in
        /// its hands to do, and straight ahead of its eyes something nearer than 2.5 m. The safe room, which is small, does not count.
        /// </summary>
        private sealed class GazeWatch
        {
            private const int Every = 6;
            private const float Near = 2.5f, Notable = 1f;
            private readonly MatchSimulation _sim;
            private readonly float[] _stare = new float[6];
            private readonly List<(float Seconds, Map What)> _stares = new List<(float, Map)>();
            private float _standing, _atWall;

            public GazeWatch(MatchSimulation sim) => _sim = sim;

            public void Step()
            {
                MatchPhase phase = _sim.Match.Phase;
                if (_sim.Match.Tick % Every != 0 || phase == MatchPhase.Preparing || phase == MatchPhase.Ended || phase == MatchPhase.SafeRoom) return;
                float step = Every * SimTime.TickSeconds;
                for (int id = 0; id < _sim.SurvivorCount; id++)
                {
                    SurvivorState s = _sim.Survivor(id);
                    if (s.IsHuman || s.Life != LifeState.Healthy || s.Action != HoldAction.None || new Vector2(s.Velocity.x, s.Velocity.z).magnitude >= 0.3f)
                    {
                        End(id);
                        continue;
                    }
                    _standing += step;
                    if (!_sim.Context.World.Raycast(SurvivorGeometry.EyePosition(s, _sim.Config.Survivor), Quaternion.Euler(0f, s.Yaw, 0f) * Vector3.forward, Near, out _))
                    {
                        End(id);
                        continue;
                    }
                    _atWall += step;
                    _stare[id] += step;
                }
            }

            private void End(int id)
            {
                if (_stare[id] > Notable)
                {
                    SurvivorState s = _sim.Survivor(id);
                    _stares.Add((_stare[id], new Map { ["bot"] = id, ["seconds"] = _stare[id], ["until"] = _sim.Match.Elapsed, ["at"] = s.Position, ["yaw"] = s.Yaw, ["phase"] = _sim.Match.Phase }));
                }
                _stare[id] = 0f;
            }

            public float Longest => _stares.Count == 0 ? 0f : _stares.Max(s => s.Seconds);

            public Map Report()
            {
                for (int id = 0; id < _stare.Length; id++) End(id);
                return new Map
                {
                    ["standing seconds"] = _standing, ["% of it at a wall"] = _standing > 0f ? 100f * _atWall / _standing : 0f, ["longer than a second"] = _stares.Count, ["longest"] = Longest,
                    ["worst"] = _stares.OrderByDescending(s => s.Seconds).Take(6).Select(s => (object)s.What).ToList()
                };
            }
        }

        /// <summary>
        /// The player stands still in the narrowest street of every stage for half a minute, looks at his bots, and then twelve zombies
        /// come: do the five find a place from which they can shoot?
        /// </summary>
        private IEnumerator WaitingInTheAlley()
        {
            yield return Until(() => Shell != null && !Shell.IsLoading, LoadTimeout, "the game");
            for (int stage = 0; stage < Stages - 1; stage++)
            {
                yield return PlayStage(RunShortcut.To(5, stage, WeaponId.Rifle, Shell.Config, RunVariant.Usual), 1, quietBots: false, noZombies: true, safe: true);
                string name = SceneManager.GetActiveScene().name;
                int mask = GateMask();
                Vector3 alley = Vector3.zero;
                float narrow = float.MaxValue, along = 0f;
                foreach (RouteNode node in View.Level.Route.Skip(1))
                {
                    if (!HasPath(View.Level.SurvivorSpawns[0].Position, node.Position, out float way) || way < 15f || !UnityEngine.AI.NavMesh.SamplePosition(node.Position, out UnityEngine.AI.NavMeshHit on, 1f, mask)) continue;
                    for (int yaw = 0; yaw < 180; yaw += 15)
                    {
                        float wide = Free(on.position, yaw, 12f, mask) + Free(on.position, yaw + 180f, 12f, mask);
                        if (wide < 2f || wide >= narrow) continue;
                        (narrow, alley, along) = (wide, on.position, yaw + 90f);
                    }
                }
                Put(0, alley);
                for (int id = 1; id < 6; id++)
                {
                    Vector3 beside = alley + Quaternion.Euler(0f, id * 72f, 0f) * Vector3.forward * 0.8f;
                    Put(id, UnityEngine.AI.NavMesh.SamplePosition(beside, out UnityEngine.AI.NavMeshHit at, 1.5f, mask) ? at.position : alley);
                }
                yield return Face(along);
                yield return Seconds(5f);

                var gaze = new GazeWatch(Sim);
                Runner.TickCompleted += gaze.Step;
                for (int i = 0; i < 6; i++)
                {
                    // A hand on the mouse, or the game takes him for somebody who has left.
                    yield return Face(along + (i % 2 == 0 ? 0f : 180f) + i);
                    yield return Seconds(4.6f);
                    yield return Shot("waiting-" + name + "-" + i, 0f);
                }
                Runner.TickCompleted -= gaze.Step;
                Map report = gaze.Report();
                report["street"] = new Map { ["at"] = alley, ["metres wide"] = narrow };
                Check("bots look", name + ": while the player waits in a narrow street no bot looks at a wall for more than two seconds", gaze.Longest <= 2f, report);

                int from = _events.Count;
                float met = Now;
                Sim.Context.Debug.Invulnerable = true;
                var comers = new List<ZombieHandle>();
                foreach (RouteNode node in View.Level.Route)
                {
                    if (comers.Count > 0 || !HasPath(alley, node.Position, out float way) || way < 18f || way > 45f) continue;
                    for (int i = 0; i < 12; i++) comers.Add(NewZombie(node.Position + Quaternion.Euler(0f, i * 30f, 0f) * Vector3.forward * (0.6f + i % 3 * 0.5f), 0f, i, alley));
                }
                yield return Until(() => comers.All(z => !Alive(z)) || Now - met > 40f, 60f, "the twelve to be gone");
                var shots = Enumerable.Range(1, 5).ToDictionary(id => id, id => Count(GameplayEventType.ShotFired, from, e => e.ActorId == id));
                Check("bots look", name + ": when twelve zombies come, at least four of the five bots shoot at them", comers.Count > 0 && shots.Values.Count(n => n > 0) >= 4,
                    new Map { ["zombies"] = comers.Count, ["left"] = comers.Count(Alive), ["seconds"] = Now - met, ["shots of each bot"] = shots.Values.ToList() });
                yield return Shot("waiting-" + name + "-after", 0f);
            }
        }
    }
}
#endif
