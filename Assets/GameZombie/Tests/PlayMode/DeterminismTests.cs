using System;
using System.Collections;
using System.Collections.Generic;
using GameZombie.Client;
using GameZombie.Host;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace GameZombie.Tests
{
    /// <summary>The same seed gives the same match, however its steps are spread over the frames.</summary>
    public class DeterminismTests
    {
        /// <summary>One hash per tick for events, survivors and zombies, so a failure names the first tick and the part that differs.</summary>
        private sealed class Trace
        {
            private const ulong Start = 14695981039346656037ul;

            public readonly List<(ulong Events, ulong Survivors, ulong Zombies)> Ticks = new List<(ulong, ulong, ulong)>(32768);
            public readonly List<string> Marks = new List<string>();
            private ulong _hash = Start, _events = Start;

            public void OnEvent(GameplayEvent e)
            {
                (_hash, _events) = (_events, _hash);
                Add((int)e.Type);
                Add((int)e.Tick);
                Add(e.ActorId);
                Add(e.TargetId);
                Add(e.Position);
                Add(e.Direction);
                Add(e.Amount);
                Add(e.Param);
                Add(e.Param2);
                Add(e.Value);
                (_hash, _events) = (_events, _hash);
                if (e.Type == GameplayEventType.SurvivorDowned || e.Type == GameplayEventType.GateActivated || e.Type == GameplayEventType.MatchEnded)
                    Marks.Add(e.Tick + " " + e.Type + " " + e.TargetId);
            }

            public void OnTick(IMatchView view)
            {
                _hash = Start;
                for (int id = 0; id < view.SurvivorCount; id++)
                {
                    ref readonly SurvivorState s = ref view.Survivor(id);
                    Add(s.Position);
                    Add(s.Yaw);
                    Add(s.Health);
                    Add((int)s.Life);
                    Add(s.Primary.Magazine);
                    Add(s.Grounded ? 1 : 0);
                }
                ulong survivors = _hash;
                _hash = Start;
                for (int slot = 0; slot < view.Zombies.Capacity; slot++)
                {
                    ref readonly ZombieState z = ref view.Zombies.Get(slot);
                    Add((int)z.Mode);
                    if (z.Mode == ZombieMode.Inactive) continue;
                    Add(z.Position);
                    Add(z.Yaw);
                }
                Ticks.Add((_events, survivors, _hash));
                _events = Start;
            }

            /// <summary>Null when both matches are the same.</summary>
            public string FirstDifference(Trace other)
            {
                for (int i = 0; i < Math.Min(Ticks.Count, other.Ticks.Count); i++)
                {
                    if (Ticks[i] == other.Ticks[i]) continue;
                    string parts = (Ticks[i].Events != other.Ticks[i].Events ? " events" : "") + (Ticks[i].Survivors != other.Ticks[i].Survivors ? " survivors" : "") +
                                   (Ticks[i].Zombies != other.Ticks[i].Zombies ? " zombies" : "");
                    return "tick " + (i + 1) + ":" + parts + "\n" + string.Join(", ", Marks) + "\n" + string.Join(", ", other.Marks);
                }
                return Ticks.Count == other.Ticks.Count ? null : Ticks.Count + " ticks against " + other.Ticks.Count;
            }

            private void Add(int value) => _hash = unchecked((_hash ^ (uint)value) * 1099511628211ul);
            private void Add(float value) => Add(BitConverter.SingleToInt32Bits(value));

            private void Add(Vector3 value)
            {
                Add(value.x);
                Add(value.y);
                Add(value.z);
            }
        }

        /// <param name="ticksInFrame">Null leaves the stepping to the runner, which then follows the real frame times.</param>
        /// <param name="handBackAt">Above 0 a human stands still until this step and then leaves the survivor to its bot.</param>
        private static IEnumerator Play(ulong seed, Func<int, int> ticksInFrame, Trace trace, int handBackAt = 0)
        {
            void RemoveSession(Scene scene, LoadSceneMode mode) => UnityEngine.Object.DestroyImmediate(UnityEngine.Object.FindAnyObjectByType<MatchSession>());
            SceneManager.sceneLoaded += RemoveSession;
            SceneManager.LoadScene("Level_M1");
            yield return null;
            SceneManager.sceneLoaded -= RemoveSession;
            var runner = UnityEngine.Object.FindAnyObjectByType<MatchRunner>();
            runner.Paused = ticksInFrame != null;
            runner.SpeedMultiplier = 6f;
            runner.StartMatch(new MatchSetup { Seed = seed, HumanPrimary = WeaponId.Shotgun, AutoPlay = true });
            if (handBackAt > 0) runner.SetBrain(0, new HumanBrain(0f, 0f));
            IMatchView view = runner.View;
            void Record()
            {
                if (view.Match.Tick > trace.Ticks.Count) trace.OnTick(view);
                if (view.Match.Tick == handBackAt) runner.SetBrain(0, null);
            }
            runner.GameplayEventRaised += trace.OnEvent;
            runner.TickCompleted += Record;
            while (!runner.Prepared) yield return null;
            for (int frame = 0; view.Match.Phase != MatchPhase.Ended && view.Match.Elapsed < 1200f; frame++)
            {
                if (ticksInFrame != null) runner.StepTicks(ticksInFrame(frame));
                yield return null;
            }
            runner.GameplayEventRaised -= trace.OnEvent;
            runner.TickCompleted -= Record;
            Assert.AreEqual(MatchPhase.Ended, view.Match.Phase);
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator SameSeedGivesTheSameMatch()
        {
            var first = new Trace();
            yield return Play(2, _ => 600, first);
            foreach ((string name, Func<int, int> ticksInFrame) in new (string, Func<int, int>)[]
                     { ("the same steps", _ => 600), ("uneven frames", frame => 1 + frame * 7 % 13), ("real frame times", null) })
            {
                var again = new Trace();
                yield return Play(2, ticksInFrame, again);
                Assert.IsNull(first.FirstDifference(again), name);
            }
            Debug.Log("Determinism: " + first.Ticks.Count + " steps are the same.");

            var other = new Trace();
            yield return Play(3, _ => 600, other);
            Assert.IsNotNull(first.FirstDifference(other), "Another seed must give another match.");
        }

        /// <summary>Who controls a survivor from which step on is an input: the same step repeats the match, another one does not.</summary>
        [UnityTest, Timeout(900000)]
        public IEnumerator HandingASurvivorToItsBotRepeatsWithTheStep()
        {
            var first = new Trace();
            yield return Play(2, _ => 600, first, handBackAt: 20);
            var again = new Trace();
            yield return Play(2, frame => 1 + frame * 7 % 13, again, handBackAt: 20);
            Assert.IsNull(first.FirstDifference(again));
            var later = new Trace();
            yield return Play(2, _ => 600, later, handBackAt: 26);
            Assert.IsNotNull(first.FirstDifference(later));
            Debug.Log("Hand-back at step 20: " + first.Ticks.Count + " steps, at step 26: " + later.Ticks.Count + "; " + first.FirstDifference(later));
        }
    }
}
