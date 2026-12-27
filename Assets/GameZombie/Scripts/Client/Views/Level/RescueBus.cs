using System.Collections.Generic;
using GameZombie.Host;
using GameZombie.Sim;
using UnityEngine;
using Random = UnityEngine.Random;

namespace GameZombie.Client
{
    /// <summary>
    /// The gate in the north wall of the station yard, and the coach that comes through it when the stand is over. A picture only:
    /// it reads the clock of the match, has no collider and changes nothing. The wall behind the picture keeps its own, so nobody
    /// gets to where the coach drives. Made by RescueBusBuilder; its origin is the middle of the rescue zone.
    /// </summary>
    [DefaultExecutionOrder(20)]
    public sealed class RescueBus : MonoBehaviour
    {
        /// <summary>One leaf turns, the other runs behind the wall.</summary>
        internal const float LeafSwing = 88f, EastShut = -6.3f, EastSlide = 4.35f;
        private const float BeamReach = 30f, Beam = 220f, Dipped = 0.75f, DipSeconds = 1.2f, BrakeGlow = 9f, WheelDust = 26f, LeaveAfter = 1f;

        [Tooltip("Turns and moves; the body on it nods and leans.")]
        [SerializeField] private Transform _coach, _body;
        [SerializeField] private Transform _westLeaf, _eastLeaf;
        [Tooltip("What lies behind the gate. Only there while somebody can look through it.")]
        [SerializeField] private GameObject _road;
        [SerializeField] private GameObject _brakeLamps;
        [Tooltip("The only two lights: one for both headlights, one red one behind.")]
        [SerializeField] private Light _headlight, _brakeLight;
        [SerializeField] private Transform[] _lenses = new Transform[0];

        private MatchRunner _runner;
        private StreetLife _street;
        private float _left = float.PositiveInfinity, _ended, _dustDue;
        private bool _shadows;

        /// <summary>From CombatVfx. Null in pictures.</summary>
        internal ParticleSystem Dust { get; set; }

        /// <summary>Of the engine, in the nose. Where the coach will set off from, as long as it is not there.</summary>
        internal Vector3 Place { get; private set; }
        internal Vector3 Gate => transform.position + new Vector3((RescueBusTrack.GateWest + RescueBusTrack.GateEast) * 0.5f, 1.5f, RescueBusTrack.Wall);

        /// <summary>A bullet that the plain wall behind the gate stopped has hit iron.</summary>
        internal bool Covers(Vector3 point)
        {
            Vector3 at = point - transform.position;
            return at.x > RescueBusTrack.GateWest && at.x < RescueBusTrack.GateEast && at.y < 3.5f && Mathf.Abs(at.z - RescueBusTrack.Face) < 0.2f;
        }

        /// <param name="owner">It goes with the level.</param>
        /// <returns>Null in a level without a rescue.</returns>
        internal static RescueBus Create(RescueBus prefab, Transform owner, MatchRunner runner, StreetLife street)
        {
            var level = FindAnyObjectByType<LevelDefinition>();
            if (level == null || level.RadioPosition == Vector3.zero || !TakeWall(level.RescueZoneCenter)) return null;
            RescueBus bus = Instantiate(prefab, level.RescueZoneCenter, Quaternion.identity, owner);
            bus._runner = runner;
            bus._street = street;
            bus.Show(float.PositiveInfinity, false, 0f);
            return bus;
        }

        /// <summary>
        /// The saved level has a plain wall there, whose light is baked. Two of its pieces and what hangs on them make room for the
        /// gate. What stands on top of them stays.
        /// </summary>
        /// <returns>False, and nothing is touched, where the wall is not the one this was made for.</returns>
        internal static bool TakeWall(Vector3 zone)
        {
            GameObject yard = GameObject.Find("Environment/F");
            if (yard == null) return false;
            var pieces = new List<GameObject>();
            int walls = 0;
            foreach (string kind in new[] { "Walls", "Street" })
            {
                Transform group = yard.transform.Find(kind);
                if (group == null) continue;
                foreach (Transform piece in group)
                {
                    Vector3 at = piece.position - zone;
                    if (at.x < RescueBusTrack.GateWest || at.x > RescueBusTrack.GateEast || at.z < RescueBusTrack.Wall - 0.8f || at.z > RescueBusTrack.Wall + 0.3f) continue;
                    if (kind == "Walls") walls++;
                    pieces.Add(piece.gameObject);
                }
            }
            if (walls != 2)
            {
                Debug.LogWarning("No rescue coach: " + walls + " pieces of wall where its gate belongs, not 2.");
                return false;
            }
            foreach (GameObject piece in pieces) piece.SetActive(false);
            return true;
        }

        private void LateUpdate()
        {
            IMatchView view = _runner.View;
            if (view == null) return;
            float dt = FrameClock.Seconds * _runner.SpeedMultiplier;
            bool ended = view.Match.Phase == MatchPhase.Ended;
            // Behind the results the match stands still, the coach does not.
            if (!ended && _runner.Paused) dt = 0f;
            _left = RescueBusTrack.Follow(_left, ended ? _left - dt : RescueBusTrack.SecondsLeft(view), dt);
            // It goes with those who got in, and also without those who did not.
            bool leaves = ended && (view.Match.Result == MatchResult.Won || view.Match.Reason == LossReason.ZoneEmpty);
            _ended = leaves ? _ended + dt : 0f;
            // Most of the match: nothing to see and nothing to move.
            if (_left <= RescueBusTrack.GateOpens || _road.activeSelf) Show(_left, _ended > LeaveAfter, dt);
        }

        /// <param name="left">Seconds until it stands at the gate.</param>
        internal void Show(float left, bool leaves, float dt)
        {
            bool gone = false;
            CoachPose pose = leaves ? RescueBusTrack.Leaving(_ended - LeaveAfter, out gone) : RescueBusTrack.Coming(left);
            float open = RescueBusTrack.GateOpen(left);
            bool there = open > 0f && !gone;
            Set(_road, open > 0f);
            Set(_coach.gameObject, there);
            _westLeaf.localRotation = Quaternion.Euler(0f, -LeafSwing * open, 0f);
            Vector3 east = _eastLeaf.localPosition;
            east.x = EastShut + EastSlide * open;
            _eastLeaf.localPosition = east;
            _coach.localPosition = pose.Position;
            _coach.localRotation = Quaternion.Euler(0f, pose.Yaw, 0f);
            // The engine shakes it a little, standing or not.
            _body.localRotation = Quaternion.Euler(pose.Pitch, 0f, pose.Roll + (there ? 0.05f * Mathf.Sin(left * 61f) : 0f));
            Place = _coach.TransformPoint(new Vector3(0f, 1f, RescueBusTrack.Nose));
            if (_street != null) _street.Headlights = there ? _lenses : null;
            if (!there) return;
            // Shadows of a lamp cost a pass over the whole horde.
            _shadows = QualitySettings.GetQualityLevel() >= (int)GraphicsTier.High;
            _headlight.shadows = _shadows ? LightShadows.Soft : LightShadows.None;
            _headlight.range = Reach();
            // It dips them for the people who have to walk towards it.
            _headlight.intensity = Beam * Mathf.Lerp(1f, Dipped, -left / DipSeconds);
            Set(_brakeLamps, pose.Brake > 0.05f);
            _brakeLight.intensity = BrakeGlow * pose.Brake;
            Throw(pose, dt);
        }

        /// <summary>Without shadows no wall stops the light: it ends there until the coach looks through the gate.</summary>
        private float Reach()
        {
            Vector3 way = _headlight.transform.forward, lamp = _headlight.transform.position - transform.position;
            if (_shadows || way.z > -0.05f) return BeamReach;
            float wall = (lamp.z - RescueBusTrack.Wall) / -way.z, x = lamp.x + way.x * wall;
            float beside = Mathf.Max(RescueBusTrack.GateWest - x, x - RescueBusTrack.GateEast);
            return Mathf.Lerp(BeamReach, Mathf.Clamp(wall, 4f, BeamReach), beside * 0.5f);
        }

        /// <summary>What the locked wheels throw up from the road.</summary>
        private void Throw(in CoachPose pose, float dt)
        {
            if (Dust == null) return;
            _dustDue = Mathf.Min(4f, _dustDue + dt * WheelDust * pose.Brake * Mathf.Clamp01(pose.Speed * 0.5f));
            for (; _dustDue >= 1f; _dustDue--)
            {
                var wheel = new Vector3(Random.value < 0.5f ? -1.1f : 1.1f, 0.12f, Random.value < 0.6f ? RescueBusTrack.RearAxle : RescueBusTrack.FrontAxle);
                Vector3 drift = RescueBusTrack.Heading(pose.Yaw) * (pose.Speed * 0.35f) + Random.insideUnitSphere * 0.6f;
                drift.y = Random.Range(0.25f, 0.8f);
                Dust.Emit(new ParticleSystem.EmitParams
                {
                    position = _coach.TransformPoint(wheel), velocity = drift, startSize = Random.Range(0.35f, 0.75f), startLifetime = Random.Range(0.9f, 1.8f),
                    rotation = Random.Range(0f, 360f), startColor = new Color(0.4f, 0.36f, 0.31f, Random.Range(0.16f, 0.3f))
                }, 1);
            }
        }

        private static void Set(GameObject target, bool active)
        {
            if (target != null && target.activeSelf != active) target.SetActive(active);
        }

        private void OnDestroy()
        {
            if (_street != null) _street.Headlights = null;
        }
    }
}
