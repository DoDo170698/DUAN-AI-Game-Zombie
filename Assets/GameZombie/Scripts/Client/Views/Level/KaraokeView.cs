using GameZombie.Host;
using GameZombie.Sim;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace GameZombie.Client
{
    /// <summary>
    /// The light of a room to sing in while its song plays: a coloured lamp that turns under the ceiling and one at the box, both
    /// on the beat, and both go down with the current at the end. Nothing of it is baked. Every machine sees the same colours.
    /// </summary>
    internal sealed class KaraokeView
    {
        /// <summary>Of the songs in tools/audio/karaoke.py: seconds of a beat, the first beat, and how long the box takes to die.</summary>
        internal const float Beat = 0.6f, First = 0.36f, Dying = 1.25f;
        private const float CeilingStrength = 16f, CeilingRange = 6.5f, BoxStrength = 7f, BoxRange = 4.5f, Between = 0.35f, Steady = 0.6f;
        private const float UnderCeiling = 0.3f, Highest = 4f, Tilt = 20f, BeatsPerTurn = 8f, ShadowDistance = 24f, FarthestSeen = 60f;
        private static readonly Color[] Colours = { new Color(1f, 0.18f, 0.62f), new Color(0.16f, 0.8f, 1f), new Color(1f, 0.6f, 0.14f), new Color(0.55f, 0.25f, 1f) };

        private readonly Transform _parent;
        private readonly Light[] _ceiling, _box;

        public KaraokeView(Transform parent, int count)
        {
            _parent = parent;
            _ceiling = new Light[count];
            _box = new Light[count];
        }

        /// <param name="calm">"Reduce flashes": the colours flow into one another and nothing blinks.</param>
        public void Draw(IMatchView view, Vector3 eye, bool calm)
        {
            float seconds = view.Config.Gear.karaokeSeconds;
            for (int id = 0; id < _ceiling.Length; id++)
            {
                ref readonly KaraokeState set = ref view.Karaoke.Speaker(id);
                float far = Vector3.Distance(eye, view.Level.Karaoke[id].Room);
                bool shines = set.Mode == KaraokeMode.Playing && far < FarthestSeen;
                if (shines && _ceiling[id] == null) Create(id, view.Level.Karaoke[id]);
                if (_ceiling[id] == null) continue;
                _ceiling[id].enabled = _box[id].enabled = shines;
                if (!shines) continue;
                float played = seconds - set.Left, strength = Strength(played, seconds, calm);
                _ceiling[id].color = Colour(played, id, calm);
                _ceiling[id].intensity = CeilingStrength * strength;
                _ceiling[id].shadows = far < ShadowDistance ? LightShadows.Soft : LightShadows.None;
                _ceiling[id].transform.localRotation = Quaternion.Euler(0f, 360f * played / (Beat * BeatsPerTurn) * (calm ? 0.25f : 1f), 0f) * Quaternion.Euler(90f - Tilt, 0f, 0f);
                _box[id].color = Colour(played, id + 1, calm);
                _box[id].intensity = BoxStrength * strength;
            }
        }

        /// <summary>From 0 to 1: a blow on every beat, 100 in a minute, and down at the end like the voice.</summary>
        /// <param name="played">Seconds since the switch.</param>
        internal static float Strength(float played, float seconds, bool calm)
        {
            float power = Mathf.Clamp01(played / First) * Mathf.Clamp01((seconds - played) / Dying);
            return power * (calm ? Steady : Mathf.Lerp(Between, 1f, Mathf.Exp(-4f * Mathf.Repeat((played - First) / Beat, 1f))));
        }

        /// <summary>Another one every second beat.</summary>
        internal static Color Colour(float played, int id, bool calm)
        {
            float step = Mathf.Max(0f, played - First) / (Beat * 2f);
            int at = (int)step + id;
            if (!calm) return Colours[at % Colours.Length];
            return Color.Lerp(Colours[at % Colours.Length], Colours[(at + 1) % Colours.Length], Mathf.SmoothStep(0f, 1f, step - (int)step));
        }

        private void Create(int id, in KaraokeDef set)
        {
            Vector3 above = set.Room + Vector3.up;
            float height = Physics.Raycast(above, Vector3.up, out RaycastHit ceiling, Highest, GameLayers.WorldMask) ? 1f + ceiling.distance : 1f + Highest * 0.5f;
            _ceiling[id] = Lamp("Karaoke Ceiling", LightType.Spot, set.Room + Vector3.up * (height - UnderCeiling), CeilingRange);
            _ceiling[id].spotAngle = 140f;
            _ceiling[id].innerSpotAngle = 60f;
            // Out of the box, so that it lights its front and not its inside.
            Vector3 way = set.Room + Vector3.up * (set.Speaker.y - set.Room.y) - set.Speaker;
            _box[id] = Lamp("Karaoke Box", LightType.Point, set.Speaker + Vector3.ClampMagnitude(way, 0.7f), BoxRange);
        }

        private Light Lamp(string name, LightType type, Vector3 place, float range)
        {
            var light = new GameObject(name).AddComponent<Light>();
            light.transform.SetParent(_parent, false);
            light.transform.position = place;
            light.type = type;
            light.range = range;
            light.shadows = LightShadows.None;
            light.gameObject.AddComponent<UniversalAdditionalLightData>();
            return light;
        }
    }
}
