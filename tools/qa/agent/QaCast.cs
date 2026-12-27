using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GameZombie.Client;
using GameZombie.Host;
using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Qa
{
    /// <summary>
    /// Pictures of everything that has a body: the loading picture, things to pick up, teammates and zombies, from close by and
    /// in every state. A person judges them; only what a machine can tell is checked (AC-38).
    /// </summary>
    public sealed partial class QaAgent
    {
        private Transform _lens;

        private IEnumerator Cast()
        {
            yield return Until(() => Shell != null && !Shell.IsLoading, LoadTimeout, "the game");
            MatchSession old = Session;
            LoadLevel();
            yield return Seconds(0.3f);
            yield return Shot("loading", 0f);
            yield return NewSession(old);
            yield return Adopt(1, quietBots: true, noZombies: true);
            HideHud();
            _lens = Session.Eyes.transform;
            Session.Eyes.enabled = false;
            _lens.GetComponent<Camera>().fieldOfView = 55f;
            foreach (WeaponViewModel gun in FindObjectsByType<WeaponViewModel>()) foreach (Renderer part in gun.GetComponentsInChildren<Renderer>()) part.enabled = false;
            for (int id = 0; id < 6; id++) SendAway(id);
            // The bus yard is wide and lit from several sides.
            FindRoom(View.Level.Route[Mathf.Max(0, View.Level.Route.Count - 2)].Position, 10f, 14f, out _room, out _roomYaw);
            _here["stage"] = _room;
            OwnModels();
            yield return Things();
            yield return Teammates();
            yield return Crowd();
            yield return Attackers();
            yield return Deaths();
        }

        private void SendAway(int id)
        {
            Restore(id);
            _orders[id] = new SurvivorCommand { SelectWeapon = WeaponSlot.Primary };
            Obey(id);
            Put(id, View.Level.SurvivorSpawns[id].Position);
        }

        private void LookFrom(Vector3 eye, Vector3 target)
        {
            _lens.position = eye;
            _lens.LookAt(target);
        }

        private static Vector3 Facing(float yaw) => Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;

        /// <summary>Boxes and capsules that stand for a model not made yet have the meshes of Unity.</summary>
        private void OwnModels()
        {
            var plain = new List<object>();
            var models = new List<string>();
            void Look(string what, GameObject thing)
            {
                foreach (Renderer part in thing.GetComponentsInChildren<Renderer>(true))
                {
                    if (part is ParticleSystemRenderer) continue;
                    Mesh mesh = part is SkinnedMeshRenderer skin ? skin.sharedMesh : part.TryGetComponent(out MeshFilter filter) ? filter.sharedMesh : null;
                    if (mesh == null) continue;
                    if (IsPrimitive(mesh.name)) plain.Add(what + ": " + mesh.name);
                    else if (!models.Contains(what + ": " + mesh.name)) models.Add(what + ": " + mesh.name);
                }
            }

            var pickups = (GameObject[])Inside(FindAnyObjectByType<LevelObjectsView>(), "_pickups");
            for (int i = 0; i < pickups.Length; i++) Look(View.Pickup(i).Kind.ToString(), pickups[i]);
            SurvivorView[] people = FindObjectsByType<SurvivorView>();
            foreach (SurvivorView person in people) Look("survivor " + person.SurvivorId, person.gameObject);
            _here["models"] = models;
            Check("AC-38", "people, medkits and ammo boxes have models of their own", plain.Count == 0 && people.Length == 6 && models.Count > 0, plain.Distinct().Take(20).ToList());
        }

        // Things ----------------------------------------------------------------------------------

        private IEnumerator Things()
        {
            foreach (PickupKind kind in new[] { PickupKind.Medkit, PickupKind.AmmoBox })
            {
                int taken = 0;
                for (int i = 0; i < View.PickupCount && taken < 2; i++)
                {
                    if (View.Pickup(i).Kind != kind || !View.Pickup(i).Available) continue;
                    taken++;
                    Vector3 item = View.Pickup(i).Position + Vector3.up * 0.15f;
                    foreach (float distance in new[] { 1.3f, 3f, 6f, 12f })
                    {
                        if (!SeeFrom(item, distance, out Vector3 eye)) continue;
                        LookFrom(eye, item);
                        yield return Shot("thing-" + kind + "-" + taken + "-" + Mathf.RoundToInt(distance) + "m", 0.3f);
                    }
                }
            }
        }

        private bool SeeFrom(Vector3 point, float distance, out Vector3 eye)
        {
            int mask = GateMask();
            for (int step = 0; step < 24; step++)
            {
                Vector3 wanted = point + Quaternion.Euler(0f, step * 15f, 0f) * Vector3.back * distance;
                wanted.y = 0f;
                eye = wanted + Vector3.up * 1.65f;
                if (UnityEngine.AI.NavMesh.SamplePosition(wanted, out _, 0.3f, mask) && !Physics.Linecast(eye, point, GameLayers.WorldMask)) return true;
            }
            eye = point;
            return false;
        }

        // Teammates -------------------------------------------------------------------------------

        private void Place(int id, Vector3 feet, float yaw)
        {
            Restore(id);
            _orders[id] = new SurvivorCommand { Yaw = yaw, SelectWeapon = WeaponSlot.Primary };
            Put(id, feet);
        }

        private IEnumerator Teammates()
        {
            for (int id = 1; id < 6; id++) Place(id, Ahead(3.4f, (id - 3) * 1.15f), _roomYaw + 180f);
            LookFrom(Ahead(0f) + Vector3.up * 1.6f, Ahead(3.4f) + Vector3.up * 1f);
            yield return Shot("mates", 1f);
            for (int id = 1; id < 6; id++)
            {
                Vector3 head = View.Survivor(id).Position + Vector3.up * 1.6f;
                LookFrom(head + Facing(_roomYaw + 180f) * 1f, head);
                yield return Shot("mate-" + id + "-face", 0.2f);
            }
            for (int id = 2; id < 6; id++) SendAway(id);

            // One of them in every state, seen from the side.
            float side = _roomYaw + 90f;
            foreach ((string Name, CommandButtons Buttons, float Wait, int Pictures) act in new[]
            {
                ("stand", CommandButtons.None, 0.8f, 1), ("aim", CommandButtons.Aim, 0.6f, 1), ("fire", CommandButtons.Fire, 0.05f, 4), ("reload", CommandButtons.Reload, 0.5f, 3),
                ("crouch", CommandButtons.Crouch, 0.6f, 1), ("medkit", CommandButtons.UseMedkit, 0.7f, 2), ("shove", CommandButtons.Shove, 0.06f, 3), ("jump", CommandButtons.Jump, 0.15f, 2)
            })
            {
                Place(1, Ahead(2.6f), side);
                if (act.Name == "medkit") Sim.Context.Survivors[1].Health = 40;
                if (act.Name == "reload") Sim.Context.Survivors[1].Primary.Magazine = 0;
                LookFrom(Ahead(0f) + Vector3.up * 1.4f, Ahead(2.6f) + Vector3.up * 0.95f);
                yield return Seconds(0.5f);
                _orders[1].Buttons = act.Buttons;
                for (int i = 1; i <= act.Pictures; i++) yield return Shot("mate-" + act.Name + (act.Pictures > 1 ? "-" + i : ""), act.Wait);
                _orders[1].Buttons = CommandButtons.None;
            }
            foreach ((string name, CommandButtons buttons) in new[] { ("walk", CommandButtons.None), ("run", CommandButtons.Sprint) })
            {
                Place(1, Ahead(3.2f, -2.4f), side);
                yield return Seconds(0.4f);
                _orders[1].Buttons = buttons;
                _orders[1].Move = Vector2.up;
                yield return Seconds(0.3f);
                for (int i = 1; i <= 3; i++)
                {
                    LookFrom(Ahead(0f) + Vector3.up * 1.5f, View.Survivor(1).Position + Facing(side) * 0.4f + Vector3.up * 0.95f);
                    yield return Shot("mate-" + name + "-" + i, 0.08f);
                }
            }
            Place(1, Ahead(2.6f), side);
            _orders[1].SelectWeapon = WeaponSlot.Pistol;
            LookFrom(Ahead(0f) + Vector3.up * 1.4f, Ahead(2.6f) + Vector3.up * 0.95f);
            _orders[1].Buttons = CommandButtons.Aim;
            yield return Shot("mate-pistol", 1.2f);

            // Down, helped up, down again and dead.
            Place(1, Ahead(2.8f), side);
            LookFrom(Ahead(0f) + Vector3.up * 1.5f, Ahead(2.8f) + Vector3.up * 0.4f);
            yield return Seconds(0.3f);
            Hurt(1, 1000);
            yield return Shot("mate-falling", 0.35f);
            yield return Shot("mate-downed", 1.5f);
            Place(2, Ahead(2.8f, -1f), side);
            yield return Seconds(0.2f);
            _orders[2].Buttons = CommandButtons.Interact;
            _orders[2].InteractKind = InteractKind.Revive;
            _orders[2].InteractTargetId = 1;
            yield return Shot("mate-reviving", 1.6f);
            yield return Until(() => View.Survivor(1).Life == LifeState.Healthy, 8f, "the revive");
            yield return Shot("mate-getting-up", 0.4f);
            _orders[2].Buttons = CommandButtons.None;
            // Nobody can be hurt for a moment after getting up.
            yield return Seconds(View.Config.Survivor.reviveInvulnerableSeconds + 0.5f);
            yield return Kill(1);
            yield return Shot("mate-dead", 2f);
            SendAway(1);
            SendAway(2);
        }

        // Zombies ---------------------------------------------------------------------------------

        private ZombieHandle NewZombie(Vector3 at, float yaw, int look, Vector3? clue = null)
        {
            var request = new SpawnRequest
            {
                Kind = clue.HasValue ? SpawnKind.Horde : SpawnKind.Initial, Position = at, Yaw = yaw, ChaseSpeed = View.Config.Zombie.chaseSpeed, Variant = (byte)(look % 3), HasClue = clue.HasValue, Clue = clue ?? Vector3.zero
            };
            if (Sim.Context.Horde.TrySpawn(request, out ZombieHandle handle)) _mine.Add((handle.Slot, handle.Generation));
            return handle;
        }

        private void NoZombies()
        {
            _mine.Clear();
            SweepNow();
        }

        private IEnumerator Crowd()
        {
            NoZombies();
            var crowd = new List<ZombieHandle>();
            for (int i = 0; i < 12; i++) crowd.Add(NewZombie(Ahead(4f + i / 6 * 1.3f, (i % 6 - 2.5f) * 1.05f), _roomYaw + 180f, i));
            LookFrom(Ahead(0f) + Vector3.up * 1.6f, Ahead(4f) + Vector3.up * 1.1f);
            yield return Shot("zombies", 0.5f);
            // What they wear has to sit on the head from every side.
            for (int i = 0; i < crowd.Count; i++)
            {
                foreach (int angle in i < 6 ? new[] { 0, 90, 180 } : new[] { 20 })
                {
                    ZombieState zombie = Seen(crowd[i]);
                    Vector3 head = zombie.Position + Vector3.up * 1.55f;
                    LookFrom(head + Facing(zombie.Yaw + angle) * 1.15f + Vector3.up * 0.1f, head);
                    yield return Shot("zombie-" + i + "-" + angle, 0f);
                }
            }
            NoZombies();
        }

        private IEnumerator Attackers()
        {
            Place(0, Ahead(13f), _roomYaw + 180f);
            Vector3 prey = View.Survivor(_me).Position;
            for (int i = 0; i < 6; i++) NewZombie(Ahead(i / 3 * 1.2f, (i % 3 - 1) * 1.1f), _roomYaw, i, prey);
            for (int i = 1; i <= 6; i++)
            {
                LookFrom(Ahead(12f, 1.2f) + Vector3.up * 1.6f, Ahead(4f + i * 0.8f) + Vector3.up * 1f);
                yield return Shot("zombies-running-" + i, 0.22f);
            }
            for (int i = 1; i <= 6; i++)
            {
                Restore(_me);
                LookFrom(Ahead(12.4f, 2.8f) + Vector3.up * 1.6f, prey + Vector3.up * 1f);
                yield return Shot("zombies-attacking-" + i, 0.3f);
            }
            NoZombies();
            SendAway(0);
        }

        private IEnumerator Deaths()
        {
            foreach (bool less in new[] { false, true })
            {
                Shell.Settings.Edit(s => s.reduceGore = less);
                string tag = less ? "death-less-gore-" : "death-";
                var victims = new List<ZombieHandle>();
                // Three with their backs to the gun, one after the other: head, chest, chest.
                for (int i = 0; i < 3; i++) victims.Add(NewZombie(Ahead(5f, (i - 1) * 1.5f), _roomYaw, i));
                Place(0, Ahead(0f, 0.9f), _roomYaw);
                LookFrom(Ahead(0.3f) + Vector3.up * 1.6f, Ahead(5f) + Vector3.up * 0.7f);
                yield return Seconds(0.5f);
                for (int i = 0; i < victims.Count; i++)
                {
                    int from = _events.Count, shots = 0;
                    for (; Alive(victims[i]) && shots < 40; shots++)
                    {
                        Vector3 aim = Seen(victims[i]).Position + Vector3.up * (i == 0 ? 1.62f : 1.15f) - SurvivorGeometry.EyePosition(View.Survivor(_me), View.Config.Survivor);
                        _orders[0].Yaw = Mathf.Atan2(aim.x, aim.z) * Mathf.Rad2Deg;
                        _orders[0].Pitch = -Mathf.Atan2(aim.y, new Vector2(aim.x, aim.z).magnitude) * Mathf.Rad2Deg;
                        yield return Steps(2);
                        _orders[0].Buttons = CommandButtons.Fire;
                        yield return Steps(1);
                        _orders[0].Buttons = CommandButtons.None;
                        yield return Steps(6);
                    }
                    if (i == 1) for (int k = 1; k <= 4; k++) yield return Shot(tag + "falling-" + k, 0.12f);
                }
                yield return Shot(tag + "1", 0.3f);
                yield return Shot(tag + "2", 1.2f);
                Vector3 body = Ahead(5.6f);
                LookFrom(Ahead(2.6f) + Vector3.up * 1.6f, body);
                yield return Shot(tag + "3", 0.5f);
                NoZombies();
                SendAway(0);
                yield return Seconds(1f);
            }
            Shell.Settings.Edit(s => s.reduceGore = false);
        }
    }
}
