using System;
using System.Collections.Generic;
using GameZombie.Host;
using GameZombie.Sim;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace GameZombie.Client
{
    /// <summary>
    /// The lights on the guns. The one of the eyes the camera uses casts shadows; the nearest teammates have weaker ones
    /// without. Nothing in the match knows about them (07-rendering-plan.md section 2.3).
    /// </summary>
    [DefaultExecutionOrder(20)]
    public sealed class Flashlight : MonoBehaviour
    {
        private const float Range = 25f, FullFrom = 13f, Ahead = 0.3f;
        private const float Cone = 58f, Core = 14f, SideLight = 0.8f;
        /// <summary>With somebody at arm's length the lamp in the hand sinks and its spot grows wide and soft: faces, not one white shirt.</summary>
        private const float WideCone = 98f, WideCore = 44f;
        /// <summary>The card C16 while its owner aims: a narrow beam that reaches as far as the card does.</summary>
        private const float LitCone = 34f, LitRange = 45f, LitScale = 2.2f, LitTeamCone = 26f, LitTeamRange = 25f, LitRate = 9f;
        private const float FillRange = 5f, FillIntensity = 1.2f, FillAlways = 0.12f, FillLight = 0.32f;
        private const float BounceRange = 8f, BounceIntensity = 0.16f, BounceLight = 0.09f;
        private const float HandsRange = 2f, HandsIntensity = 0.2f;
        private const float TeamIntensity = 55f, TeamDistance = 12f, TeamRange = 14f, TeamLight = 0.7f, TeamCone = 44f, TeamCore = 10f;
        private const int TeamLights = 3;
        private static readonly Color Warm = new Color(1f, 0.94f, 0.84f), Cool = new Color(0.8f, 0.9f, 1f);
        /// <summary>Over the left shoulder: from there it shines on the sides of the gun and the arms that the player sees.</summary>
        private static readonly Vector3 s_HandsPlace = new Vector3(-0.2f, 0.45f, -0.35f);
        /// <summary>Behind and above the eyes: whoever stands a metre away then gets only three times as much as who stands at two and a half.</summary>
        private static readonly Vector3 s_FillPlace = new Vector3(0.15f, 0.5f, -0.7f);

        private MatchRunner _runner;
        private Transform _eyes;
        private SurvivorView[] _bodies;
        private Light _own, _bounce, _hands, _fill;
        private Light[] _team = new Light[TeamLights];
        private int[] _carriers = new int[TeamLights];
        /// <summary>What is thin, tall and has no box in the level. By name: the renderers of the level know nothing else about themselves.</summary>
        private static readonly string[] s_PostNames = { "Umbrella_Market", "Radio_Field" };
        private LampLimit.Post[] _posts = Array.Empty<LampLimit.Post>();
        private float[] _teamLimit = new float[TeamLights];
        private float _teamStrength = 1f;
        /// <summary>One for each survivor.</summary>
        private ShockTremor[] _shocks = Array.Empty<ShockTremor>();
        private float _intensity, _wall = FullFrom, _crowd, _lit;
        /// <summary>
        /// Degrees behind the eyes, at most. The upscaler knows how surfaces move but not how light does: a spot that goes on
        /// sliding over a wall after the view has stopped leaves a grid of old and new pixels there.
        /// </summary>
        private float _mostLag = 1.5f;
        /// <summary>Per second; the cone does not open in one jump, for the same reason.</summary>
        private float _crowdRate = 5f;
        private int _lastCarrier = -1;
        private Vector3 _last;
        private bool _fresh = true;
        private bool _on = true;

        /// <summary>For the haze in the beams.</summary>
        internal Light Own => _own;
        internal Light[] Team => _team;

        /// <summary>Whose eyes the camera uses.</summary>
        public int CarrierId { get; set; }
        /// <summary>"Giảm chớp sáng": the lamp of somebody who gets a shock sinks softly instead of flickering.</summary>
        public bool Calm { get; set; }

        public bool On
        {
            get => _on;
            set
            {
                _on = value;
                if (_on) return;
                _own.enabled = _bounce.enabled = _hands.enabled = _fill.enabled = false;
                _fresh = true;
                foreach (Light light in _team) light.enabled = false;
            }
        }

        public void Begin(MatchRunner runner, Transform eyes)
        {
            _runner = runner;
            _eyes = eyes;
            _bodies = FindObjectsByType<SurvivorView>();
            Array.Sort(_bodies, (a, b) => a.SurvivorId.CompareTo(b.SurvivorId));
            _shocks = new ShockTremor[_bodies.Length];
            _runner.GameplayEventRaised += OnGameplayEvent;
            _posts = FindPosts();
            _own = Create("Flashlight", Cone, Core, Range);
            _own.shadows = LightShadows.Soft;
            _own.shadowBias = 0.4f;
            // The body around the camera must not stand in its own light.
            _own.shadowNearPlane = 0.9f;
            _own.GetComponent<UniversalAdditionalLightData>().softShadowQuality = SoftShadowQuality.Low;
            _bounce = Create("Flashlight Bounce", Cone, Core, BounceRange);
            _bounce.type = LightType.Point;
            _hands = Create("Flashlight Hands", Cone, Core, HandsRange);
            _hands.type = LightType.Point;
            _fill = Create("Flashlight Fill", Cone, Core, FillRange);
            _fill.type = LightType.Point;
            _fill.color = Cool;
            for (int i = 0; i < TeamLights; i++) _team[i] = Create("Teammate Light", TeamCone, TeamCore, TeamRange);
        }

        /// <summary>For films from outside: nobody holds the lamp of the eyes, and all six have that of a teammate wherever they are.</summary>
        /// <param name="shadows">So many of them throw shadows.</param>
        internal void LightEverybody(float strength, int shadows)
        {
            CarrierId = -1;
            _teamStrength = strength;
            foreach (Light light in _team) Destroy(light.gameObject);
            _team = new Light[_bodies.Length];
            _carriers = new int[_bodies.Length];
            _teamLimit = new float[_bodies.Length];
            for (int i = 0; i < _team.Length; i++)
            {
                _team[i] = Create("Survivor Light", TeamCone, TeamCore, TeamRange);
                // Not on the gun it sits on.
                _team[i].shadowNearPlane = 0.15f;
                _team[i].shadowBias = 0.4f;
                _team[i].shadows = i < shadows ? LightShadows.Soft : LightShadows.None;
                _team[i].GetComponent<UniversalAdditionalLightData>().softShadowQuality = SoftShadowQuality.Medium;
            }
        }

        private void OnDestroy()
        {
            if (_runner != null) _runner.GameplayEventRaised -= OnGameplayEvent;
        }

        private void OnGameplayEvent(GameplayEvent e)
        {
            if (e.Type == GameplayEventType.ShockArc && (uint)e.ActorId < (uint)_shocks.Length) _shocks[e.ActorId].Start();
        }

        private float Power(int survivorId) => (uint)survivorId < (uint)_shocks.Length ? _shocks[survivorId].Lamp(Calm) : 1f;

        private static LampLimit.Post[] FindPosts()
        {
            var posts = new List<LampLimit.Post>();
            foreach (MeshRenderer renderer in FindObjectsByType<MeshRenderer>())
            {
                Transform piece = renderer.transform;
                if (Array.IndexOf(s_PostNames, piece.name) < 0) piece = piece.parent;
                if (piece == null || Array.IndexOf(s_PostNames, piece.name) < 0) continue;
                Bounds bounds = renderer.bounds;
                var foot = new Vector3(piece.position.x, bounds.min.y, piece.position.z);
                // Every level of detail is a renderer of its own.
                if (!posts.Exists(post => (post.Foot - foot).sqrMagnitude < 0.04f)) posts.Add(new LampLimit.Post { Foot = foot, Height = bounds.size.y });
            }
            return posts.ToArray();
        }

        private Light Create(string label, float angle, float inner, float range)
        {
            var light = new GameObject(label).AddComponent<Light>();
            light.transform.SetParent(transform, false);
            light.type = LightType.Spot;
            light.color = Warm;
            light.spotAngle = angle;
            light.innerSpotAngle = inner;
            light.range = range;
            light.shadows = LightShadows.None;
            light.enabled = false;
            light.gameObject.AddComponent<UniversalAdditionalLightData>();
            return light;
        }

        private void LateUpdate()
        {
            IMatchView view = _runner.View;
            if (!_runner.Paused) for (int i = 0; i < _shocks.Length; i++) _shocks[i].Step(Time.deltaTime);
            if (view == null || !_on) return;
            if (CarrierId >= 0) LightOwn(view);
            LightTeam(view);
        }

        private void LightOwn(IMatchView view)
        {
            _own.enabled = _bounce.enabled = _hands.enabled = _fill.enabled = view.Survivor(CarrierId).Life != LifeState.Dead;
            if (!_own.enabled)
            {
                _fresh = true;
                return;
            }
            // The first picture of a match, or eyes that are somewhere else all at once: nothing to adapt from.
            bool jump = _fresh || _lastCarrier != CarrierId || (_eyes.position - _last).sqrMagnitude > 4f;
            _lastCarrier = CarrierId;
            _fresh = false;
            _last = _eyes.position;
            Vector3 place = _eyes.TransformPoint(new Vector3(0.1f, -0.08f, Ahead));
            // The hand follows the eyes a moment later.
            Quaternion turn = jump ? _eyes.rotation : Quaternion.Slerp(_own.transform.rotation, _eyes.rotation, 1f - Mathf.Exp(-22f * Time.deltaTime));
            turn = Quaternion.RotateTowards(_eyes.rotation, turn, _mostLag);
            _own.transform.SetPositionAndRotation(place, turn);
            float wall = Physics.SphereCast(_eyes.position, 0.15f, _eyes.forward, out RaycastHit hit, FullFrom, GameLayers.WorldMask) ? hit.distance : FullFrom;
            float adapt = jump ? 1f : 1f - Mathf.Exp(-9f * Time.deltaTime);
            _crowd = Mathf.Lerp(_crowd, LampLimit.Crowding(view, _eyes.position, _eyes.forward), jump ? 1f : 1f - Mathf.Exp(-_crowdRate * Time.deltaTime));
            _lit = Mathf.MoveTowards(jump ? 0f : _lit, CardRules.IsLampLit(view, CarrierId) ? 1f : 0f, LitRate * Time.deltaTime);
            _own.spotAngle = Mathf.Lerp(Mathf.Lerp(Cone, LitCone, _lit), WideCone, _crowd);
            _own.innerSpotAngle = Mathf.Lerp(Core, WideCore, _crowd);
            _own.range = Mathf.Lerp(Range, LitRange, _lit);
            float wanted = Wanted(view, place, turn, wall);
            // Down fast, up slowly: what burns out is seen at once.
            _intensity = Mathf.Lerp(_intensity, wanted, jump ? 1f : 1f - Mathf.Exp((wanted < _intensity ? -20f : -9f) * Time.deltaTime));
            _own.intensity = _intensity;
            _wall = Mathf.Lerp(_wall, wall, adapt);
            Bounce();
            float power = Power(CarrierId);
            _own.intensity *= power;
            _bounce.intensity *= power;
            _hands.intensity *= power;
            _fill.intensity *= power;
        }

        /// <summary>
        /// What the lit spot throws back. In a closed room a real lamp gives everything beside the beam a little light too;
        /// without that the walls next to the spot and whoever stands there are plain black. The gun and the hands get theirs
        /// from behind: the player sees the side that is turned away from the spot, and in a dark room that is a black shape.
        /// </summary>
        private void Bounce()
        {
            Vector3 place = _eyes.position + _eyes.forward * Mathf.Min(_wall * 0.5f, 2f);
            _bounce.transform.position = place;
            _bounce.intensity = LampLimit.Around(place, BounceLight, BounceIntensity * Mathf.Lerp(1f, 0.4f, _wall / FullFrom));
            _hands.transform.position = _eyes.TransformPoint(s_HandsPlace);
            _hands.intensity = HandsIntensity * Mathf.Lerp(1f, 0.6f, _wall / FullFrom) * Mathf.Lerp(1f, 0.5f, _crowd);
            place = _eyes.TransformPoint(s_FillPlace);
            // Not through a wall behind the back.
            if (Physics.Linecast(_eyes.position, place, out RaycastHit back, GameLayers.WorldMask)) place = Vector3.Lerp(_eyes.position, back.point, 0.7f);
            _fill.transform.position = place;
            _fill.intensity = LampLimit.Around(place, FillLight, FillIntensity * Mathf.Lerp(FillAlways, 1f, _crowd));
        }

        /// <summary>Like an eye that adapts: full strength into the distance, a fraction of it on a wall or a face close by.</summary>
        private float Wanted(IMatchView view, Vector3 place, Quaternion turn, float wall)
        {
            float most = LampLimit.Strongest(_eyes.position, place, turn, _own.spotAngle, _own.innerSpotAngle, SideLight, Strength(wall) * Mathf.Lerp(1f, LitScale, _lit));
            most = LampLimit.Posts(_posts, place, turn * Vector3.forward, _own.spotAngle, _own.innerSpotAngle, most);
            return LampLimit.Bodies(view, CarrierId, place, turn * Vector3.forward, _own.spotAngle, _own.innerSpotAngle, most);
        }

        /// <summary>As much as makes the spot equally bright at any distance; less close by, where a white wall fills the view and burns out.</summary>
        private static float Strength(float distance)
        {
            float way = Mathf.Clamp(distance - Ahead, 0.3f, FullFrom);
            return way * way * Mathf.Lerp(0.45f, 0.95f, way / FullFrom);
        }

        private void LightTeam(IMatchView view)
        {
            Vector3 eye = _eyes.position;
            int used = 0;
            for (; used < _team.Length; used++)
            {
                int nearest = -1;
                float best = TeamDistance;
                for (int id = 0; id < _bodies.Length; id++)
                {
                    if (id == CarrierId || Array.IndexOf(_carriers, id, 0, used) >= 0 || !_bodies[id].Body.Armed) continue;
                    // With a lamp for everybody each keeps his own.
                    float distance = CarrierId < 0 ? id : Vector3.Distance(view.Survivor(id).Position, eye);
                    if (distance < best) (nearest, best) = (id, distance);
                }
                if (nearest < 0) break;
                bool changed = _carriers[used] != nearest || !_team[used].enabled;
                _carriers[used] = nearest;
                Transform muzzle = _bodies[nearest].Body.Muzzle;
                _team[used].enabled = true;
                Vector3 from = muzzle.position + muzzle.forward * 0.03f, forward = muzzle.forward;
                _team[used].transform.SetPositionAndRotation(from, muzzle.rotation);
                // From behind the muzzle: a ball that starts inside a wall does not see it.
                bool lit = CardRules.IsLampLit(view, nearest);
                float cone = _team[used].spotAngle = lit ? LitTeamCone : TeamCone;
                _team[used].range = lit ? LitTeamRange : TeamRange;
                float free = Physics.SphereCast(from - forward * 0.3f, 0.1f, forward, out RaycastHit hit, TeamRange, GameLayers.WorldMask) ? Mathf.Max(hit.distance - 0.2f, 0f) : TeamRange;
                float most = Mathf.Min(lit ? TeamIntensity * LitScale : TeamIntensity, TeamLight * Mathf.Max(free * free, 0.1f));
                most = LampLimit.Posts(_posts, from, forward, cone, TeamCore, most);
                most = LampLimit.Bodies(view, nearest, from, forward, cone, TeamCore, most);
                _teamLimit[used] = changed ? most : Mathf.Lerp(_teamLimit[used], most, 1f - Mathf.Exp(-9f * Time.deltaTime));
                _team[used].intensity = _teamLimit[used] * Mathf.Clamp01((TeamDistance - best) / 3f) * _teamStrength * Power(nearest);
            }
            for (; used < _team.Length; used++) _team[used].enabled = false;
        }
    }
}
