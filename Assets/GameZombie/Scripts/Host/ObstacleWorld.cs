using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace GameZombie.Host
{
    /// <summary>
    /// Switches on the one set of obstacles that a match uses, and what shuts the unused doors of a stage. They cut themselves out of the NavMesh, which takes Unity a few
    /// frames, and nobody may look for a way before that is done: a match would depend on how fast the pictures come.
    /// </summary>
    internal sealed class ObstacleWorld
    {
        private const float AtFoot = 0.2f;
        /// <summary>
        /// For so many frames in a row the NavMesh has to stay the same. The shop mannequins cut holes too, and they are
        /// switched a frame later than the obstacles.
        /// </summary>
        private const int StillFrames = 5;
        private const int MostFrames = 240;

        private readonly GameObject[] _groups, _always;
        private NavMeshObstacle[] _cutting = Array.Empty<NavMeshObstacle>();
        private bool _changing;
        private int _shape, _still, _frames;

        /// <param name="always">On in this match whatever the group is.</param>
        public ObstacleWorld(GameObject[] groups, GameObject[] always = null)
        {
            _groups = (GameObject[])groups.Clone();
            _always = always ?? Array.Empty<GameObject>();
        }

        /// <param name="group">-1 for none of them.</param>
        public void Show(int group)
        {
            for (int i = 0; i < _groups.Length; i++) _groups[i].SetActive(i == group);
            foreach (GameObject thing in _always) thing.SetActive(true);
            Physics.SyncTransforms();
            var cutting = new List<NavMeshObstacle>();
            if (group >= 0) cutting.AddRange(_groups[group].GetComponentsInChildren<NavMeshObstacle>());
            foreach (GameObject thing in _always) cutting.AddRange(thing.GetComponentsInChildren<NavMeshObstacle>());
            _cutting = cutting.ToArray();
            foreach (NavMeshObstacle obstacle in _cutting)
            {
                obstacle.carving = true;
                // They never move, so there is no reason to wait until they have stood still for a while.
                obstacle.carveOnlyStationary = false;
            }
            _changing = true;
            _shape = Shape();
            _still = _frames = 0;
        }

        /// <summary>True once the NavMesh has a hole at the foot of every obstacle and has come to rest. To be asked once per frame.</summary>
        public bool Ready()
        {
            if (!_changing) return true;
            int shape = Shape();
            _still = shape == _shape ? _still + 1 : 0;
            _shape = shape;
            NavMeshObstacle uncut = Array.Find(_cutting, StandsOnNavMesh);
            if ((uncut != null || _still < StillFrames) && ++_frames < MostFrames) return false;
            if (uncut != null) Debug.LogError("Zombies will walk through " + uncut.name + ": it does not cut the NavMesh.", uncut);
            else if (_still < StillFrames) Debug.LogError("The NavMesh does not come to rest.");
            _cutting = Array.Empty<NavMeshObstacle>();
            _changing = false;
            return true;
        }

        /// <summary>A number that changes with every hole that comes or goes.</summary>
        private static int Shape()
        {
            Vector3[] corners = NavMesh.CalculateTriangulation().vertices;
            int hash = corners.Length;
            foreach (Vector3 corner in corners) hash = unchecked(hash * 31 + corner.GetHashCode());
            return hash;
        }

        private static bool StandsOnNavMesh(NavMeshObstacle obstacle)
        {
            Vector3 foot = obstacle.transform.TransformPoint(obstacle.center + Vector3.down * (obstacle.size.y * 0.5f));
            return NavMesh.SamplePosition(foot, out _, AtFoot, NavMesh.AllAreas);
        }
    }
}
