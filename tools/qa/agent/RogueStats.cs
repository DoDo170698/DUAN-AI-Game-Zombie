#if QA_ROGUE
using System;
using System.Collections.Generic;
using System.Linq;
using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Qa
{
    /// <summary>
    /// One whole match in numbers: what balance needs (roguelite-run/04-game-design.md 8.3) and what became of every special zombie.
    /// It reads the view and the events after every step and changes nothing, so it works beside any match: in a copy of the build
    /// and in the bench outside Unity. tools/qa/qa.py adds the matches up ("rogue").
    /// </summary>
    internal sealed class RogueStats
    {
        /// <summary>CR-08 counts from the moment somebody can see it within this range.</summary>
        private const float InRange = 25f;
        /// <summary>Survivor 0, the player if there is one, has it in the picture: so far away and so far from the middle.</summary>
        private const float InPicture = 60f, HalfPicture = 45f;
        private const float Chest = 1.2f;

        private sealed class Special
        {
            public SpecialKind Kind;
            public PacingPhase Pacing;
            public bool Stand, Countered;
            /// <summary>Seconds of the match, -1 for never.</summary>
            public float Came, Revealed = -1f, Met = -1f, Seen = -1f, SeenFrom, Broken = -1f, Killed = -1f, Last;
            public int By = -1, Windups, Blows, BlowsOnPlayer, Damage;
            /// <summary>How many zombies hunted somebody when it came.</summary>
            public int Hunting;
            /// <summary>From its coming to the next horde.</summary>
            public float NextHorde = -1f;
#if QA_CABLE
            /// <summary>Cable: attacks that struck somebody, survivors struck by them, attacks a push broke off, survivors struck as it died.</summary>
            public int Discharges, Links, Interrupted, LastLinks;
            /// <summary>Porter: sweeps, survivors hit and survivors thrown.</summary>
            public int Sweeps, Caught, Thrown;
            public float WindupEnds = -1f, SecondBroken = -1f;
            public bool Dying;
#endif
        }

        private readonly MatchSimulation _sim;
        private readonly List<Special> _specials = new List<Special>();
        private readonly Dictionary<int, Special> _alive = new Dictionary<int, Special>();
        private readonly List<object> _cards = new List<object>(), _teamCards = new List<object>(), _downs = new List<object>();
        private readonly List<float> _gates = new List<float>(), _deaths = new List<float>(), _revives = new List<float>(), _cabinets = new List<float>(), _waves = new List<float>();
        private readonly int[] _whistles = new int[RogueStage.Team], _lures = new int[RogueStage.Team], _blocks = new int[RogueStage.Team];
        private float _radio = -1f, _arrived = -1f, _reserveAtRadio, _healthAtRadio, _leastReserve = 1f, _dryAt = -1f, _onlyBoxesLeft = -1f;
        private int _spawned, _mostAlive, _warps, _cycles, _medkits, _boxes, _halves, _damage, _killsOnTheWay, _killsAtTheStand, _medkitsAtRadio, _boxesBeforeRadio, _lured;
        private PacingPhase _pace;
        /// <summary>Killed in this step; what else the step says about them still finds them.</summary>
        private readonly List<int> _gone = new List<int>();
#if QA_CABLE
        /// <summary>Seconds in which a cable and a porter were alive at once.</summary>
        private float _together;
#endif
#if QA_CARDS24
        private readonly int[] _covers = new int[RogueStage.Team];
        private int _bells, _horns, _stashes, _stashCalls;
#endif

        /// <summary>AC-20: ordinary zombies that hunt somebody further than that away and do not get ahead.</summary>
        private const float Hunts = 5f, StillMeans = 0.3f, StandsAfter = 2f;
        private readonly float[] _still;
        private readonly Vector3[] _anchor;
        private readonly ushort[] _generation;
        private float _longestStand;
        private int _stands;
        private object _longestStandAt;

        public RogueStats(MatchSimulation sim)
        {
            _sim = sim;
            _pace = sim.Pacing;
            _still = new float[sim.Zombies.Capacity];
            _anchor = new Vector3[_still.Length];
            _generation = new ushort[_still.Length];
#if QA_RUN
            _bossFight = new BossFight(sim);
#endif
        }

        /// <summary>Call after every step, before the next one.</summary>
        public void Step()
        {
            float now = _sim.Match.Elapsed;
            _mostAlive = Mathf.Max(_mostAlive, _sim.Zombies.AliveCount);
            if (_sim.Pacing != _pace)
            {
                _pace = _sim.Pacing;
                if (_pace == PacingPhase.Rest && _radio < 0f) _cycles++;
            }
            List<GameplayEvent> events = _sim.Events;
            for (int i = 0; i < events.Count; i++) Note(events[i], now);
            foreach (int slot in _gone) _alive.Remove(slot);
            _gone.Clear();
#if QA_RUN
            _bossFight.Step(now);
#endif
#if QA_CABLE
            Windups(now);
#endif
            if (_sim.Match.Tick % 6 == 0) Stands();
            if (_alive.Count > 0 && _sim.Match.Tick % 6 == 0) Watch(now);
            if (_sim.Match.Tick % 60 != 0) return;
            float reserve = Reserve();
            _leastReserve = Mathf.Min(_leastReserve, reserve);
            if (_dryAt < 0f && reserve < 0.02f) _dryAt = now;
        }

        private void Note(in GameplayEvent e, float now)
        {
            switch (e.Type)
            {
                case GameplayEventType.ZombieSpawned: _spawned++; break;
                case GameplayEventType.HordeStarted:
                    _waves.Add(now);
                    foreach (Special before in _specials) if (before.NextHorde < 0f) before.NextHorde = now - before.Came;
                    break;
                case GameplayEventType.GateActivated: _gates.Add(now); break;
                case GameplayEventType.RescueCalled:
                    _radio = now;
                    _reserveAtRadio = Reserve();
                    for (int id = 0; id < _sim.SurvivorCount; id++)
                    {
                        _healthAtRadio += _sim.Survivor(id).Health / (float)_sim.SurvivorCount;
                        _medkitsAtRadio += _sim.Survivor(id).Medkits;
                    }
                    break;
                case GameplayEventType.RescueArrived: _arrived = now; break;
                case GameplayEventType.ZombieKilled:
                    if (_radio < 0f) _killsOnTheWay++;
                    else if (_arrived < 0f) _killsAtTheStand++;
                    _gone.Add(e.TargetId);
                    break;
                case GameplayEventType.ZombieRemoved: _gone.Add(e.TargetId); break;
                case GameplayEventType.SurvivorDowned: _downs.Add(new object[] { now, e.TargetId, KindName(e.ActorId) }); break;
                case GameplayEventType.SurvivorDied: _deaths.Add(now); break;
                case GameplayEventType.SurvivorRevived: _revives.Add(now); break;
                case GameplayEventType.BotWarped: _warps++; break;
                case GameplayEventType.Healed: _medkits++; break;
                case GameplayEventType.PickupTaken:
                    PickupKind kind = _sim.Pickup(e.TargetId).Kind;
                    if (kind == PickupKind.AmmoBox) _boxes++;
                    if (kind == PickupKind.AmmoBox && _radio < 0f) _boxesBeforeRadio++;
                    if (kind == PickupKind.AmmoHalf) _halves++;
                    break;
                case GameplayEventType.SurvivorDamaged:
                    _damage += e.Amount;
                    if (OfAZombie((DamageSource)e.Param) && _alive.TryGetValue(e.ActorId, out Special biter))
                    {
                        biter.Blows++;
                        if (e.TargetId == 0) biter.BlowsOnPlayer++;
                        biter.Damage += e.Amount;
                    }
                    break;
                case GameplayEventType.CabinetOpened: _cabinets.Add(now); break;
                case GameplayEventType.CardTaken: _cards.Add(new object[] { now, e.ActorId, ((CardId)e.Param).ToString() }); break;
                case GameplayEventType.TeamCardTaken: _teamCards.Add(new object[] { now, ((CardId)e.Param).ToString() }); break;
                case GameplayEventType.WhistleBlown: _whistles[e.ActorId]++; break;
                case GameplayEventType.LureStarted:
                    _lures[e.ActorId]++;
                    _lured += e.Amount;
                    break;
                case GameplayEventType.HitBlocked:
#if QA_CARDS24
                    if (e.Param == 1)
                    {
                        _covers[e.Param2]++;
                        break;
                    }
#endif
                    _blocks[e.ActorId]++;
                    break;
#if QA_CARDS24
                case GameplayEventType.BellRung: if (e.Param == 0) _bells++; break;
                case GameplayEventType.HornStarted: _horns++; break;
                case GameplayEventType.StashTaken:
                    _stashes++;
                    _stashCalls += e.Amount;
                    break;
#endif
#if QA_CABLE
                case GameplayEventType.ShockArc:
                    if (!_alive.TryGetValue(e.TargetId, out Special cable)) break;
                    if (cable.Dying) cable.LastLinks++;
                    else
                    {
                        cable.Links++;
                        if (e.Param == 0) cable.Discharges++;
                    }
                    break;
                case GameplayEventType.PorterSweep:
                    if (!_alive.TryGetValue(e.TargetId, out Special porter)) break;
                    porter.Sweeps++;
                    porter.Caught += e.Amount;
                    break;
                case GameplayEventType.SurvivorThrown: if (_alive.TryGetValue(e.TargetId, out Special thrower)) thrower.Thrown++; break;
#endif
                case GameplayEventType.SpecialSpawned:
                {
                    var special = new Special { Kind = (SpecialKind)e.Param, Came = now, Last = now, Pacing = _sim.Pacing, Stand = _radio >= 0f, Hunting = Hunting() };
                    // A slot that was emptied in this very step.
                    _gone.Remove(e.TargetId);
                    _specials.Add(special);
                    _alive[e.TargetId] = special;
                    break;
                }
                case GameplayEventType.SpecialRevealed:
                    if (!_alive.TryGetValue(e.TargetId, out Special woke)) break;
                    woke.Revealed = now;
                    woke.Pacing = _sim.Pacing;
                    woke.Stand = _radio >= 0f;
                    break;
                case GameplayEventType.SpecialWindup:
                    if (!_alive.TryGetValue(e.TargetId, out Special swung)) break;
#if QA_CABLE
                    if (swung.Kind == SpecialKind.Cable && e.Param2 == 1)
                    {
                        swung.Dying = true;
                        swung.WindupEnds = -1f;
                        break;
                    }
                    if (swung.Kind == SpecialKind.Cable) swung.WindupEnds = now + e.Value;
#endif
                    swung.Windups++;
                    break;
                case GameplayEventType.SpecialPartBroken:
                    if (!_alive.TryGetValue(e.TargetId, out Special broken)) break;
                    if (broken.Broken < 0f) broken.Broken = now;
#if QA_CABLE
                    else if (broken.SecondBroken < 0f) broken.SecondBroken = now;
#endif
                    break;
                case GameplayEventType.SpecialKilled:
                    if (!_alive.TryGetValue(e.TargetId, out Special dead)) break;
                    dead.Killed = now;
                    dead.By = e.ActorId;
                    dead.Countered = e.Param2 == 1;
                    break;
            }
        }

        private static bool OfAZombie(DamageSource source) =>
#if QA_CABLE
            source == DamageSource.Shock || source == DamageSource.Sweep ||
#endif
            source == DamageSource.Zombie;

        private int Hunting()
        {
            int count = 0;
            for (int slot = 0; slot < _still.Length; slot++) if (_sim.Zombies.Get(slot).Mode != ZombieMode.Inactive && _sim.Zombies.Get(slot).TargetSurvivorId >= 0) count++;
            return count;
        }

#if QA_CABLE
        /// <summary>A push breaks a charge off, and nothing says so but the state.</summary>
        private void Windups(float now)
        {
            bool cable = false, porter = false;
            foreach (KeyValuePair<int, Special> pair in _alive)
            {
                Special special = pair.Value;
                cable |= special.Kind == SpecialKind.Cable;
                porter |= special.Kind == SpecialKind.Porter;
                if (special.WindupEnds < 0f) continue;
                int index = _sim.Specials.IndexOf(pair.Key);
                if (now > special.WindupEnds - 0.05f) special.WindupEnds = -1f;
                else if (index >= 0 && _sim.Specials.Get(index).Phase == SpecialPhase.Active)
                {
                    special.Interrupted++;
                    special.WindupEnds = -1f;
                }
            }
            if (cable && porter) _together += SimTime.TickSeconds;
        }
#endif

        private void Stands()
        {
            for (int slot = 0; slot < _still.Length; slot++)
            {
                ref readonly ZombieState z = ref _sim.Zombies.Get(slot);
                bool hunting = z.Mode == ZombieMode.Chase && z.TargetSurvivorId >= 0 && _sim.Specials.IndexOf(slot) < 0 && Vector3.Distance(z.Position, _sim.Survivor(z.TargetSurvivorId).Position) > Hunts;
                if (!hunting || z.Generation != _generation[slot] || RogueStage.Flat(z.Position, _anchor[slot]) > StillMeans)
                {
                    _anchor[slot] = z.Position;
                    _generation[slot] = z.Generation;
                    _still[slot] = 0f;
                    continue;
                }
                float before = _still[slot];
                _still[slot] += 0.1f;
                if (before < StandsAfter && _still[slot] >= StandsAfter) _stands++;
                if (_still[slot] <= _longestStand) continue;
                _longestStand = _still[slot];
                _longestStandAt = new object[] { _sim.Match.Elapsed, z.Position.x, z.Position.z };
            }
        }

        /// <summary>Who has a special zombie within range and in sight for the first time. One that passes for a doll is not met yet.</summary>
        private void Watch(float now)
        {
            foreach (KeyValuePair<int, Special> pair in _alive)
            {
                Special special = pair.Value;
                special.Last = now;
                if (special.Met >= 0f && special.Seen >= 0f || special.Kind == SpecialKind.Mannequin && special.Revealed < 0f) continue;
                Vector3 at = _sim.Zombies.Get(pair.Key).Position + Vector3.up * Chest;
                if (special.Seen < 0f && InThePicture(at, out float from))
                {
                    special.Seen = now;
                    special.SeenFrom = from;
                }
                for (int id = 0; id < _sim.SurvivorCount && special.Met < 0f; id++)
                {
                    if (_sim.Survivor(id).Life != LifeState.Healthy) continue;
                    Vector3 eye = _sim.Context.Eye(id);
                    if ((eye - at).sqrMagnitude <= InRange * InRange && _sim.Context.World.HasLineOfSight(eye, at)) special.Met = now;
                }
            }
        }

        private bool InThePicture(Vector3 at, out float distance)
        {
            SurvivorState player = _sim.Survivor(0);
            Vector3 eye = _sim.Context.Eye(0), to = at - eye;
            distance = to.magnitude;
            return player.Life == LifeState.Healthy && distance <= InPicture &&
                   Mathf.Abs(Mathf.DeltaAngle(player.Yaw, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg)) <= HalfPicture && _sim.Context.World.HasLineOfSight(eye, at);
        }

        private string KindName(int slot) => slot >= 0 && _alive.TryGetValue(slot, out Special special) ? special.Kind.ToString() : "ordinary";

        /// <summary>Rounds in the bags of the team, as a share of what fits in.</summary>
        private float Reserve()
        {
            float left = 0f, room = 0f;
            for (int id = 0; id < _sim.SurvivorCount; id++)
            {
                WeaponState gun = _sim.Survivor(id).Primary;
                left += gun.Reserve;
                room += _sim.Config.Weapons[(int)gun.Id].reserveMax;
            }
            return left / Mathf.Max(1f, room);
        }

        public Map Finish()
        {
            MatchState match = _sim.Match;
            float now = match.Elapsed, standEnd = _arrived >= 0f ? _arrived : now;
            int fired = 0, hit = 0, team = 0, empty = 0, helmets = 0, speakers = 0;
            var kills = new int[_sim.SurvivorCount];
            var owned = new List<object>();
            for (int id = 0; id < _sim.SurvivorCount; id++)
            {
                SurvivorState s = _sim.Survivor(id);
                fired += s.Stats.ShotsFired;
                hit += s.Stats.ShotsHit;
                team += kills[id] = s.Stats.Kills;
                helmets += s.Stats.HelmetsKnocked;
                speakers += s.Stats.SpeakersBroken;
                if (s.Primary.Reserve + s.Primary.Magazine == 0) empty++;
                owned.Add(CardNames(_sim.Cards.Hand(id).Owned));
            }
#if QA_CABLE
            SpecialPlan plan = _sim.Config.Roguelite.enabled ? SpecialPlan.Choose(match.Seed, _sim.Config, _sim.Context.Stage?.Plan) : default;
#else
            SpecialPlan plan = _sim.Config.Roguelite.enabled ? SpecialPlan.Choose(match.Seed, _sim.Config) : default;
#endif
            return new Map
            {
                ["seed"] = match.Seed, ["result"] = match.Result, ["reason"] = match.Reason, ["seconds"] = now,
                ["phase"] = _radio < 0f ? "way" : _arrived < 0f ? "stand" : "boarding", ["gates"] = _gates, ["radio"] = _radio, ["holdout"] = match.HoldoutSeconds,
                ["leftOfTheStand"] = _radio >= 0f && _arrived < 0f ? _radio + match.HoldoutSeconds - now : 0f, ["escaped"] = match.EscapedCount,
                ["kills"] = match.ZombiesKilled, ["killsBy"] = kills, ["share0"] = team > 0 ? 100f * kills[0] / team : 0f, ["spawned"] = _spawned, ["mostAlive"] = _mostAlive,
                ["killsPerMinuteWay"] = 60f * _killsOnTheWay / Mathf.Max(1f, _radio < 0f ? now : _radio), ["killsPerMinuteStand"] = _radio < 0f ? -1f : 60f * _killsAtTheStand / Mathf.Max(1f, standEnd - _radio),
                ["downs"] = _downs, ["revives"] = _revives, ["deaths"] = _deaths, ["warps"] = _warps, ["cycles"] = _cycles, ["waves"] = _waves,
                ["reserveAtRadio"] = _radio >= 0f ? 100f * _reserveAtRadio : -1f, ["reserveAtEnd"] = 100f * Reserve(), ["dryAt"] = _dryAt, ["emptyGuns"] = empty,
                ["healthAtRadio"] = _healthAtRadio, ["medkitsAtRadio"] = _medkitsAtRadio, ["medkitsUsed"] = _medkits, ["ammoBoxes"] = _boxes, ["ammoBoxesBeforeRadio"] = _boxesBeforeRadio, ["ammoHalves"] = _halves,
                ["hitPercent"] = fired > 0 ? 100f * hit / fired : 0f, ["damage"] = _damage, ["damageBySpecials"] = _specials.Sum(s => s.Damage),
                ["night"] = plan.Helmets + "/" + plan.Speakers + "/" + plan.Mannequins, ["obstacles"] = _sim.Context.Layout.ObstacleGroup, ["mannequins"] = _sim.Context.Layout.LiveMannequins.Select(m => (int)m).ToList(),
                ["owned"] = owned, ["ownedByTeam"] = CardNames(_sim.Cards.Team.Owned), ["cardsTaken"] = _cards, ["teamCardsTaken"] = _teamCards, ["cabinets"] = _cabinets,
                ["longestStand"] = _longestStand, ["longestStandAt"] = _longestStandAt, ["stands"] = _stands,
#if QA_RUN
                ["boss"] = _bossFight.Finish(now), ["nightGuards"] = plan.Guards, ["guards"] = _bossFight.Guards, ["marks"] = _bossFight.Marks, ["lids"] = _bossFight.Lids,
#endif
#if QA_CABLE
                ["nightCables"] = plan.Cables, ["nightPorters"] = plan.Porters, ["cableWithPorter"] = _together,
#endif
#if QA_CARDS24
                ["covers"] = _covers, ["bells"] = _bells, ["horns"] = _horns, ["stashes"] = _stashes, ["stashCalls"] = _stashCalls,
#endif
                ["whistles"] = _whistles, ["lures"] = _lures, ["lured"] = _lured, ["blocks"] = _blocks, ["helmetsKnocked"] = helmets, ["speakersBroken"] = speakers,
                ["specials"] = _specials.Select(s => (object)new Map
                {
                    ["kind"] = s.Kind, ["came"] = s.Came, ["pacing"] = s.Pacing, ["stand"] = s.Stand, ["revealed"] = s.Revealed, ["met"] = s.Met, ["seen"] = s.Seen, ["seenFrom"] = s.SeenFrom, ["broken"] = s.Broken, ["killed"] = s.Killed,
                    ["last"] = s.Last, ["by"] = s.By, ["countered"] = s.Countered, ["windups"] = s.Windups, ["blows"] = s.Blows, ["blowsOnPlayer"] = s.BlowsOnPlayer, ["damage"] = s.Damage,
#if QA_CABLE
                    ["discharges"] = s.Discharges, ["links"] = s.Links, ["interrupted"] = s.Interrupted, ["lastLinks"] = s.LastLinks, ["sweeps"] = s.Sweeps, ["caught"] = s.Caught, ["thrown"] = s.Thrown, ["secondBroken"] = s.SecondBroken,
#endif
                    ["hunting"] = s.Hunting, ["nextHorde"] = s.NextHorde
                }).ToList()
            };
        }

#if QA_RUN
        private readonly BossFight _bossFight;

        /// <summary>The fight with Bầu Sô (BT-03, BT-04, BT-06), the whistles of Ông Gác (GT-01) and who points at things.</summary>
        private sealed class BossFight
        {
            private readonly MatchSimulation _sim;
            private float _came = -1f, _dead = -1f, _noBait, _longestWithoutBait;
            private int _follows, _followsBait, _waves, _waveHits, _waveWindups, _choruses, _called, _switches, _burnt, _bossDamage;
            private readonly List<object> _shorts = new List<object>(), _speakers = new List<object>();

            /// <summary>One list for each whistle: when, how it ended (-1 not yet, 0 finished, 1 interrupted), seconds since the last one of the same guard.</summary>
            public readonly List<object> Guards = new List<object>();
            public readonly int[] Marks = new int[RogueStage.Team];
            public readonly int[] Lids = new int[RogueStage.Team];
            private readonly Dictionary<int, object[]> _whistling = new Dictionary<int, object[]>();
            private readonly Dictionary<int, float> _lastWhistle = new Dictionary<int, float>();

            public BossFight(MatchSimulation sim) => _sim = sim;

            public void Step(float now)
            {
                List<GameplayEvent> events = _sim.Events;
                for (int i = 0; i < events.Count; i++) Note(events[i], now);
                if (_came < 0f || _dead >= 0f || _sim.Match.Tick % 6 != 0) return;
                BossState boss = _sim.Boss.State;
                if (boss.Act != BossAct.Roaming && boss.Act != BossAct.WaveWindup) return;
                int bait = -1;
                for (int id = 0; id < _sim.SurvivorCount; id++) if (_sim.Bots.Boss.DutyOf(id) == BossDuty.Bait) bait = id;
                _noBait = bait < 0 ? _noBait + 0.1f : 0f;
                _longestWithoutBait = Mathf.Max(_longestWithoutBait, _noBait);
                if (boss.LouderId < 0) return;
                _follows++;
                if (boss.LouderId == bait) _followsBait++;
            }

            private void Note(in GameplayEvent e, float now)
            {
                switch (e.Type)
                {
                    case GameplayEventType.BossArrived: _came = now; break;
                    case GameplayEventType.BossShorted: _shorts.Add(new object[] { now - _came, _sim.Boss.State.Stage, e.ActorId }); break;
                    case GameplayEventType.BossSpeakerBroken: _speakers.Add(now - _came); break;
                    case GameplayEventType.BossKilled: _dead = now; break;
                    case GameplayEventType.BossWaveWindup: _waveWindups++; break;
                    case GameplayEventType.BossWave: _waves++; _waveHits += e.Amount; break;
                    case GameplayEventType.BossChorus: _choruses++; _called += e.Amount; break;
                    case GameplayEventType.SwitchThrown: _switches++; break;
                    case GameplayEventType.SwitchBurnt: _burnt++; break;
                    case GameplayEventType.SurvivorDamaged:
                        if (_came >= 0f && _dead < 0f && (e.Param == (byte)DamageSource.BossWave || e.ActorId == _sim.Boss.State.Slot)) _bossDamage += e.Amount;
                        break;
                    case GameplayEventType.GuardWhistleStarted:
                        _whistling[e.TargetId] = new object[] { now, -1, _lastWhistle.TryGetValue(e.TargetId, out float last) ? now - last : -1f };
                        _lastWhistle[e.TargetId] = now;
                        Guards.Add(_whistling[e.TargetId]);
                        break;
                    case GameplayEventType.GuardWhistleEnded:
                        if (_whistling.TryGetValue(e.TargetId, out object[] whistle)) whistle[1] = (int)e.Param;
                        break;
                    case GameplayEventType.ZombieKilled:
                    case GameplayEventType.ZombieRemoved:
                        // Killed in the middle of it: nobody heard the end.
                        if (_whistling.TryGetValue(e.TargetId, out object[] cut) && cut[1] is int end && end < 0) cut[1] = 1;
                        _whistling.Remove(e.TargetId);
                        _lastWhistle.Remove(e.TargetId);
                        break;
                    case GameplayEventType.MarkPlaced: Marks[e.ActorId]++; break;
                    case GameplayEventType.LidThrown: Lids[e.ActorId]++; break;
                }
            }

            public object Finish(float now) => _came < 0f ? null : new Map
            {
                ["came"] = _came, ["killed"] = _dead >= 0f ? _dead - _came : -1f, ["seconds"] = (_dead >= 0f ? _dead : now) - _came, ["stage"] = _sim.Boss.State.Stage, ["speakerHealth"] = _sim.Boss.State.SpeakerHealth,
                ["shorts"] = _shorts, ["speakers"] = _speakers, ["followsBait"] = _follows > 0 ? 100f * _followsBait / _follows : -1f, ["withoutBait"] = _longestWithoutBait, ["waves"] = _waves, ["waveWindups"] = _waveWindups, ["waveHits"] = _waveHits,
                ["choruses"] = _choruses, ["called"] = _called, ["switches"] = _switches, ["burnt"] = _burnt, ["damage"] = _bossDamage
            };
        }
#endif

        private static List<string> CardNames(uint owned) =>
            Enum.GetValues(typeof(CardId)).Cast<CardId>().Where(card => card != CardId.None && (owned & 1u << (int)card) != 0u).Select(card => card.ToString()).ToList();
    }
}
#endif
