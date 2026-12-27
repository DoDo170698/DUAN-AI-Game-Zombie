using System;
using System.Collections.Generic;
using GameZombie.Sim;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace GameZombie.Client
{
    /// <summary>
    /// The real light of the last stand: a lamp over each circle, the light of the cart, and the yard that goes dark with the
    /// first broken speaker. Nothing of it is baked. Only the nearest powered lamp throws a shadow.
    /// </summary>
    internal sealed class StageLights
    {
        private const float Height = 6.6f, Powered = 100f, Waiting = 14f, Ember = 2.5f, CartStrength = 11f, NightStrength = 36f, CartRange = 7f, NightRange = 10f, RimStrength = 34f, RimGrows = 0.35f, DarkSeconds = 1.2f, ShadowReach = 24f;
        private const string YardLamp = "Flood", YardBeam = "Light Cone";
        private static readonly Color Stage = new Color(0.86f, 0.93f, 1f), Hot = new Color(1f, 0.42f, 0.16f), Night = new Color(0.66f, 0.74f, 0.92f);

        private readonly Light[] _lamps;
        private readonly Light _cart, _rim;
        private readonly Light[] _yard;
        private readonly float[] _yardFull;
        private readonly Renderer[] _yardBeams;
        private readonly Volume _volume;
        private readonly VolumeProfile _profile;
        /// <summary>In the dark the cart paints the yard around it: hot pink, and violet as long as a wave is coming.</summary>
        private static readonly Color Show = new Color(1f, 0.2f, 0.4f), Warning = new Color(0.62f, 0.24f, 1f);
        private float _dark, _clock, _warning;

        public StageLights(Transform parent, IReadOnlyList<CircleDef> circles)
        {
            _lamps = new Light[circles.Count];
            for (int i = 0; i < _lamps.Length; i++)
            {
                Light lamp = _lamps[i] = Create(parent, "Stage Lamp " + i, LightType.Spot, 12f);
                lamp.transform.SetPositionAndRotation(circles[i].Center + Vector3.up * Height, Quaternion.LookRotation(Vector3.down, Vector3.forward));
                // Its edge is the edge of the circle.
                lamp.spotAngle = 2f * Mathf.Atan(5.4f / Height) * Mathf.Rad2Deg;
                // Brightest in the middle, or the ground looks like a grey sticker.
                lamp.innerSpotAngle = 2f * Mathf.Atan(1.6f / Height) * Mathf.Rad2Deg;
                lamp.color = Stage;
            }
            _cart = Create(parent, "Cart Light", LightType.Point, CartRange);
            // From the top of the arch on his hat and shoulders: a warm outline that parts him from the night.
            _rim = Create(parent, "Showman Rim", LightType.Spot, 8f);
            _rim.spotAngle = 58f;
            _rim.innerSpotAngle = 30f;
            _rim.color = new Color(1f, 0.74f, 0.42f);

            _yard = Array.FindAll(UnityEngine.Object.FindObjectsByType<Light>(), light => light.name == YardLamp && light.enabled);
            _yardFull = Array.ConvertAll(_yard, light => light.intensity);
            _yardBeams = Array.FindAll(UnityEngine.Object.FindObjectsByType<MeshRenderer>(), beam => beam.name == YardBeam
                && Array.Exists(_yard, light => (light.transform.position - beam.transform.position).sqrMagnitude < 0.25f));

            var volume = new GameObject("Dark Yard");
            volume.transform.SetParent(parent, false);
            _volume = volume.AddComponent<Volume>();
            _profile = ScriptableObject.CreateInstance<VolumeProfile>();
            // The exposure belongs to BrightnessVolume; a filter leaves the player's setting alone.
            _profile.Add<ColorAdjustments>().colorFilter.Override(Night);
            _volume.profile = _profile;
            _volume.priority = 5f;
            _volume.weight = 0f;
            _volume.enabled = false;
        }

        public void Release()
        {
            UnityEngine.Object.Destroy(_profile);
        }

        private static Light Create(Transform parent, string name, LightType type, float range)
        {
            var light = new GameObject(name).AddComponent<Light>();
            light.transform.SetParent(parent, false);
            light.type = type;
            light.range = range;
            light.shadows = LightShadows.None;
            light.enabled = false;
            light.gameObject.AddComponent<UniversalAdditionalLightData>();
            return light;
        }

        public void Update(in BossState boss, IBossView view, BossCart cart, Vector3 eye, bool calm, float dt)
        {
            _clock += dt;
            int nearest = -1;
            float best = ShadowReach * ShadowReach;
            int count = Mathf.Min(_lamps.Length, view.CircleCount);
            for (int i = 0; i < _lamps.Length; i++)
            {
                Light lamp = _lamps[i];
                float wanted = 0f;
                if (i < count)
                {
                    CircleMode mode = view.Circle(i).Mode;
                    bool sent = boss.HintCircle == i && mode == CircleMode.Ready;
                    // One slow blink a second, and none for whoever asked for fewer flashes.
                    wanted = mode == CircleMode.Powered ? Powered : mode == CircleMode.Ready ? Waiting * (sent ? 2.5f + (calm ? 0f : 2f * Mathf.Sin(_clock * 6.28f)) : 1f)
                        : mode == CircleMode.Burnt ? Ember : 0f;
                    lamp.color = mode == CircleMode.Burnt ? Hot : Stage;
                    float distance = (lamp.transform.position - eye).sqrMagnitude;
                    if (mode == CircleMode.Powered && distance < best) (nearest, best) = (i, distance);
                }
                lamp.intensity = Mathf.MoveTowards(lamp.intensity, wanted, dt * Powered * 6f);
                lamp.enabled = lamp.intensity > 0.05f;
            }
            for (int i = 0; i < _lamps.Length; i++) _lamps[i].shadows = i == nearest ? LightShadows.Soft : LightShadows.None;

            // Pink with one group of its bulbs, blue with the other.
            Vector3 lamps = cart.Lamps, color = new Vector3(1f, 0.32f, 0.5f) * lamps.x + new Vector3(0.3f, 0.75f, 1f) * lamps.y;
            float strongest = Mathf.Max(color.x, Mathf.Max(color.y, color.z));
            _cart.enabled = cart.IsShown && strongest > 0.02f;
            if (_cart.enabled)
            {
                // A lamp in front of the speakers by day; over his head at night, where it reaches four or five metres of ground.
                _warning = Mathf.MoveTowards(_warning, boss.Act == BossAct.WaveWindup ? 1f : 0f, dt * 4f);
                _cart.transform.position = cart.Place + cart.Turn * Vector3.Lerp(BossLayout.Lamps, BossLayout.NightLamp, _dark);
                _cart.range = Mathf.Lerp(CartRange, NightRange, _dark);
                _cart.color = Color.Lerp(Color.Lerp(Color.white, new Color(color.x, color.y, color.z) / strongest, 0.7f), Color.Lerp(Show, Warning, _warning), _dark);
                _cart.intensity = Mathf.Lerp(CartStrength * strongest * (1f - 0.22f * cart.Broken), NightStrength * Mathf.Lerp(0.6f, 1f, strongest) * Mathf.Clamp01(lamps.z / 0.5f), _dark);
            }

            _rim.enabled = cart.IsShown && lamps.z > 0.02f;
            if (_rim.enabled)
            {
                _rim.transform.position = cart.Place + cart.Turn * BossLayout.RimLamp;
                _rim.transform.rotation = Quaternion.LookRotation(cart.Turn * (BossLayout.RimAim - BossLayout.RimLamp));
                _rim.intensity = RimStrength * Mathf.Min(1f, lamps.z / 0.75f) * (1f + RimGrows * Mathf.Min(cart.Broken, 2));
            }

            // It stays dark to the end; the coach that comes has its own lights.
            float dark = Mathf.MoveTowards(_dark, cart.IsShown && cart.Broken >= 1 ? 1f : 0f, dt / DarkSeconds);
            if (dark == _dark) return;
            if (_dark == 0f && (_yard.Length == 0 || _yardBeams.Length == 0))
                Debug.LogError($"The yard cannot go dark: {_yard.Length} lights called \"{YardLamp}\" and {_yardBeams.Length} beams called \"{YardBeam}\" next to them.");
            _dark = dark;
            _volume.weight = dark;
            _volume.enabled = dark > 0f;
            for (int i = 0; i < _yard.Length; i++)
            {
                if (_yard[i] == null) continue;
                _yard[i].intensity = _yardFull[i] * (1f - dark);
                _yard[i].enabled = dark < 1f;
            }
            foreach (Renderer beam in _yardBeams) if (beam != null) beam.enabled = dark < 0.5f;
        }
    }
}
