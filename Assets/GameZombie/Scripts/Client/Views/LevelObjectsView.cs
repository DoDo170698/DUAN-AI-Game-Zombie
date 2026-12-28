using GameZombie.Host;
using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>Shows which pickups are left, the lamps of the gate switches, and the rescue zone once it was called.</summary>
    public sealed class LevelObjectsView : MonoBehaviour
    {
        [SerializeField] private MatchRunner _runner;
        [Tooltip("In the order of the level's pickups.")]
        [SerializeField] private GameObject[] _pickups;
        [Tooltip("The boxes of a jammed road, in the order of the level definition.")]
        [SerializeField] private GameObject[] _jamBoxes = new GameObject[0];
        [Tooltip("In the order of the level's gates.")]
        [SerializeField] private GameObject[] _closedLamps, _openLamps;
        [SerializeField] private GameObject _rescueZone;

        private void LateUpdate()
        {
            IMatchView view = _runner.View;
            if (view == null) return;
            for (int i = 0; i < _pickups.Length; i++) Set(_pickups[i], view.Pickup(i).Available && view.Pickup(i).Kind != PickupKind.Gun && view.Pickup(i).Kind != PickupKind.Gear);
            for (int i = 0; i < _jamBoxes.Length; i++) Set(_jamBoxes[i], i < view.Level.JamBoxes && view.Pickup(_pickups.Length + i).Available);
            for (int i = 0; i < _closedLamps.Length; i++)
            {
                Set(_closedLamps[i], view.Gate(i).Mode == GateMode.Closed);
                Set(_openLamps[i], view.Gate(i).Mode != GateMode.Closed);
            }
            if (_rescueZone == null) return;
            // A level that is used as a stage has its safe room there.
            Set(_rescueZone, RunRules.LeadsToSafeRoom(view) ? RunRules.DoorIsOpen(view) : view.Match.Phase == MatchPhase.Holdout || view.Match.Phase == MatchPhase.Boarding);
        }

        private static void Set(GameObject target, bool active)
        {
            if (target.activeSelf != active) target.SetActive(active);
        }
    }
}
