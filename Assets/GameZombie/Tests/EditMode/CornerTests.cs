using System.Collections.Generic;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;

namespace GameZombie.Tests
{
    /// <summary>Zombies on their way around the end of a wall: nobody may stand there and push against it.</summary>
    public class CornerTests
    {
        /// <summary>
        /// Flat ground with one wall across it from the far left to x = 0. As on the real walkable ground nobody comes nearer to it than
        /// his radius, and whoever walks against it slides along.
        /// </summary>
        private sealed class WallEnd : INavQuery
        {
            private const float Radius = 0.4f, Step = 0.02f;
            private readonly float _half;
            /// <param name="half">Half of what the wall is thick.</param>
            public WallEnd(float half) => _half = half + Radius;

            private bool IsFree(Vector3 p) => p.x >= Radius || Mathf.Abs(p.z) >= _half;

            public bool TrySample(Vector3 pos, float maxDist, out Vector3 onMesh)
            {
                onMesh = new Vector3(pos.x, 0f, pos.z);
                if (IsFree(onMesh)) return true;
                Vector3 side = new Vector3(pos.x, 0f, pos.z < 0f ? -_half : _half), end = new Vector3(Radius, 0f, pos.z);
                onMesh = (side - pos).sqrMagnitude < (end - pos).sqrMagnitude ? side : end;
                return Vector3.Distance(onMesh, pos) <= maxDist;
            }

            public bool TryPath(Vector3 from, Vector3 to, Vector3[] corners, out int count, out bool complete)
            {
                count = 0;
                complete = TrySample(from, 1f, out Vector3 at) && TrySample(to, 1f, out Vector3 goal);
                if (!complete) return false;
                corners[count++] = at;
                TrySample(to, 1f, out goal);
                if (!Reaches(at, goal))
                {
                    var near = new Vector3(Radius, 0f, at.z < 0f ? -_half : _half);
                    var far = new Vector3(Radius, 0f, -near.z);
                    if (!Reaches(at, far) && Vector3.Distance(at, near) > 0.001f) corners[count++] = near;
                    if (Vector3.Distance(goal, far) > 0.001f) corners[count++] = far;
                }
                corners[count++] = goal;
                return true;
            }

            /// <summary>Along the edge counts as free.</summary>
            private bool Reaches(Vector3 from, Vector3 to)
            {
                int steps = Mathf.CeilToInt(Vector3.Distance(from, to) / Step);
                for (int i = 1; i < steps; i++)
                {
                    Vector3 p = Vector3.Lerp(from, to, (float)i / steps);
                    if (p.x < Radius - 0.001f && Mathf.Abs(p.z) < _half - 0.001f) return false;
                }
                return true;
            }

            public Vector3 MoveAlong(Vector3 from, Vector3 delta)
            {
                delta.y = 0f;
                int steps = Mathf.CeilToInt(delta.magnitude / Step);
                for (int i = 0; i < steps; i++)
                {
                    Vector3 step = delta / steps, whole = from + step, across = from + new Vector3(step.x, 0f, 0f), along = from + new Vector3(0f, 0f, step.z);
                    from = IsFree(whole) ? whole : IsFree(across) ? across : IsFree(along) ? along : from;
                }
                return from;
            }
        }

        [TestCase(0.1f)]
        [TestCase(0.6f)]
        public void NobodyStandsAtTheEndOfAWall(float half) => AssertThatAllGetAround(half, null);

        /// <summary>It stands among the real ones, and those do not leave room for a horde.</summary>
        [Test]
        public void AMannequinAtTheCornerHoldsNobodyUp() => AssertThatAllGetAround(0.1f, new Vector3(0.52f, 0f, 0f));

        /// <summary>Behind the end of the wall it would see somebody only when he is there. A few steps further the way lies open.</summary>
        [Test]
        public void ABotStepsOutToWhereItSeesThemComing()
        {
            MatchFixture m = Field(0.1f);
            m.Place(0, new Vector3(-2.5f, 0f, -2.2f));
            m.Spawn(new Vector3(-5f, 0f, 14f), clue: m.S(0).Position);
            m.Ticks(1);
            var gaze = new BotGaze(new BotSquad(m.Sim, m.World, new WallEnd(0.1f), 1), m.Config.Bot, 0);
            float yaw = gaze.Yaw(m.Sim, m.S(0), 180f);
            Assert.IsTrue(gaze.Alert);
            Assert.AreEqual(Mathf.Atan2(2.9f, 1.7f) * Mathf.Rad2Deg, yaw, 20f, "To the end of the wall.");
            Assert.IsTrue(gaze.TryStepOut(m.Sim, m.S(0), m.S(0).Position, out Vector3 place));
            Assert.That(Vector3.Distance(place, m.S(0).Position), Is.InRange(1f, 5f));
            Assert.Greater(place.x, m.S(0).Position.x, "Towards the end.");
            Assert.IsFalse(gaze.TryStepOut(m.Sim, m.S(0), new Vector3(-30f, 0f, -2f), out _), "Not away from the player.");

            m.Place(0, new Vector3(3f, 0f, -3f));
            Assert.IsFalse(Look(m).TryStepOut(m.Sim, m.S(0), m.S(0).Position, out _), "Here it sees enough.");

            static BotGaze Look(MatchFixture m)
            {
                var other = new BotGaze(new BotSquad(m.Sim, m.World, new WallEnd(0.1f), 1), m.Config.Bot, 0);
                other.Yaw(m.Sim, m.S(0), 180f);
                Assert.IsTrue(other.Alert);
                return other;
            }
        }

        private static void AssertThatAllGetAround(float half, Vector3? mannequin)
        {
            var seen = new List<string>();
            var dice = new SimRandom(5, RandomStream.Bot);
            for (int round = 0; round < 40; round++)
            {
                MatchFixture m = Field(half);
                if (mannequin.HasValue) m.Special(SpecialKind.Mannequin, mannequin.Value);
                // The one they hunt stands behind the wall, so far to the left that every way leads around its end.
                m.Place(0, new Vector3(dice.Range(-9f, -2f), 0f, dice.Range(3f, 9f)));
                var slots = new List<int>();
                for (int i = 0; i < 12; i++)
                    slots.Add(m.Spawn(new Vector3(dice.Range(-3f, 2f), 0f, dice.Range(-half - 3f, -half - 0.5f)), clue: m.S(0).Position));
                var anchor = new Vector3[slots.Count];
                var still = new float[slots.Count];
                for (int tick = 0; tick < 60 * 8; tick++)
                {
                    m.Ticks(1);
                    for (int i = 0; i < slots.Count; i++)
                    {
                        ZombieState z = m.Z(slots[i]);
                        bool hunts = z.Mode == ZombieMode.Chase && Vector3.Distance(z.Position, m.S(0).Position) > 3f;
                        if (!hunts || Vector3.Distance(z.Position, anchor[i]) > 0.3f)
                        {
                            anchor[i] = z.Position;
                            still[i] = 0f;
                        }
                        else if ((still[i] += SimTime.TickSeconds) > 1.5f)
                        {
                            seen.Add("round " + round + " at " + z.Position.x.ToString("0.00") + "; " + z.Position.z.ToString("0.00"));
                            still[i] = float.NegativeInfinity;
                        }
                    }
                }
            }
            Assert.IsEmpty(seen, "Stood still for more than 1.5 s on the way.");
        }

        private static MatchFixture Field(float half)
        {
            MatchFixture m = CardKit.Calm(WeaponId.Rifle, true, f =>
            {
                f.Level.Gates = new GateDef[0];
                f.Level.Cabinets = new CabinetDef[0];
                f.Level.RegionAnchors = new[] { new Vector3(0f, 0f, 5f) };
                f.World.Walls.Add(new Bounds(new Vector3(-50f, 2f, 0f), new Vector3(100f, 4f, 2f * half)));
                f.NavOverride = new WallEnd(half);
                f.Config.Survivor.maxHealth = 1000000;
                f.Config.Specials.wakeRange = f.Config.Specials.stalkRange = 0.01f;
            });
            for (int id = 1; id < 6; id++) m.Kill(id);
            m.Ticks(1);
            return m;
        }
    }
}
