using System;
using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>
    /// Help for a thumb on a stick: the view turns slower while the crosshair passes over a living zombie the player can see. It
    /// never turns the view by itself and never touches a mouse, and what the match hears is only where the player looks.
    /// </summary>
    public sealed class AimAssist
    {
        public const float Range = 25f, Slowest = 0.5f;
        /// <summary>Around the middle of a body: its own width, and one degree more, so that far ones are not too thin.</summary>
        private const float Radius = 0.4f, Height = 1.8f, PerMetre = 0.017f;
        /// <summary>Comes and goes this fast, so that the view does not jerk.</summary>
        private const float Seconds = 0.08f;

        private readonly Func<Vector3, Vector3, bool> _hidden;
        private float _amount;

        /// <param name="hidden">Whether a wall stands between two places.</param>
        public AimAssist(Func<Vector3, Vector3, bool> hidden) => _hidden = hidden;

        /// <param name="active">The player turns with a stick now and wants the help.</param>
        /// <returns>What the speed of turning is multiplied with.</returns>
        public float Update(IMatchView view, Vector3 eyes, Vector3 forward, bool active, float dt)
        {
            bool over = active && IsOver(view, eyes, forward);
            _amount = Mathf.MoveTowards(_amount, over ? 1f : 0f, dt / Seconds);
            // Letting go ends it at once, so it is never felt with a mouse.
            if (!active) _amount = 0f;
            return Mathf.Lerp(1f, Slowest, _amount);
        }

        /// <summary>The nearest one on the line counts. Behind the wall that hides it nothing else can be seen either.</summary>
        private bool IsOver(IMatchView view, Vector3 eyes, Vector3 forward)
        {
            float flat = forward.x * forward.x + forward.z * forward.z;
            // Straight up or down there is nobody.
            if (flat < 0.05f) return false;
            IZombieHordeView zombies = view.Zombies;
            float nearest = Range;
            Vector3 place = default;
            for (int slot = 0; slot < zombies.Capacity; slot++)
            {
                ref readonly ZombieState zombie = ref zombies.Get(slot);
                if (zombie.Mode == ZombieMode.Inactive) continue;
                Vector3 to = zombie.Position - eyes;
                float along = (to.x * forward.x + to.z * forward.z) / flat;
                if (along <= 0.3f || along >= nearest) continue;
                float margin = Radius + along * PerMetre;
                float x = to.x - forward.x * along, z = to.z - forward.z * along, y = forward.y * along - to.y;
                if (x * x + z * z > margin * margin || y < -margin || y > Height + margin || PlaysDead(view.Specials, slot)) continue;
                nearest = along;
                place = zombie.Position;
            }
            return nearest < Range && !_hidden(eyes, place + Vector3.up * (Height * 0.7f));
        }

        /// <summary>A stick that suddenly turns slower would give the mannequin away.</summary>
        private static bool PlaysDead(ISpecialView specials, int slot)
        {
            int index = specials.IndexOf(slot);
            return index >= 0 && specials.Get(index).Phase == SpecialPhase.Dormant;
        }
    }
}
