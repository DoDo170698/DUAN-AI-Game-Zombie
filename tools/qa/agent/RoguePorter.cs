#if QA_CABLE
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Qa
{
    /// <summary>
    /// Gánh against 04-game-design.md 6.2 and 6.3 and the brief of build 5.4: it breaks up a team that holds a narrow place.
    /// Where its baskets hang is written here from the brief; the shots at them go through a real gun.
    /// </summary>
    internal sealed partial class RogueRules
    {
        /// <summary>From the feet, right, up and ahead: where the model carries them (special_porter_carry.json).</summary>
        private static readonly Vector3[] Baskets = { new Vector3(0.756f, 0.62f, 1.10f), new Vector3(-0.563f, 0.62f, -0.784f) };
        private const float SweepReach = 2.6f, SweepWarning = 0.7f, SweepEvery = 4f, ThrownFar = 3f;
        private const int BasketHealth = 200, SweepHurts = 15;

        /// <param name="basket">0 in front, 1 behind.</param>
        private Vector3 Basket(ZombieHandle porter, int basket) =>
            Feet(porter) + Quaternion.Euler(0f, _s.Z(porter).Yaw, 0f) * Baskets[basket];

        private static bool Braces(ZombieHandle zombie, GameplayEvent e) => e.Type == GameplayEventType.SpecialWindup && e.TargetId == zombie.Slot;

        /// <summary>One shot through the sights at a place that moves with the zombie, which is kept where it is.</summary>
        private GameplayEvent[] ShootAt(int id, ZombieHandle zombie, Vector3 at, float yaw, Func<Vector3> point)
        {
            for (int i = 0; i < 30; i++)
            {
                Hold(zombie, at, yaw);
                _s.Orders[id].Buttons = CommandButtons.Aim;
                _s.Aim(id, point());
                _s.Ticks(1);
            }
            int from = _s.Log.Count;
            Hold(zombie, at, yaw);
            _s.Aim(id, point());
            _s.Orders[id].Buttons = CommandButtons.Aim | CommandButtons.Fire;
            _s.Ticks(1);
            _s.Orders[id].Buttons = CommandButtons.Aim;
            _s.Ticks(1);
            return _s.Log.Skip(from).ToArray();
        }

        /// <summary>How far the floor goes on from here in one direction, 3.2 m at the most.</summary>
        private float Free(Vector3 from, Vector3 way)
        {
            way.y = 0f;
            way.Normalize();
            float room = 0f;
            while (room < 3.2f && _s.Sim.Context.Nav.TrySample(from + way * (room + 0.1f), 0.3f, out Vector3 on) && RogueStage.Flat(on, from + way * (room + 0.1f)) < 0.05f) room += 0.1f;
            return room;
        }

        private IEnumerator PorterNumbers()
        {
            yield return _s.Begin(Setup(631));
            _s.Calm();
            _s.Put(0, _s.At(0f));
            float far = Mathf.Min(_s.Ahead, 9f);
            ZombieHandle porter = _s.Zombie(_s.At(far), _s.Yaw + 180f, SpecialKind.Porter);
            _s.Ticks(2);
            int health = _s.Z(porter).Health, front = _s.Special(porter).PartHealth, rear = _s.Special(porter).OtherPartHealth, i = 0;
            float speed = 0f;
            Vector3 was = Feet(porter);
            _s.Until(() =>
            {
                if (++i % 12 == 0)
                {
                    speed = Mathf.Max(speed, RogueStage.Flat(Feet(porter), was) / (12f * Tick));
                    was = Feet(porter);
                }
                return _s.Log.Any(e => Braces(porter, e));
            }, 8f);
            _s.Check("RT-06 porter", "900 health and two baskets of 200, walks 2.6 m/s", health == 900 && front == BasketHealth && rear == BasketHealth && RogueStage.Close(speed, 2.6f, 0.1f), Say("health", health, "baskets", front, rear, "speed", speed));

            GameplayEvent told = _s.Log.FirstOrDefault(e => Braces(porter, e));
            float reach = RogueStage.Flat(Feet(porter), _s.S(0).Position);
            Vector3 stood = Feet(porter), from = _s.S(0).Position;
            _s.Until(() => _s.Count(GameplayEventType.PorterSweep) > 0, 2f);
            GameplayEvent sweep = _s.Log.FirstOrDefault(e => e.Type == GameplayEventType.PorterSweep), thrown = _s.Log.FirstOrDefault(e => e.Type == GameplayEventType.SurvivorThrown);
            float warning = sweep.Tick > 0 ? (sweep.Tick - told.Tick) * Tick : -1f, moved = RogueStage.Flat(Feet(porter), stood);
            int left = _s.S(0).Health;
            float flight = _s.Until(() => _s.S(0).PushLeft <= 0f, 2f);
            _s.Ticks(2);
            float flew = RogueStage.Flat(_s.S(0).Position, from), away = Mathf.Abs(Mathf.DeltaAngle(RogueStage.YawTo(Feet(porter), from), RogueStage.YawTo(from, _s.S(0).Position)));
            _s.Run(6f, () => _s.Log.Count(e => Braces(porter, e)) > 1);
            uint[] starts = _s.Log.Where(e => Braces(porter, e)).Select(e => e.Tick).ToArray();
            float every = starts.Length > 1 ? (starts[1] - starts[0]) * Tick : -1f;
            _s.Check("RT-06 porter", "with somebody within 2.6 m it stands and braces for 0.7 s, says so, then sweeps: 15 health and three metres straight away from it",
                reach <= SweepReach + 0.01f && Close(told.Value, SweepWarning) && Close(warning, SweepWarning) && moved < 0.05f && left == 100 - SweepHurts && Hurt(0, DamageSource.Sweep) >= SweepHurts && RogueStage.Close(flew, ThrownFar, 0.25f) && away < 10f &&
                Close(sweep.Value, SweepReach, 0.01f) && sweep.Amount == 1 && RogueStage.Close(thrown.Value, ThrownFar, 0.25f),
                Say("begins at", reach, "told", told.Value, "warning", warning, "moved", moved, "health left", left, "flew", flew, "said", thrown.Value, "in", flight, "s, off the line", away, "degrees"));
            _s.Check("RT-06 porter", "one sweep every 4 s", RogueStage.Close(every, SweepEvery, 0.3f), Say("every", every));

            // Its load makes it tough.
            _s.Calm();
            _s.Put(0, _s.At(0f));
            Vector3 there = _s.At(1.5f);
            porter = _s.Zombie(there, _s.Yaw + 180f, SpecialKind.Porter);
            _s.Ticks(2);
            int body = Bullet(porter, HitZone.Body) + Bullet(porter, HitZone.Body), head = Bullet(porter, HitZone.Head, 0, 102);
            _s.Ticks(2);
            bool steady = _s.Z(porter).Mode != ZombieMode.Stagger;
            Vector3 at = Feet(porter);
            _s.Shove(0, porter);
            _s.Ticks(6);
            bool stands = _s.Z(porter).Mode != ZombieMode.Stagger && RogueStage.Flat(Feet(porter), at) < 0.35f && _s.Special(porter).Phase != SpecialPhase.Broken;
            _s.Check("RT-06 porter", "with a basket left a bullet in the body takes half, and neither bullets nor a push stop it", body == 34 && steady && stands, Say("two bullets of 34 take", body, "one of 102 in the head", head, "steady", steady, "pushed", stands ? "stands" : "moves"));
        }

        private IEnumerator PorterBasketsBreak()
        {
            yield return _s.Begin(Setup(632));
            var told = new List<string>();
            bool right = true;
            _s.Calm();
            _s.Put(0, _s.At(0f));
            Vector3 there = _s.At(6f);
            int pickups = Enumerable.Range(0, _s.Sim.PickupCount).Count(p => _s.Sim.Pickup(p).Available);
            ZombieHandle porter = _s.Zombie(there, _s.Yaw + 180f, SpecialKind.Porter);
            _s.Ticks(2);
            _s.Log.Clear();
            foreach (int basket in new[] { 0, 1 })
            {
                // The one behind is shot from behind.
                float yaw = _s.Yaw + (basket == 0 ? 180f : 0f);
                int shots = 0, others = 0;
                int Left() => basket == 0 ? _s.Special(porter).PartHealth : _s.Special(porter).OtherPartHealth;
                while (Left() > 0 && shots < 14)
                {
                    int before = Left();
                    GameplayEvent[] events = ShootAt(0, porter, there, yaw, () => Basket(porter, basket));
                    shots++;
                    if (events.Any(e => e.Type == GameplayEventType.SpecialPartHit && e.Param2 != basket) || (before - Left() != 34 && Left() > 0)) others++;
                    if (_s.S(0).Primary.Magazine < 2) _s.Arm(0, WeaponId.Rifle);
                }
                GameplayEvent broken = _s.Log.LastOrDefault(e => e.Type == GameplayEventType.SpecialPartBroken);
                int body = _s.Z(porter).Health;
                SpecialPhase phase = _s.Special(porter).Phase;
                bool good = shots == 6 && others == 0 && body == 900 && _s.Count(GameplayEventType.SpecialPartBroken) == basket + 1 && broken.Param2 == basket && (basket == 0 ? phase != SpecialPhase.Broken : phase == SpecialPhase.Broken);
                right &= good;
                told.Add(Say(basket == 0 ? "in front:" : "behind:", shots, "rifle bullets", others, "of them elsewhere, body", body, "phase", phase, "broken", _s.Count(GameplayEventType.SpecialPartBroken), good ? "" : "WRONG"));
                if (basket == 1) continue;
                int half = Bullet(porter, HitZone.Body);
                right &= half == 17;
                _s.Body(porter).Health = 900;
                told.Add(Say("with one basket a bullet of 34 takes", half));
            }
            _s.Ticks(2);
            _s.Check("RT-06 porter", "six rifle bullets for each basket, aimed at it with a real gun; the body loses nothing; with one basket left it goes on, without any it has lost its pole", right, string.Join(" | ", told));
            _s.Check("RT-06 porter", "what falls out of the baskets can not be picked up", Enumerable.Range(0, _s.Sim.PickupCount).Count(p => _s.Sim.Pickup(p).Available) == pickups);

            // Without its pole.
            _s.Release(0);
            _s.Log.Clear();
            int whole = Bullet(porter, HitZone.Body);
            _s.S(0).Health = 100;
            _s.Until(() => RogueStage.Flat(Feet(porter), _s.S(0).Position) < 1.6f, 8f);
            _s.Log.Clear();
            _s.Shove(0, porter);
            _s.Ticks(1);
            bool falls = _s.Z(porter).Mode == ZombieMode.Stagger;
            Blows(porter, false, out float warning, out int damage, out float interval);
            int sweeps = _s.Count(GameplayEventType.PorterSweep);
            _s.Log.Clear();
            Bullet(porter, HitZone.Body, 0, 5000);
            _s.Ticks(1);
            GameplayEvent dead = _s.Log.LastOrDefault(e => e.Type == GameplayEventType.SpecialKilled);
            _s.Check("RT-06 porter", "without baskets a bullet takes all it has, a push makes it stagger, it hits like an ordinary zombie (10 health after 0.45 s) and sweeps no more; killed now it counts as beaten the right way",
                whole == 34 && falls && damage == 10 && RogueStage.Close(warning, 0.45f, 0.05f) && sweeps == 0 && dead.Param == (byte)SpecialKind.Porter && dead.Param2 == 1,
                Say("bullet", whole, "pushed", falls, "damage", damage, "warning", warning, "interval", interval, "sweeps", sweeps, "countered", dead.Param2));

            _s.Calm();
            _s.Put(0, _s.At(0f));
            porter = _s.Zombie(_s.At(8f), _s.Yaw + 180f, SpecialKind.Porter);
            _s.Ticks(2);
            Bullet(porter, HitZone.Body, 0, 5000);
            _s.Ticks(1);
            dead = _s.Log.LastOrDefault(e => e.Type == GameplayEventType.SpecialKilled);
            _s.Check("RT-06 porter", "killed with its baskets it does not count as beaten the right way", dead.Param == (byte)SpecialKind.Porter && dead.Param2 == 0, Say("countered", dead.Param2));

            // Which of the two one can hit from where: the brief wants somebody behind it for the second one.
            var open = new List<string>();
            _s.Calm();
            _s.Put(0, _s.At(0f));
            foreach (int angle in new[] { 0, 30, 60, 90, 120, 150, 180 })
            {
                porter = _s.Zombie(there, _s.Yaw + 180f + angle, SpecialKind.Porter);
                _s.Ticks(1);
                Hold(porter, there, _s.Yaw + 180f + angle);
                var both = new List<string>();
                foreach (int basket in new[] { 0, 1 })
                {
                    GameplayEvent[] events = ShootAt(0, porter, there, _s.Yaw + 180f + angle, () => Basket(porter, basket));
                    if (events.Any(e => e.Type == GameplayEventType.SpecialPartHit && e.Param2 == basket)) both.Add(basket == 0 ? "front" : "rear");
                }
                open.Add(angle + ": " + (both.Count == 0 ? "none" : string.Join("+", both)));
                _s.Sim.Context.Horde.Despawn(porter);
                _s.Ticks(1);
                _s.Arm(0, WeaponId.Rifle);
            }
            _s.Release(0);
            _s.Check("RT-06 porter", "for the report: which baskets a rifle reaches 6 m away, by how far it is turned away from the shooter in degrees", true, string.Join(", ", open));
        }

        private IEnumerator PorterSweeps()
        {
            yield return _s.Begin(Setup(633));
            // Who is hit: 0 in front, 1 beside it, 2 a little too far away, 3 on the ground, 4 helps him up.
            _s.Calm();
            // Where there is most room beside it: three metres to be thrown, or as much as the street has.
            float at = 0f, room = 0f;
            Vector3 beside = default;
            for (float along = 4f; along <= _s.Ahead - 2.4f && room < 3.1f; along += 0.5f)
                for (int turn = 0; turn < 24; turn++)
                {
                    Vector3 p = _s.At(along) + Quaternion.Euler(0f, turn * 15f, 0f) * Vector3.forward * 1.8f;
                    if (RogueStage.Flat(p, _s.At(along - 1.8f)) < 1.2f || RogueStage.Flat(p, _s.At(along + 2f)) < 1.2f || !_s.Sim.Context.Nav.TrySample(p, 0.2f, out _)) continue;
                    float free = Free(p, p - _s.At(along));
                    if (free > room + 0.05f) (at, room, beside) = (along, free, p);
                }
            if (room < 1f) throw new InvalidOperationException("No room beside it, " + room + " m at the most.");
            Vector3 there = _s.At(at);
            _s.Put(0, _s.At(at - 1.8f));
            _s.Put(1, beside);
            _s.Put(2, _s.At(at - 3.1f));
            _s.Put(3, _s.At(at + 1.9f, -0.4f));
            _s.Put(4, _s.At(at + 2.2f, 0.3f));
            _s.Ticks(2);
            _s.Down(3);
            _s.LookAt(4, _s.S(3).Position);
            _s.Release(4);
            _s.Order(4, CommandButtons.Interact, InteractKind.Revive, 3);
            _s.Ticks(20);
            bool helps = _s.S(4).Action == HoldAction.Revive && _s.S(4).ActionProgress > 0f;
            ZombieHandle porter = _s.Zombie(there, _s.Yaw + 180f, SpecialKind.Porter);
            Vector3[] stood = Enumerable.Range(0, 5).Select(id => _s.S(id).Position).ToArray();
            float[] far = stood.Select(p => RogueStage.Flat(p, there)).ToArray();
            float braces = Held(porter, there, _s.Yaw + 180f, () => _s.Log.Any(e => Braces(porter, e)), 3f);
            _s.Log.Clear();
            Held(porter, there, _s.Yaw + 180f, () => _s.Count(GameplayEventType.PorterSweep) > 0, 2f);
            // He still holds the key; far away from the one on the ground that is worth nothing.
            bool cancelled = _s.Count(GameplayEventType.ReviveCancelled, e => e.ActorId == 4) == 1;
            _s.Run(0.6f, () => { Hold(porter, there, _s.Yaw + 180f); return false; });
            bool letGo = cancelled && _s.S(4).Action == HoldAction.None && _s.S(3).Life == LifeState.Downed;
            float[] flew = Enumerable.Range(0, 5).Select(id => RogueStage.Flat(_s.S(id).Position, stood[id])).ToArray();
            bool[] hit = Enumerable.Range(0, 5).Select(id => _s.Count(GameplayEventType.SurvivorDamaged, e => e.TargetId == id && e.Param == (byte)DamageSource.Sweep) > 0).ToArray();
            int said = _s.Log.Where(e => e.Type == GameplayEventType.PorterSweep).Select(e => e.Amount).FirstOrDefault();
            _s.Check("RT-06 porter", "a sweep hits everybody on his feet within 2.6 m, in front and behind, nobody farther away and nobody on the ground; whoever was helping somebody up has to begin again",
                braces >= 0f && helps && hit.SequenceEqual(new[] { true, true, false, false, true }) && said == 3 && flew[0] > 1f && flew[1] > Mathf.Min(ThrownFar, room) - 0.4f && flew[1] < ThrownFar + 0.3f && flew[4] > 0.5f && flew[2] < 0.05f && flew[3] < 0.05f && letGo,
                Say("room beside it", room, "distances", string.Join("/", far.Select(f => f.ToString("0.0"))), "hit", string.Join("/", hit.Select(h => h ? 1 : 0)), "said", said, "flew", string.Join("/", flew.Select(f => f.ToString("0.0"))), "was helping", helps, "let go", letGo));

            // Time enough to step out: a player notices the brace after a quarter of a second and walks backwards.
            var steps = new List<string>();
            bool fair = true;
            foreach (float reaction in new[] { 0.25f, 0.35f })
            {
                _s.Calm();
                _s.Put(0, _s.At(6f));
                porter = _s.Zombie(_s.At(9.5f), _s.Yaw + 180f, SpecialKind.Porter);
                _s.LookAt(0, _s.At(9.5f));
                _s.Until(() => _s.Log.Any(e => Braces(porter, e)), 6f);
                float begins = RogueStage.Flat(Feet(porter), _s.S(0).Position);
                _s.LookAt(0, Feet(porter));
                _s.Run(reaction);
                _s.Orders[0].Move = new Vector2(0f, -1f);
                _s.Until(() => _s.Count(GameplayEventType.PorterSweep) > 0, 2f);
                float ends = RogueStage.Flat(Feet(porter), _s.S(0).Position);
                _s.Orders[0].Move = Vector2.zero;
                fair &= _s.S(0).Health == 100;
                steps.Add(Say("reaction", reaction, "from", begins, "to", ends, "health", _s.S(0).Health));
            }
            _s.Check("RT-06 porter", "whoever steps back when it braces is out in time, also from where it stops by itself", fair, string.Join(" | ", steps));

            // Behind a corner.
            _s.Calm();
            bool corner = false;
            Vector3 hidden = default;
            for (float x = -14f; x <= 14f && !corner; x += 1f)
                for (float z = -14f; z <= 14f && !corner; z += 1f)
                    corner = _s.Sim.Context.Nav.TrySample(_s.Room + new Vector3(x, 0f, z), 0.4f, out there) && Mathf.Abs(there.y - _s.Room.y) < 0.2f && BehindAWall(there, 1f, 2.3f, out hidden) && Mathf.Abs(hidden.y - there.y) < 0.2f;
            if (corner)
            {
                _s.Put(0, hidden);
                _s.Ticks(1);
                porter = _s.Zombie(there, _s.Yaw, SpecialKind.Porter);
                Held(porter, there, _s.Yaw, () => _s.Count(GameplayEventType.PorterSweep) > 0, 5f);
                _s.Check("RT-06 porter", "a wall between them stops the pole", _s.S(0).Health == 100, Say("distance", RogueStage.Flat(hidden, there), "health", _s.S(0).Health, "sweeps", _s.Count(GameplayEventType.PorterSweep)));
            }
            else _s.Check("RT-06 porter", "a wall between them stops the pole", false, "no corner in the room to try it");

            // Thrown against something: he stops there, as when he walks.
            var walls = new List<string>();
            bool good = true;
            for (float x = 0f; x <= _s.Ahead && walls.Count < 6; x += 1f)
            for (int turn = 0; turn < 8 && walls.Count < 6; turn++)
            {
                Vector3 place = _s.At(x), way = Quaternion.Euler(0f, _s.Yaw + turn * 45f, 0f) * Vector3.forward;
                float space = Free(place, way);
                Vector3 post = place - way * 1.9f;
                if (space < 0.5f || space > 1.9f || !_s.Sim.Context.Nav.TrySample(post, 0.2f, out Vector3 stands) || RogueStage.Flat(stands, post) > 0.1f || !_s.Sim.Context.World.HasLineOfSight(stands + Vector3.up * 1.1f, place + Vector3.up * 1.5f)) continue;
                _s.Calm();
                _s.Put(0, place);
                _s.Ticks(2);
                Vector3 from = _s.S(0).Position;
                float yaw = RogueStage.YawTo(stands, place);
                porter = _s.Zombie(stands, yaw, SpecialKind.Porter);
                Held(porter, stands, yaw, () => _s.Count(GameplayEventType.PorterSweep) > 0, 5f);
                _s.Run(0.8f, () => { Hold(porter, stands, yaw); return false; });
                Vector3 to = _s.S(0).Position;
                float flown = RogueStage.Flat(from, to);
                bool onFloor = _s.Sim.Context.Nav.TrySample(to, 0.3f, out Vector3 floor) && RogueStage.Flat(floor, to) < 0.2f && Mathf.Abs(floor.y - to.y) < 0.3f, free = _s.Sim.Context.World.HasLineOfSight(from + Vector3.up, to + Vector3.up);
                bool fine = onFloor && free && flown <= space + 0.35f && _s.S(0).Health == 85;
                good &= fine;
                walls.Add(Say("room", space, "flew", flown, fine ? "" : "WRONG" + (onFloor ? "" : " off the floor") + (free ? "" : " through a wall") + " health " + _s.S(0).Health));
            }
            _s.Check("RT-06 porter", "with a wall behind him he stops at the wall, on the floor", good && walls.Count >= 3, string.Join(" | ", walls));
        }

        /// <summary>
        /// The design wants a team that splits up: some shoot one basket, some the other, everybody goes back when it is near and steps out when
        /// it braces. What counts is what comes of it.
        /// </summary>
        private IEnumerator PorterAndBots()
        {
            int trials = 0, countered = 0, sweeps = 0, hits = 0, late = 0, downs = 0;
            var lives = new List<float>();
            for (int round = 0; round < 10; round++)
            {
                yield return _s.Begin(Setup((ulong)(640 + round)));
                _s.Calm();
                for (int id = 0; id < 6; id++) _s.Put(id, _s.At(-1.5f + id * 0.6f, id % 2 == 0 ? 0.7f : -0.7f));
                for (int id = 0; id < 6; id++) _s.SetBrain(id, null);
                ZombieHandle porter = _s.Zombie(_s.At(Mathf.Min(_s.Ahead, 16f)), _s.Yaw + 180f, SpecialKind.Porter, SpawnKind.Group, _s.At(0f));
                float lived = _s.Until(() => !_s.Alive(porter), 90f);
                trials++;
                if (lived < 0f) late++;
                else lives.Add(lived);
                if (_s.Log.Any(e => e.Type == GameplayEventType.SpecialKilled && e.Param == (byte)SpecialKind.Porter && e.Param2 == 1)) countered++;
                sweeps += _s.Count(GameplayEventType.PorterSweep);
                hits += _s.Log.Where(e => e.Type == GameplayEventType.PorterSweep).Sum(e => e.Amount);
                downs += _s.Count(GameplayEventType.SurvivorDowned);
            }
            float perSweep = sweeps > 0 ? hits / (float)sweeps : 0f;
            _s.Check("RT-06 porter bots", "six bots break both baskets before they kill it in nine of ten cases, none lives for 90 s, and a sweep hits at most one of them on the average",
                countered >= trials * 9 / 10 && late == 0 && perSweep <= 1f, Say("beaten the right way", countered, "of", trials, "alive after 90 s", late, "lives", string.Join("/", lives.Select(l => l.ToString("0"))), "sweeps", sweeps, "hits a sweep", perSweep, "downs", downs));
        }
    }
}
#endif
