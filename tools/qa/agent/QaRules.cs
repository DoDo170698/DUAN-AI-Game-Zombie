using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GameZombie.Client;
using GameZombie.Sim;
using UnityEngine;
using UnityEngine.AI;

namespace GameZombie.Qa
{
    /// <summary>
    /// The rules that the tests of the project prove in a small test world, once more on the real level with the real
    /// configuration. Nobody thinks for himself except the bot under test; the match is stepped by hand.
    /// </summary>
    public sealed partial class QaAgent
    {
        private readonly SurvivorCommand[] _orders = new SurvivorCommand[6];
        private Vector3 _room;
        private float _roomYaw;

        private IEnumerator Rules()
        {
            yield return OtherSeeds();
            yield return Fresh(11, quietBots: true, noZombies: true);
            Runner.Paused = true;
            FindRoom(View.Level.Route[Mathf.Min(1, View.Level.Route.Count - 1)].Position, 12f, 16f, out _room, out _roomYaw);
            _here["room"] = _room;
            foreach (Action rule in new Action[] { SwapBrains, BleedOut, Revives, GunRules, HeadAndBody, ShoveRules, Bandages, OneItemForTwo, Noises, Forgetful, Marksmen, Walls, EmptyGun, Needs })
            {
                rule();
                yield return null;
            }
            Calm();
            Runner.Paused = false;
        }

        // Tools -----------------------------------------------------------------------------------

        private void Obey(int id)
        {
            int self = id;
            Runner.SetBrain(id, new ScriptBrain((in BrainContext ctx) => _orders[self], id == 0));
        }

        /// <summary>No zombies, everybody healthy, far apart at the start, and waiting for orders.</summary>
        private void Calm()
        {
            _mine.Clear();
            SweepNow();
            _noZombies = true;
            for (int id = 0; id < 6; id++)
            {
                Restore(id);
                _orders[id] = new SurvivorCommand { Yaw = _roomYaw, SelectWeapon = WeaponSlot.Primary };
                Obey(id);
                Put(id, View.Level.SurvivorSpawns[id].Position);
            }
            Run(0.1f);
        }

        private void Run(float seconds, Func<bool> stop = null)
        {
            for (uint i = 0, ticks = SimTime.ToTicks(seconds); i < ticks && (stop == null || !stop()); i++) Runner.StepTicks(1);
        }

        private Vector3 Ahead(float metres, float aside = 0f) => _room + Quaternion.Euler(0f, _roomYaw, 0f) * new Vector3(aside, 0f, metres);

        private ZombieHandle Zombie(Vector3 at, float yaw, SpawnKind kind = SpawnKind.Initial, Vector3? clue = null)
        {
            var request = new SpawnRequest
            {
                Kind = kind, Position = at, Yaw = yaw, ChaseSpeed = View.Config.Zombie.chaseSpeed, Variant = 1, HasClue = clue.HasValue, Clue = clue ?? Vector3.zero
            };
            if (!Sim.Context.Horde.TrySpawn(request, out ZombieHandle handle)) throw new InvalidOperationException("The horde takes no zombie.");
            _mine.Add((handle.Slot, handle.Generation));
            return handle;
        }

        private ZombieState Seen(ZombieHandle zombie) => Sim.Context.Horde.Get(zombie.Slot);
        private bool Alive(ZombieHandle zombie) => Seen(zombie).Generation == zombie.Generation && Seen(zombie).Mode != ZombieMode.Inactive;
        private static float YawTo(Vector3 from, Vector3 to) => Quaternion.LookRotation(new Vector3(to.x - from.x, 0f, to.z - from.z)).eulerAngles.y;

        private void Order(int id, CommandButtons buttons, InteractKind kind = InteractKind.None, int target = 0)
        {
            _orders[id].Buttons = buttons;
            _orders[id].InteractKind = kind;
            _orders[id].InteractTargetId = target;
        }

        /// <summary>A new press needs a release first.</summary>
        private void LetGoOf(int id)
        {
            Order(id, CommandButtons.None);
            _orders[id].Move = Vector2.zero;
            Run(2f * SimTime.TickSeconds);
        }

        private bool Free(Vector3 from, Vector3 feet) =>
            Sim.Context.World.HasLineOfSight(from, feet + Vector3.up * 1.15f) || Sim.Context.World.HasLineOfSight(from, feet + Vector3.up * 1.64f);

        private static bool Close(float value, float wanted, float tolerance) => Mathf.Abs(value - wanted) <= tolerance;

        // AC-07 -----------------------------------------------------------------------------------

        private IEnumerator OtherSeeds()
        {
            var hashes = new List<string>();
            foreach (ulong seed in new ulong[] { 5, 5, 6 })
            {
                yield return Reload();
                Runner.StartMatch(new MatchSetup { Seed = seed, HumanPrimary = WeaponId.Rifle, AutoPlay = true });
                _hash = 14695981039346656037ul;
                Runner.GameplayEventRaised += HashEvent;
                yield return Until(() => !Shell.IsLoading, LoadTimeout, "the loading screen to go");
                yield return Advance(76f);
                hashes.Add(_hash.ToString("x16"));
            }
            Check("AC-07", "76 s of match: the same seed gives the same events, another seed gives others", hashes[0] == hashes[1] && hashes[1] != hashes[2], hashes);
        }

        // AC-04 -----------------------------------------------------------------------------------

        private static string Body(SurvivorState s) => string.Join(" ", s.Life, s.Health, s.Position.ToString("F4"), s.Yaw.ToString("F2"), s.Active, s.Primary.Id, s.Primary.Magazine, s.Primary.Reserve,
            s.Pistol.Magazine, s.Medkits, s.Reloading, s.ReloadLeft.ToString("F4"), s.BleedoutLeft.ToString("F4"));

        private void SwapBrains()
        {
            foreach (string state in new[] { "hurt", "reloading", "downed" })
            {
                Calm();
                Put(0, _room);
                Run(0.3f);
                ref SurvivorState body = ref Sim.Context.Survivors[0];
                body.Health = 63;
                body.Primary.Magazine = state == "reloading" ? 5 : 17;
                body.Primary.Reserve = 42;
                if (state == "reloading")
                {
                    Order(0, CommandButtons.Reload);
                    Run(0.8f);
                }
                if (state == "downed") Hurt(0, 1000);
                Run(0.5f);
                // The bot has something to turn to, 40 degrees beside where the body looks.
                Vector3 place = _room + Quaternion.Euler(0f, _roomYaw + 40f, 0f) * Vector3.forward * 5f;
                if (NavMesh.SamplePosition(place, out NavMeshHit hit, 2f, NavMesh.AllAreas)) place = hit.position;
                Zombie(place, _roomYaw);
                string before = Body(View.Survivor(0));
                Runner.SetBrain(0, null);
                string asBot = Body(View.Survivor(0));
                bool isBot = !View.Survivor(0).IsHuman;
                float yaw = View.Survivor(0).Yaw;
                float botActed = -1f;
                for (int i = 0; i < 60 && botActed < 0f; i++)
                {
                    Runner.StepTicks(1);
                    if (Mathf.Abs(Mathf.DeltaAngle(View.Survivor(0).Yaw, yaw)) > 5f) botActed = (i + 1) * SimTime.TickSeconds;
                }
                string later = Body(View.Survivor(0));
                Order(0, CommandButtons.None);
                Obey(0);
                string asHuman = Body(View.Survivor(0));
                bool isHuman = View.Survivor(0).IsHuman;
                Vector3 from = View.Survivor(0).Position;
                int events = _events.Count;
                float humanActed = -1f;
                for (int i = 0; i < 60 && humanActed < 0f; i++)
                {
                    if (state == "downed") Order(0, i % 6 < 3 ? CommandButtons.Fire : CommandButtons.None);
                    else _orders[0].Move = Vector2.up;
                    Runner.StepTicks(1);
                    if (state == "downed" ? Count(GameplayEventType.ShotFired, events, e => e.ActorId == 0) > 0 : Flat(View.Survivor(0).Position, from) > 0.5f) humanActed = (i + 1) * SimTime.TickSeconds;
                }
                Check("AC-04", state + ": human to bot and back changes nothing on the body, and the new brain is in control within 1 s",
                    before == asBot && later == asHuman && isBot && isHuman && botActed >= 0f && humanActed >= 0f,
                    new Map { ["before"] = before, ["as bot"] = asBot, ["later"] = later, ["as human"] = asHuman, ["bot acted after"] = botActed, ["human acted after"] = humanActed });
            }
        }

        // AC-08, AC-09 ----------------------------------------------------------------------------

        private void BleedOut()
        {
            Calm();
            SurvivorConfig config = View.Config.Survivor;
            Put(1, _room);
            Run(0.3f);
            Hurt(1, 1000);
            Run(SimTime.TickSeconds);
            bool downed = View.Survivor(1).Life == LifeState.Downed;
            uint fell = View.Match.Tick;
            Run(90f, () => View.Survivor(1).Life != LifeState.Downed);
            float seconds = SimTime.ToSeconds(View.Match.Tick - fell);
            bool dead = View.Survivor(1).Life == LifeState.Dead;
            int from = _events.Count;
            Hurt(1, 1000);
            StandBeside(_room, 1f, out Vector3 beside);
            Put(2, beside);
            _orders[2].Yaw = YawTo(beside, _room);
            LetGoOf(2);
            Order(2, CommandButtons.Interact, InteractKind.Revive, 1);
            Run(8f);
            int after = Count(GameplayEventType.SurvivorDamaged, from, e => e.TargetId == 1) + Count(GameplayEventType.SurvivorDowned, from, e => e.TargetId == 1) +
                        Count(GameplayEventType.SurvivorDied, from, e => e.TargetId == 1) + Count(GameplayEventType.ReviveStarted, from, e => e.TargetId == 1);
            Check("AC-08", "no health: downed; nobody comes: dead after the configured time; damage and help do nothing to the dead",
                downed && dead && Close(seconds, config.downedBleedOutSeconds, 0.1f) && after == 0 && View.Survivor(1).Life == LifeState.Dead,
                new Map { ["downed"] = downed, ["dead after"] = seconds, ["configured"] = config.downedBleedOutSeconds, ["events on the dead"] = after, ["life at the end"] = View.Survivor(1).Life });
        }

        /// <summary>1 lies on the ground, 2 and 3 stand beside him.</summary>
        private void Fall()
        {
            Calm();
            Put(1, _room);
            StandBeside(_room, 1f, out Vector3 beside);
            Vector3 opposite = _room + (_room - beside);
            if (NavMesh.SamplePosition(opposite, out NavMeshHit hit, 0.4f, NavMesh.AllAreas)) opposite = hit.position;
            Put(2, beside);
            Put(3, opposite);
            _orders[2].Yaw = YawTo(beside, _room);
            _orders[3].Yaw = YawTo(opposite, _room);
            Run(0.3f);
            Hurt(1, 1000);
            Run(0.1f);
        }

        private float HelpFrom(int id, float most = 12f)
        {
            uint from = View.Match.Tick;
            Order(id, CommandButtons.Interact, InteractKind.Revive, 1);
            Run(most, () => View.Survivor(1).Life == LifeState.Healthy);
            return View.Survivor(1).Life == LifeState.Healthy ? SimTime.ToSeconds(View.Match.Tick - from) : -1f;
        }

        private void Revives()
        {
            SurvivorConfig config = View.Config.Survivor;
            float full = config.reviveSeconds;
            Fall();
            float whole = HelpFrom(2);
            Check("AC-09", "held for the whole time: the downed one stands up with the configured health", Close(whole, full, 0.1f) && View.Survivor(1).Health == config.revivedHealth,
                new Map { ["seconds"] = whole, ["health"] = View.Survivor(1).Health });

            Fall();
            Order(2, CommandButtons.Interact, InteractKind.Revive, 1);
            Run(2.5f);
            Vector3 beside = View.Survivor(2).Position;
            Put(2, View.Level.SurvivorSpawns[2].Position);
            Run(0.1f);
            bool stopped = View.Survivor(1).ReviverId == -1 && View.Survivor(1).Life == LifeState.Downed;
            Put(2, beside);
            LetGoOf(2);
            float again = HelpFrom(2);
            Check("AC-09", "the helper goes away: the progress is lost", stopped && Close(again, full, 0.1f), new Map { ["stopped"] = stopped, ["seconds from the new start"] = again });

            Fall();
            Order(2, CommandButtons.Interact, InteractKind.Revive, 1);
            Run(2.5f);
            Hurt(2, 1000);
            Run(0.1f);
            stopped = View.Survivor(1).ReviverId == -1 && View.Survivor(1).Life == LifeState.Downed;
            float other = HelpFrom(3);
            Check("AC-09", "the helper falls: the progress is lost, the next one starts from the beginning", stopped && Close(other, full, 0.1f), new Map { ["stopped"] = stopped, ["seconds of the next one"] = other });

            Fall();
            uint begin = View.Match.Tick;
            Order(2, CommandButtons.Interact, InteractKind.Revive, 1);
            Run(1f);
            bool third = false;
            Order(3, CommandButtons.Interact, InteractKind.Revive, 1);
            Run(12f, () =>
            {
                third |= View.Survivor(3).Action == HoldAction.Revive;
                return View.Survivor(1).Life == LifeState.Healthy;
            });
            float both = SimTime.ToSeconds(View.Match.Tick - begin);
            Check("AC-09", "a second helper is turned away and makes nothing faster", !third && Close(both, full, 0.1f), new Map { ["second one was reviving"] = third, ["seconds"] = both });

            Fall();
            Run(4f);
            var bite = new DamageInfo { Source = DamageSource.Zombie, SourceId = 0, Amount = 10 };
            float a = View.Survivor(1).BleedoutLeft;
            Sim.Damage.DamageSurvivor(1, bite);
            float b = View.Survivor(1).BleedoutLeft;
            Order(2, CommandButtons.Interact, InteractKind.Revive, 1);
            Run(1f);
            float c = View.Survivor(1).BleedoutLeft;
            Sim.Damage.DamageSurvivor(1, bite);
            Run(0.5f);
            float d = View.Survivor(1).BleedoutLeft;
            Run(12f, () => View.Survivor(1).Life == LifeState.Healthy);
            Check("AC-09", "bites cost a downed one time, but not while he is being helped", a - b > 0.5f && Mathf.Abs(c - d) < 0.001f && View.Survivor(1).Life == LifeState.Healthy,
                new Map { ["left before a bite"] = a, ["after it"] = b, ["while helped, before"] = c, ["while helped, after"] = d });
        }

        // AC-15 -----------------------------------------------------------------------------------

        private int Owner(WeaponId gun)
        {
            for (int id = 1; id < 6; id++) if (gun == WeaponId.Pistol || View.Survivor(id).Primary.Id == gun) return id;
            throw new InvalidOperationException("Nobody carries " + gun);
        }

        private WeaponState Magazine(int id, WeaponId gun) => gun == WeaponId.Pistol ? View.Survivor(id).Pistol : View.Survivor(id).Primary;

        private void GunRules()
        {
            foreach (WeaponId gun in new[] { WeaponId.Pistol, WeaponId.Rifle, WeaponId.Shotgun })
            {
                Calm();
                WeaponConfig config = View.Config.Weapons[(int)gun];
                int id = Owner(gun);
                Put(id, _room);
                _orders[id].SelectWeapon = gun == WeaponId.Pistol ? WeaponSlot.Pistol : WeaponSlot.Primary;
                Run(1.2f);
                int from = _events.Count, held = 0;
                for (int i = 0; i < 60 * 25 && Magazine(id, gun).Magazine > 0; i++)
                {
                    Order(id, config.fireMode == FireMode.Auto || i % 4 < 2 ? CommandButtons.Fire : CommandButtons.None);
                    Runner.StepTicks(1);
                }
                List<GameplayEvent> shots = _events.Skip(from).Where(e => e.Type == GameplayEventType.ShotFired && e.ActorId == id).ToList();
                float fastest = float.MaxValue;
                for (int i = 1; i < shots.Count; i++) fastest = Mathf.Min(fastest, Between(shots[i - 1], shots[i]));
                // An empty gun clicks and reloads by itself when the trigger is pulled once more.
                LetGoOf(id);
                Run(1f);
                int clicks = _events.Count;
                Order(id, CommandButtons.Fire);
                Run(SimTime.TickSeconds);
                clicks = Count(GameplayEventType.DryFire, clicks, e => e.ActorId == id);
                Order(id, CommandButtons.None);
                uint empty = View.Match.Tick;
                Run(12f, () => Magazine(id, gun).Magazine == config.magazineSize && !View.Survivor(id).Reloading);
                float reload = SimTime.ToSeconds(View.Match.Tick - empty);
                float wanted = config.reloadPerShellSeconds > 0f ? config.reloadStartSeconds + config.reloadPerShellSeconds * config.magazineSize : config.reloadSeconds;
                int reserve = Magazine(id, gun).Reserve;

                // A semi-automatic gun fires once per press.
                from = _events.Count;
                Order(id, CommandButtons.Fire);
                Run(1.5f);
                held = Count(GameplayEventType.ShotFired, from, e => e.ActorId == id);
                LetGoOf(id);

                // Nothing left: no shot, a click, and no other change.
                int dry = 0, blanks = 0;
                if (config.reserveStart >= 0)
                {
                    Run(4f);
                    Sim.Context.Survivors[id].Primary.Magazine = Sim.Context.Survivors[id].Primary.Reserve = 0;
                    Sim.Context.Survivors[id].Reloading = false;
                    from = _events.Count;
                    for (int i = 0; i < 60; i++)
                    {
                        Order(id, i % 20 < 10 ? CommandButtons.Fire : CommandButtons.None);
                        Runner.StepTicks(1);
                    }
                    blanks = Count(GameplayEventType.ShotFired, from, e => e.ActorId == id && e.Param == (byte)gun);
                    dry = Count(GameplayEventType.DryFire, from, e => e.ActorId == id);
                }
                bool good = shots.Count == config.magazineSize && clicks == 1 && fastest >= 60f / config.roundsPerMinute - SimTime.TickSeconds * 1.01f && Close(reload, wanted, 0.35f) &&
                            reserve == (config.reserveStart < 0 ? config.reserveStart : config.reserveStart - config.magazineSize) &&
                            (config.fireMode == FireMode.Auto ? held > 5 : held == 1) && (config.reserveStart < 0 || blanks == 0 && dry > 0);
                Check("AC-15", gun + ": empties its magazine at its rate, clicks and reloads in its time, fires " + (config.fireMode == FireMode.Auto ? "as long as" : "once when") + " the button is held, clicks when nothing is left", good,
                    new Map
                    {
                        ["shots"] = shots.Count, ["fastest"] = fastest, ["configured"] = 60f / config.roundsPerMinute, ["clicks when empty"] = clicks, ["reload"] = reload, ["configured reload"] = wanted, ["reserve"] = reserve,
                        ["shots while held for 1.5 s"] = held, ["shots without ammunition"] = blanks, ["clicks"] = dry
                    });
            }
        }

        private void HeadAndBody()
        {
            foreach (WeaponId gun in new[] { WeaponId.Pistol, WeaponId.Rifle, WeaponId.Shotgun })
            {
                int id = Owner(gun), mate = id == 5 ? 4 : id + 1;
                float head = 0f, body = 0f;
                bool mateUnhurt = true;
                int through = 0;
                foreach (bool high in new[] { true, false })
                {
                    for (int shot = 0; shot < 8; shot++)
                    {
                        Calm();
                        Put(id, _room);
                        Vector3 feet = Ahead(5f);
                        if (NavMesh.SamplePosition(feet, out NavMeshHit hit, 1f, NavMesh.AllAreas)) feet = hit.position;
                        // Every other shot goes through a teammate.
                        if (shot % 2 == 1) Put(mate, Ahead(2.5f));
                        _orders[id].SelectWeapon = gun == WeaponId.Pistol ? WeaponSlot.Pistol : WeaponSlot.Primary;
                        Vector3 eye = _room + Vector3.up * View.Config.Survivor.eyeHeight, aim = feet + Vector3.up * (high ? 1.64f : 1.1f) - eye;
                        _orders[id].Yaw = Quaternion.LookRotation(aim).eulerAngles.y;
                        _orders[id].Pitch = Mathf.DeltaAngle(0f, Quaternion.LookRotation(aim).eulerAngles.x);
                        Order(id, CommandButtons.Aim);
                        Run(1f);
                        Zombie(feet, _roomYaw);
                        int from = _events.Count, health = View.Survivor(mate).Health;
                        Order(id, CommandButtons.Aim | CommandButtons.Fire);
                        Run(0.1f);
                        for (int i = from; i < _events.Count; i++)
                        {
                            GameplayEvent e = _events[i];
                            if (e.Type != GameplayEventType.ZombieHit && e.Type != GameplayEventType.ZombieKilled || e.Amount <= 0) continue;
                            if (e.Param == (byte)HitZone.Head) head = Mathf.Max(head, e.Amount);
                            else body = Mathf.Max(body, e.Amount);
                            if (shot % 2 == 1) through++;
                        }
                        mateUnhurt &= View.Survivor(mate).Health == health;
                    }
                }
                Check("AC-15", gun + ": a hit on the head costs a zombie more than one on the body; a teammate in between loses nothing", head > body && body > 0f && mateUnhurt && through > 0,
                    new Map { ["head"] = head, ["body"] = body, ["teammate unhurt"] = mateUnhurt, ["hits through the teammate"] = through });
            }
        }

        // AC-33 -----------------------------------------------------------------------------------

        private void ShoveRules()
        {
            SurvivorConfig config = View.Config.Survivor;
            Calm();
            Put(0, _room);
            Run(0.3f);
            ZombieHandle zombie = Zombie(Ahead(1.3f), _roomYaw + 180f, SpawnKind.Horde, _room);
            Run(5f, () => Seen(zombie).Mode == ZombieMode.Attack);
            bool swinging = Seen(zombie).Mode == ZombieMode.Attack;
            int health = View.Survivor(0).Health, life = Seen(zombie).Health, from = _events.Count;
            Vector3 stood = Seen(zombie).Position;
            _orders[0].Yaw = YawTo(_room, stood);
            Order(0, CommandButtons.Shove);
            Run(2f * SimTime.TickSeconds);
            ZombieMode mode = Seen(zombie).Mode;
            Order(0, CommandButtons.None);
            Run(0.5f);
            float pushed = Flat(Seen(zombie).Position, stood);
            Run(0.3f);
            Check("AC-33", "shoving a swinging zombie: it staggers back, the blow is lost, its health stays", swinging && mode == ZombieMode.Stagger && pushed > 1f && View.Survivor(0).Health == health && Seen(zombie).Health == life,
                new Map { ["was swinging"] = swinging, ["mode after"] = mode, ["pushed"] = pushed, ["my health"] = new Vector2(health, View.Survivor(0).Health), ["its health"] = new Vector2(life, Seen(zombie).Health) });

            Calm();
            Put(0, _room);
            Run(0.3f);
            for (int i = 0; i < 7; i++) Zombie(_room + Quaternion.Euler(0f, _roomYaw - 36f + i * 12f, 0f) * Vector3.forward * 1.4f, _roomYaw);
            from = _events.Count;
            Order(0, CommandButtons.Shove);
            Run(2f * SimTime.TickSeconds);
            First(GameplayEventType.Shoved, from, out GameplayEvent first);
            LetGoOf(0);
            Run(0.3f);
            from = _events.Count;
            Order(0, CommandButtons.Shove);
            Run(2f * SimTime.TickSeconds);
            int early = Count(GameplayEventType.Shoved, from), refused = Count(GameplayEventType.CommandRejected, from, e => e.ActorId == 0);
            Check("AC-33", "at most the configured number of zombies per shove, and none during the cooldown", first.Amount == config.shoveMaxTargets && early == 0 && refused == 1,
                new Map { ["pushed of 7"] = first.Amount, ["shoves during the cooldown"] = early, ["refused"] = refused });

            Calm();
            int id = Owner(WeaponId.Rifle);
            Put(id, _room);
            Sim.Context.Survivors[id].Primary.Magazine = 5;
            Order(id, CommandButtons.Reload);
            Run(0.3f);
            uint begin = View.Match.Tick;
            float left = View.Survivor(id).ReloadLeft;
            Order(id, CommandButtons.Shove);
            Run(2f * SimTime.TickSeconds);
            bool still = View.Survivor(id).Reloading;
            Order(id, CommandButtons.None);
            Run(5f, () => !View.Survivor(id).Reloading);
            float took = SimTime.ToSeconds(View.Match.Tick - begin);
            Check("AC-33", "a shove does not interrupt the reload", still && Close(took, left, 0.05f) && View.Survivor(id).Primary.Magazine == View.Config.Weapons[(int)WeaponId.Rifle].magazineSize,
                new Map { ["still reloading"] = still, ["was left"] = left, ["took"] = took, ["magazine"] = View.Survivor(id).Primary.Magazine });
        }

        // AC-34 -----------------------------------------------------------------------------------

        private void Bandages()
        {
            SurvivorConfig config = View.Config.Survivor;
            var results = new Map();
            bool good = true;
            void Case(string name, int myHealth, int myKits, int otherHealth, float hold, bool other, bool downed, int wantMine, int wantOther, int wantKits)
            {
                Calm();
                Put(2, _room);
                StandBeside(_room, 1f, out Vector3 beside);
                Put(1, beside);
                Run(0.3f);
                if (downed) Hurt(1, 1000);
                else Sim.Context.Survivors[1].Health = otherHealth;
                Sim.Context.Survivors[2].Health = myHealth;
                Sim.Context.Survivors[2].Medkits = myKits;
                _orders[2].Yaw = YawTo(_room, beside);
                LetGoOf(2);
                int before = View.Survivor(1).Health, kits = View.Survivor(1).Medkits;
                if (other) Order(2, CommandButtons.Interact, InteractKind.HealOther, 1);
                else Order(2, CommandButtons.UseMedkit);
                Run(hold);
                LetGoOf(2);
                Run(1f);
                int mine = View.Survivor(2).Health, his = View.Survivor(1).Health, left = View.Survivor(2).Medkits;
                bool ok = mine == wantMine && left == wantKits && View.Survivor(1).Medkits == kits && (downed ? his == before && View.Survivor(1).Life == LifeState.Downed : his == wantOther);
                good &= ok;
                results[name] = new Map { ["ok"] = ok, ["mine"] = mine, ["his"] = his, ["my medkits"] = left, ["his medkits"] = View.Survivor(1).Medkits };
            }

            float whole = config.medkitUseSeconds + 0.1f, most = config.maxHealth, amount = config.medkitHealAmount;
            int Up(int health) => (int)Mathf.Min(most, health + amount);
            Case("myself", 30, 1, 100, whole, false, false, Up(30), 100, 0);
            Case("myself, not above the maximum", 70, 1, 100, whole, false, false, Up(70), 100, 0);
            Case("a teammate, with my medkit", 100, 1, 30, whole, true, false, 100, Up(30), 0);
            Case("let go early", 30, 1, 100, config.medkitUseSeconds - 0.3f, false, false, 30, 100, 1);
            Case("a teammate, let go early", 100, 1, 30, config.medkitUseSeconds - 0.3f, true, false, 100, 30, 1);
            Case("no medkit", 30, 0, 100, whole, false, false, 30, 100, 0);
            Case("hardly hurt", config.maxHealth - config.medkitMinMissingHealth + 1, 1, 100, whole, false, false, config.maxHealth - config.medkitMinMissingHealth + 1, 100, 1);
            Case("a downed teammate", 100, 1, 0, whole, true, true, 100, 0, 1);
            Check("AC-34", "medkits: eight cases on oneself and on a teammate", good, results);
        }

        // AC-21 -----------------------------------------------------------------------------------

        private void OneItemForTwo()
        {
            foreach (PickupKind kind in new[] { PickupKind.Medkit, PickupKind.AmmoBox })
            {
                Calm();
                int item = Enumerable.Range(0, View.PickupCount).First(i => View.Pickup(i).Kind == kind && StandBeside(View.Pickup(i).Position, 1f, out _));
                Vector3 at = View.Pickup(item).Position;
                Sim.Context.Pickups[item].Available = true;
                StandBeside(at, 1f, out Vector3 near);
                foreach (int id in new[] { 1, 2 })
                {
                    Vector3 place = near + (id == 2 ? Quaternion.Euler(0f, 90f, 0f) * (near - at).normalized * 0.8f : Vector3.zero);
                    if (NavMesh.SamplePosition(place, out NavMeshHit hit, 0.4f, NavMesh.AllAreas)) place = hit.position;
                    Put(id, place);
                    Sim.Context.Survivors[id].Medkits = 0;
                    Sim.Context.Survivors[id].Primary.Reserve = 0;
                    _orders[id].Yaw = YawTo(place, at);
                }
                Run(0.3f);
                int from = _events.Count;
                foreach (int id in new[] { 1, 2 }) Order(id, CommandButtons.Interact, InteractKind.Pickup, item);
                Run(0.3f);
                int taken = Count(GameplayEventType.PickupTaken, from), got = kind == PickupKind.Medkit
                    ? View.Survivor(1).Medkits + View.Survivor(2).Medkits
                    : (View.Survivor(1).Primary.Reserve > 0 ? 1 : 0) + (View.Survivor(2).Primary.Reserve > 0 ? 1 : 0);
                Check("AC-21", "two press E at the same " + kind + " in the same step: one gets it", taken == 1 && got == 1 && !View.Pickup(item).Available, new Map { ["taken"] = taken, ["have it"] = got });
            }
        }

        // AC-16 -----------------------------------------------------------------------------------

        private void Noises()
        {
            Vector3 market = View.Level.Route[Mathf.Min(5, View.Level.Route.Count - 1)].Position;
            var random = new System.Random(16);
            foreach (NoiseKind kind in new[] { NoiseKind.Gunshot, NoiseKind.Voice, NoiseKind.Other })
            {
                int near = 0, far = 0, trials = 0;
                var list = new List<object>();
                for (int attempt = 0; attempt < 400 && trials < 5; attempt++)
                {
                    Vector3 source = Somewhere(market, 14f, random), a = Somewhere(market, 14f, random), b = Somewhere(market, 14f, random);
                    float da = Flat(a, source), db = Flat(b, source);
                    if (da < 7f || da > 11f || db < 16f || !HasPath(a, source, out float way) || way > 16f) continue;
                    Calm();
                    trials++;
                    ZombieHandle one = Zombie(a, YawTo(source, a)), two = Zombie(b, YawTo(source, b));
                    Run(0.5f);
                    Vector3 stood = Seen(two).Position;
                    Sim.Context.Noise.Emit(new NoiseEvent { Position = source, Radius = 12f, Kind = kind, SourceSurvivorId = -1 });
                    bool farMoved = false;
                    float closest = float.MaxValue;
                    Run(30f, () =>
                    {
                        closest = Mathf.Min(closest, Flat(Seen(one).Position, source));
                        farMoved |= Seen(two).Mode != ZombieMode.Idle && Seen(two).Mode != ZombieMode.Wander;
                        return closest < 1.5f;
                    });
                    if (closest < 2f) near++;
                    if (!farMoved) far++;
                    list.Add(new Map { ["near one"] = da, ["came to"] = closest, ["far one"] = db, ["reacted"] = farMoved, ["wandered"] = Flat(Seen(two).Position, stood) });
                }
                Check("AC-16", kind + ": an unseen zombie inside the radius goes to the noise, one outside does not react", trials == 5 && near == 5 && far == 5, list);
            }
        }

        private Vector3 Somewhere(Vector3 around, float radius, System.Random random)
        {
            for (int attempt = 0; attempt < 200; attempt++)
            {
                Vector3 wanted = around + new Vector3(((float)random.NextDouble() * 2f - 1f) * radius, 0f, ((float)random.NextDouble() * 2f - 1f) * radius);
                if (NavMesh.SamplePosition(wanted, out NavMeshHit hit, 0.5f, NavMesh.AllAreas) && hit.position.y < around.y + 0.4f) return hit.position;
            }
            return around;
        }

        /// <summary>A new horde knows where the team was when it appeared and nothing more.</summary>
        private void Forgetful()
        {
            Calm();
            Vector3 market = View.Level.Route[Mathf.Min(5, View.Level.Route.Count - 1)].Position;
            var random = new System.Random(3);
            Vector3 from = market;
            for (int attempt = 0; attempt < 400; attempt++)
            {
                from = Somewhere(market, 25f, random);
                if (Flat(from, market) > 14f && HasPath(from, market, out float way) && way < 40f) break;
            }
            // The team has been here a moment ago; now it is back in the first alley, behind a closed gate.
            ZombieHandle zombie = Zombie(from, YawTo(from, market), SpawnKind.Horde, market);
            float closest = float.MaxValue, knew = 0f;
            bool target = false;
            Run(25f, () =>
            {
                closest = Mathf.Min(closest, Flat(Seen(zombie).Position, market));
                target |= Seen(zombie).TargetSurvivorId >= 0;
                Vector3 last = Seen(zombie).LastKnownPosition;
                if (last != Vector3.zero) knew = Mathf.Max(knew, Flat(last, market));
                return false;
            });
            Check("AC-16", "a zombie of a new horde goes where the team was and does not learn where it went", closest < 2f && !target && knew < 1f,
                new Map { ["started at"] = Flat(from, market), ["came to"] = closest, ["had a target"] = target, ["last known place moved by"] = knew });
        }

        // AC-11, AC-12 ----------------------------------------------------------------------------

        private void Marksmen()
        {
            var random = new System.Random(11);
            int trials = 0, inTime = 0, hidden = 0;
            var late = new List<object>();
            float slowest = 0f, sum = 0f;
            for (int attempt = 0; attempt < 4000 && trials < 100; attempt++)
            {
                int id = 1 + trials % 5;
                float far = View.Survivor(id).Primary.Id == WeaponId.Shotgun ? View.Config.Bot.botFireRangeShotgun - 1f : View.Config.Bot.botFireRangeRifle - 5f;
                Vector3 place = Somewhere(View.Level.Route[random.Next(View.Level.Route.Count)].Position, 8f, random);
                float yaw = (float)random.NextDouble() * 360f, distance = 3f + (float)random.NextDouble() * (far - 3f), aside = (float)random.NextDouble() * 90f - 45f;
                Vector3 wanted = place + Quaternion.Euler(0f, yaw + aside, 0f) * Vector3.forward * distance;
                if (!NavMesh.SamplePosition(wanted, out NavMeshHit hit, 0.5f, NavMesh.AllAreas) || hit.position.y > place.y + 0.4f) continue;
                Vector3 eye = place + Vector3.up * View.Config.Survivor.eyeHeight;
                if (!Sim.Context.World.HasLineOfSight(eye, hit.position + Vector3.up * 1.15f) || !Sim.Context.World.HasLineOfSight(eye, hit.position + Vector3.up * 1.64f)) continue;
                Vector3 behind = place - Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * 2.5f;
                if (!NavMesh.SamplePosition(behind, out NavMeshHit human, 1f, NavMesh.AllAreas) || Flat(human.position, place) < 1.2f) continue;
                Calm();
                trials++;
                Put(id, place);
                Put(0, human.position);
                _orders[id].Yaw = yaw;
                Run(0.6f);
                Runner.SetBrain(id, null);
                ZombieHandle zombie = Zombie(hit.position, yaw);
                int from = _events.Count;
                float visible = 0f, whole = 0f;
                bool Fired() => Count(GameplayEventType.ShotFired, from, e => e.ActorId == id) > 0;
                Run(8f, () =>
                {
                    Vector3 feet = Seen(zombie).Position, self = View.Survivor(id).Position;
                    whole += SimTime.TickSeconds;
                    // The bot walks to its place beside the player and may lose sight of the zombie on the way.
                    if (Mathf.Abs(Mathf.DeltaAngle(View.Survivor(id).Yaw, YawTo(self, feet))) <= View.Config.Bot.botViewAngle * 0.5f && Free(Sim.Context.Eye(id), feet)) visible += SimTime.TickSeconds;
                    return Fired() || visible > 4f;
                });
                if (!Fired() && visible < 2f)
                {
                    // Hidden before two seconds were over: says nothing.
                    trials--;
                    hidden++;
                    continue;
                }
                float seconds = Fired() ? visible : 99f;
                if (seconds <= 2f) inTime++;
                else late.Add(new Map { ["trial"] = trials, ["gun"] = View.Survivor(id).Primary.Id, ["distance"] = distance, ["beside the view"] = aside, ["at"] = place, ["zombie"] = hit.position, ["seconds in sight"] = visible, ["seconds"] = whole, ["fired"] = Fired(), ["command"] = Sim.Context.Runtime[id].Command.Buttons, ["reloading"] = View.Survivor(id).Reloading });
                if (seconds < 90f)
                {
                    slowest = Mathf.Max(slowest, seconds);
                    sum += seconds;
                }
            }
            Check("AC-11", "a bot fires within 2 s at a zombie it can see, in at least 95 of 100 trials all over the level", trials == 100 && inTime >= 95,
                new Map { ["trials"] = trials, ["zombie out of sight too soon"] = hidden, ["in time"] = inTime, ["slowest"] = slowest, ["on average"] = sum / Mathf.Max(1, trials), ["late"] = late });
        }

        private void Walls()
        {
            var random = new System.Random(12);
            int trials = 0, whole = 0, shots = 0;
            float hidden = 0f;
            for (int attempt = 0; attempt < 6000 && trials < 40; attempt++)
            {
                int id = 1 + trials % 5;
                Vector3 place = Somewhere(View.Level.Route[random.Next(View.Level.Route.Count)].Position, 8f, random), other = Somewhere(place, 14f, random);
                if (Flat(place, other) < 4f) continue;
                bool open = false;
                for (int k = 0; k < 9 && !open; k++) open = Free(place + new Vector3(k % 3 - 1f, View.Config.Survivor.eyeHeight, k / 3 - 1f), other);
                if (open) continue;
                Calm();
                trials++;
                Put(id, place);
                StandBeside(place, 1.5f, out Vector3 beside);
                Put(0, beside);
                _orders[id].Yaw = YawTo(place, other);
                Run(0.6f);
                Runner.SetBrain(id, null);
                ZombieHandle zombie = Zombie(other, YawTo(place, other));
                int from = _events.Count;
                bool came = false;
                Run(10f, () =>
                {
                    came = Alive(zombie) && Free(Sim.Context.Eye(id), Seen(zombie).Position);
                    if (!came) hidden += SimTime.TickSeconds;
                    return came;
                });
                if (!came) whole++;
                shots += Count(GameplayEventType.ShotFired, from, e => e.ActorId == id);
            }
            Check("AC-12", "a bot does not fire at a zombie behind a wall in 10 s", trials == 40 && whole >= 20 && shots == 0,
                new Map { ["trials"] = trials, ["hidden for all 10 s"] = whole, ["seconds hidden"] = hidden, ["shots"] = shots });
        }

        private void EmptyGun()
        {
            var story = new List<string>();
            bool good = true;
            foreach (WeaponId gun in new[] { WeaponId.Rifle, WeaponId.Shotgun })
            {
                Calm();
                int id = Owner(gun);
                Put(id, _room);
                StandBeside(_room - Quaternion.Euler(0f, _roomYaw, 0f) * Vector3.forward * 1.5f, 0.5f, out Vector3 behind);
                Put(0, behind);
                Run(0.6f);
                Sim.Context.Survivors[id].Primary.Magazine = 2;
                Runner.SetBrain(id, null);
                for (int i = 0; i < 4; i++) Zombie(Ahead(8f + i, i - 1.5f), _roomYaw);
                int from = _events.Count;
                Run(9f);
                bool empty = false;
                int rounds = 2;
                for (int i = from; i < _events.Count; i++)
                {
                    GameplayEvent e = _events[i];
                    if (e.ActorId != id) continue;
                    if (e.Type == GameplayEventType.ShotFired)
                    {
                        if (e.Param == (byte)gun)
                        {
                            // A shot from an empty magazine would be the fault this looks for.
                            good &= !empty;
                            if (--rounds == 0) empty = true;
                        }
                        story.Add(gun + " bot fires " + (WeaponId)e.Param + " " + SimTime.ToSeconds(e.Tick - _events[from].Tick).ToString("0.0"));
                    }
                    else if (e.Type == GameplayEventType.ReloadStarted || e.Type == GameplayEventType.ReloadFinished || e.Type == GameplayEventType.WeaponSwitched)
                    {
                        story.Add(e.Type + " " + (WeaponId)e.Param + " " + SimTime.ToSeconds(e.Tick - _events[from].Tick).ToString("0.0"));
                        if (e.Type != GameplayEventType.WeaponSwitched && e.Param == (byte)gun)
                        {
                            empty = false;
                            rounds = View.Config.Weapons[(int)gun].magazineSize;
                        }
                    }
                }
                good &= Count(GameplayEventType.ReloadStarted, from, e => e.ActorId == id) > 0;
            }
            Check("AC-12", "a bot with an empty magazine reloads before it goes on firing that gun", good, story.Take(40).ToList());
        }

        // AC-13 -----------------------------------------------------------------------------------

        private void Needs()
        {
            Calm();
            Put(1, _room);
            StandBeside(_room, 2f, out Vector3 beside);
            Put(0, beside);
            Run(0.3f);
            Sim.Context.Survivors[1].Health = 25;
            Runner.SetBrain(1, null);
            int from = _events.Count;
            Run(15f, () => Count(GameplayEventType.Healed, from, e => e.ActorId == 1) > 0);
            bool healed = Count(GameplayEventType.Healed, from, e => e.ActorId == 1 && e.TargetId == 1) == 1;
            Check("AC-13", "a hurt bot with a medkit and nobody near bandages itself", healed, new Map { ["health"] = View.Survivor(1).Health, ["medkits"] = View.Survivor(1).Medkits });

            int tried = 0, fetched = 0, yielded = 0;
            var others = new List<object>();
            bool[] there = Enumerable.Range(0, View.PickupCount).Select(i => View.Pickup(i).Available).ToArray();
            for (int item = 0; item < View.PickupCount; item++)
            {
                if (View.Pickup(item).Kind != PickupKind.AmmoBox || !StandBeside(View.Pickup(item).Position, 4f, out Vector3 place) || !HasPath(place, View.Pickup(item).Position, out float way) || way > 7f) continue;
                tried++;
                foreach (bool humanToo in new[] { false, true })
                {
                    Calm();
                    // Only this one: the boxes of a cabinet lie side by side, and a bot takes the nearest.
                    for (int i = 0; i < View.PickupCount; i++) Sim.Context.Pickups[i].Available = i == item;
                    Put(1, place);
                    StandBeside(place, 1.5f, out Vector3 human);
                    Put(0, human);
                    Run(0.3f);
                    Sim.Context.Survivors[1].Primary.Reserve = (int)(View.Config.Weapons[(int)View.Survivor(1).Primary.Id].reserveMax * 0.1f);
                    if (humanToo) Sim.Context.Survivors[0].Primary.Reserve = (int)(View.Config.Weapons[(int)View.Survivor(0).Primary.Id].reserveMax * 0.2f);
                    Runner.SetBrain(1, null);
                    from = _events.Count;
                    Run(25f, () => Count(GameplayEventType.PickupTaken, from, e => e.ActorId == 1) > 0);
                    bool took = Count(GameplayEventType.PickupTaken, from, e => e.ActorId == 1 && e.TargetId == item) > 0;
                    if (!humanToo && took) fetched++;
                    if (humanToo && !took) yielded++;
                    if (took == humanToo)
                        others.Add(new Map
                        {
                            ["box"] = item, ["at"] = View.Pickup(item).Position, ["the player needs it"] = humanToo, ["taken"] = took, ["the bot started at"] = place, ["way"] = way, ["the bot is at"] = View.Survivor(1).Position,
                            ["the player is at"] = View.Survivor(0).Position, ["action"] = View.Survivor(1).Action, ["reserve"] = View.Survivor(1).Primary.Reserve
                        });
                }
            }
            for (int i = 0; i < View.PickupCount; i++) Sim.Context.Pickups[i].Available = there[i];
            Check("AC-13", "a bot short of ammunition fetches a box nearby, but leaves it to a player who needs it as well", tried > 3 && fetched == tried && yielded == tried,
                new Map { ["boxes tried"] = tried, ["fetched"] = fetched, ["left to the player"] = yielded, ["others"] = others });
        }
    }
}
