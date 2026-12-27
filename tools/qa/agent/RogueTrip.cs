#if QA_RUN
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Qa
{
    /// <summary>
    /// The trip of four stages against 04-game-design.md 1.2 to 1.5 and 8.1 and 03-architecture-lat-2-4.md 5 (CT-01 and CT-02):
    /// roads, the stand at the breaker, the door, the safe room, what the team takes along and what becomes of the dead.
    /// </summary>
    internal sealed partial class RogueRules
    {
        private StageExit Way => _s.Sim.Level.Exit;
        private RunConfig Trip => _s.Sim.Config.Run;
        private RunViewState Road => _s.Sim.Run.State;
        private RunCarry Next => _s.Sim.Carry;

        /// <summary>Written here on purpose, not read from the configuration: C set it on 27/12, 01:33.</summary>
        private const float RestAmmo = 0.85f;

        /// <summary>A stage with a fresh team, whatever happened before it.</summary>
        private static MatchSetup StageOf(ulong run, int stage, int choices = 0, bool safe = false) => new MatchSetup
        {
            Seed = 1, HumanPrimary = WeaponId.Rifle, Carry = new RunCarry { RunSeed = run, Stage = (byte)stage, Choices = (byte)choices }, Debug = new DebugOptions { Invulnerable = safe }
        };

        /// <summary>A run whose road into a stage has a mark, and the road that has it.</summary>
        private (ulong run, int choices) With(int stage, RouteMark mark, RunConfig config)
        {
            for (ulong run = 1; run < 1000; run++)
                for (int road = 0; road < 2; road++)
                {
                    int choices = road << (stage - 1);
                    if (RunPlanner.Stage(run, stage, (byte)choices, config).Mark == mark) return (run, choices);
                }
            throw new InvalidOperationException("No run has " + mark + " in stage " + stage);
        }

        private Vector3 InTheRoom(int id)
        {
            for (float reach = 1.2f; reach < 4f; reach += 0.5f)
                for (int turn = 0; turn < 8; turn++)
                {
                    Vector3 wanted = Way.Room.center + Quaternion.Euler(0f, 60f * id + 45f * turn, 0f) * Vector3.forward * reach;
                    wanted.y = 0f;
                    if (_s.Sim.Context.Nav.TrySample(wanted, 0.4f, out Vector3 on) && Way.Room.Contains(on)) return on;
                }
            throw new InvalidOperationException("No place in the safe room.");
        }

        private Vector3 OutOfTheRoom(int id)
        {
            for (int turn = 0; turn < 24; turn++)
            {
                Vector3 wanted = Way.Room.center + Quaternion.Euler(0f, 60f * id + 15f * turn, 0f) * Vector3.forward * (Way.Room.extents.magnitude + 2f);
                wanted.y = 0f;
                if (_s.Sim.Context.Nav.TrySample(wanted, 0.6f, out Vector3 on) && !Way.Room.Contains(on)) return on;
            }
            throw new InvalidOperationException("No place outside the safe room.");
        }

        private void Gates()
        {
            for (int i = 0; i < _s.Sim.GateCount; i++) if (i != Way.GateId) _s.OpenGate(i);
        }

        /// <summary>Survivor 0 throws the breaker.</summary>
        private float Breaker()
        {
            Gates();
            if (!_s.Beside(Way.Breaker, 0.4f, 1.7f, out Vector3 feet)) throw new InvalidOperationException("No place at the breaker.");
            _s.Put(0, feet);
            _s.LookAt(0, new Vector3(Way.Breaker.x, 0f, Way.Breaker.z));
            _s.Release(0);
            _s.Order(0, CommandButtons.Interact, InteractKind.HoldBreaker);
            float held = _s.Until(() => _s.Count(GameplayEventType.StageHoldStarted) > 0, 5f);
            _s.Release(0);
            return held;
        }

        /// <summary>To the open door, with everybody where they were put.</summary>
        private void DoorOpens()
        {
            if (_s.Sim.Match.Phase == MatchPhase.Preparing) _s.Ticks(3);
            float held = _s.Sim.Match.Phase == MatchPhase.Advancing ? Breaker() : 0f;
            if (_s.Until(() => Road.DoorProgress >= 1f, 95f) < 0f) throw new InvalidOperationException("The door stays shut: " + _s.Sim.Match.Phase + " " + _s.Sim.Match.Result + ", breaker held " + held + ", progress " + Road.DoorProgress + ", said " + string.Join(" ", _s.Log.Where(e => e.Type == GameplayEventType.CommandRejected).Select(e => (RejectReason)e.Param).Distinct()));
        }

        private float CloseDoor(int id = 0, float most = 3f)
        {
            // Within reach of the handle, and in the room.
            Vector3 door = Way.Door, best = _s.S(id).Position;
            float nearest = 99f;
            for (float dx = -2f; dx <= 2f; dx += 0.25f)
                for (float dz = -2f; dz <= 2f; dz += 0.25f)
                    if (_s.Sim.Context.Nav.TrySample(new Vector3(door.x + dx, 0f, door.z + dz), 0.2f, out Vector3 on) && Way.Room.Contains(on) && RogueStage.Flat(on, door) < nearest)
                    {
                        nearest = RogueStage.Flat(on, door);
                        best = on;
                    }
            _s.Put(id, best);
            _s.LookAt(id, new Vector3(door.x, 0f, door.z));
            _s.Release(id);
            _s.Order(id, CommandButtons.Interact, InteractKind.CloseSafeDoor);
            float held = _s.Until(() => _s.Sim.Match.Phase == MatchPhase.SafeRoom, most);
            _s.Release(id);
            return held;
        }

        private void AllIn()
        {
            for (int id = 0; id < 6; id++) if (_s.S(id).Life != LifeState.Dead) _s.Put(id, InTheRoom(id));
        }

        private void Vote(int id, int road)
        {
            Vector3 board = road == 0 ? Way.RoadA : Way.RoadB;
            if (!_s.Beside(board, 0.3f, 1.7f, out Vector3 feet)) throw new InvalidOperationException("No place at the board.");
            _s.Put(id, feet);
            _s.LookAt(id, new Vector3(board.x, 0f, board.z));
            _s.Release(id);
            _s.Order(id, CommandButtons.Interact, InteractKind.TakeRoad, road);
            _s.Ticks(2);
            _s.Release(id);
        }

        /// <summary>Whatever is open for him, he takes the first one.</summary>
        private void TakeCards(int id)
        {
            for (int i = 0; i < 8 && _s.Hand(id).Offer.Number != 0; i++) _s.Card(id, CardAction.Take1);
            for (int i = 0; i < 4 && _s.TeamCards.Offer.Number != 0; i++) { _s.Card(id, CardAction.Vote1); _s.Run(0.2f); }
        }

        private static float RainChance(RunConfig config)
        {
#if QA_NEXT
            return config.rainChance;
#else
            return 0f;
#endif
        }

        /// <summary>CT-01.</summary>
#if QA_PAIRS
        private static float JamChance(RunConfig config) => config.jamChance;
        private static bool MayOpen(StagePlan plan) => RunPairs.All.Any(p => p.Opens && p.First == plan.First && p.Second == plan.Second);
#else
        private static float JamChance(RunConfig config) => 0f;
        private static bool MayOpen(StagePlan plan) => plan.First == RoutePiece.P01 && plan.Second == RoutePiece.P02;
#endif

        private IEnumerator Roads()
        {
            yield return _s.Begin(Setup(500));
            RunConfig config = Trip;
            int same = 0, repeated = 0, different = 0, doors = 0, seeds = 0, first = 0;
            var marks = new int[4, Enum.GetValues(typeof(RouteMark)).Length];
            var spots = new int[3];
            var pairs = new SortedDictionary<string, int>();
            const int Runs = 10000;
            for (ulong run = 1; run <= Runs; run++)
            {
                byte choices = (byte)(run * 2654435761UL >> 13 & 7);
                StagePlan before = default;
                var all = new HashSet<ulong>();
                var seen = new List<StagePlan>();
                for (int stage = 0; stage < 4; stage++)
                {
                    StagePlan plan = RunPlanner.Stage(run, stage, choices, config);
                    StagePlan again = new RunStage(run, (byte)stage, (byte)(choices & (1 << stage) - 1)).Plan(config);
                    if (!plan.Equals(again)) different++;
                    if (stage == 0 && (plan.Mark != RouteMark.Familiar || !MayOpen(plan))) first++;
                    if (stage > 0)
                    {
                        (StagePlan a, StagePlan b) = RunPlanner.Offer(run, stage, choices, config);
                        if (a.Mark == b.Mark) same++;
                        marks[stage, (int)a.Mark]++;
                        marks[stage, (int)b.Mark]++;
                        if (plan.First == before.First && plan.Second == before.Second) repeated++;
                    }
                    if (plan.Second != RoutePiece.None)
                        for (int d = 0; d < 3; d++)
                        {
                            int spot = plan.Doors >> 2 * d & 3;
                            if (spot > 2) doors++;
                            else spots[spot]++;
                        }
                    // The same two pieces for the second time: other doors and another kind of night.
                    if (seen.Any(p => p.First == plan.First && p.Second == plan.Second && plan.Second != RoutePiece.None && (p.Doors == plan.Doors || p.Mark == plan.Mark))) repeated++;
                    seen.Add(plan);
                    if (!all.Add(plan.Seed)) seeds++;
                    string pair = stage + ":" + plan.First + "-" + plan.Second;
                    pairs[pair] = pairs.TryGetValue(pair, out int n) ? n + 1 : 1;
                    before = plan;
                }
            }
            // Rain takes the place of one of the two marks, never on the way into the last stage; since build 5.5 a jam may take that of the other.
            bool even = true;
            for (int stage = 1; stage < 4; stage++)
            {
                float rain = stage < 3 ? RainChance(config) * Runs : 0f, jam = stage < 3 ? JamChance(config) * Runs : 0f, each = (2f * Runs - rain - jam) / 3f;
                for (int mark = 0; mark < marks.GetLength(1); mark++)
                {
                    float expected = mark < 3 ? each : mark == 3 ? rain : jam;
                    even &= Mathf.Abs(marks[stage, mark] - expected) <= 0.1f * expected;
                }
            }
            float spotsAll = spots.Sum();
            _s.Check("CT-01", "10,000 runs: two roads never have the same mark, no pair of pieces twice in a row, the same pieces again only with other doors and another mark, one seed for each stage, and the same answer from host and client",
                same + repeated + different + doors + seeds + first == 0, Say("same mark", same, "repeated", repeated, "different answers", different, "bad doors", doors, "same seed", seeds, "first stage", first, "|", string.Join(" ", pairs.Select(p => p.Key + "=" + p.Value))));
            _s.Check("CT-01", "every mark and every door comes up about as often as the others", even && spots.All(s => s > 0.31f * spotsAll && s < 0.36f * spotsAll),
                Say("marks by stage", string.Join(" | ", Enumerable.Range(1, 3).Select(s => string.Join("/", Enumerable.Range(0, marks.GetLength(1)).Select(m => marks[s, m])))), "doors", string.Join("/", spots)));
        }

        /// <summary>1.3 and 8.1: the waves, the door, how much lies about.</summary>
        private IEnumerator Stands()
        {
            yield return _s.Begin(Setup(501));
            RunConfig config = Trip;
            var plans = new List<(int stage, RouteMark mark, ulong run, int choices)> { (0, RouteMark.Familiar, 3, 0) };
            foreach (RouteMark mark in new[] { RouteMark.Familiar, RouteMark.Crowded, RouteMark.Quiet })
                for (int stage = 1; stage < 3; stage++)
                {
                    var found = With(stage, mark, config);
                    plans.Add((stage, mark, found.run, found.choices));
                }
            // What the settings say; 8.1 of the design had 14+24, 18+34 and 22+28+42 zombies and 80, 100 and 120 at once.
            var design = Enumerable.Range(0, 3).Select(i => (waves: config.holds[i].waves.Select(w => (at: w.at, size: w.size)).ToArray(), seconds: config.holds[i].seconds, trickle: config.holds[i].trickleRate,
                boxes: config.stages[i].ammoBoxes, medkits: config.stages[i].medkits, alive: config.stages[i].maxAlive)).ToArray();
            var bad = new List<string>();
            var things = new List<string>();
            var fine = new List<string>();
            foreach (var p in plans)
            {
                yield return _s.Begin(StageOf(p.run, p.stage, p.choices, true));
                var d = design[p.stage];
                int boxes = Enumerable.Range(0, _s.Sim.PickupCount).Count(i => _s.Sim.Pickup(i).Available && _s.Sim.Pickup(i).Kind == PickupKind.AmmoBox);
                int medkits = Enumerable.Range(0, _s.Sim.PickupCount).Count(i => _s.Sim.Pickup(i).Available && _s.Sim.Pickup(i).Kind == PickupKind.Medkit);
                int wantedBoxes = d.boxes + (p.mark == RouteMark.Familiar ? 1 : 0), wantedMedkits = d.medkits + (p.mark == RouteMark.Quiet ? 2 : 0);
                string name = "stage " + (p.stage + 1) + " " + p.mark;
                if (boxes != wantedBoxes || medkits != wantedMedkits) things.Add(Say(name, "boxes", boxes, "of", wantedBoxes, "medkits", medkits, "of", wantedMedkits));
                _s.Calm();
                float held = Breaker();
                uint from = _s.Sim.Match.Tick;
                var waves = new List<(float at, int size)>();
                int spawned = 0, read = _s.Log.Count;
                float opened = -1f;
                _s.Run(d.seconds + 2f, () =>
                {
                    float now = (_s.Sim.Match.Tick - from) / 60f;
                    for (; read < _s.Log.Count; read++)
                    {
                        GameplayEvent e = _s.Log[read];
                        if (e.Type == GameplayEventType.HordeStarted) waves.Add((now, e.Amount));
                        else if (e.Type == GameplayEventType.ZombieSpawned) spawned++;
                        else if (e.Type == GameplayEventType.SafeDoorOpened) opened = now;
                    }
                    return false;
                });
                // The road changes the hordes on the way (1.5: "Bầy lớn"), not the waves of the stand.
                float scale = _s.Sim.Config.Roguelite.spawnMultiplier;
                bool right = waves.Count == d.waves.Length && Close(held, 2f, 0.1f) && Close(opened, d.seconds, 0.3f) && Close(spawned, d.waves.Sum(w => w.size) * scale + d.trickle * scale * d.seconds, 5f);
                for (int i = 0; right && i < waves.Count; i++) right &= Close(waves[i].at, d.waves[i].at, 1.2f) && Close(waves[i].size, d.waves[i].size * scale, 1f);
                string said = Say(name + ":", string.Join(", ", waves.Select(w => w.at.ToString("0.0") + " s/" + w.size)), "door after", opened, "came", spawned, "breaker held", held);
                (right ? fine : bad).Add(said);
            }
            _s.Check("GD 1.3", "the waves of the three stands come at their second and in their size on every road, and the door opens after 60, 75 and 90 s", bad.Count == 0, string.Join("\n          ", bad.Count > 0 ? bad : fine));
            _s.Check("GD 8.1", "ammunition and medkits on the way: 5/2, 5/3, 6/3, one box more on a familiar road, two medkits more on a quiet one", things.Count == 0, things.Count == 0 ? (object)plans.Count : string.Join("\n          ", things));

            // The hordes on the way: bigger on a crowded road, smaller on a quiet one.
            var hordes = new List<string>();
            bool sized = true;
            foreach (var p in plans.Where(p => p.stage == 1))
            {
                yield return _s.Begin(StageOf(p.run, p.stage, p.choices, true));
                _s.Calm();
                int size = 0;
                float wanted = 0f;
                float at = _s.Until(() =>
                {
                    foreach (GameplayEvent e in _s.Sim.Events) if (e.Type == GameplayEventType.HordeStarted && e.Param2 == (byte)SpawnKind.Horde) size = e.Amount;
                    return size > 0;
                }, 150f);
                float ordered = _s.Sim.Context.Stage.CurveSeconds(_s.Sim.Match.Elapsed - _s.Sim.Config.Director.hordeWarningSeconds);
                wanted = Director.Difficulty(_s.Sim.Config.Director.difficultyCurve, ordered).hordeSize * _s.Sim.Config.Roguelite.spawnMultiplier * (p.mark == RouteMark.Crowded ? 1.15f : p.mark == RouteMark.Quiet ? 0.65f : 1f);
                sized &= at >= 0f && Close(size, wanted, 1.1f);
                hordes.Add(Say(p.mark, "after", at, "came", size, "of", wanted));
            }
            _s.Check("GD 1.5", "the hordes on the way are 15 % bigger on a crowded road and 35 % smaller on a quiet one", sized, string.Join("\n          ", hordes));

            // No more alive at once than the stage allows. Whoever nobody has woken does not count.
            var most = new List<string>();
            bool within = true;
            for (int stage = 0; stage < 3; stage++)
            {
                yield return _s.Begin(StageOf(7, stage, 0, true));
                for (int id = 1; id < 6; id++) _s.S(id).Life = LifeState.Healthy;
                _s.KeepAll = true;
                Breaker();
                int alive = 0;
                // Counted when another one comes. A wanderer that wakes up while the stage is full comes on top, and that is meant so.
                _s.Run(design[stage].seconds + 20f, () =>
                {
                    foreach (GameplayEvent e in _s.Sim.Events)
                        if (e.Type == GameplayEventType.ZombieSpawned && e.Param != (byte)SpawnKind.Initial) alive = Mathf.Max(alive, _s.Sim.Context.Horde.AliveCount - _s.Sim.Context.Horde.UndisturbedCount);
                    return false;
                });
                within &= alive <= design[stage].alive;
                most.Add(alive + " of " + design[stage].alive);
            }
            _s.Check("GD 8.1", "never more alive than the stage allows", within, string.Join(", ", most));

            // What a quiet road does to noise.
            var hears = new List<bool>();
            foreach (RouteMark mark in new[] { RouteMark.Quiet, RouteMark.Familiar })
            {
                var quiet = With(1, mark, config);
                yield return _s.Begin(StageOf(quiet.run, 1, quiet.choices));
                OnlyMe();
                _s.Put(0, _s.At(0f));
                if (!_s.Spot(_s.S(0).Position, 30f, 36f, out Vector3 far)) throw new InvalidOperationException("No place to listen from.");
                hears.Add(Hears(far, () => _s.Order(0, CommandButtons.Whistle), () => _s.Order(0, CommandButtons.None), 1f, out _));
            }
            _s.Check("GD 1.5", "on a quiet road a whistle carries 36 m instead of 28", hears[0] && !hears[1], Say("quiet", hears[0], "familiar", hears[1]));
        }

        /// <summary>1.2 and 1.4: who may close the door, and what happens then.</summary>
        private IEnumerator TheDoor()
        {
            yield return _s.Begin(StageOf(11, 0));
            _s.Calm();
            // 3 has the card he began with and one more, 4 two more, 2 only the first.
            _s.Sim.Context.Cards.GrantAll();
            foreach (int id in new[] { 2, 3, 4 }) _s.Card(id, CardAction.Take1);
            _s.Sim.Context.Cards.GrantAll();
            foreach (int id in new[] { 3, 4 }) _s.Card(id, CardAction.Take2);
            _s.Sim.Context.Cards.GrantAll();
            uint first4 = _s.Hand(4).Owned, first3 = _s.Hand(3).Owned, first2 = _s.Hand(2).Owned;
            _s.Card(4, CardAction.Take1);
            var taken = _s.Log.Where(e => e.Type == GameplayEventType.CardTaken).ToArray();
            var newest3 = (CardId)taken.Last(e => e.ActorId == 3).Param;
            var newest4 = (CardId)taken.Last(e => e.ActorId == 4).Param;
            float shut = Road.DoorProgress;
            DoorOpens();
            AllIn();
            // One on his feet outside.
            _s.Put(2, OutOfTheRoom(2));
            _s.Ticks(2);
            byte outside = Road.Outside;
            _s.Log.Clear();
            float withOneOutside = CloseDoor();
            int told = _s.Rejections(RejectReason.Busy, 0);
            _s.Check("GD 1.2", "the door does not close while somebody on his feet is outside, and it says so", shut == 0f && outside == 1 << 2 && withOneOutside < 0f && told > 0, Say("outside", outside, "closed after", withOneOutside, "told", told));

            // Hurt in several ways: 2 lies outside, 3 is dead with one card, 4 died with two, 5 lies inside.
            _s.S(0).Health = 25;
            _s.S(0).Medkits = 0;
            _s.S(0).Primary.Reserve = 0;
            _s.S(1).Health = 88;
            _s.S(1).Medkits = 2;
            _s.S(1).Primary.Reserve = _s.Sim.Config.Weapons[(int)WeaponId.Rifle].reserveMax;
            _s.S(1).Primary.Magazine = 7;
            _s.Down(2);
            _s.Kill(3);
            _s.Kill(4);
            _s.Put(5, InTheRoom(5));
            _s.Down(5);
            ZombieHandle biter = _s.Zombie(OutOfTheRoom(4), 0f);
            _s.Log.Clear();
            float held = CloseDoor();
            bool cleared = _s.Sim.Zombies.AliveCount == 0;
            WeaponConfig rifle = _s.Sim.Config.Weapons[(int)WeaponId.Rifle];
            int rest = Mathf.CeilToInt(rifle.reserveMax * RestAmmo), fifty = Mathf.CeilToInt(rifle.reserveMax * 0.5f);
            _s.Check("GD 1.2", "two seconds on the handle from the inside close it, although one lies on the ground outside, and every zombie is gone", Close(held, 2f, 0.1f) && cleared && _s.Count(GameplayEventType.SafeDoorClosed) == 1, Say("held", held, "zombies", _s.Sim.Zombies.AliveCount));
            string Of(int id) => id + ": " + _s.S(id).Life + " " + _s.S(id).Health + " HP, medkits " + _s.S(id).Medkits + ", " + _s.S(id).Primary.Magazine + "+" + _s.S(id).Primary.Reserve + " rounds, cards " + string.Join("", Cards(_s.Hand(_s.S(id).Id)));
            _s.Check("GD 1.4", "rest: up to 60 HP, one medkit and 85 % of the ammunition for whoever has less; nobody loses anything", _s.S(0).Health == 60 && _s.S(0).Medkits == 1 && _s.S(0).Primary.Reserve == rest && _s.S(1).Health == 88 && _s.S(1).Medkits == 2 && _s.S(1).Primary.Reserve == rifle.reserveMax && _s.S(1).Primary.Magazine == 7 &&
                _s.S(5).Life == LifeState.Healthy && _s.S(5).Health == 60, Of(0) + "\n          " + Of(1) + "\n          " + Of(5));
            bool Back(int id) => _s.S(id).Life == LifeState.Healthy && _s.S(id).Health == 50 && _s.S(id).Medkits == 0 && _s.S(id).Primary.Magazine == rifle.magazineSize && _s.S(id).Primary.Reserve == fifty && Way.Room.Contains(_s.S(id).Position);
            GameplayEvent[] back = _s.Log.Where(e => e.Type == GameplayEventType.SurvivorReturned).ToArray();
            _s.Check("GD 1.4", "the dead, and whoever was left outside, come back into the room with 50 HP, a full magazine, half the ammunition and no medkit", Back(2) && Back(3) && Back(4) && back.Length == 3, Of(2) + "\n          " + Of(3) + "\n          " + Of(4) + "\n          events " + back.Length);
            CardId Told(int id) => (CardId)back.First(e => e.ActorId == id).Param;
            _s.Check("GD 1.4", "they lose the newest card and no other one, but never the one they began with", _s.Hand(3).Owned == (first3 & ~RogueStage.Bit(newest3)) && _s.Hand(4).Owned == first4 && _s.Hand(2).Owned == first2 && first2 != 0u && Told(3) == newest3 && Told(4) == newest4 && Told(2) == CardId.None,
                Say("2 had", string.Join("", Cards(new HandState { Owned = first2 })), "has", string.Join("", Cards(_s.Hand(2))), "told", Told(2), "| 3 had", string.Join("", Cards(new HandState { Owned = first3 })), "has", string.Join("", Cards(_s.Hand(3))), "told", Told(3), "| 4 took last", newest4, "has", string.Join("", Cards(_s.Hand(4))), "told", Told(4)));

            bool turns = Enumerable.Range(0, 6).All(id => _s.Hand(id).Offer.Number != 0) && _s.TeamCards.Offer.Number != 0;
            int before = _s.Count(GameplayEventType.ZombieSpawned);
            _s.KeepAll = true;
            _s.Run(30f);
            _s.Check("GD 1.4", "everybody has a card to choose and the team one; nobody comes in for thirty seconds, and alone nothing hurries", turns && _s.Count(GameplayEventType.ZombieSpawned) == before && Road.SafeLeft < 0f && _s.Sim.Match.Phase == MatchPhase.SafeRoom, Say("offers", turns, "came", _s.Count(GameplayEventType.ZombieSpawned) - before, "clock", Road.SafeLeft));

            // The card chosen in the menu is one he began with.
            yield return _s.Begin(new MatchSetup { Seed = 1, HumanPrimary = WeaponId.Rifle, Carry = RunCarry.Begin(12), StartCards = Enumerable.Range(0, 6).Select(_ => new StartCard { Card = CardId.C01 }).ToArray() });
            _s.Log.Clear();
            uint began = _s.Hand(2).Owned;
            DoorOpens();
            AllIn();
            _s.Kill(2);
            CloseDoor();
            _s.Check("GD 1.4", "the card chosen in the menu stays as well", began != 0u && _s.Hand(2).Owned == began && _s.S(2).Health == 50, Say("began with", string.Join("", Cards(new HandState { Owned = began })), "has", string.Join("", Cards(_s.Hand(2)))));

            // From outside, and before it is open.
            yield return _s.Begin(StageOf(13, 0));
            _s.Calm();
            Breaker();
            AllIn();
            _s.Log.Clear();
            float early = CloseDoor(0, 2.5f);
            DoorOpens();
            for (int id = 1; id < 6; id++) _s.Put(id, InTheRoom(id));
            Vector3 handle = Way.Door;
            float outer = -1f;
            for (int turn = 0; turn < 24 && outer < 0f; turn++)
                if (_s.Sim.Context.Nav.TrySample(new Vector3(handle.x, 0f, handle.z) + Quaternion.Euler(0f, 15f * turn, 0f) * Vector3.forward * 1.4f, 0.2f, out Vector3 on) && !Way.Room.Contains(on))
                {
                    _s.Put(0, on);
                    _s.LookAt(0, new Vector3(handle.x, 0f, handle.z));
                    _s.Release(0);
                    _s.Order(0, CommandButtons.Interact, InteractKind.CloseSafeDoor);
                    if (_s.Until(() => _s.Sim.Match.Phase == MatchPhase.SafeRoom, 2.5f) >= 0f) outer = 1f;
                    _s.Release(0);
                    break;
                }
            _s.Check("GD 1.2", "not before it has opened, and not from the outside", early < 0f && outer < 0f, Say("early", early, "from outside", outer));
        }

        private IEnumerable<CardId> Cards(HandState hand) => Personal.Where(c => (hand.Owned & RogueStage.Bit(c)) != 0u);

        /// <summary>1.4 and 1.5: choosing the road, and when the stage is over.</summary>
        private IEnumerator TheVote()
        {
            IEnumerator Room(ulong run, params int[] humans)
            {
                yield return _s.Begin(StageOf(run, 0), humans);
                _s.Calm();
                DoorOpens();
                AllIn();
                if (CloseDoor() < 0f) throw new InvalidOperationException("The door does not close.");
                _s.Log.Clear();
            }

            // Alone.
            yield return Room(21);
            (StagePlan a, StagePlan b) = (Road.OfferA, Road.OfferB);
            Vote(0, 1);
            bool chosen = Road.Road == 2;
            _s.Run(3f);
            bool waits = _s.Sim.Match.Phase == MatchPhase.SafeRoom;
            TakeCards(0);
            for (int id = 1; id < 6; id++) TakeCards(id);
            float ends = _s.Until(() => _s.Sim.Match.Phase == MatchPhase.Ended, 5f);
            _s.Check("GD 1.4", "alone: his vote decides at once, and the stage ends as soon as every card is chosen too", a.Mark != b.Mark && chosen && waits && ends >= 0f && _s.Sim.Match.Result == MatchResult.StageCleared && Next != null && Next.Stage == 1 && Next.Choices == 1 && _s.Count(GameplayEventType.MatchEnded) == 0,
                Say("roads", a.Mark, b.Mark, "chose", Road.Road, "waited for the cards", waits, "ended after", ends, _s.Sim.Match.Result, "next stage", Next?.Stage, "roads taken", Next?.Choices));

            // Two players: a tie, where 0 is the host.
            yield return Room(22, 0, 1);
            bool hurried = Road.SafeLeft > 88f && Road.SafeLeft <= 90f;
            Vote(1, 0);
            float clock = Road.VoteLeft;
            Vote(0, 1);
            _s.Ticks(3);
            _s.Check("GD 1.4", "two players: 90 seconds for the room, 20 for the vote, and a tie goes to the host", hurried && Close(clock, 20f, 0.3f) && Road.Road == 2, Say("room", Road.SafeLeft, "vote", clock, "chose", Road.Road));

            // One of the two votes, the other one never.
            yield return Room(23, 0, 1);
            Vote(1, 0);
            float closes = _s.Until(() => Road.Road != 0, 25f);
            float over = _s.Until(() => _s.Sim.Match.Phase == MatchPhase.Ended, 95f);
            _s.Check("GD 1.4", "one vote is enough after 20 s, and after 90 s the stage ends whether the cards are chosen or not", Close(closes, 20f, 0.4f) && Road.Road == 1 && over >= 0f && Close(_s.Sim.Match.Phase == MatchPhase.Ended ? closes + over : -1f, 90f, 1.5f) && Next != null && Next.Choices == 0 && Next.Team[0].Turns >= 1,
                Say("closed after", closes, "road", Road.Road, "stage over after", closes + over, "turns left", Next?.Team[0].Turns));

            // Nobody votes.
            yield return Room(24, 0, 1);
            float dice = _s.Until(() => _s.Sim.Match.Phase == MatchPhase.Ended, 95f);
            int road = Road.Road;
            yield return Room(24, 0, 1);
            _s.Until(() => _s.Sim.Match.Phase == MatchPhase.Ended, 95f);
            _s.Check("GD 1.4", "nobody votes: after 90 s the dice of the run decide, always the same way", Close(dice, 90f, 1.5f) && road != 0 && road == Road.Road, Say("after", dice, "road", road, Road.Road));

            // Bots alone do not hold anybody up.
            yield return _s.Begin(StageOf(25, 0), 9);
            _s.Calm();
            DoorOpens();
            AllIn();
            CloseDoor();
            for (int id = 0; id < 6; id++) _s.SetBrain(id, null);
            float bots = _s.Until(() => _s.Sim.Match.Phase == MatchPhase.Ended, 60f);
            _s.Check("GD 1.4", "six bots choose their cards and take the road by themselves", bots >= 0f && bots < 45f && Next != null, Say("after", bots));

            // Nobody can vote from the way there.
            yield return _s.Begin(StageOf(26, 0));
            _s.Calm();
            _s.Order(0, CommandButtons.Interact, InteractKind.TakeRoad, 0);
            _s.Run(0.5f);
            _s.Release(0);
            _s.Check("GD 1.5", "outside the safe room there is no vote", Road.Votes == 0 && Road.Road == 0 && _s.Sim.Match.Phase == MatchPhase.Advancing, Say("votes", Road.Votes));
        }

        /// <summary>CT-02: from one stage into the next.</summary>
        private IEnumerator TakenAlong()
        {
            yield return _s.Begin(StageOf(31, 0));
            _s.Calm();
            _s.Give(1, CardId.C07);
            _s.Give(2, CardId.C13, CardId.C08);
            DoorOpens();
            AllIn();
            _s.Kill(4);
            CloseDoor();
            // Different for everybody.
            for (int id = 0; id < 6; id++)
            {
                _s.S(id).Health = 61 + id * 5;
                _s.S(id).Medkits = id % 3;
                _s.S(id).Primary.Magazine = 3 + id;
                _s.S(id).Primary.Reserve = 130 + id;
                _s.S(id).Pistol.Magazine = 2 + id;
                _s.S(id).Stats.Kills = 10 * id + 1;
                _s.S(id).Stats.ShotsFired = 1000 + id;
            }
            // 0 changes his cards once and takes one, 1 leaves his open, the others take one.
            var shown = new Dictionary<int, HashSet<CardId>>();
            void See(int id) { if (!shown.ContainsKey(id)) shown[id] = new HashSet<CardId>(); foreach (CardId c in Cards(_s.Hand(id).Offer)) shown[id].Add(c); }
            for (int id = 0; id < 6; id++) See(id);
            CardId[] open = Cards(_s.Hand(1).Offer);
            for (int id = 0; id < 6; id++) if (id != 1) TakeCards(id);
            _s.Run(0.5f);
            CardId[] hands0 = Cards(_s.Hand(0)).ToArray();
            uint team = _s.TeamCards.Owned;
            Vote(0, 0);
            _s.Run(1f);
            // He is alone and has one open: that would wait for ever, so he takes it as well, but later than the others.
            bool waits = _s.Sim.Match.Phase == MatchPhase.SafeRoom;
            TakeCards(1);
            _s.Until(() => _s.Sim.Match.Phase == MatchPhase.Ended, 5f);
            RunCarry carry = Next;
            var before = Enumerable.Range(0, 6).Select(id => _s.S(id)).ToArray();
            uint[] owned = Enumerable.Range(0, 6).Select(id => _s.Hand(id).Owned).ToArray();
            uint teamOwned = _s.TeamCards.Owned;
            float elapsed = _s.Sim.Match.Elapsed;
            int kills = _s.Sim.Match.ZombiesKilled;

            yield return _s.Begin(new MatchSetup { Seed = 99, HumanPrimary = WeaponId.Shotgun, Carry = carry });
            var wrong = new List<string>();
            for (int id = 0; id < 6; id++)
            {
                SurvivorState now = _s.S(id), was = before[id];
                if (now.Life != LifeState.Healthy || now.Health != was.Health || now.Medkits != was.Medkits || now.Primary.Id != was.Primary.Id || now.Primary.Magazine != was.Primary.Magazine || now.Primary.Reserve != was.Primary.Reserve || now.Pistol.Magazine != was.Pistol.Magazine ||
                    now.Stats.Kills != was.Stats.Kills || now.Stats.ShotsFired != was.Stats.ShotsFired || _s.Hand(id).Owned != owned[id])
                    wrong.Add(Say(id, "health", was.Health, now.Health, "medkits", was.Medkits, now.Medkits, "rounds", was.Primary.Magazine + "+" + was.Primary.Reserve, now.Primary.Magazine + "+" + now.Primary.Reserve, "pistol", was.Pistol.Magazine, now.Pistol.Magazine, "kills", was.Stats.Kills, now.Stats.Kills, "cards", owned[id], _s.Hand(id).Owned));
            }
            _s.Check("CT-02", "health, medkits, ammunition, cards and numbers of everybody are the same at the start of the next stage", waits && carry != null && wrong.Count == 0 && _s.TeamCards.Owned == teamOwned && Road.Stage == 1 && Close(carry.Elapsed, elapsed, 0.1f) && carry.Kills == kills,
                Say("stage", Road.Stage + 1, "team cards", teamOwned, _s.TeamCards.Owned, "elapsed", carry?.Elapsed) + (wrong.Count > 0 ? "\n          " + string.Join("\n          ", wrong) : ""));
            _s.Check("CT-02", "the seed of the match comes from the run, not from the menu", _s.Sim.Match.Seed == RunPlanner.Stage(31, 1, carry.Choices, Trip).Seed && _s.Sim.Match.Elapsed < 0.5f, Say(_s.Sim.Match.Seed));

            // No offer of the run comes twice. Three stages, everybody takes the first card.
            var offers = new Dictionary<int, List<string>>();
            int twice = 0, own = 0, count = 0;
            RunCarry way = RunCarry.Begin(77);
            for (int stage = 0; stage < 3; stage++)
            {
                yield return _s.Begin(new MatchSetup { Seed = 1, HumanPrimary = WeaponId.Rifle, Carry = way, Debug = new DebugOptions { Invulnerable = true } });
                for (int step = 0; step < 2; step++)
                {
                    _s.Run(0.2f);
                    for (int id = 0; id < 6; id++)
                    {
                        if (!offers.ContainsKey(id)) offers[id] = new List<string>();
                        while (_s.Hand(id).Offer.Number != 0)
                        {
                            string three = string.Join(",", Cards(_s.Hand(id).Offer));
                            count++;
                            if (offers[id].Contains(three)) twice++;
                            if (Cards(_s.Hand(id).Offer).Any(c => _s.Owns(id, c))) own++;
                            offers[id].Add(three);
                            int number = _s.Hand(id).Offer.Number;
                            _s.Card(id, CardAction.Take1);
                            if (_s.Hand(id).Offer.Number != 0 && _s.Hand(id).Offer.Number == number) break;
                        }
                    }
                    if (step == 1) break;
                    Gates();
                    DoorOpens();
                    AllIn();
                    CloseDoor();
                }
                TakeCards(0);
                Vote(0, 0);
                if (_s.Until(() => _s.Sim.Match.Phase == MatchPhase.Ended, 60f) < 0f) throw new InvalidOperationException("Stage " + (stage + 1) + " does not end: " + _s.Sim.Match.Phase);
                way = Next;
            }
            _s.Check("CT-02", "in three stages nobody is offered the same three cards twice or a card he has", count >= 18 && twice == 0 && own == 0, Say("offers", count, "twice", twice, "own", own, "cards in the end", string.Join("/", way.Team.Select(t => Convert.ToString(t.Cards, 2).Count(c => c == '1')))));

            // The last one: no breaker, the boss, and the bus.
            yield return _s.Begin(new MatchSetup { Seed = 1, HumanPrimary = WeaponId.Rifle, Carry = way });
            _s.Calm();
            Gates();
            Vector3 radio = _s.Sim.Level.RadioPosition;
            _s.Beside(radio, 0.4f, 1.7f, out Vector3 feet);
            _s.Put(0, feet);
            _s.LookAt(0, new Vector3(radio.x, 0f, radio.z));
            _s.Release(0);
            _s.Order(0, CommandButtons.Interact, InteractKind.HoldBreaker);
            _s.Run(2.5f);
            _s.Release(0);
            bool none = _s.Sim.Match.Phase == MatchPhase.Advancing;
            _s.Order(0, CommandButtons.Interact, InteractKind.CallRescue);
            bool called = _s.Until(() => _s.Sim.Match.Phase == MatchPhase.Holdout, 5f) >= 0f;
            _s.Release(0);
            bool comes = _s.Until(() => He.Act != BossAct.None, 10f) >= 0f;
            _s.Check("CT-02", "the fourth stage has no breaker but the radio, and then the boss comes", Road.Stage == 3 && none && called && comes, Say("stage", Road.Stage + 1, "breaker does nothing", none, "radio", called, "boss", He.Act));
        }

        /// <summary>1.4: a dead player goes on as a bot, and is himself again in the safe room.</summary>
        private IEnumerator Borrowed()
        {
            yield return _s.Begin(StageOf(41, 0), 0, 1);
            _s.Calm();
            _s.Put(0, _s.At(0f));
            _s.Put(3, _s.At(2.5f));
            foreach (int id in new[] { 1, 2, 4, 5 })
                for (float ahead = 6f; ahead < 20f; ahead += 1f)
                    if (_s.Sim.Context.Nav.TrySample(_s.At(ahead + id * 0.7f), 0.5f, out Vector3 far)) { _s.Put(id, far); break; }
            _s.Kill(0);
            _s.Log.Clear();
            _s.Order(0, CommandButtons.Interact, InteractKind.TakeBody);
            _s.Run(14f);
            _s.Release(0);
            bool early = _s.Count(GameplayEventType.BodyTaken) > 0;
            _s.Run(1.2f);
            _s.Order(0, CommandButtons.Interact, InteractKind.TakeBody);
            _s.Ticks(2);
            _s.Release(0);
            GameplayEvent taken = _s.Log.FirstOrDefault(e => e.Type == GameplayEventType.BodyTaken);
            bool moved = _s.S(3).IsHuman && !_s.S(0).IsHuman && _s.S(0).Life == LifeState.Dead;
            _s.Orders[0].Move = Vector2.up;
            _s.Orders[0].Yaw = _s.Yaw;
            Vector3 stood = _s.S(3).Position;
            _s.Run(0.7f);
            _s.Release(0);
            float walked = RogueStage.Flat(stood, _s.S(3).Position);
            _s.Check("GD 1.4", "dead for 15 s he may go on as the nearest bot, and it obeys him", !early && _s.Count(GameplayEventType.BodyTaken) == 1 && taken.TargetId == 3 && moved && walked > 1.5f, Say("too early", early, "took", taken.TargetId, "is a player now", moved, "walked", walked));

            // The borrowed one dies too, and there are others left. Then the safe room.
            _s.Kill(3);
            _s.Run(15.3f);
            _s.Order(0, CommandButtons.Interact, InteractKind.TakeBody);
            _s.Ticks(2);
            _s.Release(0);
            int second = Enumerable.Range(0, 6).Where(id => id != 1 && _s.S(id).IsHuman && _s.S(id).Life == LifeState.Healthy).DefaultIfEmpty(-1).First();
            Gates();
            if (!_s.Beside(Way.Breaker, 0.4f, 1.7f, out Vector3 feet)) throw new InvalidOperationException("No place at the breaker.");
            _s.Put(1, feet);
            _s.LookAt(1, new Vector3(Way.Breaker.x, 0f, Way.Breaker.z));
            _s.Release(1);
            _s.Order(1, CommandButtons.Interact, InteractKind.HoldBreaker);
            _s.Until(() => _s.Count(GameplayEventType.StageHoldStarted) > 0, 5f);
            _s.Release(1);
            _s.Until(() => Road.DoorProgress >= 1f, 95f);
            AllIn();
            CloseDoor(1);
            bool home = _s.S(0).IsHuman && _s.S(1).IsHuman && Enumerable.Range(2, 4).All(id => !_s.S(id).IsHuman) && _s.S(0).Life == LifeState.Healthy && _s.S(0).Health == 50;
            Vector3 here = _s.S(0).Position;
            _s.Orders[0].Move = Vector2.up;
            _s.Run(0.7f);
            _s.Release(0);
            _s.Check("GD 1.4", "he may do it again, and behind the door he is himself, with the price of the dead", second > 0 && home && RogueStage.Flat(here, _s.S(0).Position) > 0.5f, Say("second body", second, "players", string.Join("", Enumerable.Range(0, 6).Select(id => _s.S(id).IsHuman ? "P" : "b")), "health", _s.S(0).Health, "walked", RogueStage.Flat(here, _s.S(0).Position)));

            // Two at once, and only one bot left.
            yield return _s.Begin(StageOf(42, 0), 0, 1, 2);
            _s.Calm();
            foreach (int id in new[] { 0, 1, 3, 4 }) _s.Kill(id);
            _s.Run(15.3f);
            _s.Log.Clear();
            foreach (int id in new[] { 0, 1 }) _s.Order(id, CommandButtons.Interact, InteractKind.TakeBody);
            _s.Run(0.5f);
            foreach (int id in new[] { 0, 1 }) _s.Order(id, CommandButtons.None);
            _s.Ticks(2);
            int players = Enumerable.Range(0, 6).Count(id => _s.S(id).IsHuman);
            _s.Check("GD 1.4", "two dead players and one bot: one of them gets it, the other one watches", _s.Count(GameplayEventType.BodyTaken) == 1 && players == 3 && _s.S(5).IsHuman && _s.S(2).IsHuman, Say("taken", _s.Count(GameplayEventType.BodyTaken), "players", players));

            // The living may not.
            _s.Log.Clear();
            _s.Order(2, CommandButtons.Interact, InteractKind.TakeBody);
            _s.Run(0.3f);
            _s.Release(2);
            _s.Check("GD 1.4", "whoever is alive cannot", _s.Count(GameplayEventType.BodyTaken) == 0);
        }

        /// <summary>1.4: nobody left on his feet is the end of the run, at any time.</summary>
        private IEnumerator Beaten()
        {
            var seen = new List<string>();
            bool good = true;
            foreach (string when in new[] { "on the way", "at the open door", "with one in the room" })
            {
                yield return _s.Begin(StageOf(51, 0));
                _s.Calm();
                if (when != "on the way") DoorOpens();
                if (when == "with one in the room") AllIn();
                for (int id = 0; id < 6; id++) _s.Down(id);
                _s.Ticks(3);
                bool lost = _s.Sim.Match.Phase == MatchPhase.Ended && _s.Sim.Match.Result == MatchResult.Lost && Next == null;
                good &= lost;
                seen.Add(Say(when, _s.Sim.Match.Phase, _s.Sim.Match.Result, "carries over", Next != null));
            }
            _s.Check("GD 1.4", "nobody on his feet: lost, also when the door is open", good, string.Join("\n          ", seen));

            // Real bots: with nobody to decide for them they close it themselves. A player on his feet decides (1.2), so they wait for him.
            var times = new List<string>();
            bool through = true;
            foreach (string player in new[] { "is dead", "lies outside", "stands in the room and does nothing" })
            {
                yield return _s.Begin(StageOf(52, 0));
                _s.Calm();
                Gates();
                for (int id = 1; id < 6; id++) { _s.Put(id, Ground(Way.Breaker + Quaternion.Euler(0f, id * 60f, 0f) * Vector3.forward * 2.5f)); _s.SetBrain(id, null); }
                Breaker();
                if (player == "is dead") _s.Kill(0);
                _s.Until(() => Road.DoorProgress >= 1f, 95f);
                if (player.StartsWith("lies"))
                {
                    _s.Put(0, OutOfTheRoom(0));
                    _s.Down(0);
                }
                if (player.StartsWith("stands")) _s.Put(0, InTheRoom(0));
                float closed = _s.Until(() => _s.Sim.Match.Phase == MatchPhase.SafeRoom, 60f);
                times.Add(Say("the player", player + ":", closed >= 0f ? "shut " + closed.ToString("0.0") + " s after it opened" : "still open after 60 s, he is " + _s.S(0).Life + ", outside " + Road.Outside));
                through &= player == "is dead" ? closed >= 0f && closed < 15f : closed < 0f && _s.S(0).Life == LifeState.Healthy;
            }
            _s.Check("CT-03", "five bots close the door by themselves when the player is dead, get him when he lies outside, and leave the door to him while he stands", through, string.Join("\n          ", times));
        }

        /// <summary>1.4: players who come and go while the run goes on.</summary>
        private IEnumerator ComingAndGoing()
        {
            IEnumerator Room(ulong run, params int[] humans)
            {
                yield return _s.Begin(StageOf(run, 0), humans);
                _s.Calm();
                DoorOpens();
                AllIn();
                if (CloseDoor() < 0f) throw new InvalidOperationException("The door does not close.");
                _s.Log.Clear();
            }

            // Somebody joins one who has all the time in the world, and leaves again.
            yield return Room(61);
            _s.Run(20f);
            float alone = Road.SafeLeft;
            _s.Obey(1, true);
            _s.Run(1f);
            float two = Road.SafeLeft;
            _s.Run(10f);
            float later = Road.SafeLeft;
            _s.Obey(1, false);
            _s.Run(1f);
            float again = Road.SafeLeft;
            _s.Check("GD 1.4", "a second player in the safe room: 90 s from then on; when he leaves nothing hurries any more", alone < 0f && Close(two, 89f, 0.3f) && Close(later, 79f, 0.3f) && again < 0f, Say("alone", alone, "two", two, "ten seconds later", later, "alone again", again));

            // The one everybody waits for leaves.
            yield return Room(62, 0, 1);
            Vote(0, 1);
            bool open = Road.Road == 0 && Road.VoteLeft > 15f;
            _s.Obey(1, false);
            _s.Ticks(3);
            _s.Check("GD 1.4", "the player whose vote is missing leaves: the vote of the others counts at once", open && Road.Road == 2, Say("was open", open, "road", Road.Road));

            // All players leave.
            yield return Room(63, 0, 1);
            foreach (int id in new[] { 0, 1, 2, 3, 4, 5 }) _s.SetBrain(id, null);
            float done = _s.Until(() => _s.Sim.Match.Phase == MatchPhase.Ended, 60f);
            _s.Check("GD 1.4", "all players leave in the safe room: the bots go on by themselves", done >= 0f && done < 45f && Next != null, Say("after", done));

            // A player comes into a body that another one has borrowed.
            yield return _s.Begin(StageOf(64, 0), 0);
            _s.Calm();
            _s.Put(0, _s.At(0f));
            _s.Put(3, _s.At(2.5f));
            foreach (int id in new[] { 1, 2, 4, 5 }) for (float ahead = 6f; ahead < 20f; ahead += 1f) if (_s.Sim.Context.Nav.TrySample(_s.At(ahead + id * 0.7f), 0.5f, out Vector3 far)) { _s.Put(id, far); break; }
            _s.Kill(0);
            _s.Run(15.2f);
            _s.Order(0, CommandButtons.Interact, InteractKind.TakeBody);
            _s.Ticks(2);
            _s.Release(0);
            bool borrowed = _s.S(3).IsHuman && !_s.S(0).IsHuman;
            _s.Obey(3, true);
            _s.Ticks(2);
            bool back = _s.S(0).IsHuman && _s.S(0).Life == LifeState.Dead && _s.S(3).IsHuman;
            _s.Order(0, CommandButtons.Interact, InteractKind.TakeBody);
            _s.Ticks(2);
            _s.Release(0);
            int[] players = Enumerable.Range(0, 6).Where(id => _s.S(id).IsHuman).ToArray();
            _s.Check("GD 1.4", "somebody joins as the bot a dead player has borrowed: the dead one is back in his own body and may take another at once", borrowed && back && players.Length == 2 && players.Contains(3) && !players.Contains(0), Say("borrowed", borrowed, "sent back", back, "players now", string.Join(" ", players)));

            // Joining as somebody who is dead already.
            yield return _s.Begin(StageOf(65, 0), 0);
            _s.Calm();
            _s.Kill(2);
            _s.Run(20f);
            _s.Obey(2, true);
            _s.Ticks(2);
            _s.Log.Clear();
            _s.Order(2, CommandButtons.Interact, InteractKind.TakeBody);
            _s.Ticks(2);
            _s.Release(2);
            _s.Check("GD 1.4", "who joins as a dead one may take a bot, too", _s.Count(GameplayEventType.BodyTaken) == 1, Say("taken", _s.Count(GameplayEventType.BodyTaken)));
        }

        /// <summary>1.2: what happens in the door itself.</summary>
        private IEnumerator AtTheDoor()
        {
            // Whoever holds the handle falls.
            yield return _s.Begin(StageOf(71, 0));
            _s.Calm();
            DoorOpens();
            AllIn();
            _s.Log.Clear();
            CloseDoor(0, 1.2f);
            _s.Order(0, CommandButtons.Interact, InteractKind.CloseSafeDoor);
            _s.Run(1.2f);
            float half = _s.S(0).ActionProgress;
            _s.Down(0);
            _s.Run(2f);
            bool stays = Road.DoorProgress >= 1f && _s.Sim.Match.Phase == MatchPhase.Holdout && _s.S(0).Action == HoldAction.None;
            _s.Release(0);
            float other = CloseDoor(1);
            _s.Check("GD 1.2", "who falls with his hand on the handle has not closed it, and the next one can", half > 0f && stays && Close(other, 2f, 0.1f) && _s.S(0).Life == LifeState.Healthy && _s.S(0).Health == 60, Say("held", half, "open", stays, "the next one", other, "he has", _s.S(0).Health));

            // One lies outside and is being helped from the inside when it closes.
            yield return _s.Begin(StageOf(72, 0));
            _s.Calm();
            DoorOpens();
            AllIn();
            Vector3 inside = default, outer = default;
            float best = 99f;
            for (int turn = 0; turn < 72; turn++)
            {
                Vector3 way = Quaternion.Euler(0f, 5f * turn, 0f) * Vector3.forward;
                for (float reach = 1f; reach < 6f; reach += 0.25f)
                {
                    Vector3 a = new Vector3(Way.Room.center.x, 0f, Way.Room.center.z) + way * reach, b = a + way * 1.2f;
                    if (!_s.Sim.Context.Nav.TrySample(a, 0.1f, out Vector3 onA) || !_s.Sim.Context.Nav.TrySample(b, 0.1f, out Vector3 onB) || !Way.Room.Contains(onA) || Way.Room.Contains(onB) ||
                        !_s.Sim.Context.World.HasLineOfSight(onA + Vector3.up, onB + Vector3.up)) continue;
                    if (RogueStage.Flat(onA, onB) >= best) continue;
                    best = RogueStage.Flat(onA, onB);
                    inside = onA;
                    outer = onB;
                }
            }
            if (best > 2f) throw new InvalidOperationException("No place on the edge of the room.");
            _s.Put(3, outer);
            _s.Down(3);
            _s.Put(2, inside);
            _s.LookAt(2, outer);
            _s.Release(2);
            _s.Order(2, CommandButtons.Interact, InteractKind.Revive, 3);
            _s.Run(0.5f);
            bool helping = _s.S(2).Action == HoldAction.Revive && _s.S(3).ReviverId == 2;
            float shut = CloseDoor();
            _s.Run(0.3f);
            bool clean = _s.S(2).Action == HoldAction.None && _s.S(3).ReviverId < 0 && _s.S(3).Life == LifeState.Healthy && _s.S(3).Health == 50 && Way.Room.Contains(_s.S(3).Position);
            _s.Release(2);
            _s.LookAt(2, Way.Room.center);
            _s.Orders[2].Move = Vector2.up;
            Vector3 from = _s.S(2).Position;
            _s.Run(0.5f);
            _s.Release(2);
            _s.Check("GD 1.2", "the door closes on somebody who is being helped outside: he pays, and nobody stays stuck in the act", helping && shut >= 0f && clean && RogueStage.Flat(from, _s.S(2).Position) > 0.3f, Say("helping", helping, "shut", shut, "clean", clean, "helper walked", RogueStage.Flat(from, _s.S(2).Position)));

            // In the middle of something else: reloading, healing, throwing, holding his breath.
            yield return _s.Begin(StageOf(73, 0));
            _s.Calm();
            DoorOpens();
            AllIn();
            _s.S(1).Primary.Magazine = 3;
            _s.S(1).Primary.Reserve = 20;
            _s.S(2).Health = 30;
            _s.S(2).Medkits = 1;
            _s.S(4).Primary.Magazine = 0;
            _s.S(4).Primary.Reserve = 0;
            Vector3 spot = _s.S(0).Position;
            _s.Order(0, CommandButtons.None);
            _s.Ticks(1);
            _s.Orders[1].Buttons = CommandButtons.Reload;
            _s.Orders[2].Buttons = CommandButtons.UseMedkit;
            float closed = CloseDoor();
            _s.Run(4f);
            _s.Release(1);
            _s.Release(2);
            WeaponConfig rifle = _s.Sim.Config.Weapons[(int)WeaponId.Rifle];
            int rest = Mathf.CeilToInt(rifle.reserveMax * RestAmmo);
            int rounds1 = _s.S(1).Primary.Magazine + _s.S(1).Primary.Reserve;
            _s.Check("GD 1.4", "reloading and healing go on through the closing door without giving or taking anything twice", closed >= 0f && _s.S(1).Primary.Magazine <= rifle.magazineSize && rounds1 >= rest && rounds1 <= rest + 23 && _s.S(2).Health >= 60 && _s.S(2).Medkits <= 1 && _s.S(4).Primary.Reserve <= rest && _s.S(4).Primary.Magazine + _s.S(4).Primary.Reserve == rest,
                Say("1 has", _s.S(1).Primary.Magazine + "+" + _s.S(1).Primary.Reserve, "2 has", _s.S(2).Health, "HP and", _s.S(2).Medkits, "medkits, 4 has", _s.S(4).Primary.Magazine + "+" + _s.S(4).Primary.Reserve, "85 % is", rest));
        }
    }
}
#endif
