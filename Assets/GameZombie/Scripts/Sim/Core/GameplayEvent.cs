using System.Collections.Generic;
using UnityEngine;

namespace GameZombie.Sim
{
    public enum GameplayEventType : byte
    {
        ShotFired, BulletImpact, DryFire, ReloadStarted, ReloadFinished, WeaponSwitched, Shoved,
        ZombieSpawned, ZombieHit, ZombieKilled, ZombieRemoved, ZombieAlerted, ZombieAttack,
        SurvivorDamaged, SurvivorDowned, SurvivorDied, ReviveStarted, ReviveCancelled, SurvivorRevived,
        PickupTaken, HealStarted, HealCancelled, Healed, BrainChanged, BotWarped, CommandRejected,
        MatchStarted, PacingChanged, HordeWarning, HordeStarted, SpawnDeferred, GateActivated, GateOpened,
        RescueCalled, RescueArrived, ZoneClosed, MatchEnded,
        // Roguelite. New types go to the end: the number travels in packets and logs.
        CabinetOpened, CardTurnGranted, CardTaken, TeamCardTaken, WhistleBlown, LureStarted, HitBlocked,
        SpecialSpawned, SpecialRevealed, SpecialPartHit, SpecialPartBroken, SpecialWindup, SpecialKilled,
        // The boss, the guard, marks and the lid.
        BossArrived, BossWaveWindup, BossWave, BossChorus, BossShorted, BossSpeakerBroken, BossKilled, SwitchThrown, SwitchBurnt,
        GuardAlerted, GuardWhistleStarted, GuardWhistleEnded, MarkPlaced, LidThrown, LidRang,
        // A run of several stages.
        StageHoldStarted, SafeDoorOpened, SafeDoorClosed, RouteVoteStarted, RouteChosen, SurvivorReturned, BodyTaken, StageEnded,
        // Team cards D4, D6 and D7.
        BellRung, HornStarted, StashTaken,
        // The cable and the porter.
        ShockArc, ShockBurst, PorterSweep, SurvivorThrown,
        // The wheel of words.
        QuickWordSaid,
        // Things that are thrown, shells and fire.
        GearThrown, GearLanded, Exploded, ZombieBurning,
        // The loudspeakers of the karaoke.
        KaraokeStarted
    }

    /// <summary>
    /// Blittable; unused fields keep their default. Details beyond the architecture document:
    /// BulletImpact: Position = end of the pellet, Direction = zero when it did not end on the world, Amount = pellet index.
    /// CommandRejected: Param = RejectReason, Param2 = InteractKind, TargetId = requested target.
    /// ShotFired and BulletImpact: Param2 = RoundKind; of a shot with a silencer it is <see cref="SilencedShot"/> more.
    /// Weapon events: Param = WeaponId. Shoved: Amount = zombies hit. BrainChanged: Param = 1 for a human brain.
    /// SurvivorDamaged on a downed survivor: Amount = 0, Value = bleed-out seconds lost.
    /// ZombieAlerted: once in the life of a zombie. With Param = NoiseKind.Voice the voice of ActorId drew it away from
    /// what it was doing; that is told every time.
    /// CabinetOpened: TargetId = cabinet. CardTurnGranted: Param = turns added, ActorId = -1 for the team. CardTaken and
    /// TeamCardTaken: Param = CardId. LureStarted: Value = seconds, Amount = zombies drawn.
    /// HitBlocked: ActorId = the one who was covered, TargetId = zombie, Amount = damage that did not happen. With Param = 1 a
    /// teammate, Param2, took it instead (C09).
    /// Special...: TargetId = zombie slot, Param = SpecialKind. SpecialWindup: ActorId = victim, Value = seconds of warning.
    /// SpecialKilled: Param2 = 1 when it was countered the right way. SpecialPartBroken: Direction = where the part flies.
    /// Of a porter SpecialPartHit and SpecialPartBroken have Param2 = 0 for the basket in front and 1 for the one behind.
    /// SpecialWindup of a cable: Param2 = 1 for the last discharge, when it is dead already; Position = where it stands.
    /// ShockArc: ActorId = who gets the shock, TargetId = zombie slot, Position = start of the arc, Direction = from there to its end
    /// (not of length one), Amount = damage, Param = link of the chain, 0 for the one that starts at the zombie.
    /// ShockBurst: TargetId = zombie slot, Position = centre, Value = radius. PorterSweep: the same, Amount = survivors hit.
    /// SurvivorThrown: ActorId = who flies, TargetId = zombie slot, Direction = where to, Value = metres.
    /// BossWaveWindup and BossWave: Direction = middle of the fan; Value = seconds of warning, Amount = survivors hit.
    /// BossChorus: Amount = zombies called, Value = seconds to the next one. BossShorted, BossSpeakerBroken, BossKilled:
    /// ActorId = who threw the switch or shot, Param = stage 1 to 3; Shorted: Value = seconds.
    /// SwitchThrown and SwitchBurnt: TargetId = circle, Value = seconds of power.
    /// Guard...: TargetId = zombie slot. WhistleStarted: Value = seconds. WhistleEnded: Param = 1 when interrupted, Amount = zombies called.
    /// MarkPlaced: TargetId = zombie slot or -1, Param = MarkKind, Param2 = 1 when called out.
    /// LidThrown and LidRang: Direction = from the hand to where it lands, Value = seconds in the air.
    /// BellRung, once for every side they come from: Position = there, Amount = zombies of all sides, Param = number of the side,
    /// Param2 = how many sides, Value = seconds until they come out. HornStarted: Value = seconds. StashTaken: TargetId = pickup, Amount = zombies called.
    /// QuickWordSaid: Param = QuickWord, Value = how far zombies hear it.
    /// PickupTaken of gear: Amount = GearKind. GearThrown and GearLanded: Param = GearKind. Thrown: Direction = from the hand to
    /// where it lands, Value = seconds in the air. Landed: Value = how long it burns, cracks or ticks from now on.
    /// Exploded: ActorId = whose it was, Param = GearKind, None for the shell of a launcher, Value = radius, Amount = zombies hit.
    /// ZombieBurning: TargetId = zombie slot, Value = seconds.
    /// KaraokeStarted: TargetId = loudspeaker, Position = it, Value = seconds.
    /// </summary>
    public struct GameplayEvent
    {
        public GameplayEventType Type; public uint Tick;
        public int ActorId, TargetId;
        public Vector3 Position, Direction; public int Amount; public byte Param, Param2; public float Value;

        public const byte SilencedShot = 8;
        public readonly RoundKind Rounds => (RoundKind)(Param2 & 3);
        public readonly bool Silenced => (Param2 & SilencedShot) != 0;
    }

    /// <summary>Collects events and publishes them once per finished tick. Events raised between ticks go out with the next one.</summary>
    internal sealed class EventBuffer
    {
        private List<GameplayEvent> _pending = new List<GameplayEvent>(256);
        private List<GameplayEvent> _published = new List<GameplayEvent>(256);

        /// <summary>Events of the last finished tick. The list is reused by the following tick.</summary>
        public List<GameplayEvent> Published => _published;

        public void Emit(in GameplayEvent gameplayEvent) => _pending.Add(gameplayEvent);

        public void Publish(uint tick)
        {
            for (int i = 0; i < _pending.Count; i++)
            {
                GameplayEvent e = _pending[i];
                e.Tick = tick;
                _pending[i] = e;
            }
            (_pending, _published) = (_published, _pending);
            _pending.Clear();
        }
    }
}
