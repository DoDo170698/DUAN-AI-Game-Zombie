using System;
using GameZombie.Host;
using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>
    /// Gives the level the looks its seed asks for: the shop mannequins that are not alive, the lockers, and what zombies
    /// dropped, and the light rings when there is a boss. The runner itself switches the obstacles. Everything is off in the
    /// saved scene, so a match without the roguelite rules is played in the plain level. Every machine works the same layout out by itself (<see cref="MatchLayout"/>).
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class LevelLayoutView : MonoBehaviour
    {
        [SerializeField] private MatchRunner _runner;
        [Tooltip("In the order of the level definition.")]
        [SerializeField] private GameObject[] _statues = new GameObject[0];
        [SerializeField] private CabinetView[] _cabinets = new CabinetView[0];
        [Tooltip("One for each thing that can lie around after a zombie dropped it.")]
        [SerializeField] private GameObject[] _drops = new GameObject[0];

        [Tooltip("Guns that lie about: two places, each with one model for every WeaponId in their order.")]
        [SerializeField] private GameObject[] _guns = new GameObject[0];

        [Tooltip("The light rings of the last fight, with their switches.")]
        [SerializeField] private GameObject _arena;

        private IMatchView _shown;

        /// <summary>Before the match runs its first steps in this frame.</summary>
        private void Update() => Follow();

        private void LateUpdate()
        {
            Follow();
            IMatchView view = _shown;
            if (view == null || !view.Config.Roguelite.enabled) return;
            for (int id = 0; id < _cabinets.Length; id++)
                _cabinets[id].Show(view.Gate(view.Level.Cabinets[id].GateId).Mode, (view.Cards.Team.OpenedCabinets & (1 << id)) != 0, Time.deltaTime);
            ShowDrops(view);
            ShowGuns(view);
        }

        private void Follow()
        {
            IMatchView view = _runner.View;
            if (ReferenceEquals(view, _shown)) return;
            _shown = view;
            // Between two matches nothing moves: the end screen still looks at the level.
            if (view != null) Apply(MatchLayout.Of(view), view.Config);
        }

        private void Apply(MatchLayout layout, MatchConfig config)
        {
            bool roguelite = config.Roguelite.enabled;
            if (_arena != null) _arena.SetActive(roguelite && config.Boss.enabled);
            for (int i = 0; i < _statues.Length; i++) _statues[i].SetActive(roguelite && Array.IndexOf(layout.LiveMannequins, (byte)i) < 0);
            foreach (CabinetView cabinet in _cabinets)
            {
                cabinet.ResetState();
                cabinet.gameObject.SetActive(roguelite);
            }
            foreach (GameObject drop in _drops) drop.SetActive(false);
            foreach (GameObject gun in _guns) gun.SetActive(false);
        }

        internal const int GunPlaces = 2;

        private void ShowGuns(IMatchView view)
        {
            int kinds = _guns.Length / GunPlaces;
            for (int id = 0, place = 0; id < view.PickupCount && place < GunPlaces; id++)
            {
                ref readonly PickupState pickup = ref view.Pickup(id);
                if (pickup.Kind != PickupKind.Gun) continue;
                for (int kind = 0; kind < kinds; kind++)
                {
                    GameObject gun = _guns[place * kinds + kind];
                    bool here = pickup.Available && kind == (int)pickup.Gun.Id;
                    if (gun.activeSelf == here) continue;
                    // On its side, and the same way round on every machine.
                    if (here) gun.transform.SetPositionAndRotation(pickup.Position + Vector3.up * 0.03f, Quaternion.Euler(0f, id * 67f, 90f));
                    gun.SetActive(here);
                }
                place++;
            }
        }

        private void ShowDrops(IMatchView view)
        {
            int drop = 0;
            for (int id = 0; id < view.PickupCount && drop < _drops.Length; id++)
            {
                ref readonly PickupState pickup = ref view.Pickup(id);
                if (pickup.Kind != PickupKind.AmmoHalf) continue;
                GameObject shown = _drops[drop++];
                if (pickup.Available && !shown.activeSelf) shown.transform.position = pickup.Position;
                if (shown.activeSelf != pickup.Available) shown.SetActive(pickup.Available);
            }
        }
    }
}
