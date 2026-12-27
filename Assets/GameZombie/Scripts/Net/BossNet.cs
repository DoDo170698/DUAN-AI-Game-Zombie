using System;
using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Net
{
    /// <summary>The boss, its circles and the marks of the players as small integers.</summary>
    internal static class BossQuantizer
    {
        public const int MostSpeakerHealth = (1 << 11) - 1;
        private const int DirectionBits = 8;

        public static void Fill(IMatchView view, WorldLayout layout, uint tick, int[] target)
        {
            if (layout.HasBoss) FillBoss(view.Boss.State, tick, target, layout.BossAt);
            for (int id = 0; id < layout.Circles; id++)
            {
                CircleState circle = id < view.Boss.CircleCount ? view.Boss.Circle(id) : default;
                target[layout.CircleAt(id) + CircleField.Mode] = (int)circle.Mode;
                target[layout.CircleAt(id) + CircleField.End] = Quantize.EndTick(circle.Left, tick);
            }
            for (int id = 0; id < layout.Survivors; id++) FillMark(view.Marks.Of(id), tick, target, layout.MarkAt(id));
        }

        /// <summary>Without a boss everything is zero, like an empty place for a zombie.</summary>
        private static void FillBoss(in BossState boss, uint tick, int[] target, int at)
        {
            if (boss.Act == BossAct.None)
            {
                Array.Clear(target, at, WorldLayout.Boss.Count);
                return;
            }
            target[at + BossField.Act] = (int)boss.Act;
            target[at + BossField.Stage] = boss.Stage & 3;
            target[at + BossField.Slot] = boss.Slot & 255;
            target[at + BossField.ActEnd] = Quantize.EndTick(boss.ActLeft, tick);
            target[at + BossField.ChorusEnd] = Quantize.EndTick(boss.ChorusLeft, tick);
            target[at + BossField.Hint] = Mathf.Clamp(boss.HintCircle, -1, WorldLayout.MostCircles - 1) + 1;
            target[at + BossField.Wave] = Quantize.Angle(Mathf.Atan2(boss.WaveDirection.x, boss.WaveDirection.z) * Mathf.Rad2Deg, DirectionBits);
            target[at + BossField.Speaker] = Mathf.Clamp(boss.SpeakerHealth, 0, MostSpeakerHealth);
            target[at + BossField.Louder] = Mathf.Clamp(boss.LouderId, -1, 6) + 1;
        }

        private static void FillMark(in MarkState mark, uint tick, int[] target, int at)
        {
            Array.Clear(target, at, WorldLayout.Mark.Count);
            if (mark.Kind == MarkKind.None) return;
            target[at + MarkField.Kind] = (int)mark.Kind;
            target[at + MarkField.Called] = mark.Called ? 1 : 0;
            target[at + MarkField.End] = Quantize.EndTick(mark.Left, tick);
            if (mark.Kind == MarkKind.Place)
            {
                target[at + MarkField.X] = Quantize.Xz(mark.Position.x);
                target[at + MarkField.Y] = Quantize.Y(mark.Position.y);
                target[at + MarkField.Z] = Quantize.Xz(mark.Position.z);
                return;
            }
            // The client knows where these are.
            target[at + MarkField.Slot] = mark.Slot & 255;
            target[at + MarkField.Generation] = mark.Kind == MarkKind.Zombie ? mark.Generation : 0;
        }

        /// <summary>Whoever shows the match uses these numbers to look something up.</summary>
        public static bool IsValid(int[] values, WorldLayout layout)
        {
            bool valid = true;
            if (layout.HasBoss)
            {
                int at = layout.BossAt;
                valid = values[at + BossField.Act] <= (int)BossAct.Dying && values[at + BossField.Slot] < layout.Zombies &&
                        (values[at + BossField.Act] == 0 || values[at + BossField.Stage] > 0) &&
                        values[at + BossField.Louder] <= layout.Survivors && values[at + BossField.Hint] <= layout.Circles;
            }
            for (int id = 0; id < layout.Survivors; id++)
            {
                int at = layout.MarkAt(id), slot = values[at + MarkField.Slot];
                var kind = (MarkKind)values[at + MarkField.Kind];
                valid &= kind != MarkKind.Zombie || slot < layout.Zombies;
                valid &= kind != MarkKind.Pickup || slot < layout.Pickups;
            }
            return valid;
        }

        public static BossState Read(int[] values, WorldLayout layout, uint tick)
        {
            int at = layout.BossAt;
            if (values[at + BossField.Act] == 0) return NoBoss.Instance.State;
            float angle = Quantize.Angle(values[at + BossField.Wave], DirectionBits) * Mathf.Deg2Rad;
            return new BossState
            {
                Act = (BossAct)values[at + BossField.Act], Stage = (byte)values[at + BossField.Stage], Slot = (ushort)values[at + BossField.Slot],
                SpeakerHealth = values[at + BossField.Speaker], ActLeft = Quantize.SecondsLeft(values[at + BossField.ActEnd], tick),
                ChorusLeft = Quantize.SecondsLeft(values[at + BossField.ChorusEnd], tick), LouderId = values[at + BossField.Louder] - 1,
                HintCircle = values[at + BossField.Hint] - 1, WaveDirection = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle))
            };
        }
    }

    /// <summary>The boss as the client shows it.</summary>
    internal sealed class RemoteBoss : IBossView
    {
        private readonly CircleState[] _circles;
        private BossState _state = NoBoss.Instance.State;

        public RemoteBoss(int circles) => _circles = new CircleState[circles];

        public ref readonly BossState State => ref _state;
        public int CircleCount => _circles.Length;
        public ref readonly CircleState Circle(int id) => ref _circles[id];

        /// <param name="newest">
        /// The last state that arrived. The picture is a tenth of a second behind it, and that is a lot of the time somebody
        /// has to get out of a wave, so its warning does not wait. It still ends when the picture gets there.
        /// </param>
        public void Show(int[] values, int[] newest, WorldLayout layout, uint tick)
        {
            if (layout.HasBoss)
            {
                _state = BossQuantizer.Read(values, layout, tick);
                BossState ahead = BossQuantizer.Read(newest, layout, tick);
                if (_state.Act != BossAct.None && ahead.Act == BossAct.WaveWindup)
                    (_state.Act, _state.ActLeft, _state.WaveDirection) = (ahead.Act, ahead.ActLeft, ahead.WaveDirection);
            }
            for (int id = 0; id < _circles.Length; id++)
            {
                int at = layout.CircleAt(id);
                _circles[id] = new CircleState { Mode = (CircleMode)values[at + CircleField.Mode], Left = Quantize.SecondsLeft(values[at + CircleField.End], tick) };
            }
        }
    }

    /// <summary>The marks as the client shows them.</summary>
    internal sealed class RemoteMarks : IMarkView
    {
        private readonly MarkState[] _marks;

        public RemoteMarks(int survivors) => _marks = new MarkState[survivors];

        public ref readonly MarkState Of(int survivorId) => ref _marks[survivorId];

        /// <param name="zombies">Already at the same step, and so are the pickups.</param>
        public void Show(int[] values, WorldLayout layout, uint tick, ZombieState[] zombies, PickupState[] pickups)
        {
            for (int id = 0; id < _marks.Length; id++)
            {
                int at = layout.MarkAt(id), slot = values[at + MarkField.Slot];
                var mark = new MarkState
                {
                    Kind = (MarkKind)values[at + MarkField.Kind], Called = values[at + MarkField.Called] != 0, Slot = (ushort)slot,
                    Generation = (ushort)values[at + MarkField.Generation], Left = Quantize.SecondsLeft(values[at + MarkField.End], tick)
                };
                if (mark.Kind == MarkKind.Place)
                    mark.Position = new Vector3(Quantize.Xz(values[at + MarkField.X]), Quantize.Y(values[at + MarkField.Y]), Quantize.Xz(values[at + MarkField.Z]));
                else if (mark.Kind == MarkKind.Pickup) mark.Position = pickups[slot].Position;
                // A packet without room for that zombie: the mark waits for it.
                else if (mark.Kind == MarkKind.Zombie && (zombies[slot].Mode == ZombieMode.Inactive || zombies[slot].Generation != mark.Generation)) mark = default;
                else if (mark.Kind == MarkKind.Zombie) mark.Position = zombies[slot].Position;
                _marks[id] = mark;
            }
        }
    }
}
