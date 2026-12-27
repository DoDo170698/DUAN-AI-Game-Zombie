using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>
    /// Turns the view with the right stick. A stick says how fast, a mouse says how far: everything here is degrees per second, and
    /// the way turned in a second is the same at 30 and at 144 frames.
    /// </summary>
    public sealed class StickLook
    {
        /// <summary>
        /// On top of the one the Input System takes off every stick (0.125 of its way, and everything above 0.925 is full). A worn
        /// stick rests as far out as 0.17.
        /// </summary>
        public const float DeadZone = 0.06f;
        /// <summary>Degrees per second at speed 1 with the stick all the way out, and what is added while it stays there.</summary>
        public const float YawSpeed = 150f, PitchSpeed = 100f, YawExtra = 130f, PitchExtra = 40f;
        /// <summary>How far out counts as all the way, and how long the extra speed takes to come.</summary>
        public const float FullFrom = 0.97f, ExtraSeconds = 0.35f;
        /// <summary>While the gun is at the eye. There is no extra speed then.</summary>
        public const float AimScale = 0.55f;
        /// <summary>Small movements stay small: half the way out turns at a quarter of the speed.</summary>
        private const float Curve = 2f;
        /// <summary>After a picture that took long the view must not have turned right round.</summary>
        private const float LongestStep = 0.1f;

        private float _extra;

        /// <summary>A round dead zone: no direction snaps to an axis, and right outside of it the way begins at zero.</summary>
        public static Vector2 Round(Vector2 stick, float zone = DeadZone)
        {
            float way = stick.magnitude;
            if (way <= zone) return Vector2.zero;
            return stick / way * Mathf.InverseLerp(zone, 1f, way);
        }

        /// <summary>The same with the curve for turning.</summary>
        public static Vector2 Shape(Vector2 stick)
        {
            Vector2 round = Round(stick);
            float way = round.magnitude;
            return way <= 0f ? Vector2.zero : round * Mathf.Pow(way, Curve - 1f);
        }

        /// <param name="speed">The setting of the player.</param>
        /// <param name="aim">0 from the hip, 1 with the gun at the eye.</param>
        /// <param name="help">1, or less while the crosshair passes over a zombie.</param>
        /// <returns>Degrees to turn in this frame: x right, y up.</returns>
        public Vector2 Turn(Vector2 stick, float dt, float speed, bool invert, float aim, float help)
        {
            dt = Mathf.Min(dt, LongestStep);
            Vector2 shape = Shape(stick);
            if (shape == Vector2.zero || dt <= 0f)
            {
                if (dt > 0f) _extra = 0f;
                return Vector2.zero;
            }
            float extra = 0f;
            if (stick.magnitude < FullFrom) _extra = 0f;
            else
            {
                // The mean over the frame. The ramp may end inside it.
                float until = Mathf.Min(dt, (1f - _extra) * ExtraSeconds), end = Mathf.Min(1f, _extra + until / ExtraSeconds);
                extra = ((_extra + end) * 0.5f * until + (dt - until)) / dt * (1f - aim);
                _extra = end;
            }
            float scale = dt * speed * Mathf.Lerp(1f, AimScale, aim) * help;
            return new Vector2(shape.x * (YawSpeed + YawExtra * extra), shape.y * (PitchSpeed + PitchExtra * extra) * (invert ? -1f : 1f)) * scale;
        }
    }
}
