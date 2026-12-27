using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>
    /// What a player has asked the bots around him to do. It holds for some seconds, and it ends at once when somebody goes
    /// down, when the boss is there and when the team runs for the safe room: then everybody is needed. Shooting, shoving and
    /// stepping back go on all the time, so nobody stands still to be eaten.
    /// </summary>
    internal sealed class BotOrders
    {
        private struct Order
        {
            public QuickWord Word;
            public int Caller;
            public uint Until;
            public Vector3 Place;
        }

        private readonly BotSquad _squad;
        private readonly IMatchView _view;
        private readonly BotConfig _config;
        private readonly Order[] _orders;
        private bool _any;

        public BotOrders(BotSquad squad, IMatchView view)
        {
            _squad = squad;
            _view = view;
            _config = view.Config.Bot;
            _orders = new Order[view.SurvivorCount];
        }

        public QuickWord Of(int id) => _orders[id].Word;
        public int CallerOf(int id) => _orders[id].Caller;
        /// <summary>Where it was told to wait.</summary>
        public Vector3 PlaceOf(int id) => _orders[id].Place;

        public void Drop(int id) => _orders[id] = default;

        /// <summary>A player says something. The last one who asks for something is right.</summary>
        public void Hear(int caller, QuickWord word)
        {
            switch (word)
            {
                case QuickWord.Go:
                    // The way out for those who wait.
                    for (int id = 0; id < _orders.Length; id++)
                        if (_orders[id].Word == QuickWord.Wait && Hears(id, caller)) Drop(id);
                    break;
                case QuickWord.Wait:
                case QuickWord.Follow:
                    if (IsNeededElsewhere()) return;
                    for (int id = 0; id < _orders.Length; id++) if (Hears(id, caller)) Give(id, caller, word, _config.botWordSeconds);
                    break;
                case QuickWord.Medkit:
                    if (IsNeededElsewhere() || !NeedsHealing(caller)) return;
                    int nearest = NearestWithMedkit(caller);
                    if (nearest >= 0) Give(nearest, caller, word, _config.botWordHealSeconds);
                    break;
            }
        }

        /// <summary>Every step, before the brains think.</summary>
        public void Tick()
        {
            if (!_any) return;
            bool elsewhere = IsNeededElsewhere();
            _any = false;
            for (int id = 0; id < _orders.Length; id++)
            {
                if (_orders[id].Word == QuickWord.None) continue;
                if (elsewhere || IsOver(id, _orders[id])) Drop(id);
                else _any = true;
            }
        }

        private void Give(int id, int caller, QuickWord word, float seconds)
        {
            _orders[id] = new Order { Word = word, Caller = caller, Until = _view.Match.Tick + SimTime.ToTicks(seconds), Place = _view.Survivor(id).Position };
            _any = true;
        }

        private bool IsReady(int id) => !_view.Survivor(id).IsHuman && _view.Survivor(id).Life == LifeState.Healthy;
        private bool Hears(int id, int caller) => IsReady(id) && QuickWords.Hears(_view, id, caller);
        private bool NeedsHealing(int id) => _view.Survivor(id).Health < _config.botWordHealHealth;

        private bool IsNeededElsewhere()
        {
            MatchPhase phase = _view.Match.Phase;
            if (_squad.Boss.Fights || phase != MatchPhase.Advancing && phase != MatchPhase.Holdout || RunRules.DoorIsOpen(_view)) return true;
            for (int id = 0; id < _view.SurvivorCount; id++) if (_view.Survivor(id).Life == LifeState.Downed) return true;
            return false;
        }

        private bool IsOver(int id, in Order order)
        {
            ref readonly SurvivorState bot = ref _view.Survivor(id);
            ref readonly SurvivorState caller = ref _view.Survivor(order.Caller);
            if (!IsReady(id) || !caller.IsHuman || caller.Life != LifeState.Healthy) return true;
            switch (order.Word)
            {
                case QuickWord.Medkit:
                    // What it has begun it finishes.
                    if (bot.Action == HoldAction.HealOther) return false;
                    return _view.Match.Tick >= order.Until || bot.Medkits <= 0 || !NeedsHealing(order.Caller);
                case QuickWord.Wait:
                    // He has gone on without them.
                    return _view.Match.Tick >= order.Until || HordeData.FlatDistance(bot.Position, caller.Position) > _config.botLeashDistance;
                default: return _view.Match.Tick >= order.Until;
            }
        }

        private int NearestWithMedkit(int caller)
        {
            int nearest = -1;
            float best = float.MaxValue;
            for (int id = 0; id < _orders.Length; id++)
            {
                float distance = HordeData.FlatDistance(_view.Survivor(id).Position, _view.Survivor(caller).Position);
                if (distance >= best || _view.Survivor(id).Medkits <= 0 || !Hears(id, caller)) continue;
                best = distance;
                nearest = id;
            }
            return nearest;
        }
    }
}
