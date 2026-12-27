#if QA_ROGUE
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Qa
{
    /// <summary>
    /// A match on the real level whose six survivors wait for orders. The checks of cards and special zombies run on it twice:
    /// inside a copy of the build, with the configuration that players get, and outside Unity (.tmp/qa/bench), where the checks
    /// themselves are tried out before there is a build. Everything here goes through the ports of the simulation.
    /// </summary>
    internal abstract class RogueStage
    {
        public const int Team = 6;
        public readonly SurvivorCommand[] Orders = new SurvivorCommand[Team];
        /// <summary>All events since the match began or since the last Calm.</summary>
        public readonly List<GameplayEvent> Log = new List<GameplayEvent>();
        /// <summary>Right after every step, with its events in Sim.Events. For whoever has to look at the state of that very step.</summary>
        public Action EachStep;
        private readonly HashSet<(int, int)> _mine = new HashSet<(int, int)>();
        private readonly Vector3[] _corners = new Vector3[64];

        public abstract MatchSimulation Sim { get; }
        public abstract void SetBrain(int id, ISurvivorBrain brain);
        public abstract void Check(string code, string what, bool ok, object evidence = null);
        /// <summary>A new match that has not made its first step and that nobody else steps.</summary>
        protected abstract IEnumerator NewMatch(MatchSetup setup);
        /// <summary>One step; its events go to Log.</summary>
        protected abstract void StepOnce();

        /// <summary>
        /// Since build 5.1 the zombies a team ran past come to the stand. Nobody clears a way in these checks, so that is off except
        /// where it is what is looked at.
        /// </summary>
        public bool Debts;
        protected const string NoDebts = "Boss.wayZombies?=0;Run.stages.0.wayZombies?=0;Run.stages.1.wayZombies?=0;Run.stages.2.wayZombies?=0;Run.stages.3.wayZombies?=0";

        /// <summary>
        /// Since build 5.5 everybody starts with the card of his job and picks nothing. The rules of the three opening cards are the
        /// same ones as before without them, so jobs are off here except where they are what is looked at.
        /// </summary>
        public bool Jobs;
        protected string Before => (Debts ? "" : NoDebts + ";") + (Jobs ? "" : "Roguelite.jobs?=0");

        public IMatchView View => Sim;
        /// <summary>A place in the first area with a long free way ahead and some space around it, away from where the others wait.</summary>
        public Vector3 Room { get; private set; }
        public float Yaw { get; private set; }
        public float Ahead { get; private set; }
        public ref SurvivorState S(int id) => ref Sim.Context.Survivors[id];
        public HandState Hand(int id) => Sim.Cards.Hand(id);
        public TeamCardState TeamCards => Sim.Cards.Team;
        public static uint Bit(CardId card) => 1u << (int)card;
        public bool Owns(int id, CardId card) => (Hand(id).Owned & Bit(card)) != 0u;

        /// <summary>Survivor 0 is the player unless others are named.</summary>
        public IEnumerator Begin(MatchSetup setup = null, params int[] humans)
        {
            yield return NewMatch(setup ?? new MatchSetup { Seed = 7, HumanPrimary = WeaponId.Rifle });
            Log.Clear();
            _mine.Clear();
            KeepAll = false;
            EachStep = null;
            for (int id = 0; id < Team; id++)
            {
                _parked[id] = false;
                Orders[id] = new SurvivorCommand { Yaw = S(id).Yaw };
                Obey(id, humans.Length == 0 ? id == 0 : humans.Contains(id));
            }
            if (!FindRoom()) throw new InvalidOperationException("No free place in the first area.");
        }

        public void Obey(int id, bool human)
        {
            int self = id;
            SetBrain(id, new Obedient(() => Orders[self], human));
        }

        private sealed class Obedient : ISurvivorBrain
        {
            private readonly Func<SurvivorCommand> _order;
            public Obedient(Func<SurvivorCommand> order, bool human) { _order = order; IsHuman = human; }
            public bool IsHuman { get; }
            public void OnAttached(int survivorId) { }
            public void OnDetached() { }
            public SurvivorCommand Think(in BrainContext ctx) => _order();
        }

        // Time ------------------------------------------------------------------------------------

        public void Ticks(int count, Func<bool> stop = null)
        {
            for (int i = 0; i < count && (stop == null || !stop()); i++)
            {
                StepOnce();
                EachStep?.Invoke();
                Sweep(false);
                // Bots that are left behind get carried to the player; the ones that wait here must stay out of the way.
                for (int id = 0; id < Team; id++) if (_parked[id] && Flat(S(id).Position, Sim.Level.SurvivorSpawns[id].Position) > 1f) Move(id, Sim.Level.SurvivorSpawns[id].Position);
            }
        }

        public void Run(float seconds, Func<bool> stop = null) => Ticks(Mathf.RoundToInt(seconds * SimTime.TicksPerSecond), stop);

        /// <summary>Seconds until something is true, -1 when it does not happen in time.</summary>
        public float Until(Func<bool> done, float most)
        {
            uint from = Sim.Match.Tick;
            Run(most, done);
            return done() ? SimTime.ToSeconds(Sim.Match.Tick - from) : -1f;
        }

        // The cast --------------------------------------------------------------------------------

        /// <summary>Everything as at the start of a match, without cards and turns: nobody hurt, no zombies, the others far away.</summary>
        public void Calm(WeaponId primary = WeaponId.Rifle)
        {
            Sweep(true);
            for (int id = 0; id < Team; id++)
            {
                ref SurvivorState s = ref S(id);
                s.Life = LifeState.Healthy;
                s.Health = Sim.Config.Survivor.maxHealth;
                s.Medkits = Sim.Config.Survivor.startMedkits;
                s.BleedoutLeft = s.InvulnerableLeft = s.ShoveCooldown = s.EquipLeft = s.ReloadLeft = s.ActionProgress = 0f;
                s.ReviverId = -1;
                s.Action = HoldAction.None;
                s.Active = WeaponSlot.Primary;
                s.Reloading = false;
                s.Stats.TimesDowned = 0;
#if QA_RUN
                s.Push = Vector3.zero;
                s.PushLeft = 0f;
#endif
                Arm(id, primary);
                ref HandState hand = ref Sim.Context.Cards.HandOf(id);
                hand = new HandState { RerollsLeft = hand.RerollsLeft };
                Orders[id] = new SurvivorCommand { Yaw = Yaw };
                Move(id, Sim.Level.SurvivorSpawns[id].Position);
                _parked[id] = true;
            }
            TeamField.SetValue(Sim.Context.Cards, new TeamCardState { VoteLeft = -1f, OpenedCabinets = TeamCards.OpenedCabinets });
            Ticks(3);
            Log.Clear();
        }

        private static readonly System.Reflection.FieldInfo TeamField =
            typeof(CardSystem).GetField("_team", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);

        public void Arm(int id, WeaponId primary)
        {
            WeaponConfig weapon = Sim.Config.Weapons[(int)primary], pistol = Sim.Config.Weapons[(int)WeaponId.Pistol];
            S(id).Primary = new WeaponState { Id = primary, Magazine = weapon.magazineSize, Reserve = weapon.reserveStart };
            S(id).Pistol = new WeaponState { Id = WeaponId.Pistol, Magazine = pistol.magazineSize, Reserve = pistol.reserveStart };
        }

        public void Give(int id, params CardId[] cards)
        {
            foreach (CardId card in cards) Sim.Context.Cards.Give(id, card);
        }

        private readonly bool[] _parked = new bool[Team];

        public void Put(int id, Vector3 feet)
        {
            _parked[id] = false;
            Move(id, feet);
        }

        private void Move(int id, Vector3 feet)
        {
            Sim.Context.Motors[id].Teleport(feet);
            ref SurvivorState s = ref S(id);
            s.Position = s.PrevPosition = feet;
            s.Velocity = Vector3.zero;
        }

        /// <summary>A place around the room, measured along the free way: forward and to the right.</summary>
        public Vector3 At(float forward, float right = 0f)
        {
            Vector3 wanted = Room + Quaternion.Euler(0f, Yaw, 0f) * new Vector3(right, 0f, forward);
            return Sim.Context.Nav.TrySample(wanted, 0.5f, out Vector3 on) ? on : wanted;
        }

        /// <summary>A walkable place in the same area at a distance between two numbers, as the crow flies.</summary>
        public bool Spot(Vector3 from, float least, float most, out Vector3 feet)
        {
            for (float distance = (least + most) * 0.5f, i = 0; i < 9; i++)
            {
                float radius = distance + (most - least) * 0.45f * (i % 2 == 0 ? i : -i) / 9f;
                for (int step = 0; step < 48; step++)
                {
                    Vector3 wanted = from + Quaternion.Euler(0f, step * 7.5f, 0f) * Vector3.forward * radius;
                    if (!Sim.Context.Nav.TrySample(wanted, 0.4f, out feet) || Mathf.Abs(feet.y - from.y) > 0.3f) continue;
                    float real = Flat(feet, from);
                    if (real >= least && real <= most && Sim.Context.Nav.TryPath(feet, from, _corners, out _, out bool complete) && complete) return true;
                }
            }
            feet = from;
            return false;
        }

        /// <summary>A walkable place from which a hand reaches a thing. The thing itself, say the radio on its table, is not walkable.</summary>
        public bool Beside(Vector3 thing, float least, float most, out Vector3 feet)
        {
            feet = new Vector3(thing.x, 0f, thing.z);
            Vector3 floor = feet;
            float nearest = float.MaxValue;
            for (float radius = least; radius <= most + 0.4f; radius += 0.1f)
            {
                for (int step = 0; step < 48; step++)
                {
                    Vector3 wanted = floor + Quaternion.Euler(0f, step * 7.5f, 0f) * Vector3.forward * radius;
                    if (!Sim.Context.Nav.TrySample(wanted, 0.3f, out Vector3 place) || Mathf.Abs(place.y - floor.y) > 0.3f) continue;
                    float real = Flat(place, floor);
                    if (real < least || real > most || real >= nearest) continue;
                    Vector3 eye = place + Vector3.up * 1.5f, front = Vector3.MoveTowards(new Vector3(floor.x, 1.1f, floor.z), eye, 0.5f);
                    if (!Sim.Context.World.HasLineOfSight(eye, front)) continue;
                    nearest = real;
                    feet = place;
                }
            }
            return nearest < float.MaxValue;
        }

        public ZombieHandle Zombie(Vector3 at, float yaw, SpecialKind special = SpecialKind.None, SpawnKind kind = SpawnKind.Initial, Vector3? clue = null)
        {
            var request = new SpawnRequest
            {
                Kind = kind, Position = at, Yaw = yaw, ChaseSpeed = special == SpecialKind.None ? Sim.Config.Zombie.chaseSpeed : 1f, Variant = 1,
                HasClue = clue.HasValue, Clue = clue ?? Vector3.zero, Special = special
            };
            if (!Sim.Context.Horde.TrySpawn(request, out ZombieHandle handle)) throw new InvalidOperationException("The horde takes no " + special + ".");
            _mine.Add((handle.Slot, handle.Generation));
            return handle;
        }

        /// <summary>One that the match has brought itself may stay as well.</summary>
        public void Keep(ZombieHandle zombie) => _mine.Add((zombie.Slot, zombie.Generation));

        /// <summary>For checks about who comes: nobody is taken out of the match.</summary>
        public bool KeepAll;

        /// <summary>Only the zombies of the checks may stay, and the boss: who takes his body away has beaten him.</summary>
        public void Sweep(bool all)
        {
            IZombieHordeCombat horde = Sim.Context.Horde;
            if (all) _mine.Clear();
            if (KeepAll && !all) return;
            for (int slot = 0; slot < horde.Capacity; slot++)
            {
                ZombieState zombie = horde.Get(slot);
                if (zombie.Mode != ZombieMode.Inactive && !_mine.Contains((slot, zombie.Generation)) && !IsBoss(slot)) horde.Despawn(new ZombieHandle((ushort)slot, zombie.Generation));
            }
        }

        private bool IsBoss(int slot)
        {
#if QA_RUN
            int index = Sim.Specials.IndexOf(slot);
            return index >= 0 && Sim.Specials.Get(index).Kind == SpecialKind.Showman;
#else
            return false;
#endif
        }

        public ZombieState Z(ZombieHandle zombie) => Sim.Context.Horde.Get(zombie.Slot);
        private static readonly System.Reflection.FieldInfo HordeField =
            typeof(ZombieHorde).GetField("_data", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        /// <summary>The state itself, to change it for a trial.</summary>
        public ref ZombieState Body(ZombieHandle zombie) => ref ((HordeData)HordeField.GetValue(Sim.Context.Horde)).States[zombie.Slot];
        public bool Alive(ZombieHandle zombie) => Z(zombie).Generation == zombie.Generation && Z(zombie).Mode != ZombieMode.Inactive;
        public SpecialState Special(ZombieHandle zombie)
        {
            int index = Sim.Specials.IndexOf(zombie.Slot);
            return index < 0 ? default : Sim.Specials.Get(index);
        }

        // Orders ----------------------------------------------------------------------------------

        public void Order(int id, CommandButtons buttons, InteractKind kind = InteractKind.None, int target = 0)
        {
            Orders[id].Buttons = buttons;
            Orders[id].InteractKind = kind;
            Orders[id].InteractTargetId = target;
        }

        /// <summary>A new press needs a release first.</summary>
        public void Release(int id)
        {
            Order(id, CommandButtons.None);
            Orders[id].Move = Vector2.zero;
            Ticks(2);
        }

        /// <summary>One press of a card key, with the number of the offer that is open now unless another one is named.</summary>
        public void Card(int id, CardAction action, int number = -1)
        {
            Orders[id].Card = action;
            Orders[id].CardOffer = (byte)(number >= 0 ? number : action >= CardAction.Vote1 ? TeamCards.Offer.Number : Hand(id).Offer.Number);
            Ticks(1);
            Orders[id].Card = CardAction.None;
            Orders[id].CardOffer = 0;
            Ticks(1);
        }

        public void Aim(int id, Vector3 point)
        {
            Vector3 way = point - SurvivorGeometry.EyePosition(S(id), Sim.Config.Survivor);
            Orders[id].Yaw = Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg;
            Orders[id].Pitch = -Mathf.Atan2(way.y, new Vector2(way.x, way.z).magnitude) * Mathf.Rad2Deg;
        }

        public void LookAt(int id, Vector3 point)
        {
            Aim(id, point + Vector3.up * 1.2f);
        }

        public void LookAwayFrom(int id, Vector3 point)
        {
            LookAt(id, point);
            Orders[id].Yaw += 180f;
            Orders[id].Pitch = 0f;
        }

        /// <summary>One shot through the sights at a height above the feet of a zombie. Returns the events of the step in which it left the gun and the next one.</summary>
        public List<GameplayEvent> Shoot(int id, ZombieHandle zombie, float height)
        {
            for (int i = 0; i < 30; i++)
            {
                Orders[id].Buttons = CommandButtons.Aim;
                Aim(id, Z(zombie).Position + Vector3.up * height);
                Ticks(1);
            }
            int from = Log.Count;
            Aim(id, Z(zombie).Position + Vector3.up * height);
            Orders[id].Buttons = CommandButtons.Aim | CommandButtons.Fire;
            Ticks(1);
            Orders[id].Buttons = CommandButtons.Aim;
            Ticks(1);
            return Log.Skip(from).ToList();
        }

        public void Shove(int id, ZombieHandle zombie)
        {
            LookAt(id, Z(zombie).Position);
            Ticks(1);
            Orders[id].Buttons = CommandButtons.Shove;
            Ticks(1);
            Orders[id].Buttons = CommandButtons.None;
            Ticks(1);
        }

        public DamageResult Hit(int id, int amount, Vector3 direction = default, int by = -1) =>
            Sim.Damage.DamageSurvivor(id, new DamageInfo { Source = DamageSource.Zombie, SourceId = by, Amount = amount, Direction = direction });

        public void Down(int id) => Sim.Damage.DamageSurvivor(id, new DamageInfo { Source = DamageSource.Debug, SourceId = -1, Amount = 1000 });

        public void Kill(int id)
        {
            if (S(id).Life == LifeState.Healthy) Down(id);
            for (int i = 0; i < 200 && S(id).Life != LifeState.Dead; i++) Hit(id, 1);
        }

        /// <summary>The gate stands open at once, without a horde.</summary>
        public void OpenGate(int gate)
        {
            ref GateState state = ref Sim.Context.Gates[gate];
            state.Mode = GateMode.Open;
            state.Progress = 1f;
            Sim.Context.GateWorld.Apply(state);
            Ticks(2);
        }

        // Reading the log -------------------------------------------------------------------------

        public int Count(GameplayEventType type, Func<GameplayEvent, bool> match = null) => Log.Count(e => e.Type == type && (match == null || match(e)));
        public int Rejections(RejectReason reason, int id = -1) =>
            Log.Count(e => e.Type == GameplayEventType.CommandRejected && e.Param == (byte)reason && (id < 0 || e.ActorId == id));
        public static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;
        public static float YawTo(Vector3 from, Vector3 to) => Mathf.Atan2(to.x - from.x, to.z - from.z) * Mathf.Rad2Deg;
        public static bool Close(float value, float wanted, float tolerance) => Mathf.Abs(value - wanted) <= tolerance;

        // A place ---------------------------------------------------------------------------------

        private bool FindRoom()
        {
            float best = 0f;
            for (int node = 0; node < Sim.Level.Route.Count && Sim.Level.Route[node].Interact == InteractKind.None; node++)
            for (float x = -12f; x <= 12f; x += 1.5f)
            for (float z = -12f; z <= 12f; z += 1.5f)
            {
                Vector3 wanted = Sim.Level.Route[node].Position + new Vector3(x, 0f, z);
                if (!Sim.Context.Nav.TrySample(wanted, 0.4f, out Vector3 spot) || spot.y > Sim.Level.Route[node].Position.y + 0.3f) continue;
                if (MatchLayout.RegionOf(Sim.Level, spot) != 0 || Sim.Level.SurvivorSpawns.Any(p => Flat(p.Position, spot) < 13f)) continue;
                for (int turn = 0; turn < 8; turn++)
                {
                    float yaw = turn * 45f, ahead = Free(spot, yaw, 22f);
                    if (ahead < 8f) continue;
                    float around = Mathf.Min(Free(spot, yaw + 180f, 4f), Mathf.Min(Free(spot, yaw + 90f, 2.5f), Free(spot, yaw - 90f, 2.5f)) * 1.6f);
                    float score = ahead + 3f * around;
                    if (score <= best) continue;
                    best = score;
                    Room = spot;
                    Yaw = yaw;
                    Ahead = ahead;
                }
            }
            return best > 0f;
        }

        /// <summary>How far one can walk and see straight ahead.</summary>
        private float Free(Vector3 from, float yaw, float most)
        {
            Vector3 way = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward, eye = Vector3.up * 1f;
            for (float far = 0.5f; far <= most; far += 0.5f)
            {
                Vector3 wanted = from + way * far;
                if (!Sim.Context.Nav.TrySample(wanted, 0.2f, out Vector3 on) || Flat(on, wanted) > 0.1f || Mathf.Abs(on.y - from.y) > 0.2f ||
                    !Sim.Context.World.HasLineOfSight(from + eye, on + eye)) return far - 0.5f;
            }
            return most;
        }
    }
}
#endif
