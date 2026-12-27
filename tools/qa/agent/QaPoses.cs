#if QA_POSES && QA_CABLE && QA_CARDS24
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using GameZombie.Client;
using GameZombie.Sim;
using UnityEngine;
using UnityEngine.AI;

namespace GameZombie.Qa
{
    /// <summary>
    /// The new shapes of the ordinary zombie (.tmp/handoff/54-poses.md), in the real game and read from the animator that draws them:
    /// a crowd around one survivor, three groups on the way at three speeds, and how they fall. Numbers tell whether two that stand
    /// side by side do the same thing at the same time and how long one keeps to one shape; whether it looks right a person says
    /// from the pictures (tools/qa/strips.py).
    /// </summary>
    public sealed partial class QaAgent
    {
        private struct Shape { public int Slot; public ZombieMotion Motion; public float Time, Seconds; public Vector3 At; }

        private const BindingFlags AnyField = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private ZombieAnimator _shaper;
        private FieldInfo _shapeBodies, _shapeKnown, _shapeNow, _shapeMotion, _shapeTime, _shapeAt, _shapeAsset, _shapeAssets;

        private void FindTheShaper()
        {
            _shaper = (ZombieAnimator)typeof(ZombieRenderer).GetField("_animator", AnyField).GetValue(FindAnyObjectByType<ZombieRenderer>());
            _shapeBodies = typeof(ZombieAnimator).GetField("_bodies", AnyField);
            _shapeAssets = typeof(ZombieAnimator).GetField("_assets", AnyField);
            Type body = _shapeBodies.FieldType.GetElementType();
            _shapeKnown = body.GetField("Known", AnyField);
            _shapeNow = body.GetField("Now", AnyField);
            _shapeAt = body.GetField("Position", AnyField);
            _shapeAsset = body.GetField("Asset", AnyField);
            _shapeMotion = _shapeNow.FieldType.GetField("Motion", AnyField);
            _shapeTime = _shapeNow.FieldType.GetField("Time", AnyField);
        }

        /// <summary>What every body plays in this frame: the living, or those that lie or fall.</summary>
        private List<Shape> Shapes(bool dead = false)
        {
            var bodies = (Array)_shapeBodies.GetValue(_shaper);
            var assets = (ZombieAnimationAsset[])_shapeAssets.GetValue(_shaper);
            var shapes = new List<Shape>();
            for (int slot = dead ? _shaper.LivingCount : 0, end = dead ? bodies.Length : _shaper.LivingCount; slot < end; slot++)
            {
                object body = bodies.GetValue(slot);
                if (!(bool)_shapeKnown.GetValue(body)) continue;
                object layer = _shapeNow.GetValue(body);
                var motion = (ZombieMotion)_shapeMotion.GetValue(layer);
                ZombieClip[] clips = assets[(int)_shapeAsset.GetValue(body)].Clips;
                shapes.Add(new Shape
                {
                    Slot = slot, Motion = motion, Time = (float)_shapeTime.GetValue(layer), Seconds = (int)motion < clips.Length ? clips[(int)motion].Seconds : 0f, At = (Vector3)_shapeAt.GetValue(body)
                });
            }
            return shapes;
        }

        private static bool IsOldShape(ZombieMotion m) => m == ZombieMotion.Idle || m == ZombieMotion.Walk || m == ZombieMotion.Drag || m == ZombieMotion.Hurry || m == ZombieMotion.Sidestep;
        private static bool IsStanding(ZombieMotion m) => m >= ZombieMotion.StandArms && m <= ZombieMotion.StandTwitch || m >= ZombieMotion.CrowdReachLeft && m <= ZombieMotion.CrowdGrab;

        private static Map Tally(IEnumerable<ZombieMotion> motions)
        {
            var map = new Map();
            foreach (IGrouping<ZombieMotion, ZombieMotion> group in motions.GroupBy(m => m).OrderByDescending(g => g.Count())) map[group.Key.ToString()] = group.Count();
            return map;
        }

        private ZombieHandle Comer(Vector3 at, Vector3 prey, float speed, int look)
        {
            var request = new SpawnRequest { Kind = SpawnKind.Horde, Position = at, Yaw = YawTo(at, prey), ChaseSpeed = speed, Variant = (byte)(look % 3), HasClue = true, Clue = prey };
            if (Sim.Context.Horde.TrySpawn(request, out ZombieHandle handle)) _mine.Add((handle.Slot, handle.Generation));
            return handle;
        }

        private IEnumerator PosesOfTheHorde()
        {
            yield return Fresh(AskedSeed, quietBots: true, noZombies: true);
            for (int id = 0; id < 6; id++) SendAway(id);
            float most = LongestWay(26f);
            FindTheShaper();
            TakeTheCamera();
            yield return CrowdAroundOne(most);
            yield return OnTheWay(most);
            yield return WaysToFall();
            GiveTheCameraBack();
        }

        private IEnumerator CrowdAroundOne(float most)
        {
            NoZombies();
            Vector3 prey = Ahead(Mathf.Min(6f, most * 0.4f));
            Place(0, prey, _roomYaw);
            prey = View.Survivor(_me).Position;
            int came = 0;
            for (int i = 0; i < 60 && came < 22; i++)
                if (NavMesh.SamplePosition(prey + Facing(_roomYaw + i * 47f) * (4f + i % 7), out NavMeshHit on, 0.6f, NavMesh.AllAreas) && Mathf.Abs(on.position.y - prey.y) < 0.4f)
                {
                    Comer(on.position, prey, View.Config.Zombie.chaseSpeed, i);
                    came++;
                }
            // One with a helmet wears the same shapes since the second batch.
            NewSpecial(SpecialKind.Helmet, Ahead(Mathf.Min(6f, most * 0.4f) + 4f), _roomYaw + 180f, prey);

            var seen = new Dictionary<int, (ZombieMotion Motion, float Since)>();
            var kept = new List<float>();
            var shapesNear = new List<ZombieMotion>();
            var distinct = new List<int>();
            int pairs = 0, alike = 0, twins = 0, old = 0, all = 0, pictures = 0;
            float began = Now, next = began + 4f, shoot = began + 3f;
            while (Now - began < 16f)
            {
                Restore(_me);
                List<Shape> shapes = Shapes();
                foreach (Shape s in shapes)
                {
                    if (seen.TryGetValue(s.Slot, out (ZombieMotion Motion, float Since) was) && was.Motion == s.Motion) continue;
                    if (was.Since > 0f && Now - began > 4f) kept.Add(Now - was.Since);
                    seen[s.Slot] = (s.Motion, Now);
                }
                if (Now >= next)
                {
                    next = Now + 0.25f;
                    all += shapes.Count;
                    old += shapes.Count(s => IsOldShape(s.Motion));
                    List<Shape> near = shapes.Where(s => Flat(s.At, prey) < 3.6f && IsStanding(s.Motion)).ToList();
                    shapesNear.AddRange(near.Select(s => s.Motion));
                    if (near.Count >= 5) distinct.Add(near.Select(s => s.Motion).Distinct().Count());
                    for (int a = 0; a < near.Count; a++)
                        for (int b = a + 1; b < near.Count; b++)
                        {
                            if (Flat(near[a].At, near[b].At) > 1.6f) continue;
                            pairs++;
                            if (near[a].Motion != near[b].Motion) continue;
                            alike++;
                            float apart = Mathf.Abs(near[a].Time - near[b].Time), length = Mathf.Max(0.1f, near[a].Seconds);
                            apart = Mathf.Repeat(apart, length);
                            if (Mathf.Min(apart, length - apart) < 0.1f) twins++;
                        }
                }
                if (Now >= shoot && pictures < 4)
                {
                    shoot = Now + 3f;
                    pictures++;
                    LookFrom(prey + Vector3.up * EyeHeight, prey + Facing(_roomYaw) * 3f + Vector3.up * 1.2f);
                    yield return Shot("poses-crowd-eyes-" + pictures, 0f);
                    LookFrom(Beside(prey, _roomYaw + 60f, 4.6f, 2.4f), prey + Vector3.up * 1.1f);
                    yield return Shot("poses-crowd-beside-" + pictures, 0f);
                }
                yield return null;
            }
            float keeps = kept.Count > 0 ? kept.Average() : 99f;
            _here["crowd"] = new Map
            {
                ["zombies"] = came, ["near in all samples"] = shapesNear.Count, ["shapes"] = Tally(shapesNear), ["different ones at once"] = distinct.Count > 0 ? distinct.Average() : 0, ["neighbours"] = pairs, ["alike"] = alike, ["alike in step"] = twins,
                ["seconds one keeps a shape"] = keeps, ["old shapes"] = old, ["of"] = all
            };
            Check("poses", "around their prey they stand in many shapes: five or more of them in every crowd", shapesNear.Distinct().Count() >= 5 && distinct.Count > 0 && distinct.Average() >= 3.5, Tally(shapesNear));
            Check("poses", "two that stand side by side almost never do the same thing in step", pairs > 40 && twins <= 0.03f * pairs, new Map { ["pairs"] = pairs, ["alike"] = alike, ["in step"] = twins });
            Check("poses", "nobody twitches from one shape to the next: each lasts longer than a second", keeps >= 1f, keeps);
            Check("poses", "the shapes with both arms spread are gone", all > 0 && old <= 0.02f * all, new Map { ["old"] = old, ["of"] = all });
            NoZombies();
        }

        /// <summary>Slow, in a hurry and running: ten of each, from the side.</summary>
        private IEnumerator OnTheWay(float most)
        {
            foreach ((string name, float speed) in new[] { ("walk", 1.2f), ("hurry", 2.2f), ("run", 4.4f) })
            {
                NoZombies();
                float far = Mathf.Min(most, 22f);
                Place(0, Ahead(far - 0.5f), _roomYaw + 180f);
                Vector3 prey = View.Survivor(_me).Position;
                for (int i = 0; i < 10; i++) Comer(Ahead(0.5f + i / 4 * 1.5f, (i % 4 - 1.5f) * 1.1f), prey, speed, i);
                yield return Seconds(2f);
                var motions = new List<ZombieMotion>();
                float travelled = 2f * speed;
                for (int picture = 1; picture <= 3; picture++)
                {
                    List<Shape> shapes = Shapes();
                    motions.AddRange(shapes.Select(s => s.Motion));
                    Vector3 middle = shapes.Aggregate(Vector3.zero, (sum, s) => sum + s.At) / Mathf.Max(1, shapes.Count);
                    LookFrom(Beside(middle, _roomYaw + 75f, 5f, 1.6f), middle + Vector3.up * 1f);
                    yield return Shot("poses-" + name + "-" + picture, 0f);
                    yield return Seconds(Mathf.Min(0.7f, (far - travelled) / speed / 6f));
                }
                _here[name] = Tally(motions);
                Check("poses", "a group that comes at " + speed + " m/s moves in four shapes or more, none of the old ones", motions.Where(m => !IsOldShape(m)).Distinct().Count() >= 4 && motions.Count(IsOldShape) <= motions.Count / 10, Tally(motions));
                Restore(_me);
            }
            NoZombies();
            SendAway(0);
        }

        private static string FallOf(ZombieMotion m) => m == ZombieMotion.FallBack || m == ZombieMotion.FallBackOther ? "back" : m == ZombieMotion.FallForward || m == ZombieMotion.FallForwardOther ? "face"
            : m == ZombieMotion.FallSink || m == ZombieMotion.FallSinkOther ? "knees" : m.ToString();

        private IEnumerator WaysToFall()
        {
            foreach ((string name, bool front, bool runs) in new[] { ("front", true, false), ("behind", false, false), ("running", true, true) })
            {
                NoZombies();
                Place(0, Ahead(0f), _roomYaw);
                Vector3 prey = View.Survivor(_me).Position;
                var victims = new List<ZombieHandle>();
                for (int i = 0; i < 24; i++)
                {
                    Vector3 at = Ahead((runs ? 11f : 4.5f) + i / 6 * 1.7f, (i % 6 - 2.5f) * 1.1f);
                    if (!NavMesh.SamplePosition(at, out NavMeshHit on, 0.4f, NavMesh.AllAreas) || Mathf.Abs(on.position.y - prey.y) > 0.4f) continue;
                    victims.Add(runs ? Comer(on.position, prey, 4.4f, i) : NewZombie(on.position, _roomYaw + (front ? 180f : 0f), i));
                }
                LookFrom(prey + Vector3.up * EyeHeight, Ahead(7f) + Vector3.up * 0.6f);
                yield return Seconds(runs ? 0.9f : 0.5f);
                _shaper.KeepCorpses = true;
                List<int> before = Shapes(dead: true).Select(s => s.Slot).ToList();
                foreach (ZombieHandle victim in victims.Where(Alive).ToList()) Wound(victim, HitZone.Body, 5000);
                yield return Strip("poses-fall-" + name, 1.4f, () => { }, 4);
                List<ZombieMotion> falls = Shapes(dead: true).Where(s => !before.Contains(s.Slot)).Select(s => s.Motion).ToList();
                Map ways = Tally(falls);
                List<string> kinds = falls.Select(FallOf).Distinct().ToList();
                _here["falls, " + name] = ways;
                Check("poses", "shot " + (runs ? "while they run" : front ? "from the front" : "from behind") + " they do not all fall alike", falls.Count >= 12 && kinds.Count >= (front ? 3 : 2) && falls.Distinct().Count() >= (front ? 4 : 3) && falls.GroupBy(m => m).Max(g => g.Count()) <= 0.6f * falls.Count,
                    new Map { ["fallen"] = falls.Count, ["ways"] = ways });
                LookFrom(Beside(Ahead(6f), _roomYaw + 40f, 5f, 3f), Ahead(6.5f));
                yield return Shot("poses-lie-" + name, 0.6f);
                _shaper.KeepCorpses = false;
            }
            NoZombies();
            SendAway(0);
        }
    }
}
#endif
