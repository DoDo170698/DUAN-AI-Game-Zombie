using GameZombie.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace GameZombie.Client
{
    /// <summary>H1: health and medkits of the survivor on screen, and what he wears or has drunk.</summary>
    internal sealed class HealthPanel : VisualElement
    {
        private readonly Label _name, _number, _count;
        private readonly GzIcon _alarm, _medkit;
        private readonly GzBar _bar;
        private readonly VisualElement _key;
        private readonly GzIcon _vest, _can;
        private readonly Label _armor, _boost;
        private (int, LifeState, int) _shown = (-1, LifeState.Healthy, -1);
        private int _medkits = -1, _keyState = -1, _armorShown = -1, _boostShown = -1;

        public HealthPanel()
        {
            UiKit.At(this, left: 0f, bottom: 0f, width: 400f, height: 104f);
            AddToClassList("gz-panel");
            _name = UiKit.At(UiKit.Text(this, "t-small is-bold is-plated"), left: 4f, bottom: 108f);
            VisualElement top = UiKit.At(UiKit.Block(this, "gz-row"), left: 16f, top: 4f, right: 16f, height: 52f);
            _alarm = new GzIcon(Icon.Downed);
            top.Add(_alarm);
            _number = UiKit.Text(top, "t-title is-right");
            _number.style.width = 80f;
            _number.style.marginRight = 14f;
            _bar = new GzBar(16f);
            _bar.style.flexGrow = 1f;
            top.Add(_bar);
            VisualElement low = UiKit.At(UiKit.Block(this, "gz-row"), left: 16f, bottom: 8f, height: 36f);
            _key = UiKit.Key(low, () => UiText.Key(KeyAction.UseMedkit));
            _medkit = new GzIcon(Icon.Medkit, 30f);
            low.Add(_medkit);
            _count = UiKit.Text(low, "t-number");
            _count.style.marginLeft = 10f;
            VisualElement worn = UiKit.At(UiKit.Block(this, "gz-row"), right: 16f, bottom: 8f, height: 36f);
            (_can, _boost) = Worn(worn, Icon.Can);
            (_vest, _armor) = Worn(worn, Icon.Vest);
        }

        private static (GzIcon, Label) Worn(VisualElement parent, Icon icon)
        {
            var sign = new GzIcon(icon, 28f);
            sign.style.marginLeft = 18f;
            parent.Add(sign);
            Label number = UiKit.Text(parent, "t-label");
            number.style.marginLeft = 6f;
            return (sign, number);
        }

        public void Refresh(HudContext hud)
        {
            ref readonly SurvivorState self = ref hud.Watched;
            SurvivorConfig config = hud.View.Config.Survivor;
            bool critical = self.Life == LifeState.Healthy && self.Health < hud.Feel.lowHealthThreshold;
            if (UiKit.Changed(ref _shown, (self.Health, self.Life, hud.WatchedId)))
            {
                _number.text = self.Life == LifeState.Healthy ? self.Health.ToString() : UiText.SelfDownedShort;
                bool warn = self.Life == LifeState.Healthy && !critical && self.Health <= hud.Hud.healthWarnThreshold;
                _number.EnableInClassList("is-warn", warn);
                _number.EnableInClassList("is-danger-text", critical || self.Life != LifeState.Healthy);
                UiKit.Show(_alarm, critical);
                _alarm.Set(Icon.Downed, Palette.Danger);
                UiKit.Show(_name, hud.Spectating);
                _name.text = UiText.Name(hud.WatchedId);
            }
            float value = self.Life == LifeState.Healthy ? (float)self.Health / config.maxHealth : 0f;
            Color color = critical ? Palette.Danger : self.Health <= hud.Hud.healthWarnThreshold ? Palette.Warn : Palette.Text;
            _bar.Set(value, color, hud.Dt, (float)hud.Feel.lowHealthThreshold / config.maxHealth);
            float pulse = critical ? hud.Pulse : 1f;
            _bar.style.opacity = pulse;
            _number.style.opacity = pulse;

            if (UiKit.Changed(ref _medkits, self.Medkits))
            {
                _count.text = UiText.Count(self.Medkits);
                _medkit.Set(Icon.Medkit, Palette.Fade(Palette.Text, self.Medkits > 0 ? 1f : 0.4f), crossed: self.Medkits == 0);
            }
            if (UiKit.Changed(ref _armorShown, self.Armor))
            {
                UiKit.Show(_vest, self.Armor > 0);
                UiKit.Show(_armor, self.Armor > 0);
                _armor.text = self.Armor.ToString();
            }
            if (UiKit.Changed(ref _boostShown, Mathf.CeilToInt(self.BoostLeft)))
            {
                UiKit.Show(_can, _boostShown > 0);
                UiKit.Show(_boost, _boostShown > 0);
                _boost.text = UiText.Clock(_boostShown);
            }
            bool usable = self.Medkits > 0 && CardRules.MostHealth(hud.View, hud.WatchedId) - self.Health >= config.medkitMinMissingHealth;
            int key = self.Action == HoldAction.HealSelf ? 2 : usable ? 1 : 0;
            if (!UiKit.Changed(ref _keyState, key)) return;
            _key.EnableInClassList("is-held", key == 2);
            _key.EnableInClassList("is-locked", key == 0);
        }
    }

    /// <summary>H2: magazine, reserve and the two guns.</summary>
    internal sealed class AmmoPanel : VisualElement
    {
        private const float EmptyBlinkSeconds = 2f;

        private readonly Label _state, _magazine, _slash, _reserve, _primaryName, _pistolName;
        private readonly GzIcon _primarySilencer, _pistolSilencer;
        private readonly VisualElement _reloadKey, _reload, _primarySlot, _pistolSlot;
        private readonly KeySign _primaryKey, _pistolKey;
        private readonly GzBar _reloadBar;
        private (int, int, WeaponId, bool) _shown = (-2, 0, 0, false);
        private (WeaponId, WeaponSlot, bool) _slots = ((WeaponId)255, WeaponSlot.None, false);
        private (WeaponId, bool, bool) _names = ((WeaponId)255, false, false);
        private float _emptyFor;

        public AmmoPanel()
        {
            UiKit.At(this, right: 0f, bottom: 0f, width: 432f, height: 132f);
            AddToClassList("gz-panel");
            VisualElement top = UiKit.At(UiKit.Block(this, "gz-row"), right: 16f, top: 0f, height: 80f);
            _reloadKey = UiKit.Key(top, () => UiText.Key(KeyAction.Reload));
            _state = UiKit.Text(top, "t-label");
            _state.style.marginRight = 8f;
            _magazine = UiKit.Text(top, "t-ammo");
            _magazine.style.width = 88f;
            _slash = UiKit.Text(top, "t-number is-second", "/");
            _slash.style.marginLeft = _slash.style.marginRight = 8f;
            _slash.style.marginTop = 14f;
            // Barlow has the infinity sign; Be Vietnam Pro does not.
            _reserve = UiKit.Text(top, "t-number is-second");
            _reserve.style.width = 60f;
            _reserve.style.marginTop = 14f;
            _reload = UiKit.At(UiKit.Block(this), left: 16f, right: 16f, top: 80f);
            _reloadBar = new GzBar(4f);
            _reload.Add(_reloadBar);
            VisualElement low = UiKit.At(UiKit.Block(this, "gz-row"), right: 16f, bottom: 4f, height: 42f);
            // One button of the gamepad changes between the two, so its sign stands at the one that comes next.
            _primarySlot = Slot(low, () => UiText.ForPad && _slots.Item2 != WeaponSlot.Pistol ? null : UiText.Key(KeyAction.SelectPrimary), out _primaryName, out _primaryKey, out _primarySilencer);
            _pistolSlot = Slot(low, () => UiText.ForPad && _slots.Item2 == WeaponSlot.Pistol ? null : UiText.Key(KeyAction.SelectPistol), out _pistolName, out _pistolKey, out _pistolSilencer);
            _pistolSlot.style.marginLeft = 16f;
        }

        private static VisualElement Slot(VisualElement parent, System.Func<string> key, out Label name, out KeySign box, out GzIcon silencer)
        {
            VisualElement slot = UiKit.Block(parent, "gz-row");
            slot.style.borderBottomWidth = 3f;
            slot.style.paddingBottom = 1f;
            box = UiKit.Key(slot, key, 8f);
            box.style.height = 32f;
            name = UiKit.Text(slot, "t-small");
            silencer = new GzIcon(Icon.Silencer, 22f);
            silencer.style.marginLeft = 6f;
            slot.Add(silencer);
            return slot;
        }

        public void Refresh(HudContext hud)
        {
            ref readonly SurvivorState self = ref hud.Self;
            WeaponState gun = self.Held;
            WeaponConfig config = hud.View.Config.Weapons[(int)gun.Id];
            bool empty = gun.Magazine == 0 && gun.Reserve == 0;
            if (UiKit.Changed(ref _shown, (gun.Magazine, gun.Reserve, gun.Id, self.Reloading)))
            {
                bool low = gun.Magazine * 100f <= config.magazineSize * hud.Hud.ammoWarnPercent && gun.Reserve != 0;
                _magazine.text = gun.Magazine.ToString();
                _magazine.EnableInClassList("is-warn", low);
                _reserve.text = gun.Reserve < 0 ? UiText.Infinite : gun.Reserve.ToString();
                UiKit.Show(_reloadKey, low && !self.Reloading);
                // A blade has nothing to count.
                UiKit.Show(_magazine, !config.IsMelee);
                UiKit.Show(_slash, !config.IsMelee);
                UiKit.Show(_reserve, !config.IsMelee);
                UiKit.Show(_state, self.Reloading || empty || config.IsMelee);
                _state.text = config.IsMelee ? UiText.Blade : self.Reloading ? UiText.Reloading : UiText.OutOfAmmo;
                _state.EnableInClassList("is-danger-text", empty && !self.Reloading);
            }
            // The shotgun shows its reload through the magazine that fills shell by shell.
            bool bar = self.Reloading && config.reloadSeconds > 0f;
            UiKit.Show(_reload, bar);
            if (bar) _reloadBar.Set(1f - self.ReloadLeft / config.reloadSeconds, Palette.Text);

            _emptyFor = empty ? _emptyFor + hud.Dt : 0f;
            bool call = empty && _emptyFor < EmptyBlinkSeconds && (hud.Still || Mathf.Repeat(_emptyFor, 0.5f) < 0.25f);
            _pistolKey.EnableInClassList("is-held", call);

            bool usable = self.Life == LifeState.Healthy || self.Life == LifeState.Downed && CardRules.MayHoldDowned(hud.View, hud.PlayerId, WeaponSlot.Primary);
            if (UiKit.Changed(ref _names, (self.Pistol.Id, self.Primary.Silenced, self.Pistol.Silenced)))
            {
                _pistolName.text = UiText.Weapon(self.Pistol.Id);
                UiKit.Show(_primarySilencer, self.Primary.Silenced);
                UiKit.Show(_pistolSilencer, self.Pistol.Silenced);
            }
            if (!UiKit.Changed(ref _slots, (self.Primary.Id, self.Active, usable))) return;
            _primaryName.text = UiText.Weapon(self.Primary.Id);
            UiKit.Show(_primarySlot, usable);
            Mark(_primarySlot, self.Active != WeaponSlot.Pistol);
            Mark(_pistolSlot, self.Active == WeaponSlot.Pistol);
            _primaryKey.Refresh();
            _pistolKey.Refresh();
        }

        private static void Mark(VisualElement slot, bool held)
        {
            slot.style.borderBottomColor = held ? Palette.Text : Color.clear;
            slot.Q<Label>(className: "t-small").EnableInClassList("is-second", !held);
        }
    }

    /// <summary>H2, the row above the guns: the rounds from a tin that are in the gun, and what the hand can throw.</summary>
    internal sealed class GearPanel : VisualElement
    {
        private const float Row = 44f, OverGuns = 140f;

        private readonly VisualElement _rounds, _throw;
        private readonly GzIcon _roundsIcon, _throwIcon;
        private readonly Label _roundsName, _roundsLeft, _throwName, _throwLeft;
        private readonly KeySign _key;
        private (RoundKind, int) _roundsShown = ((RoundKind)255, 0);
        private (GearKind, int) _throwShown = ((GearKind)255, 0);

        public GearPanel()
        {
            UiKit.At(this, right: 0f, bottom: OverGuns, height: Row);
            pickingMode = PickingMode.Ignore;
            style.flexDirection = FlexDirection.Row;
            _rounds = Chip(out _roundsIcon, out _roundsName, out _roundsLeft);
            _throw = Chip(out _throwIcon, out _throwName, out _throwLeft);
            _key = UiKit.Key(_throw, () => UiText.Key(KeyAction.Throw), 10f);
            _key.style.height = 32f;
            _key.SendToBack();
        }

        private VisualElement Chip(out GzIcon icon, out Label name, out Label left)
        {
            VisualElement chip = UiKit.Block(this, "gz-panel gz-row");
            chip.style.height = Row;
            chip.style.marginLeft = 8f;
            chip.style.paddingLeft = chip.style.paddingRight = 12f;
            chip.Add(icon = new GzIcon(Icon.None, 26f));
            name = UiKit.Text(chip, "t-small");
            name.style.marginLeft = 8f;
            left = UiKit.Text(chip, "t-label");
            left.style.marginLeft = 10f;
            return chip;
        }

        public void Refresh(HudContext hud)
        {
            ref readonly SurvivorState self = ref hud.Self;
            WeaponState gun = self.Held;
            RoundKind rounds = gun.RoundsLeft > 0 ? gun.Rounds : RoundKind.Plain;
            if (UiKit.Changed(ref _roundsShown, (rounds, gun.RoundsLeft)))
            {
                UiKit.Show(_rounds, rounds != RoundKind.Plain);
                _roundsIcon.Set(GzIcon.Of(rounds), Palette.Warn);
                _roundsName.text = UiText.Gear((GearKind)rounds);
                _roundsLeft.text = gun.RoundsLeft.ToString();
            }
            if (!UiKit.Changed(ref _throwShown, (self.Throwables > 0 ? self.Throwable : GearKind.None, self.Throwables))) return;
            UiKit.Show(_throw, self.Throwables > 0);
            _throwIcon.Set(GzIcon.Of(self.Throwable), Palette.Text);
            _throwName.text = UiText.Gear(self.Throwable);
            _throwLeft.text = UiText.Count(self.Throwables);
        }
    }
}
