#if QA_RUN
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GameZombie.Client;
using GameZombie.Host;
using GameZombie.Sim;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GameZombie.Qa
{
    /// <summary>
    /// 0.6: thirteen guns, special rounds, things to throw, vests, drinks and silencers lie about in the level. Everything that a
    /// match has laid out is walked up to and taken with E, every gun fires and reloads, everything that flies is thrown with G,
    /// and a gate on its way up is passed with the keys. In the real build, with pictures.
    /// </summary>
    public sealed partial class QaAgent
    {
        private WeaponId _gun = WeaponId.Rifle;

        private IEnumerator Arsenal()
        {
            yield return Until(() => Shell != null && !Shell.IsLoading, LoadTimeout, "the game");
            _gun = WeaponId.Pistol;
            yield return Fresh(1, quietBots: true, noZombies: true);
            Sim.Context.Debug.Invulnerable = true;
            var begin = Enumerable.Range(0, View.SurvivorCount).Select(id => View.Survivor(id).Primary.Id + "+" + View.Survivor(id).Pistol.Id).ToList();
            Check("arsenal", "all six begin with a machete and a pistol", begin.All(b => b == "Machete+Pistol"), begin);
            yield return Mat();
            yield return TakeEverything();
            FindRoom(View.Level.Route[Mathf.Min(1, View.Level.Route.Count - 1)].Position, 12f, 20f, out _room, out _roomYaw);
            foreach (WeaponId gun in System.Enum.GetValues(typeof(WeaponId))) if (gun != WeaponId.Pistol && gun != WeaponId.Machete) yield return Tried(gun);
            foreach (GearKind kind in new[] { GearKind.Grenade, GearKind.Molotov, GearKind.Firecracker }) yield return Thrown(kind);
            yield return UnderTheGate();
            _gun = WeaponId.Rifle;
        }

        /// <summary>The guns that lie where the team begins.</summary>
        private IEnumerator Mat()
        {
            List<int> near = Lying().Where(i => Flat(View.Pickup(i).Position, View.Level.SurvivorSpawns[0].Position) < 9f).ToList();
            var kinds = near.Select(Named).ToList();
            Check("arsenal", "a gun for each of the six lies where the team begins", near.Count(i => View.Pickup(i).Kind == PickupKind.Gun) >= 6, kinds);
            if (near.Count == 0) yield break;
            Vector3 middle = near.Aggregate(Vector3.zero, (sum, i) => sum + View.Pickup(i).Position) / near.Count;
            for (int id = 1; id < 6; id++) SendAway(id);
            foreach (float far in new[] { 1.6f, 2.6f, 4f })
            {
                if (!StandBeside(middle, far, out Vector3 spot)) continue;
                Put(_me, spot);
                yield return FacePoint(middle);
                yield return Shot("mat-" + far.ToString("0.0") + "m", 0.4f);
            }
        }

        private List<int> Lying() => Enumerable.Range(0, View.PickupCount).Where(i => View.Pickup(i).Available && (View.Pickup(i).Kind == PickupKind.Gun || View.Pickup(i).Kind == PickupKind.Gear)).ToList();
        private string Named(int pickup) => View.Pickup(pickup).Kind == PickupKind.Gun ? View.Pickup(pickup).Gun.Id.ToString() : View.Pickup(pickup).Gear.ToString();

        /// <summary>A scratch, no vest, and only this to throw.</summary>
        private void Bare(GearKind throwable, int count)
        {
            ref SurvivorState me = ref Sim.Context.Survivors[_me];
            (me.Health, me.Armor, me.Throwable, me.Throwables) = (60, 0, throwable, count);
        }

        private void ToTheBelt()
        {
            ref SurvivorState me = ref Sim.Context.Survivors[_me];
            (me.Pistol, me.Primary, me.Active) = (me.Primary, new WeaponState { Id = WeaponId.Machete }, WeaponSlot.Pistol);
        }

        /// <summary>Walked up to, offered by name, taken with E.</summary>
        private IEnumerator TakeEverything()
        {
            var wrong = new List<string>();
            var taken = new List<string>();
            foreach (int at in Lying())
            {
                PickupState there = View.Pickup(at);
                string kind = Named(at), name = there.Kind == PickupKind.Gun ? UiText.Weapon(there.Gun.Id) : UiText.Gear(there.Gear), where = kind + " at " + there.Position.ToString("0.0");
                if (!StandBeside(there.Position, 1f, out Vector3 spot) && !StandBeside(there.Position, 1.5f, out spot))
                {
                    wrong.Add(where + " cannot be reached on foot");
                    continue;
                }
                // Empty hands and a scratch, so that everything is of use.
                Arm(_me, WeaponId.Rifle);
                Bare(GearKind.None, 0);
                Put(_me, spot);
                yield return FacePoint(there.Position + Vector3.up * 0.05f);
                yield return Seconds(0.15f);
                // The offer has the name in the middle of a sentence.
                bool offered = HudSays(name) || HudSays(char.ToLowerInvariant(name[0]) + name.Substring(1));
                if (taken.Count < 6) yield return Shot("find-" + Named(at) + "-" + at, 0f);
                yield return Tap(Key.E);
                yield return Seconds(0.12f);
                SurvivorState now = Me;
                bool got = there.Kind == PickupKind.Gun ? (there.Gun.Id.IsSidearm() ? now.Pistol.Id : now.Primary.Id) == there.Gun.Id
                    : GearRules.IsThrown(there.Gear) ? now.Throwable == there.Gear && now.Throwables == there.Count
                    : there.Gear == GearKind.Vest ? now.Armor > 0 : there.Gear == GearKind.Drink ? now.Health > 60
                    : there.Gear == GearKind.Silencer ? now.Primary.Silenced : now.Primary.Rounds == GearRules.RoundsOf(there.Gear);
                if (!offered) wrong.Add(where + " is not offered by its name");
                if (!got) wrong.Add(where + " is not taken with E");
                taken.Add(kind);
            }
            Check("arsenal", "everything that lies in the level is reached on foot, offered by name and taken with E", wrong.Count == 0 && taken.Count >= 12, new Map { ["taken"] = taken, ["wrong"] = wrong });
            Check("arsenal", "guns of many kinds in one match", taken.Distinct().Count() >= 8, taken.Distinct().ToList());
            List<object> problems = TextProblems(Session.Hud.Root);
            Check("AC-24", "every text of the HUD fits with vest, throwables and special rounds", problems.Count == 0, problems);
            yield return Shot("hud-with-gear");
        }

        /// <summary>Fires at three that come, aims and reloads.</summary>
        private IEnumerator Tried(WeaponId gun)
        {
            WeaponConfig numbers = View.Config.Weapons[(int)gun];
            NoZombies();
            Put(_me, _room);
            Arm(_me, gun);
            if (gun.IsSidearm()) ToTheBelt();
            yield return Face(_roomYaw);
            yield return Shot("gun-" + gun + "-hip", 0.5f);
            float far = numbers.IsMelee ? 1.4f : 7f;
            var three = new ZombieHandle[3];
            for (int i = 0; i < 3; i++) three[i] = NewZombie(Ahead(far + 0.3f * i, (i - 1) * 0.5f), _roomYaw + 180f, i);
            yield return Frames(2);
            if (!numbers.IsMelee)
            {
                _right = true;
                yield return Seconds(Mathf.Max(0.5f, numbers.adsSeconds + 0.3f));
                yield return Shot("gun-" + gun + "-aimed", 0f);
            }
            // Straight at the middle one: a single arrow also passes between two of them.
            yield return FacePoint(View.Zombies.Get(three[1].Slot).Position + Vector3.up * 1.3f);
            int from = _events.Count;
            for (int i = 0; i < 3; i++)
            {
                _left = true;
                yield return Seconds(0.1f);
                if (i == 0) yield return Shot("gun-" + gun + "-fires", 0f);
                _left = numbers.fireMode == FireMode.Auto;
                yield return Seconds(60f / numbers.roundsPerMinute + 0.1f);
            }
            _left = _right = false;
            int shots = Count(GameplayEventType.ShotFired, from, e => e.ActorId == _me && e.Param == (byte)gun), hits = Count(GameplayEventType.ZombieHit, from, e => e.ActorId == _me),
                kills = Count(GameplayEventType.ZombieKilled, from, e => e.ActorId == _me), blasts = Count(GameplayEventType.Exploded, from);
            Check("arsenal", gun + " fires and hurts", shots >= (numbers.magazineSize == 1 ? 1 : 2) && hits + kills > 0 && (numbers.blastRadius <= 0f || blasts > 0), new Map { ["shots"] = shots, ["hits"] = hits, ["kills"] = kills, ["blasts"] = blasts });
            if (numbers.IsMelee) yield break;
            yield return Seconds(0.3f);
            yield return Tap(Key.R);
            yield return Shot("gun-" + gun + "-reloads", 0.6f);
            yield return Try(() => !Me.Reloading && Me.Held.Magazine >= numbers.magazineSize, 12f, (ok, s) => Check("arsenal", gun + " reloads", ok, Me.Held.Magazine + " of " + numbers.magazineSize + " after " + s.ToString("0.0") + " s"));
        }

        /// <summary>G held shows the arc, let go it flies, and those who stand there feel it.</summary>
        private IEnumerator Thrown(GearKind kind)
        {
            NoZombies();
            Put(_me, _room);
            Arm(_me, WeaponId.Rifle);
            Bare(kind, 1);
            yield return Face(_roomYaw, 2f);
            for (int i = 0; i < 5; i++) NewZombie(Ahead(11f + 0.7f * i, (i - 2) * 0.7f), _roomYaw + 180f, i, _room);
            yield return Frames(3);
            int from = _events.Count;
            Hold(Key.G);
            yield return Shot("throw-" + kind + "-arc", 0.4f);
            LetGo();
            yield return Try(() => Count(GameplayEventType.GearLanded, from) > 0, 4f, (ok, s) => Check("arsenal", kind + ": let go it flies and lands", ok, s));
            for (int i = 1; i <= 4; i++) yield return Shot("throw-" + kind + "-" + i, i == 1 ? 0.25f : 0.35f);
            yield return Seconds(1.5f);
            yield return Shot("throw-" + kind + "-after", 0f);
            int killed = Count(GameplayEventType.ZombieKilled, from), hit = Count(GameplayEventType.ZombieHit, from), burning = Count(GameplayEventType.ZombieBurning, from), blasts = Count(GameplayEventType.Exploded, from);
            var seen = new Map { ["killed"] = killed, ["hit"] = hit, ["burning"] = burning, ["blasts"] = blasts, ["left in the hand"] = Me.Throwables };
            Check("arsenal", kind + ": it does its work", Me.Throwables == 0 && (kind == GearKind.Grenade ? blasts > 0 && killed + hit > 0 : kind != GearKind.Molotov || burning > 0), seen);
        }

        /// <summary>What a player reported: he had to wait until the gate was all the way up. Now crouched he is through long before.</summary>
        private IEnumerator UnderTheGate()
        {
            NoZombies();
            foreach (bool low in new[] { true, false })
            {
                yield return Fresh(1, quietBots: true, noZombies: true);
                Sim.Context.Debug.Invulnerable = true;
                GateDef gate = View.Level.Gates[0];
                Vector3 floor = gate.Center + Vector3.down * gate.Size.y * 0.5f;
                Put(_me, new Vector3(gate.SwitchPosition.x, floor.y, gate.SwitchPosition.z - 0.8f));
                yield return FacePoint(gate.SwitchPosition);
                Hold(Key.E);
                yield return Until(() => View.Gate(0).Mode != GateMode.Closed, 10f, "the gate to start");
                LetGo();
                float started = Now;
                Put(_me, floor + Vector3.back * 1.5f);
                yield return Face(0f);
                if (low) Hold(Key.W, Key.LeftCtrl);
                else Hold(Key.W);
                float free = 0f;
                bool pictured = false;
                while (Me.Position.z < gate.Center.z + 0.7f && Now - started < 40f)
                {
                    free = gate.Size.y * View.Gate(0).Progress;
                    if (!pictured && free > 0.9f)
                    {
                        pictured = true;
                        yield return Shot("gate-" + (low ? "crouched" : "upright"), 0f);
                    }
                    yield return null;
                }
                LetGo();
                bool early = View.Gate(0).Mode == GateMode.Opening;
                Check("arsenal", (low ? "crouched" : "upright") + ", through the gate while it is still on its way up", early && Me.Position.z > gate.Center.z + 0.6f,
                    new Map { ["seconds after the switch"] = Now - started, ["metres free"] = free, ["gate"] = View.Gate(0).Mode.ToString() });
                yield return Shot("gate-" + (low ? "crouched" : "upright") + "-through", 0.2f);
            }
        }
    }
}
#endif
