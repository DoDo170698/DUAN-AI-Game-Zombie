using System.Collections.Generic;
using System.Linq;
using GameZombie.Host;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;

namespace GameZombie.Tests
{
    /// <summary>The horde on a real baked NavMesh: a room, a 1.5 m wide gap, an alley with a corner, and a 3 m wide alley.</summary>
    public class NavMeshHordeTests
    {
        private NavMeshDataInstance _instance;
        private NavMeshQuery _nav;

        [OneTimeSetUp]
        public void Bake()
        {
            var sources = new List<NavMeshBuildSource>();
            void Box(Vector3 center, Vector3 size) => sources.Add(new NavMeshBuildSource
            {
                shape = NavMeshBuildSourceShape.Box, size = size, transform = Matrix4x4.Translate(center), area = 0
            });
            Box(new Vector3(1000f, -0.5f, 0f), new Vector3(60f, 1f, 60f));
            // Wall across z = 0 with a gap of 1.5 m, then a second wall that forces a turn.
            Box(new Vector3(985f, 2f, 0f), new Vector3(28.5f, 4f, 0.5f));
            Box(new Vector3(1015.25f, 2f, 0f), new Vector3(29f, 4f, 0.5f));
            Box(new Vector3(1002f, 2f, 3f), new Vector3(12f, 4f, 0.5f));
            // Apart from the room: an alley 3 m wide that turns right after 40 m.
            Box(new Vector3(1100f, -0.5f, 0f), new Vector3(3f, 1f, 40f));
            Box(new Vector3(1115f, -0.5f, 18.5f), new Vector3(33f, 1f, 3f));
            NavMeshBuildSettings settings = NavMesh.GetSettingsByIndex(0);
            settings.agentRadius = 0.35f;
            settings.agentHeight = 1.8f;
            settings.agentClimb = 0.3f;
            NavMeshData data = NavMeshBuilder.BuildNavMeshData(settings, sources,
                new Bounds(new Vector3(1050f, 0f, 0f), new Vector3(180f, 10f, 70f)), Vector3.zero, Quaternion.identity);
            _instance = NavMesh.AddNavMeshData(data);
            _nav = new NavMeshQuery();
        }

        [OneTimeTearDown] public void Remove() => _instance.Remove();

        [Test]
        public void MoveAlongSlidesAndNeverLeavesTheMesh()
        {
            Vector3 position = new Vector3(980f, 0f, -2f);
            for (int i = 0; i < 200; i++) position = _nav.MoveAlong(position, new Vector3(0.05f, 0f, 0.05f));
            Assert.Less(position.z, -0.4f, "Stopped by the wall.");
            Assert.Greater(position.x, 985f, "Kept sliding along it.");
            Assert.IsTrue(_nav.TrySample(position, 0.1f, out _));
        }

        /// <summary>On the corner of a hole a ray ends where it began. Whoever stood there never got away.</summary>
        [Test]
        public void NobodyIsCaughtOnACornerOfTheMesh()
        {
            int tried = 0;
            var caught = new List<string>();
            foreach (Vector3 corner in NavMesh.CalculateTriangulation().vertices.Where(v => v.x > 960f && v.x < 1140f))
            {
                if (!_nav.TrySample(corner, 0.1f, out Vector3 from)) continue;
                for (int i = 0; i < 16; i++)
                {
                    Vector3 delta = Quaternion.Euler(0f, i * 22.5f, 0f) * new Vector3(0f, 0f, 0.05f);
                    // Only where the mesh goes on that way.
                    if (!NavMesh.SamplePosition(from + delta, out NavMeshHit there, 0.05f, NavMesh.AllAreas) || (there.position - from).magnitude < 0.03f) continue;
                    tried++;
                    Vector3 position = from;
                    for (int step = 0; step < 10; step++) position = _nav.MoveAlong(position, delta);
                    if ((position - from).magnitude < 0.02f) caught.Add(from.ToString("F3") + " on the way " + delta.ToString("F3"));
                }
            }
            Assert.Greater(tried, 50);
            // Rounding may hold one direction; a zombie never keeps to a single one.
            Assert.LessOrEqual(caught.Count, tried / 200, string.Join("\n", caught.Take(10)));
        }

        [Test]
        public void FortyZombiesSqueezeThroughTheGapWithoutGettingStuck()
        {
            var match = new MatchFixture(realHorde: true, beforeStart: m =>
            {
                m.NavOverride = _nav;
                m.Level.Gates = new GateDef[0];
                m.Level.RegionAnchors = new[] { new Vector3(1000f, 0f, 20f) };
                m.Level.SurvivorSpawns = Enumerable.Range(0, 6).Select(i => new SpawnPose { Position = new Vector3(1005f + i * 2f, 0f, 20f) }).ToArray();
            });
            match.Sim.Context.Debug.Invulnerable = true;
            for (int i = 0; i < 40; i++)
                match.Spawn(new Vector3(985f + i % 10 * 1.5f, 0f, -20f + i / 10 * 2f), clue: match.S(0).Position, kind: SpawnKind.Horde);
            var stillSince = new uint[40];
            var anchor = Enumerable.Range(0, 40).Select(i => match.Z(i).Position).ToArray();
            float longest = 0f;
            for (int i = 0; i < 60 * 40; i++)
            {
                match.Ticks(1);
                for (int s = 0; s < 40; s++)
                {
                    ZombieState z = match.Z(s);
                    Assert.IsFalse(float.IsNaN(z.Position.x + z.Position.y + z.Position.z));
                    bool hunting = z.Mode == ZombieMode.Investigate || z.Mode == ZombieMode.Chase;
                    if (!hunting || z.Position.z > 12f || Vector3.Distance(anchor[s], z.Position) > 0.5f)
                    {
                        anchor[s] = z.Position;
                        stillSince[s] = match.Sim.Match.Tick;
                    }
                    longest = Mathf.Max(longest, (match.Sim.Match.Tick - stillSince[s]) / 60f);
                }
            }
            Assert.AreEqual(0, match.Count(GameplayEventType.ZombieRemoved));
            Assert.AreEqual(40, Enumerable.Range(0, 40).Count(s => match.Z(s).Position.z > 4f), "All made it through.");
            Assert.Less(longest, 10f);
        }

        [Test]
        public void AWaveFillsAThreeMetreAlleyAndNobodySticksAtItsCorner()
        {
            const int count = 30;
            var match = new MatchFixture(realHorde: true, beforeStart: m =>
            {
                m.NavOverride = _nav;
                m.Level.Gates = new GateDef[0];
                m.Level.RegionAnchors = new[] { new Vector3(1128f, 0f, 18.5f) };
                m.Level.SurvivorSpawns = Enumerable.Range(0, 6).Select(i => new SpawnPose { Position = new Vector3(1125f + i, 0f, 18.5f) }).ToArray();
            });
            match.Sim.Context.Debug.Invulnerable = true;
            for (int i = 0; i < count; i++)
                match.Spawn(new Vector3(1099.6f + i % 2 * 0.8f, 0f, -19f + i / 2 * 0.8f), clue: match.S(0).Position, kind: SpawnKind.Horde);
            Vector3[] anchor = Enumerable.Range(0, count).Select(i => match.Z(i).Position).ToArray();
            var still = new int[count];
            int longest = 0;
            float left = float.MaxValue, right = float.MinValue;
            for (int tick = 0; tick < 60 * 25; tick++)
            {
                match.Ticks(1);
                for (int slot = 0; slot < count; slot++)
                {
                    Vector3 position = match.Z(slot).Position;
                    if (Mathf.Abs(position.z - 8f) < 0.1f)
                    {
                        left = Mathf.Min(left, position.x);
                        right = Mathf.Max(right, position.x);
                    }
                    // Near the survivors they queue for their turn.
                    if (position.x > 1112f || Vector3.Distance(anchor[slot], position) > 0.5f)
                    {
                        anchor[slot] = position;
                        still[slot] = 0;
                    }
                    longest = Mathf.Max(longest, ++still[slot]);
                }
            }
            Assert.AreEqual(0, match.Count(GameplayEventType.ZombieRemoved));
            Assert.Less(longest / 60f, 3f);
            Assert.AreEqual(count, Enumerable.Range(0, count).Count(slot => match.Z(slot).Position.x > 1108f), "All came round the corner.");
            Assert.GreaterOrEqual(right - left, 1.6f, "They use the width of the alley: 2.3 m for their centres.");
        }
    }
}
