using System;
using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Net
{
    /// <summary>
    /// The course of a stage as small integers. Which stage it is and where the roads lead is not in here: the client knew
    /// that before it loaded the level.
    /// </summary>
    internal static class RunQuantizer
    {
        public static void Fill(IMatchView view, WorldLayout layout, uint tick, int[] target)
        {
            ref readonly RunViewState run = ref view.Run.State;
            int at = layout.RunAt;
            if (run.StageCount == 0)
            {
                Array.Clear(target, at, WorldLayout.Run.Count);
                return;
            }
            target[at + RunField.Door] = run.DoorProgress >= 1f ? 1 : 0;
            target[at + RunField.Outside] = run.Outside & 63;
            target[at + RunField.Road] = run.Road & 3;
            target[at + RunField.Votes] = run.Votes & 0xFFF;
            target[at + RunField.VoteEnd] = Quantize.EndTick(run.VoteLeft, tick);
            target[at + RunField.SafeEnd] = Quantize.EndTick(run.SafeLeft, tick);
        }

        /// <summary>A vote is a road: 1 or 2.</summary>
        public static bool IsValid(int[] values, WorldLayout layout)
        {
            int votes = values[layout.RunAt + RunField.Votes];
            return (votes & votes >> 1 & 0x555) == 0 && values[layout.RunAt + RunField.Road] <= 2;
        }
    }

    /// <summary>The run as the client shows it.</summary>
    internal sealed class RemoteRun : IRunView
    {
        private readonly StagePlan _offerA, _offerB;
        private RunViewState _state = NoRun.Instance.State;

        public RemoteRun(RunStage stage, RunConfig config)
        {
            if (!stage.Exists) return;
            _state.Stage = stage.Stage;
            _state.StageCount = (byte)config.stages.Count;
            _state.Seed = stage.Seed;
            _state.Plan = stage.Plan(config);
            if (stage.Stage + 1 < config.stages.Count) (_offerA, _offerB) = RunPlanner.Offer(stage.Seed, stage.Stage + 1, stage.Choices, config);
        }

        public ref readonly RunViewState State => ref _state;

        public void Show(int[] values, WorldLayout layout, uint tick)
        {
            if (_state.StageCount == 0) return;
            int at = layout.RunAt, vote = values[at + RunField.VoteEnd], safe = values[at + RunField.SafeEnd];
            _state.DoorProgress = values[at + RunField.Door];
            _state.Outside = (byte)values[at + RunField.Outside];
            _state.Road = (byte)values[at + RunField.Road];
            _state.Votes = (ushort)values[at + RunField.Votes];
            _state.VoteLeft = vote == 0 ? -1f : Quantize.SecondsLeft(vote, tick);
            _state.SafeLeft = safe == 0 ? -1f : Quantize.SecondsLeft(safe, tick);
            bool safeRoom = values[MatchField.Phase] == (int)MatchPhase.SafeRoom || values[MatchField.Result] == (int)MatchResult.StageCleared;
            (_state.OfferA, _state.OfferB) = safeRoom ? (_offerA, _offerB) : default;
        }
    }
}
