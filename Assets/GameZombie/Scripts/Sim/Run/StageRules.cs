using System;
using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>The numbers of a match that is a stage of a run (04-game-design.md of the roguelite run, sections 1.3, 1.5 and 8.1).</summary>
    internal sealed class StageRules
    {
        private readonly RunConfig _config;
        private readonly StageNumbers _numbers;

        public StageRules(RunCarry before, RunConfig config)
        {
            if (before.Stage >= config.stages.Count) throw new ArgumentException("The run has no stage " + before.Stage + ".", nameof(before));
            _config = config;
            _numbers = config.stages[before.Stage];
            Before = before;
            Plan = RunPlanner.Stage(before.RunSeed, before.Stage, before.Choices, config);
            Hold = before.Stage < config.holds.Count ? config.holds[before.Stage] : null;
        }

        /// <summary>What the team came with.</summary>
        public RunCarry Before { get; }
        public ulong RunSeed => Before.RunSeed;
        public StagePlan Plan { get; }
        /// <summary>Null in the last stage, which ends with the rescue.</summary>
        public StageHold Hold { get; }
        public int MaxAlive => _numbers.maxAlive;
        public int SpecialsAlive => _numbers.specialsAlive;
        public int ExtraRerolls => Plan.Mark == RouteMark.Crowded ? _config.crowdedRerolls : 0;
        public int RareTeamTurns => Plan.Mark == RouteMark.Blackout ? 1 : 0;
        public float HordeScale => Plan.Mark == RouteMark.Crowded ? _config.crowdedHordeScale : Plan.Mark == RouteMark.Quiet ? _config.quietHordeScale : 1f;
        public float NoiseScale => Plan.Mark == RouteMark.Quiet ? _config.quietNoiseScale : 1f;

        /// <summary>How many of the usual number of zombies come to a team in this area.</summary>
        /// <param name="region">0 before the first gate.</param>
        public float CrowdIn(int region) => (region == 0 ? Plan.First : Plan.Second) == RoutePiece.P07 ? _config.houseCrowdScale : 1f;

        /// <summary>For every noise, whoever makes it.</summary>
        public float RainNoiseScale => Plan.Mark == RouteMark.Rain ? _config.rainNoiseScale : 1f;

        /// <summary>The place on the difficulty curve of the director.</summary>
        public float CurveSeconds(float elapsed) => 60f * _numbers.startMinute + _numbers.minuteRate * elapsed;

        /// <summary>A level made for a match of its own, with the stand and the room of a stage around its rescue zone.</summary>
        public static LevelData WithImprovisedExit(LevelData level, RescueConfig config)
        {
            Vector3 center = level.RescueZoneCenter;
            float width = 2f * config.rescueZoneRadius;
            LevelData stage = level.Copy();
            stage.Exit = new StageExit
            {
                Breaker = level.RadioPosition, Door = center + Vector3.up, GateId = -1,
                Room = new Bounds(center + Vector3.up * (0.5f * config.rescueZoneHeight - 0.25f), new Vector3(width, config.rescueZoneHeight + 0.5f, width)),
                RoadA = center + new Vector3(-1.5f, 1f, 2f), RoadB = center + new Vector3(1.5f, 1f, 2f)
            };
            var route = new RouteNode[level.Route.Count + 1];
            for (int i = 0; i < level.Route.Count; i++)
            {
                route[i] = level.Route[i];
                if (route[i].Interact == InteractKind.CallRescue) route[i].Interact = InteractKind.HoldBreaker;
            }
            route[level.Route.Count] = new RouteNode { Position = center };
            stage.Route = route;
            return stage;
        }
    }
}
