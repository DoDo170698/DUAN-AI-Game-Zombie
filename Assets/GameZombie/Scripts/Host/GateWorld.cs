using System;
using System.Collections.Generic;
using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Host
{
    /// <summary>The only place that changes the physical side of a gate, so blocker, panel and NavMesh always agree. A gate that opens by
    /// itself lifts all of them step by step: the edge somebody sees is the edge that holds them back. The door of a safe room is open or
    /// shut for everybody at once, whatever the frame rate, and only its picture slides after that.</summary>
    internal sealed class GateWorld : IGateWorld
    {
        /// <summary>NavMesh area of gate 0; gate 1 has the next one. ProjectSetup names them.</summary>
        internal const int FirstGateArea = 3;

        /// <summary>For a whole height. A gate that opens by itself is much slower.</summary>
        internal const float SlideSeconds = 0.5f;

        private readonly NavMeshQuery _nav;
        private readonly Transform[] _panels;
        private readonly Collider[] _blockers;
        private readonly Collider[][] _solids;
        private readonly Vector3[] _closedPositions;
        private readonly GateDef[] _gates;
        private readonly float[] _targets, _shown;

        /// <param name="gates">Where they stand in this match. A stage moves its first one to the place its seed chose.</param>
        public GateWorld(LevelDefinition level, IReadOnlyList<GateDef> gates, NavMeshQuery nav)
        {
            int count = gates.Count;
            if (level.GatePanels.Length != count || level.GateBlockers.Length != count)
                throw new InvalidOperationException("Every gate needs one panel and one blocker.");
            _nav = nav;
            _panels = (Transform[])level.GatePanels.Clone();
            _blockers = (Collider[])level.GateBlockers.Clone();
            _solids = Array.ConvertAll(_panels, panel => panel.GetComponentsInChildren<Collider>());
            _closedPositions = new Vector3[count];
            _gates = new GateDef[count];
            _targets = new float[count];
            _shown = new float[count];
            for (int i = 0; i < count; i++)
            {
                // From the definition, not from the transform: the panel may still be up after an earlier match.
                _closedPositions[i] = gates[i].Center;
                _blockers[i].transform.position = gates[i].Center;
                _gates[i] = gates[i];
                _nav.AreaMask &= ~AreaBit(i);
            }
            Begin();
        }

        /// <summary>For a new match in the same place: its first state is there at once.</summary>
        public void Begin() => Array.Fill(_shown, -1f);

        public void Apply(in GateState gate)
        {
            bool open = gate.Mode == GateMode.Open;
            _targets[gate.Id] = gate.Progress;
            if (_shown[gate.Id] < 0f || gate.Mode == GateMode.Opening) Show(gate.Id, gate.Progress);
            _blockers[gate.Id].transform.position = Lifted(gate.Id, gate.Progress);
            _blockers[gate.Id].enabled = !open;
            foreach (Collider solid in _solids[gate.Id]) solid.enabled = !open;
            if (GateRules.LetsWalk(_gates[gate.Id], gate)) _nav.AreaMask |= AreaBit(gate.Id);
            else _nav.AreaMask &= ~AreaBit(gate.Id);
            Physics.SyncTransforms();
        }

        /// <summary>Once a frame.</summary>
        public void Slide(float seconds)
        {
            for (int i = 0; i < _panels.Length; i++)
                if (_shown[i] >= 0f && _shown[i] != _targets[i]) Show(i, Mathf.MoveTowards(_shown[i], _targets[i], seconds / SlideSeconds));
        }

        private void Show(int id, float progress)
        {
            _shown[id] = progress;
            _panels[id].position = Lifted(id, progress);
        }

        private Vector3 Lifted(int id, float progress) => _closedPositions[id] + Vector3.up * (_gates[id].Size.y * progress);

        private static int AreaBit(int gateId) => 1 << (FirstGateArea + gateId);
    }
}
