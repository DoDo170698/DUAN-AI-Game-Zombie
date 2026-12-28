using System;
using System.Collections.Generic;
using GameZombie.Net;
using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>What people talk about.</summary>
    internal sealed partial class BarkDirector
    {
        /// <summary>What no event tells is looked for twice a second, at the same steps on every machine.</summary>
        private const uint LookTicks = 30;
        /// <summary>For occasions without a step all machines agree on: those of the same ten seconds count as one.</summary>
        private const uint CoarseTicks = 600;
        private const float ChestHeight = 1.3f, EyeHeight = 1.6f, FieldOfView = 0.5f, CircleRange = 5f, RadioRange = 10f, AnswerRange = 20f;
        /// <summary>Bullets that pass so near to a mate, and no further away than this.</summary>
        private const float BulletMiss = 0.35f, BulletRange = 12f;
        /// <summary>So much off a lidded speaker between two looks is not one stray bullet.</summary>
        private const int WastedHits = 6;
        /// <summary>So many bullets past somebody without a pause are no accident. It takes at least two looks.</summary>
        private const int ManyBullets = 6;
        private const int InsideToShut = 3;
        /// <summary>The boss answers those who shout that he owes them money: Bảy, Linh and Vinh. Counted from 0.</summary>
        private const int FirstCreditor = 3, DebtTaunt = 2;
        private const int BothBaskets = 3;
        /// <summary>Whom he means in his first LureVoice lines: the father, the doctor, the guard.</summary>
        private static readonly int[] LuredByName = { 0, 2, 3 };

        private enum WardMoment { Start, Horde, Gate, Stand, Won }

        /// <summary>
        /// The last that events have told of somebody, and at which step. It counts as long as the picture is older, which happens
        /// to a guest between two snapshots and when one is lost.
        /// </summary>
        private struct Told
        {
            public LifeState Life;
            public bool Helped;
            /// <summary>Health that is gone, less what he has got back, as far as the picture did not show it yet when it was told.</summary>
            public int Lost;
            public uint LifeAt, HelpAt, LostAt;
        }

        private readonly Told[] _told = new Told[Barks.TeamSize];
        /// <summary>When somebody on the ground calls again; 0 for those who stand.</summary>
        private readonly uint[] _nextCall = new uint[Barks.TeamSize];
        private readonly int[] _loaded = new int[Barks.TeamSize], _passed = new int[Barks.TeamSize];
        private readonly uint[] _met = new uint[16];
        private uint _nextLook, _lastFight, _runFrom, _lastHeard, _nextBossTalk;
        private int _hurt, _short, _empty, _wardTold, _bossStage, _bossHealth;
        /// <summary>One bit for every kind of special zombie somebody has met.</summary>
        private ulong _seen;
        /// <summary>The slot of the living porter, -1 for none, and the baskets it has lost, one bit each. Told by events: every machine hears those in the same order.</summary>
        private int _porter = -1, _baskets;
        private bool _halfTold, _nearTold;

        private uint Coarse => _now / CoarseTicks;
        private float CalmFor => SimTime.ToSeconds(_now - _lastFight);
        private void Fight() => _lastFight = Math.Max(_lastFight, _now);

        private static bool IsCrowded(PacingPhase pacing) => pacing == PacingPhase.Peak || pacing == PacingPhase.Holdout;

        /// <summary>The last stand of this match is the boss, whether or not he has come yet.</summary>
        private static bool HasBoss(IMatchView view) =>
            view.Config.Roguelite.enabled && view.Config.Boss.enabled && view.Level.Circles.Count > 0 && !RunRules.LeadsToSafeRoom(view);

        /// <summary>A match that has just begun, or one that this machine joins late.</summary>
        private void Begin(uint tick, IMatchView view)
        {
            MatchPhase phase = view.Match.Phase;
            _started = true;
            _seed = view.Match.Seed;
            _now = _reached = _lastFight = _lastHeard = tick;
            _nextLook = Next(tick, LookTicks);
            _crowded = IsCrowded(view.Pacing) && phase != MatchPhase.SafeRoom;
            Deal(view.Run.State);
            for (int i = 0; i < view.Specials.Capacity; i++)
            {
                ref readonly SpecialState special = ref view.Specials.Get(i);
                if (special.Kind == SpecialKind.Porter) (_porter, _baskets) = (special.Slot, (special.PartHealth <= 0 ? 1 : 0) | (special.OtherPartHealth <= 0 ? 2 : 0));
            }
            // What the ward has told already is not told again.
            if (tick > SimTime.ToTicks(_config.wardStartSeconds + 2f)) _wardTold = 1 << (int)WardMoment.Start;
            for (int gate = 0; gate < view.GateCount; gate++) if (view.Gate(gate).Mode == GateMode.Open) _wardTold |= 1 << (int)WardMoment.Gate | 1 << (int)WardMoment.Horde;
            if (phase != MatchPhase.Preparing && phase != MatchPhase.Advancing) _wardTold |= 1 << (int)WardMoment.Stand;
        }

        /// <summary>
        /// What is heard once in a run is dealt out to its stages by the seed of the run, so that no machine has to remember
        /// the stages before.
        /// </summary>
        private void Deal(in RunViewState run)
        {
            if (run.StageCount == 0) return;
            for (int line = 0; line < _script.Length; line++)
            {
                Bark bark = _script.BarkOf(line);
                if (!_rules[(int)bark].oncePerRun) continue;
                uint draw = Draw(run.Seed, (uint)line, bark, LineDraw);
                int rank = 0;
                for (int other = 0; other < _script.Length; other++)
                {
                    if (other == line || _script.BarkOf(other) != bark) continue;
                    uint its = Draw(run.Seed, (uint)other, bark, LineDraw);
                    if (its < draw || its == draw && other < line) rank++;
                }
                _spent[line] = rank % run.StageCount != run.Stage;
            }
        }

        // Events ------------------------------------------------------------------------------------------

        public void OnEvent(in GameplayEvent e, IMatchView view)
        {
            if (!Matters(e.Type) || view is RemoteMatchView remote && e.ActorId == remote.AheadId && SelfPrediction.Predicts(e.Type)) return;
            Hear(e, Shared(view, e.Tick));
        }

        private void Hear(in GameplayEvent e, IMatchView view)
        {
            // What is due at this step waits until all the events of the step are told.
            uint key = e.Tick, tick = Math.Min(e.Tick, view.Match.Tick);
            Advance(Math.Max(tick, 1) - 1, view);
            _now = tick;
            Learn(e);
            switch (e.Type)
            {
                // A crossbow and a launcher are loaded after every shot: nobody says so each time.
                case GameplayEventType.ReloadStarted when view.Config.Weapons[e.Param].magazineSize > 1: Ask(Bark.Reload, key, 0.1f, who: e.ActorId); break;
                // Of the gear only a tin of rounds is ammunition. There are no lines for the rest.
                case GameplayEventType.PickupTaken when e.Param != (byte)PickupKind.Gun && (e.Param != (byte)PickupKind.Gear || GearRules.IsRounds((GearKind)e.Amount)):
                    Ask(e.Param == (byte)PickupKind.Medkit ? Bark.FoundMedkit : Bark.FoundAmmo, key, 0.2f, first: e.ActorId, near: e.Position);
                    break;
                case GameplayEventType.HealStarted when e.TargetId != e.ActorId: Ask(Bark.HealingYou, key, 0.2f, who: e.ActorId); break;
                case GameplayEventType.Healed when e.TargetId != e.ActorId: Ask(Bark.Thanks, key, 0.3f, who: e.TargetId, reply: true); break;
                case GameplayEventType.GateActivated: Ask(Bark.GateOpening, key, 1f, first: e.ActorId, near: e.Position); break;
                case GameplayEventType.GateOpened: Tell(WardMoment.Gate, _config.wardGateSeconds, view); break;
                case GameplayEventType.CabinetOpened: Ask(Bark.CabinetOpen, key, 0.4f, first: e.ActorId, near: e.Position); break;
                case GameplayEventType.CardTaken: Ask(Bark.CardPicked, key, 0.5f, who: e.ActorId); break;

                case GameplayEventType.ZombieKilled:
                case GameplayEventType.ZombieAttack:
                case GameplayEventType.HordeStarted:
                case GameplayEventType.SurvivorDamaged:
                case GameplayEventType.PorterSweep:
                case GameplayEventType.GuardAlerted: Fight(); break;
                case GameplayEventType.HordeWarning:
                    Fight();
                    Ask(Bark.HordeComing, key, 0.8f, near: e.Position);
                    // The last one of a stand.
                    if (view.Match.Phase == MatchPhase.Holdout && 2f * view.Match.PhaseTimeLeft <= view.Match.HoldoutSeconds) Ask(Bark.HoldTheLine, key, 3f, near: Middle(view));
                    break;
                case GameplayEventType.PacingChanged:
                    Calm(!IsCrowded((PacingPhase)e.Param), key);
                    if (e.Param == (byte)PacingPhase.BuildUp) Tell(WardMoment.Horde, 8f, view);
                    break;

                // Somebody sees it and shouts, then the one on the ground calls for himself.
                case GameplayEventType.SurvivorDowned:
                    Fight();
                    _nextCall[e.TargetId] = e.Tick + SimTime.ToTicks(_config.helpFirstSeconds);
                    Ask(Bark.Downed, key, 0.15f, not: e.TargetId, near: e.Position);
                    break;
                case GameplayEventType.SurvivorDied: Ask(Bark.MateDied, key, 1f, not: e.TargetId, near: e.Position); break;
                case GameplayEventType.ReviveStarted: Ask(Bark.Reviving, key, 0.3f, who: e.ActorId); break;
                case GameplayEventType.SurvivorRevived:
                    Ask(Bark.Revived, key, 0.2f, who: e.ActorId, reply: true);
                    Ask(Bark.Thanks, key, 1.2f, who: e.TargetId, reply: true);
                    break;

                case GameplayEventType.SpecialRevealed: Meet(Bark.SeeMannequin, key, -1, e.Position); break;
                case GameplayEventType.SpecialPartBroken when e.Param == (byte)SpecialKind.Helmet: Ask(Bark.HelmetOff, key, 0.3f, first: e.ActorId, near: e.Position); break;
                case GameplayEventType.SpecialPartBroken when e.Param == (byte)SpecialKind.Speaker: Ask(Bark.SpeakerBroken, key, 0.3f, first: e.ActorId, near: e.Position); break;

                // Guests are told of these two before their picture gets there, and shout when it does. A dead cable leaves no time for it.
                case GameplayEventType.SpecialWindup when e.Param == (byte)SpecialKind.Cable && e.Param2 == 0:
                    Ask(Bark.CableCharge, key, SimTime.ToSeconds(e.Tick - tick) + 0.05f, first: e.ActorId, near: e.Position);
                    break;
                case GameplayEventType.SpecialWindup when e.Param == (byte)SpecialKind.Porter: Ask(Bark.PorterWindup, key, SimTime.ToSeconds(e.Tick - tick) + 0.05f, near: e.Position); break;
                // The first of the chain speaks for all of them. It goes with the warning, so it needs no pause either.
                case GameplayEventType.ShockArc when e.Param == 0: Ask(Bark.Shocked, key, 0.25f, who: e.ActorId, reply: true); break;
                case GameplayEventType.SurvivorThrown: Ask(Bark.Thrown, key, 0.35f, who: e.ActorId, reply: true); break;
                case GameplayEventType.SpecialSpawned when e.Param == (byte)SpecialKind.Porter: (_porter, _baskets) = (e.TargetId, 0); break;
                case GameplayEventType.SpecialPartBroken when e.Param == (byte)SpecialKind.Porter:
                    if (_porter != e.TargetId) (_porter, _baskets) = (e.TargetId, 0);
                    _baskets |= 1 << e.Param2;
                    Ask(_baskets == BothBaskets ? Bark.BasketsGone : Bark.BasketBroken, key, 0.3f, first: e.ActorId, near: e.Position);
                    break;
                case GameplayEventType.SpecialKilled when e.Param == (byte)SpecialKind.Cable: Ask(Bark.CableDead, key, 0.7f, first: e.ActorId, near: e.Position); break;
                case GameplayEventType.SpecialKilled when e.Param == (byte)SpecialKind.Porter:
                    _porter = -1;
                    Ask(Bark.PorterDead, key, 0.7f, first: e.ActorId, near: e.Position);
                    break;

                case GameplayEventType.StageHoldStarted: Ask(Bark.HoldTheLine, key, 1.5f, near: Middle(view)); break;
                case GameplayEventType.SafeDoorClosed: Calm(true, key); break;
                case GameplayEventType.RouteVoteStarted: Ask(Bark.RouteChoice, key, 2f); break;

                case GameplayEventType.RescueCalled when HasBoss(view):
                    Ask(Bark.RadioAnswer, key, 0.2f, number: 1);
                    Ask(Bark.RadioWait, key, 40f, number: 1);
                    break;
                case GameplayEventType.RescueCalled:
                    Ask(Bark.RadioAnswer, key, 0.2f, number: 0);
                    Ask(Bark.RadioAnswer, key, 4f, number: 1);
                    Ask(Bark.HoldTheLine, key, 9f, near: Middle(view));
                    Ask(Bark.RadioWait, key, 40f, number: 1);
                    break;
                case GameplayEventType.RescueArrived:
                    _runFrom = _now + SimTime.ToTicks(7.5f);
                    Ask(Bark.RadioArrive, key);
                    Ask(Bark.RescueHere, key, 1.5f, near: e.Position);
                    break;
                // Time stands still after this, so it is now or never.
                case GameplayEventType.MatchEnded when e.Param != (byte)MatchResult.StageCleared:
                    _others = default;
                    if (e.Param == (byte)MatchResult.Lost) Ask(Bark.RadioLost, key);
                    else Tell(WardMoment.Won, 0f, view);
                    Advance(tick, view);
                    break;

                // The radio hears his music before anybody sees him.
                case GameplayEventType.BossArrived:
                    Fight();
                    _nextBossTalk = _now + SimTime.ToTicks(20f);
                    Ask(Bark.RadioWait, key, 0.5f, number: 0);
                    Ask(Bark.Greeting, key, 4.6f);
                    Ask(Bark.SeeShowman, key, 9f, near: e.Position);
                    break;
                case GameplayEventType.BossShorted:
                    Ask(Bark.Hurt, key);
                    Ask(Bark.BossShoot, key, 0.5f, near: e.Position);
                    break;
                case GameplayEventType.BossSpeakerBroken when e.Param < BossConfig.Stages:
                    Ask(Bark.SpeakerDown, key);
                    Ask(e.Param == 1 ? Bark.RadioHalf : Bark.RadioNear, key, 10f);
                    break;
                case GameplayEventType.BossChorus:
                    Ask(Bark.Chorus, key);
                    Ask(Bark.HordeComing, key, 4f, near: e.Position);
                    break;
                case GameplayEventType.BossKilled:
                    Ask(Bark.Death, key);
                    // Vinh built the speakers.
                    Ask(Bark.BossDead, key, 3.5f, first: 5, near: e.Position);
                    break;
                case GameplayEventType.WhistleBlown when IsFightingTheBoss(view): Ask(Bark.BossLure, key, 0.7f, first: e.ActorId, near: e.Position); break;
            }
        }

        private void Learn(in GameplayEvent e)
        {
            if (e.TargetId < 0 || e.TargetId >= _told.Length) return;
            ref Told told = ref _told[e.TargetId];
            if (e.Type == GameplayEventType.SurvivorDamaged || e.Type == GameplayEventType.Healed || e.Type == GameplayEventType.SurvivorRevived)
            {
                if (told.LostAt <= _pictured) told.Lost = 0;
                told.Lost += e.Type == GameplayEventType.SurvivorDamaged ? e.Amount : -e.Amount;
                told.LostAt = e.Tick;
            }
            switch (e.Type)
            {
                case GameplayEventType.SurvivorDowned: (told.Life, told.LifeAt, told.Helped, told.HelpAt) = (LifeState.Downed, e.Tick, false, e.Tick); break;
                case GameplayEventType.SurvivorDied: (told.Life, told.LifeAt) = (LifeState.Dead, e.Tick); break;
                case GameplayEventType.SurvivorRevived: (told.Life, told.LifeAt) = (LifeState.Healthy, e.Tick); break;
                case GameplayEventType.ReviveStarted: (told.Helped, told.HelpAt) = (true, e.Tick); break;
                case GameplayEventType.ReviveCancelled: (told.Helped, told.HelpAt) = (false, e.Tick); break;
            }
        }

        private LifeState LifeOf(int id, IMatchView view) => _told[id].LifeAt > _pictured ? _told[id].Life : view.Survivor(id).Life;
        private bool IsHelped(int id, IMatchView view) => _told[id].HelpAt > _pictured ? _told[id].Helped : view.Survivor(id).ReviverId >= 0;
        private int HealthOf(int id, IMatchView view) => view.Survivor(id).Health - (_told[id].LostAt > _pictured ? _told[id].Lost : 0);

        private static bool Matters(GameplayEventType type)
        {
            switch (type)
            {
                case GameplayEventType.ShotFired:
                case GameplayEventType.BulletImpact:
                case GameplayEventType.ZombieHit:
                case GameplayEventType.ZombieSpawned:
                case GameplayEventType.ZombieRemoved:
                case GameplayEventType.SpawnDeferred:
                case GameplayEventType.ZombieAlerted:
                case GameplayEventType.SpecialPartHit:
                // Told before its time.
                case GameplayEventType.BossWaveWindup: return false;
                default: return true;
            }
        }

        private void Calm(bool calm, uint key)
        {
            if (calm && _crowded) Ask(Bark.Relief, key, 1.5f);
            _crowded = !calm;
        }

        private void Meet(Bark bark, uint key, int first, Vector3 place)
        {
            bool again = (_seen >> (int)bark & 1) != 0;
            _seen |= 1UL << (int)bark;
            Ask(bark, key, 0.2f, first: first, near: place, again: again);
        }

        /// <summary>What one line brings about.</summary>
        private void Follow(in Asked asked, int speaker, int line, float seconds, IMatchView view)
        {
            float next = seconds + _config.gapSeconds;
            switch (asked.Bark)
            {
                // Two have something to say about it.
                case Bark.SeeShowman when asked.Not < 0:
                case Bark.BossDead when asked.Not < 0: Ask(asked.Bark, ~asked.Key, next, not: speaker, near: asked.Place); break;
                case Bark.Relief when asked.Not < 0: Ask(Bark.Relief, ~asked.Key, next + 5f, not: speaker); break;
                case Bark.SpeakerDown: Ask(Bark.Rage, asked.Key, next); break;
                case Bark.Rage: Ask(Bark.BossEnraged, asked.Key, next); break;
                case Bark.BossLure when speaker >= FirstCreditor: Ask(Bark.Taunt, asked.Key, next, number: DebtTaunt); break;
            }
            if (speaker >= view.SurvivorCount) return;
            Vector3 place = view.Survivor(speaker).Position;
            int to = _script.AddresseeOf(line);
            bool open = (asked.Bark == Bark.HelpMe || asked.Bark == Bark.HordeComing) && Share(asked.Key, Bark.Answer, OtherDraw) < _config.answerShare;
            if (to >= 0 ? Flat(view.Survivor(to).Position, place) <= AnswerRange : open) Ask(Bark.Answer, asked.Key, next, who: to, not: speaker, near: place, reply: true);
        }

        /// <summary>Whether it is still worth saying. May turn it into something else.</summary>
        private bool Holds(ref Asked asked, IMatchView view)
        {
            // Nobody shouts beside a guard who has noticed nothing, unless he has to.
            if (_hushed && Barks.IsOfTheTeam(asked.Bark) && asked.Priority < BarkConfig.Urgent && asked.Bark != Bark.QuietNow && asked.Bark != Bark.SeeGuard && asked.Bark != Bark.HelpMe) return false;
            if (asked.Priority == 0 && _crowded) return false;
            MatchPhase phase = view.Match.Phase;
            switch (asked.Bark)
            {
                case Bark.HelpMe: return LifeOf(asked.Who, view) == LifeState.Downed && !IsHelped(asked.Who, view);
                // Not when he begins: often that is right after the shot that killed the last one.
                case Bark.Reload: return IsZombieNear(view, view.Survivor(asked.Who).Position, _config.reloadRange);
                case Bark.Downed:
                case Bark.MateDied:
                    int standing = 0, one = -1;
                    for (int id = 0; id < view.SurvivorCount; id++)
                    {
                        if (LifeOf(id, view) != LifeState.Healthy) continue;
                        standing++;
                        one = id;
                    }
                    if (standing == 1 && _now >= _barkRest[(int)Bark.LastAlive]) (asked.Bark, asked.First) = (Bark.LastAlive, one);
                    return standing > 0;
                case Bark.BasketBroken: return _porter >= 0 && _baskets != BothBaskets;
                case Bark.BasketsGone: return _porter >= 0;
                case Bark.SafeRoom: return phase == MatchPhase.SafeRoom || RunRules.DoorIsOpen(view);
                case Bark.CloseTheDoor: return RunRules.DoorIsOpen(view);
                case Bark.RunToIt: return phase == MatchPhase.Boarding;
                case Bark.HoldTheLine:
                case Bark.RadioAnswer:
                case Bark.RadioWait:
                case Bark.RadioHalf:
                case Bark.RadioNear:
                case Bark.AlmostThere: return phase == MatchPhase.Holdout;
                case Bark.Relief: return !_crowded;
                case Bark.Taunt:
                case Bark.Lottery:
                case Bark.LureVoice:
                case Bark.BossLidded:
                case Bark.BossSwitch: return view.Boss.State.Act == BossAct.Roaming || view.Boss.State.Act == BossAct.WaveWindup;
                case Bark.SeeShowman:
                case Bark.BossLure:
                case Bark.BossEnraged:
                case Bark.SpeakerDown:
                case Bark.Chorus:
                case Bark.Rage: return IsFightingTheBoss(view);
                default: return true;
            }
        }

        // The ward ----------------------------------------------------------------------------------------

        /// <summary>It tells its story by places, not by the clock, so somebody who joins late hears the same.</summary>
        private void Tell(WardMoment moment, float delay, IMatchView view)
        {
            if ((_wardTold >> (int)moment & 1) != 0) return;
            _wardTold |= 1 << (int)moment;
            int number = WardLine(moment, view);
            if (number >= 0) Ask(Bark.Announce, (uint)moment, delay, number: number);
        }

        /// <summary>Three lines in every stage, two in the last one and one in the end. A match on its own has the short version.</summary>
        private static int WardLine(WardMoment moment, IMatchView view)
        {
            bool alone = view.Run.State.StageCount == 0, more = RunRules.LeadsToSafeRoom(view), boss = HasBoss(view);
            int first = 3 * view.Run.State.Stage;
            switch (moment)
            {
                case WardMoment.Start: return more ? first : alone ? 0 : 9;
                case WardMoment.Horde: return alone ? 2 : -1;
                case WardMoment.Gate: return more ? first + 1 : alone ? 4 : -1;
                case WardMoment.Stand: return more ? first + 2 : boss ? 10 : alone ? 5 : -1;
                default: return boss ? 11 : -1;
            }
        }

        // Looking around ----------------------------------------------------------------------------------

        private void LookAround(IMatchView view)
        {
            MatchPhase phase = view.Match.Phase;
            if (phase == MatchPhase.Preparing || phase == MatchPhase.Ended) return;
            LookAtSpecials(view);
            LookAtTheTeam(view);
            LookAtTheGuns(view);
            LookAtTheBoss(view);
            if (_now >= SimTime.ToTicks(_config.wardStartSeconds)) Tell(WardMoment.Start, 0f, view);
            if (phase == MatchPhase.Holdout)
            {
                LookAtTheClock(view);
                LookAtTheDoor(view);
            }
            else if (phase == MatchPhase.Boarding && _now >= _runFrom && AnybodyFrom(view, view.Level.RescueZoneCenter, view.Config.Rescue.rescueZoneRadius))
                Ask(Bark.RunToIt, Coarse, near: view.Level.RescueZoneCenter);
            else if (phase == MatchPhase.Advancing) LookAhead(view);

            bool peace = !_crowded && view.Boss.State.Act == BossAct.None && (phase == MatchPhase.Advancing || phase == MatchPhase.SafeRoom);
            if (!peace || _now < _team.End) return;
            if (phase == MatchPhase.Advancing && IsQuietNear(view, out Vector3 crowd)) Ask(Bark.QuietNow, Coarse, near: crowd);
            if (CalmFor >= _config.jokeAfterSeconds && !IsAnybodyDown(view)) Ask(Bark.Joke, Coarse);
        }

        /// <summary>Calls for help go on until somebody comes. The rest is said once, when it begins; a bandage or a box of ammunition ends it.</summary>
        private void LookAtTheTeam(IMatchView view)
        {
            for (int id = 0; id < view.SurvivorCount; id++)
            {
                ref readonly SurvivorState s = ref view.Survivor(id);
                LifeState life = LifeOf(id, view);
                bool stands = life == LifeState.Healthy;
                int health = HealthOf(id, view);
                // The picture may show the fall before its event is told.
                if (life != LifeState.Downed) _nextCall[id] = 0;
                else if (_nextCall[id] == 0) _nextCall[id] = _now + SimTime.ToTicks(_config.helpFirstSeconds);
                else if (_now >= _nextCall[id])
                {
                    Ask(Bark.HelpMe, _nextCall[id], who: id);
                    _nextCall[id] = Math.Max(_nextCall[id], _now - LookTicks) + SimTime.ToTicks(_config.helpEverySeconds);
                }
                if (Starts(ref _hurt, id, stands && health < _config.lowHealth, !stands || health > _config.lowHealth + 10)) Ask(Bark.LowHealth, Coarse, 0.3f, who: id);
                WeaponConfig gun = view.Config.Weapons[(int)s.Primary.Id];
                bool endless = s.Primary.Reserve < 0;
                int left = s.Primary.Magazine + Mathf.Max(0, s.Primary.Reserve);
                float share = endless ? 1f : left / (float)(gun.magazineSize + gun.reserveMax);
                if (Starts(ref _empty, id, stands && !endless && left == 0, left > 0)) Ask(Bark.OutOfAmmo, Coarse, 0.3f, who: id);
                if (Starts(ref _short, id, stands && left > 0 && share < _config.lowAmmoShare, share > _config.lowAmmoShare + 0.1f)) Ask(Bark.LowAmmo, Coarse, 0.3f, who: id);
            }
        }

        private static bool Starts(ref int memory, int id, bool on, bool off)
        {
            bool was = (memory >> id & 1) != 0;
            if (on) memory |= 1 << id;
            else if (off) memory &= ~(1 << id);
            return on && !was;
        }

        /// <summary>
        /// Bullets of mates do no harm, but whoever has many of them fly past him says so. They are counted: one that a machine
        /// has missed in this look is found in the next one.
        /// </summary>
        private void LookAtTheGuns(IMatchView view)
        {
            Span<int> passed = stackalloc int[Barks.TeamSize];
            for (int id = 0; id < view.SurvivorCount; id++)
            {
                ref readonly SurvivorState s = ref view.Survivor(id);
                int loaded = s.Primary.Magazine + s.Pistol.Magazine, fired = Math.Min(_loaded[id] - loaded, ManyBullets - 1);
                _loaded[id] = loaded;
                if (fired <= 0 || LifeOf(id, view) != LifeState.Healthy) continue;
                Vector2 aim = Facing(s);
                for (int other = 0; other < view.SurvivorCount; other++)
                {
                    if (other == id || LifeOf(other, view) != LifeState.Healthy) continue;
                    Vector2 to = Way(s.Position, view.Survivor(other).Position);
                    float along = Vector2.Dot(to, aim);
                    if (along > 0.6f && along < BulletRange && Mathf.Abs(to.x * aim.y - to.y * aim.x) < BulletMiss) passed[other] += fired;
                }
            }
            for (int id = 0; id < view.SurvivorCount; id++)
            {
                int before = _passed[id];
                _passed[id] = passed[id] > 0 ? before + passed[id] : 0;
                if (before < ManyBullets && _passed[id] >= ManyBullets) Ask(Bark.FriendlyFire, Coarse, 0.1f, who: id);
            }
        }

        /// <summary>From above, as exact as in the picture of a guest.</summary>
        private static Vector2 Facing(in SurvivorState s)
        {
            float yaw = Mathf.RoundToInt(Mathf.Repeat(s.Yaw, 360f) / 360f * 65536f) / 65536f * 2f * Mathf.PI;
            return new Vector2(Mathf.Sin(yaw), Mathf.Cos(yaw));
        }

        private void LookAtSpecials(IMatchView view)
        {
            _hushed = false;
            ISpecialView specials = view.Specials;
            for (int i = 0; i < specials.Capacity && i < _met.Length; i++)
            {
                ref readonly SpecialState special = ref specials.Get(i);
                if (special.Kind == SpecialKind.None) continue;
                Vector3 place = view.Zombies.Get(special.Slot).Position;
                Bark bark = CallFor(special);
                if (bark == Bark.SeeGuard && AnybodyWithin(view, place, _config.hushRange)) _hushed = true;
                uint who = (uint)special.Slot << 16 | special.Generation;
                if (_met[i] == who || bark == Bark.None) continue;
                int seer = SeerOf(view, place + Vector3.up * ChestHeight);
                if (seer < 0) continue;
                _met[i] = who;
                Meet(bark, who, seer, place);
            }
        }

        /// <summary>None: it is no danger any more, or nobody can tell what it is.</summary>
        private static Bark CallFor(in SpecialState special)
        {
            if (special.Phase == SpecialPhase.Broken || special.Phase == SpecialPhase.Dying) return Bark.None;
            switch (special.Kind)
            {
                case SpecialKind.Helmet: return Bark.SeeHelmet;
                case SpecialKind.Speaker: return Bark.SeeSpeaker;
                case SpecialKind.Guard when special.Phase == SpecialPhase.Patrol: return Bark.SeeGuard;
                case SpecialKind.Cable: return Bark.SeeCable;
                case SpecialKind.Porter: return Bark.SeePorter;
                default: return Bark.None;
            }
        }

        /// <summary>The nearest one who has it before his eyes, -1 for nobody.</summary>
        private int SeerOf(IMatchView view, Vector3 at)
        {
            int seer = -1;
            float nearest = _config.seeRange;
            for (int id = 0; id < view.SurvivorCount; id++)
            {
                ref readonly SurvivorState s = ref view.Survivor(id);
                Vector2 to = Way(s.Position, at);
                float far = to.magnitude;
                if (far > nearest || LifeOf(id, view) != LifeState.Healthy || Vector2.Dot(to, Facing(s)) < FieldOfView * far || Sees != null && !Sees(s.Position + Vector3.up * EyeHeight, at)) continue;
                (seer, nearest) = (id, far);
            }
            return seer;
        }

        private void LookAtTheClock(IMatchView view)
        {
            ref readonly MatchState match = ref view.Match;
            // The clock of the boss fight stands at zero.
            if (match.HoldoutSeconds <= 0f || match.PhaseTimeLeft <= 0f || HasBoss(view)) return;
            if (match.PhaseTimeLeft <= 15f) Ask(Bark.AlmostThere, 0, near: Middle(view));
            if (RunRules.LeadsToSafeRoom(view)) return;
            if (Once(ref _halfTold, 2f * match.PhaseTimeLeft <= match.HoldoutSeconds)) Ask(Bark.RadioHalf, 0);
            if (Once(ref _nearTold, match.PhaseTimeLeft <= 20f)) Ask(Bark.RadioNear, 0);
        }

        private static bool Once(ref bool told, bool now)
        {
            bool first = now && !told;
            told |= now;
            return first;
        }

        private void LookAtTheDoor(IMatchView view)
        {
            if (!RunRules.DoorIsOpen(view)) return;
            StageExit exit = view.Level.Exit;
            int inside = 0, first = -1;
            for (int id = 0; id < view.SurvivorCount; id++)
            {
                if (LifeOf(id, view) != LifeState.Healthy || !exit.Room.Contains(view.Survivor(id).Position)) continue;
                if (inside++ == 0) first = id;
            }
            if (inside > 0) Ask(Bark.SafeRoom, 0, 0.3f, first: first, near: exit.Door);
            if (inside >= InsideToShut) Ask(Bark.CloseTheDoor, Coarse, 1.5f, near: exit.Door);
        }

        /// <summary>Whoever leads the way comes near the place of the stand.</summary>
        private void LookAhead(IMatchView view)
        {
            bool more = RunRules.LeadsToSafeRoom(view);
            Vector3 stand = more ? view.Level.Exit.Breaker : view.Level.RadioPosition;
            if (AnybodyWithin(view, stand, more ? _config.wardBreakerRange : _config.wardRadioRange)) Tell(WardMoment.Stand, 0f, view);
            if (!more && AnybodyWithin(view, stand, RadioRange)) Ask(Bark.RadioFound, 0, 0.3f, near: stand);
        }

        /// <summary>A guard on his round, or many zombies that notice nobody, near somebody of the team.</summary>
        private bool IsQuietNear(IMatchView view, out Vector3 crowd)
        {
            crowd = Middle(view);
            if (_hushed) return true;
            if (CalmFor < _config.quietAfterSeconds) return false;
            int idle = 0;
            Vector3 sum = Vector3.zero;
            IZombieHordeView zombies = view.Zombies;
            for (int slot = 0; slot < zombies.Capacity; slot++)
            {
                ref readonly ZombieState zombie = ref zombies.Get(slot);
                if (zombie.Mode == ZombieMode.Inactive || !AnybodyWithin(view, zombie.Position, _config.quietRange)) continue;
                // One that has noticed something is a reason to shoot, not to whisper.
                if (zombie.Mode >= ZombieMode.Investigate) return false;
                sum += zombie.Position;
                idle++;
            }
            if (idle < _config.quietCrowd) return false;
            crowd = sum / idle;
            return true;
        }

        private static bool IsZombieNear(IMatchView view, Vector3 place, float range)
        {
            IZombieHordeView zombies = view.Zombies;
            for (int slot = 0; slot < zombies.Capacity; slot++)
                if (zombies.Get(slot).Mode != ZombieMode.Inactive && Flat(zombies.Get(slot).Position, place) <= range) return true;
            return false;
        }

        private bool AnybodyWithin(IMatchView view, Vector3 place, float radius)
        {
            for (int id = 0; id < view.SurvivorCount; id++)
                if (LifeOf(id, view) == LifeState.Healthy && Flat(view.Survivor(id).Position, place) <= radius) return true;
            return false;
        }

        private bool AnybodyFrom(IMatchView view, Vector3 place, float radius)
        {
            for (int id = 0; id < view.SurvivorCount; id++)
                if (LifeOf(id, view) == LifeState.Healthy && Flat(view.Survivor(id).Position, place) > radius) return true;
            return false;
        }

        private bool IsAnybodyDown(IMatchView view)
        {
            for (int id = 0; id < view.SurvivorCount; id++) if (LifeOf(id, view) == LifeState.Downed) return true;
            return false;
        }

        /// <summary>Of those who stand.</summary>
        private Vector3 Middle(IMatchView view)
        {
            Vector3 sum = Vector3.zero;
            int count = 0;
            for (int id = 0; id < view.SurvivorCount; id++)
            {
                if (LifeOf(id, view) != LifeState.Healthy) continue;
                sum += view.Survivor(id).Position;
                count++;
            }
            return count == 0 ? sum : sum / count;
        }

        // The boss ----------------------------------------------------------------------------------------

        private static bool IsFightingTheBoss(IMatchView view) => view.Boss.State.Act != BossAct.None && view.Boss.State.Act != BossAct.Dying;

        private void LookAtTheBoss(IMatchView view)
        {
            if (!IsFightingTheBoss(view)) return;
            Fight();
            ref readonly BossState boss = ref view.Boss.State;
            Vector3 place = view.Zombies.Get(boss.Slot).Position;
            int lost = boss.Stage == _bossStage ? _bossHealth - boss.SpeakerHealth : 0;
            (_bossStage, _bossHealth) = (boss.Stage, boss.SpeakerHealth);
            if (boss.LouderId >= 0) _lastHeard = _now;
            if (boss.Act != BossAct.Roaming && boss.Act != BossAct.WaveWindup) return;
            if (lost >= WastedHits) Ask(Bark.BossLidded, Coarse, near: place);
            for (int i = 0; i < view.Boss.CircleCount && i < view.Level.Circles.Count; i++)
                if (view.Boss.Circle(i).Mode == CircleMode.Ready && Flat(view.Level.Circles[i].Center, place) <= CircleRange) Ask(Bark.BossSwitch, Coarse, near: view.Level.Circles[i].SwitchPosition);
            // He leaves time for the others between two of his lines.
            if (_now < Math.Max(_nextBossTalk, _others.End + SimTime.ToTicks(4f))) return;
            if (boss.LouderId < 0 && _now >= _lastHeard + SimTime.ToTicks(5f)) Ask(Bark.LureVoice, Coarse);
            if (boss.LouderId >= 0) Ask(Bark.Taunt, Coarse);
            Ask(Bark.Lottery, Coarse);
        }
    }
}
