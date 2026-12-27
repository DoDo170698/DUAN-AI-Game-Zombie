#if QA_RUN
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Qa
{
    /// <summary>Ông Gác (GT-01) and pointing at things (GT-02) against 04-game-design.md 4.2, 6.2 and 6.3 and 03-architecture-lat-2-4.md 4.</summary>
    internal sealed partial class RogueRules
    {
        /// <summary>Held where he is, looking one way, whatever he wants.</summary>
        private void Hold(ZombieHandle guard, Vector3 at, float yaw)
        {
            if (!_s.Alive(guard)) return;
            ref ZombieState body = ref _s.Body(guard);
            body.Position = body.PrevPosition = at;
            body.Yaw = yaw;
        }

        private float Held(ZombieHandle guard, Vector3 at, float yaw, Func<bool> done, float most) => _s.Until(() =>
        {
            if (done()) return true;
            Hold(guard, at, yaw);
            return false;
        }, most);

        private bool Whistles() => _s.Count(GameplayEventType.GuardWhistleStarted) > 0;

        /// <summary>A place from which one cannot see somebody who stands at a point.</summary>
        private bool BehindAWall(Vector3 from, float least, float most, out Vector3 feet)
        {
            for (float radius = least; radius <= most; radius += 0.7f)
                for (int step = 0; step < 48; step++)
                    if (_s.Sim.Context.Nav.TrySample(from + Quaternion.Euler(0f, step * 7.5f, 0f) * Vector3.forward * radius, 0.3f, out feet) && Mathf.Abs(feet.y - from.y) < 0.3f &&
                        !_s.Sim.Context.World.HasLineOfSight(from + Vector3.up * 1.6f, feet + Vector3.up * 1.6f) && !_s.Sim.Context.World.HasLineOfSight(from + Vector3.up * 1.6f, feet + Vector3.up)) return true;
            feet = from;
            return false;
        }

        private bool TheGuard(out ZombieHandle guard)
        {
            for (int i = 0; i < _s.Sim.Specials.Capacity; i++)
            {
                SpecialState special = _s.Sim.Specials.Get(i);
                if (special.Kind != SpecialKind.Guard) continue;
                guard = new ZombieHandle(special.Slot, _s.Sim.Context.Horde.Get(special.Slot).Generation);
                return true;
            }
            guard = default;
            return false;
        }

        /// <summary>He stands there from the start and walks up and down.</summary>
        private IEnumerator GuardRound()
        {
            yield return _s.Begin(Setup(400));
            ulong with = 401, without = 401;
            while (SpecialPlan.Choose(with, _s.Sim.Config).Guards == 0) with++;
            while (SpecialPlan.Choose(without, _s.Sim.Config).Guards > 0) without++;
            yield return _s.Begin(Setup(without));
            _s.KeepAll = true;
            _s.Ticks(3);
            bool nobody = !TheGuard(out _);
            yield return _s.Begin(Setup(with));
            _s.KeepAll = true;
            _s.Ticks(2);
            bool there = TheGuard(out ZombieHandle guard);
            GuardPath round = _s.Sim.Level.GuardPaths[0];
#if QA_BEHIND
            // L-27: he begins at a stop of his round, or in a hiding place near it, far enough from the team and out of its sight.
            Vector3 begun = there ? _s.Z(guard).Position : Vector3.zero;
            float off = there ? new[] { round.A, round.B, round.C }.Concat(_s.Sim.Level.ZombieSpawns.Select(p => p.Position)).Min(p => RogueStage.Flat(begun, p)) : -1f;
            float nearest = there ? Enumerable.Range(0, 6).Min(id => Vector3.Distance(_s.S(id).Position, begun)) : -1f;
            bool hidden = there && !VisibilityCheck.AnyoneSees(_s.View, _s.Sim.Context.World, begun);
            _s.Check("GT-01 round", "on the nights that have one he begins at a stop of his round or in a hiding place, 18 m and more from everybody and out of sight, on the others there is none",
                nobody && there && off < 0.3f && nearest >= 18f && hidden && _s.Special(guard).Phase == SpecialPhase.Patrol, Say("seed with one", with, "without", without, "off", off, "nearest survivor", nearest, "hidden", hidden));
#else
            float off = there ? RogueStage.Flat(_s.Z(guard).Position, round.A) : -1f;
            _s.Check("GT-01 round", "on the nights that have one he stands at the beginning of his round when the match begins, on the others there is none", nobody && there && off < 0.3f && _s.Special(guard).Phase == SpecialPhase.Patrol, Say("seed with one", with, "without", without, "off", off));
#endif
            if (!there) yield break;

            _s.Keep(guard);
            _s.KeepAll = false;
            // The team waits at the radio, behind two closed gates: from its first place it would stand in his light on his way back.
            for (int id = 0; id < 6; id++) _s.Put(id, Ground(_s.Sim.Level.RadioPosition + Quaternion.Euler(0f, id * 60f, 0f) * Vector3.forward * 2.5f));
            Vector3[] points = { round.A, round.B, round.C };
            var stops = new List<string>();
            var bad = new List<string>();
            float still = 0f, least = 0f, most = 0f, begins = 0f, turned = 0f, before = _s.Z(guard).Yaw, second = 0f, fastest = 0f, slowest = 99f;
            int steps = 0;
            string slowAt = "";
            Vector3 last = _s.Z(guard).Position;
            _s.Run(75f, () =>
            {
                Vector3 now = _s.Z(guard).Position;
                float moved = RogueStage.Flat(now, last);
                last = now;
                turned += Mathf.DeltaAngle(before, _s.Z(guard).Yaw);
                before = _s.Z(guard).Yaw;
                if (moved > 0.002f)
                {
                    if (still > 1f)
                    {
                        int at = Enumerable.Range(0, 3).OrderBy(i => RogueStage.Flat(points[i], now)).First();
                        stops.Add("ABC".Substring(at, 1));
                        if (RogueStage.Flat(points[at], now) > 0.7f || Mathf.Abs(still - 4f) > 0.6f || most - least < 80f || most - least > 125f) bad.Add(Say("ABC"[at], "off", RogueStage.Flat(points[at], now), "stood", still, "swept", most - least));
                    }
                    still = 0f;
                    second += moved;
                    if (++steps == 60)
                    {
                        fastest = Mathf.Max(fastest, second);
                        if (second < slowest) { slowest = second; slowAt = Say(now, "seed", with); }
                        second = 0f;
                        steps = 0;
                    }
                    return false;
                }
                if (still <= 0f) { begins = turned; least = most = 0f; }
                still += Tick;
                least = Mathf.Min(least, turned - begins);
                most = Mathf.Max(most, turned - begins);
                second = 0f;
                steps = 0;
                return false;
            });
            string order = string.Join("", stops);
            _s.Check("GT-01 round", "he walks A, B, C, B, A at 1.4 m/s, a little less around a corner, and looks around for four seconds at each of them", bad.Count == 0 && stops.Count >= 4 && "ABCBABCBABCB".Contains(order) && Close(fastest, 1.4f, 0.05f) && slowest > 0.6f,
                Say("stops", order, "speed", slowest, "at", slowAt, "to", fastest) + (bad.Count > 0 ? "\n          " + string.Join("\n          ", bad.Take(5)) : ""));
        }

        /// <summary>Seconds until he raises the whistle because of somebody ahead of him, -1 when he does not in three seconds.</summary>
        /// <param name="angle">How far he looks past him.</param>
        private float Noticed(float distance, float angle, CommandButtons buttons, params CardId[] cards)
        {
            OnlyMe();
            _s.Give(0, cards);
            _s.Put(0, _s.At(distance));
            _s.Orders[0].Buttons = buttons;
            _s.Run(buttons == CommandButtons.None ? 0.1f : 2.6f);
            Vector3 post = _s.At(0f);
            float yaw = RogueStage.YawTo(post, _s.S(0).Position) + angle;
            ZombieHandle guard = _s.Zombie(post, yaw, SpecialKind.Guard);
            _s.Log.Clear();
            float after = Held(guard, post, yaw, Whistles, 3f);
            _s.Release(0);
            return after;
        }

        private IEnumerator GuardSees()
        {
            yield return _s.Begin(Setup(402));
            var cases = new (string what, float distance, float angle, CommandButtons buttons, CardId card, bool sees)[]
            {
                ("19.3 m ahead", 19.3f, 0f, CommandButtons.None, CardId.None, true), ("21 m ahead", 21f, 0f, CommandButtons.None, CardId.None, false),
                ("10 m, 15 degrees aside", 10f, 15f, CommandButtons.None, CardId.None, true), ("10 m, 25 degrees aside", 10f, 25f, CommandButtons.None, CardId.None, false),
                ("3.6 m behind him", 3.6f, 180f, CommandButtons.None, CardId.None, true), ("4.5 m behind him", 4.5f, 180f, CommandButtons.None, CardId.None, false),
                ("crouching 9.3 m ahead", 9.3f, 0f, CommandButtons.Crouch, CardId.None, true), ("crouching 10.8 m ahead", 10.8f, 0f, CommandButtons.Crouch, CardId.None, false),
                ("crouching 1.7 m behind him", 1.7f, 180f, CommandButtons.Crouch, CardId.None, true), ("crouching 2.4 m behind him", 2.4f, 180f, CommandButtons.Crouch, CardId.None, false),
                ("holding his breath 6 m ahead", 6f, 0f, CommandButtons.Crouch, CardId.C06, false), ("holding his breath 3.5 m ahead", 3.5f, 0f, CommandButtons.Crouch, CardId.C06, true)
            };
            var wrong = new List<string>();
            var times = new List<float>();
            foreach (var c in cases)
            {
                float after = c.card == CardId.None ? Noticed(c.distance, c.angle, c.buttons) : Noticed(c.distance, c.angle, c.buttons, c.card);
                if (after >= 0f) times.Add(after);
                if (after >= 0f != c.sees) wrong.Add(Say(c.what, "noticed after", after, "wanted", c.sees));
            }
            _s.Check("GT-01 eyes", "his light reaches 20 m and 20 degrees to each side, 4 m all around, half of it for whoever crouches, and C06 fools him beyond 4 m: twelve places", wrong.Count == 0, wrong.Count == 0 ? (object)cases.Length : string.Join("\n          ", wrong));
            _s.Check("GT-01 eyes", "half a second in the light is enough", times.Count > 0 && times.All(t => t > 0.35f && t < 0.65f), string.Join(" ", times.Select(t => t.ToString("0.00"))));

            // A wall, and a moment that is too short.
            OnlyMe();
            Vector3 post = _s.At(0f);
            if (!BehindAWall(post, 5f, 18f, out Vector3 hidden)) throw new InvalidOperationException("No wall.");
            _s.Put(0, hidden);
            ZombieHandle guard = _s.Zombie(post, RogueStage.YawTo(post, hidden), SpecialKind.Guard);
            _s.Log.Clear();
            bool through = Held(guard, post, RogueStage.YawTo(post, hidden), Whistles, 3f) >= 0f;
            _s.Check("GT-01 eyes", "not through a wall", !through, Say("at", RogueStage.Flat(post, hidden)));

            // On his real round, behind the first gate.
            _s.OpenGate(0);
            OnlyMe();
            GuardPath round = _s.Sim.Level.GuardPaths[0];
            guard = _s.Zombie(round.A, RogueStage.YawTo(round.A, round.B), SpecialKind.Guard);
            _s.Until(() => RogueStage.Flat(_s.Z(guard).Position, round.A) > 1.5f, 8f);
            _s.Log.Clear();
            Vector3 now = _s.Z(guard).Position, seen = now;
            for (float far = 14f; far > 5f && seen == now; far -= 0.5f)
                for (float turn = -14f; turn <= 14f; turn += 2f)
                    if (_s.Sim.Context.Nav.TrySample(now + Quaternion.Euler(0f, _s.Z(guard).Yaw + turn, 0f) * Vector3.forward * far, 0.2f, out Vector3 free) && _s.Sim.Context.World.HasLineOfSight(now + Vector3.up * 1.6f, free + Vector3.up * 1.6f))
                    {
                        seen = free;
                        break;
                    }
            _s.Put(0, seen);
            _s.Run(0.3f);
            _s.Put(0, _s.Sim.Level.SurvivorSpawns[0].Position);
            Vector3 stood = _s.Z(guard).Position;
            float off = 0f, stands = 0.3f + _s.Until(() =>
            {
                off = Mathf.Max(off, Mathf.Abs(Mathf.DeltaAngle(_s.Z(guard).Yaw, RogueStage.YawTo(stood, seen))));
                return RogueStage.Flat(_s.Z(guard).Position, stood) > 0.4f;
            }, 8f);
            _s.Check("GT-01 eyes", "0.3 s in the light: he stops and shines there for four seconds, then he goes on", !Whistles() && stands > 3.8f && stands < 5.2f && off < 20f, Say("at", RogueStage.Flat(now, seen), "whistled", Whistles(), "stood", stands, "looked up to", off, "degrees past the place"));
        }

        private IEnumerator GuardHears()
        {
            yield return _s.Begin(Setup(403));
            SurvivorConfig voice = _s.Sim.Config.Survivor;
            byte whisper = (byte)voice.voiceWhisperLevel, talk = (byte)voice.voiceTalkLevel;
            Vector3 post = _s.At(0f);
            var wrong = new List<string>();
            var found = new List<string>();
            foreach (var c in new (string what, byte level, float least, float most, CardId card, bool hears)[]
            {
                ("whisper, 8 m x 1.5", whisper, 9f, 11.8f, CardId.None, true), ("whisper, too far", whisper, 12.3f, 14f, CardId.None, false),
                ("talk, 16 m x 1.5", talk, 19f, 23.8f, CardId.None, true), ("talk, too far", talk, 24.3f, 28f, CardId.None, false),
                ("whistle, 28 m x 1.5", 0, 33f, 41.8f, CardId.None, true), ("talk with C02, 24 m x 1.5", talk, 29f, 35.8f, CardId.C02, true)
            })
            {
                OnlyMe();
                // The last word of the case before has to die away.
                _s.Run(0.8f);
                if (c.card != CardId.None) _s.Give(0, c.card);
                if (!_s.Spot(post, c.least, c.most, out Vector3 feet)) { wrong.Add("no place for " + c.what); continue; }
                _s.Put(0, feet);
                float yaw = RogueStage.YawTo(feet, post);
                ZombieHandle guard = _s.Zombie(post, yaw, SpecialKind.Guard);
                Held(guard, post, yaw, () => false, 0.3f);
                _s.Log.Clear();
                if (c.level > 0) _s.Orders[0].Voice = c.level;
                else _s.Order(0, CommandButtons.Whistle);
                float after = Held(guard, post, yaw, Whistles, 1.2f);
                _s.Orders[0].Voice = 0;
                _s.Order(0, CommandButtons.None);
                found.Add(Say(c.what, "at", RogueStage.Flat(feet, post), "after", after));
                if (after >= 0f != c.hears) wrong.Add(Say(c.what, "at", RogueStage.Flat(feet, post), "heard after", after, "wanted", c.hears));
            }
            _s.Check("GT-01 ears", "he hears voices and whistles half as far again as other zombies, and one word is enough", wrong.Count == 0, string.Join("\n          ", wrong.Count == 0 ? found : wrong));

            // The gate between them is closed: the player at its switch, he somewhere behind it.
            yield return _s.Begin(Setup(404));
            OnlyMe();
            GuardPath round = _s.Sim.Level.GuardPaths[0];
            Vector3 lever = _s.Sim.Level.Gates[0].SwitchPosition, beyond = Vector3.zero;
            if (!_s.Beside(lever, 0.4f, 1.7f, out Vector3 near)) throw new InvalidOperationException("No place at the first gate.");
            var way = new Vector3[64];
            float best = 99f;
            foreach (RouteNode node in _s.Sim.Level.Route)
            {
                if (!_s.Sim.Context.Nav.TrySample(node.Position, 1f, out Vector3 on)) continue;
                float distance = RogueStage.Flat(on, near);
                if (distance < 8f || distance >= best || _s.Sim.Context.Nav.TryPath(on, near, way, out _, out bool complete) && complete) continue;
                best = distance;
                beyond = on;
            }
            _s.Put(0, near);
            ZombieHandle other = _s.Zombie(beyond, RogueStage.YawTo(near, beyond), SpecialKind.Guard);
            _s.Run(0.3f);
            _s.Log.Clear();
            _s.Order(0, CommandButtons.Whistle);
            _s.Run(1f);
            _s.Release(0);
            bool closed = !Whistles();
            _s.OpenGate(0);
            _s.Run(3f);
            _s.Log.Clear();
            _s.Order(0, CommandButtons.Whistle);
            _s.Run(1f);
            _s.Release(0);
            _s.Check("GT-01 ears", "a whistle from the other side of the closed first gate means nothing to him, once it is open it does", best < 41f && closed && Whistles(), Say("at", best, "closed: silent", closed, "open: whistles", Whistles()));

            // A shot out of his sight only makes him look there. He walks on, and the next one does not stop him again so soon.
            OnlyMe();
            other = _s.Zombie(round.A, RogueStage.YawTo(round.A, round.B), SpecialKind.Guard);
            _s.Until(() => RogueStage.Flat(_s.Z(other).Position, round.A) > 1.5f, 8f);
            Vector3 stood = _s.Z(other).Position;
            if (!BehindAWall(stood, 7f, 20f, out Vector3 hidden)) throw new InvalidOperationException("No wall.");
            _s.Put(0, hidden);
            _s.Orders[0].Pitch = 60f;
            _s.Ticks(1);
            _s.Log.Clear();
            void Shot()
            {
                _s.Orders[0].Buttons = CommandButtons.Fire;
                _s.Ticks(1);
                _s.Orders[0].Buttons = CommandButtons.None;
            }
            Shot();
            stood = _s.Z(other).Position;
            float looks = _s.Until(() => Mathf.Abs(Mathf.DeltaAngle(_s.Z(other).Yaw, RogueStage.YawTo(stood, hidden))) < 12f, 3f);
            float stays = _s.Until(() => RogueStage.Flat(_s.Z(other).Position, stood) > 0.4f, 8f);
            Vector3 walking = _s.Z(other).Position;
            Shot();
            _s.Run(1.5f);
            float went = RogueStage.Flat(_s.Z(other).Position, walking);
            _s.Check("GT-01 ears", "a shot behind a wall: he turns there, waits four seconds and goes on without a whistle, and another one right afterwards does not stop him", !Whistles() && looks >= 0f && looks < 2f && looks + stays > 3.4f && looks + stays < 5.4f && went > 1.4f,
                Say("whistled", Whistles(), "at", RogueStage.Flat(hidden, stood), "turned after", looks, "left after", looks + stays, "went on for", went));
        }

        /// <summary>His whistle, what comes, and what takes his breath away.</summary>
        private IEnumerator GuardWhistle()
        {
            yield return _s.Begin(new MatchSetup { Seed = 405, HumanPrimary = WeaponId.Rifle, Debug = new DebugOptions { Invulnerable = true } });
            OnlyMe();
            Vector3 post = _s.At(0f);
            _s.Put(0, _s.At(10f));
            ZombieHandle guard = _s.Zombie(post, _s.Yaw, SpecialKind.Guard);
            _s.Log.Clear();
            Held(guard, post, _s.Yaw, Whistles, 2f);
            float told = _s.Log.Where(e => e.Type == GameplayEventType.GuardWhistleStarted).Select(e => e.Value).DefaultIfEmpty(-1f).First();
            Vector3 stood = _s.Z(guard).Position;
            float takes = _s.Until(() => _s.Count(GameplayEventType.GuardWhistleEnded) > 0, 3f);
            GameplayEvent end = _s.Log.FirstOrDefault(e => e.Type == GameplayEventType.GuardWhistleEnded);
            bool alertedOnce = _s.Count(GameplayEventType.GuardAlerted) == 1;
            float moved = RogueStage.Flat(stood, _s.Z(guard).Position);
            _s.KeepAll = true;
            _s.Log.RemoveAll(e => e.Type == GameplayEventType.ZombieSpawned);
            _s.Run(6f);
            Vector3[] came = _s.Log.Where(e => e.Type == GameplayEventType.ZombieSpawned).Select(e => e.Position).ToArray();
            var ways = new List<Vector3>();
            foreach (Vector3 c in came) if (ways.All(w => RogueStage.Flat(w, c) > 9f)) ways.Add(c);
            _s.Check("GT-01 whistle", "one and a half seconds, standing still; then twelve zombies come from two directions", alertedOnce && Close(told, 1.5f, 0.01f) && Close(takes, 1.5f, 0.05f) && moved < 0.05f && end.Param == 0 && end.Amount == 12 && came.Length == 12 && ways.Count == 2,
                Say("announced", told, "took", takes, "moved", moved, "called", end.Amount, "came", came.Length, "from", ways.Count, string.Join(" ", ways.Select(w => w.x.ToString("0") + "/" + w.z.ToString("0")))));
            _s.KeepAll = false;
            _s.Sweep(false);

            // The next one. He sees him all the time.
            float next = _s.Until(() =>
            {
                Vector3 away = _s.At(10f);
                if (RogueStage.Flat(_s.S(0).Position, away) > 0.5f) _s.Put(0, away);
                if (_s.Alive(guard) && RogueStage.Flat(_s.Z(guard).Position, _s.S(0).Position) < 5f) Hold(guard, post, _s.Yaw);
                return _s.Count(GameplayEventType.GuardWhistleStarted) > 1;
            }, 30f);
            _s.Check("GT-01 whistle", "the next one begins 25 s after the last one began", next >= 0f && Close(takes + 6f + next, 25f, 0.4f), Say("after", takes + 6f + next));
            float speed = 0f;
            Held(guard, post, _s.Yaw, () => _s.Count(GameplayEventType.GuardWhistleEnded) > 1, 3f);
            _s.Put(0, _s.At(18f));
            Vector3 from = _s.Z(guard).Position;
            int ticks = 0;
            _s.Run(3f, () =>
            {
                if (++ticks % 12 != 0) return false;
                speed = Mathf.Max(speed, RogueStage.Flat(_s.Z(guard).Position, from) / 0.2f);
                from = _s.Z(guard).Position;
                return false;
            });
            _s.Check("GT-01 whistle", "then he runs after them at 4.8 m/s, with 220 HP and a blow of 10", Close(speed, 4.8f, 0.15f) && _s.Z(guard).Health == 220 && _s.Sim.Config.Specials.Guard.damage == 10, Say("speed", speed, "health", _s.Z(guard).Health, "blow", _s.Sim.Config.Specials.Guard.damage));

            // Pushed at any moment of it, twenty times.
            var dice = new System.Random(4);
            int cut = 0, finished = 0, called = 0, again = 0;
            for (int i = 0; i < 20; i++)
            {
                OnlyMe();
                _s.Put(0, _s.At(1.25f));
                guard = _s.Zombie(post, _s.Yaw, SpecialKind.Guard);
                _s.Log.Clear();
                if (Held(guard, post, _s.Yaw, Whistles, 2f) < 0f) continue;
                _s.Run((float)dice.NextDouble() * 1.3f);
                _s.Shove(0, guard);
                _s.Run(0.1f);
                if (_s.Count(GameplayEventType.GuardWhistleEnded, e => e.Param == 1 && e.Amount == 0) == 1) cut++;
                _s.Run(3f);
                finished += _s.Count(GameplayEventType.GuardWhistleEnded, e => e.Param == 0);
                called += _s.Log.Where(e => e.Type == GameplayEventType.GuardWhistleEnded).Sum(e => e.Amount);
                again += _s.Count(GameplayEventType.GuardWhistleStarted) - 1;
            }
            _s.Check("GT-01 whistle", "a push at any moment ends it, 20 of 20, and he does not begin another one", cut == 20 && finished == 0 && called == 0 && again == 0, Say("cut", cut, "finished", finished, "called", called, "began again", again));

            // A bullet that makes him stagger, and one that kills him.
            OnlyMe();
            _s.Put(0, _s.At(8f));
            guard = _s.Zombie(post, _s.Yaw, SpecialKind.Guard);
            _s.Log.Clear();
            Held(guard, post, _s.Yaw, Whistles, 2f);
            _s.Shoot(0, guard, 1.62f);
            _s.Run(0.1f);
            bool shot = _s.Count(GameplayEventType.GuardWhistleEnded, e => e.Param == 1) == 1;
            int left = _s.Alive(guard) ? _s.Z(guard).Health : 0;
            _s.Check("GT-01 whistle", "a bullet in the head takes his breath away", shot && left > 0 && left < 220, Say("interrupted", shot, "health", left));

            var counters = new List<int>();
            foreach (bool late in new[] { false, true })
            {
                OnlyMe();
                _s.Put(0, _s.At(8f));
                guard = _s.Zombie(post, _s.Yaw, SpecialKind.Guard);
                _s.Log.Clear();
                Held(guard, post, _s.Yaw, Whistles, 2f);
                if (late) _s.Until(() => _s.Count(GameplayEventType.GuardWhistleEnded) > 0, 3f);
                _s.Body(guard).Health = 20;
                _s.Shoot(0, guard, 1.1f);
                counters.Add(_s.Log.Where(e => e.Type == GameplayEventType.SpecialKilled).Select(e => (int)e.Param2).DefaultIfEmpty(-1).First());
            }
            _s.Check("GT-01 whistle", "killed before the end of the whistle counts as beaten the right way, killed afterwards does not", counters[0] == 1 && counters[1] == 0, Say("before", counters[0], "after", counters[1]));

            // He loses them.
            OnlyMe();
            _s.Put(0, _s.At(8f));
            guard = _s.Zombie(post, _s.Yaw, SpecialKind.Guard);
            Held(guard, post, _s.Yaw, Whistles, 2f);
            _s.Until(() => _s.Special(guard).Phase == SpecialPhase.Active, 5f);
            _s.Put(0, _s.Sim.Level.SurvivorSpawns[0].Position);
            float home = _s.Until(() => _s.Special(guard).Phase == SpecialPhase.Patrol, 90f);
            _s.Log.Clear();
            _s.Check("GT-01 whistle", "when he finds nobody he goes back to his round", home >= 0f, Say("after", home, "he is", RogueStage.Flat(_s.Z(guard).Position, _s.S(0).Position), "m away"));
        }

        /// <summary>What bots do about him (04-game-design.md 6.2), with a player who only stands there.</summary>
        private IEnumerator GuardAndBots()
        {
            // An ordinary zombie that has noticed nobody, a dozen metres away.
            var shots = new List<string>();
            var quiet = new List<bool>();
            foreach (string way in new[] { "nobody else", "a guard", "a guard, and the player shoots" })
            {
                yield return _s.Begin(Setup(406));
                _s.Calm();
                for (int id = 0; id < 6; id++) _s.Put(id, _s.At(-1.5f + id * 0.6f, id % 2 == 0 ? 0.7f : -0.7f));
                for (int id = 1; id < 6; id++) _s.SetBrain(id, null);
                Vector3 idle = _s.At(12f);
                if (!BehindAWall(_s.At(0f), 12f, 24f, out Vector3 post)) throw new InvalidOperationException("No place for the guard.");
                ZombieHandle guard = default;
                if (way != "nobody else") guard = _s.Zombie(post, 0f, SpecialKind.Guard);
                ZombieHandle sleeper = _s.Zombie(idle, _s.Yaw);
                _s.Log.Clear();
                _s.Orders[0].Yaw = _s.Yaw + 180f;
                _s.Orders[0].Pitch = 60f;
                float toGuard = RogueStage.Flat(post, idle);
                int before = 0, noticed = 0;
                // Neither of them turns around: this is about the guns of the bots.
                void Stay()
                {
                    if (way != "nobody else") Hold(guard, post, RogueStage.YawTo(_s.At(0f), post));
                    if (_s.Alive(sleeper) && _s.Z(sleeper).TargetSurvivorId < 0) Hold(sleeper, idle, _s.Yaw);
                }
                _s.Run(8f, () => { Stay(); if (_s.Alive(sleeper) && _s.Z(sleeper).TargetSurvivorId >= 0) noticed++; return noticed > 0 || _s.Count(GameplayEventType.ShotFired) > 0; });
                before = _s.Count(GameplayEventType.ShotFired, e => e.ActorId > 0);
                bool woke = noticed > 0;
                if (way == "a guard, and the player shoots")
                {
                    _s.Orders[0].Buttons = CommandButtons.Fire;
                    _s.Ticks(1);
                    _s.Orders[0].Buttons = CommandButtons.None;
                    float after = _s.Until(() => { Stay(); return _s.Count(GameplayEventType.ShotFired, e => e.ActorId > 0) > before; }, 4f);
                    shots.Add(Say(way, "in silence", before, "after his shot", after, "s"));
                    quiet.Add(before == 0 && after >= 0f);
                }
                else
                {
                    shots.Add(Say(way, "at", toGuard, "m:", before, "shots", woke ? "(it noticed them)" : ""));
                    quiet.Add(way == "nobody else" ? before > 0 : before == 0 && !woke);
                }
            }
            _s.Check("GT-01 bots", "near him they do not shoot at a zombie that has noticed nobody; elsewhere they do, and here too once the player has shot", quiet.All(q => q), string.Join("\n          ", shots));

            // Somebody has talked. Fifty times, at 8 to 20 m, in front of him or behind him.
            int cut = 0, trials = 0, killed = 0;
            var dice = new System.Random(6);
            var ends = new List<string>();
            for (int round = 0; round < 5; round++)
            {
                yield return _s.Begin(Setup((ulong)(410 + round)));
                for (int i = 0; i < 10; i++)
                {
                    for (int id = 1; id < 6; id++) _s.Obey(id, false);
                    _s.Calm();
                    for (int id = 0; id < 6; id++) _s.Put(id, _s.At(-1.5f + id * 0.6f, id % 2 == 0 ? 0.7f : -0.7f));
                    float distance = 8f + (float)dice.NextDouble() * Mathf.Min(12f, _s.Ahead - 9f);
                    Vector3 post = _s.At(distance);
                    ZombieHandle guard = _s.Zombie(post, _s.Yaw, SpecialKind.Guard);
                    for (int id = 1; id < 6; id++) _s.SetBrain(id, null);
                    _s.Orders[0].Yaw = _s.Yaw + 180f;
                    Held(guard, post, _s.Yaw, Whistles, 0.5f + (float)dice.NextDouble() * 1.5f);
                    _s.Log.Clear();
                    _s.Orders[0].Voice = 150;
                    float starts = Whistles() ? 0f : _s.Until(() => Whistles() || !_s.Alive(guard), 2f);
                    _s.Orders[0].Voice = 0;
                    if (starts < 0f) continue;
                    trials++;
                    _s.Until(() => _s.Count(GameplayEventType.GuardWhistleEnded) > 0 || !_s.Alive(guard), 3f);
                    bool finished = _s.Count(GameplayEventType.GuardWhistleEnded, e => e.Param == 0) > 0;
                    if (!finished) cut++;
                    if (!_s.Alive(guard)) killed++;
                    if (finished && ends.Count < 5) ends.Add(Say("finished at", distance, "m"));
                }
            }
            _s.Check("GT-01 bots", "five bots in sight of him, somebody talks: his whistle is not finished in 70 % of 50 cases", trials >= 45 && cut >= 0.7f * trials, Say("cut", cut, "of", trials, "killed at once", killed, string.Join("; ", ends)));
        }

        // Pointing ----------------------------------------------------------------------------------------------------------

        private MarkState Mark(int id) => _s.Sim.Marks.Of(id);

        /// <summary>One press while he looks so many degrees past a point.</summary>
        private void Point(int id, Vector3 at, float aside = 0f)
        {
            _s.Release(id);
            _s.Aim(id, at);
            _s.Orders[id].Yaw += aside;
            _s.Ticks(1);
            _s.Orders[id].Buttons = CommandButtons.Mark;
            _s.Ticks(1);
            _s.Orders[id].Buttons = CommandButtons.None;
            _s.Ticks(1);
        }

        private IEnumerator Marks()
        {
            yield return _s.Begin(Setup(420));
            OnlyMe();
            _s.Put(0, _s.At(0f));
            // One that stands still.
            Vector3 post = _s.At(Mathf.Min(16f, _s.Ahead));
            ZombieHandle zombie = _s.Zombie(post, _s.Yaw);
            Vector3 Chest() => _s.Z(zombie).Position + Vector3.up * 1.1f;
            void Still() => Hold(zombie, post, _s.Yaw);

            _s.Run(1.5f, () => { Still(); return false; });
            _s.Log.Clear();
            Point(0, Chest(), 2.4f);
            MarkState mark = Mark(0);
            GameplayEvent told = _s.Log.FirstOrDefault(e => e.Type == GameplayEventType.MarkPlaced);
            float lasts = _s.Until(() => { Still(); return Mark(0).Kind == MarkKind.None; }, 9f);
            _s.Check("GT-02 marks", "in silence: a zombie less than 3 degrees beside the crosshair, for two and a half seconds", mark.Kind == MarkKind.Zombie && mark.Slot == zombie.Slot && !mark.Called && told.TargetId == zombie.Slot && told.Param2 == 0 && Close(lasts, 2.5f, 0.1f),
                Say(mark.Kind, "slot", mark.Slot, "of", zombie.Slot, "called", mark.Called, "lasts", lasts));

            var spoken = new List<string>();
            bool good = true;
            foreach (var c in new (string what, float speech, bool whistle, bool called)[] { ("a word 0.7 s before", -0.7f, false, true), ("a word 0.7 s after", 0.7f, false, true), ("a whistle 0.5 s after", 0.5f, true, true), ("a word 1.6 s before", -1.6f, false, false), ("a word 1.5 s after", 1.5f, false, false) })
            {
                _s.Run(4f, () => { Still(); return false; });
                void Speak()
                {
                    if (c.whistle) _s.Orders[0].Buttons = CommandButtons.Whistle;
                    else _s.Orders[0].Voice = 150;
                    _s.Ticks(2);
                    _s.Orders[0].Buttons = CommandButtons.None;
                    _s.Orders[0].Voice = 0;
                }
                if (c.speech < 0f) { Speak(); _s.Run(-c.speech, () => { Still(); return false; }); }
                Still();
                Point(0, Chest());
                if (c.speech > 0f) { _s.Run(c.speech, () => { Still(); return false; }); Speak(); _s.Run(0.25f, () => { Still(); return false; }); }
                bool called = Mark(0).Called;
                float left = _s.Until(() => { Still(); return Mark(0).Kind == MarkKind.None; }, 9f);
                bool fine = called == c.called && (called ? left > 5f && left <= 6.05f : left <= 2.55f);
                good &= fine;
                spoken.Add(Say(c.what, "called", called, "then for", left, fine ? "" : "<<"));
            }
            _s.Check("GT-02 marks", "with a word or a whistle within one second before or after: called out, for six seconds", good, string.Join("\n          ", spoken));

            // It goes where the zombie goes and ends with it.
            _s.Run(3f);
            _s.Put(0, _s.At(0f));
            Hold(zombie, post, _s.Yaw);
            Point(0, Chest());
            Vector3 moved = _s.At(9f, 0.5f);
            Hold(zombie, moved, _s.Yaw);
            _s.Ticks(2);
            float off = RogueStage.Flat(Mark(0).Position, _s.Z(zombie).Position);
            _s.Body(zombie).Health = 1;
            _s.Shoot(0, zombie, 1.1f);
            _s.Ticks(1);
            _s.Check("GT-02 marks", "the mark follows its zombie and ends when it dies", off < 0.1f && !_s.Alive(zombie) && Mark(0).Kind == MarkKind.None, Say("off", off, "dead", !_s.Alive(zombie), "then", Mark(0).Kind));

            // Things and places.
            int item = -1;
            Vector3 stand = Vector3.zero;
            for (int i = 0; i < _s.Sim.PickupCount && item < 0; i++)
                if (_s.Sim.Pickup(i).Available && _s.Sim.Pickup(i).Kind != PickupKind.AmmoHalf && _s.Beside(_s.Sim.Pickup(i).Position, 3f, 4.5f, out stand) && Mathf.Abs(_s.Sim.Pickup(i).Position.y - stand.y) < 1.5f) item = i;
            if (item < 0) throw new InvalidOperationException("No item in sight.");
            Vector3 lies = _s.Sim.Pickup(item).Position + Vector3.up * 0.2f;
            _s.Run(1f);
            _s.Put(0, stand);
            Point(0, lies, 3f);
            MarkState thing = Mark(0);
            _s.Run(0.6f);
            ZombieHandle before = _s.Zombie(Vector3.MoveTowards(stand, new Vector3(lies.x, stand.y, lies.z), 1.8f), RogueStage.YawTo(stand, lies));
            Point(0, lies);
            MarkState first = Mark(0);
            _s.Sweep(true);
            _s.Run(0.6f);
            Point(0, lies, 3f);
            bool again = Mark(0).Kind == MarkKind.Pickup;
            _s.Sim.Context.Pickups[item].Available = false;
            _s.Ticks(2);
            bool ended = Mark(0).Kind == MarkKind.None;
            _s.Sim.Context.Pickups[item].Available = true;
            _s.Check("GT-02 marks", "an item less than 4 degrees beside the crosshair, unless there is a zombie; it ends when somebody takes the item", thing.Kind == MarkKind.Pickup && thing.Slot == item && first.Kind == MarkKind.Zombie && first.Slot == before.Slot && again && ended,
                Say(thing.Kind, thing.Slot, "of", item, "| with a zombie", first.Kind, "| taken: ended", ended));

            _s.Run(1f);
            _s.Put(0, _s.At(0f));
            Vector3 floor = _s.At(8f);
            Point(0, floor);
            MarkState place = Mark(0);
            _s.Run(3f);
            _s.Log.Clear();
            _s.Release(0);
            _s.Orders[0].Pitch = -80f;
            _s.Orders[0].Buttons = CommandButtons.Mark;
            _s.Ticks(2);
            bool sky = Mark(0).Kind == MarkKind.None && _s.Count(GameplayEventType.MarkPlaced) == 0;
            _s.Release(0);
            _s.Check("GT-02 marks", "a place on the ground, and nothing in the sky", place.Kind == MarkKind.Place && RogueStage.Flat(place.Position, floor) < 0.4f && sky, Say(place.Kind, "off", RogueStage.Flat(place.Position, floor), "sky: nothing", sky));

            // How often, and who.
            _s.Aim(0, floor);
            _s.Run(1f);
            _s.Log.Clear();
            _s.Orders[0].Buttons = CommandButtons.Mark;
            _s.Run(1.5f);
            int whileHeld = _s.Count(GameplayEventType.MarkPlaced);
            _s.Release(0);
            _s.Run(1f);
            _s.Log.Clear();
            for (int i = 0; i < 20; i++)
            {
                _s.Orders[0].Buttons = i % 2 == 0 ? CommandButtons.Mark : CommandButtons.None;
                _s.Ticks(3);
            }
            int hammered = _s.Count(GameplayEventType.MarkPlaced);
            _s.Release(0);
            _s.Check("GT-02 marks", "one press is one mark, and at most two in a second", whileHeld == 1 && hammered <= 2, Say("held", whileHeld, "ten presses in a second", hammered));

            _s.Run(3f);
            _s.S(1).Life = LifeState.Healthy;
            _s.S(1).Health = 100;
            _s.Down(0);
            _s.Run(0.5f);
            _s.Log.Clear();
            Point(0, floor);
            bool down = _s.Count(GameplayEventType.MarkPlaced) == 1;
            _s.Run(3f);
            _s.Kill(0);
            _s.Log.Clear();
            Point(0, floor);
            bool dead = _s.Count(GameplayEventType.MarkPlaced) == 0;
            _s.Check("GT-02 marks", "whoever lies on the ground may point, the dead may not", down && dead, Say("downed", down, "dead", !dead));

            // A mannequin that has not moved yet.
            yield return _s.Begin(Setup(421));
            OnlyMe();
            _s.Put(0, _s.At(0f));
            ZombieHandle doll = _s.Zombie(_s.At(6f), _s.Yaw + 180f, SpecialKind.Mannequin);
            _s.Ticks(3);
            _s.Log.Clear();
            Point(0, _s.Z(doll).Position + Vector3.up * 1.1f);
            MarkState secret = Mark(0);
            GameplayEvent what = _s.Log.FirstOrDefault(e => e.Type == GameplayEventType.MarkPlaced);
            _s.Check("GT-02 marks", "a mannequin that has not moved is a place like any other: nobody learns that it lives", secret.Kind == MarkKind.Place && secret.Slot == 0 && secret.Generation == 0 && what.TargetId == -1 && what.Param == (byte)MarkKind.Place, Say(secret.Kind, "slot", secret.Slot, "told", what.TargetId, what.Param));
        }

        private int Aims(int id) => _s.Sim.Context.Runtime[id].Brain is BotBrain bot ? bot.Gunner.Target : -1;

        private IEnumerator Called()
        {
            // Five bots, each with something to shoot at, and one zombie further back that the player wants dead.
            int called = 0, all = 0, few = 0, silent = 0, silentTrials = 0, already = 0;
            var slow = new List<string>();
            var reasons = new Dictionary<string, int>();
            for (int trial = 0; trial < 24; trial++)
            {
                bool speaks = trial % 4 != 3;
                yield return _s.Begin(Setup((ulong)(430 + trial)));
                _s.Calm();
                for (int id = 0; id < 6; id++) _s.Put(id, _s.At(-1.5f + id * 0.7f, id % 2 == 0 ? 0.9f : -0.9f));
                for (int id = 1; id < 6; id++) _s.SetBrain(id, null);
                _s.Sim.Context.Survivors[0].InvulnerableLeft = 99f;
                var crowd = new List<ZombieHandle>();
                for (int i = 0; i < 4; i++) crowd.Add(_s.Zombie(_s.At(9f + i * 0.8f, i % 2 == 0 ? 1.1f : -1.1f), _s.Yaw + 180f, SpecialKind.None, SpawnKind.Group, _s.At(0f)));
                Vector3 back = _s.At(Mathf.Min(17f, _s.Ahead - 1f));
                ZombieHandle chosen = _s.Zombie(back, _s.Yaw + 180f);
                foreach (ZombieHandle z in crowd.Append(chosen)) _s.Body(z).Health = 100000;
                // They stay at their distance: this is about whom the bots choose.
                Vector3[] posts = crowd.Select(z => _s.Z(z).Position).ToArray();
                void Stay()
                {
                    for (int i = 0; i < crowd.Count; i++) Hold(crowd[i], posts[i], _s.Yaw + 180f);
                    Hold(chosen, back, _s.Yaw + 180f);
                }
                _s.Until(() => { Stay(); return Enumerable.Range(1, 5).All(id => Aims(id) >= 0 && Aims(id) != chosen.Slot); }, 4f);
                _s.Run(0.5f, () => { Stay(); return false; });
                int[] wanted = Enumerable.Range(1, 5).Where(id => RogueStage.Flat(_s.S(id).Position, _s.S(0).Position) <= 15.5f).ToArray();
                already += wanted.Count(id => Aims(id) == chosen.Slot);
                _s.Aim(0, _s.Z(chosen).Position + Vector3.up * 1.1f);
                // The bodies in front must not take the mark: he points past them.
                _s.Ticks(1);
                _s.Orders[0].Buttons = CommandButtons.Mark | (speaks ? CommandButtons.Whistle : CommandButtons.None);
                _s.Ticks(1);
                _s.Orders[0].Buttons = CommandButtons.None;
                bool right = Mark(0).Kind == MarkKind.Zombie && Mark(0).Slot == chosen.Slot && Mark(0).Called == speaks;
                if (!right) { Stay(); slow.Add(Say("trial", trial, "the mark went to", Mark(0).Kind, Mark(0).Slot, "instead of", chosen.Slot)); continue; }
                _s.Run(0.5f, () => { Stay(); return false; });
                int now = wanted.Count(id => Aims(id) == chosen.Slot);
                if (!speaks) { silent += now; silentTrials++; continue; }
                called += now;
                all += wanted.Length;
                foreach (int id in wanted.Where(id => Aims(id) != chosen.Slot))
                {
                    Vector3 eye = SurvivorGeometry.EyePosition(_s.S(id), _s.Sim.Config.Survivor), feet = _s.Z(chosen).Position;
                    string why = !_s.Sim.Context.World.HasLineOfSight(eye, feet + Vector3.up * 1.15f) && !_s.Sim.Context.World.HasLineOfSight(eye, feet + Vector3.up * 1.64f) ? "cannot see it" : "sees it, busy with " + ((BotBrain)_s.Sim.Context.Runtime[id].Brain).Goal;
                    reasons[why] = reasons.TryGetValue(why, out int n) ? n + 1 : 1;
                }
                if (now < Mathf.Min(4, wanted.Length)) { few++; slow.Add(Say("trial", trial, now, "of", wanted.Length, "aim at", string.Join(",", Enumerable.Range(1, 5).Select(Aims)), "wanted", chosen.Slot)); }
            }
            _s.Check("GT-02 bots", "he points at a zombie and whistles: within half a second at least four of five bots aim at it", all >= 60 && few == 0, Say("aimed at it", called, "of", all, "| before the call", already, "| without a word", silent, "of", 5 * silentTrials, "| the others:", string.Join("; ", reasons.Select(r => r.Value + " " + r.Key))) + (slow.Count > 0 ? "\n          " + string.Join("\n          ", slow.Take(6)) : ""));

            // Nobody lets go of the one he helps up.
            int helped = 0, cases = 0, dropped = 0;
            for (int trial = 0; trial < 10; trial++)
            {
                yield return _s.Begin(Setup((ulong)(460 + trial)));
                _s.Calm();
                for (int id = 0; id < 6; id++) _s.Put(id, _s.At(-1.5f + id * 0.7f, id % 2 == 0 ? 0.9f : -0.9f));
                for (int id = 1; id < 6; id++) _s.SetBrain(id, null);
                _s.Down(5);
                if (_s.Until(() => _s.S(5).ReviverId >= 0, 6f) < 0f) continue;
                _s.Run(0.7f);
                int helper = _s.S(5).ReviverId;
                if (helper < 0) continue;
                cases++;
                Vector3 back = _s.At(Mathf.Min(15f, _s.Ahead - 1f));
                ZombieHandle chosen = _s.Zombie(back, _s.Yaw + 180f, SpecialKind.None, SpawnKind.Group, _s.At(0f));
                _s.Body(chosen).Health = 100000;
                _s.Ticks(1);
                _s.Aim(0, _s.Z(chosen).Position + Vector3.up * 1.1f);
                _s.Ticks(1);
                _s.Orders[0].Buttons = CommandButtons.Mark | CommandButtons.Whistle;
                _s.Ticks(1);
                _s.Orders[0].Buttons = CommandButtons.None;
                bool letGo = false;
                float up = _s.Until(() =>
                {
                    Hold(chosen, back, _s.Yaw + 180f);
                    letGo |= _s.S(5).Life == LifeState.Downed && _s.S(5).ReviverId != helper;
                    return _s.S(5).Life == LifeState.Healthy;
                }, 8f);
                if (up >= 0f) helped++;
                if (letGo) dropped++;
            }
            _s.Check("GT-02 bots", "a bot that is helping somebody up goes on with it", cases >= 8 && helped == cases && dropped == 0, Say("helped up", helped, "of", cases, "let go", dropped));
        }
    }
}
#endif
