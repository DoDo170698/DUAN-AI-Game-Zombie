using System;
using System.Collections.Generic;
using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>What a moment is about. The words are in UiText.MomentLine.</summary>
    internal enum MomentKind : byte { BossDown, Revives, HordeFrozen, KillsWhileDown, DrawnOff, LastThroughDoor, LastOnBus, Swept }

    /// <summary>Something in a run that somebody will want to tell, or look for in his recording.</summary>
    internal readonly struct Moment
    {
        public readonly MomentKind Kind;
        /// <summary>Who did it and to whom it happened; -1 for the whole team and for nobody.</summary>
        public readonly int Who, Whom;
        /// <summary>People or zombies.</summary>
        public readonly int Count;
        /// <summary>How long it took, or how much was left.</summary>
        public readonly int Seconds;
        /// <summary>Seconds since the run began.</summary>
        public readonly int At;
        /// <summary>0 for the first.</summary>
        public readonly byte Stage;
        /// <summary>What it is worth beside the others.</summary>
        public readonly float Weight;

        public Moment(MomentKind kind, int who, int whom, int count, int seconds, int at, byte stage, float weight) =>
            (Kind, Who, Whom, Count, Seconds, At, Stage, Weight) = (kind, who, whom, count, seconds, at, stage, weight);
    }

    /// <summary>
    /// Finds the moments of a run worth telling in what every machine sees of it (04-game-design.md section 7). It lives as long as
    /// the run, for the results come after its last stage. Nothing of it goes into a file.
    /// </summary>
    internal sealed class MomentLog
    {
        public const int Most = 3;
        /// <summary>One revive and the next one still belong together after this long.</summary>
        private const float ReviveGap = 20f;
        /// <summary>Those who hear a shout turn round within this time, and only those this near were at the one on the ground.</summary>
        private const float DrawSeconds = 1.5f, DrawnFrom = 8f;
        /// <summary>Last through a door: this close to its shutting, this long after the others, and with some of them behind him.</summary>
        private const float DoorSeconds = 5f, BehindSeconds = 4f, ChaseRange = 12f;
        private const int FewestRevives = 2, FewestFrozen = 8, FewestKills = 3, FewestDrawn = 6, FewestChasing = 3, FewestSwept = 3;

        private struct Streak { public int Count, Whom; public uint First, Last; }

        /// <summary>The best of each kind in each stage.</summary>
        private readonly List<Moment> _kept = new List<Moment>();
        private Streak[] _revives, _kills, _draws;
        private bool[] _down;
        private IMatchView _view;
        private ulong _seed;
        private byte _stage;
        private double _before;
        /// <summary>The only one still outside, or who was that before he came in; -1 while there are more.</summary>
        private int _last = -1;
        private uint _aloneSince, _cameIn;
        private bool _chased;

        /// <summary>A match begins. What is left of another run, or of an earlier try at this stage, is forgotten.</summary>
        /// <param name="before">How long the stages behind the team have taken; below zero when this machine does not know.</param>
        public void Begin(IMatchView view, RunStage stage, double before)
        {
            if (stage.Exists && stage.Stage > 0 && stage.Seed == _seed) _kept.RemoveAll(moment => moment.Stage >= stage.Stage);
            else _kept.Clear();
            (_view, _seed, _stage, _before) = (view, stage.Seed, stage.Stage, Math.Max(0d, before));
            int team = view.SurvivorCount;
            (_revives, _kills, _draws, _down) = (new Streak[team], new Streak[team], new Streak[team], new bool[team]);
            // Somebody may come into a match that is on.
            for (int id = 0; id < team; id++) _down[id] = view.Survivor(id).Life == LifeState.Downed;
            _last = -1;
        }

        /// <summary>The match is gone. What it was worth stays.</summary>
        public void End() => _view = null;

        private bool IsSurvivor(int id) => id >= 0 && id < _down.Length;
        private static float FlatSquare(Vector3 way) => way.x * way.x + way.z * way.z;

        public void OnEvent(in GameplayEvent e)
        {
            if (_view == null) return;
            switch (e.Type)
            {
                case GameplayEventType.SurvivorDowned when IsSurvivor(e.TargetId):
                    _down[e.TargetId] = true;
                    _kills[e.TargetId] = default;
                    break;
                case GameplayEventType.SurvivorDied when IsSurvivor(e.TargetId): _down[e.TargetId] = false; break;
                case GameplayEventType.SurvivorRevived when IsSurvivor(e.TargetId):
                    _down[e.TargetId] = false;
                    if (IsSurvivor(e.ActorId) && e.ActorId != e.TargetId) Revived(e);
                    break;
                // Only shots and blows of a survivor have a distance.
                case GameplayEventType.ZombieKilled when e.Value > 0f && IsSurvivor(e.ActorId) && _down[e.ActorId]: Killed(e); break;
                case GameplayEventType.ZombieAlerted when e.Param == (byte)NoiseKind.Voice && IsSurvivor(e.ActorId) && !_down[e.ActorId]: Drawn(e); break;
                case GameplayEventType.LureStarted when IsSurvivor(e.ActorId) && !_down[e.ActorId]: Lured(e); break;
                case GameplayEventType.SpecialPartBroken when e.Param == (byte)SpecialKind.Speaker:
                    int frozen = CountNear(e.Position, _view.Config.Specials.burstRadius, e.TargetId);
                    if (frozen >= FewestFrozen) Keep(MomentKind.HordeFrozen, e.ActorId, -1, frozen, 0, e.Tick, 20f + 2f * Mathf.Min(frozen, 25));
                    break;
                case GameplayEventType.PorterSweep when e.Amount >= FewestSwept: Keep(MomentKind.Swept, -1, -1, e.Amount, 0, e.Tick, 30f + 12f * e.Amount); break;
                case GameplayEventType.BossKilled: Keep(MomentKind.BossDown, e.ActorId, -1, 1, 0, e.Tick, 100f); break;
                case GameplayEventType.SafeDoorClosed: Closed(MomentKind.LastThroughDoor, e.Tick); break;
                case GameplayEventType.ZoneClosed: Closed(MomentKind.LastOnBus, e.Tick); break;
            }
        }

        private void Revived(in GameplayEvent e)
        {
            ref Streak streak = ref _revives[e.ActorId];
            if (streak.Count == 0 || Between(streak.Last, e.Tick) > ReviveGap) streak = new Streak { First = e.Tick };
            streak.Count++;
            streak.Last = e.Tick;
            if (streak.Count >= FewestRevives) Keep(MomentKind.Revives, e.ActorId, e.TargetId, streak.Count, Seconds(streak.First, e.Tick), streak.First, 30f + 15f * streak.Count);
        }

        private void Killed(in GameplayEvent e)
        {
            ref Streak streak = ref _kills[e.ActorId];
            if (streak.Count++ == 0) streak.First = e.Tick;
            if (streak.Count >= FewestKills) Keep(MomentKind.KillsWhileDown, e.ActorId, -1, streak.Count, Seconds(streak.First, e.Tick), streak.First, 20f + 8f * Mathf.Min(streak.Count, 9));
        }

        /// <summary>A voice or a whistle has turned one of them round, who was beside somebody on the ground.</summary>
        private void Drawn(in GameplayEvent e)
        {
            int whom = -1;
            float nearest = DrawnFrom * DrawnFrom;
            for (int id = 0; id < _down.Length; id++)
            {
                if (!_down[id]) continue;
                float distance = FlatSquare(_view.Survivor(id).Position - e.Position);
                if (distance > nearest) continue;
                (whom, nearest) = (id, distance);
            }
            if (whom < 0) return;
            ref Streak streak = ref _draws[e.ActorId];
            if (streak.Count == 0 || Between(streak.First, e.Tick) > DrawSeconds) streak = new Streak { First = e.Tick, Whom = whom };
            KeepDrawn(e.ActorId, streak.Whom, ++streak.Count, streak.First);
        }

        /// <summary>The card that turns all of them round at once, also those who have been at him already.</summary>
        private void Lured(in GameplayEvent e)
        {
            for (int id = 0; id < _down.Length; id++)
                if (_down[id]) KeepDrawn(e.ActorId, id, Mathf.Min(e.Amount, CountNear(_view.Survivor(id).Position, DrawnFrom, -1, e.Position, _view.Config.Cards.lureRadius)), e.Tick);
        }

        private void KeepDrawn(int who, int whom, int count, uint tick)
        {
            if (count >= FewestDrawn) Keep(MomentKind.DrawnOff, who, whom, count, 0, tick, 25f + 4f * Mathf.Min(count, 15));
        }

        /// <summary>Once in every frame: who comes last to an open door, or to the bus.</summary>
        public void Watch()
        {
            if (_view == null) return;
            bool door = RunRules.DoorIsOpen(_view), bus = _view.Match.Phase == MatchPhase.Boarding;
            // On a guest the match may be further than the event that tells of the door.
            if (!door && !bus) return;
            int count = 0, only = -1;
            for (int id = 0; id < _view.SurvivorCount; id++)
            {
                ref readonly SurvivorState s = ref _view.Survivor(id);
                if (s.Life != LifeState.Healthy || (door ? _view.Level.Exit.Room.Contains(s.Position) : RescueZone.Contains(_view, s.Position))) continue;
                count++;
                only = id;
            }
            if (count > 1) _last = -1;
            else if (count == 1)
            {
                if (only != _last) (_last, _aloneSince) = (only, _view.Match.Tick);
                _cameIn = 0u;
            }
            else if (_last >= 0 && _cameIn == 0u)
            {
                _cameIn = _view.Match.Tick;
                _chased = CountNear(_view.Survivor(_last).Position, ChaseRange, -1) >= FewestChasing;
            }
        }

        private void Closed(MomentKind kind, uint tick)
        {
            if (_last < 0 || _cameIn == 0u || !_chased) return;
            float behind = Between(_aloneSince, _cameIn);
            if (Between(_cameIn, tick) <= DoorSeconds && behind >= BehindSeconds) Keep(kind, _last, -1, 1, Seconds(_cameIn, tick), _cameIn, 35f + Mathf.Min(behind, 20f));
            _last = -1;
        }

        /// <summary>Seconds. A guest may hear of two things in the wrong order.</summary>
        private static float Between(uint first, uint then) => then > first ? SimTime.ToSeconds(then - first) : 0f;
        private static int Seconds(uint first, uint then) => Mathf.Max(1, Mathf.CeilToInt(Between(first, then)));

        /// <summary>Those within the range of a place, and within reach of another one if there is one.</summary>
        private int CountNear(Vector3 place, float range, int without, Vector3 from = default, float reach = float.PositiveInfinity)
        {
            int count = 0;
            IZombieHordeView zombies = _view.Zombies;
            for (int slot = 0; slot < zombies.Capacity; slot++)
            {
                ref readonly ZombieState zombie = ref zombies.Get(slot);
                if (slot == without || zombie.Mode == ZombieMode.Inactive) continue;
                if (FlatSquare(zombie.Position - place) <= range * range && FlatSquare(zombie.Position - from) <= reach * reach) count++;
            }
            return count;
        }

        private void Keep(MomentKind kind, int who, int whom, int count, int seconds, uint tick, float weight)
        {
            var moment = new Moment(kind, who, whom, count, seconds, (int)(_before + SimTime.ToSeconds(tick)), _stage, weight);
            for (int i = 0; i < _kept.Count; i++)
            {
                if (_kept[i].Kind != kind || _kept[i].Stage != _stage) continue;
                if (weight > _kept[i].Weight) _kept[i] = moment;
                return;
            }
            _kept.Add(moment);
        }

        /// <summary>At most three, each about something else, in the order they happened.</summary>
        public List<Moment> Best()
        {
            var best = new List<Moment>();
            foreach (Moment moment in _kept)
            {
                int same = best.FindIndex(other => other.Kind == moment.Kind);
                if (same < 0) best.Add(moment);
                else if (moment.Weight > best[same].Weight) best[same] = moment;
            }
            best.Sort((a, b) => a.Weight != b.Weight ? b.Weight.CompareTo(a.Weight) : a.Kind.CompareTo(b.Kind));
            if (best.Count > Most) best.RemoveRange(Most, best.Count - Most);
            best.Sort((a, b) => a.Stage != b.Stage ? a.Stage.CompareTo(b.Stage) : a.At != b.At ? a.At.CompareTo(b.At) : a.Kind.CompareTo(b.Kind));
            return best;
        }

        /// <summary>For pictures and tests.</summary>
        internal void Show(params Moment[] moments)
        {
            _kept.Clear();
            _kept.AddRange(moments);
        }
    }
}
