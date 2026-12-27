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
    /// Câu Điện against 04-game-design.md 6.2 and 6.3 and the brief of build 5.4: a team that stands close together pays for it.
    /// Whom the current reaches is worked out here once more from the words of the design, not asked from the game.
    /// </summary>
    internal sealed partial class RogueRules
    {
        private const float ShockRange = 10f, ShockJump = 3.5f, ShockCharge = 1.2f, ShockEvery = 5f, ShockTwitch = 0.6f, ShockLast = 3f;
        private const int ShockHurts = 15;

        private Vector3 Feet(ZombieHandle zombie) => _s.Z(zombie).Position;
        private bool IsFull(ZombieHandle zombie, GameplayEvent e, bool last) => e.Type == GameplayEventType.SpecialWindup && e.TargetId == zombie.Slot && e.Param2 == 1 == last;
        private List<GameplayEvent> Arcs(int from = 0) => _s.Log.Skip(from).Where(e => e.Type == GameplayEventType.ShockArc).ToList();
        private int Hurt(int id, DamageSource by) => _s.Log.Where(e => e.Type == GameplayEventType.SurvivorDamaged && e.TargetId == id && e.Param == (byte)by).Sum(e => e.Amount);

        /// <summary>A place on the free way for the zombie, with room behind the first survivor and none of the others near it.</summary>
        private float FarEnd(float needs)
        {
            float far = Mathf.Min(_s.Ahead, needs);
            if (far < needs - 0.01f) throw new InvalidOperationException("The free way is only " + _s.Ahead + " m long, not " + needs + ".");
            for (int id = 0; id < 6; id++)
                if (RogueStage.Flat(_s.Sim.Level.SurvivorSpawns[id].Position, _s.At(far)) < 12f) throw new InvalidOperationException("Those who wait stand near the place of the zombie.");
            return far;
        }

        /// <summary>Survivors one behind the other: the first one so far from the zombie, each of the others so far from the one before.</summary>
        private void Row(float zombieAt, float first, params float[] gaps)
        {
            float at = zombieAt - first;
            _s.Put(0, _s.At(at));
            for (int i = 0; i < gaps.Length; i++) _s.Put(i + 1, _s.At(at -= gaps[i]));
            _s.Ticks(2);
        }

        /// <summary>It is kept in its place until it has charged once and let go.</summary>
        /// <returns>Every link of that discharge, nothing when it did not begin at all or hit nobody.</returns>
        private List<GameplayEvent> Discharge(ZombieHandle cable, Vector3 at, float yaw, out float charge, Action onStart = null)
        {
            int from = _s.Log.Count;
            charge = -1f;
            if (Held(cable, at, yaw, () => _s.Log.Skip(from).Any(e => IsFull(cable, e, false)), ShockEvery + 3f) < 0f) return new List<GameplayEvent>();
            uint start = _s.Log.Skip(from).First(e => IsFull(cable, e, false)).Tick;
            onStart?.Invoke();
            Held(cable, at, yaw, () => _s.Special(cable).Phase != SpecialPhase.Windup, ShockCharge + 2f);
            charge = (_s.Sim.Match.Tick - start) * Tick;
            return Arcs(from);
        }

        /// <summary>Whom the current should reach, in this order: from one to the nearest who is on his feet, closer than 3.5 m and has not had it yet.</summary>
        private List<int> Chain(params int[] first)
        {
            var hit = new List<int>(first);
            for (int last = hit.Last(); ;)
            {
                int next = Enumerable.Range(0, 6).Where(id => !hit.Contains(id) && _s.S(id).Life == LifeState.Healthy && RogueStage.Flat(_s.S(id).Position, _s.S(last).Position) < ShockJump)
                    .OrderBy(id => RogueStage.Flat(_s.S(id).Position, _s.S(last).Position)).DefaultIfEmpty(-1).First();
                if (next < 0) return hit;
                hit.Add(last = next);
            }
        }

        /// <summary>Every arc begins where the one before ended, the first one at the zombie, and ends at the chest of the one who gets it.</summary>
        private bool Joined(List<GameplayEvent> arcs, ZombieHandle cable)
        {
            for (int i = 0; i < arcs.Count; i++)
            {
                Vector3 start = arcs[i].Position, end = start + arcs[i].Direction, feet = _s.S(arcs[i].ActorId).Position;
                bool begins = i == 0 ? RogueStage.Flat(start, Feet(cable)) < 0.6f && start.y - Feet(cable).y > 0.5f : (start - arcs[i - 1].Position - arcs[i - 1].Direction).magnitude < 0.05f;
                if (arcs[i].Param != i || arcs[i].TargetId != cable.Slot || !begins || RogueStage.Flat(end, feet) > 0.3f || end.y - feet.y < 0.6f || end.y - feet.y > 1.7f) return false;
            }
            return true;
        }

        private IEnumerator CableNumbers()
        {
            yield return _s.Begin(Setup(601));
            _s.Calm();
            _s.Put(0, _s.At(0f));
            float far = FarEnd(16f);
            ZombieHandle cable = _s.Zombie(_s.At(far), _s.Yaw + 180f, SpecialKind.Cable);
            _s.Ticks(2);
            int health = _s.Z(cable).Health, i = 0;
            float speed = 0f;
            Vector3 was = Feet(cable);
            _s.Until(() =>
            {
                if (++i % 12 == 0)
                {
                    speed = Mathf.Max(speed, RogueStage.Flat(Feet(cable), was) / (12f * Tick));
                    was = Feet(cable);
                }
                return _s.Log.Any(e => IsFull(cable, e, false));
            }, 8f);
            GameplayEvent told = _s.Log.FirstOrDefault(e => IsFull(cable, e, false));
            float stops = RogueStage.Flat(Feet(cable), _s.S(0).Position);
            Vector3 stood = Feet(cable);
            _s.Until(() => _s.Count(GameplayEventType.ShockArc) > 0, 3f);
            float moved = RogueStage.Flat(Feet(cable), stood);
            GameplayEvent hit = _s.Log.FirstOrDefault(e => e.Type == GameplayEventType.SurvivorDamaged);
            float charge = hit.Tick > 0 ? (hit.Tick - told.Tick) * Tick : -1f;
            int left = _s.S(0).Health;
            _s.Run(6f);
            uint[] starts = _s.Log.Where(e => IsFull(cable, e, false)).Select(e => e.Tick).ToArray();
            float every = starts.Length > 1 ? (starts[1] - starts[0]) * Tick : -1f;
            bool onlyCurrent = _s.Log.Where(e => e.Type == GameplayEventType.SurvivorDamaged).All(e => e.Param == (byte)DamageSource.Shock);
            _s.Check("RT-06 cable", "300 health, walks 3.6 m/s, stops 10 m from somebody it sees", health == 300 && RogueStage.Close(speed, 3.6f, 0.12f) && stops <= ShockRange + 0.01f && stops > ShockRange - 0.6f,
                Say("health", health, "speed", speed, "stops at", stops));
            _s.Check("RT-06 cable", "stands and charges for 1.2 s, says so, then takes 15 health; the next charge begins 5 s after the last one; it never hits by hand",
                told.ActorId == 0 && told.Param == (byte)SpecialKind.Cable && Close(told.Value, ShockCharge) && Close(charge, ShockCharge) && moved < 0.05f && left == 100 - ShockHurts && RogueStage.Close(every, ShockEvery, 0.2f) && onlyCurrent,
                Say("told", told.Value, "charge", charge, "moved", moved, "health left", left, "every", every, "only current", onlyCurrent));

            // In the dry it does not begin beyond its range.
            _s.Calm();
            _s.Put(0, _s.At(0f));
            cable = _s.Zombie(_s.At(10.6f), _s.Yaw + 180f, SpecialKind.Cable);
            float began = Held(cable, _s.At(10.6f), _s.Yaw + 180f, () => _s.Log.Any(e => IsFull(cable, e, false)), 7f);

            // Whoever leaves while it charges is safe.
            var left2 = new List<string>();
            bool safe = true;
            foreach (string way in new[] { "steps behind a wall", "runs out of its range" })
            {
                _s.Calm();
                float at = way.Contains("wall") ? 6f : 9.6f;
                _s.Put(0, _s.At(far - at));
                cable = _s.Zombie(_s.At(far), _s.Yaw + 180f, SpecialKind.Cable);
                Vector3 to = _s.At(far - 11.2f);
                if (way.Contains("wall") && !BehindAWall(_s.At(far), 4f, 9f, out to)) throw new InvalidOperationException("No wall to step behind.");
                List<GameplayEvent> arcs = Discharge(cable, _s.At(far), _s.Yaw + 180f, out float full, () => _s.Put(0, to));
                safe &= Close(full, ShockCharge) && arcs.Count == 0 && _s.S(0).Health == 100 && _s.Special(cable).Phase == SpecialPhase.Active;
                left2.Add(Say(way + ":", "charge", full, "arcs", arcs.Count, "health", _s.S(0).Health));
            }
            _s.Check("RT-06 cable", "nobody within 10 m and it does not begin; who steps behind a wall or out of its range while it charges is not hit", began < 0f && safe, Say("began at 10.6 m", began, "|", string.Join(" | ", left2)));
        }

        private IEnumerator CableChain()
        {
            yield return _s.Begin(Setup(602));
            float far = FarEnd(17f);
            Vector3 there = _s.At(far);
            var told = new List<string>();
            bool right = true;
            // The words of the design, one arrangement for each: who is in the way of the current, and who should get it.
            foreach ((string name, float[] gaps, int down, int[] wanted) in new (string, float[], int, int[])[]
            {
                ("one after the other, 3.2 m apart", new[] { 3.2f, 3.2f }, -1, new[] { 0, 1, 2 }),
                ("3.8 m between the second and the third", new[] { 3.2f, 3.8f }, -1, new[] { 0, 1 }),
                ("4 m apart: only the one it stopped for", new[] { 4f, 4f }, -1, new[] { 0 }),
                ("the one in the middle is down", new[] { 2.4f, 2.4f }, 1, new[] { 0 }),
                ("one is down, and the next one near enough", new[] { 1.4f, 1.4f }, 1, new[] { 0, 2 })
            })
            {
                _s.Calm();
                Row(far, 8f, gaps);
                if (down >= 0) _s.Down(down);
                _s.Ticks(2);
                _s.Log.Clear();
                ZombieHandle cable = _s.Zombie(there, _s.Yaw + 180f, SpecialKind.Cable);
                List<GameplayEvent> arcs = Discharge(cable, there, _s.Yaw + 180f, out _);
                int[] got = arcs.Select(a => a.ActorId).ToArray();
                bool hurt = Enumerable.Range(0, 6).All(id => Hurt(id, DamageSource.Shock) == (wanted.Contains(id) ? ShockHurts : 0)) && arcs.All(a => a.Amount == ShockHurts);
                bool untouched = down < 0 || _s.Count(GameplayEventType.SurvivorDamaged, e => e.TargetId == down) == 0;
                bool good = got.SequenceEqual(wanted) && Chain(0).SequenceEqual(wanted) && Joined(arcs, cable) && hurt && untouched;
                right &= good;
                told.Add((good ? "" : "WRONG ") + name + ": " + string.Join(",", got) + " gaps " + string.Join("/", Enumerable.Range(1, gaps.Length).Select(i => RogueStage.Flat(_s.S(i).Position, _s.S(i - 1).Position).ToString("0.00"))) +
                         (hurt ? "" : " wrong damage") + (Joined(arcs, cable) ? "" : " arcs do not join") + (untouched ? "" : " the one on the ground was hit"));
            }
            _s.Check("RT-06 cable", "the current goes on to whoever stands closer than 3.5 m to the last one, passes over those on the ground, and every arc begins where the last one ended", right, string.Join("\n          ", told));

            // All six in one heap: everybody once, no more.
            _s.Calm();
            (float f, float r)[] heap = { (0f, 0f), (0.9f, 0.8f), (0.9f, -0.8f), (-0.9f, 0.8f), (-0.9f, -0.8f), (-1.8f, 0f) };
            for (int id = 0; id < 6; id++) _s.Put(id, _s.At(far - 8f + heap[id].f, heap[id].r));
            _s.Ticks(2);
            _s.Log.Clear();
            ZombieHandle one = _s.Zombie(there, _s.Yaw + 180f, SpecialKind.Cable);
            List<GameplayEvent> all = Discharge(one, there, _s.Yaw + 180f, out _);
            _s.Check("RT-06 cable", "six in a heap get it once each: 15 health, links 0 to 5", all.Count == 6 && all.Select(a => a.ActorId).Distinct().Count() == 6 && Joined(all, one) && Enumerable.Range(0, 6).All(id => _s.S(id).Health == 100 - ShockHurts),
                Say("order", string.Join(",", all.Select(a => a.ActorId)), "links", string.Join(",", all.Select(a => a.Param)), "health", string.Join("/", Enumerable.Range(0, 6).Select(id => _s.S(id).Health))));

            // C04 has its price here.
            _s.Calm();
            Row(far, 8f, 3f);
            _s.Give(0, CardId.C04);
            one = _s.Zombie(there, _s.Yaw + 180f, SpecialKind.Cable);
            _s.Log.Clear();
            all = Discharge(one, there, _s.Yaw + 180f, out _);
            _s.Check("RT-05 C04", "bare feet: the current takes 30 instead of 15, and only from the one who has the card", _s.S(0).Health == 70 && _s.S(1).Health == 85 && all.Count == 2 && all[0].Amount == 30, Say("with", _s.S(0).Health, "without", _s.S(1).Health));
        }

        private IEnumerator CableRainAndLight()
        {
            yield return _s.Begin(Setup(603));
            var rain = With(1, RouteMark.Rain, _s.Sim.Config.Run);
            var dry = With(1, RouteMark.Familiar, _s.Sim.Config.Run);
            var told = new List<string>();
            bool right = true;
            foreach (bool wet in new[] { true, false })
            {
                yield return _s.Begin(wet ? StageOf(rain.run, 1, rain.choices) : StageOf(dry.run, 1, dry.choices));
                // The rain takes a while to begin.
                _s.Run(_s.Sim.Config.Run.rainFadeSeconds + 1f);
                foreach (float metres in new[] { 14.4f, 15.6f })
                {
                    _s.Calm();
                    if (_s.Ahead < metres) throw new InvalidOperationException("The free way is only " + _s.Ahead + " m long.");
                    Vector3 there = _s.At(metres);
                    _s.Put(0, _s.At(0f));
                    // Next to it on the far side would be out of the way; behind him as far as there is room.
                    if (!_s.Spot(_s.S(0).Position, 3.7f, 4.4f, out Vector3 near)) throw new InvalidOperationException("No place for the second one.");
                    _s.Put(1, near);
                    _s.Ticks(2);
                    ZombieHandle cable = _s.Zombie(there, _s.Yaw + 180f, SpecialKind.Cable);
                    List<GameplayEvent> arcs = Discharge(cable, there, _s.Yaw + 180f, out float charge);
                    int[] got = arcs.Select(a => a.ActorId).ToArray();
                    // The second one may be nearer to it than the first; one of them, never both.
                    bool good = wet && metres < 15f ? got.Length == 1 : charge < 0f || RogueStage.Flat(near, there) < (wet ? 15f : 10f);
                    right &= good;
                    told.Add(Say(wet ? "rain" : "dry", metres, "m:", charge < 0f ? "does not begin" : "hits " + string.Join(",", got), "second one", RogueStage.Flat(near, _s.S(0).Position), "m away", good ? "" : "WRONG"));
                }
            }
            _s.Check("RT-06 cable", "in a downpour it reaches 15 m instead of 10; the jump from one to the next is not longer", right, string.Join("\n          ", told));

            // In front of the boss: the light protects.
            yield return Fight(604);
            Vector3 centre = Ring(0).Center;
            Vector3 inside = default, outside = default, post = default;
            bool found = false;
            for (int turn = 0; turn < 24 && !found; turn++)
            {
                Vector3 way = Quaternion.Euler(0f, turn * 15f, 0f) * Vector3.forward;
                Vector3 On(float metres)
                {
                    Vector3 wanted = centre + way * metres;
                    return _s.Sim.Context.Nav.TrySample(wanted, 0.4f, out Vector3 on) && RogueStage.Flat(on, wanted) < 0.35f ? on : Vector3.zero;
                }
                inside = On(3.7f);
                outside = On(6.2f);
                post = On(12.2f);
                found = inside != Vector3.zero && outside != Vector3.zero && post != Vector3.zero && _s.Sim.Context.World.HasLineOfSight(post + Vector3.up * 1.6f, outside + Vector3.up * 1.5f) &&
                        _s.Sim.Context.World.HasLineOfSight(post + Vector3.up * 1.6f, inside + Vector3.up * 1.5f);
            }
            if (!found) throw new InvalidOperationException("No free line through the edge of the ring.");
            AtSwitch(0);
            Throw(0, Away);
            _s.Put(0, inside);
            _s.Put(1, outside);
            ZombieHandle there2 = _s.Zombie(post, RogueStage.YawTo(post, centre), SpecialKind.Cable);
            _s.Ticks(1);
            var hits = new List<string>();
            bool light = true;
            foreach (bool lit in new[] { true, false })
            {
                if (!lit) _s.Until(() => { PutHim(Away, 0f); Hold(there2, post, 0f); return Light(0) != CircleMode.Powered; }, 12f);
                _s.S(0).Health = _s.S(1).Health = 100;
                int from = _s.Log.Count;
                _s.Until(() => { PutHim(Away, 0f); Hold(there2, post, 0f); return Arcs(from).Count > 0; }, 8f);
                bool power = Light(0) == CircleMode.Powered;
                int[] got = Arcs(from).Select(a => a.ActorId).ToArray();
                light &= power == lit && got.SequenceEqual(lit ? new[] { 1 } : new[] { 1, 0 }) && _s.S(0).Health == (lit ? 100 : 85) && _s.S(1).Health == 85;
                hits.Add(Say(lit ? "with power:" : "dark:", string.Join(",", got), "health inside", _s.S(0).Health, "outside", _s.S(1).Health, power == lit ? "" : "(the ring was not " + (lit ? "lit" : "dark") + ")"));
            }
            _s.Check("RT-06 cable", "whoever stands in a ring of the boss that has power gets no current, not from his neighbour either; without power he does", light, string.Join(" | ", hits));
        }

        private IEnumerator CableIsPushed()
        {
            yield return _s.Begin(Setup(605));
            _s.Calm();
            _s.Put(0, _s.At(0f));
            ZombieHandle cable = _s.Zombie(_s.At(1.5f), _s.Yaw + 180f, SpecialKind.Cable);
            float begins = _s.Until(() => _s.Log.Any(e => IsFull(cable, e, false)), 3f);
            uint first = _s.Log.Where(e => IsFull(cable, e, false)).Select(e => e.Tick).DefaultIfEmpty(0u).First();
            _s.Ticks(30);
            _s.Shove(0, cable);
            bool cut = _s.Special(cable).Phase == SpecialPhase.Active && _s.Z(cable).Mode == ZombieMode.Stagger;
            _s.Run(2f);
            int arcs = Arcs().Count, health = _s.S(0).Health;
            float next = _s.Until(() => _s.Log.Count(e => IsFull(cable, e, false)) > 1, 6f);
            uint second = _s.Log.Where(e => IsFull(cable, e, false)).Select(e => e.Tick).LastOrDefault();
            _s.Check("RT-06 cable", "a push while it charges takes the charge away and makes it stagger; the next one begins no sooner than 5 s after that one", begins >= 0f && cut && arcs == 0 && health == 100 && next >= 0f && (second - first) * Tick >= ShockEvery - 0.05f,
                Say("cut", cut, "arcs", arcs, "health", health, "next after", (second - first) * Tick));

            // Bullets only hurt it.
            _s.Calm();
            _s.Put(0, _s.At(0f));
            cable = _s.Zombie(_s.At(6f), _s.Yaw + 180f, SpecialKind.Cable);
            _s.Until(() => _s.Log.Any(e => IsFull(cable, e, false)), 3f);
            _s.Ticks(20);
            int took = Bullet(cable, HitZone.Body) + Bullet(cable, HitZone.Body) + Bullet(cable, HitZone.Body);
            _s.Ticks(2);
            bool goesOn = _s.Special(cable).Phase == SpecialPhase.Windup && _s.Z(cable).Mode != ZombieMode.Stagger;
            float hit = _s.Until(() => Arcs().Count > 0, 2f);
            _s.Check("RT-06 cable", "bullets hurt it but do not stop the charge", took == 102 && goesOn && hit >= 0f && Close(hit, ShockCharge - 22f * Tick, 0.06f), Say("took", took, "still charging", goesOn, "hits after", hit));
        }

        private IEnumerator CableDies()
        {
            yield return _s.Begin(Setup(606));
            FarEnd(16f);
            _s.Calm();
            // 0 is 2 m away, 1 is 2.8 m away on the other side, 2 is out of the burst but 3 m from 1, 3 is 3.8 m from 0, 4 lies beside it.
            float at = 6f;
            _s.Put(0, _s.At(at - 2f));
            _s.Put(1, _s.At(at + 2.8f));
            _s.Put(2, _s.At(at + 5.8f));
            _s.Put(3, _s.At(at - 5.8f));
            _s.Put(4, _s.At(at, 0.8f));
            _s.Ticks(2);
            _s.Down(4);
            ZombieHandle cable = _s.Zombie(_s.At(at), _s.Yaw + 180f, SpecialKind.Cable);
            // He has the sights on it before it dies; behind it comes an ordinary one.
            for (int i = 0; i < 35; i++)
            {
                _s.Orders[0].Buttons = CommandButtons.Aim;
                _s.Aim(0, Feet(cable) + Vector3.up * 1.15f);
                Hold(cable, _s.At(at), _s.Yaw + 180f);
                _s.Ticks(1);
            }
            ZombieHandle behind = _s.Zombie(_s.At(at + 1.3f), _s.Yaw + 180f);
            _s.Ticks(1);
            for (int id = 0; id < 6; id++) if (id != 4) _s.S(id).Health = 100;
            _s.Log.Clear();
            int kills = _s.S(0).Stats.Kills;
            bool charged = _s.Special(cable).Phase == SpecialPhase.Windup;
            Bullet(cable, HitZone.Body, 0, 500);
            _s.Ticks(1);
            bool twitches = _s.Alive(cable) && _s.Special(cable).Phase == SpecialPhase.Dying;
            GameplayEvent told = _s.Log.FirstOrDefault(e => IsFull(cable, e, true));
            _s.Aim(0, _s.At(at + 1.3f) + Vector3.up * 1.15f);
            _s.Orders[0].Buttons = CommandButtons.Aim | CommandButtons.Fire;
            _s.Ticks(1);
            _s.Orders[0].Buttons = CommandButtons.None;
            _s.Ticks(1);
            bool through = _s.Z(behind).Health < 100 || !_s.Alive(behind);
            string shot = Say("ordinary one behind it has", _s.Z(behind).Health);
            _s.Sim.Context.Horde.Despawn(behind);
            _s.Shove(0, cable);
            bool stands = _s.Special(cable).Phase == SpecialPhase.Dying && _s.Z(cable).Mode != ZombieMode.Stagger;
            _s.Until(() => _s.Count(GameplayEventType.ShockBurst) > 0, 2f);
            GameplayEvent burst = _s.Log.FirstOrDefault(e => e.Type == GameplayEventType.ShockBurst);
            _s.Ticks(2);
            float after = burst.Tick > 0 && told.Tick > 0 ? (burst.Tick - told.Tick) * Tick : -1f;
            List<GameplayEvent> arcs = Arcs();
            string who = string.Join(" ", arcs.OrderBy(a => a.ActorId).Select(a => a.ActorId + ":" + a.Param));
            GameplayEvent[] killed = _s.Log.Where(e => e.Type == GameplayEventType.SpecialKilled).ToArray();
            bool gone = !_s.Alive(cable), once = killed.Length == 1 && killed[0].ActorId == 0 && killed[0].Param == (byte)SpecialKind.Cable && killed[0].Param2 == 1 && _s.Count(GameplayEventType.ZombieKilled, e => e.TargetId == cable.Slot) == 1;
            int credit = _s.S(0).Stats.Kills - kills;
            _s.Check("RT-06 cable", "without health it stands and twitches for 0.6 s and says so; bullets go through it, a push does nothing", twitches && Close(told.Value, ShockTwitch) && Close(after, ShockTwitch) && through && stands,
                Say("twitches", twitches, "was charging", charged, "told", told.Value, "burst after", after, "through", through, "(" + shot + ")", "pushed", stands ? "stands" : "staggers"));
            _s.Check("RT-06 cable", "then it hits everybody on his feet within 3 m for 15, and the current goes on from them; whoever is farther away or lies on the ground gets nothing",
                Close(burst.Value, ShockLast, 0.01f) && who == "0:0 1:0 2:1" && _s.S(0).Health == 85 && _s.S(1).Health == 85 && _s.S(2).Health == 85 && _s.S(3).Health == 100 && _s.Count(GameplayEventType.SurvivorDamaged, e => e.TargetId == 4) == 0,
                Say("who:link", who, "radius", burst.Value, "health", string.Join("/", Enumerable.Range(0, 4).Select(id => _s.S(id).Health)), "distances", string.Join("/", Enumerable.Range(0, 5).Select(id => RogueStage.Flat(_s.S(id).Position, _s.At(at)).ToString("0.0")))));
            _s.Check("RT-06 cable", "one death, for the one who shot it, counted as beaten the right way", gone && once && credit == 1, Say("gone", gone, "events", killed.Length, "kills", credit));

            // Shot from afar it hurts nobody.
            _s.Calm();
            _s.Put(0, _s.At(0f));
            cable = _s.Zombie(_s.At(8f), _s.Yaw + 180f, SpecialKind.Cable);
            _s.Ticks(40);
            _s.S(0).Health = 100;
            _s.Log.Clear();
            Bullet(cable, HitZone.Body, 0, 500);
            _s.Run(1.5f);
            _s.Check("RT-06 cable", "shot 8 m away it bursts and hurts nobody, and the charge it had begun is lost", _s.Count(GameplayEventType.ShockBurst) == 1 && Arcs().Count == 0 && _s.S(0).Health == 100 && !_s.Alive(cable), Say("arcs", Arcs().Count, "health", _s.S(0).Health));
        }

        /// <summary>
        /// What the bots of the design do when they hear it charge: apart, the nearest pushes, the others shoot, and nobody stands
        /// around a dying one. It has more health than they have bullets, so there is something to count.
        /// </summary>
        private IEnumerator CableAndBots()
        {
            int charges = 0, cut = 0, links = 0, heaps = 0, worst = 0;
            var seconds = new List<float>();
            for (int round = 0; round < 3; round++)
            {
                yield return _s.Begin(Setup((ulong)(610 + round)));
                _s.Calm();
                for (int id = 0; id < 6; id++) _s.Put(id, _s.At(-1.5f + id * 0.6f, id % 2 == 0 ? 0.7f : -0.7f));
                for (int id = 0; id < 6; id++) _s.SetBrain(id, null);
                ZombieHandle cable = _s.Zombie(_s.At(Mathf.Min(_s.Ahead, 15f)), _s.Yaw + 180f, SpecialKind.Cable, SpawnKind.Group, _s.At(0f));
                bool charging = false;
                int from = 0;
                // The first seconds they are only surprised.
                _s.Run(50f, () =>
                {
                    if (!_s.Alive(cable)) return true;
                    _s.Body(cable).Health = 5000;
                    for (int id = 0; id < 6; id++) if (_s.S(id).Life == LifeState.Healthy) _s.S(id).Health = 100;
                    bool now = _s.Special(cable).Phase == SpecialPhase.Windup;
                    if (now && !charging) from = _s.Log.Count;
                    if (!now && charging)
                    {
                        int hit = Arcs(from).Count;
                        charges++;
                        links += hit;
                        worst = Mathf.Max(worst, hit);
                        if (hit > 2) heaps++;
                        if (hit == 0 && _s.Z(cable).Mode == ZombieMode.Stagger) cut++;
                    }
                    charging = now;
                    return false;
                });
            }
            float average = charges > 0 ? links / (float)charges : -1f;
            _s.Check("RT-06 cable bots", "six bots against one that does not die: a discharge reaches at most two of them on the average, and some are pushed away", charges >= 15 && average <= 2f && cut > 0,
                Say("charges", charges, "pushed away", cut, "links", links, "average", average, "worst", worst, "with three or more", heaps));

            int trials = 0, burnt = 0, burst = 0;
            for (int round = 0; round < 3; round++)
            {
                yield return _s.Begin(Setup((ulong)(620 + round)));
                for (int i = 0; i < 4; i++)
                {
                    for (int id = 0; id < 6; id++) _s.Obey(id, false);
                    _s.Calm();
                    for (int id = 0; id < 6; id++) _s.Put(id, _s.At(-1.5f + id * 0.6f, id % 2 == 0 ? 0.7f : -0.7f));
                    for (int id = 0; id < 6; id++) _s.SetBrain(id, null);
                    ZombieHandle cable = _s.Zombie(_s.At(9f), _s.Yaw + 180f, SpecialKind.Cable, SpawnKind.Group, _s.At(0f));
                    // It gets to them before it dies.
                    _s.Until(() =>
                    {
                        if (_s.Alive(cable) && _s.Special(cable).Phase != SpecialPhase.Dying) _s.Body(cable).Health = 5000;
                        return !_s.Alive(cable) || Enumerable.Range(0, 6).Min(id => RogueStage.Flat(_s.S(id).Position, Feet(cable))) < 2.8f;
                    }, 12f);
                    if (!_s.Alive(cable)) continue;
                    _s.Log.Clear();
                    Bullet(cable, HitZone.Body, 0, 6000);
                    _s.Until(() => _s.Count(GameplayEventType.ShockBurst) > 0, 2f);
                    _s.Ticks(1);
                    trials++;
                    int hit = Arcs().Count;
                    burst += hit;
                    if (hit > 0) burnt++;
                }
            }
            _s.Check("RT-06 cable bots", "they get out of the 3 m around a dying one: in most cases nobody is hit", trials >= 8 && burnt <= trials / 3, Say("trials", trials, "with somebody hit", burnt, "hits", burst));
        }
    }
}
#endif
