using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using GameZombie.Client;
using GameZombie.Editor;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace GameZombie.Tests
{
    public class ZombiePoseTests
    {
        private const float Frame = 1f / 60f;
        /// <summary>Middle of the hand in the pose the bodies were made in; the four of them differ by less than four centimetres.</summary>
        private static readonly Vector3 Palm = new Vector3(0.605f, 0.99f, 0.09f), Seat = new Vector3(0f, 1f, 0f);

        private static readonly (string Name, ZombieMotion First, int Count, int AtLeast)[] Groups =
        {
            ("stand", ZombieMotion.StandArms, 5, 4), ("walk", ZombieMotion.WalkArms, 5, 3), ("hurry", ZombieMotion.HurryArms, 5, 3), ("crowd", ZombieMotion.CrowdReachLeft, 7, 4)
        };

        private static ZombieAnimationAsset[] Bodies() =>
            ZombieAnimBaker.BodyNames.Select(body => AssetDatabase.LoadAssetAtPath<ZombieAnimationAsset>(ZombieAnimBaker.AssetPath(body))).ToArray();

        private static IEnumerable<uint> Seeds() => Enumerable.Range(0, 60000).Select(i => ZombieAnimator.SeedOf(i % 150, (ushort)(i / 150)));

        private static ZombieMotion Next(ZombieMotion first, int steps) => (ZombieMotion)((int)first + steps);

        [Test]
        public void TheSeedDecidesAndAtMostAFifthRaisesBothArms()
        {
            var tempers = new int[5];
            var crowd = new int[7];
            var strikes = new int[3];
            int count = 0;
            foreach (uint seed in Seeds())
            {
                count++;
                int temper = ZombieAnimator.TemperOf(seed);
                tempers[temper]++;
                Assert.AreEqual(temper, ZombieAnimator.TemperOf(seed));
                // Whoever runs hunched also stands hunched.
                Assert.AreEqual(Next(ZombieMotion.Run, temper), ZombieAnimator.RunOf(seed));
                crowd[ZombieAnimator.CrowdOf(seed) - ZombieMotion.CrowdReachLeft]++;
                strikes[Array.IndexOf(new[] { ZombieMotion.Attack, ZombieMotion.AttackRight, ZombieMotion.AttackLunge }, ZombieAnimator.AttackOf(seed))]++;
            }
            float Share(int number) => number / (float)count;
            Assert.AreEqual(0.15f, Share(tempers[0]), 0.01f, "Both arms out.");
            for (int i = 1; i < tempers.Length; i++) Assert.That(Share(tempers[i]), Is.InRange(0.12f, 0.28f), "temper " + i);
            Assert.LessOrEqual(Share(crowd[crowd.Length - 1]), 0.2f, "Both hands for the throat.");
            Assert.That(crowd.Min(Share), Is.GreaterThan(0.07f), "Every way to crowd is seen.");
            Assert.AreEqual(Share(crowd[0] + crowd[3] + crowd[5]), Share(crowd[1] + crowd[2] + crowd[4]), 0.02f, "As many left hands as right ones.");
            Assert.AreEqual(Share(strikes[0]), Share(strikes[1]), 0.02f);
            Assert.AreEqual(0.25f, Share(strikes[2]), 0.01f, "With both hands.");
        }

        /// <summary>Hands and hips under a head that is always in the same place, x outwards for both hands, averaged over the clip.</summary>
        private static (Vector3 Left, Vector3 Right, Vector3 Hips) Average(ZombieAnimationAsset body, ZombieMotion motion, Action<Vector3, Vector3> each = null)
        {
            ZombieClip clip = body.Clips[(int)motion];
            Assert.AreEqual(motion.ToString(), clip.Name);
            Vector3 left = Vector3.zero, right = Vector3.zero, hips = Vector3.zero;
            for (int f = 0; f < clip.Count; f++)
            {
                Vector3 l = Hand(body, clip.Start + f, true), r = Hand(body, clip.Start + f, false);
                each?.Invoke(l, r);
                (left, right, hips) = (left + l / clip.Count, right + r / clip.Count, hips + Point(body, clip.Start + f, "Bip01 Pelvis", Seat) / clip.Count);
            }
            return (left, right, hips);
        }

        private static Vector3 Hand(ZombieAnimationAsset body, int frame, bool left)
        {
            Vector3 at = Point(body, frame, left ? "Bip01 L Hand" : "Bip01 R Hand", new Vector3(left ? -Palm.x : Palm.x, Palm.y, Palm.z));
            return new Vector3(left ? -at.x : at.x, at.y, at.z);
        }

        private static Vector3 Point(ZombieAnimationAsset body, int frame, string bone, Vector3 rest)
        {
            int row = (frame * body.BoneCount + Array.IndexOf(body.BoneNames, bone)) * 3;
            var point = new Vector4(rest.x, rest.y, rest.z, 1f);
            return new Vector3(Vector4.Dot(body.Rows[row], point), Vector4.Dot(body.Rows[row + 1], point), Vector4.Dot(body.Rows[row + 2], point));
        }

        [Test]
        public void ThePosesDifferAndNobodySpreadsHisArms()
        {
            foreach (ZombieAnimationAsset body in Bodies())
            foreach ((string name, ZombieMotion first, int count, int atLeast) in Groups)
            {
                Assert.GreaterOrEqual(count, atLeast);
                var poses = new (Vector3 Left, Vector3 Right, Vector3 Hips)[count];
                int bothUp = 0;
                for (int i = 0; i < count; i++)
                {
                    ZombieMotion motion = Next(first, i);
                    poses[i] = Average(body, motion, (left, right) =>
                    {
                        // Out to the side at the height of the shoulders is how a doll stands.
                        foreach (Vector3 hand in new[] { left, right }) Assert.IsFalse(hand.y > 1.1f && hand.x > 0.5f && hand.x > hand.z, body.name + " " + motion + " " + hand);
                    });
                    bool Raised(Vector3 hand) => hand.y > 1.1f && hand.z > 0.3f;
                    if (!Raised(poses[i].Left) || !Raised(poses[i].Right)) continue;
                    bothUp++;
                    Assert.Less(poses[i].Left.x + poses[i].Right.x, 0.5f, body.name + " " + motion + ": raised hands come together.");
                }
                Assert.AreEqual(1, bothUp, body.name + " " + name + ": one of them has both arms out.");
                for (int i = 0; i < count; i++)
                for (int j = i + 1; j < count; j++)
                {
                    float apart = Mathf.Max(Vector3.Distance(poses[i].Left, poses[j].Left), Mathf.Max(Vector3.Distance(poses[i].Right, poses[j].Right), Vector3.Distance(poses[i].Hips, poses[j].Hips)));
                    Assert.Greater(apart, 0.12f, $"{body.name}: {Next(first, i)} and {Next(first, j)} look the same.");
                }
            }
        }

        [Test]
        public void FeetStandStillWhileTheRestMoves()
        {
            var foot = new Vector3(0.1f, 0.03f, 0.06f);
            foreach (ZombieAnimationAsset body in Bodies())
            foreach (ZombieMotion motion in Enumerable.Range(0, 5).Select(i => Next(ZombieMotion.StandArms, i)).Concat(Enumerable.Range(0, 7).Select(i => Next(ZombieMotion.CrowdReachLeft, i))))
            foreach (bool left in new[] { true, false })
            {
                ZombieClip clip = body.Clips[(int)motion];
                Vector3[] at = Enumerable.Range(clip.Start, clip.Count).Select(f => Point(body, f, left ? "Bip01 L Foot" : "Bip01 R Foot", new Vector3(left ? -foot.x : foot.x, foot.y, foot.z))).ToArray();
                foreach (Vector3 now in at) Assert.Less(Vector3.Distance(now, at[0]), 0.02f, body.name + " " + motion);
            }
        }

        [Test]
        public void TheMirroredBlowLandsAtTheSameMoment()
        {
            foreach (ZombieAnimationAsset body in Bodies())
            {
                ZombieClip one = body.Clips[(int)ZombieMotion.Attack], other = body.Clips[(int)ZombieMotion.AttackRight];
                Assert.AreEqual(one.Count, other.Count);
                Assert.AreEqual(one.FramesPerSecond, other.FramesPerSecond);
                Assert.AreEqual(one.ContactTime, other.ContactTime, 0.5f / one.FramesPerSecond, body.name);
                float differ = 0f;
                for (int f = 0; f < one.Count; f++)
                {
                    Vector3 left = Hand(body, one.Start + f, true), right = Hand(body, other.Start + f, false);
                    Assert.Less(Vector3.Distance(left, right), 0.04f, body.name + " frame " + f);
                    differ = Mathf.Max(differ, Vector3.Distance(left, Hand(body, other.Start + f, true)));
                }
                Assert.Greater(differ, 0.15f, body.name + ": the other hand strikes.");
            }
        }

        // ---- In the match ----

        private MatchFixture _m;
        private HordeData _horde;
        private ZombieAnimationAsset[] _bodies;
        private ZombieAnimator _animator;

        private void Begin()
        {
            _m = new MatchFixture(realHorde: true);
            _horde = (HordeData)typeof(ZombieHorde).GetField("_data", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(_m.RealHorde);
            foreach (int slot in Enumerable.Range(0, HordeData.Capacity).Where(_horde.IsAlive)) _horde.Remove(slot);
            _bodies = Bodies();
            _animator = new ZombieAnimator(_bodies.Concat(_bodies[0].Specials.Bodies).ToArray(), _bodies.Length, new GameFeelConfig(), HordeData.Capacity, 4);
        }

        private int Add(Vector3 at, ZombieMode mode, float yaw = 0f)
        {
            int slot = _m.Spawn(at);
            ref ZombieState state = ref _horde.States[slot];
            (state.Mode, state.TargetSurvivorId, state.Yaw, state.PrevPosition, state.Position) = (mode, mode == ZombieMode.Wander ? -1 : 0, yaw, at, at);
            return slot;
        }

        private void Step(int frames) { for (int i = 0; i < frames; i++) _animator.Update(_m.Sim, 1f, Frame); }

        private float Phase(int slot)
        {
            ZombieClip clip = _bodies[_animator.Asset(slot)].Clips[(int)_animator.Motion(slot)];
            int first = _bodies.Take(_animator.Asset(slot)).Sum(b => b.FrameCount) + clip.Start;
            return (_animator.Poses[slot].ClipB.x + _animator.Poses[slot].ClipB.z - first) / clip.Count;
        }

        [Test]
        public void WhoeverWaitsBeforeHisPreyReachesForItAndNoTwoNeighboursAreAlike()
        {
            Begin();
            Vector3 prey = _m.Sim.Survivor(0).Position;
            var near = new List<int>();
            foreach ((float far, int of) in new[] { (1f, 5), (1.7f, 8), (2.4f, 9) })
                for (int i = 0; i < of; i++)
                {
                    float turn = i * 360f / of + far * 40f;
                    near.Add(Add(prey + Quaternion.Euler(0f, turn, 0f) * Vector3.forward * far, i % 3 == 0 ? ZombieMode.WaitTurn : ZombieMode.Chase, turn + 90f));
                }
            int[] others = Enumerable.Range(0, 12).Select(i => Add(prey + new Vector3(i * 0.8f - 4f, 0f, 9f), i % 2 == 0 ? ZombieMode.Wander : ZombieMode.Chase)).ToArray();
            Step(1);
            foreach (int slot in near) Assert.That(_animator.Motion(slot), Is.InRange(ZombieMotion.CrowdReachLeft, ZombieMotion.CrowdGrab), "slot " + slot);
            foreach (int slot in others) Assert.That(_animator.Motion(slot), Is.InRange(ZombieMotion.StandArms, ZombieMotion.StandTwitch), "slot " + slot);
            foreach (int[] crowd in new[] { near.ToArray(), others })
            foreach (int a in crowd)
            foreach (int b in crowd)
            {
                if (a >= b || Vector3.Distance(_animator.Position(a), _animator.Position(b)) >= ZombieAnimator.Beside || _animator.Motion(a) != _animator.Motion(b)) continue;
                float apart = Mathf.Abs(Mathf.DeltaAngle(Phase(a) * 360f, Phase(b) * 360f)) / 360f;
                Assert.Greater(apart, 0.05f, $"{a} and {b} both show {_animator.Motion(a)}");
            }
            // With so few in arm's reach of each other there is a choice, so these really stand differently.
            Assert.AreEqual(5, near.Take(5).Select(slot => _animator.Motion(slot)).Distinct().Count());

            Step(60);
            foreach (int slot in near)
            {
                Vector3 way = prey - _animator.Position(slot);
                Assert.Less(Mathf.Abs(Mathf.DeltaAngle(_animator.Yaw(slot), Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg)), 6f, "It looks at its prey, slot " + slot);
            }
            long before = GC.GetAllocatedBytesForCurrentThread();
            Step(200);
            Assert.Less(GC.GetAllocatedBytesForCurrentThread() - before, 200, "Nothing in a frame.");
        }

        [Test]
        public void WhoeverGoesRoundHisPreyKeepsHisFaceToIt()
        {
            Begin();
            Vector3 prey = _m.Sim.Survivor(0).Position, face = new Vector3(0f, 1.67f, 0f);
            int[] slots = Enumerable.Range(0, 24).Select(i => Add(prey + Quaternion.Euler(0f, i * 15f, 0f) * Vector3.forward * 2.5f, ZombieMode.WaitTurn)).ToArray();
            int head = Array.IndexOf(_bodies[0].BoneNames, "Bip01 Head");
            var seen = new HashSet<ZombieMotion>();
            for (int frame = 0; frame < 90; frame++)
            {
                foreach (int slot in slots)
                {
                    // Half of them one way round, half the other, as fast as the match lets those who wait walk.
                    ref ZombieState z = ref _horde.States[slot];
                    float way = slot % 2 == 0 ? 1f : -1f, turn = way * 2.2f / 2.5f * Frame * Mathf.Rad2Deg;
                    z.PrevPosition = z.Position = prey + Quaternion.Euler(0f, turn, 0f) * (z.Position - prey);
                    Vector3 outwards = z.Position - prey;
                    z.Yaw = Mathf.Atan2(outwards.x, outwards.z) * Mathf.Rad2Deg + way * 90f;
                }
                Step(1);
            }
            foreach (int slot in slots)
            {
                Assert.That(_animator.Motion(slot), Is.InRange(ZombieMotion.ProwlReachLeft, ZombieMotion.ProwlStareRight), "slot " + slot);
                seen.Add(_animator.Motion(slot));
                Vector3 looks = _animator.OnBone(slot, head, face + Vector3.forward) - _animator.OnBone(slot, head, face), way = prey - _animator.Position(slot);
                float off = Mathf.DeltaAngle(Mathf.Atan2(looks.x, looks.z) * Mathf.Rad2Deg, Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg);
                Assert.Less(Mathf.Abs(off), 35f, slot + " " + _animator.Motion(slot));
            }
            Assert.GreaterOrEqual(seen.Count, 4, "Not all in the same way.");
        }

        /// <summary>One special zombie and what it does while it stands before its prey, strikes and is shot from the front.</summary>
        private IEnumerable<ZombieMotion> Watch(SpecialKind kind, float far)
        {
            int slot = Add(_m.Sim.Survivor(0).Position + new Vector3(0f, 0f, far), ZombieMode.Chase, 180f), index = Array.FindIndex(_horde.Specials, s => s.Kind == SpecialKind.None);
            _horde.Specials[index] = new SpecialState { Kind = kind, Phase = SpecialPhase.Active, Slot = (ushort)slot };
            _horde.SpecialIndex[slot] = (sbyte)index;
            _horde.SpecialCount++;
            Step(1);
            yield return _animator.Motion(slot);
            _horde.States[slot].Mode = ZombieMode.Attack;
            Step(1);
            yield return _animator.Motion(slot);
            yield return Fall(slot, Vector3.forward);
        }

        [Test]
        public void OnlyTheHelmetMovesLikeTheRest()
        {
            Begin();
            var speaker = new List<ZombieMotion>();
            var helmet = new List<ZombieMotion>();
            for (int i = 0; i < 24; i++)
            {
                speaker.AddRange(Watch(SpecialKind.Speaker, 2f));
                helmet.AddRange(Watch(SpecialKind.Helmet, 2f));
                helmet.AddRange(Watch(SpecialKind.Helmet, 9f));
            }
            CollectionAssert.AreEquivalent(new[] { ZombieMotion.Idle, ZombieMotion.Attack, ZombieMotion.FallBack }, speaker.Distinct());
            Assert.GreaterOrEqual(helmet.Count(m => m >= ZombieMotion.CrowdReachLeft && m <= ZombieMotion.CrowdGrab), 24, "Within reach of its prey it gropes for it.");
            Assert.GreaterOrEqual(helmet.Where(m => m >= ZombieMotion.StandArms && m <= ZombieMotion.StandTwitch).Distinct().Count(), 3);
            CollectionAssert.IsSupersetOf(helmet, new[] { ZombieMotion.Attack, ZombieMotion.AttackRight });
            CollectionAssert.DoesNotContain(helmet, ZombieMotion.Idle);
        }

        // ---- Death ----

        private int _fallen;

        /// <summary>Kills it, waits until it lies there and says how it fell.</summary>
        private ZombieMotion Fall(int slot, Vector3 bullet, float impulse = 4f)
        {
            _animator.Kill(slot, bullet, impulse, false);
            _horde.Remove(slot);
            Step(130);
            return _animator.Motion(Corpse(_fallen++));
        }

        private static int Corpse(int number) => HordeData.Capacity + number % 4;

        /// <summary>From where he stood to his head, on the ground.</summary>
        private Vector3 Lies(int corpse, out float height)
        {
            Vector3 head = _animator.OnBone(corpse, Array.IndexOf(_bodies[0].BoneNames, "Bip01 Head"), new Vector3(0f, 1.67f, 0f)), way = head - _animator.Position(corpse);
            height = head.y;
            way.y = 0f;
            return way;
        }

        [Test]
        public void HowTheyDieIsSharedOut()
        {
            foreach ((bool front, bool shotgun, bool runs, int atLeast) in new[] { (true, false, false, 6), (true, false, true, 8), (true, true, true, 4), (false, false, false, 4) })
            {
                var ways = new Dictionary<(ZombieMotion, bool), int>();
                int all = 0;
                foreach (uint seed in Seeds())
                {
                    ZombieMotion fall = ZombieAnimator.FallOf(seed, front, shotgun, runs, out bool stumbles);
                    Assert.That(fall, Is.InRange(ZombieMotion.FallBack, ZombieMotion.FallSinkOther));
                    Assert.IsFalse(stumbles && (!front || shotgun || !runs), "Only a runner falls towards the one who shot him.");
                    ways[(fall, stumbles)] = ways.TryGetValue((fall, stumbles), out int before) ? before + 1 : 1;
                    all++;
                }
                Assert.GreaterOrEqual(ways.Count, atLeast);
                Assert.LessOrEqual(ways.Values.Max() / (float)all, 0.4f, "No way to die is seen all the time.");
                Assert.GreaterOrEqual(ways.Values.Min() / (float)all, 0.07f);
            }
        }

        [Test]
        public void EveryFallEndsOnTheGroundAndTheOtherSideIsItsMirror()
        {
            foreach (ZombieAnimationAsset body in Bodies())
            for (ZombieMotion fall = ZombieMotion.FallBack; fall <= ZombieMotion.FallSinkOther; fall += 2)
            {
                ZombieClip one = body.Clips[(int)fall], other = body.Clips[(int)Next(fall, 1)];
                Assert.AreEqual(one.Count, other.Count);
                float differ = 0f;
                for (int f = 0; f < one.Count; f++)
                {
                    Assert.Less(Vector3.Distance(Hand(body, one.Start + f, true), Hand(body, other.Start + f, false)), 0.06f, body.name + " " + fall + " frame " + f);
                    differ = Mathf.Max(differ, Vector3.Distance(Hand(body, one.Start + f, true), Hand(body, other.Start + f, true)));
                }
                Assert.Greater(differ, 0.2f, body.name + " " + fall);
                Vector3 head = Point(body, one.Start + one.Count - 1, "Bip01 Head", new Vector3(0f, 1.67f, 0f));
                Assert.Less(head.y, 0.45f);
                Assert.AreEqual(fall == ZombieMotion.FallForward, head.z > 1f, fall + " " + head);
            }
        }

        [Test]
        public void TheDeadLieTheWayTheBulletFlew()
        {
            Begin();
            var seen = new HashSet<ZombieMotion>();
            for (int i = 0; i < 40; i++)
            {
                float yaw = i * 77f, turned = i * 45f;
                int slot = Add(new Vector3(i % 7 * 3f, 0f, 70f), ZombieMode.Wander, yaw);
                Step(1);
                Vector3 bullet = Quaternion.Euler(0f, yaw + turned, 0f) * Vector3.forward;
                seen.Add(Fall(slot, bullet, i % 4 == 0 ? 7f : 4f));
                Vector3 way = Lies(Corpse(i), out float height);
                Assert.Less(height, 0.45f);
                Assert.Less(Vector3.Angle(way, bullet), 24f, $"number {i}, shot {turned} degrees from behind");
            }
            Assert.AreEqual(6, seen.Count, "All of them, sooner or later.");
        }

        [Test]
        public void ARunnerStumblesOnButNotIntoTheOneWhoShotHim([Values] bool near)
        {
            Begin();
            Vector3 prey = _m.Sim.Survivor(0).Position;
            int on = 0;
            for (int i = 0; i < 40; i++)
            {
                int slot = Add(prey + new Vector3(0f, 0f, 14f), ZombieMode.Chase, 180f);
                for (float z = 14f; z > (near ? 2.4f : 8f); z -= 4.5f * Frame)
                {
                    ref ZombieState state = ref _horde.States[slot];
                    state.PrevPosition = state.Position = prey + new Vector3(0f, 0f, z);
                    Step(1);
                }
                Fall(slot, Vector3.forward);
                Vector3 way = Lies(Corpse(i), out float _);
                if (way.z < 0f) on++;
            }
            if (near) Assert.AreEqual(0, on);
            else Assert.That(on, Is.InRange(6, 24));
        }
    }
}
