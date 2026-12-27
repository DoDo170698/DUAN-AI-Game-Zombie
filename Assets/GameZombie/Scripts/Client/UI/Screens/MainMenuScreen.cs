using System;
using System.Collections.Generic;
using GameZombie.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace GameZombie.Client
{
    /// <summary>
    /// Section 4.1, and roguelite-run/04-ui-spec.md section 7.1: on the left the ways to play, on the right the run of the day as a
    /// sheet of cardboard.
    /// </summary>
    internal sealed class MainMenuScreen : GzScreen
    {
        private const float Width = 640f, HalfWidth = 312f, FirstRow = 496f, AfterPrimary = 96f, RowStep = 76f;

        private readonly GameShell _shell;
        private readonly VisualElement _column, _newCards;
        private readonly Label _newCount;
        private readonly DailySheet _sheet;
        private readonly GzButton _language;
        /// <summary>Left and right half of the rows that hold two buttons.</summary>
        private readonly List<(GzButton Left, GzButton Right)> _pairs = new List<(GzButton, GzButton)>();
        /// <summary>Where left goes from the sheet and from the button below it.</summary>
        private VisualElement _leftColumnAt;
        private float _top = FirstRow;
        private int _newShown;

        /// <param name="profileBroken">He has read it already, but in another language.</param>
        public MainMenuScreen(GameShell shell, bool loadFailed, bool profileBroken = false)
        {
            _shell = shell;
            profileBroken |= shell.Profile.FoundBroken;
            Again = () => new MainMenuScreen(shell, loadFailed, profileBroken);
            style.backgroundColor = Palette.Ink;
            if (shell.MenuBackdrop != null) Add(new Backdrop(shell.MenuBackdrop, column: true, still: shell.Settings.Current.reduceCameraShake));
            else
            {
                var art = new ShutterArt { Lamp = true };
                art.style.position = Position.Absolute;
                art.style.left = Length.Percent(50f);
                art.style.right = art.style.top = art.style.bottom = 0f;
                Add(art);
            }

            VisualElement column = _column = UiKit.At(UiKit.Block(this, "gz-edge"), top: 0f, width: Width);
            UiKit.At(UiKit.Text(column, "t-display", Application.productName.ToUpperInvariant()), left: 0f, top: 110f);
            UiKit.At(UiKit.Text(column, "t-label is-second", UiText.PrimaryWeapon), left: 3f, top: 296f);
            MatchConfig config = shell.Config;
            var weapon = new GzSegment(new[]
            {
                (UiText.Weapon(WeaponId.Rifle), UiText.RifleInfo(config.Weapons[(int)WeaponId.Rifle].magazineSize)),
                (UiText.Weapon(WeaponId.Shotgun), UiText.ShotgunInfo(config.Weapons[(int)WeaponId.Shotgun].magazineSize))
            }, shell.Settings.Current.primaryWeapon == WeaponId.Shotgun ? 1 : 0, choice =>
            {
                shell.Settings.Edit(s => s.primaryWeapon = choice == 1 ? WeaponId.Shotgun : WeaponId.Rifle);
                shell.Settings.Save();
            });
            column.Add(UiKit.At(weapon, left: 0f, top: 340f, width: Width, height: 112f));

            int stages = config.Run.stages.Count;
            bool broken = false;
            RunCarry kept = shell.OffersRuns ? shell.Run.Kept(out broken) : null;
            if (kept != null) Row(UiText.ContinueRun(kept.Difficulty, kept.Stage, stages), shell.ContinueRun, UiSound.Start);
            Row(shell.OffersRuns ? UiText.Run(stages) : UiText.Play, () => shell.PlayAs(quick: false), UiSound.Start);
            if (shell.OffersRuns) Row(UiText.Single, () => shell.PlayAs(quick: true), UiSound.Start);
            Row(UiText.Coop, () => shell.Menu.Open(new CoopScreen(shell)));
            GzButton cards = Halves(UiText.Collection, () => shell.Menu.Open(new CollectionScreen(shell)), UiText.Settings, () => shell.Menu.Open(new SettingsScreen(shell)));
            _newCards = UiKit.Block(cards.Face, "gz-badge");
            _newCount = UiKit.Text(_newCards, "t-small is-bold is-ink");
            Halves(UiText.Credits, () => shell.Menu.Open(new CreditsScreen(shell)), UiText.Quit, shell.Quit);

            string trouble = loadFailed ? UiText.LoadFailed : broken ? UiText.RunBroken : profileBroken ? UiText.ProfileBroken : null;
            if (trouble != null) UiKit.At(UiKit.Text(column, "t-label is-danger-text", trouble), left: 3f, top: _top + 8f);
            // Told once, but not when another line has taken its place.
            if (trouble == UiText.ProfileBroken) shell.Profile.ForgetBroken();
            if (shell.OffersRuns)
            {
                _sheet = new DailySheet(shell.Daily, () => shell.Menu.Open(new DailyScreen(shell)));
                Add(UiKit.At(_sheet, top: 296f));
            }
            UiKit.At(UiKit.Text(this, "t-small is-second is-plated", UiText.Version(Application.version)), right: 48f, bottom: 40f);
            // Named in the other language: whoever does not understand this one has to find it.
            _language = UiKit.At(UiKit.Button(this, UiText.SwitchLanguage, () =>
            {
                shell.Speak(shell.Language == GameLanguage.En ? GameLanguage.Vi : GameLanguage.En);
                shell.Settings.Save();
            }, sound: UiSound.Toggle), right: 48f, bottom: 84f, width: 200f, height: 52f);
            _language.style.minWidth = _language.style.marginBottom = 0f;
            Refresh();
            // The clock goes on, and other panels change what stands here.
            schedule.Execute(Refresh).Every(500);
        }

        public override bool ClosesOnEscape => false;

        /// <summary>The first one is the one most players want.</summary>
        private void Row(string text, Action clicked, UiSound sound = UiSound.Click)
        {
            bool first = FirstFocus == null;
            GzButton button = UiKit.At(UiKit.Button(_column, text, clicked, first ? "is-primary" : "", sound), left: 0f, top: _top, width: Width);
            if (first) FirstFocus = button;
            _top += first ? AfterPrimary : RowStep;
        }

        /// <returns>The left one.</returns>
        private GzButton Halves(string left, Action leftClicked, string right, Action rightClicked)
        {
            GzButton a = UiKit.At(UiKit.Button(_column, left, leftClicked), left: 0f, top: _top, width: HalfWidth);
            GzButton b = UiKit.At(UiKit.Button(_column, right, rightClicked), left: Width - HalfWidth, top: _top, width: HalfWidth);
            _pairs.Add((a, b));
            _top += RowStep;
            return a;
        }

        private void Refresh()
        {
            _sheet?.Refresh();
            int count = 0;
            for (uint cards = _shell.NewCards; cards != 0u; cards &= cards - 1u) count++;
            UiKit.Show(_newCards, count > 0);
            if (UiKit.Changed(ref _newShown, count)) _newCount.text = count.ToString();
        }

        /// <summary>To the other half of a row, from the right edge of the column to the sheet, and back.</summary>
        public override bool OnSide(int direction)
        {
            var focused = focusController?.focusedElement as VisualElement;
            if (focused == null) return false;
            VisualElement target = null;
            if (focused == _sheet || focused == _language) target = direction < 0 ? _leftColumnAt ?? FirstFocus as VisualElement : null;
            else
            {
                foreach ((GzButton left, GzButton right) in _pairs)
                    if (focused == (direction > 0 ? left : right)) target = direction > 0 ? right : left;
                if (target == null && direction > 0 && _sheet != null)
                {
                    _leftColumnAt = focused;
                    target = _sheet;
                }
            }
            if (target != null)
            {
                target.Focus();
                UiSoundEvent.Send(target, UiSound.Hover);
            }
            return true;
        }
    }

    /// <summary>The run of the day, as a piece of cardboard taped to the wall. All of it is one button.</summary>
    internal sealed class DailySheet : VisualElement
    {
        private readonly DailyRuns _daily;
        private readonly Label _day, _state;

        public DailySheet(DailyRuns daily, Action clicked)
        {
            _daily = daily;
            focusable = true;
            foreach (string name in new[] { "gz-control", "gz-card-button", "gz-board", "gz-daily-sheet", "gz-edge-right" }) AddToClassList(name);
            UiKit.Block(this, "gz-route__paper").style.rotate = new Rotate(1.2f);
            VisualElement words = UiKit.Block(this, "gz-board__words");
            UiKit.Text(words, "gz-board__name gz-route__ink", UiText.Daily);
            _day = UiKit.Text(words, "t-body is-bold gz-route__ink");
            _state = UiKit.Text(words, "t-body is-wrapped gz-route__ink");
            _state.style.marginTop = 14f;
            UiKit.At(UiKit.Text(words, "t-small is-wrapped gz-route__ink", UiText.DailyShared), left: 0f, right: 0f, bottom: 0f);
            Action open = () =>
            {
                UiSoundEvent.Send(this, UiSound.Click);
                clicked();
            };
            RegisterCallback<ClickEvent>(_ => open());
            RegisterCallback<NavigationSubmitEvent>(_ => open());
        }

        public void Refresh()
        {
            _day.text = UiText.LongDay(_daily.Today);
            _state.text = UiText.DailySheet(_daily);
        }
    }

    /// <summary>The rolling shutter of a Vietnamese shop front. Open 1 is fully up.</summary>
    internal sealed class ShutterArt : VisualElement
    {
        private const float Slat = 48f;

        private float _open;

        public ShutterArt()
        {
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
        }

        public bool Lamp { get; set; }
        public float Open
        {
            get => _open;
            set
            {
                if (Mathf.Abs(value - _open) < 0.001f) return;
                _open = value;
                MarkDirtyRepaint();
            }
        }

        private void Draw(MeshGenerationContext context)
        {
            Painter2D p = context.painter2D;
            float width = contentRect.width, bottom = contentRect.height * (1f - Mathf.Clamp01(_open));
            if (float.IsNaN(width) || bottom <= 0f) return;
            // Slats hang from the lower edge, so they move up with it.
            int index = Mathf.FloorToInt(_open * contentRect.height / Slat);
            for (float y = bottom; y > 0f; y -= Slat, index++)
            {
                Quad(p, 0f, Mathf.Max(0f, y - Slat), width, y, index % 2 == 0 ? Palette.Surface : Palette.SurfaceDark);
                Quad(p, 0f, y - 3f, width, y, Palette.Fade(Palette.Ink, 0.7f));
            }
            Quad(p, 0f, bottom - 8f, width, bottom, Palette.Line);
            if (!Lamp) return;
            for (int i = 0; i < 6; i++)
            {
                float reach = 0.35f + i * 0.13f;
                p.fillColor = Palette.Fade(Palette.Lamp, 0.024f);
                p.BeginPath();
                p.MoveTo(new Vector2(width, 0f));
                p.LineTo(new Vector2(width * (1f - reach), contentRect.height));
                p.LineTo(new Vector2(width, contentRect.height));
                p.ClosePath();
                p.Fill();
            }
        }

        private static void Quad(Painter2D p, float left, float top, float right, float bottom, Color color)
        {
            p.fillColor = color;
            p.BeginPath();
            p.MoveTo(new Vector2(left, top));
            p.LineTo(new Vector2(right, top));
            p.LineTo(new Vector2(right, bottom));
            p.LineTo(new Vector2(left, bottom));
            p.ClosePath();
            p.Fill();
        }
    }
}
