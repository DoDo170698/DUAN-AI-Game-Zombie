using GameZombie.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace GameZombie.Client
{
    internal enum Icon
    {
        None, Medkit, Ammo, Downed, Reviving, Dead, Healthy, Gate, Radio, Bus, Target, Horde, Arrow, Mic,
        // The groups of the cards, in the order of CardGroup.
        Loud, Quiet, Close, Risky, Handy,
        Cabinet, Eye, EyeShut, Crack, Star, Tick,
        // A ring of stage lights, and what a teammate points at.
        Lamp, Mark,
        // Not won yet.
        Lock,
        // What lies on the ground to be picked up.
        Gun, Blade, Shotgun, Sniper, Launcher, Bow, Pistol, Axe,
        Grenade, Bottle, Crackers, Vest, Can, Silencer, Flame, Burst, Pierce
    }

    /// <summary>The icon set of 04-ui-spec.md section 2.4, drawn on a 24 x 24 grid.</summary>
    internal sealed class GzIcon : VisualElement
    {
        private Icon _icon;
        private Color _color = Palette.Text;
        private float _progress, _angle;
        private bool _crossed;

        public GzIcon(Icon icon = Icon.None, float size = 24f)
        {
            _icon = icon;
            style.width = size;
            style.height = size;
            style.flexShrink = 0f;
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
        }

        public static Icon Of(WeaponId gun)
        {
            switch (gun)
            {
                case WeaponId.Pistol:
                case WeaponId.Revolver: return Icon.Pistol;
                case WeaponId.Shotgun:
                case WeaponId.Sawed: return Icon.Shotgun;
                case WeaponId.Sniper: return Icon.Sniper;
                case WeaponId.Launcher: return Icon.Launcher;
                case WeaponId.Crossbow: return Icon.Bow;
                case WeaponId.Machete: return Icon.Blade;
                case WeaponId.Axe: return Icon.Axe;
                default: return Icon.Gun;
            }
        }

        public static Icon Of(GearKind gear)
        {
            switch (gear)
            {
                case GearKind.FireRounds: return Icon.Flame;
                case GearKind.BlastRounds: return Icon.Burst;
                case GearKind.PierceRounds: return Icon.Pierce;
                case GearKind.Grenade: return Icon.Grenade;
                case GearKind.Molotov: return Icon.Bottle;
                case GearKind.Firecracker: return Icon.Crackers;
                case GearKind.Vest: return Icon.Vest;
                case GearKind.Drink: return Icon.Can;
                case GearKind.Silencer: return Icon.Silencer;
                default: return Icon.None;
            }
        }

        /// <summary>Of the rounds in a gun. None for the usual ones.</summary>
        public static Icon Of(RoundKind rounds) => Of((GearKind)rounds);

        public static Icon Of(in PickupState item) =>
            item.Kind == PickupKind.Medkit ? Icon.Medkit : item.Kind == PickupKind.Gun ? Of(item.Gun.Id) : item.Kind == PickupKind.Gear ? Of(item.Gear) : Icon.Ammo;

        /// <param name="progress">How far the shutter of the gate is up, or how many of its three waves the microphone shows.</param>
        /// <param name="angle">Only the arrow uses it: degrees clockwise from straight up.</param>
        public void Set(Icon icon, Color color, float progress = 0f, float angle = 0f, bool crossed = false)
        {
            if (_icon == icon && _color == color && Mathf.Approximately(_progress, progress) && Mathf.Abs(_angle - angle) < 0.5f &&
                _crossed == crossed) return;
            _icon = icon;
            _color = color;
            _progress = progress;
            _angle = angle;
            _crossed = crossed;
            MarkDirtyRepaint();
        }

        private Vector2 P(float x, float y) => new Vector2(x, y) * (contentRect.width / 24f);

        private void Draw(MeshGenerationContext context)
        {
            Painter2D p = context.painter2D;
            float unit = contentRect.width / 24f;
            p.fillColor = p.strokeColor = _color;
            p.lineWidth = 2f * unit;
            p.lineCap = LineCap.Butt;
            p.lineJoin = LineJoin.Miter;
            switch (_icon)
            {
                case Icon.Medkit:
                    Box(p, 3f, 7f, 18f, 14f);
                    Lines(p, false, P(8f, 7f), P(8f, 3f), P(16f, 3f), P(16f, 7f));
                    Lines(p, false, P(12f, 10f), P(12f, 18f));
                    Lines(p, false, P(8f, 14f), P(16f, 14f));
                    break;
                case Icon.Ammo:
                    for (int i = 0; i < 3; i++)
                    {
                        float x = 3f + i * 7f;
                        p.BeginPath();
                        p.MoveTo(P(x, 21f));
                        p.LineTo(P(x, 9f));
                        p.QuadraticCurveTo(P(x, 4f), P(x + 2f, 3f));
                        p.QuadraticCurveTo(P(x + 4f, 4f), P(x + 4f, 9f));
                        p.LineTo(P(x + 4f, 21f));
                        p.ClosePath();
                        p.Fill();
                    }
                    break;
                case Icon.Downed:
                    Lines(p, true, P(12f, 2f), P(23f, 21f), P(1f, 21f));
                    p.fillColor = Palette.Ink;
                    Lines(p, true, P(11f, 8f), P(13f, 8f), P(13f, 15f), P(11f, 15f));
                    Lines(p, true, P(11f, 16.5f), P(13f, 16.5f), P(13f, 18.5f), P(11f, 18.5f));
                    break;
                case Icon.Reviving:
                    p.lineWidth = 3f * unit;
                    Lines(p, false, P(4f, 12f), P(12f, 4f), P(20f, 12f));
                    Lines(p, false, P(4f, 20f), P(12f, 12f), P(20f, 20f));
                    break;
                case Icon.Dead:
                    Circle(p, 12f, 12f, 9f, false);
                    Lines(p, false, P(7f, 7f), P(17f, 17f));
                    Lines(p, false, P(17f, 7f), P(7f, 17f));
                    break;
                case Icon.Healthy:
                    Circle(p, 12f, 12f, 6f, true);
                    break;
                case Icon.Gate:
                    Box(p, 2f, 3f, 20f, 18f);
                    int slats = Mathf.CeilToInt(4f * (1f - Mathf.Clamp01(_progress)));
                    for (int i = 0; i < slats; i++) Lines(p, false, P(4f, 6f + i * 4f), P(20f, 6f + i * 4f));
                    break;
                case Icon.Radio:
                    Box(p, 5f, 7f, 12f, 16f);
                    Lines(p, false, P(15f, 7f), P(20f, 1f));
                    Lines(p, false, P(8f, 12f), P(14f, 12f));
                    Lines(p, false, P(8f, 16f), P(14f, 16f));
                    break;
                case Icon.Bus:
                    Box(p, 2f, 4f, 20f, 14f);
                    for (int i = 0; i < 3; i++) Lines(p, true, P(5f + i * 5f, 7f), P(9f + i * 5f, 7f), P(9f + i * 5f, 11f), P(5f + i * 5f, 11f));
                    Circle(p, 7f, 19f, 2.5f, true);
                    Circle(p, 17f, 19f, 2.5f, true);
                    break;
                case Icon.Target:
                    p.BeginPath();
                    p.MoveTo(P(12f, 4f));
                    p.LineTo(P(20f, 12f));
                    p.LineTo(P(12f, 20f));
                    p.LineTo(P(4f, 12f));
                    p.ClosePath();
                    p.Stroke();
                    Circle(p, 12f, 12f, 2f, true);
                    break;
                case Icon.Horde:
                    Head(p, 12f, 6f);
                    Head(p, 6f, 13f);
                    Head(p, 18f, 13f);
                    break;
                case Icon.Arrow:
                    Quaternion turn = Quaternion.Euler(0f, 0f, _angle);
                    Vector2 At(float x, float y) => P(12f, 12f) + (Vector2)(turn * (Vector3)(P(x, y) - P(12f, 12f)));
                    Lines(p, true, At(12f, 3f), At(19f, 20f), At(12f, 16f), At(5f, 20f));
                    break;
                case Icon.Mic:
                    p.BeginPath();
                    p.Arc(P(7.5f, 5f), 4f * unit, 180f, 360f);
                    p.Arc(P(7.5f, 11f), 4f * unit, 0f, 180f);
                    p.ClosePath();
                    p.Fill();
                    Arc(p, 7.5f, 11f, 6f, 0f, 180f);
                    Lines(p, false, P(7.5f, 17f), P(7.5f, 22f));
                    Lines(p, false, P(3.5f, 22f), P(11.5f, 22f));
                    // They leave the grid a little on the right, where there is always room.
                    for (int i = 0; i < Mathf.RoundToInt(_progress * 3f); i++) Arc(p, 7.5f, 8f, 9.5f + i * 3.5f, -35f, 35f);
                    break;
                default:
                    if (_icon >= Icon.Gun) DrawFind(p, unit);
                    else DrawRogue(p, unit);
                    break;
            }
            if (!_crossed) return;
            p.strokeColor = Palette.Text;
            Lines(p, false, P(2f, 22f), P(22f, 2f));
        }

        /// <summary>The groups of the cards and the signs of the roguelite (roguelite-run/04-ui-spec.md sections 1.5 and 4).</summary>
        private void DrawRogue(Painter2D p, float unit)
        {
            switch (_icon)
            {
                case Icon.Loud:
                    // A megaphone, its grip, and three short rays.
                    p.BeginPath();
                    p.MoveTo(P(2f, 9.5f));
                    p.LineTo(P(7f, 9.5f));
                    p.LineTo(P(14.5f, 4f));
                    p.LineTo(P(14.5f, 20f));
                    p.LineTo(P(7f, 14.5f));
                    p.LineTo(P(2f, 14.5f));
                    p.ClosePath();
                    p.Stroke();
                    Lines(p, false, P(4.5f, 14.5f), P(6f, 20.5f), P(9.5f, 20.5f));
                    Lines(p, false, P(17.5f, 7.5f), P(21f, 4.5f));
                    Lines(p, false, P(18f, 12f), P(22.5f, 12f));
                    Lines(p, false, P(17.5f, 16.5f), P(21f, 19.5f));
                    break;
                case Icon.Quiet:
                    // The plastic sandal of every alley, from above.
                    p.BeginPath();
                    p.MoveTo(P(12f, 1.5f));
                    p.BezierCurveTo(P(17.5f, 1.5f), P(18f, 7f), P(16.8f, 11f));
                    p.BezierCurveTo(P(16f, 14f), P(17.5f, 22.5f), P(12f, 22.5f));
                    p.BezierCurveTo(P(6.5f, 22.5f), P(8f, 14f), P(7.2f, 11f));
                    p.BezierCurveTo(P(6f, 7f), P(6.5f, 1.5f), P(12f, 1.5f));
                    p.ClosePath();
                    p.Stroke();
                    for (int i = 0; i < 6; i++) Circle(p, i % 2 == 0 ? 10.4f : 13.6f, 5.5f + i / 2 * 3f + (i / 2 == 2 ? 6f : 0f), 0.9f, true);
                    Lines(p, false, P(2.5f, 21.5f), P(21.5f, 2.5f));
                    break;
                case Icon.Close:
                    Back(p, -1f);
                    Back(p, 1f);
                    break;
                case Icon.Risky:
                    p.lineWidth = 2.6f * unit;
                    Lines(p, false, P(3.5f, 21.5f), P(13f, 11.5f));
                    p.BeginPath();
                    p.MoveTo(P(17f, 1f));
                    p.BezierCurveTo(P(23.5f, 6f), P(22.5f, 14f), P(15.5f, 14f));
                    p.BezierCurveTo(P(9.5f, 14f), P(9.5f, 8.5f), P(13f, 5.5f));
                    p.QuadraticCurveTo(P(13.5f, 8.5f), P(15.5f, 8f));
                    p.QuadraticCurveTo(P(15f, 4f), P(17f, 1f));
                    p.ClosePath();
                    p.Fill();
                    break;
                case Icon.Handy:
                    // A wrench, open to the upper right, and one tooth of a gear.
                    p.lineWidth = 3.4f * unit;
                    Lines(p, false, P(3.5f, 20.5f), P(12.5f, 11.5f));
                    p.lineWidth = 3f * unit;
                    Arc(p, 15.5f, 8.5f, 4.8f, -5f, 275f);
                    Lines(p, true, P(14f, 22.5f), P(15.8f, 17f), P(19.2f, 17f), P(21f, 22.5f));
                    break;
                case Icon.Cabinet:
                    Box(p, 3f, 2f, 18f, 18f);
                    Lines(p, false, P(12f, 3f), P(12f, 19f));
                    Lines(p, false, P(9f, 9f), P(9f, 13f));
                    Lines(p, false, P(15f, 9f), P(15f, 13f));
                    Lines(p, false, P(5.5f, 19f), P(5.5f, 22.5f));
                    Lines(p, false, P(18.5f, 19f), P(18.5f, 22.5f));
                    break;
                case Icon.Eye:
                    p.BeginPath();
                    p.MoveTo(P(1.5f, 12f));
                    p.QuadraticCurveTo(P(12f, 1.5f), P(22.5f, 12f));
                    p.QuadraticCurveTo(P(12f, 22.5f), P(1.5f, 12f));
                    p.ClosePath();
                    p.Stroke();
                    Circle(p, 12f, 12f, 3.4f, true);
                    break;
                case Icon.EyeShut:
                    p.BeginPath();
                    p.MoveTo(P(1.5f, 10f));
                    p.QuadraticCurveTo(P(12f, 20f), P(22.5f, 10f));
                    p.Stroke();
                    Lines(p, false, P(5.5f, 13.5f), P(3.5f, 17.5f));
                    Lines(p, false, P(12f, 15f), P(12f, 19.5f));
                    Lines(p, false, P(18.5f, 13.5f), P(20.5f, 17.5f));
                    break;
                case Icon.Crack:
                    p.BeginPath();
                    p.MoveTo(P(13.5f, 1f));
                    p.LineTo(P(4.5f, 13f));
                    p.LineTo(P(10.5f, 13f));
                    p.LineTo(P(8f, 23f));
                    p.LineTo(P(19.5f, 9.5f));
                    p.LineTo(P(13f, 9.5f));
                    p.LineTo(P(17.5f, 1f));
                    p.ClosePath();
                    p.Fill();
                    break;
                case Icon.Star:
                    // Cut from paper by hand, so no two points are alike.
                    p.BeginPath();
                    for (int i = 0; i < 10; i++)
                    {
                        float angle = (i * 36f - 90f + (i % 4 == 0 ? 3f : -2f)) * Mathf.Deg2Rad, reach = i % 2 == 1 ? 4.4f : i % 4 == 0 ? 10.8f : 9.8f;
                        Vector2 at = P(12f + Mathf.Cos(angle) * reach, 12.8f + Mathf.Sin(angle) * reach);
                        if (i == 0) p.MoveTo(at);
                        else p.LineTo(at);
                    }
                    p.ClosePath();
                    p.Fill();
                    break;
                case Icon.Tick:
                    p.lineWidth = 3.4f * unit;
                    Lines(p, false, P(3f, 12.5f), P(9.5f, 19f), P(21f, 4.5f));
                    break;
                case Icon.Lamp:
                    p.BeginPath();
                    p.MoveTo(P(8.8f, 17f));
                    p.BezierCurveTo(P(8.8f, 13.5f), P(5f, 12.5f), P(5f, 8.5f));
                    p.BezierCurveTo(P(5f, -0.8f), P(19f, -0.8f), P(19f, 8.5f));
                    p.BezierCurveTo(P(19f, 12.5f), P(15.2f, 13.5f), P(15.2f, 17f));
                    p.ClosePath();
                    p.Stroke();
                    Lines(p, false, P(8.8f, 20f), P(15.2f, 20f));
                    Lines(p, false, P(10.5f, 22.8f), P(13.5f, 22.8f));
                    break;
                case Icon.Lock:
                    // The heavy padlock of a rolling shutter. The keyhole is left out of the body.
                    p.lineWidth = 3f * unit;
                    p.BeginPath();
                    p.MoveTo(P(7f, 11f));
                    p.LineTo(P(7f, 7.5f));
                    p.BezierCurveTo(P(7f, 0.8f), P(17f, 0.8f), P(17f, 7.5f));
                    p.LineTo(P(17f, 11f));
                    p.Stroke();
                    p.lineWidth = 2f * unit;
                    p.BeginPath();
                    p.MoveTo(P(3.5f, 10.5f));
                    p.LineTo(P(20.5f, 10.5f));
                    p.LineTo(P(20.5f, 22.5f));
                    p.LineTo(P(3.5f, 22.5f));
                    p.ClosePath();
                    p.MoveTo(P(11f, 14f));
                    p.LineTo(P(13f, 14f));
                    p.LineTo(P(13f, 19f));
                    p.LineTo(P(11f, 19f));
                    p.ClosePath();
                    p.Fill(FillRule.OddEven);
                    break;
                case Icon.Mark:
                    p.strokeColor = Palette.Ink;
                    p.lineWidth = 4f * unit;
                    for (int pass = 0; pass < 2; pass++)
                    {
                        p.BeginPath();
                        p.MoveTo(P(3f, 4f));
                        p.LineTo(P(12f, 9f));
                        p.LineTo(P(21f, 4f));
                        p.LineTo(P(12f, 21f));
                        p.ClosePath();
                        if (pass == 0) p.Stroke();
                        else p.Fill();
                    }
                    break;
            }
        }

        /// <summary>What lies on the ground. The long guns go along the top to the muzzle on the right and back past the grip and the stock.</summary>
        private void DrawFind(Painter2D p, float unit)
        {
            switch (_icon)
            {
                case Icon.Gun:
                    Cut(p, unit, 1f, 7.5f, 16.5f, 7.5f, 16.5f, 8.8f, 23f, 8.8f, 23f, 11f, 16.5f, 11f, 16.5f, 12.8f, 14.8f, 12.8f, 13.6f, 21f,
                        10.2f, 21f, 11f, 12.8f, 8.6f, 12.8f, 7.4f, 18f, 4.4f, 18f, 5.4f, 12.4f, 1f, 14.5f);
                    break;
                case Icon.Shotgun:
                    Cut(p, unit, 1f, 9.6f, 7f, 8f, 23f, 8f, 23f, 10.2f, 20.5f, 10.2f, 20.5f, 12.8f, 11.5f, 12.8f, 10f, 11.8f, 8.6f, 12.2f, 7.2f, 17f, 4.4f, 17f, 5.2f, 12.6f, 1f, 15f);
                    break;
                case Icon.Sniper:
                    Cut(p, unit, 1f, 11f, 7f, 10f, 23.4f, 10f, 23.4f, 11.8f, 14.5f, 11.8f, 14.5f, 14f, 11f, 14f, 9.8f, 13.2f, 8.4f, 13.4f, 7f, 18.5f, 4.4f, 18.5f, 5.2f, 13.6f, 1f, 16.5f);
                    Cut(p, unit, 7f, 4.6f, 17f, 4.6f, 17f, 7.6f, 13.6f, 7.6f, 13.6f, 9.4f, 10.4f, 9.4f, 10.4f, 7.6f, 7f, 7.6f);
                    break;
                case Icon.Launcher:
                    Cut(p, unit, 1f, 10.2f, 7f, 9f, 9f, 6.4f, 23f, 6.4f, 23f, 12.2f, 9.6f, 12.2f, 8.6f, 13.2f, 7.2f, 18.8f, 4.2f, 18.8f, 5.2f, 13f, 1f, 15.4f);
                    break;
                case Icon.Bow:
                    // Seen from above.
                    Cut(p, unit, 10.6f, 3f, 12f, 1f, 13.4f, 3f, 13.4f, 22.5f, 10.6f, 22.5f);
                    Cut(p, unit, 12f, 5f, 18f, 6.6f, 23f, 11.6f, 20.8f, 12.6f, 16.6f, 9.4f, 12f, 8.4f, 7.4f, 9.4f, 3.2f, 12.6f, 1f, 11.6f, 6f, 6.6f);
                    break;
                case Icon.Pistol:
                    Cut(p, unit, 2f, 5.6f, 21.5f, 5.6f, 21.5f, 10.4f, 13.8f, 10.4f, 12.6f, 13.8f, 10.2f, 13.8f, 8.8f, 21f, 3.6f, 21f, 5f, 11.4f, 2f, 9.8f);
                    break;
                case Icon.Blade:
                    // The handle at the lower left; the blade is widest near the tip.
                    Cut(p, unit, 1.5f, 19.8f, 6.8f, 14.5f, 8f, 14.6f, 18f, 3f, 22.5f, 1.5f, 22.8f, 7f, 11f, 17.6f, 9.8f, 17.4f, 4.2f, 22.5f);
                    break;
                case Icon.Axe:
                    Cut(p, unit, 2.6f, 20.4f, 14.6f, 5.6f, 16.8f, 7.4f, 4.8f, 22.2f);
                    Cut(p, unit, 11.4f, 4.6f, 14.4f, 1.4f, 18.6f, 4.4f, 22.8f, 5.4f, 22.4f, 10.6f, 19f, 14.4f, 17.4f, 10f);
                    break;
                case Icon.Grenade:
                    // With a wooden stick.
                    Cut(p, unit, 2f, 19.8f, 10.8f, 11f, 13f, 13.2f, 4.2f, 22f);
                    Cut(p, unit, 9.4f, 8.8f, 16.4f, 1.8f, 22.2f, 7.6f, 15.2f, 14.6f);
                    break;
                case Icon.Bottle:
                    Cut(p, unit, 10f, 7.4f, 14f, 7.4f, 14f, 10f, 17f, 13f, 17f, 22.4f, 7f, 22.4f, 7f, 13f, 10f, 10f);
                    Cut(p, unit, 12f, 0.6f, 14.8f, 3.6f, 13.4f, 5.8f, 10.6f, 5.8f, 9.4f, 3.4f);
                    break;
                case Icon.Crackers:
                    for (int i = 0; i < 4; i++)
                    {
                        float y = 2f + i * 5.2f;
                        Cut(p, unit, 11.2f, y, 11.2f, y + 3f, 4f, y + 5f, 4f, y + 2f);
                        Cut(p, unit, 12.8f, y, 20f, y + 2f, 20f, y + 5f, 12.8f, y + 3f);
                    }
                    break;
                case Icon.Vest:
                    Cut(p, unit, 5f, 2.4f, 9f, 2.4f, 9.8f, 6.6f, 14.2f, 6.6f, 15f, 2.4f, 19f, 2.4f, 21.6f, 8.6f, 19.6f, 11f, 19.6f, 21.6f, 4.4f, 21.6f, 4.4f, 11f, 2.4f, 8.6f);
                    p.strokeColor = Palette.Ink;
                    p.lineWidth = 1.6f * unit;
                    Lines(p, false, P(7f, 15f), P(17f, 15f));
                    break;
                case Icon.Can:
                    Cut(p, unit, 7.4f, 1.8f, 16.6f, 1.8f, 18f, 4f, 18f, 20f, 16.6f, 22.2f, 7.4f, 22.2f, 6f, 20f, 6f, 4f);
                    p.fillColor = Palette.Ink;
                    Lines(p, true, P(13.4f, 6f), P(8.8f, 13.4f), P(11.6f, 13.4f), P(10.4f, 18.6f));
                    Lines(p, true, P(13.4f, 6f), P(12.4f, 11f), P(15.4f, 11f), P(10.4f, 18.6f));
                    break;
                case Icon.Silencer:
                    Cut(p, unit, 1.4f, 8f, 17f, 8f, 17f, 10f, 22.6f, 10f, 22.6f, 14f, 17f, 14f, 17f, 16f, 1.4f, 16f);
                    p.strokeColor = Palette.Ink;
                    p.lineWidth = 1.4f * unit;
                    for (int i = 0; i < 3; i++) Lines(p, false, P(5f + i * 4f, 9.4f), P(5f + i * 4f, 14.6f));
                    break;
                case Icon.Flame:
                    p.strokeColor = Palette.Ink;
                    p.lineWidth = 3.5f * unit;
                    p.BeginPath();
                    p.MoveTo(P(12.6f, 0.8f));
                    p.BezierCurveTo(P(19f, 6f), P(20.6f, 11f), P(19.4f, 15.6f));
                    p.BezierCurveTo(P(18.2f, 20.4f), P(14.8f, 22.8f), P(12f, 22.8f));
                    p.BezierCurveTo(P(7.6f, 22.8f), P(4.4f, 19.6f), P(4.4f, 15.2f));
                    p.BezierCurveTo(P(4.4f, 11.2f), P(7.2f, 9.4f), P(8.2f, 6f));
                    p.QuadraticCurveTo(P(10f, 8.4f), P(11.4f, 9.2f));
                    p.QuadraticCurveTo(P(13.8f, 5.6f), P(12.6f, 0.8f));
                    p.ClosePath();
                    p.Stroke();
                    p.Fill();
                    break;
                case Icon.Burst:
                    var burst = new float[32];
                    for (int i = 0; i < 16; i++)
                    {
                        float angle = (i * 22.5f - 90f) * Mathf.Deg2Rad, reach = i % 2 == 1 ? 5.2f : i % 4 == 0 ? 11.4f : 8.8f;
                        (burst[i * 2], burst[i * 2 + 1]) = (12f + Mathf.Cos(angle) * reach, 12f + Mathf.Sin(angle) * reach);
                    }
                    Cut(p, unit, burst);
                    break;
                case Icon.Pierce:
                    // An arrow through a plate.
                    Cut(p, unit, 9f, 1.6f, 12.4f, 1.6f, 12.4f, 7.6f, 9f, 7.6f);
                    Cut(p, unit, 9f, 16.4f, 12.4f, 16.4f, 12.4f, 22.4f, 9f, 22.4f);
                    Cut(p, unit, 1f, 10.4f, 14.6f, 10.4f, 14.6f, 6.4f, 23f, 12f, 14.6f, 17.6f, 14.6f, 13.6f, 1f, 13.6f);
                    break;
            }
        }

        /// <summary>A shape with a dark edge, for a sign that has no plate behind it.</summary>
        /// <param name="corners">x and y of each corner on the grid.</param>
        private void Cut(Painter2D p, float unit, params float[] corners)
        {
            p.fillColor = _color;
            p.strokeColor = Palette.Ink;
            p.lineWidth = 3.5f * unit;
            p.BeginPath();
            p.MoveTo(P(corners[0], corners[1]));
            for (int i = 2; i < corners.Length; i += 2) p.LineTo(P(corners[i], corners[i + 1]));
            p.ClosePath();
            p.Stroke();
            p.Fill();
        }

        /// <summary>One of two people who stand back to back.</summary>
        private void Back(Painter2D p, float side)
        {
            Circle(p, 12f + side * 5f, 5.5f, 3.4f, true);
            p.BeginPath();
            p.MoveTo(P(12f + side * 0.9f, 22.5f));
            p.LineTo(P(12f + side * 0.9f, 10.5f));
            p.LineTo(P(12f + side * 5f, 10.5f));
            p.QuadraticCurveTo(P(12f + side * 9.5f, 10.5f), P(12f + side * 9.5f, 15.5f));
            p.LineTo(P(12f + side * 9.5f, 22.5f));
            p.ClosePath();
            p.Fill();
        }

        private void Head(Painter2D p, float x, float y)
        {
            Circle(p, x, y, 3f, true);
            Lines(p, true, P(x - 5f, y + 9f), P(x - 3f, y + 4.5f), P(x + 3f, y + 4.5f), P(x + 5f, y + 9f));
        }

        private void Box(Painter2D p, float x, float y, float width, float height)
        {
            p.BeginPath();
            p.MoveTo(P(x + 1f, y + 1f));
            p.LineTo(P(x + width - 1f, y + 1f));
            p.LineTo(P(x + width - 1f, y + height - 1f));
            p.LineTo(P(x + 1f, y + height - 1f));
            p.ClosePath();
            p.Stroke();
        }

        private void Arc(Painter2D p, float x, float y, float radius, float from, float to)
        {
            p.BeginPath();
            p.Arc(P(x, y), radius * contentRect.width / 24f, from, to);
            p.Stroke();
        }

        private void Circle(Painter2D p, float x, float y, float radius, bool filled)
        {
            p.BeginPath();
            p.Arc(P(x, y), radius * contentRect.width / 24f, 0f, 360f);
            p.ClosePath();
            if (filled) p.Fill();
            else p.Stroke();
        }

        private static void Lines(Painter2D p, bool filled, Vector2 a, Vector2 b)
        {
            p.BeginPath();
            p.MoveTo(a);
            p.LineTo(b);
            if (filled) p.Fill();
            else p.Stroke();
        }

        private static void Lines(Painter2D p, bool filled, Vector2 a, Vector2 b, Vector2 c)
        {
            p.BeginPath();
            p.MoveTo(a);
            p.LineTo(b);
            p.LineTo(c);
            if (filled) p.ClosePath();
            if (filled) p.Fill();
            else p.Stroke();
        }

        private static void Lines(Painter2D p, bool filled, Vector2 a, Vector2 b, Vector2 c, Vector2 d)
        {
            p.BeginPath();
            p.MoveTo(a);
            p.LineTo(b);
            p.LineTo(c);
            p.LineTo(d);
            if (filled) p.ClosePath();
            if (filled) p.Fill();
            else p.Stroke();
        }
    }
}
