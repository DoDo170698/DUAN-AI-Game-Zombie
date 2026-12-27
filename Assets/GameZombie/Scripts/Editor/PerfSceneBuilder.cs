using System.Collections.Generic;
using GameZombie.Client;
using GameZombie.Host;
using GameZombie.Sim;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace GameZombie.Editor
{
    /// <summary>The market square of the real level (area C: 50 x 36 m, 24 stalls, shelves, columns) with six survivors in the middle.</summary>
    public static class PerfSceneBuilder
    {
        private const float Width = 50f, Depth = 36f, WallHeight = 4f;

        public static void Build()
        {
            BuildPaths.EnsureFolder(BuildPaths.Scenes);
            var scene = EnvBake.Open(BuildPaths.PerfScene);
            BuildSquare();
            LevelDefinition level = BuildLevel();
            Camera camera = SceneKit.MainCamera();
            MatchRunner runner = SceneKit.Match(level);
            SceneKit.Zombies(runner, camera);
            SceneKit.Vfx(runner);
            var session = new GameObject("Session").AddComponent<PerfHordeSession>();
            BuildPaths.Assign(session, "_runner", runner);
            BuildPaths.Assign(session, "_camera", camera);

            SceneKit.BakeNavMesh(BuildPaths.PerfScene);
            foreach (SpawnPose spawn in level.SurvivorSpawns) SceneKit.RequireOnNavMesh("Survivor spawn", spawn.Position);
            foreach (ZombieSpawnPoint spawn in level.ZombieSpawns) SceneKit.RequireOnNavMesh("Zombie spawn", spawn.Position);
            EnvLevelArt.DressSquare(GameObject.Find("World").transform, Width, Depth);
            SceneKit.Save(scene, BuildPaths.PerfScene);
        }

        private static void BuildSquare()
        {
            Transform world = SceneKit.Group("World");
            SceneKit.Box(world, "Ground", new Vector3(0f, -0.25f, 0f), new Vector3(Width, 0.5f, Depth), "M_Ground");
            SceneKit.Box(world, "Wall N", new Vector3(0f, WallHeight * 0.5f, Depth * 0.5f), new Vector3(Width, WallHeight, 0.3f), "M_Wall");
            SceneKit.Box(world, "Wall S", new Vector3(0f, WallHeight * 0.5f, -Depth * 0.5f), new Vector3(Width, WallHeight, 0.3f), "M_Wall");
            SceneKit.Box(world, "Wall E", new Vector3(Width * 0.5f, WallHeight * 0.5f, 0f), new Vector3(0.3f, WallHeight, Depth), "M_Wall");
            SceneKit.Box(world, "Wall W", new Vector3(-Width * 0.5f, WallHeight * 0.5f, 0f), new Vector3(0.3f, WallHeight, Depth), "M_Wall");
            foreach (float z in new[] { -10f, -3f, 4f, 11f })
            foreach (float x in new[] { -18f, -11.5f, -5f, 1.5f, 8f, 14.5f })
                SceneKit.Box(world, "Stall", new Vector3(x, 0.6f, z), new Vector3(2.4f, 1.2f, 1.2f), "M_Stall", obstacle: true);
            SceneKit.Box(world, "Shelf", new Vector3(-15f, 1.2f, 0.5f), new Vector3(4f, 2.4f, 0.8f), "M_Stall", obstacle: true);
            SceneKit.Box(world, "Shelf", new Vector3(18f, 1.2f, 0.5f), new Vector3(4f, 2.4f, 0.8f), "M_Stall", obstacle: true);
            foreach (float x in new[] { -8f, 11f })
            foreach (float z in new[] { -6.5f, 7.5f })
                SceneKit.Box(world, "Column", new Vector3(x, 2f, z), new Vector3(0.8f, 4f, 0.8f), "M_Wall", obstacle: true);
        }

        private static LevelDefinition BuildLevel()
        {
            var level = new GameObject("Level").AddComponent<LevelDefinition>();
            level.RegionAnchors = new[] { new Vector3(0f, 0f, 0.5f) };
            level.SurvivorSpawns = new SpawnPose[6];
            for (int id = 0; id < 6; id++)
                level.SurvivorSpawns[id] = new SpawnPose
                {
                    Position = new Vector3(-4f + id % 3 * 4f, 0f, id < 3 ? 1.2f : -0.2f), Yaw = id * 60f
                };

            var spawns = new List<ZombieSpawnPoint>();
            for (float x = -22f; x <= 22f; x += 4f)
            {
                spawns.Add(new ZombieSpawnPoint { Position = new Vector3(x, 0f, 15.5f), Group = 0 });
                spawns.Add(new ZombieSpawnPoint { Position = new Vector3(x, 0f, -15.5f), Group = 1 });
            }
            for (float z = -10f; z <= 10f; z += 4f)
            {
                spawns.Add(new ZombieSpawnPoint { Position = new Vector3(22.5f, 0f, z), Group = 2 });
                spawns.Add(new ZombieSpawnPoint { Position = new Vector3(-22.5f, 0f, z), Group = 3 });
            }
            level.ZombieSpawns = spawns.ToArray();
            return level;
        }
    }
}
