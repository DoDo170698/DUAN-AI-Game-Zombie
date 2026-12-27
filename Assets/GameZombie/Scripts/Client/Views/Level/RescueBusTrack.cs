using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>Where the rescue coach is at one moment, in metres from the middle of the rescue zone.</summary>
    internal struct CoachPose
    {
        /// <summary>The middle of the coach, on the ground.</summary>
        public Vector3 Position;
        public float Yaw;
        /// <summary>Metres a second. Below zero while it backs out.</summary>
        public float Speed;
        /// <summary>0 to 1: how hard the brake is pressed.</summary>
        public float Brake;
        /// <summary>Degrees: nose down, and lean to the left.</summary>
        public float Pitch, Roll;
    }

    /// <summary>
    /// The way of the rescue coach: along the street behind the station, round the corner and up to the gate in the north wall of
    /// the yard, where it stands when the clock of the stand runs out. It depends on the seconds left and on nothing else, so
    /// whoever joins late, loses packets or films in slow motion sees the same. All of it lies outside of the yard, where nobody
    /// can walk and no zombie comes from. The yard is the same in Level_M1 and in the last stage.
    /// </summary>
    internal static class RescueBusTrack
    {
        /// <summary>Seconds before the stop: the coach sets off, the driver brakes, the gate begins to open.</summary>
        public const float Approach = 6f, BrakeFor = 2.8f, GateOpens = 7f;
        /// <summary>The wall of the yard stands this far north of the middle of the zone, its solid face a little before that. The gate is between these two posts.</summary>
        public const float Wall = 10f, Face = Wall - 0.15f, GateWest = -12f, GateEast = -4f;
        /// <summary>Where the coach drives through. A barrier stands before the rest of the gate.</summary>
        public const float Lane = -10f;
        /// <summary>Of the coach, from its middle. The mirrors are the widest part.</summary>
        public const float Nose = 5.02f, Tail = 4.98f, HalfWidth = 1.38f, FrontAxle = 3.1f, RearAxle = -2.35f;

        private const float Cruise = 6.2f, BrakeRamp = 0.6f, GateSeconds = 1.8f;
        /// <summary>Between the bumper and that face: who leans on the wall there does not stand in the coach.</summary>
        private const float Gap = 0.06f;
        /// <summary>Backwards from the gate: straight on, then a bend that tightens and opens again.</summary>
        private const float Straight = 2f, Radius = 9f, BendRamp = 4f, Bend = Radius * Mathf.PI * 0.5f - BendRamp;
        /// <summary>Degrees at full brake; how fast the nose comes up again and how long it rocks.</summary>
        private const float Dive = 1.3f, Rocks = 1.1f, Calms = 0.4f, LeanPerG = 3.9f;
        private const float BackingPull = 1.4f, BackingSpeed = 5f;

        /// <summary>Metres a second lost every second once the brake is down.</summary>
        internal const float Braking = Cruise / (BrakeFor - BrakeRamp * 0.5f);
        private const float Full = BrakeFor - BrakeRamp;
        private const float BrakeWay = Braking * Full * Full * 0.5f + Cruise * BrakeRamp - Braking * BrakeRamp * BrakeRamp * 0.15f;
        /// <summary>Of the whole way.</summary>
        internal const float Length = BrakeWay + Cruise * (Approach - BrakeFor);

        private const float Step = 0.05f;
        /// <summary>Of the rear axle, which follows the bend; everything before it swings wide. The first is at the gate.</summary>
        private static readonly Vector3[] s_Way = Lay();

        /// <summary>x and z, and the heading as y.</summary>
        private static Vector3[] Lay()
        {
            var way = new Vector3[Mathf.CeilToInt(Length / Step) + 1];
            var at = new Vector3(Lane, 180f, Face + Gap + Nose - RearAxle);
            for (int i = 0; i < way.Length; i++)
            {
                way[i] = at;
                float turn = Curve((i + 0.5f) * Step) * Step * Mathf.Rad2Deg, middle = (at.y - turn * 0.5f) * Mathf.Deg2Rad;
                at -= new Vector3(Mathf.Sin(middle) * Step, turn, Mathf.Cos(middle) * Step);
            }
            return way;
        }

        /// <summary>One over the radius, at so many metres before the gate.</summary>
        private static float Curve(float distance)
        {
            float into = distance - Straight;
            return Mathf.Clamp01(Mathf.Min(into, BendRamp * 2f + Bend - into) / BendRamp) / Radius;
        }

        /// <param name="left">Seconds until it stands there; below zero since when it does.</param>
        public static CoachPose Coming(float left)
        {
            if (left <= 0f)
            {
                float since = -left;
                CoachPose there = Put(0f, 0f);
                there.Brake = 1f;
                there.Pitch = Dive * Mathf.Exp(-since / Calms) * Mathf.Cos(since * Rocks * 2f * Mathf.PI);
                return there;
            }
            if (left >= BrakeFor) return Put(BrakeWay + Cruise * (Mathf.Min(left, Approach) - BrakeFor), left >= Approach ? 0f : Cruise);
            if (left <= Full)
            {
                CoachPose braking = Put(Braking * left * left * 0.5f, Braking * left);
                braking.Brake = 1f;
                braking.Pitch = Dive;
                return braking;
            }
            float ramp = (BrakeFor - left) / BrakeRamp, cube = ramp * ramp * ramp, fourth = cube * ramp;
            CoachPose pose = Put(BrakeWay - Cruise * (BrakeFor - left) + Braking * BrakeRamp * BrakeRamp * (fourth * 0.25f - fourth * ramp * 0.1f),
                Cruise - Braking * BrakeRamp * (cube - fourth * 0.5f));
            pose.Brake = Mathf.SmoothStep(0f, 1f, ramp);
            pose.Pitch = Dive * pose.Brake;
            return pose;
        }

        /// <summary>Backs out the way it came.</summary>
        /// <param name="gone">False once it is round the corner.</param>
        public static CoachPose Leaving(float since, out bool gone)
        {
            const float pulls = BackingSpeed / BackingPull;
            float distance = since < pulls ? BackingPull * since * since * 0.5f : BackingSpeed * (since - pulls * 0.5f);
            gone = distance >= Length;
            return Put(Mathf.Min(distance, Length), -Mathf.Min(BackingPull * since, BackingSpeed));
        }

        private static CoachPose Put(float distance, float speed)
        {
            float place = Mathf.Clamp(distance / Step, 0f, s_Way.Length - 1.001f);
            int i = (int)place;
            Vector3 axle = Vector3.Lerp(s_Way[i], s_Way[i + 1], place - i);
            float yaw = axle.y;
            axle.y = 0f;
            return new CoachPose
            {
                Position = axle - Heading(yaw) * RearAxle, Yaw = yaw, Speed = speed, Roll = speed * speed * Curve(distance) / 9.81f * LeanPerG
            };
        }

        public static Vector3 Heading(float yaw) => new Vector3(Mathf.Sin(yaw * Mathf.Deg2Rad), 0f, Mathf.Cos(yaw * Mathf.Deg2Rad));

        /// <returns>0 shut, 1 wide open.</returns>
        public static float GateOpen(float left) => Mathf.SmoothStep(0f, 1f, (GateOpens - left) / GateSeconds);

        /// <summary>
        /// Until the coach has to stand at the gate, below zero since it does. Infinite while nobody can know: before the call, before
        /// the boss is dead, and where a safe room is the way out.
        /// </summary>
        public static float SecondsLeft(IMatchView view)
        {
            if (view.Level.Route.Count == 0 || RunRules.LeadsToSafeRoom(view)) return float.PositiveInfinity;
            ref readonly MatchState match = ref view.Match;
            if (match.Phase == MatchPhase.Boarding) return Mathf.Min(0f, match.PhaseTimeLeft - view.Config.Rescue.boardingSeconds);
            if (match.Phase != MatchPhase.Holdout) return float.PositiveInfinity;
            // The clock of that stand only runs until he comes.
            if (BossGuide.Comes(view)) return view.Boss.State.Act == BossAct.Dying ? view.Boss.State.ActLeft : float.PositiveInfinity;
            return match.PhaseTimeLeft;
        }

        private const float Jump = 0.5f, Pull = 0.25f;

        /// <summary>
        /// Time as it is shown. The match counts in ticks and a guest hears of them in packets: this runs by itself, never back, and is
        /// only pulled towards what was heard. A large difference is another match, or somebody who has just joined.
        /// </summary>
        public static float Follow(float shown, float heard, float dt)
        {
            float next = shown - dt;
            return Mathf.Abs(heard - next) < Jump ? Mathf.MoveTowards(next, heard, Pull * dt) : heard;
        }
    }
}
