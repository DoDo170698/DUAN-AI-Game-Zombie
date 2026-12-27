using GameZombie.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace GameZombie.Client
{
    /// <summary>
    /// A thin gun on a dark floor is easily walked past. Whoever is near and has it in sight sees a small sign over it, until he
    /// stands there and the prompt takes over.
    /// </summary>
    internal sealed partial class MarkerLayer
    {
        private const float GunSignSize = 30f, GunSignLift = 30f, GunSignRange = 10f, GunSignFade = 2f;

        private readonly GzIcon[] _guns = new GzIcon[4];

        private void CreateGuns()
        {
            for (int i = 0; i < _guns.Length; i++)
            {
                Add(_guns[i] = UiKit.At(new GzIcon(Icon.Gun, GunSignSize), 0f, 0f));
                UiKit.Show(_guns[i], false);
            }
        }

        private void RefreshGuns(HudContext hud)
        {
            int count = 0;
            for (int i = 0; i < hud.View.PickupCount && count < _guns.Length && hud.Watched.AdsProgress <= 0.5f; i++)
            {
                ref readonly PickupState pickup = ref hud.View.Pickup(i);
                if (pickup.Kind != PickupKind.Gun || !pickup.Available) continue;
                float distance = Vector3.Distance(pickup.Position, hud.Watched.Position);
                Vector3 at = pickup.Position + Vector3.up * OverItem;
                if (distance >= GunSignRange || hud.Metres(at) <= AtHandMetres || IsMarked(hud.View, i) || !InSight(hud, at, MarkKind.Pickup)) continue;
                Vector2 position = Project(hud.Camera, at, out bool behind);
                if (behind) continue;
                GzIcon sign = _guns[count++];
                sign.Set(pickup.Gun.Id == WeaponId.Machete ? Icon.Blade : Icon.Gun, Palette.Text);
                sign.style.translate = new Translate(position.x - GunSignSize * 0.5f, position.y - GunSignSize * 0.5f - GunSignLift);
                sign.style.opacity = Mathf.InverseLerp(GunSignRange, GunSignRange - GunSignFade, distance);
                UiKit.Show(sign, true);
            }
            for (; count < _guns.Length; count++) UiKit.Show(_guns[count], false);
        }

        /// <summary>Somebody points at it, which has a sign of its own.</summary>
        private static bool IsMarked(IMatchView view, int pickup)
        {
            for (int id = 0; id < view.SurvivorCount; id++)
            {
                MarkState mark = view.Marks.Of(id);
                if (mark.Kind == MarkKind.Pickup && mark.Slot == pickup) return true;
            }
            return false;
        }
    }
}
