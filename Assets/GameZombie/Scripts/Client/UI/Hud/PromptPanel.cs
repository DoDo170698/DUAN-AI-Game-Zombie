using GameZombie.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace GameZombie.Client
{
    /// <summary>H8 and H9: what the key for using things does here, the progress of a held action, and the player's own downed state.</summary>
    internal sealed class PromptPanel : VisualElement
    {
        private const float RejectSeconds = 1.5f, HitFlashSeconds = 0.15f;

        private readonly VisualElement _prompt, _downed, _keyRow;
        private readonly KeySign _key;
        private readonly Label _hold, _sentence, _title, _tip;
        private readonly GzBar _progress, _bleedout;
        private (int, int, int) _shown = (-1, -1, -1);
        private int _wavesShown;
        private (int, int) _downedShown = (-2, -1);
        private string _reject;
        private float _rejectLeft, _hitLeft;
        private (InteractKind Kind, int Target) _focus, _refusedFocus;
        private bool _heals;

        public PromptPanel()
        {
            UiKit.At(this, 0f, 684f, 0f);
            pickingMode = PickingMode.Ignore;
            style.alignItems = Align.Center;

            _prompt = UiKit.Block(this, "gz-panel");
            _prompt.style.minWidth = 320f;
            _prompt.style.minHeight = 72f;
            _prompt.style.justifyContent = Justify.Center;
            _prompt.style.paddingLeft = _prompt.style.paddingRight = 24f;
            _keyRow = UiKit.Block(_prompt, "gz-row");
            _keyRow.style.justifyContent = Justify.Center;
            _hold = UiKit.Text(_keyRow, "t-button", UiText.Hold);
            _hold.style.marginRight = 10f;
            _key = UiKit.Key(_keyRow, () => UiText.Key(_heals ? KeyAction.UseMedkit : KeyAction.Interact));
            _sentence = UiKit.Text(_keyRow, "t-button");
            _progress = new GzBar(8f);
            _progress.style.marginTop = 10f;
            _prompt.Add(_progress);

            _downed = UiKit.Block(this, "gz-panel");
            _downed.style.width = 640f;
            _downed.style.height = 132f;
            _downed.style.paddingLeft = _downed.style.paddingRight = 24f;
            _title = UiKit.Text(_downed, "t-title is-center");
            _bleedout = new GzBar(12f);
            _bleedout.style.marginBottom = 8f;
            _downed.Add(_bleedout);
            _tip = UiKit.Text(_downed, "t-body is-center is-second");
        }

        /// <summary>True while a survivor on the ground or a held action fills this place, so hints stay away.</summary>
        public bool Occupied { get; private set; }

        /// <returns>False when the refusal needs no answer on screen.</returns>
        public bool Reject(RejectReason reason, InteractKind kind)
        {
            return Refuse(UiText.Reject(reason, kind));
        }

        /// <param name="text">Null: nothing to say.</param>
        public bool Refuse(string text)
        {
            if (text == null) return false;
            _reject = text;
            _rejectLeft = RejectSeconds;
            _refusedFocus = _focus;
            return true;
        }

        /// <summary>The road that key would choose now, below zero for none.</summary>
        public int AimedRoad { get; private set; } = -1;

        public void HurtWhileDowned() => _hitLeft = HitFlashSeconds;

        public void Refresh(HudContext hud, float bleedoutShare)
        {
            _rejectLeft -= hud.Dt;
            _hitLeft -= hud.Dt;
            ref readonly SurvivorState self = ref hud.Self;
            AimedRoad = -1;
            bool downed = self.Life == LifeState.Downed, dead = self.Life == LifeState.Dead && !hud.Spectating;
            Occupied = downed || dead || self.Action != HoldAction.None;
            UiKit.Show(_downed, downed || dead);
            if (downed || dead) RefreshDowned(hud, self, dead, bleedoutShare);
            if (self.Life == LifeState.Healthy && !hud.Away) RefreshPrompt(hud, self);
            else UiKit.Show(_prompt, false);
        }

        private void RefreshDowned(HudContext hud, in SurvivorState self, bool dead, float share)
        {
            bool reviving = self.ReviverId >= 0;
            int seconds = Mathf.CeilToInt(self.BleedoutLeft);
            if (UiKit.Changed(ref _downedShown, (dead ? -3 : self.ReviverId, seconds)))
            {
                _title.text = dead ? UiText.SelfDead : reviving ? UiText.SelfReviving(self.ReviverId) : UiText.SelfDowned(seconds);
                _tip.text = dead ? UiText.SelfDeadTip : reviving ? UiText.BleedoutStopped : CardRules.Has(hud.View, hud.PlayerId, CardId.C11) ? UiText.SelfDownedGunTip : UiText.SelfDownedTip;
                UiKit.Show(_bleedout, !dead);
            }
            if (dead) return;
            Color color = reviving ? Palette.Action : _hitLeft > 0f && !hud.Still ? Palette.Text : Palette.Danger;
            _bleedout.Set(reviving ? hud.View.Survivor(self.ReviverId).ActionProgress : share, color);
            _bleedout.style.opacity = !reviving && seconds <= 10 ? hud.Pulse : 1f;
        }

        private void RefreshPrompt(HudContext hud, in SurvivorState self)
        {
            bool busy = self.Action != HoldAction.None;
            var kind = InteractKind.None;
            int target = -1;
            // What is being held stays on screen even when the player looks elsewhere.
            if (!busy) InteractionQuery.FindFocus(hud.View, hud.PlayerId, out kind, out target);
            _focus = (kind, target);
            if (kind == InteractKind.TakeRoad) AimedRoad = target;
            // An answer belongs to what was refused: the next thing in view takes its place at once.
            if (!busy && kind != InteractKind.None && _focus != _refusedFocus) _rejectLeft = 0f;
            bool refused = _rejectLeft > 0f;
            if (refused)
            {
                kind = InteractKind.None;
                target = -1;
            }
            // Somebody else may have changed what lies there.
            int item = kind == InteractKind.Pickup ? Told(hud.View.Pickup(target), self) : 0;
            bool full = kind == InteractKind.Pickup && IsFull(hud, self, target);
            bool shut = kind == InteractKind.OpenCabinet && !MarkerLayer.CanBeOpened(hud.View, target);
            // The words change while somebody is still on his way in.
            bool waits = kind == InteractKind.CloseSafeDoor && hud.View.Run.State.Outside != 0;
            // A switch that gives no power now says when it will.
            CircleState circle = kind == InteractKind.ThrowSwitch ? hud.View.Boss.Circle(target) : default;
            bool off = kind == InteractKind.ThrowSwitch && circle.Mode != CircleMode.Ready;
            int offFor = off ? Mathf.CeilToInt(circle.Left) : 0;
            // Every zombie less that was left behind makes the stand shorter, and the words say so while he stands there.
            int waves = kind == InteractKind.HoldBreaker || kind == InteractKind.CallRescue ? LeftBehind.Waves(hud.View) : 0;
            if (UiKit.Changed(ref _wavesShown, waves)) _shown = (-1, -1, -1);
            bool visible = busy || refused || kind != InteractKind.None;
            UiKit.Show(_prompt, visible);
            if (!visible)
            {
                _shown = (-1, -1, -1);
                return;
            }
            if (busy) _progress.Set(self.ActionProgress, Palette.Action);
            int what = busy ? 100 + (int)self.Action : refused ? 200 + _reject.Length : full ? 50 : shut ? 51 : waits ? 52 : off ? 60 + (int)circle.Mode : (int)kind;
            if (!UiKit.Changed(ref _shown, (what, busy ? self.ActionTargetId : target, refused && !busy ? _reject.GetHashCode() : offFor + item))) return;
            bool warn = refused && !busy;
            UiKit.Show(_progress, busy);
            UiKit.Show(_key, !warn);
            UiKit.Show(_hold, !busy && !warn && !off && !waits && kind != InteractKind.Pickup && kind != InteractKind.OpenCabinet && kind != InteractKind.TakeRoad && kind != InteractKind.StartHorn && kind != InteractKind.StartKaraoke);
            _key.EnableInClassList("is-held", busy);
            _key.EnableInClassList("is-locked", full || shut || waits || off);
            _heals = self.Action == HoldAction.HealSelf;
            _key.Refresh();
            _sentence.EnableInClassList("is-warn", warn);
            _sentence.text = busy ? UiText.Doing(self.Action, self.ActionTargetId) : warn ? "!  " + _reject
                : full ? WhyFull(hud, self, hud.View.Pickup(target))
                : shut ? UiText.CabinetLocked : off ? UiText.SwitchOf(circle.Mode, offFor)
                : UiText.Prompt(kind, target, hud.View, hud.PlayerId);
        }

        /// <summary>Another number whenever the sentence about it reads differently: what lies there, whether it is empty, and what the player would leave.</summary>
        private static int Told(in PickupState item, in SurvivorState self)
        {
            if (item.Kind == PickupKind.Gear) return 1000 * FindCode.Of(item.Gear) + 20 * (int)self.Throwable + (int)self.Primary.Id * 200 + (int)self.Primary.Rounds;
            if (item.Kind != PickupKind.Gun) return 0;
            WeaponId own = item.Gun.Id.IsSidearm() ? self.Pistol.Id : self.Primary.Id;
            return 1000 * FindCode.Of(item.Gun.Id) + 2 * (int)own + (item.Gun.Magazine == 0 && item.Gun.Reserve == 0 ? 1 : 0);
        }

        private static bool IsFull(HudContext hud, in SurvivorState self, int pickup)
        {
            ref readonly PickupState item = ref hud.View.Pickup(pickup);
            switch (item.Kind)
            {
                case PickupKind.Medkit: return self.Medkits >= hud.View.Config.Survivor.medkitCarryMax;
                case PickupKind.Gun: return false;
                case PickupKind.Gear: return !GearRules.Helps(hud.View, hud.PlayerId, item.Gear);
                default: return self.Primary.Reserve >= hud.View.Config.Weapons[(int)self.Primary.Id].reserveMax;
            }
        }

        private static string WhyFull(HudContext hud, in SurvivorState self, in PickupState item) =>
            item.Kind == PickupKind.Medkit ? UiText.RejectMedkitFull : item.Kind == PickupKind.Gear ? UiText.GearFull(item.Gear)
                : hud.View.Config.Weapons[(int)self.Primary.Id].reserveMax < 0 ? UiText.NeedsNoAmmo : UiText.RejectAmmoFull;
    }
}
