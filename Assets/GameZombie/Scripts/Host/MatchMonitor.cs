using System;
using System.Collections.Generic;
using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Host
{
    [Serializable]
    public struct SpawnRecord
    {
        public float seconds;
        public string kind;
        public Vector3 position;
        /// <summary>To the nearest living survivor.</summary>
        public float nearest;
        /// <summary>Somebody had it in his picture when it appeared.</summary>
        public bool seen;
    }

    /// <summary>Numbers of one match that prove the rules held. Written as JSON by the automated runs.</summary>
    [Serializable]
    public sealed class MatchReport
    {
        public ulong seed;
        public string result, reason;
        public float seconds, holdoutSeconds;
        public int escaped, kills, spawned, removed, peakCycles, hordesStarted, hordesStartedInRest;
        public int maxAlive, capViolations, spawnsInSight, spawnsTooClose;
        public float nearestSpawn = float.MaxValue;
        public int botWarps, downs, revives, deaths, gatesOpened;
        public float longestBotDistance, longestBotBeyondLeashSeconds;
        /// <summary>A hunting zombie that stood still although it had a way to go. Waiting its turn in the crowd does not count.</summary>
        public float longestChaserStillSeconds;
        public int botGateOrRadioWithHuman;
        public float botShotsHitPercent;
        public List<string> phases = new List<string>();
        public List<SpawnRecord> spawns = new List<SpawnRecord>();
    }

    /// <summary>Watches one running match tick by tick. Reads only.</summary>
    public sealed class MatchMonitor : IDisposable
    {
        private const float StillDistance = 0.3f;
        private const float CrowdRadius = 5f;

        private readonly MatchRunner _runner;
        private readonly MatchSimulation _match;
        private readonly float[] _beyondLeash, _still;
        private readonly Vector3[] _stillAnchor;
        private readonly ushort[] _stillGeneration;
        /// <summary>The team as it stood before the step that runs.</summary>
        private readonly SurvivorState[] _before;

        public MatchReport Report { get; } = new MatchReport();

        /// <summary>Call right after StartMatch.</summary>
        public MatchMonitor(MatchRunner runner)
        {
            _runner = runner;
            _match = runner.Simulation;
            _beyondLeash = new float[_match.SurvivorCount];
            _still = new float[_match.Zombies.Capacity];
            _stillAnchor = new Vector3[_still.Length];
            _stillGeneration = new ushort[_still.Length];
            _before = new SurvivorState[_match.SurvivorCount];
            KeepTeam();
            Report.seed = _match.Match.Seed;
            Report.phases.Add("0 Opening");
            runner.GameplayEventRaised += OnEvent;
            runner.TickCompleted += OnTick;
        }

        public void Dispose()
        {
            _runner.GameplayEventRaised -= OnEvent;
            _runner.TickCompleted -= OnTick;
        }

        private void OnEvent(GameplayEvent e)
        {
            switch (e.Type)
            {
                case GameplayEventType.ZombieSpawned: AddSpawn(e); break;
                case GameplayEventType.ZombieRemoved: Report.removed++; break;
                case GameplayEventType.PacingChanged:
                    Report.phases.Add(Mathf.RoundToInt(_match.Match.Elapsed) + " " + (PacingPhase)e.Param);
                    if ((PacingPhase)e.Param == PacingPhase.Rest) Report.peakCycles++;
                    break;
                case GameplayEventType.HordeStarted:
                    Report.hordesStarted++;
                    if (_match.Pacing == PacingPhase.Rest) Report.hordesStartedInRest++;
                    break;
                case GameplayEventType.BotWarped: Report.botWarps++; break;
                case GameplayEventType.SurvivorDowned: Report.downs++; break;
                case GameplayEventType.SurvivorRevived: Report.revives++; break;
                case GameplayEventType.SurvivorDied: Report.deaths++; break;
                case GameplayEventType.GateOpened: Report.gatesOpened++; break;
                case GameplayEventType.GateActivated:
                case GameplayEventType.RescueCalled:
                    if (!_match.Survivor(e.ActorId).IsHuman && _match.Bots.Board.HumanId >= 0) Report.botGateOrRadioWithHuman++;
                    break;
                case GameplayEventType.MatchEnded:
                case GameplayEventType.StageEnded: Finish(); break;
            }
        }

        private void AddSpawn(in GameplayEvent e)
        {
            Report.spawned++;
            float nearest = float.MaxValue;
            bool warpedNow = false, seen = false;
            // Those who are there from the start are placed before the team makes its first step, all the others after it has moved.
            bool fromTheStart = (SpawnKind)e.Param == SpawnKind.Initial;
            for (int id = 0; id < _before.Length; id++)
            {
                SurvivorState survivor = fromTheStart ? _before[id] : _match.Survivor(id);
                if (survivor.Life == LifeState.Dead) continue;
                nearest = Mathf.Min(nearest, Vector3.Distance(survivor.Position, e.Position));
                seen |= VisibilityCheck.ShowsBody(survivor, _match.Config, _match.Context.World, e.Position);
            }
            foreach (GameplayEvent other in _match.Events) warpedNow |= other.Type == GameplayEventType.BotWarped;
            Report.nearestSpawn = Mathf.Min(Report.nearestSpawn, nearest);
            // A bot warped in the same tick, after the zombie was placed, says nothing about the spawn.
            if (!warpedNow)
            {
                if (nearest < _match.Config.Director.spawnMinDistance - 0.01f) Report.spawnsTooClose++;
                // Bầu Sô walks in from the street, for everybody to see.
                bool showman = _match.Boss.State.Act != BossAct.None && _match.Boss.State.Slot == e.TargetId;
                if (seen && !showman) Report.spawnsInSight++;
            }
            Report.spawns.Add(new SpawnRecord
            {
                seconds = _match.Match.Elapsed, kind = ((SpawnKind)e.Param).ToString(), position = e.Position, nearest = nearest, seen = seen
            });
        }

        private void KeepTeam()
        {
            for (int id = 0; id < _before.Length; id++) _before[id] = _match.Survivor(id);
        }

        private void OnTick()
        {
            if (_runner.Simulation != _match || _match.Match.Phase == MatchPhase.Ended) return;
            KeepTeam();
            Report.maxAlive = Mathf.Max(Report.maxAlive, _match.Zombies.AliveCount);
            if (_match.Zombies.AliveCount > _match.Config.Director.hardMaxAlive) Report.capViolations++;
            WatchBots();
            if (_match.Match.Tick % 6 == 0) WatchZombies(6 * SimTime.TickSeconds);
        }

        private void WatchBots()
        {
            int anchor = _match.Bots.Board.AnchorId;
            for (int id = 0; id < _beyondLeash.Length; id++)
            {
                ref readonly SurvivorState bot = ref _match.Survivor(id);
                bool counts = anchor >= 0 && id != anchor && !bot.IsHuman && bot.Life == LifeState.Healthy &&
                              bot.Action != HoldAction.Revive && _match.Bots.Board.ReviveTarget[id] < 0;
                float distance = counts ? HordeData.FlatDistance(bot.Position, _match.Survivor(anchor).Position) : 0f;
                Report.longestBotDistance = Mathf.Max(Report.longestBotDistance, distance);
                _beyondLeash[id] = distance > _match.Config.Bot.botLeashDistance ? _beyondLeash[id] + SimTime.TickSeconds : 0f;
                Report.longestBotBeyondLeashSeconds = Mathf.Max(Report.longestBotBeyondLeashSeconds, _beyondLeash[id]);
            }
        }

        private void WatchZombies(float seconds)
        {
            for (int slot = 0; slot < _still.Length; slot++)
            {
                ref readonly ZombieState zombie = ref _match.Zombies.Get(slot);
                bool hunting = zombie.Mode == ZombieMode.Chase && zombie.TargetSurvivorId >= 0 &&
                               Vector3.Distance(zombie.Position, _match.Survivor(zombie.TargetSurvivorId).Position) > CrowdRadius;
                if (!hunting || zombie.Generation != _stillGeneration[slot] ||
                    HordeData.FlatDistance(zombie.Position, _stillAnchor[slot]) > StillDistance)
                {
                    _stillAnchor[slot] = zombie.Position;
                    _stillGeneration[slot] = zombie.Generation;
                    _still[slot] = 0f;
                    continue;
                }
                _still[slot] += seconds;
                Report.longestChaserStillSeconds = Mathf.Max(Report.longestChaserStillSeconds, _still[slot]);
            }
        }

        /// <summary>Also for a match that is cut off; the result then stays None.</summary>
        public void Finish()
        {
            ref readonly MatchState match = ref _match.Match;
            Report.result = match.Result.ToString();
            Report.reason = match.Reason.ToString();
            Report.seconds = match.Elapsed;
            Report.holdoutSeconds = match.HoldoutSeconds;
            Report.escaped = match.EscapedCount;
            Report.kills = match.ZombiesKilled;
            int fired = 0, hit = 0;
            for (int id = 0; id < _match.SurvivorCount; id++)
            {
                if (_match.Survivor(id).IsHuman) continue;
                fired += _match.Survivor(id).Stats.ShotsFired;
                hit += _match.Survivor(id).Stats.ShotsHit;
            }
            Report.botShotsHitPercent = fired > 0 ? 100f * hit / fired : 0f;
        }
    }
}
