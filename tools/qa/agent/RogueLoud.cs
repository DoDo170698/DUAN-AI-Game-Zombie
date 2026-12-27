#if QA_RUN
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Qa
{
    /// <summary>The loud and the quiet cards C02 to C06 against 04-game-design.md 3.2: what each does, where it ends and what it costs (GT-03).</summary>
    internal sealed partial class RogueRules
    {
        private float Bloom(int id) => _s.Sim.Context.Runtime[id].Bloom;

        /// <summary>Whether a zombie that looks the other way begins to come because of what survivor 0 does.</summary>
        private bool Hears(Vector3 at, Action begin, Action end, float seconds, out float distance)
        {
            distance = RogueStage.Flat(at, _s.S(0).Position);
            ZombieHandle zombie = _s.Zombie(at, RogueStage.YawTo(_s.S(0).Position, at));
            _s.Run(0.4f);
            begin();
            bool came = _s.Until(() => _s.Z(zombie).Mode == ZombieMode.Investigate || _s.Z(zombie).Mode == ZombieMode.Chase, seconds) >= 0f;
            end();
            return came;
        }

        private void OnlyMe()
        {
            _s.Calm();
            for (int id = 1; id < 6; id++) _s.S(id).Life = LifeState.Dead;
        }

        /// <summary>C02.</summary>
        private IEnumerator Beat()
        {
            yield return _s.Begin(Setup(301), 0, 1, 2);
            foreach (string way in new[] { "whistle", "voice" })
            {
                _s.Calm();
                // The spread of the check before has to close first.
                _s.Run(1f);
                _s.Give(0, CardId.C02);
                _s.Put(0, _s.At(0f));
                _s.Spot(_s.S(0).Position, 7f, 7.9f, out Vector3 near);
                _s.Spot(_s.S(0).Position, 8.3f, 10f, out Vector3 far);
                _s.Put(1, near);
                _s.Put(2, far);
                _s.Ticks(2);
                if (way == "whistle") _s.Order(0, CommandButtons.Whistle);
                else _s.Orders[0].Voice = 150;
                float begins = _s.Until(() => _s.Hand(1).SteadyLeft > 0f, 1f);
                _s.Orders[0].Voice = 0;
                _s.Order(0, CommandButtons.None);
                float left = _s.Hand(1).SteadyLeft, other = _s.Hand(2).SteadyLeft, own = _s.Hand(0).SteadyLeft;
                for (int id = 0; id < 3; id++) _s.Orders[id].Buttons = CommandButtons.Fire;
                var most = new float[3];
                _s.Run(1.5f, () => { for (int id = 0; id < 3; id++) most[id] = Mathf.Max(most[id], Bloom(id)); return false; });
                for (int id = 0; id < 3; id++) _s.Orders[id].Buttons = CommandButtons.None;
                _s.Until(() => _s.Hand(1).SteadyLeft <= 0f, 4f);
                float ends = _s.Hand(1).SteadyLeft;
                _s.Arm(1, WeaponId.Rifle);
                _s.Ticks(2);
                _s.Orders[1].Buttons = CommandButtons.Fire;
                float again = 0f;
                _s.Run(1f, () => { again = Mathf.Max(again, Bloom(1)); return false; });
                _s.Check("GT-03 C02", way + ": for three seconds the shots of teammates within 8 m do not open their spread; not beyond, not his own, and not afterwards",
                    begins >= 0f && Close(left, 3f, 0.1f) && other <= 0f && own <= 0f && most[1] == 0f && most[2] > 0.3f && most[0] > 0.3f && ends <= 0f && again > 0.3f,
                    Say("at", RogueStage.Flat(near, _s.S(0).Position), "steady for", left, "at", RogueStage.Flat(far, _s.S(0).Position), other, "himself", own, "spread", string.Join("/", most.Select(b => b.ToString("0.00"))), "later", again));
            }

            foreach (bool card in new[] { true, false })
            {
                OnlyMe();
                if (card) _s.Give(0, CardId.C02);
                _s.Put(0, _s.At(0f));
                if (!_s.Spot(_s.S(0).Position, 30f, 40f, out Vector3 whistled) || !_s.Spot(_s.S(0).Position, 17.5f, 23f, out Vector3 spoken)) throw new InvalidOperationException("No places to listen from.");
                bool talk = Hears(spoken, () => _s.Orders[0].Voice = 150, () => _s.Orders[0].Voice = 0, 1.5f, out float spokenAt);
                bool whistle = Hears(whistled, () => _s.Order(0, CommandButtons.Whistle), () => _s.Order(0, CommandButtons.None), 1f, out float whistledAt);
                float value = _s.Log.Where(e => e.Type == GameplayEventType.WhistleBlown).Select(e => e.Value).DefaultIfEmpty(-1f).Last();
                _s.Check("GT-03 C02", card ? "the price: his voice carries half as far again, 24 m instead of 16 and 42 m instead of 28" : "without the card nobody hears him there", talk == card && whistle == card && Close(value, card ? 42f : 28f, 0.1f),
                    Say("words at", spokenAt, talk, "whistle at", whistledAt, whistle, "says", value));
            }
        }

        /// <summary>C03.</summary>
        private IEnumerator LidOfThePot()
        {
            yield return _s.Begin(Setup(302));
            OnlyMe();
            _s.Give(0, CardId.C03);
            _s.Put(0, _s.At(0f));
            _s.Orders[0].Yaw = _s.Yaw;
            _s.Ticks(2);
            _s.Order(0, CommandButtons.Shove);
            _s.Run(0.35f);
            _s.Release(0);
            bool pushOnly = _s.Count(GameplayEventType.Shoved) == 1 && _s.Count(GameplayEventType.LidThrown) == 0;
            _s.Run(1f);

            _s.Log.Clear();
            _s.Order(0, CommandButtons.Shove);
            float held = _s.Until(() => _s.Count(GameplayEventType.LidThrown) > 0, 2f);
            GameplayEvent thrown = _s.Log.FirstOrDefault(e => e.Type == GameplayEventType.LidThrown);
            // The trigger is pulled from now on.
            _s.Order(0, CommandButtons.Shove | CommandButtons.Fire);
            uint from = _s.Sim.Match.Tick;
            float flies = -1f, shoots = -1f;
            _s.Run(4f, () =>
            {
                float now = (_s.Sim.Match.Tick - from) / 60f;
                if (flies < 0f && _s.Count(GameplayEventType.LidRang) > 0) flies = now;
                if (shoots < 0f && _s.Count(GameplayEventType.ShotFired) > 0) shoots = now;
                return flies >= 0f && shoots >= 0f;
            });
            GameplayEvent rang = _s.Log.FirstOrDefault(e => e.Type == GameplayEventType.LidRang);
            _s.Order(0, CommandButtons.None);
            float reach = RogueStage.Flat(rang.Position, _s.S(0).Position), wanted = Mathf.Min(15f, _s.Ahead);
            _s.Check("GT-03 C03", "the key held for half a second throws the lid 15 m along the view, a tap only pushes; no shot leaves the gun for one second", pushOnly && Close(held, 0.5f, 0.05f) && reach <= 15.05f && reach > wanted - 2.5f && Close(flies, thrown.Direction.magnitude / 12f, 0.05f) && Close(shoots, 1f, 0.1f),
                Say("tap only pushes", pushOnly, "thrown after", held, "landed at", reach, "of", wanted, "after", flies, "first shot after", shoots));

            // Heard for three seconds around the place where it lands, 25 m, and nobody comes to the thrower.
            foreach (string where in new[] { "near", "far", "late" })
            {
                OnlyMe();
                _s.Give(0, CardId.C03);
                _s.Put(0, _s.At(0f));
                _s.Orders[0].Yaw = _s.Yaw;
                bool found = where == "far" ? _s.Spot(rang.Position, 26f, 33f, out Vector3 place) : _s.Spot(rang.Position, 16f, 24.5f, out place);
                if (!found) throw new InvalidOperationException("No place " + where);
                ZombieHandle ear = default;
                if (where != "late") ear = _s.Zombie(place, RogueStage.YawTo(_s.S(0).Position, place));
                _s.Run(0.3f);
                _s.Order(0, CommandButtons.Shove);
                _s.Until(() => _s.Count(GameplayEventType.LidRang) > 0, 3f);
                _s.Order(0, CommandButtons.None);
                Vector3 landed = _s.Log.First(e => e.Type == GameplayEventType.LidRang).Position;
                if (where == "late")
                {
                    _s.Run(3.1f);
                    ear = _s.Zombie(place, RogueStage.YawTo(_s.S(0).Position, place));
                }
                bool came = _s.Until(() => _s.Z(ear).Mode == ZombieMode.Investigate, 1.5f) >= 0f;
                float toLid = RogueStage.Flat(_s.Z(ear).LastKnownPosition, landed);
                bool good = where == "near" ? came && toLid < 1.5f : !came;
                _s.Check("GT-03 C03", where == "near" ? "a zombie less than 25 m away goes to the lid" : where == "far" ? "one that is further away does not" : "after three seconds it is silent", good, Say("at", RogueStage.Flat(place, landed), "came", came, "goes to a place", toLid, "m from the lid"));
            }

            // The next one after 25 s, and not by itself.
            OnlyMe();
            _s.Give(0, CardId.C03);
            _s.Put(0, _s.At(0f));
            _s.Order(0, CommandButtons.Shove);
            _s.Run(27f);
            int whileHeld = _s.Count(GameplayEventType.LidThrown);
            _s.Release(0);
            _s.Order(0, CommandButtons.Shove);
            _s.Run(0.7f);
            int second = _s.Count(GameplayEventType.LidThrown);
            _s.Release(0);
            _s.Run(1f);
            _s.Order(0, CommandButtons.Shove);
            _s.Run(1f);
            int early = _s.Count(GameplayEventType.LidThrown);
            float left = _s.Hand(0).LidCooldownLeft;
            _s.Release(0);
            _s.Check("GT-03 C03", "one press is one lid, the next one 25 s later", whileHeld == 1 && second == 2 && early == 2 && left > 20f && left < 25f, Say(whileHeld, second, early, "cooldown left", left));

            // Wherever somebody stands and looks, the lid lands on this side of the walls and inside the level.
            int trials = 0, lost = 0;
            var dice = new System.Random(5);
            var bad = new List<string>();
            for (int i = 0; i < 400; i++)
            {
                Vector3 home = _s.Sim.Level.Route[dice.Next(_s.Sim.Level.Route.Count)].Position;
                if (!_s.Sim.Context.Nav.TrySample(home + new Vector3((float)dice.NextDouble() * 12f - 6f, 0f, (float)dice.NextDouble() * 12f - 6f), 3f, out Vector3 feet)) continue;
                _s.Put(0, feet);
                float yaw = (float)dice.NextDouble() * 360f, pitch = (float)dice.NextDouble() * 60f - 20f;
                Vector3 landing = LidSystem.LandingPoint(_s.View, _s.Sim.Context.World, _s.Sim.Context.Nav, 0, yaw, pitch);
                trials++;
                bool heard = _s.Sim.Context.Nav.TrySample(landing, 3f, out _), inside = RogueStage.Flat(landing, feet) <= 15.05f && landing.y > -0.3f && landing.y < 4f;
                if (heard && inside) continue;
                lost++;
                if (bad.Count < 6) bad.Add(Say(feet, "yaw", yaw, "pitch", pitch, "->", landing, heard ? "" : "nobody can hear it there"));
            }
            _s.Check("GT-03 C03", "400 throws from everywhere land where zombies can hear them", lost == 0, Say("throws", trials, "lost", lost) + (bad.Count > 0 ? "\n          " + string.Join("\n          ", bad) : ""));
        }

        /// <summary>C04. Its price is in the check of the wave.</summary>
        private IEnumerator Barefoot()
        {
            yield return _s.Begin(Setup(303));
            foreach (bool card in new[] { true, false })
            {
                OnlyMe();
                if (card) _s.Give(0, CardId.C04);
                _s.Put(0, _s.At(0f));
                // It looks the other way, five to nine metres in front of somebody who runs to and fro.
                ZombieHandle zombie = _s.Zombie(_s.At(Mathf.Min(9f, _s.Ahead)), _s.Yaw);
                _s.Ticks(5);
                bool noticed = false;
                for (int i = 0; i < 6 && !noticed; i++)
                {
                    _s.Orders[0].Yaw = _s.Yaw + (i % 2 == 0 ? 90f : -90f);
                    _s.Orders[0].Move = Vector2.up;
                    _s.Orders[0].Buttons = CommandButtons.Sprint;
                    noticed |= _s.Until(() => _s.Z(zombie).Mode == ZombieMode.Investigate || _s.Z(zombie).Mode == ZombieMode.Chase, 0.5f) >= 0f;
                }
                float away = RogueStage.Flat(_s.Z(zombie).Position, _s.S(0).Position);
                _s.Release(0);
                _s.Check("GT-03 C04", card ? "nobody hears him run nine metres behind a zombie" : "without the card it hears him", noticed == !card, Say("noticed", noticed, "at", away));
            }

            int Shot(bool card, bool awake, float height, params CardId[] more)
            {
                OnlyMe();
                if (card) _s.Give(0, CardId.C04);
                _s.Give(0, more);
                _s.Put(0, _s.At(0f));
                _s.S(0).Primary.Magazine = more.Length > 0 ? 4 : 30;
                ZombieHandle zombie = _s.Zombie(_s.At(6f), _s.Yaw + (awake ? 180f : 0f), SpecialKind.None, awake ? SpawnKind.Group : SpawnKind.Initial, awake ? _s.At(0f) : (Vector3?)null);
                _s.Body(zombie).Health = 5000;
                if (awake) _s.Until(() => _s.Z(zombie).TargetSurvivorId == 0, 3f);
                return _s.Shoot(0, zombie, height).Where(e => e.Type == GameplayEventType.ZombieHit && e.TargetId == zombie.Slot).Sum(e => e.Amount);
            }
            int first = Shot(true, false, 0.95f), known = Shot(true, true, 0.95f), plain = Shot(false, false, 0.95f), head = Shot(true, false, 1.6f), both = Shot(true, false, 0.95f, CardId.C14);
            _s.Check("GT-03 C04", "the first bullet into a zombie that has noticed nobody counts double: 68 in the body, 204 in the head; 34 as soon as it hunts him or without the card; never more than three times with C14",
                first == 68 && known == 34 && plain == 34 && head == 204 && both == 102, Say("unaware", first, "hunting", known, "no card", plain, "head", head, "with C14", both));
        }

        /// <summary>C05.</summary>
        private IEnumerator Muffled()
        {
            yield return _s.Begin(Setup(304));
            foreach (bool card in new[] { true, false })
            {
                OnlyMe();
                if (card) _s.Give(0, CardId.C05);
                _s.Put(0, _s.At(0f));
                if (!_s.Spot(_s.S(0).Position, 11f, 14.6f, out Vector3 near) || !_s.Spot(_s.S(0).Position, 17f, 26f, out Vector3 far)) throw new InvalidOperationException("No places to listen from.");
                _s.Orders[0].Pitch = 60f;
                bool Shot(Vector3 at, out float distance) => Hears(at, () => { _s.Orders[0].Pitch = 60f; _s.Orders[0].Buttons = CommandButtons.Fire; }, () => _s.Release(0), 0.3f, out distance);
                bool outside = Shot(far, out float farAt), inside = Shot(near, out float nearAt);
                _s.Check("GT-03 C05", card ? "his shots are heard 15 m away and no further" : "without the card also there", inside && outside == !card, Say("at", nearAt, inside, "at", farAt, outside));
            }

            int Far(bool card, float metres, out float distance)
            {
                OnlyMe();
                if (card) _s.Give(0, CardId.C05);
                _s.Put(0, _s.At(0f));
                ZombieHandle zombie = _s.Zombie(_s.At(metres), _s.Yaw);
                _s.Body(zombie).Health = 5000;
                distance = RogueStage.Flat(_s.Z(zombie).Position, _s.S(0).Position);
                return _s.Shoot(0, zombie, 0.95f).Where(e => e.Type == GameplayEventType.ZombieHit).Sum(e => e.Amount);
            }
            float most = Mathf.Min(_s.Ahead, 22f);
            int muffled = Far(true, most, out float far22), usual = Far(false, most, out _), close = Far(true, 10f, out _);
            int wanted = Mathf.RoundToInt(34f * (1f - 0.3f * Mathf.Max(0f, far22 - 12.5f) / (60f - 12.5f)));
            _s.Check("GT-03 C05", "the price: a rifle bullet begins to lose force at 12.5 m instead of 25", close == 34 && usual == 34 && Mathf.Abs(muffled - wanted) <= 1 && muffled < 34, Say("at", far22, "with", muffled, "wanted", wanted, "without", usual, "at 10 m", close));
        }

        /// <summary>C06.</summary>
        private IEnumerator Breath()
        {
            yield return _s.Begin(Setup(305));
            foreach (bool card in new[] { true, false })
            {
                OnlyMe();
                if (card) _s.Give(0, CardId.C06);
                _s.Put(0, _s.At(0f));
                _s.S(0).Health = 100;
                float far = Mathf.Min(_s.Ahead, 20f);
                ZombieHandle zombie = _s.Zombie(_s.At(far), _s.Yaw + 180f, SpecialKind.None, SpawnKind.Group, _s.At(0f));
                bool hunts = _s.Until(() => _s.Z(zombie).TargetSurvivorId == 0, 3f) >= 0f;
                // As far away again as it was.
                _s.Body(zombie).Position = _s.At(far);
                _s.Orders[0].Buttons = CommandButtons.Crouch;
                float hides = _s.Until(() => _s.Hand(0).Hidden, 2.6f);
                float when = RogueStage.Flat(_s.Z(zombie).Position, _s.S(0).Position);
                float gives = _s.Until(() => _s.Z(zombie).TargetSurvivorId < 0, 1f);
                float nearest = 99f;
                _s.Run(6f, () => { nearest = Mathf.Min(nearest, RogueStage.Flat(_s.Z(zombie).Position, _s.S(0).Position)); return false; });
                if (card) _s.Check("GT-03 C06", "two seconds without a move, crouching: a zombie that hunts him from more than 4 m away gives up and does not find him again", hunts && Close(hides, 2f, 0.15f) && when > 4f && gives >= 0f && gives < 0.3f && _s.S(0).Health == 100,
                    Say("hidden after", hides, "it was", when, "m away, gave up after", gives, "came as near as", nearest, "health", _s.S(0).Health));
                else _s.Check("GT-03 C06", "without the card it comes and bites", !_s.Hand(0).Hidden && _s.S(0).Health < 100, Say("nearest", nearest, "health", _s.S(0).Health));
            }

            OnlyMe();
            _s.Give(0, CardId.C06);
            _s.Put(0, _s.At(0f));
            _s.Orders[0].Buttons = CommandButtons.Crouch;
            _s.Run(2.5f);
            bool hidden = _s.Hand(0).Hidden;
            ZombieHandle close = _s.Zombie(_s.At(3f), _s.Yaw + 180f, SpecialKind.None, SpawnKind.Group, _s.At(0f));
            bool found = _s.Until(() => _s.Z(close).TargetSurvivorId == 0, 2f) >= 0f;
            _s.Check("GT-03 C06", "whoever is nearer than 4 m is not fooled", hidden && found, Say("hidden", hidden, "found", found));

            _s.Sweep(true);
            _s.Log.Clear();
            _s.Orders[0].Buttons = CommandButtons.Crouch | CommandButtons.Whistle;
            _s.Run(1f);
            bool silent = _s.Count(GameplayEventType.WhistleBlown) == 0 && _s.Rejections(RejectReason.HoldsBreath, 0) == 1;
            _s.Orders[0].Buttons = CommandButtons.Crouch;
            _s.Until(() => _s.Hand(0).Hidden, 3f);
            _s.Orders[0].Move = Vector2.up;
            float step = _s.Until(() => !_s.Hand(0).Hidden, 1f);
            _s.Orders[0].Move = Vector2.zero;
            _s.Until(() => _s.Hand(0).Hidden, 3f);
            _s.Orders[0].Buttons = CommandButtons.Crouch | CommandButtons.Fire;
            float shot = _s.Until(() => !_s.Hand(0).Hidden, 1f);
            _s.Orders[0].Buttons = CommandButtons.Crouch;
            _s.Check("GT-03 C06", "the price: he cannot whistle, and is told so; a step or a shot gives him away at once", silent && step >= 0f && step < 0.1f && shot >= 0f && shot < 0.1f, Say("no whistle", silent, "step", step, "shot", shot));

            // Somebody who was thrown by the boss before: a short throw, towards something, leaves a crumb of time behind.
            int crumbs = 0, clean = 0, blind = 0, cleanBlind = 0;
            var rest = new List<string>();
            var dice = new System.Random(3);
            for (int i = 0; i < 400 && (crumbs < 6 || clean < 6); i++)
            {
                Vector3 home = _s.Sim.Level.Route[dice.Next(_s.Sim.Level.Route.Count)].Position;
                if (!_s.Sim.Context.Nav.TrySample(home + new Vector3((float)dice.NextDouble() * 10f - 5f, 0f, (float)dice.NextDouble() * 10f - 5f), 3f, out Vector3 feet)) continue;
                OnlyMe();
                _s.Give(0, CardId.C06);
                _s.Put(0, feet);
                _s.Ticks(3);
                if (!_s.Sim.Context.Boss.Push.Apply(0, Quaternion.Euler(0f, (float)dice.NextDouble() * 360f, 0f) * Vector3.forward * 10f, 0.4f)) continue;
                _s.Run(1f);
                bool crumb = _s.S(0).PushLeft > 0f;
                if (crumb ? crumbs >= 6 : clean >= 6) continue;
                float left = _s.S(0).PushLeft;
                _s.Orders[0].Buttons = CommandButtons.Crouch;
                bool works = _s.Until(() => _s.Hand(0).Hidden, 5f) >= 0f;
                _s.Orders[0].Buttons = CommandButtons.None;
                if (crumb) { crumbs++; if (!works) { blind++; rest.Add(left.ToString("0.#e0")); } }
                else { clean++; if (!works) cleanBlind++; }
            }
            _s.Check("GT-03 C06", "it still works after a throw by the boss", crumbs + clean >= 6 && blind + cleanBlind == 0,
                Say("throws that ended at zero", clean, "of which the card is dead", cleanBlind, "| throws that left a crumb", crumbs, "of which the card is dead", blind, "left", string.Join(" ", rest)));
        }

        /// <summary>Somebody who is bitten down while he flies must not go on flying when he is helped up.</summary>
        private IEnumerator DownInFlight()
        {
            yield return _s.Begin(Setup(306));
            _s.Calm();
            _s.Put(0, _s.At(0.5f));
            _s.Put(1, _s.At(2f, 1f));
            _s.Ticks(2);
            bool flew = _s.Sim.Context.Boss.Push.Apply(0, Quaternion.Euler(0f, _s.Yaw, 0f) * Vector3.forward * 10f, 0.4f);
            _s.Ticks(6);
            _s.Down(0);
            _s.Run(1f);
            Vector3 lies = _s.S(0).Position;
            float rest = _s.S(0).PushLeft;
            _s.S(0).BleedoutLeft = 40f;
            _s.S(0).Life = LifeState.Healthy;
            _s.S(0).Health = 35;
            _s.Run(1f);
            float slid = RogueStage.Flat(lies, _s.S(0).Position);
            _s.Check("BT wave", "somebody who goes down while the wave throws him does not fly on when he gets up again", flew && slid < 0.2f, Say("left of the throw while he lay there", rest, "slid", slid));
        }

        /// <summary>GT-03: with the cards of all slices nobody gets something he owns or something of another group of rules, and the points of a night stay within the budget.</summary>
        private IEnumerator NewCardsInTheDeck()
        {
            yield return _s.Begin(Setup(307));
            CardConfig cards = _s.Sim.Config.Cards;
            var seen = new Dictionary<CardId, int>();
            int bad = 0, offers = 0;
            for (ulong seed = 1; seed <= 400; seed++)
                for (int id = 0; id < 6; id++)
                {
                    uint owned = 0u;
                    for (int turn = 0; turn < 4; turn++)
                    {
                        CardOffer offer = CardOffers.Personal(seed, id, turn, 0, owned, cards);
                        CardId[] three = Cards(offer);
                        offers++;
                        if (three.Distinct().Count() != 3 || three.Any(c => !Personal.Contains(c) || (owned & RogueStage.Bit(c)) != 0u)) bad++;
                        foreach (CardId c in three) seen[c] = seen.TryGetValue(c, out int n) ? n + 1 : 1;
                        owned |= RogueStage.Bit(offer[(int)((seed + (ulong)id) % 3)]);
                    }
                }
            float rare = 100f * seen.Where(s => cards.Find(s.Key).rarity == CardRarity.Rare).Sum(s => s.Value) / (3f * offers);
            _s.Check("GT-03", offers + " offers with " + Personal.Count() + " cards: always three different ones that he does not have, and every new card comes up", bad == 0 && Personal.All(seen.ContainsKey), Say("bad", bad, "rare", rare, "%", string.Join(" ", seen.OrderBy(s => s.Key).Select(s => s.Key + ":" + s.Value))));

            var points = new List<int>();
            int guards = 0, nights = 0;
            for (ulong seed = 1; seed <= 100; seed++)
            {
                SpecialPlan plan = SpecialPlan.Choose(seed, _s.Sim.Config);
                points.Add(plan.Helmets * _s.Sim.Config.Specials.Helmet.cost + plan.Speakers * _s.Sim.Config.Specials.Speaker.cost + plan.Mannequins * _s.Sim.Config.Specials.Mannequin.cost + plan.Guards * _s.Sim.Config.Specials.Guard.cost
#if QA_CABLE
                           + plan.Cables * _s.Sim.Config.Specials.Cable.cost + plan.Porters * _s.Sim.Config.Specials.Porter.cost
#endif
                );
                if (plan.Guards > 0) guards++;
                nights++;
            }
            _s.Check("GT-03", "100 nights: never more than the budget of points, and a guard in about three of five", points.Max() <= 15 && points.Max() <= _s.Sim.Config.Specials.budget && guards >= 45 && guards <= 75, Say("points", points.Min(), "to", points.Max(), "budget", _s.Sim.Config.Specials.budget, "nights with a guard", guards));
        }
    }
}
#endif
