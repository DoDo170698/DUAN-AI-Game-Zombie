using System.Collections.Generic;
using System.Linq;
using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Qa
{
    public sealed partial class QaAgent
    {
        /// <summary>
        /// AC-20: which hunting zombie stood still, where and why. The rule is the one of the game's own MatchMonitor, which knows no
        /// special zombies: a mannequin that somebody looks at and a speaker that keeps its distance stand still because they should,
        /// so they are counted apart.
        /// </summary>
        private sealed class StillWatch
        {
            private const float StillDistance = 0.3f, CrowdRadius = 5f, Notable = 6f;

            private sealed class Stand
            {
                public float From, Seconds;
                public string Kind;
                public ZombieMode Mode;
                public Vector3 At, TargetAt;
                public int Target, Close, AroundTarget;
                public float ToTarget, Way = -1f, NextNote;
                /// <summary>What it wanted to do, once a second.</summary>
                public readonly List<object> Trace = new List<object>();
            }

            private readonly QaAgent _agent;
            private readonly MatchSimulation _sim;
            private readonly float[] _still;
            private readonly Vector3[] _anchor;
            private readonly ushort[] _generation;
            private readonly Stand[] _open;
            private readonly List<Stand> _stands = new List<Stand>();

            /// <summary>The longest time of a zombie that has no reason to stand, and of one that has.</summary>
            public float Longest { get; private set; }
            public float LongestOnPurpose { get; private set; }

            public StillWatch(QaAgent agent, MatchSimulation sim)
            {
                _agent = agent;
                _sim = sim;
                _still = new float[sim.Zombies.Capacity];
                _anchor = new Vector3[_still.Length];
                _generation = new ushort[_still.Length];
                _open = new Stand[_still.Length];
            }

            public void Step()
            {
                if (_sim.Match.Tick % 6 != 0) return;
                for (int slot = 0; slot < _still.Length; slot++)
                {
                    ref readonly ZombieState z = ref _sim.Zombies.Get(slot);
                    bool hunting = z.Mode == ZombieMode.Chase && z.TargetSurvivorId >= 0 && Vector3.Distance(z.Position, _sim.Survivor(z.TargetSurvivorId).Position) > CrowdRadius;
                    if (!hunting || z.Generation != _generation[slot] || Flat(z.Position, _anchor[slot]) > StillDistance)
                    {
                        _anchor[slot] = z.Position;
                        _generation[slot] = z.Generation;
                        _still[slot] = 0f;
                        _open[slot] = null;
                        continue;
                    }
                    _still[slot] += 6f * SimTime.TickSeconds;
                    string kind = KindOf(slot);
                    if (kind == "Mannequin" || kind == "Speaker") LongestOnPurpose = Mathf.Max(LongestOnPurpose, _still[slot]);
                    else Longest = Mathf.Max(Longest, _still[slot]);
                    if (_still[slot] < Notable) continue;
                    if (_open[slot] == null)
                    {
                        SurvivorState target = _sim.Survivor(z.TargetSurvivorId);
                        var stand = new Stand
                        {
                            From = _sim.Match.Elapsed - _still[slot], Kind = kind, Mode = z.Mode, At = z.Position, Target = z.TargetSurvivorId, TargetAt = target.Position,
                            ToTarget = Vector3.Distance(z.Position, target.Position)
                        };
                        for (int other = 0; other < _still.Length; other++)
                        {
                            ref readonly ZombieState o = ref _sim.Zombies.Get(other);
                            if (other == slot || o.Mode == ZombieMode.Inactive) continue;
                            if (Flat(o.Position, z.Position) < 1.2f) stand.Close++;
                            if (Flat(o.Position, target.Position) < CrowdRadius) stand.AroundTarget++;
                        }
                        if (_agent.HasPath(z.Position, target.Position, out float way)) stand.Way = way;
                        _open[slot] = stand;
                        _stands.Add(stand);
                    }
                    Stand now = _open[slot];
                    now.Seconds = _still[slot];
                    if (now.Trace.Count >= 12 || now.Seconds < now.NextNote) continue;
                    now.NextNote = now.Seconds + 1f;
                    now.Trace.Add(Thoughts(slot, now.Seconds));
                }
            }

            private object Thoughts(int slot, float seconds)
            {
                if (!(_sim.Context.Horde is ZombieHorde horde)) return "another horde";
                ref readonly ZombieMind mind = ref horde.Mind(slot);
                ref readonly ZombieState z = ref _sim.Zombies.Get(slot);
                Vector3 toAim = mind.LaneAim - z.Position;
                toAim.y = 0f;
                Vector3 moved = _sim.Context.Nav.MoveAlong(z.Position, toAim.normalized * 0.1f);
                return new Map
                {
                    ["after"] = seconds, ["at"] = z.Position, ["speed"] = z.Speed, ["yaw"] = z.Yaw, ["path"] = mind.HasPath ? mind.PathIndex + " of " + mind.PathCount : "none", ["waits for a path"] = mind.WaitingForPath,
                    ["path forced"] = mind.ForcePath, ["goal"] = mind.Goal, ["goal of the path"] = mind.PathGoal, ["heads for"] = mind.LaneAim, ["0.1 m towards it leads to"] = moved, ["stunned for"] = mind.StunLeft,
                    ["slowed for"] = mind.SlowLeft, ["stuck for"] = mind.StuckTime, ["lost for"] = mind.LostTime, ["target seen"] = mind.TargetSeen
                };
            }

            private string KindOf(int slot)
            {
#if QA_ROGUE
                int special = _sim.Specials.IndexOf(slot);
                if (special >= 0) return _sim.Specials.Get(special).Kind.ToString();
#endif
                return "ordinary";
            }

            public List<object> Report() => _stands.OrderByDescending(s => s.Seconds).Take(8).Select(s => (object)new Map
            {
                ["from"] = s.From, ["seconds"] = s.Seconds, ["kind"] = s.Kind, ["at"] = s.At, ["target"] = s.Target, ["targetAt"] = s.TargetAt, ["toTarget"] = s.ToTarget,
                ["way"] = s.Way, ["zombiesWithin1.2m"] = s.Close, ["zombiesAroundTheTarget"] = s.AroundTarget, ["trace"] = s.Trace
            }).ToList();
        }
    }
}
