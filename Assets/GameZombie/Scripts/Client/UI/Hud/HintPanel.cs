using System;
using GameZombie.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace GameZombie.Client
{
    internal enum Hint { Move, Take, Shove, Throw, Heal, Head, Reload, Revive, Voice }

    /// <summary>
    /// H10: each hint once per match, at the moment it helps, gone when done or after hintSeconds. The one about the microphone
    /// comes once per machine and goes before the others; only RogueHints are more urgent.
    /// </summary>
    internal sealed class HintPanel : VisualElement
    {
        private const float ScanPeriod = 0.25f, HeadDistance = 20f, ShoveDistance = 3f, LearnedDistance = 6f, GunDistance = 16f;
        private const float VoiceDelay = 3f, VoiceSeconds = 8f;
        private const int HealBelow = 50;

        private readonly VisualElement _box;
        private readonly Label _text;
        private readonly bool[] _over = new bool[(int)Hint.Voice + 1];
        private int _current = -1, _keys;
        private float _left, _nextScan, _nearest = float.MaxValue, _walked, _played;
        private string _currentText;
        private (MicMode Mode, bool ToTeam) _voice;

        public RogueHints Rogue { get; } = new RogueHints();

        /// <summary>The player knows now what the microphone does.</summary>
        public event Action VoiceExplained;

        public HintPanel()
        {
            UiKit.At(this, 0f, 824f, 0f);
            pickingMode = PickingMode.Ignore;
            style.alignItems = Align.Center;
            _box = UiKit.Block(this, "gz-panel gz-row");
            _box.style.height = 48f;
            _box.style.paddingLeft = _box.style.paddingRight = 20f;
            _text = UiKit.Text(_box, "t-body");
            UiKit.Show(_box, false);
        }

        public Hint? Current => _current < 0 ? (Hint?)null : (Hint)_current;

        public void OnEvent(in GameplayEvent e, int playerId)
        {
            Rogue.OnEvent(e, playerId);
            if (e.ActorId != playerId) return;
            if (e.Type == GameplayEventType.Shoved) Finish(Hint.Shove);
            else if (e.Type == GameplayEventType.PickupTaken && e.Param == (byte)PickupKind.Gun) Finish(Hint.Take);
            else if (e.Type == GameplayEventType.GearThrown) Finish(Hint.Throw);
            else if (e.Type == GameplayEventType.ZombieAlerted && e.Param == (byte)NoiseKind.Voice) Finish(Hint.Voice);
            else if (e.Type == GameplayEventType.ReloadStarted) Finish(Hint.Reload);
            else if (e.Type == GameplayEventType.HealStarted) Finish(Hint.Heal);
            else if (e.Type == GameplayEventType.ReviveStarted) Finish(Hint.Revive);
            else if ((e.Type == GameplayEventType.ZombieKilled || e.Type == GameplayEventType.ZombieHit) && e.Param == (byte)HitZone.Head) Finish(Hint.Head);
        }

        /// <param name="quiet">Something more important stands in the same place.</param>
        /// <param name="alerting">The large alert is on the screen; the microphone can wait.</param>
        public void Refresh(HudContext hud, bool quiet, bool alerting = false)
        {
            ref readonly SurvivorState self = ref hud.Self;
            _walked += new Vector2(self.Velocity.x, self.Velocity.z).magnitude * hud.Dt;
            if (_walked > LearnedDistance) Finish(Hint.Move);
            Scan(hud);
            string urgent = Rogue.Refresh(hud, quiet);
            if (urgent != null)
            {
                // The hint it replaces comes back afterwards with the time it had left.
                Say(urgent, !quiet);
                return;
            }
            if (_current >= 0)
            {
                if (_current != (int)Hint.Voice || !quiet) _left -= hud.Dt;
                if (_left <= 0f || !Wanted((Hint)_current, hud, self)) Finish((Hint)_current);
            }
            _played += hud.Dt;
            bool due = _played > VoiceDelay && hud.Voice.Unexplained && !_over[(int)Hint.Voice] && Wanted(Hint.Voice, hud, self);
            if (due && _current != (int)Hint.Voice && !quiet && !alerting)
            {
                // A hint that has to make way here is not over; it comes back.
                _current = (int)Hint.Voice;
                _left = VoiceSeconds;
                _voice = (hud.Voice.Mode, hud.Voice.ToTeam);
                Word();
            }
            for (int i = 0; i < (int)Hint.Voice && _current < 0 && !quiet; i++)
            {
                if (_over[i] || !Wanted((Hint)i, hud, self)) continue;
                _current = i;
                _left = hud.Hud.hintSeconds;
                Word();
            }
            // The player has taken the gamepad, or put it down.
            if (UiKit.Changed(ref _keys, UiText.KeysVersion) && _current >= 0) Word();
            Say(_currentText, _current >= 0 && !quiet);
        }

        private void Word() => _currentText = _current == (int)Hint.Voice ? UiText.VoiceHint(_voice.Mode, _voice.ToTeam) : UiText.Hints[_current];

        /// <summary>The language has changed. The hint on the screen goes on in the new one, and those that are over stay over.</summary>
        public void Reword()
        {
            if (_current >= 0) Word();
            Rogue.Reword();
        }

        private void Say(string text, bool visible)
        {
            if (visible && _text.text != text) _text.text = text;
            UiKit.Show(_box, visible);
        }

        private void Finish(Hint hint)
        {
            if (hint == Hint.Voice && !_over[(int)hint]) VoiceExplained?.Invoke();
            _over[(int)hint] = true;
            if (_current == (int)hint) _current = -1;
        }

        private bool Wanted(Hint hint, HudContext hud, in SurvivorState self)
        {
            WeaponState gun = self.Held;
            switch (hint)
            {
                case Hint.Move: return true;
                case Hint.Take: return GunIsNear(hud.View, self);
                case Hint.Shove: return _nearest < ShoveDistance;
                case Hint.Throw: return self.Throwables > 0;
                case Hint.Heal: return self.Health <= HealBelow && self.Medkits > 0;
                case Hint.Head: return _nearest < HeadDistance;
                case Hint.Voice: return hud.Voice.InMatch && !hud.Voice.Broken;
                case Hint.Reload:
                    return gun.Reserve != 0 && !hud.View.Config.Weapons[(int)gun.Id].IsMelee && gun.Magazine * 100f <= hud.View.Config.Weapons[(int)gun.Id].magazineSize * hud.Hud.ammoWarnPercent;
                default:
                    for (int i = 0; i < hud.View.SurvivorCount; i++)
                        if (i != hud.PlayerId && hud.View.Survivor(i).Life == LifeState.Downed) return true;
                    return false;
            }
        }

        /// <summary>The night begins with a blade in the hand, and the guns lie some steps away.</summary>
        private static bool GunIsNear(IMatchView view, in SurvivorState self)
        {
            if (!view.Config.Weapons[(int)self.Primary.Id].IsMelee) return false;
            for (int i = view.Level.FirstFind; i < view.PickupCount; i++)
            {
                ref readonly PickupState item = ref view.Pickup(i);
                if (item.Kind == PickupKind.Gun && item.Available && !item.Gun.Id.IsSidearm() && !view.Config.Weapons[(int)item.Gun.Id].IsMelee &&
                    (item.Position - self.Position).sqrMagnitude < GunDistance * GunDistance) return true;
            }
            return false;
        }

        private void Scan(HudContext hud)
        {
            if (_over[(int)Hint.Head] && _over[(int)Hint.Shove] || hud.Clock < _nextScan) return;
            _nextScan = hud.Clock + ScanPeriod;
            float best = float.MaxValue;
            IZombieHordeView zombies = hud.View.Zombies;
            for (int i = 0; i < zombies.Capacity; i++)
            {
                ref readonly ZombieState zombie = ref zombies.Get(i);
                if (zombie.Mode != ZombieMode.Inactive) best = Mathf.Min(best, (zombie.Position - hud.Self.Position).sqrMagnitude);
            }
            _nearest = Mathf.Sqrt(best);
        }
    }
}
