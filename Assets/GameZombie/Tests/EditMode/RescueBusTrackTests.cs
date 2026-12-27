using System;
using System.Collections.Generic;
using GameZombie.Client;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;

namespace GameZombie.Tests
{
    /// <summary>The way of the rescue coach, against the clock of the match and against the walls of the yard. Needs no engine.</summary>
    public class RescueBusTrackTests
    {
        private const float Frame = 1f / 60f;

        private static IEnumerable<float> Clock(float from, float to)
        {
            for (int i = 0; from - i * Frame > to; i++) yield return from - i * Frame;
        }

        /// <summary>Points all around the coach, half a metre apart.</summary>
        private static IEnumerable<Vector3> Outline(CoachPose pose)
        {
            Vector3 ahead = RescueBusTrack.Heading(pose.Yaw), right = new Vector3(ahead.z, 0f, -ahead.x);
            for (float along = -RescueBusTrack.Tail; along <= RescueBusTrack.Nose; along += 0.5f)
                foreach (float side in new[] { -RescueBusTrack.HalfWidth, RescueBusTrack.HalfWidth }) yield return pose.Position + ahead * along + right * side;
            for (float side = -RescueBusTrack.HalfWidth; side <= RescueBusTrack.HalfWidth; side += 0.46f)
                foreach (float end in new[] { -RescueBusTrack.Tail, RescueBusTrack.Nose }) yield return pose.Position + ahead * end + right * side;
        }

        [Test]
        public void ItStandsAtTheGateAsTheClockRunsOut()
        {
            foreach (float left in new[] { 0f, -0.01f, -4f, -30f })
            {
                CoachPose pose = RescueBusTrack.Coming(left);
                Vector3 nose = pose.Position + RescueBusTrack.Heading(pose.Yaw) * RescueBusTrack.Nose;
                Assert.AreEqual(0f, pose.Speed, 1e-4f);
                Assert.AreEqual(180f, pose.Yaw, 1e-3f);
                Assert.AreEqual(RescueBusTrack.Lane, nose.x, 1e-3f);
                Assert.AreEqual(RescueBusTrack.Face, nose.z, 0.1f);
                Assert.Greater(nose.z, RescueBusTrack.Face);
            }
            Assert.Greater((RescueBusTrack.Coming(0.5f).Position - RescueBusTrack.Coming(0f).Position).magnitude, 0.2f, "It stood there before its time.");
        }

        [Test]
        public void ItIsNeitherFastNorJerky()
        {
            CoachPose before = RescueBusTrack.Coming(RescueBusTrack.Approach - Frame);
            float fastest = 0f;
            foreach (float left in Clock(RescueBusTrack.Approach - 2f * Frame, -4f))
            {
                CoachPose pose = RescueBusTrack.Coming(left);
                // The rear axle rolls along the way, so its speed is that of the wheels; the nose swings out faster.
                Vector3 Axle(CoachPose p) => p.Position + RescueBusTrack.Heading(p.Yaw) * RescueBusTrack.RearAxle;
                float rolled = (Axle(pose) - Axle(before)).magnitude / Frame, moved = (pose.Position - before.Position).magnitude / Frame;
                fastest = Mathf.Max(fastest, moved);
                Assert.AreEqual((pose.Speed + before.Speed) * 0.5f, rolled, 0.05f, "At " + left);
                Assert.LessOrEqual(Mathf.Abs(pose.Speed - before.Speed) / Frame, 3f, "It brakes too hard at " + left);
                Assert.LessOrEqual(pose.Speed, before.Speed + 1e-4f, "It speeds up at " + left);
                Assert.LessOrEqual(Mathf.Abs(pose.Yaw - before.Yaw) / Frame, 45f, "It spins at " + left);
                Assert.LessOrEqual(Mathf.Abs(pose.Pitch - before.Pitch) / Frame, 12f, "It nods too fast at " + left);
                Assert.LessOrEqual(Mathf.Abs(pose.Roll - before.Roll) / Frame, 6f, "It tips at " + left);
                before = pose;
            }
            Assert.Less(fastest, 12f);
            Assert.Greater(fastest, 4f);
        }

        [Test]
        public void TheDriverBrakesOnlyAtTheEnd()
        {
            Assert.AreEqual(0f, RescueBusTrack.Coming(RescueBusTrack.BrakeFor + 0.1f).Brake);
            Assert.AreEqual(0f, RescueBusTrack.Coming(RescueBusTrack.BrakeFor + 0.1f).Pitch);
            Assert.AreEqual(1f, RescueBusTrack.Coming(1f).Brake);
            Assert.Greater(RescueBusTrack.Coming(1f).Pitch, 0.5f, "The nose goes down.");
            Assert.Less(Mathf.Abs(RescueBusTrack.Coming(-4f).Pitch), 0.01f, "And comes to rest.");
        }

        [Test]
        public void WhoeverJoinsLateSeesItStanding()
        {
            float shown = RescueBusTrack.Follow(float.PositiveInfinity, -12f, Frame);
            Assert.AreEqual(-12f, shown, 1e-4f);
            CoachPose pose = RescueBusTrack.Coming(shown);
            Assert.AreEqual(0f, pose.Speed);
            Assert.AreEqual(0f, pose.Pitch, 0.001f);
            Assert.AreEqual(1f, RescueBusTrack.GateOpen(shown));
        }

        [Test]
        public void ItStaysOutOfTheYardAndOfTheAlleyBesideIt()
        {
            void Check(CoachPose pose, string when)
            {
                foreach (Vector3 point in Outline(pose))
                {
                    // Its solid face ends the floor to walk on.
                    Assert.Greater(point.z, RescueBusTrack.Face, "It is in the yard " + when);
                    // Zombies come out of the blind alley there, four metres wide and twelve deep, with walls of 0.3.
                    Assert.IsFalse(point.x > -16.15f && point.x < -11.85f && point.z < RescueBusTrack.Wall + 12.15f, "It cuts through the alley " + when);
                    if (point.z > RescueBusTrack.Wall + 3.9f) continue;
                    // Here it passes the open leaf on its right and the barrier on its left.
                    Assert.Greater(point.x, RescueBusTrack.GateWest + 0.43f, "It touches the leaf " + when);
                    Assert.Less(point.x, RescueBusTrack.Lane + 2.2f, "It touches the barrier " + when);
                }
            }
            foreach (float left in Clock(RescueBusTrack.Approach, -1f)) Check(RescueBusTrack.Coming(left), left + " s before");
            for (float since = 0f; since < 10f; since += Frame) Check(RescueBusTrack.Leaving(since, out _), since + " s after");
        }

        [Test]
        public void TheGateIsOpenBeforeItGetsThere()
        {
            Assert.AreEqual(0f, RescueBusTrack.GateOpen(RescueBusTrack.GateOpens));
            foreach (float left in Clock(RescueBusTrack.Approach, 0f))
            {
                CoachPose pose = RescueBusTrack.Coming(left);
                float ahead = (pose.Position + RescueBusTrack.Heading(pose.Yaw) * RescueBusTrack.Nose).z - RescueBusTrack.Wall;
                if (ahead < 6f) Assert.AreEqual(1f, RescueBusTrack.GateOpen(left), "The leaf still swings " + left + " s before.");
            }
        }

        [Test]
        public void ItBacksOutTheWayItCame()
        {
            CoachPose before = RescueBusTrack.Leaving(0f, out bool gone);
            Assert.IsFalse(gone);
            Assert.AreEqual(0f, (before.Position - RescueBusTrack.Coming(0f).Position).magnitude, 1e-3f);
            float since = 0f;
            while (!gone)
            {
                since += Frame;
                CoachPose pose = RescueBusTrack.Leaving(since, out gone);
                Assert.LessOrEqual((pose.Position - before.Position).magnitude / Frame, 12f);
                Assert.LessOrEqual(Mathf.Abs(pose.Speed - before.Speed) / Frame, 3f);
                before = pose;
                Assert.Less(since, 12f, "It never leaves.");
            }
            Assert.Less(before.Position.x, RescueBusTrack.GateWest - 10f, "It vanishes where one can see it.");
        }

        [Test]
        public void ItComesForTheEndOfTheStand()
        {
            var night = new Night();
            night.Level.Route = new[] { new RouteNode() };
            float Left() => RescueBusTrack.SecondsLeft(night);
            night.Config.Roguelite.enabled = false;
            night.Now.Phase = MatchPhase.Advancing;
            Assert.IsTrue(float.IsPositiveInfinity(Left()));
            night.Now.Phase = MatchPhase.Holdout;
            night.Now.PhaseTimeLeft = 42f;
            Assert.AreEqual(42f, Left(), 1e-4f);
            night.Now.Phase = MatchPhase.Boarding;
            night.Now.PhaseTimeLeft = night.Config.Rescue.boardingSeconds;
            Assert.AreEqual(0f, Left(), 1e-4f);
            night.Now.PhaseTimeLeft -= 11f;
            Assert.AreEqual(-11f, Left(), 1e-4f);
            night.Now.Phase = MatchPhase.Ended;
            Assert.IsTrue(float.IsPositiveInfinity(Left()));
        }

        [Test]
        public void WithTheBossItComesForHisEnd()
        {
            var night = new Night();
            night.Level.Route = new[] { new RouteNode() };
            night.Config.Roguelite.enabled = night.Config.Boss.enabled = true;
            night.Now.Phase = MatchPhase.Holdout;
            float Left() => RescueBusTrack.SecondsLeft(night);
            // The clock of the stand runs until he comes. That is not the end of it.
            night.Now.PhaseTimeLeft = 3f;
            Assert.IsTrue(float.IsPositiveInfinity(Left()), "It comes before the boss.");
            night.Boss.Act = BossAct.Roaming;
            night.Now.PhaseTimeLeft = 0f;
            Assert.IsTrue(float.IsPositiveInfinity(Left()), "It comes in the middle of the fight.");
            night.Boss.Act = BossAct.Dying;
            night.Boss.ActLeft = 6.5f;
            Assert.AreEqual(6.5f, Left(), 1e-4f);
        }

        [Test]
        public void NobodyComesToAStageOfARunWithASafeRoom()
        {
            var night = new Night();
            night.Now.Phase = MatchPhase.Holdout;
            night.Now.PhaseTimeLeft = 3f;
            night.Level.Route = Array.Empty<RouteNode>();
            Assert.IsTrue(float.IsPositiveInfinity(RescueBusTrack.SecondsLeft(night)));
        }

        [Test]
        public void ItsTimeNeverRunsBack()
        {
            // The match counts thirty times a second, and packets come late.
            var random = new System.Random(5);
            float shown = 8f;
            for (int i = 0; i < 700; i++)
            {
                float real = 8f - i * Frame, heard = Mathf.Ceil(real * 30f) / 30f + (float)random.NextDouble() * 0.12f;
                float next = RescueBusTrack.Follow(shown, heard, Frame);
                Assert.Less(next, shown);
                Assert.Greater(next, shown - 2f * Frame, "It jumps.");
                Assert.AreEqual(real, next, 0.2f);
                shown = next;
            }
            float ahead = 6.4f;
            for (int i = 0; i < 180; i++) ahead = RescueBusTrack.Follow(ahead, 6f - (i + 1) * Frame, Frame);
            Assert.AreEqual(3f, ahead, 0.02f, "It never catches up with the match.");
            Assert.AreEqual(3f, RescueBusTrack.Follow(8f, 3f, Frame), 1e-4f, "Another time altogether.");
            Assert.AreEqual(5f, RescueBusTrack.Follow(5f, 5f, 0f), 1e-6f, "A pause.");
        }
    }
}
