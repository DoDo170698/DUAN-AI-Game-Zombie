using System;
using System.Linq;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;

namespace GameZombie.Tests
{
    /// <summary>RT-07: a team with bots meets each kind of special zombie fifty times, among ordinary ones.</summary>
    public class BotCounterTests
    {
        private const int Trials = 50, Needed = 45;
        private const float LongestLife = 90f;

        [Test]
        public void RT07_ATeamOfBotsCountersIt([Values(SpecialKind.Helmet, SpecialKind.Speaker, SpecialKind.Mannequin, SpecialKind.Cable, SpecialKind.Porter)] SpecialKind kind) => Meet(kind, false);

        [Test]
        public void RT07_BotsCounterItAroundAPlayerWhoDoesNothing(
            [Values(SpecialKind.Helmet, SpecialKind.Speaker, SpecialKind.Mannequin, SpecialKind.Cable, SpecialKind.Porter)] SpecialKind kind) => Meet(kind, true);

        private static void Meet(SpecialKind kind, bool withPlayer)
        {
            int countered = 0, attacks = 0, hits = 0;
            float longest = 0f;
            for (ulong seed = 1; seed <= Trials; seed++)
            {
                MatchFixture match = Team(seed, kind == SpecialKind.Mannequin, withPlayer);
                int slot = Send(match, kind, seed);
                uint start = match.Sim.Match.Tick;
                match.Log.Clear();
                while (match.Count(GameplayEventType.SpecialKilled) == 0 && match.Sim.Match.Tick - start < SimTime.ToTicks(LongestLife)) match.Ticks(1);
                Assert.AreEqual(1, match.Count(GameplayEventType.SpecialKilled), "It lives longer than " + LongestLife + " s with seed " + seed);
                GameplayEvent killed = match.Last(GameplayEventType.SpecialKilled);
                Assert.AreEqual(slot, killed.TargetId);
                countered += killed.Param2;
                // What the two with an attack of their own had time for. A cable that dies warns of that as well.
                attacks += match.Log.Count(e => e.Type == GameplayEventType.SpecialWindup && e.Param2 == 0);
                hits += match.Log.Count(e => e.Type == GameplayEventType.ShockArc || e.Type == GameplayEventType.SurvivorThrown);
                longest = Mathf.Max(longest, SimTime.ToSeconds(match.Sim.Match.Tick - start));
            }
            Console.WriteLine(kind + (withPlayer ? " with a player: " : ": ") + countered + " of " + Trials + " countered, longest life " + longest + " s" +
                (attacks > 0 ? ", " + attacks + " charges or sweeps, " + hits + " survivors hit" : ""));
            Assert.GreaterOrEqual(countered, Needed);
        }

        /// <summary>The team has found its formation. It stands, or walks along z.</summary>
        private static MatchFixture Team(ulong seed, bool walks, bool withPlayer)
        {
            var match = new MatchFixture(new MatchSetup { Seed = seed, HumanPrimary = WeaponId.Rifle }, true, m =>
            {
                m.Level.Gates = new GateDef[0];
                m.Level.RegionAnchors = new[] { new Vector3(0f, 0f, 5f) };
                m.Config.Roguelite.enabled = false;
                if (walks) m.Level.Route = Enumerable.Range(1, 30).Select(i => new RouteNode { Position = new Vector3(0f, 0f, i * 10f) }).ToArray();
            });
            for (int id = withPlayer ? 1 : 0; id < 6; id++) match.Sim.SetBrain(id, null);
            if (walks) match.Brains[0].Command.Move = new Vector2(0f, 1f);
            match.Seconds(3f);
            return match;
        }

        /// <summary>A mannequin waits beside the way; the others come along with a small group.</summary>
        private static int Send(MatchFixture match, SpecialKind kind, ulong seed)
        {
            var dice = new SimRandom(seed, RandomStream.Layout, 7);
            Vector3 team = match.S(0).Position;
            bool waits = kind == SpecialKind.Mannequin;
            float from = dice.Range(0f, 360f), side = dice.Range(0, 2) == 0 ? -1f : 1f;
            Vector3 Far() => team + SurvivorGeometry.Forward(from, 0f) * dice.Range(26f, 32f);
            int slot = waits
                ? match.Special(kind, team + new Vector3(side * dice.Range(3f, 7f), 0f, dice.Range(12f, 25f)), from)
                : match.Special(kind, Far(), from + 180f, team);
            for (int i = 0; i < (waits ? 3 : 8); i++)
                match.Spawn(Far() + new Vector3(dice.Range(-5f, 5f), 0f, dice.Range(-5f, 5f)), 4.4f, from + 180f, SpawnKind.Group, team);
            return slot;
        }
    }
}
