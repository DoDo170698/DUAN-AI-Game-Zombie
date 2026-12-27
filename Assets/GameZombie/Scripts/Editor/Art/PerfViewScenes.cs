using System;
using GameZombie.Client;
using GameZombie.Sim;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GameZombie.Editor
{
    /// <summary>
    /// Puts the measuring views of 03-architecture.md section 5 into a scene when it is built or played. The saved scenes
    /// stay as their builders wrote them.
    /// </summary>
    public sealed class PerfViewScenes : IProcessSceneWithReport
    {
        public int callbackOrder => 0;

        public void OnProcessScene(Scene scene, BuildReport report)
        {
            if (scene.path == BuildPaths.PerfScene)
            {
                PerfViewPoint close = Add(scene, PerfViewPoint.Default, Vector3.zero, Vector3.forward);
                close.FirstPerson = true;
                close.MinZombiesWithin10m = 40f;
            }
            else if (scene.path == BuildPaths.LevelScene)
            {
                PerfViewPoint market = Add(scene, "market-wide", new Vector3(7f, 1.65f, 62f), new Vector3(52f, 1.2f, 94f));
                market.SurvivorSpawns = Array.ConvertAll(new[] { (25f, 71.5f), (29f, 71.5f), (33f, 71.5f), (25f, 78.5f), (29f, 78.5f), (33f, 78.5f) },
                    p => new SpawnPose { Position = new Vector3(p.Item1, 0f, p.Item2) });
                market.ZombieGroups = new byte[] { 6, 7, 8, 9, 10 };
                market.TeamInView = true;

                // A step to the left of where it stood until build 5: a mast of the string lights filled a fifth of the picture.
                PerfViewPoint holdout = Add(scene, "holdout", new Vector3(17f, 1.65f, 122.82f), new Vector3(35f, 1.2f, 144.82f));
                holdout.SurvivorSpawns = Array.ConvertAll(new[] { (25.5f, 136f), (31f, 139f), (41f, 139f), (31f, 149f), (41f, 149f), (36f, 140f) },
                    p => new SpawnPose { Position = new Vector3(p.Item1, 0f, p.Item2) });
                holdout.ZombieGroups = new byte[] { 13, 14, 15, 16, 17 };
                holdout.CallRescue = true;
                holdout.MinCorpses = 38f;
                holdout.KeepCorpses = true;
                // Until the last stage has been built, this level stands in for it.
                AddBoss(scene, Vector3.zero);

                // Only for pictures of the environment.
                Add(scene, "beauty-alley", new Vector3(27.2f, 1.65f, 42.5f), new Vector3(26.9f, 1.8f, 60f));
                Add(scene, "beauty-market", new Vector3(27f, 1.65f, 61.5f), new Vector3(33f, 1.5f, 80f));
                Add(scene, "beauty-street", new Vector3(26f, 1.65f, 114.5f), new Vector3(46f, 1.6f, 115.5f));
            }
            else if (scene.path == StageLayout.P03) AddBoss(scene, StageLayout.For(scene.path).SecondShift);
            else if (System.Array.IndexOf(StageBuilder.Scenes, scene.path) >= 0) AddRoom(scene);
        }

        /// <summary>The yard from its west side: the team in front, the second ring behind it, and the door he comes through.</summary>
        /// <param name="shift">Of the yard in this scene.</param>
        private static void AddBoss(Scene scene, Vector3 shift)
        {
            PerfViewPoint boss = Add(scene, PerfViewPoint.Boss, new Vector3(21.5f, 3f, 142.5f) + shift, new Vector3(36f, 1f, 127f) + shift);
            boss.SurvivorSpawns = Array.ConvertAll(new[] { (25.5f, 136f), (30f, 133.5f), (33f, 131.5f), (29.5f, 129.5f), (33.5f, 128f), (27f, 132f) },
                p => new SpawnPose { Position = new Vector3(p.Item1, 0f, p.Item2) + shift, Yaw = 120f });
            boss.CallRescue = true;
            boss.WaitFor = PerfMoment.Boss;
            boss.WarmUpSeconds = 25f;
            boss.Zombies = 90;
            boss.TeamInView = true;
        }

        /// <summary>The counter of the north safe room with its two pieces of cardboard. The six begin at the breaker outside.</summary>
        private static void AddRoom(Scene scene)
        {
            const float door = StageLayout.NorthRoom;
            PerfViewPoint room = Add(scene, PerfViewPoint.Room, new Vector3(-0.9f, 1.65f, door + 6f), new Vector3(-3.12f, 1f, door + 6f));
            room.SurvivorSpawns = Array.ConvertAll(new[] { (StageJoint.BreakerX, 1.2f), (-1.8f, 1.6f), (-0.4f, 2.4f), (1f, 1.8f), (2.4f, 2.4f), (3.8f, 1.8f) },
                p => new SpawnPose { Position = new Vector3(p.Item1, 0f, door - p.Item2) });
            room.CallRescue = true;
            room.WaitFor = PerfMoment.SafeRoom;
        }

        private static PerfViewPoint Add(Scene scene, string viewName, Vector3 eye, Vector3 target)
        {
            var host = new GameObject("View " + viewName);
            SceneManager.MoveGameObjectToScene(host, scene);
            host.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(target - eye));
            var view = host.AddComponent<PerfViewPoint>();
            view.ViewName = viewName;
            return view;
        }
    }
}
