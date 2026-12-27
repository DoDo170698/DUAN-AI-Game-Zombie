using System;
using GameZombie.Host;
using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>
    /// Hints that go before all others: how to deal with a special zombie seen for the first time, cards nobody has picked yet
    /// (roguelite-run/04-ui-spec.md sections 2.3 and 4), and medkits that cost nothing.
    /// </summary>
    internal sealed class RogueHints
    {
        private const float ShownSeconds = 6f, MeetSeconds = 0.5f, ChestHeight = 1.3f, BetweenReminders = 60f;
        /// <summary>The guard hears and sees far, so his hint has to come before he does, and nobody overlooks the boss.</summary>
        private const float MeetRange = 25f, MeetGuard = 40f, MeetShowman = 60f;
        private const int MostReminders = 3;

        private readonly float[] _seenFor = new float[UiText.SpecialHints.Length];
        private int _told, _reminders, _keys;
        private float _left, _sinceReminder = BetweenReminders;
        private PacingPhase _pacing;
        private bool _started, _reminderDue, _markDue, _markTold, _shelfTold;
        private string _text;
        private Func<string> _words;

        /// <summary>One bit per SpecialKind the player's team has countered before; those need no words any more.</summary>
        public int Learned { get; set; }

        public void OnEvent(in GameplayEvent e, int playerId)
        {
            if (e.Type == GameplayEventType.SpecialKilled && e.Param2 != 0) _told |= 1 << e.Param;
            // Only whoever points without a word has to learn that a word makes more of it.
            if (e.Type != GameplayEventType.MarkPlaced || e.ActorId != playerId) return;
            _markDue = e.Param2 == 0 && !_markTold;
            _markTold |= e.Param2 != 0;
        }

        /// <param name="quiet">Something more important stands in the same place; the hint waits.</param>
        /// <returns>What to show now, or null.</returns>
        public string Refresh(HudContext hud, bool quiet)
        {
            Remind(hud);
            Meet(hud);
            if (_left > 0f && !quiet)
            {
                _left -= hud.Dt;
                if (_left <= 0f) _text = null;
            }
            if (_text == null && _markDue && !quiet)
            {
                _markDue = false;
                _markTold = true;
                Tell(() => UiText.HintMark);
            }
            if (_text == null && !_shelfTold && !quiet && IsHurtInTheRoom(hud))
            {
                _shelfTold = true;
                Tell(() => UiText.HintShelf);
            }
            if (_text == null && _reminderDue && !quiet)
            {
                _reminderDue = false;
                if (CardRowPanel.OpenPicks(hud.View, hud.PlayerId) > 0)
                {
                    _reminders++;
                    _sinceReminder = 0f;
                    Tell(() => UiText.HintCards);
                }
            }
            if (UiKit.Changed(ref _keys, UiText.KeysVersion)) Reword();
            return _text;
        }

        private static bool IsHurtInTheRoom(HudContext hud)
        {
            SurvivorConfig config = hud.View.Config.Survivor;
            return hud.View.Match.Phase == MatchPhase.SafeRoom && hud.Self.Life == LifeState.Healthy && hud.Self.Medkits > 0 &&
                   CardRules.MostHealth(hud.View, hud.PlayerId) - hud.Self.Health >= config.medkitMinMissingHealth;
        }

        private void Remind(HudContext hud)
        {
            _sinceReminder += hud.Dt;
            PacingPhase pacing = hud.View.Pacing;
            bool rests = _started && pacing == PacingPhase.Rest && _pacing != PacingPhase.Rest;
            _started = true;
            _pacing = pacing;
            if (rests && _reminders < MostReminders && _sinceReminder >= BetweenReminders) _reminderDue = true;
            else if (pacing != PacingPhase.Rest) _reminderDue = false;
        }

        private void Meet(HudContext hud)
        {
            ISpecialView specials = hud.View.Specials;
            int seen = 0, known = Learned | _told;
            for (int i = 0; i < specials.Capacity; i++)
            {
                ref readonly SpecialState special = ref specials.Get(i);
                int bit = 1 << (int)special.Kind;
                if (special.Kind == SpecialKind.None || !special.Revealed || special.Phase == SpecialPhase.Dormant || ((known | seen) & bit) != 0) continue;
                float range = special.Kind == SpecialKind.Guard ? MeetGuard : special.Kind == SpecialKind.Showman ? MeetShowman : MeetRange;
                if (InSight(hud, hud.View.Zombies.Get(special.Slot).Position + Vector3.up * ChestHeight, range)) seen |= bit;
            }
            for (int kind = 1; kind < _seenFor.Length; kind++)
            {
                _seenFor[kind] = (seen >> kind & 1) != 0 ? _seenFor[kind] + hud.Dt : 0f;
                if (_seenFor[kind] < MeetSeconds || _text != null) continue;
                _told |= 1 << kind;
                int met = kind;
                Tell(() => UiText.SpecialHints[met]);
            }
        }

        private static bool InSight(HudContext hud, Vector3 at, float range)
        {
            Vector3 eye = hud.Camera.transform.position;
            return (at - eye).sqrMagnitude <= range * range && hud.InView(at) && !Physics.Linecast(eye, at, GameLayers.WorldMask);
        }

        private void Tell(Func<string> words)
        {
            _words = words;
            _text = words();
            _left = ShownSeconds;
        }

        /// <summary>The language has changed.</summary>
        public void Reword()
        {
            if (_text != null) _text = _words();
        }
    }
}
