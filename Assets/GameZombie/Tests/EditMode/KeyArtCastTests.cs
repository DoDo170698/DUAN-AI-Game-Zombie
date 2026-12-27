using System;
using System.Collections.Generic;
using System.Linq;
using GameZombie.Client;
using GameZombie.Editor;
using NUnit.Framework;
using UnityEngine;

namespace GameZombie.Tests
{
    /// <summary>The zombies on the pictures behind the menu and the loading screens.</summary>
    public class KeyArtCastTests
    {
        private static readonly string[] Pictures = KeyArt.Fronts.Keys.ToArray();
        /// <summary>As they were recorded, arms spread. No picture shows them.</summary>
        private static readonly ZombieMotion[] Dolls = { ZombieMotion.Idle, ZombieMotion.Walk, ZombieMotion.Drag, ZombieMotion.Hurry, ZombieMotion.Sidestep, ZombieMotion.RunLimp };
        private static readonly ZombieMotion[] AfterTheEye =
        {
            ZombieMotion.CrowdReachLeft, ZombieMotion.CrowdReachRight, ZombieMotion.CrowdClawLeft, ZombieMotion.CrowdClawRight, ZombieMotion.CrowdGrab, ZombieMotion.RunReaching, ZombieMotion.HurryReach
        };

        private static Vector3 At(KeyArt.Actor actor) => new Vector3(actor.Right, 0f, actor.Ahead);

        [Test]
        public void TheNearestFillsTheFrameAndReachesForTheEye([ValueSource(nameof(Pictures))] string picture)
        {
            KeyArt.Actor[] front = KeyArt.Fronts[picture];
            Assert.GreaterOrEqual(front.Length, 5);
            foreach (KeyArt.Actor actor in front.Skip(1)) Assert.Greater(At(actor).magnitude, At(front[0]).magnitude + 0.1f, "The first is the nearest.");
            Assert.Less(front[0].Ahead, 2.3f);
            Assert.Contains(front[0].Motion, AfterTheEye);
            foreach (KeyArt.Actor actor in front)
            {
                Assert.IsFalse(Dolls.Contains(actor.Motion), actor.Motion.ToString());
                Assert.Less(Mathf.Abs(actor.Past), 15f, "Faces look at the eye.");
            }
        }

        [Test]
        public void NoTwoNeighboursAreAlike([ValueSource(nameof(Pictures))] string picture)
        {
            KeyArt.Actor[] front = KeyArt.Fronts[picture];
            var eye = new Vector3(0f, 1.5f, 0f);
            Assert.AreEqual(front.Length, front.Select(actor => actor.Motion).Distinct().Count());
            foreach (KeyArt.Actor a in front)
            foreach (KeyArt.Actor b in front)
                if (a.Right != b.Right || a.Ahead != b.Ahead) Assert.GreaterOrEqual(Vector3.Distance(At(a), At(b)), 0.5f, "Two bodies in one place.");

            // And the crowd behind them, however it falls.
            for (int seed = 0; seed < 20; seed++)
            {
                var random = new System.Random(seed);
                var cast = new KeyArt.Cast(random, eye);
                var feet = new List<Vector3>();
                for (int tries = 0; tries < 2000 && feet.Count < 40; tries++)
                {
                    var foot = new Vector3((float)random.NextDouble() * 12f - 6f, 0f, 5f + (float)random.NextDouble() * 12f);
                    if (feet.Exists(other => Vector3.Distance(other, foot) < 0.7f)) continue;
                    feet.Add(foot);
                    cast.Next(foot);
                }
                (Vector3 Foot, ZombieMotion Motion)[] there = cast.There.ToArray();
                Assert.AreEqual(40, there.Length);
                for (int i = 0; i < there.Length; i++)
                for (int j = i + 1; j < there.Length; j++)
                    Assert.IsFalse(there[i].Motion == there[j].Motion && Vector3.Distance(there[i].Foot, there[j].Foot) < 1.5f, $"seed {seed}: {i} and {j} both show {there[i].Motion}");
                Assert.GreaterOrEqual(there.Select(one => one.Motion).Distinct().Count(), 12);
                Assert.IsFalse(there.Any(one => Dolls.Contains(one.Motion)));
            }
        }
    }
}
