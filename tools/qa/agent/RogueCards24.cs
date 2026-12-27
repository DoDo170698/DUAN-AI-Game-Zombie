#if QA_CARDS24
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Qa
{
    /// <summary>
    /// The nine cards of build 5.4 against 04-game-design.md 3.2 and 3.3, and .tmp/handoff/5.4.md where that says something else. As
    /// everywhere in these rules the numbers stand here and are not read from the configuration.
    /// </summary>
    internal sealed partial class RogueRules
    {
        private const float ChestAt = 0.95f, HeadAt = 1.62f;

        private static string Row(IEnumerable<int> numbers) => string.Join("/", numbers);

        // C09 ---------------------------------------------------------------------------------------------------------------

        private IEnumerator CoverForHim()
        {
            yield return _s.Begin(Setup(801));
            // What survivors 0, 1 and 2 lose when one of them is hit.
            int[] Blow(int target, int amount, DamageSource source = DamageSource.Zombie)
            {
                int[] had = { _s.S(0).Health, _s.S(1).Health, _s.S(2).Health };
                for (int id = 0; id < 3; id++) _s.S(id).InvulnerableLeft = 0f;
                _s.Sim.Damage.DamageSurvivor(target, new DamageInfo { Source = source, SourceId = -1, Amount = amount, Direction = Vector3.forward });
                _s.Ticks(1);
                return new[] { had[0] - _s.S(0).Health, had[1] - _s.S(1).Health, had[2] - _s.S(2).Health };
            }
            bool Is(int[] lost, int a, int b, int c) => lost[0] == a && lost[1] == b && lost[2] == c;
            void Stand(float first, float second = 0f, bool card = true)
            {
                _s.Calm();
                if (card) _s.Give(0, CardId.C09);
                _s.Put(0, _s.At(0f));
                _s.Put(1, _s.At(first));
                if (second > 0f) _s.Put(2, _s.At(second));
                _s.Ticks(2);
            }

            Stand(4.6f);
            _s.Order(0, CommandButtons.Shove);
            _s.Ticks(2);
            _s.Release(0);
            float waits = _s.S(0).ShoveCooldown;
            int[] half = Blow(1, 10);
            float ready = _s.S(0).ShoveCooldown;
            _s.Order(0, CommandButtons.Shove);
            _s.Ticks(2);
            _s.Release(0);
            int pushes = _s.Count(GameplayEventType.Shoved);
            int[] odd = Blow(1, 15);
            int said = _s.Count(GameplayEventType.HitBlocked, e => e.ActorId == 1 && e.Param == 1 && e.Param2 == 0 && e.Amount == 5);
            _s.Check("RT-04 C09", "a teammate 4.6 m away is hit: the one with the card loses half of it instead of him, and may push again at once",
                Is(half, 5, 5, 0) && odd.Sum() == 15 && odd[0] >= 7 && odd[0] <= 8 && waits > 0.5f && ready <= 0f && pushes == 2 && said == 1,
                Say("blow of 10", Row(half), "blow of 15", Row(odd), "push ready in", waits, "then", ready, "pushes", pushes, "said", said));

            Stand(5.4f);
            int[] far = Blow(1, 10);
            Stand(2f, 3.5f);
            int[] second = Blow(2, 10), nearest = Blow(1, 10), himself = Blow(0, 10);
            _s.Down(1);
            _s.Ticks(1);
            int had0 = _s.S(0).Health;
            _s.Hit(1, 10);
            _s.Ticks(1);
            int forTheFallen = had0 - _s.S(0).Health;
            int[] next = Blow(2, 10);
            Stand(2f, 0f, false);
            int[] none = Blow(1, 10);
            _s.Check("RT-04 C09", "only the nearest one on his feet within 5 m; not himself, not somebody on the ground, nothing without the card",
                Is(far, 0, 10, 0) && Is(second, 0, 0, 10) && Is(nearest, 5, 5, 0) && Is(himself, 10, 0, 0) && forTheFallen == 0 && Is(next, 5, 0, 5) && Is(none, 0, 10, 0),
                Say("5.4 m", Row(far), "the second", Row(second), "the nearest", Row(nearest), "himself", Row(himself), "somebody down", forTheFallen, "the next one then", Row(next), "no card", Row(none)));

            Stand(2f);
            _s.S(0).Health = 39;
            int[] human = Blow(1, 10);
            _s.Obey(0, false);
            Stand(2f);
            _s.S(0).Health = 40;
            int[] able = Blow(1, 10);
            _s.S(0).Health = 39;
            int[] weak = Blow(1, 10);
            _s.Obey(0, true);
            _s.Check("RT-04 C09", "a bot stops at less than 40 health, a player does not", Is(human, 5, 5, 0) && Is(able, 5, 5, 0) && Is(weak, 0, 10, 0),
                Say("player with 39", Row(human), "bot with 40", Row(able), "bot with 39", Row(weak)));

            Stand(2f);
            _s.Give(1, CardId.C09);
            int[] both = Blow(1, 10), back = Blow(0, 10);
            var kinds = new List<string>();
            bool every = true;
            foreach (DamageSource source in Enum.GetValues(typeof(DamageSource)))
            {
                if (source == DamageSource.Survivor || source == DamageSource.Debug) continue;
                Stand(2f);
                int[] lost = Blow(1, 10, source);
                every &= Is(lost, 5, 5, 0);
                kinds.Add(source + " " + Row(lost));
            }
            Stand(2f);
            _s.S(0).Health = 3;
            int[] last = Blow(1, 10);
            bool fell = _s.S(0).Life == LifeState.Downed;
            _s.Check("RT-04 C09", "every kind of blow is shared; two who cover each other share it once; whoever covers with 3 health left goes down",
                Is(both, 5, 5, 0) && Is(back, 5, 5, 0) && every && fell && last[1] == 5, Say("both have it", Row(both), Row(back), "kinds", string.Join(", ", kinds), "covers with 3 left", Row(last), "down", fell));
        }

        // C10 ---------------------------------------------------------------------------------------------------------------

        private IEnumerator HotBlood()
        {
            yield return _s.Begin(Setup(802));
            (int used, int heads) Shot(int health, float height, WeaponId weapon = WeaponId.Rifle, float far = 6f, bool card = true, SpecialKind special = SpecialKind.None)
            {
                bool pistol = weapon == WeaponId.Pistol;
                _s.Calm(pistol ? WeaponId.Rifle : weapon);
                if (card) _s.Give(0, CardId.C10);
                _s.Put(0, _s.At(0f));
                if (pistol)
                {
                    _s.Orders[0].SelectWeapon = WeaponSlot.Pistol;
                    _s.Run(1f);
                }
                _s.S(0).Health = health;
                ZombieHandle zombie = _s.Zombie(_s.At(far), _s.Yaw, special);
                _s.Body(zombie).Health = 5000;
                int Left() => pistol ? _s.S(0).Pistol.Magazine : _s.S(0).Primary.Magazine;
                int before = Left();
                List<GameplayEvent> events = _s.Shoot(0, zombie, height);
                return (before - Left(), events.Count(e => e.Type == GameplayEventType.ZombieHit && e.TargetId == zombie.Slot && e.Param == (byte)HitZone.Head));
            }
            var hurt = Shot(29, HeadAt);
            var well = Shot(30, HeadAt);
            var body = Shot(29, ChestAt);
            var plain = Shot(29, HeadAt, card: false);
            _s.Check("RT-04 C10", "below 30 health a round that hits a head stays in the magazine; not at 30, not for a body, not without the card",
                hurt == (0, 1) && well == (1, 1) && body == (1, 0) && plain == (1, 1), Say("29 head", hurt.used, "30 head", well.used, "29 body", body.used, "no card", plain.used, "| heads hit", hurt.heads, well.heads, body.heads, plain.heads));

            var shells = new List<string>();
            bool right = true, kept = false, spent = false;
            foreach (float far in new[] { 2.5f, 4f, 6f, 8f, 10f, 12f })
            {
                if (far > _s.Ahead) break;
                var shot = Shot(29, HeadAt, WeaponId.Shotgun, far);
                right &= shot.used == (shot.heads >= 4 ? 0 : 1);
                kept |= shot.used == 0;
                spent |= shot.used == 1;
                shells.Add(far + " m: " + shot.heads + " pellets, " + (shot.used == 0 ? "kept" : "used"));
            }
            _s.Check("RT-04 C10", "a shell stays when four or more of its pellets hit the head", right && kept && spent, string.Join("; ", shells));
            var small = Shot(29, HeadAt, WeaponId.Pistol);
            var helmet = Shot(29, 1.6f, special: SpecialKind.Helmet);
            _s.Check("RT-04 C10", "the pistol has nothing of it, and a helmet is no head", small.used == 1 && small.heads == 1 && helmet.used == 1 && helmet.heads == 0, Say("pistol", small.used, "helmet", helmet.used, helmet.heads));

            (int health, int medkits) Treat(int health, bool card)
            {
                _s.Calm();
                if (card) _s.Give(0, CardId.C10);
                _s.Put(0, _s.At(0f));
                _s.S(0).Health = health;
                _s.Ticks(2);
                _s.Order(0, CommandButtons.UseMedkit);
                _s.Until(() => _s.S(0).Medkits == 0, 5f);
                _s.Release(0);
                return (_s.S(0).Health, _s.S(0).Medkits);
            }
            var price = Treat(20, true);
            var usual = Treat(20, false);
            var full = Treat(60, true);
            var more = Treat(75, true);
            _s.Calm();
            _s.Give(0, CardId.D1);
            _s.Give(1, CardId.C10);
            _s.Put(0, _s.At(0f));
            _s.Put(1, _s.At(2f));
            _s.Put(2, _s.At(3.4f));
            for (int id = 0; id < 3; id++) _s.S(id).Health = 50;
            _s.Ticks(2);
            _s.Order(0, CommandButtons.UseMedkit);
            _s.Until(() => _s.S(0).Medkits == 0, 5f);
            _s.Release(0);
            _s.Check("RT-04 C10", "the price: nothing brings him over 60, neither his medkit nor a shared one; at 60 or more he keeps the medkit and what he has",
                price == (60, 0) && usual == (80, 0) && full == (60, 1) && more == (75, 1) && _s.S(1).Health == 60 && _s.S(2).Health == 75,
                Say("from 20", price.health, "without the card", usual.health, "at 60", full.health, "medkits", full.medkits, "at 75", more.health, "medkits", more.medkits, "shared", _s.S(1).Health, "another one", _s.S(2).Health));

            // It is no card for a bot: it takes it only when there is nothing else.
            int offered = 0, taken = 0;
            for (ulong seed = 1; seed <= 60 && offered < 8; seed++)
            {
                CardConfig cards = _s.Sim.Config.Cards;
                if (!Enumerable.Range(1, 5).Any(id => Cards(CardOffers.Personal(810 + seed, id, 0, 0, 0u, cards)).Contains(CardId.C10))) continue;
                yield return _s.Begin(Setup(810 + seed));
                for (int id = 1; id < 6; id++) _s.SetBrain(id, null);
                _s.Ticks(3);
                int[] who = Enumerable.Range(1, 5).Where(id => Cards(_s.Hand(id).Offer).Contains(CardId.C10)).ToArray();
                _s.Card(0, CardAction.Take1);
                _s.Until(() => Enumerable.Range(1, 5).All(id => _s.Hand(id).Owned != 0u), 30f);
                offered += who.Length;
                taken += who.Count(id => _s.Owns(id, CardId.C10));
            }
            _s.Check("RT-05 C10", "a bot does not take it", offered >= 5 && taken == 0, Say("offered", offered, "taken", taken));
        }

        // C11 ---------------------------------------------------------------------------------------------------------------

        private IEnumerator NotDoneYet()
        {
            yield return _s.Begin(Setup(803));
            void Fall(bool card, WeaponId weapon = WeaponId.Rifle, Action before = null)
            {
                _s.Calm(weapon);
                if (card) _s.Give(0, CardId.C11);
                _s.Put(0, _s.At(0f));
                before?.Invoke();
                _s.Ticks(2);
                _s.Down(0);
                _s.Run(0.9f);
            }
            // Seconds he has won by a kill, what he holds, and what is left on the clock.
            (float gained, WeaponSlot holds, float left, bool killed) KillFromTheGround(bool card, float clock)
            {
                Fall(card);
                ZombieHandle zombie = _s.Zombie(_s.At(6f), _s.Yaw);
                _s.Body(zombie).Health = 1;
                _s.Orders[0].Buttons = CommandButtons.Aim;
                _s.Aim(0, _s.Z(zombie).Position + Vector3.up * ChestAt);
                _s.Ticks(30);
                _s.S(0).BleedoutLeft = clock;
                uint from = _s.Sim.Match.Tick;
                _s.Shoot(0, zombie, ChestAt);
                float passed = (_s.Sim.Match.Tick - from) * Tick;
                return (_s.S(0).BleedoutLeft - clock + passed, _s.S(0).Active, _s.S(0).BleedoutLeft, !_s.Alive(zombie));
            }
            var with = KillFromTheGround(true, 20f);
            var without = KillFromTheGround(false, 20f);
            var most = KillFromTheGround(true, 40f);
            _s.Check("RT-04 C11", "on the ground the rifle stays in his hands and every kill gives 1.5 s; without the card it is the pistol and no time",
                with.killed && without.killed && with.holds == WeaponSlot.Primary && Close(with.gained, 1.5f, 0.05f) && without.holds == WeaponSlot.Pistol && Close(without.gained, 0f, 0.05f),
                Say("gains", with.gained, "holds", with.holds, "| without", without.gained, without.holds, without.killed));
            _s.Check("RT-04 C11", "never more than 40 s", most.killed && most.left <= 40.001f && most.left > 39.8f, Say("left", most.left));

            Fall(true);
            _s.Orders[0].SelectWeapon = WeaponSlot.Pistol;
            _s.Run(0.9f);
            WeaponSlot small = _s.S(0).Active;
            _s.Orders[0].SelectWeapon = WeaponSlot.Primary;
            _s.Run(0.9f);
            WeaponSlot big = _s.S(0).Active;
            _s.Orders[0].SelectWeapon = WeaponSlot.None;
            float reload = Reload(0);
            int loaded = _s.S(0).Primary.Magazine;
            Fall(false);
            _s.Orders[0].SelectWeapon = WeaponSlot.Primary;
            _s.Run(0.9f);
            WeaponSlot plain = _s.S(0).Active;
            _s.Orders[0].SelectWeapon = WeaponSlot.None;
            Fall(true, WeaponId.Machete);
            WeaponSlot blade = _s.S(0).Active;
            Fall(true, WeaponId.Rifle, () => _s.S(0).Primary.Magazine = _s.S(0).Primary.Reserve = 0);
            WeaponSlot empty = _s.S(0).Active;
            _s.Check("RT-04 C11", "he may change guns and reload there; a machete or a gun without a round gives way to the pistol, and without the card there is only that",
                small == WeaponSlot.Pistol && big == WeaponSlot.Primary && loaded == 30 && Close(reload, 2.2f, 0.06f) && plain == WeaponSlot.Pistol && blade == WeaponSlot.Pistol && empty == WeaponSlot.Pistol,
                Say("changes to", small, "and back", big, "reload", reload, "rounds", loaded, "without the card", plain, "machete", blade, "empty", empty));

            float Help(bool card, bool team)
            {
                _s.Calm();
                if (card) _s.Give(1, CardId.C11);
                if (team) _s.Give(0, CardId.D5);
                _s.Put(1, _s.At(0f));
                _s.Put(2, _s.At(1f));
                _s.LookAt(2, _s.At(0f));
                _s.Ticks(2);
                _s.Down(1);
                _s.Ticks(2);
                _s.Order(2, CommandButtons.Interact, InteractKind.Revive, 1);
                float seconds = _s.Until(() => _s.S(1).Life == LifeState.Healthy, 9f);
                _s.Release(2);
                return seconds;
            }
            float slow = Help(true, false), normal = Help(false, false), together = Help(true, true), quick = Help(false, true);
            _s.Check("RT-04 C11", "the price: it takes 6 s to help him up instead of 4; with D5 it still costs more than for anybody else",
                Close(slow, 6f, 0.08f) && Close(normal, 4f, 0.08f) && Close(quick, 2.5f, 0.08f) && together > quick + 0.5f && together < slow, Say("him", slow, "anybody", normal, "with D5: him", together, "anybody", quick));
        }

        // C16 ---------------------------------------------------------------------------------------------------------------

        private IEnumerator LampOnHim()
        {
            yield return _s.Begin(Setup(804));
            float start = Mathf.Min(_s.Ahead, 21f);
            ZombieHandle Comes(SpecialKind kind, bool card, float far)
            {
                _s.Calm();
                if (card) _s.Give(0, CardId.C16);
                _s.Put(0, _s.At(0f));
                ZombieHandle zombie = _s.Zombie(_s.At(far), _s.Yaw + 180f, kind, SpawnKind.Group, _s.At(0f));
                _s.Run(0.4f);
                return zombie;
            }
            // Metres per second of the zombie while he looks at it, through the sights or not.
            float Walks(ZombieHandle zombie, float seconds, bool aims, Func<bool> stop = null, float beside = 0f)
            {
                Vector3 last = _s.Z(zombie).Position;
                float way = 0f;
                int ticks = 0;
                for (int most = Mathf.RoundToInt(seconds * SimTime.TicksPerSecond); ticks < most && (stop == null || !stop()); ticks++)
                {
                    _s.Orders[0].Buttons = aims ? CommandButtons.Aim : CommandButtons.None;
                    _s.Aim(0, _s.Z(zombie).Position + Vector3.up * 1.2f);
                    _s.Orders[0].Yaw += beside;
                    _s.Ticks(1);
                    way += RogueStage.Flat(_s.Z(zombie).Position, last);
                    last = _s.Z(zombie).Position;
                }
                return ticks == 0 ? 0f : way / (ticks * Tick);
            }
            ZombieHandle special = Comes(SpecialKind.Helmet, true, start);
            uint from = _s.Sim.Match.Tick;
            float usual = Walks(special, 1.4f, true);
            Walks(special, 1f, true, () => _s.Hand(0).LampLeft > 0f);
            float after = (_s.Sim.Match.Tick - from) * Tick, clock = _s.Hand(0).LampLeft;
            Walks(special, 0.2f, false);
            float slow = Walks(special, 0.8f, false);
            uint lit = _s.Sim.Match.Tick;
            bool ended = false;
            float again = -1f;
            Walks(special, 3f, false, () => ended = _s.Hand(0).LampLeft <= 0f);
            float lasted = 1f + (_s.Sim.Match.Tick - lit) * Tick;
            if (ended && RogueStage.Flat(_s.Z(special).Position, _s.S(0).Position) > 4f)
            {
                Walks(special, 0.2f, false);
                again = Walks(special, 0.3f, false);
            }
            _s.Check("RT-04 C16", "a special zombie that stays in his light for 1.5 s walks at 60 % of its speed for 3 s, also when the light is off again",
                Close(after, 1.5f, 0.07f) && Close(clock, 3f, 0.05f) && usual > 1f && slow / usual > 0.54f && slow / usual < 0.66f && ended && Close(lasted, 3f, 0.1f) && (again < 0f || again > usual * 0.9f),
                Say("lit after", after, "for", clock, "speed", usual, "then", slow, "share", slow / Mathf.Max(0.01f, usual), "lasts", lasted, "afterwards", again));

            special = Comes(SpecialKind.Helmet, true, start);
            Walks(special, 1.2f, true);
            Walks(special, 0.1f, false);
            Walks(special, 1.2f, true);
            float broken = _s.Hand(0).LampLeft;
            special = Comes(SpecialKind.Helmet, true, start);
            Walks(special, 2.2f, true, null, 15f);
            float aside = _s.Hand(0).LampLeft;
            special = Comes(SpecialKind.Helmet, false, start);
            Walks(special, 2.2f, true);
            float none = _s.Hand(0).LampLeft;
            ZombieHandle ordinary = Comes(SpecialKind.None, true, start);
            Walks(ordinary, 2.2f, true);
            float common = _s.Hand(0).LampLeft;
            ZombieHandle doll = Comes(SpecialKind.Mannequin, true, 8f);
            Walks(doll, 2.5f, true);
            float asleep = _s.Hand(0).LampLeft;
            SpecialPhase phase = _s.Special(doll).Phase;
            _s.Check("RT-04 C16", "nothing when the light goes out in between, points 15 degrees past it, falls on an ordinary zombie or without the card; a mannequin that still pretends is not told apart",
                broken <= 0f && aside <= 0f && none <= 0f && common <= 0f && (asleep <= 0f || phase != SpecialPhase.Dormant), Say("broken off", broken, "beside", aside, "no card", none, "ordinary", common, "mannequin", asleep, phase));

            // The price: seen from 40 m while he aims, from no more than 25 m otherwise.
            bool found = false;
            Vector3 mine = default, its = default;
            foreach (Vector3 place in _s.Sim.Level.Route.Select(n => n.Position).Concat(_s.Sim.Level.HoldoutPoints.Select(p => p.Position)))
            {
                if (found || !_s.Sim.Context.Nav.TrySample(place, 1f, out mine)) continue;
                for (int turn = 0; turn < 72 && !found; turn++)
                    foreach (float far in new[] { 37f, 34f, 31f, 28f })
                    {
                        Vector3 wanted = mine + Quaternion.Euler(0f, turn * 5f, 0f) * Vector3.forward * far;
                        if (!_s.Sim.Context.Nav.TrySample(wanted, 0.4f, out its) || Mathf.Abs(its.y - mine.y) > 0.3f || !_s.Sim.Context.World.HasLineOfSight(mine + Vector3.up * 1.6f, its + Vector3.up * 1.6f)) continue;
                        found = true;
                        break;
                    }
                if (found) break;
            }
            if (!found)
            {
                _s.Check("RT-04 C16", "the price: he is seen from 40 m while the lamp burns", false, "no line of 28 m to try it on in this level");
                yield break;
            }
            for (int i = 0; i < _s.Sim.GateCount; i++) _s.OpenGate(i);
            int Seen(bool card, bool aims)
            {
                _s.Calm();
                if (card) _s.Give(0, CardId.C16);
                _s.Put(0, mine);
                ZombieHandle zombie = _s.Zombie(its, RogueStage.YawTo(its, mine));
                _s.LookAt(0, its);
                _s.Orders[0].Buttons = aims ? CommandButtons.Aim : CommandButtons.None;
                bool seen = false;
                _s.Run(2.5f, () => seen |= _s.Z(zombie).TargetSurvivorId == 0);
                return seen ? 1 : 0;
            }
            int lamp = Seen(true, true), dark = Seen(true, false), nobody = Seen(false, true);
            _s.Check("RT-04 C16", "the price: he is seen from " + RogueStage.Flat(mine, its).ToString("0") + " m while the lamp burns, and only then", lamp == 1 && dark == 0 && nobody == 0, Say("aims", lamp, "does not aim", dark, "aims without the card", nobody));
        }

        // D3 ----------------------------------------------------------------------------------------------------------------

        private IEnumerator GateInAHurry()
        {
            var opened = new float[2, 2];
            var asked = new int[2];
            var natural = new int[2];
            var when = new float[2];
            foreach (int card in new[] { 0, 1 })
            {
                yield return _s.Begin(new MatchSetup { Seed = 805, HumanPrimary = WeaponId.Rifle, Debug = new DebugOptions { Invulnerable = true } });
                _s.Calm();
                if (card == 1) _s.Give(0, CardId.D3);
                for (int gate = 0; gate < 2; gate++)
                {
                    Vector3 place = _s.Sim.Level.Gates[gate].SwitchPosition;
                    if (!_s.Beside(place, 0.4f, 1.7f, out Vector3 feet)) throw new InvalidOperationException("No place at switch " + gate);
                    _s.Put(0, feet);
                    _s.LookAt(0, new Vector3(place.x, 0f, place.z));
                    _s.Release(0);
                    _s.Log.Clear();
                    _s.Order(0, CommandButtons.Interact, InteractKind.OpenGate, gate);
                    if (_s.Until(() => _s.Count(GameplayEventType.GateActivated) > 0, 4f) < 0f) throw new InvalidOperationException("Nobody can open gate " + gate);
                    _s.Release(0);
                    int at = gate;
                    opened[card, gate] = _s.Until(() => _s.Count(GameplayEventType.GateOpened, e => e.TargetId == at) > 0, 40f) + 2f * Tick;
                    if (gate > 0) continue;
                    _s.Until(() => _s.Count(GameplayEventType.HordeStarted, e => e.Param2 == (byte)SpawnKind.Horde) > 0, 60f);
                    asked[card] = _s.Log.Where(e => e.Type == GameplayEventType.HordeStarted && e.Param2 == (byte)SpawnKind.Horde).Select(e => e.Amount).FirstOrDefault();
                    // The next one comes by itself.
                    _s.Log.Clear();
                    when[card] = _s.Until(() => _s.Count(GameplayEventType.HordeStarted, e => e.Param2 == (byte)SpawnKind.Horde) > 0, 240f);
                    natural[card] = _s.Log.Where(e => e.Type == GameplayEventType.HordeStarted && e.Param2 == (byte)SpawnKind.Horde).Select(e => e.Amount).FirstOrDefault();
                }
            }
            _s.Check("RT-04 D3", "both gates open in half the time", Close(opened[1, 0], opened[0, 0] * 0.5f, 0.1f) && Close(opened[1, 1], opened[0, 1] * 0.5f, 0.1f) && opened[0, 0] > 5f,
                Say("first", opened[0, 0], "then", opened[1, 0], "| second", opened[0, 1], "then", opened[1, 1]));
            _s.Check("RT-04 D3", "the price: the horde a gate calls is 30 % larger, the next one by itself is as large as ever", asked[0] > 5 && Mathf.Abs(asked[1] - asked[0] * 1.3f) <= 1f && natural[0] > 0 && Mathf.Abs(natural[1] - natural[0]) <= 1,
                Say("asked for", asked[0], "then", asked[1], "| by itself", natural[0], "after", when[0], "then", natural[1], "after", when[1]));
        }

        // D4 ----------------------------------------------------------------------------------------------------------------

        private struct Told
        {
            public string Kind;
            /// <summary>First zombie, seconds after the bell; and the planned moment.</summary>
            public float Lead, At;
            public int Sides, Amount, Rang;
            /// <summary>The largest angle, seen from the team, between where a zombie came out and the nearest of the places that were told.</summary>
            public float Off;
        }

        /// <summary>What the bell said about every horde, against where and when its zombies really came out.</summary>
        private List<Told> Bells(IList<GameplayEvent> log, Vector3 team, uint begins)
        {
            var told = new List<Told>();
            var hordes = log.Where(e => e.Type == GameplayEventType.ZombieSpawned && (e.Param == (byte)SpawnKind.Horde || e.Param == (byte)SpawnKind.HoldoutWave || e.Param == (byte)SpawnKind.FinalWave)).ToList();
            var bells = log.Where(e => e.Type == GameplayEventType.BellRung).ToList();
            // Zombies of one horde come within a few seconds of each other; between two hordes there is more time.
            for (int i = 0; i < hordes.Count;)
            {
                int end = i + 1;
                while (end < hordes.Count && hordes[end].Param == hordes[i].Param && hordes[end].Tick - hordes[end - 1].Tick < 4 * SimTime.TicksPerSecond) end++;
                var group = hordes.GetRange(i, end - i);
                uint first = group[0].Tick;
                var mine = bells.Where(b => b.Tick <= first && b.Tick + 20 * SimTime.TicksPerSecond > first).ToList();
                if (mine.Count > 0)
                {
                    uint last = mine.Max(b => b.Tick);
                    mine = mine.Where(b => b.Tick == last).ToList();
                }
                float off = 0f;
                foreach (GameplayEvent z in group.Take(12))
                    if (mine.Count > 0) off = Mathf.Max(off, mine.Min(b => Vector3.Angle(Level(b.Position - team), Level(z.Position - team))));
                told.Add(new Told
                {
                    Kind = ((SpawnKind)group[0].Param).ToString(), Lead = mine.Count > 0 ? (first - mine[0].Tick) * Tick : -1f, At = (first - begins) * Tick,
                    Sides = mine.Count > 0 ? mine[0].Param2 : 0, Rang = mine.Count, Amount = mine.Count > 0 ? mine[0].Amount : 0, Off = off
                });
                i = end;
            }
            return told;
        }

        private static Vector3 Level(Vector3 way) => new Vector3(way.x, 0f, way.z);

        /// <summary>Eight seconds before, or as early as the stand allows; the director of the hordes looks twice a second. A wave that comes with the call itself is told by nobody.</summary>
        private static bool InTime(Told t) => t.At < 1.5f ? t.Lead < t.At + 0.1f : t.Lead >= Mathf.Min(8f, t.At) - 0.6f;

        private static string Tell(IEnumerable<Told> told) => string.Join(" | ", told.Select(t => t.Kind + " at " + t.At.ToString("0") + " s: " + (t.Lead < 0f ? "no bell" : "bell " + t.Lead.ToString("0.0") + " s before, " + t.Rang + " of " + t.Sides + " sides, " + t.Off.ToString("0") + " degrees off")));

        private IEnumerator BellBefore()
        {
            var rests = new float[2];
            var first = new List<Told>[2];
            foreach (int card in new[] { 0, 1 })
            {
                yield return _s.Begin(new MatchSetup { Seed = 806, HumanPrimary = WeaponId.Rifle, Debug = new DebugOptions { Invulnerable = true } });
                _s.Calm();
                if (card == 1) _s.Give(0, CardId.D4);
                uint from = _s.Sim.Match.Tick;
                uint rest = 0u, build = 0u;
                _s.Run(330f, () =>
                {
                    foreach (GameplayEvent e in _s.Sim.Events)
                    {
                        if (e.Type != GameplayEventType.PacingChanged) continue;
                        if (e.Param == (byte)PacingPhase.Rest && rest == 0u) rest = e.Tick;
                        else if (e.Param != (byte)PacingPhase.Rest && rest > 0u && build == 0u) build = e.Tick;
                    }
                    return build > 0u && _s.Count(GameplayEventType.ZombieSpawned, e => e.Param == (byte)SpawnKind.Horde && e.Tick > build) > 6;
                });
                rests[card] = build > 0u ? (build - rest) * Tick : -1f;
                Vector3 team = _s.Sim.Level.SurvivorSpawns[0].Position;
                first[card] = Bells(_s.Log, team, from);
            }
            _s.Check("RT-04 D4", "on the way a bell tells of every horde 8 s before the first of them comes out, once for every side, and they do come from there; without the card there is none",
                first[1].Count >= 2 && first[1].All(t => t.Lead >= 7.9f && t.Rang == t.Sides && t.Sides >= 1 && t.Off < 30f) && first[0].Count >= 1 && first[0].All(t => t.Lead < 0f), Tell(first[1]) + "   without: " + Tell(first[0]));
            _s.Check("RT-04 D4", "the price: twelve seconds of rest between two hordes instead of twenty", rests[0] >= 19.9f && rests[0] < 21f && rests[1] >= 11.9f && rests[1] < 13f, Say("rest", rests[0], "with the card", rests[1]));

            // The stand of a stage: the waves come when they always come, but they are told of.
            RunConfig config = Trip;
            var waves = new List<Told>[2];
            var plan = With(1, RouteMark.Familiar, config);
            foreach (int card in new[] { 0, 1 })
            {
                yield return _s.Begin(StageOf(plan.run, 1, plan.choices, true));
                _s.Calm();
                if (card == 1) _s.Give(0, CardId.D4);
                Breaker();
                _s.Log.Clear();
                uint from = _s.Sim.Match.Tick;
                _s.Run(config.holds[1].seconds + 1f);
                waves[card] = Bells(_s.Log, Way.Breaker, from);
            }
            bool same = waves[0].Count == waves[1].Count && waves[0].Zip(waves[1], (a, b) => Mathf.Abs(a.At - b.At) < 1.5f).All(x => x);
            _s.Check("RT-04 D4", "at a stand too: every wave is told 8 s before, or as early as the stand allows, and none comes earlier or later for it",
                waves[1].Count >= 2 && waves[1].All(t => InTime(t) && t.Rang == t.Sides && t.Off < 40f) && same, Tell(waves[1]) + "   without: " + Tell(waves[0]));

            // In front of the radio the zombies the team ran past come in waves, and then the boss, who has signs of his own as his chorus has.
            _s.Debts = true;
            yield return AtTheRadio(new MatchSetup { Seed = 807, HumanPrimary = WeaponId.Rifle, Debug = new DebugOptions { Invulnerable = true } }, 0, 1, 2, 3, 4, 5);
            _s.Debts = false;
            _s.Give(0, CardId.D4);
            CallHim();
            uint begins = _s.Sim.Match.Tick;
            _s.Run(100f);
            List<float> his = _s.Log.Where(e => e.Type == GameplayEventType.BossArrived || e.Type == GameplayEventType.BossChorus).Select(e => (e.Tick - (float)begins) * Tick).ToList();
            List<Told> alone = Bells(_s.Log, _s.Sim.Level.RescueZoneCenter, begins).Where(t => !his.Any(h => Mathf.Abs(h - t.At) < 1.5f)).ToList();
            _s.Check("RT-04 D4", "after the call the waves of those the team ran past are told as well, all but the first, which comes at once", alone.Count >= 2 && alone.All(InTime),
                Tell(alone) + "   he and his chorus at " + string.Join(", ", his.Select(h => h.ToString("0"))));
        }

        // D6 ----------------------------------------------------------------------------------------------------------------

        private IEnumerator HornInTheStand()
        {
            RunConfig config = Trip;
            var sizes = new List<int>[2];
            string place = "";
            foreach (int used in new[] { 0, 1 })
            {
                yield return _s.Begin(StageOf(5, 1, 0, true));
                _s.Calm();
                _s.Give(0, CardId.D6);
                _s.Ticks(70);
                HornMode there = _s.TeamCards.Horn;
                Vector3 horn = _s.TeamCards.HornPlace;
                if (there != HornMode.Ready || !_s.Beside(horn, 0.2f, 1.6f, out Vector3 feet))
                {
                    _s.Check("RT-04 D6", "the stand has a loudspeaker within reach", false, Say(there, horn));
                    yield break;
                }
                place = "from the breaker " + RogueStage.Flat(horn, Way.Breaker).ToString("0.0") + " m";
                _s.Put(1, feet);
                _s.LookAt(1, horn);
                _s.Release(1);
                _s.Order(1, CommandButtons.Interact, InteractKind.StartHorn);
                _s.Ticks(4);
                _s.Release(1);
                bool early = _s.Count(GameplayEventType.HornStarted) > 0;
                _s.Put(1, _s.Sim.Level.SurvivorSpawns[1].Position);
                Breaker();
                _s.Log.Clear();
                if (used == 1)
                {
                    // Not on the way of the first wave.
                    _s.Run(1f);
                    Vector3 Around(float least, float most, float fromBreaker)
                    {
                        for (int turn = 0; turn < 72; turn++)
                            for (float far = least; far <= most; far += 1f)
                            {
                                Vector3 wanted = horn + Quaternion.Euler(0f, turn * 5f, 0f) * Vector3.forward * far;
                                if (_s.Sim.Context.Nav.TrySample(wanted, 0.4f, out Vector3 on) && Mathf.Abs(on.y - horn.y) < 0.4f && Enumerable.Range(0, 6).All(id => id == 1 || RogueStage.Flat(_s.S(id).Position, on) > fromBreaker) &&
                                    _s.Sim.Context.Nav.TryPath(on, horn, new Vector3[64], out int corners, out bool whole) && whole) return on;
                            }
                        throw new InvalidOperationException("No place " + least + " to " + most + " m from the loudspeaker.");
                    }
                    Vector3 inside = Around(16f, 30f, 10f);
                    ZombieHandle near = _s.Zombie(inside, 0f, SpecialKind.None, SpawnKind.Group, _s.S(0).Position);
                    ZombieHandle helmet = _s.Zombie(Around(14f, 26f, 9f), 0f, SpecialKind.Helmet, SpawnKind.Group, _s.S(0).Position);
                    // One that has somebody right in front of it.
                    _s.Spot(_s.S(0).Position, 2f, 4.5f, out Vector3 close);
                    ZombieHandle busy = _s.Zombie(close, RogueStage.YawTo(close, _s.S(0).Position), SpecialKind.None, SpawnKind.Group, _s.S(0).Position);
                    bool outer = true;
                    Vector3 outside = default;
                    try { outside = Around(36.5f, 60f, 8f); } catch (InvalidOperationException) { outer = false; }
                    ZombieHandle beyond = outer ? _s.Zombie(outside, 0f) : default;
                    _s.Ticks(20);
                    _s.Put(1, feet);
                    _s.LookAt(1, horn);
                    _s.Release(1);
                    _s.Order(1, CommandButtons.Interact, InteractKind.StartHorn);
                    float pressed = _s.Until(() => _s.Count(GameplayEventType.HornStarted) > 0, 1f);
                    _s.Release(1);
                    _s.Put(1, _s.Sim.Level.SurvivorSpawns[1].Position);
                    float clock = _s.TeamCards.HornLeft;
                    float before = RogueStage.Flat(_s.Z(near).Position, horn), helmetBefore = RogueStage.Flat(_s.Z(helmet).Position, horn);
                    bool stays = false;
                    bool hears = false;
                    // How far away one was that went there without being called.
                    float listens = -1f;
                    float reached = -1f;
                    uint start = _s.Sim.Match.Tick;
                    float ended = _s.Until(() =>
                    {
                        stays |= _s.Alive(busy) && _s.Z(busy).TargetSurvivorId == 0 && (_s.Sim.Match.Tick - start) > 60;
                        // The breaker of the stand is loud as well, and it may well go there.
                        if (outer && listens < 0f && _s.Alive(beyond) && _s.Z(beyond).Mode == ZombieMode.Investigate && RogueStage.Flat(_s.Z(beyond).LastKnownPosition, horn) < 3f) listens = RogueStage.Flat(_s.Z(beyond).Position, horn);
                        hears = listens > 35.6f;
                        if (reached < 0f && RogueStage.Flat(_s.Z(near).Position, horn) < 8f) reached = (_s.Sim.Match.Tick - start) * Tick;
                        return _s.TeamCards.Horn == HornMode.Spent;
                    }, 14f);
                    int chasing = _s.Z(near).TargetSurvivorId;
                    float nearEnd = RogueStage.Flat(_s.Z(near).Position, horn), helmetEnd = RogueStage.Flat(_s.Z(helmet).Position, horn);
                    float hunts = _s.Until(() => _s.Z(near).TargetSurvivorId >= 0 || _s.Z(near).Mode == ZombieMode.Investigate, 4f);
                    _s.Put(1, feet);
                    _s.LookAt(1, horn);
                    _s.Release(1);
                    _s.Order(1, CommandButtons.Interact, InteractKind.StartHorn);
                    _s.Ticks(5);
                    _s.Release(1);
                    int starts = _s.Count(GameplayEventType.HornStarted);
                    _s.Put(1, _s.Sim.Level.SurvivorSpawns[1].Position);
                    _s.Check("RT-04 D6", "one loudspeaker at the stand, for one press and only during the stand: it plays for 12 s, once",
                        !early && pressed >= 0f && Close(clock, 12f, 0.1f) && Close(ended, 12f, 0.2f) && starts == 1, Say(place, "before the stand", early, "clock", clock, "ends after", ended, "starts", starts));
                    _s.Check("RT-04 D6", "ordinary zombies within 35 m leave the hunt and come to it; one with somebody right in front of it does not, nor one farther away, nor a special one",
                        (reached >= 0f || nearEnd < before - 8f) && chasing < 0 && stays && (!outer || !hears) && !(helmetEnd < 6f && helmetBefore > 12f),
                        Say("one", before, "m away, reaches it after", reached, "then", nearEnd, "target", chasing, "| busy one keeps on", stays, "| beyond 35 m", !outer ? "no such place" : listens < 0f ? "does not care" : "listens from " + listens.ToString("0.0") + " m", "| helmet", helmetBefore, "then", helmetEnd, "| hunts again after", hunts));
                }
                _s.Run(Mathf.Max(1f, config.holds[1].seconds - (_s.Sim.Match.HoldoutSeconds - _s.Sim.Match.PhaseTimeLeft)) - 2f);
                sizes[used] = _s.Log.Where(e => e.Type == GameplayEventType.HordeStarted && (e.Param2 == (byte)SpawnKind.HoldoutWave || e.Param2 == (byte)SpawnKind.FinalWave)).Select(e => e.Amount).ToList();
            }
            // The first wave of the stand is out when it starts; the one after it pays.
            int changed = sizes[0].Zip(sizes[1], (a, b) => b - a).Count(d => d > 1);
            int which = sizes[0].Zip(sizes[1], (a, b) => b - a).ToList().FindIndex(d => d > 1);
            _s.Check("RT-04 D6", "the price: the next wave is 20 % larger, and only that one", sizes[0].Count == sizes[1].Count && changed == 1 && which >= 0 && Mathf.Abs(sizes[1][which] - sizes[0][which] * 1.2f) <= 1.1f, Say("waves", Row(sizes[0]), "with the loudspeaker", Row(sizes[1])));
        }

        // D7 ----------------------------------------------------------------------------------------------------------------

        private static MatchSetup StageWith(ulong run, int stage, params CardId[] team)
        {
            MatchSetup setup = StageOf(run, stage, 0, true);
            // Only a team that comes out of a stage brings something along.
            setup.Carry.Team = Enumerable.Range(0, 6).Select(id => new CarriedSurvivor
            {
                Health = 100, Medkits = 1, Primary = new WeaponState { Id = WeaponId.Rifle, Magazine = 30, Reserve = 90 }, Pistol = new WeaponState { Id = WeaponId.Pistol, Magazine = 12, Reserve = 36 }
            }).ToArray();
            foreach (CardId card in team) setup.Carry.TeamCards |= RogueStage.Bit(card);
            return setup;
        }

        private List<int> Lying(Func<PickupState, bool> which = null) => Enumerable.Range(0, _s.Sim.PickupCount).Where(i => _s.Sim.Pickup(i).Available && (which == null || which(_s.Sim.Pickup(i)))).ToList();

        private IEnumerator StashOfThree()
        {
            var report = new List<string>();
            bool good = true;
            int marked = -1;
            for (ulong run = 1; run <= 8; run++)
            {
                int stage = 1 + (int)(run % 3);
                yield return _s.Begin(StageWith(run, stage));
                List<int> plain = Lying();
                yield return _s.Begin(StageWith(run, stage, CardId.D7));
                List<int> with = Lying(), extra = with.Except(plain).ToList(), stash = Enumerable.Range(0, _s.Sim.PickupCount).Where(i => _s.TeamCards.IsStashed(i)).ToList();
                bool fine = plain.All(with.Contains) && extra.Count == 3 && extra.SequenceEqual(stash) && extra.All(i => _s.Sim.Pickup(i).Kind == PickupKind.Medkit || _s.Sim.Pickup(i).Kind == PickupKind.AmmoBox);
                good &= fine;
                report.Add("run " + run + " stage " + (stage + 1) + ": " + plain.Count + "+" + extra.Count + " " + string.Join("/", extra.Select(i => _s.Sim.Pickup(i).Kind)) + (fine ? "" : " WRONG stash " + stash.Count));
            }
            _s.Check("RT-04 D7", "the next stage has three medkits or boxes more, on places that would have been empty, and they are marked", good, string.Join("; ", report));

            var calls = new List<string>();
            bool paid = true;
            foreach (ulong run in new ulong[] { 11, 12, 13 })
            {
                yield return _s.Begin(StageWith(run, 1, CardId.D7));
                _s.Calm();
                // Calm has taken the card away with everything else of the team.
                _s.Give(0, CardId.D7);
                _s.Ticks(2);
                foreach (int id in Enumerable.Range(0, _s.Sim.PickupCount).Where(i => _s.TeamCards.IsStashed(i)).ToArray())
                {
                    marked = id;
                    _s.Sim.Context.Pickups[id].Position = _s.At(1f) + Vector3.up * 0.3f;
                    _s.Put(0, _s.At(0f));
                    _s.S(0).Medkits = 0;
                    _s.S(0).Primary.Reserve = 10;
                    _s.Release(0);
                    _s.Log.Clear();
                    _s.Order(0, CommandButtons.Interact, InteractKind.Pickup, id);
                    _s.Ticks(3);
                    _s.Release(0);
                    bool got = _s.S(0).Medkits == 1 || _s.S(0).Primary.Reserve > 10;
                    int told = _s.Log.Where(e => e.Type == GameplayEventType.StashTaken && e.ActorId == 0 && e.TargetId == id).Select(e => e.Amount).DefaultIfEmpty(-1).First();
                    // Only the zombies of this call: the hordes of the way say so themselves.
                    float all = _s.Until(() => _s.Count(GameplayEventType.ZombieSpawned, e => e.Param == (byte)SpawnKind.Horde) >= told, 12f);
                    int came = _s.Count(GameplayEventType.ZombieSpawned, e => e.Param == (byte)SpawnKind.Horde);
                    bool fine = got && told >= 4 && told <= 6 && all >= 0f;
                    paid &= fine;
                    calls.Add((_s.Sim.Pickup(id).Kind == PickupKind.Medkit ? "medkit" : "box") + " calls " + told + ", " + came + " there after " + all.ToString("0.0") + " s" + (fine ? "" : " WRONG" + (got ? "" : " not taken")));
                }
            }
            _s.Check("RT-04 D7", "the price: whoever takes one of them calls four to six zombies", paid && calls.Count >= 6, string.Join("; ", calls));

            yield return _s.Begin(StageWith(14, 1, CardId.D7));
            _s.Calm();
            _s.Give(0, CardId.D7);
            _s.Ticks(2);
            int ordinary = Lying(p => p.Kind == PickupKind.Medkit).Where(i => !_s.TeamCards.IsStashed(i)).DefaultIfEmpty(-1).First();
            int kept = Enumerable.Range(0, _s.Sim.PickupCount).Where(i => _s.TeamCards.IsStashed(i)).DefaultIfEmpty(-1).First();
            string bots = "nothing to compare";
            bool left = false, takes = false;
            if (ordinary >= 0 && kept >= 0)
            {
                _s.Sim.Context.Pickups[kept].Kind = PickupKind.Medkit;
                _s.Sim.Context.Pickups[kept].Position = _s.At(3f, 0.8f) + Vector3.up * 0.3f;
                _s.Sim.Context.Pickups[ordinary].Position = _s.At(3f, -0.8f) + Vector3.up * 0.3f;
                for (int id = 0; id < 6; id++)
                {
                    _s.Put(id, _s.At(0.5f + 0.4f * id, id % 2 == 0 ? 0.5f : -0.5f));
                    _s.S(id).Medkits = 0;
                    _s.S(id).Health = 45;
                }
                // What the player needs or looks at is his.
                _s.S(0).Medkits = 1;
                _s.LookAwayFrom(0, _s.At(3f));
                for (int id = 1; id < 6; id++) _s.SetBrain(id, null);
                _s.Run(20f);
                left = _s.Sim.Pickup(kept).Available;
                takes = !_s.Sim.Pickup(ordinary).Available;
                bots = "the marked one " + (left ? "stays" : "is taken") + ", the other one " + (takes ? "is taken" : "stays");
            }
            _s.Check("RT-05 D7", "bots leave the marked ones to the players, and take the others", left && takes, bots);
        }

        // D8 ----------------------------------------------------------------------------------------------------------------

        private IEnumerator SpreeAtTheStand()
        {
            var boxes = new List<string>();
            bool fewer = true;
            for (ulong run = 1; run <= 9; run++)
            {
                int stage = 1 + (int)(run % 3);
                yield return _s.Begin(StageWith(run, stage));
                int usual = Lying(p => p.Kind == PickupKind.AmmoBox).Count;
                yield return _s.Begin(StageWith(run, stage, CardId.D8));
                int left = Lying(p => p.Kind == PickupKind.AmmoBox).Count;
                fewer &= left == Mathf.Max(Mathf.Min(1, usual), usual - 2);
                boxes.Add("stage " + (stage + 1) + ": " + usual + " then " + left);
            }
            _s.Check("RT-04 D8", "the price: two boxes fewer in every stage, but never the last one", fewer, string.Join("; ", boxes));

            yield return _s.Begin(StageOf(6, 1, 0, true));
            _s.Calm();
            _s.Give(0, CardId.D8);
            int Cost(int reserve, out float seconds)
            {
                _s.S(1).Primary.Reserve = reserve;
                seconds = Reload(1);
                return reserve - _s.S(1).Primary.Reserve;
            }
            int before = Cost(80, out _);
            Breaker();
            float clock = _s.TeamCards.SpreeLeft;
            uint from = _s.Sim.Match.Tick;
            int during = Cost(80, out float took);
            int full = _s.S(1).Primary.Magazine;
            int zero = Cost(0, out float bare);
            int filled = _s.S(1).Primary.Magazine;
            // One that begins in the last moment is still free.
            _s.Until(() => _s.TeamCards.SpreeLeft <= 0.5f, 25f);
            int late = Cost(80, out _);
            _s.Until(() => _s.TeamCards.SpreeLeft <= 0f, 25f);
            int after = Cost(80, out _);
            _s.S(1).Primary.Reserve = 0;
            _s.S(1).Primary.Magazine = 3;
            _s.Log.Clear();
            _s.Release(1);
            _s.Order(1, CommandButtons.Reload);
            _s.Ticks(5);
            _s.Release(1);
            bool refused = !_s.S(1).Reloading && _s.Rejections(RejectReason.NoAmmo, 1) > 0;
            _s.Check("RT-04 D8", "in the first 20 s of a stand a reload takes nothing from the reserve, not even with an empty one; before and afterwards it does",
                before == 27 && Close(clock, 20f, 0.2f) && during == 0 && full == 30 && Close(took, 2.2f, 0.06f) && zero == 0 && filled == 30 && late == 0 && after == 27 && refused,
                Say("before the stand", before, "clock", clock, "during", during, "with an empty reserve", filled, "rounds after", bare, "| begun in the last half second", late, "| afterwards", after, "refused with nothing", refused));

            // The fight with the boss is the stand of the last stage: the clock begins when he is there, not with the call (lead, 27/12 15:46).
            yield return AtTheRadio(StageOf(18, 3, 0, true), 0, 1, 2, 3, 4, 5);
            _s.Give(0, CardId.D8);
            _s.Ticks(3);
            float early = _s.TeamCards.SpreeLeft;
            CallHim();
            // The zombies the team ran past come before him.
            _s.Until(() => _s.TeamCards.SpreeLeft > 0f, 120f);
            float his = _s.TeamCards.SpreeLeft;
            uint begun = _s.Sim.Match.Tick;
            GameplayEvent came = _s.Log.FirstOrDefault(e => e.Type == GameplayEventType.BossArrived);
            float apart = came.Tick > 0u ? (begun - (float)came.Tick) * Tick : -1f;
            _s.Check("RT-04 D8", "against the boss the twenty seconds begin with him", early == 0f && came.Tick > 0u && Mathf.Abs(apart) < 0.15f && Close(his, 20f, 0.2f), Say("before the call", early, "he comes", came.Tick > 0u, "clock begins", apart, "s after him with", his));
        }

        // What opens the closed cards --------------------------------------------------------------------------------------

        private static readonly (CardId Card, ChallengeKind Kind, int Count)[] Challenges =
        {
            (CardId.C03, ChallengeKind.Helmets, 5), (CardId.C02, ChallengeKind.Speakers, 3), (CardId.C14, ChallengeKind.Headshots, 120), (CardId.C05, ChallengeKind.CloseKills, 150),
            (CardId.C09, ChallengeKind.Revives, 10), (CardId.C10, ChallengeKind.HurtKills, 40), (CardId.C11, ChallengeKind.DownedKills, 10), (CardId.C16, ChallengeKind.WatchSeconds, 60),
            (CardId.D3, ChallengeKind.Gates, 8), (CardId.D4, ChallengeKind.Specials, 12), (CardId.D6, ChallengeKind.Speakers, 5), (CardId.D7, ChallengeKind.Finds, 30), (CardId.D8, ChallengeKind.Stands, 6)
        };

        /// <summary>
        /// Every deed done with the hands of a survivor. What the player does counts for him; what a bot does in another body, or in his
        /// own while he is away, does not.
        /// </summary>
        private IEnumerator DeedsThatCount()
        {
            ChallengeCounter his = null;
            void Follow()
            {
                his = new ChallengeCounter(_s.Sim, 0);
                _s.EachStep = () =>
                {
                    foreach (GameplayEvent e in _s.Sim.Events) his.OnEvent(e, 0);
                };
            }
            void Fires(int who, float far, float height, int rounds, Func<bool> done, SpecialKind kind = SpecialKind.None, int health = 1, int own = 100)
            {
                _s.Put(who, _s.At(0f));
                _s.S(who).Health = own;
                ZombieHandle zombie = _s.Zombie(_s.At(far), _s.Yaw, kind);
                _s.Ticks(2);
                if (health > 0) _s.Body(zombie).Health = health;
                for (int i = 0; i < rounds && !done(); i++) _s.Shoot(who, zombie, height);
                _s.Ticks(2);
            }
            bool Killed(int who) => _s.Count(GameplayEventType.ZombieKilled, e => e.ActorId == who) > 0;
            var deeds = new (string Name, ChallengeKind Kind, Action<int> Do)[]
            {
                ("knocks a helmet off", ChallengeKind.Helmets, who =>
                {
                    _s.Put(who, _s.At(0f));
                    ZombieHandle zombie = _s.Zombie(_s.At(1.4f), _s.Yaw + 180f, SpecialKind.Helmet);
                    _s.Ticks(2);
                    _s.Shove(who, zombie);
                    _s.Ticks(5);
                }),
                ("breaks a loudspeaker", ChallengeKind.Speakers, who => Fires(who, Mathf.Min(9f, _s.Ahead - 1f), 1.265f, 8, () => _s.Count(GameplayEventType.SpecialPartBroken) > 0, SpecialKind.Speaker, 0)),
                ("a head at 6 m", ChallengeKind.Headshots, who => Fires(who, 6f, HeadAt, 3, () => Killed(who), health: 60)),
                ("a kill at 5 m", ChallengeKind.CloseKills, who => Fires(who, 5f, ChestAt, 3, () => Killed(who))),
                ("helps somebody up", ChallengeKind.Revives, who =>
                {
                    int mate = who == 0 ? 1 : 2;
                    _s.Put(mate, _s.At(0f));
                    _s.Put(who, _s.At(1f));
                    _s.LookAt(who, _s.At(0f));
                    _s.Down(mate);
                    _s.Ticks(2);
                    _s.Order(who, CommandButtons.Interact, InteractKind.Revive, mate);
                    _s.Until(() => _s.S(mate).Life == LifeState.Healthy, 6f);
                    _s.Release(who);
                }),
                ("a kill with 29 health", ChallengeKind.HurtKills, who => Fires(who, 6f, ChestAt, 3, () => Killed(who), own: 29)),
                ("a kill from the ground", ChallengeKind.DownedKills, who =>
                {
                    _s.Put(who, _s.At(0f));
                    _s.Down(who);
                    _s.Run(0.9f);
                    ZombieHandle zombie = _s.Zombie(_s.At(6f), _s.Yaw);
                    _s.Ticks(1);
                    _s.Body(zombie).Health = 1;
                    for (int i = 0; i < 4 && !Killed(who); i++) _s.Shoot(who, zombie, ChestAt);
                    _s.Ticks(2);
                }),
                ("watches a mannequin for three seconds", ChallengeKind.WatchSeconds, who =>
                {
                    _s.Put(who, _s.At(0f));
                    ZombieHandle doll = _s.Zombie(_s.At(7f), _s.Yaw + 180f, SpecialKind.Mannequin);
                    _s.LookAwayFrom(who, _s.At(9f));
                    Wakes(doll);
                    for (int i = 0; i < 200; i++)
                    {
                        _s.LookAt(who, _s.Z(doll).Position);
                        _s.Ticks(1);
                    }
                }),
                ("opens a gate", ChallengeKind.Gates, who =>
                {
                    Vector3 place = _s.Sim.Level.Gates[0].SwitchPosition;
                    if (!_s.Beside(place, 0.4f, 1.7f, out Vector3 feet)) throw new InvalidOperationException("No place at the switch.");
                    _s.Put(who, feet);
                    _s.LookAt(who, new Vector3(place.x, 0f, place.z));
                    _s.Release(who);
                    _s.Order(who, CommandButtons.Interact, InteractKind.OpenGate, 0);
                    _s.Until(() => _s.Count(GameplayEventType.GateActivated) > 0, 4f);
                    _s.Release(who);
                }),
                ("a special zombie", ChallengeKind.Specials, who => Fires(who, 9f, ChestAt, 3, () => Killed(who), SpecialKind.Helmet)),
                ("takes a medkit", ChallengeKind.Finds, who =>
                {
                    int item = Lying(p => p.Kind == PickupKind.Medkit).First();
                    _s.Put(who, _s.At(0f));
                    _s.S(who).Medkits = 0;
                    _s.Sim.Context.Pickups[item].Position = _s.At(1f) + Vector3.up * 0.3f;
                    _s.LookAt(who, _s.At(1f));
                    _s.Release(who);
                    _s.Order(who, CommandButtons.Interact, InteractKind.Pickup, item);
                    _s.Ticks(4);
                    _s.Release(who);
                })
            };
            // One match each: he himself, a bot next to him, and a bot in his body while he is away.
            var told = new List<string>[] { new List<string>(), new List<string>(), new List<string>() };
            bool counts = true, nothing = true, together = false;
            // Whoever throws the switch does it for the team, says the text of the challenge.
            bool ForAll(int turn, ChallengeKind kind) => turn == 1 && kind == ChallengeKind.Gates;
            for (int turn = 0; turn < 3; turn++)
            {
                yield return _s.Begin(Setup(820 + (ulong)turn));
                Follow();
                if (turn == 2) _s.Obey(0, false);
                foreach ((string name, ChallengeKind kind, Action<int> act) in deeds)
                {
                    _s.Calm();
                    his.Take();
                    int who = turn == 1 ? 1 : 0;
                    act(who);
                    _s.Release(who);
                    ChallengeProgress done = his.Take();
                    int number = done.Of(kind);
                    if (ForAll(turn, kind)) together = number == 1;
                    bool fine = ForAll(turn, kind) ? number == 1 : (turn > 0 ? done.IsNothing : kind == ChallengeKind.WatchSeconds ? number >= 2 && number <= 4 : number == 1);
                    if (turn == 0) counts &= fine; else nothing &= fine;
                    told[turn].Add(name + " " + number + (fine ? "" : " WRONG"));
                }
            }
            _s.Check("RP-13", "every deed that opens a card counts once when the player does it himself", counts, string.Join("; ", told[0]));
            _s.Check("RP-13", "of what a bot does next to him only a gate counts, and nothing of what it does in his body while he is away", nothing, "next to him: " + string.Join("; ", told[1]) + " | in his body: " + string.Join("; ", told[2]));
            _s.Check("RP-13", "the text of the gates says \"cùng đội\": one that a teammate opens counts as well", together, together ? "counts once" : "not once");

            // He is back in his body. The edges of two deeds.
            _s.Obey(0, true);
            _s.Calm();
            _s.Ticks(2);
            his.Take();
            Fires(0, 6f, ChestAt, 3, () => Killed(0), own: 30);
            ChallengeProgress well = his.Take();
            _s.Calm();
            Fires(0, 6f, ChestAt, 3, () => _s.Count(GameplayEventType.ZombieKilled) > 0, own: 29);
            ChallengeProgress hurt = his.Take();
            _s.Check("RP-13", "back in his body his deeds count again; with 30 health a kill is no kill near death, with 29 it is", well.HurtKills == 0 && well.CloseKills == 1 && hurt.HurtKills == 1, Say("at 30", well.HurtKills, "close", well.CloseKills, "| at 29", hurt.HurtKills));

            // A stand counts for whoever is on his feet when the door of the safe room opens.
            var stands = new int[2];
            var gates = new int[2];
            for (int fallen = 0; fallen < 2; fallen++)
            {
                yield return _s.Begin(StageOf(6, 1));
                _s.Calm();
                Follow();
                Breaker();
                _s.Until(() => _s.Sim.Match.PhaseTimeLeft < 3f, 120f);
                if (fallen == 1) _s.Down(0);
                if (_s.Until(() => _s.Count(GameplayEventType.SafeDoorOpened) > 0, 20f) < 0f) throw new InvalidOperationException("The door does not open.");
                _s.Ticks(2);
                ChallengeProgress done = his.Take();
                (stands[fallen], gates[fallen]) = (done.Stands, done.Gates);
            }
            _s.Check("RP-13", "a stand counts for him when he is on his feet at its end and not when he lies on the ground; the breaker he threw counts like a gate", stands[0] == 1 && stands[1] == 0 && gates[0] == 1, Say("on his feet", stands[0], "on the ground", stands[1], "breaker", gates[0]));
            string[] wrong = Challenges.Where(c => { CardUnlock unlock = CardUnlocks.Of(c.Card, _s.Sim.Config.Cards); return unlock == null || unlock.challenge != c.Kind || unlock.count != c.Count; }).Select(c => c.Card.ToString()).ToArray();
            _s.Check("RP-13", "13 cards are closed at first, with the numbers of the design", wrong.Length == 0 && _s.Sim.Config.Cards.unlocks.Count == Challenges.Length, Say("wrong", string.Join(" ", wrong), "closed", _s.Sim.Config.Cards.unlocks.Count));
            _s.EachStep = null;
        }

        // The deck ----------------------------------------------------------------------------------------------------------

        private IEnumerator WholeDeck()
        {
            yield return _s.Begin(Setup(809));
            CardConfig cards = _s.Sim.Config.Cards;
            var seen = new Dictionary<CardId, int>();
            var firsts = new int[2, 3];
            int bad = 0, offers = 0;
            for (ulong seed = 1; seed <= 3000; seed++)
            {
                uint owned = 0u;
                for (int turn = 0; turn < 3; turn++)
                {
                    CardOffer offer = CardOffers.Team(seed, turn, owned, cards);
                    CardId[] three = Cards(offer);
                    offers++;
                    if (three.Distinct().Count() != 3 || three.Any(c => !ForTeam.Contains(c) || (owned & RogueStage.Bit(c)) != 0u)) bad++;
                    foreach (CardId c in three) seen[c] = seen.TryGetValue(c, out int n) ? n + 1 : 1;
                    if (turn == 0) firsts[1, (int)cards.Find(offer.A).rarity]++;
                    owned |= RogueStage.Bit(offer[(int)(seed % 3)]);
                }
                firsts[0, (int)cards.Find(CardOffers.Personal(seed, (int)(seed % 6), 0, 0, 0u, cards).A).rarity]++;
            }
            string Share(int team) => string.Join("/", Enumerable.Range(0, 3).Select(r => (firsts[team, r] / 30f).ToString("0.0")));
            bool Even(int team) => Close(firsts[team, 0] / 30f, 60f, 3f) && Close(firsts[team, 1] / 30f, 30f, 3f) && Close(firsts[team, 2] / 30f, 10f, 2f);
            _s.Check("GT-04", "24 cards are in the game: 16 for one survivor and 8 for the team", Personal.Count() == 16 && ForTeam.Count() == 8, Say("personal", string.Join(" ", Personal), "team", string.Join(" ", ForTeam)));
            _s.Check("GT-04", offers + " offers for the team: always three different ones it does not have, and every card comes up", bad == 0 && ForTeam.All(seen.ContainsKey), Say("bad", bad, string.Join(" ", seen.OrderBy(s => s.Key).Select(s => s.Key + ":" + s.Value))));
            _s.Check("GT-04", "of 100 first cards 60 are common, 30 rare and 10 unique", Even(0) && Even(1), Say("for one", Share(0), "for the team", Share(1)));
        }
    }
}
#endif
