#if QA_BEHIND
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Qa
{
    /// <summary>
    /// Zombies a team ran past (.tmp/handoff/corner.md, part 2): what is neither dead nor hunting when the breaker is thrown or the
    /// rescue is called comes to the stand first, 24 every 20 seconds, and the stand lasts so much longer. The numbers are written
    /// here on purpose.
    /// </summary>
    internal sealed partial class RogueRules
    {
        private const int AWave = 24;
        private const float EveryWave = 20f;
        private static readonly int[] OnTheWay = { 220, 200, 210, 70 };
        private const int OnTheWayAlone = 100;

        private static int WavesOf(int left) => Mathf.Max(0, left) / AWave;

        /// <summary>The waves that come from now on: when, and how many.</summary>
        private List<(float at, int size)> WavesFor(float seconds, Func<bool> stop, out float opened)
        {
            uint from = _s.Sim.Match.Tick;
            var waves = new List<(float, int)>();
            int read = 0;
            float door = -1f;
            _s.Run(seconds, () =>
            {
                for (; read < _s.Log.Count; read++)
                {
                    GameplayEvent e = _s.Log[read];
                    if (e.Type == GameplayEventType.HordeStarted) waves.Add(((_s.Sim.Match.Tick - from) / 60f, e.Amount));
                    else if (e.Type == GameplayEventType.SafeDoorOpened) door = (_s.Sim.Match.Tick - from) / 60f;
                }
                return stop != null && stop();
            });
            opened = door;
            return waves;
        }

        private IEnumerator RanPast()
        {
            _s.Debts = true;
            var bad = new List<string>();
            var fine = new List<string>();
            var numbers = new List<string>();
            try
            {
                yield return _s.Begin(Setup(520));
                DirectorConfig director = _s.Sim.Config.Director;
                if (director.leftBehindWave != AWave || !Close(director.leftBehindWaveSeconds, EveryWave)) numbers.Add(Say("a wave of", director.leftBehindWave, "every", director.leftBehindWaveSeconds));
                for (int i = 0; i < 4; i++) if (Trip.stages[i].wayZombies != OnTheWay[i]) numbers.Add(Say("stage", i + 1, Trip.stages[i].wayZombies, "instead of", OnTheWay[i]));
                if (_s.Sim.Config.Boss.wayZombies != OnTheWayAlone) numbers.Add(Say("a match on its own", _s.Sim.Config.Boss.wayZombies, "instead of", OnTheWayAlone));
                _s.Check("LB numbers", "so many zombies are to be fought on every way, and they come back in waves of 24 every 20 s", numbers.Count == 0, numbers.Count > 0 ? string.Join("; ", numbers) : (object)string.Join("/", OnTheWay));
                RunConfig config = Trip;
                for (int stage = 0; stage < 3; stage++)
                {
                    (ulong run, int choices) = stage == 0 ? (3UL, 0) : With(stage, RouteMark.Familiar, config);
                    foreach (int left in new[] { OnTheWay[stage], 47, 24, 23, 0, -30 })
                    {
                        yield return _s.Begin(StageOf(run, stage, choices, true));
                        _s.Calm();
                        _s.Sim.Context.Match.ZombiesKilled = OnTheWay[stage] - left;
                        int told = LeftBehind.Waves(_s.View);
                        Breaker();
                        int wanted = WavesOf(left);
                        float own = config.holds[stage].seconds, whole = own + wanted * EveryWave;
                        MatchState match = _s.View.Match;
                        GameplayEvent began = _s.Log.Last(e => e.Type == GameplayEventType.StageHoldStarted);
                        List<(float at, int size)> waves = WavesFor(whole + 3f, null, out float opened);
                        float scale = _s.Sim.Config.Roguelite.spawnMultiplier;
                        var due = Enumerable.Range(0, wanted).Select(i => (at: i * EveryWave, size: AWave * scale)).Concat(config.holds[stage].waves.Select(w => (at: wanted * EveryWave + w.at, size: w.size * scale))).ToArray();
                        bool right = told == wanted && began.Amount == wanted && Close(match.HoldoutSeconds, whole, 0.05f) && Close(opened, whole, 0.4f) && waves.Count == due.Length;
                        for (int i = 0; right && i < due.Length; i++) right &= Close(waves[i].at, due[i].at, 1.6f) && Close(waves[i].size, due[i].size, 1.1f);
                        (right ? fine : bad).Add(Say("stage", stage + 1, "left", left + ":", "waves", began.Amount, "of", wanted, "said before", told, "stand", match.HoldoutSeconds, "door after", opened, "|", string.Join(", ", waves.Select(w => w.at.ToString("0.0") + " s/" + w.size))));
                    }
                }
                _s.Check("LB stand", "what was left behind comes first, 24 every 20 s, then the waves of the stand itself, and the door opens so much later; less than 24 are forgiven", bad.Count == 0, string.Join("\n          ", bad.Count > 0 ? bad : fine));

                // Whoever hunts the team is at the stand anyway.
                yield return _s.Begin(StageOf(3, 0, 0, true));
                _s.Calm();
                _s.Sim.Context.Match.ZombiesKilled = OnTheWay[0] - 30;
                int before = LeftBehind.Waves(_s.View);
                for (int i = 0; i < 8; i++) _s.Zombie(_s.At(6f + i * 0.6f), _s.Yaw + 180f, SpecialKind.None, SpawnKind.Group, _s.At(0f));
                _s.Ticks(2);
                int after = LeftBehind.Waves(_s.View);
                _s.Check("LB stand", "zombies that are already on their way to the team are not counted twice", before == 1 && after == 0, Say("30 left: waves", before, "with 8 of them hunting:", after));
            }
            finally
            {
                _s.Debts = false;
            }
        }

        private IEnumerator RanPastHim()
        {
            _s.Debts = true;
            var bad = new List<string>();
            var fine = new List<string>();
            try
            {
                foreach (int left in new[] { OnTheWayAlone, 50, 23, 0 })
                {
                    yield return AtTheRadio(new MatchSetup { Seed = 241, HumanPrimary = WeaponId.Rifle, Debug = new DebugOptions { Invulnerable = true } });
                    _s.Sim.Context.Match.ZombiesKilled = OnTheWayAlone - left;
                    CallHim();
                    int wanted = WavesOf(left);
                    MatchState match = _s.View.Match;
                    GameplayEvent called = _s.Log.Last(e => e.Type == GameplayEventType.RescueCalled);
                    float later = wanted * EveryWave;
                    List<(float at, int size)> waves = WavesFor(later + Set.arrivalDelaySeconds + 5f, () => _s.Count(GameplayEventType.BossArrived) > 0, out _);
                    GameplayEvent arrived = _s.Log.FirstOrDefault(e => e.Type == GameplayEventType.BossArrived);
                    float came = arrived.Tick > 0 ? (arrived.Tick - called.Tick) / 60f : -1f;
                    _s.Ticks(2);
                    float clock = _s.View.Match.PhaseTimeLeft;
                    bool right = called.Amount == wanted && Close(match.HoldoutSeconds, later, 0.05f) && Close(came, later + Set.arrivalDelaySeconds, 0.2f) && waves.Count == wanted && clock <= 0f && _s.View.Match.Phase == MatchPhase.Holdout;
                    float scale = _s.Sim.Config.Roguelite.spawnMultiplier;
                    for (int i = 0; right && i < wanted; i++) right &= Close(waves[i].at, i * EveryWave, 1.6f) && Close(waves[i].size, AWave * scale, 1.1f);
                    (right ? fine : bad).Add(Say("left", left + ":", "waves", called.Amount, "of", wanted, "clock", match.HoldoutSeconds, "he comes after", came, "clock then", clock, "|", string.Join(", ", waves.Select(w => w.at.ToString("0.0") + " s/" + w.size))));
                }
                _s.Check("LB boss", "in a match on its own they come before Bầu Sô, who waits for them, and with him there is no clock", bad.Count == 0, string.Join("\n          ", bad.Count > 0 ? bad : fine));
            }
            finally
            {
                _s.Debts = false;
            }
        }

        /// <summary>A medkit used behind the shut door costs nothing.</summary>
        private IEnumerator ShelfOfTheRoom()
        {
            yield return _s.Begin(StageOf(31, 0));
            _s.Calm();
            for (int id = 0; id < 6; id++) _s.S(id).Medkits = 1;
            DoorOpens();
            AllIn();
            _s.S(0).Health = 40;
            CloseDoor();
            int had = _s.S(0).Medkits, had1 = _s.S(1).Medkits;
            _s.S(0).Health = 40;
            _s.S(1).Medkits = had1 + 1;
            _s.Release(0);
            _s.Order(0, CommandButtons.UseMedkit);
            float healed = _s.Until(() => _s.Count(GameplayEventType.Healed) > 0, 8f);
            _s.Release(0);
            int left = _s.S(0).Medkits, health = _s.S(0).Health;
            for (int id = 0; id < 6; id++) TakeCards(id);
            _s.Run(0.5f);
            Vote(0, 0);
            _s.Until(() => _s.Sim.Match.Phase == MatchPhase.Ended, 5f);
            for (int id = 0; id < 6 && Next == null; id++) TakeCards(id);
            RunCarry carry = Next;
            _s.Check("LB shelf", "whoever bandages himself in the safe room leaves it with as many medkits as he brought, and nobody loses one",
                healed > 0f && left == had - 1 && health > 40 && carry != null && carry.Team[0].Medkits == had && carry.Team[1].Medkits == had1 + 1,
                Say("brought", had, "after the bandage", left, "health", health, "leaves with", carry == null ? "nothing, the stage is not over" : (object)carry.Team[0].Medkits, "another one has", carry == null ? "-" : (object)carry.Team[1].Medkits, "of", had1 + 1));
        }
    }
}
#endif
