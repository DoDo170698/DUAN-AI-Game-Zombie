using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>
    /// What a current does to whoever gets a shock: the muscles clench at once and tremble while it lets go, and the lamp on his
    /// gun fails for a moment. The same clock for the hands of the player, the bodies of the others and their lamps. It only
    /// illustrates; the match takes health and nothing else.
    /// </summary>
    internal struct ShockTremor
    {
        public const float Seconds = 0.45f;
        /// <summary>
        /// Three flashes within one second are the most that is safe to look at, and one shock makes three. Whoever gets the next
        /// one sooner than this trembles again, but his lamp stays on.
        /// </summary>
        private const float LampRest = 1.35f;
        private const float ClenchSeconds = 0.04f;

        private float _since, _sinceLamp;
        private bool _running, _lamp;

        public bool Running => _running;
        /// <summary>From 1 to 0; most of it lasts until the middle.</summary>
        private float Strength => _running ? 1f - _since * _since / (Seconds * Seconds) : 0f;
        /// <summary>How tight the muscles are, 0 to 1.</summary>
        public float Clenched => Mathf.Clamp01(_since / ClenchSeconds) * Strength * Strength;

        public void Start()
        {
            _since = 0f;
            _running = true;
            if (_lamp) return;
            _sinceLamp = 0f;
            _lamp = true;
        }

        public void Step(float dt)
        {
            _since += dt;
            _sinceLamp += dt;
            _running &= _since < Seconds;
            _lamp &= _sinceLamp < LampRest;
        }

        /// <summary>Between -1 and 1 on every axis, some fifteen times a second. Each part of a body has a number of its own.</summary>
        public Vector3 Tremble(float part) => new Vector3(Shiver(_since, part), Shiver(_since, part + 2.1f), Shiver(_since, part + 4.4f)) * Strength;

        private static float Shiver(float t, float phase) => 0.6f * Mathf.Sin(t * 82f + phase) + 0.4f * Mathf.Sin(t * 131f + phase * 2.3f);

        /// <summary>Both arms pull the gun in and shake it. most: 1 for the player at the hip.</summary>
        public void Clench(ref ViewModelPose pose, float most)
        {
            if (!_running) return;
            float pull = Clenched;
            Vector3 turn = Tremble(1.3f);
            pose.Position += (new Vector3(0f, 0.018f, -0.03f) * pull + Tremble(0f) * 0.008f) * most;
            pose.Rotation = Quaternion.Euler((turn.x * 3f - 8f * pull) * most, turn.y * 2.4f * most, (turn.z * 5f + 6f * pull) * most) * pose.Rotation;
        }

        /// <summary>How much of its light his lamp gives. calm ("Giảm chớp sáng"): it sinks once, softly, and never goes out.</summary>
        public float Lamp(bool calm) => _lamp ? Lamp(_sinceLamp, calm) : 1f;

        internal static float Lamp(float since, bool calm)
        {
            if (since >= Seconds) return 1f;
            if (calm) return 1f - 0.4f * Mathf.Sin(since / Seconds * Mathf.PI);
            // Out, back for a moment, out for longer, half back, once more, and then it catches itself.
            if (since < 0.07f) return 0.03f;
            if (since < 0.12f) return 0.85f;
            if (since < 0.22f) return 0.03f;
            if (since < 0.27f) return 0.6f;
            if (since < 0.32f) return 0.08f;
            return Mathf.Lerp(0.35f, 1f, (since - 0.32f) / (Seconds - 0.32f));
        }
    }
}
