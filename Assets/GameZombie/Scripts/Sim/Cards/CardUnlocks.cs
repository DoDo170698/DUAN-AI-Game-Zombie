using System;
using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>What a player does again and again until a card is his. Each kind is one number in his profile.</summary>
    public enum ChallengeKind : byte { Helmets, Speakers, Headshots, CloseKills, Gates, Specials, Finds, Stands, Revives, HurtKills, DownedKills, WatchSeconds }

    /// <summary>A card that does not come up before its challenge is met.</summary>
    [Serializable]
    public sealed class CardUnlock
    {
        [field: SerializeField] public CardId card { get; internal set; }
        [field: SerializeField] public ChallengeKind challenge { get; internal set; }
        /// <summary>In all matches of the player together.</summary>
        [field: SerializeField] public int count { get; internal set; } = 1;
    }

    /// <summary>What a player has done himself, in all his matches together or in one of them.</summary>
    public struct ChallengeProgress
    {
        public int Helmets, Speakers, Headshots, CloseKills, Gates, Specials, Finds, Stands, Revives, HurtKills, DownedKills, WatchSeconds;

        public int Of(ChallengeKind kind)
        {
            switch (kind)
            {
                case ChallengeKind.Helmets: return Helmets;
                case ChallengeKind.Speakers: return Speakers;
                case ChallengeKind.Headshots: return Headshots;
                case ChallengeKind.Gates: return Gates;
                case ChallengeKind.Specials: return Specials;
                case ChallengeKind.Finds: return Finds;
                case ChallengeKind.Stands: return Stands;
                case ChallengeKind.Revives: return Revives;
                case ChallengeKind.HurtKills: return HurtKills;
                case ChallengeKind.DownedKills: return DownedKills;
                case ChallengeKind.WatchSeconds: return WatchSeconds;
                default: return CloseKills;
            }
        }

        public bool IsNothing => (Helmets | Speakers | Headshots | CloseKills | Gates | Specials | Finds | Stands | Revives | HurtKills | DownedKills | WatchSeconds) == 0;

        public static ChallengeProgress operator +(in ChallengeProgress a, in ChallengeProgress b) => new ChallengeProgress
        {
            Helmets = Sum(a.Helmets, b.Helmets), Speakers = Sum(a.Speakers, b.Speakers), Headshots = Sum(a.Headshots, b.Headshots),
            CloseKills = Sum(a.CloseKills, b.CloseKills),
            Gates = Sum(a.Gates, b.Gates), Specials = Sum(a.Specials, b.Specials), Finds = Sum(a.Finds, b.Finds), Stands = Sum(a.Stands, b.Stands),
            Revives = Sum(a.Revives, b.Revives), HurtKills = Sum(a.HurtKills, b.HurtKills), DownedKills = Sum(a.DownedKills, b.DownedKills), WatchSeconds = Sum(a.WatchSeconds, b.WatchSeconds)
        };

        private static int Sum(int a, int b) => (int)Math.Min(int.MaxValue, (long)a + b);
    }

    /// <summary>Which cards somebody has (07-ly-do-quay-lai.md, section 3).</summary>
    public static class CardUnlocks
    {
        /// <summary>One bit per card that may come in his offers, as <see cref="RunVariant.CardPool"/> wants it.</summary>
        public static uint PoolOf(CardConfig config, in ChallengeProgress done)
        {
            uint pool = 0u;
            foreach (CardDef card in config.cards) if (card.enabled && IsOpen(card.id, config, done)) pool |= CardOffers.Bit(card.id);
            return pool;
        }

        public static bool IsOpen(CardId card, CardConfig config, in ChallengeProgress done)
        {
            CardUnlock unlock = Of(card, config);
            return unlock == null || done.Of(unlock.challenge) >= unlock.count;
        }

        /// <summary>Null for a card everybody has from the start.</summary>
        public static CardUnlock Of(CardId card, CardConfig config)
        {
            foreach (CardUnlock unlock in config.unlocks) if (unlock.card == card) return unlock;
            return null;
        }
    }

    /// <summary>
    /// Counts what one player does in a match, not what a bot does in the same body before him, after him or while he is away:
    /// only what is added while he has it is his.
    /// </summary>
    public sealed class ChallengeCounter
    {
        private const int Nobody = -1;

        private readonly IMatchView _view;
        private uint _since;
        private SurvivorStats _before;
        private ChallengeProgress _done;

        /// <param name="body">The survivor the player begins with.</param>
        public ChallengeCounter(IMatchView view, int body)
        {
            _view = view ?? throw new ArgumentNullException(nameof(view));
            Follow(body, view.Match.Tick);
        }

        /// <summary>The survivor the player has now, -1 while he has none.</summary>
        public int Body { get; private set; }

        /// <summary>After every event of the match.</summary>
        /// <param name="seat">The survivor the player had at the start. Events name him by it when he changes bodies.</param>
        public void OnEvent(in GameplayEvent e, int seat)
        {
            if (ChangesHands(e, seat, out int body)) Follow(body, e.Tick);
            // In the step in which he took it the bot was still at work. A blow that is not his has no distance.
            else if (Collect() && e.Tick > _since) Count(e);
        }

        private void Count(in GameplayEvent e)
        {
            // Whoever is still on his feet when a stand is over has held it.
            if (e.Type == GameplayEventType.SafeDoorOpened || e.Type == GameplayEventType.RescueArrived)
            {
                if (_view.Survivor(Body).Life == LifeState.Healthy) _done.Stands++;
                return;
            }
            // "With your team": whoever throws the switch, all of them face what comes.
            if (e.Type == GameplayEventType.GateActivated || e.Type == GameplayEventType.StageHoldStarted)
            {
                _done.Gates++;
                return;
            }
            if (e.ActorId != Body) return;
            switch (e.Type)
            {
                case GameplayEventType.ZombieKilled:
                    if (e.Value > 0f && e.Value < _view.Config.Cards.closeKillRange) _done.CloseKills++;
                    if (_view.Survivor(Body).Life == LifeState.Healthy && _view.Survivor(Body).Health < _view.Config.Cards.hotBloodHealth) _done.HurtKills++;
                    break;
                case GameplayEventType.SpecialKilled: _done.Specials++; break;
                case GameplayEventType.PickupTaken: _done.Finds++; break;
            }
        }

        /// <summary>He has another survivor from now on, or somebody else has his.</summary>
        private bool ChangesHands(in GameplayEvent e, int seat, out int body)
        {
            body = Nobody;
            if (e.Type == GameplayEventType.BodyTaken)
            {
                if (e.ActorId == seat) body = e.TargetId;
                return e.ActorId == seat || e.TargetId == Body;
            }
            if (e.Type != GameplayEventType.BrainChanged) return false;
            // His line was broken, or he did nothing for long. He always comes back as the survivor he had at the start.
            if (e.Param == 0) return e.ActorId == Body;
            if (e.ActorId == seat) body = seat;
            return e.ActorId == seat;
        }

        /// <summary>What has been added up to now is the work of whoever had this survivor before.</summary>
        private void Follow(int body, uint tick)
        {
            Body = body;
            _since = tick;
            if (body >= 0) _before = _view.Survivor(body).Stats;
        }

        /// <returns>False while a bot plays for him.</returns>
        private bool Collect()
        {
            if (Body < 0) return false;
            ref readonly SurvivorState now = ref _view.Survivor(Body);
            // The news of it may have been lost with the line.
            if (!now.IsHuman)
            {
                _before = now.Stats;
                return false;
            }
            _done.Helmets += Added(ref _before.HelmetsKnocked, now.Stats.HelmetsKnocked);
            _done.Speakers += Added(ref _before.SpeakersBroken, now.Stats.SpeakersBroken);
            _done.Headshots += Added(ref _before.Headshots, now.Stats.Headshots);
            _done.Revives += Added(ref _before.RevivesDone, now.Stats.RevivesDone);
            _done.DownedKills += Added(ref _before.KillsWhileDowned, now.Stats.KillsWhileDowned);
            // What is left of a second counts with the next one.
            int seconds = Math.Max(0, now.Stats.WatchTicks - _before.WatchTicks) / SimTime.TicksPerSecond;
            _before.WatchTicks += seconds * SimTime.TicksPerSecond;
            _done.WatchSeconds += seconds;
            return true;
        }

        /// <summary>A guest may see a picture of himself that is older than the last one, and nothing must count twice.</summary>
        private static int Added(ref int before, int now)
        {
            int added = Math.Max(0, now - before);
            before += added;
            return added;
        }

        /// <summary>What has been added since it was last asked.</summary>
        public ChallengeProgress Take()
        {
            Collect();
            ChallengeProgress done = _done;
            _done = default;
            return done;
        }
    }
}
