#if QA_RUN
using System;
using System.Collections.Generic;
using GameZombie.Sim;

namespace GameZombie.Qa
{
    /// <summary>
    /// One stage of a run in numbers: those of every match (<see cref="RogueStats"/>), and what only a stage has: what the team brought,
    /// breaker, door, who came back, which road it took. The same lines from a copy of the build and from the bench; tools/qa/trips.py reads them.
    /// </summary>
    internal sealed class TripStats
    {
        private readonly MatchSimulation _sim;
        private readonly RogueStats _stats;
        private readonly StagePlan _plan;
        private readonly int _number;
        private readonly List<object> _roads = new List<object>(), _lost = new List<object>();
        private float _health, _reserve, _breaker = -1f, _open = -1f, _shut = -1f;
        private int _medkits, _cards, _returned, _leftOutside, _most, _down, _debt;

        public TripStats(MatchSimulation sim)
        {
            _sim = sim;
            _plan = sim.Run.State.Plan;
            _number = sim.Run.State.Stage + 1;
            _stats = new RogueStats(sim);
            for (int id = 0; id < RogueStage.Team; id++)
            {
                SurvivorState s = sim.Survivor(id);
                _health += s.Health / (float)RogueStage.Team;
                _medkits += s.Medkits;
                int room = sim.Config.Weapons[(int)s.Primary.Id].reserveMax;
                // A blade has no bag of rounds: count it as full, or the share of the team would not be a number.
                _reserve += 100f / RogueStage.Team * (room > 0 ? s.Primary.Reserve / (float)room : 1f);
                for (uint c = sim.Cards.Hand(id).Owned; c != 0u; c &= c - 1u) _cards++;
            }
        }

        /// <summary>After every step.</summary>
        public void Step()
        {
            _stats.Step();
            _most = Math.Max(_most, _sim.Context.Horde.AliveCount - _sim.Context.Horde.UndisturbedCount);
            foreach (GameplayEvent e in _sim.Events)
                switch (e.Type)
                {
                    case GameplayEventType.StageHoldStarted: _breaker = _sim.Match.Elapsed; _debt = e.Amount; break;
                    // Since build 5.1 both say how many waves come for the zombies the team ran past.
                    case GameplayEventType.RescueCalled: _debt = e.Amount; break;
                    case GameplayEventType.SafeDoorOpened: _open = _sim.Match.Elapsed; break;
                    case GameplayEventType.SafeDoorClosed: _shut = _sim.Match.Elapsed; break;
                    case GameplayEventType.RouteChosen: _roads.Add(e.Param); break;
                    case GameplayEventType.SurvivorReturned:
                        _returned++;
                        // On the ground a step ago, so the door was closed on him.
                        if ((_down & 1 << e.ActorId) != 0) _leftOutside++;
                        _lost.Add(((CardId)e.Param).ToString());
                        break;
                }
            _down = 0;
            for (int id = 0; id < RogueStage.Team; id++) if (_sim.Survivor(id).Life == LifeState.Downed) _down |= 1 << id;
        }

        public Map Finish()
        {
            Map row = _stats.Finish();
            row["stage"] = _number;
            row["pieces"] = _plan.First + "-" + _plan.Second;
            row["mark"] = _plan.Mark.ToString();
            row["doors"] = _plan.Doors;
            row["breaker"] = _breaker;
            row["doorOpen"] = _open;
            row["doorShut"] = _shut;
            row["returned"] = _returned;
            row["leftOutside"] = _leftOutside;
            row["cardsLost"] = _lost;
            row["roads"] = _roads;
            row["startHealth"] = _health;
            row["startMedkits"] = _medkits;
            row["startReserve"] = _reserve;
            row["startCards"] = _cards;
            row["mostHunting"] = _most;
            row["debt"] = _debt;
            return row;
        }

        /// <summary>The line of a whole run.</summary>
        public static Map Whole(ulong seed, string result, float seconds, List<object> stages) =>
            new Map { ["seed"] = seed, ["result"] = result, ["seconds"] = seconds, ["stages"] = stages };
    }
}
#endif
