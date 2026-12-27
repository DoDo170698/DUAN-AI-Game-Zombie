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
    /// <summary>What a hit and a push do to a zombie that nothing else changes: ZombieFlinch and the staggers.</summary>
    public class ZombieReactTests
    {
        private const float Frame = 1f / 60f;
        private static readonly Vector3 Skull = new Vector3(0f, 1.66f, 0f), Breast = new Vector3(0f, 1.3f, 0.05f), LeftShoulder = new Vector3(-0.18f, 1.42f, 0f), RightShoulder = new Vector3(0.18f, 1.42f, 0f);

        private MatchFixture _m;
        private HordeData _horde;
        private ZombieAnimationAsset[] _bodies;
        private ZombieAnimator _animator;

        private void Begin()
        {
            _m = new MatchFixture(realHorde: true);
            _horde = (HordeData)typeof(ZombieHorde).GetField("_data", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(_m.RealHorde);
            foreach (int slot in Enumerable.Range(0, HordeData.Capacity).Where(_horde.IsAlive)) _horde.Remove(slot);
            _bodies = ZombieAnimBaker.BodyNames.Select(body => AssetDatabase.LoadAssetAtPath<ZombieAnimationAsset>(ZombieAnimBaker.AssetPath(body))).ToArray();
            _animator = new ZombieAnimator(_bodies.Concat(_bodies[0].Specials.Bodies).ToArray(), _bodies.Length, new GameFeelConfig(), HordeData.Capacity, 4);
        }

        private int Add(Vector3 at, ZombieMode mode, float yaw = 0f)
        {
            int slot = _m.Spawn(at);
            ref ZombieState state = ref _horde.States[slot];
            (state.Mode, state.TargetSurvivorId, state.Yaw, state.PrevPosition, state.Position) = (mode, mode == ZombieMode.Wander ? -1 : 0, yaw, at, at);
            return slot;
        }

        private void Step(int frames = 1) { for (int i = 0; i < frames; i++) _animator.Update(_m.Sim, 1f, Frame); }

        /// <summary>Goes straight on at this speed.</summary>
        private void Walk(int slot, float speed, int frames)
        {
            for (int i = 0; i < frames; i++)
            {
                ref ZombieState z = ref _horde.States[slot];
                z.PrevPosition = z.Position;
                z.Position += Quaternion.Euler(0f, z.Yaw, 0f) * Vector3.forward * (speed * Frame);
                Step();
            }
        }

        /// <param name="point">Beside, above and ahead of the spot it stands on, as it looks.</param>
        private GameplayEvent Blow(int slot, Vector3 point, Vector3 way, WeaponId weapon, HitZone zone = HitZone.Body, float share = 1f) => new GameplayEvent
        {
            Type = GameplayEventType.ZombieHit, TargetId = slot, Position = _horde.States[slot].Position + Quaternion.Euler(0f, _horde.States[slot].Yaw, 0f) * point,
            Direction = Quaternion.Euler(0f, _horde.States[slot].Yaw, 0f) * way, Amount = Mathf.RoundToInt(_m.Sim.Config.Weapons[(int)weapon].damage * share), Param = (byte)zone, Param2 = (byte)weapon
        };

        /// <summary>How far the hit alone moves a point, as the body looks: x to its right, z ahead.</summary>
        private Vector3 Moved(int slot, int bone, Vector3 rest)
        {
            ref ZombieAnimator.Pose pose = ref _animator.Poses[slot];
            Vector3 with = _animator.OnBone(slot, bone, rest);
            float w = pose.Jerk.w;
            pose.Jerk.w = 0f;
            Vector3 without = _animator.OnBone(slot, bone, rest);
            pose.Jerk.w = w;
            return Quaternion.Euler(0f, -_animator.Yaw(slot), 0f) * (with - without);
        }

        private Vector3 HeadMoved(int slot) => Moved(slot, _animator.Head, Skull);
        private Vector3 ChestMoved(int slot) => Moved(slot, _animator.Chest, Breast);
        /// <summary>By how many degrees the hit alone turns an arm.</summary>
        private float ArmTurned(int slot, string side)
        {
            int shoulder = Bone(side + " UpperArm"), hand = Bone(side + " Hand");
            Vector3[] rest = _bodies[_animator.Asset(slot)].BoneRest;
            ref ZombieAnimator.Pose pose = ref _animator.Poses[slot];
            Vector3 with = _animator.OnBone(slot, hand, rest[hand]) - _animator.OnBone(slot, shoulder, rest[shoulder]);
            float w = pose.Jerk.w;
            pose.Jerk.w = 0f;
            Vector3 without = _animator.OnBone(slot, hand, rest[hand]) - _animator.OnBone(slot, shoulder, rest[shoulder]);
            pose.Jerk.w = w;
            return Vector3.Angle(with, without);
        }
        private int Bone(string name) => Array.IndexOf(_bodies[0].BoneNames, "Bip01 " + name);

        /// <summary>The furthest a hit moves the head of somebody who stands there.</summary>
        private float Peak(WeaponId weapon, HitZone zone = HitZone.Body, float share = 1f)
        {
            int slot = Add(new Vector3(0f, 0f, 20f), ZombieMode.Wander);
            _horde.States[slot].Variant = 1;
            Step(20);
            _animator.Hit(Blow(slot, new Vector3(0f, 1.3f, 0.1f), Vector3.back, weapon, zone, share));
            float most = 0f;
            for (int i = 0; i < 20; i++)
            {
                Step();
                most = Mathf.Max(most, HeadMoved(slot).magnitude);
            }
            _horde.Remove(slot);
            Step();
            return most;
        }

        [Test]
        public void HoweverManyHitItHeadAndChestStayWhereTheyCanBeHit()
        {
            Begin();
            var random = new System.Random(5);
            int[] slots = Enumerable.Range(0, 24).Select(i => Add(new Vector3(i % 6 * 2f, 0f, 10f + i / 6 * 2f), i % 3 == 0 ? ZombieMode.WaitTurn : ZombieMode.Chase, i * 37f)).ToArray();
            float most = 0f, arms = 0f;
            for (int round = 0; round < 40; round++)
            {
                foreach (int slot in slots)
                {
                    WeaponId weapon = (WeaponId)random.Next(5);
                    // As bad as it gets: nine pellets at once, or six survivors at the same body.
                    for (int i = weapon == WeaponId.Shotgun ? 9 : random.Next(1, 4); i > 0; i--)
                        _animator.Hit(Blow(slot, new Vector3((float)random.NextDouble() * 0.5f - 0.25f, 0.2f + (float)random.NextDouble() * 1.5f, 0f),
                            Quaternion.Euler(0f, round * 9f, 0f) * Vector3.back, weapon, random.Next(4) == 0 ? HitZone.Head : HitZone.Body, 0.5f + (float)random.NextDouble()));
                }
                for (int i = 0; i < 4; i++)
                {
                    foreach (int slot in slots) Walk(slot, 0f, 0);
                    foreach (int slot in slots)
                    {
                        ref ZombieState z = ref _horde.States[slot];
                        z.PrevPosition = z.Position;
                        z.Position += Quaternion.Euler(0f, z.Yaw, 0f) * Vector3.forward * (slot % 4 * 1.4f * Frame);
                    }
                    Step();
                    foreach (int slot in slots)
                    {
                        most = Mathf.Max(most, Mathf.Max(HeadMoved(slot).magnitude, ChestMoved(slot).magnitude));
                        arms = Mathf.Max(arms, Mathf.Max(ArmTurned(slot, "L"), ArmTurned(slot, "R")));
                    }
                }
            }
            Debug.Log($"Head and chest at most {most * 100f:0.0} cm away, an arm turned by {arms:0} degrees.");
            Assert.LessOrEqual(most, ZombieFlinch.Limit + 0.005f);
            Assert.Greater(most, 0.09f, "It is worth looking at.");
            // Hit once more while they still swing, they go a fifth further than after any number of hits at once.
            Assert.That(arms, Is.InRange(25f, 75f));
            Step(30);
            foreach (int slot in slots)
            {
                Assert.Less(HeadMoved(slot).magnitude, 0.01f, "Over as soon as after one hit.");
                Assert.Less(Mathf.Max(ArmTurned(slot, "L"), ArmTurned(slot, "R")), 5f);
            }
        }

        [Test]
        public void ItGivesWayAlongTheBulletAndTheShoulderThatWasHitGoesBack()
        {
            Begin();
            foreach ((float beside, float yaw) in new[] { (-0.17f, 0f), (0.17f, 0f), (-0.17f, 140f), (0.17f, 250f) })
            {
                int slot = Add(new Vector3(0f, 0f, 20f), ZombieMode.Wander, yaw);
                Step(20);
                _animator.Hit(Blow(slot, new Vector3(beside, 1.38f, 0.1f), Vector3.back, WeaponId.Rifle));
                Step(4);
                Vector3 left = Moved(slot, Bone("L Clavicle"), LeftShoulder), right = Moved(slot, Bone("R Clavicle"), RightShoulder), hit = beside < 0f ? left : right, other = beside < 0f ? right : left;
                Assert.Less(ChestMoved(slot).z, -0.015f, "Back, away from the gun.");
                Assert.Less(HeadMoved(slot).z, -0.01f);
                Assert.Less(hit.z, -0.05f, "The shoulder that was hit.");
                Assert.Less(hit.z, other.z - 0.05f, "More than the other one.");
                _horde.Remove(slot);
                Step();
            }
            // From the side it goes to the side.
            int one = Add(new Vector3(0f, 0f, 20f), ZombieMode.Wander, 30f);
            Step(20);
            _animator.Hit(Blow(one, new Vector3(-0.2f, 1.3f, 0f), Vector3.right, WeaponId.Rifle));
            Step(4);
            Assert.Greater(HeadMoved(one).x, 0.02f);
            Assert.Less(Mathf.Abs(HeadMoved(one).z), 0.02f);
        }

        [Test]
        public void ALegThatIsHitGivesWayAndNoFootMoves()
        {
            Begin();
            foreach (bool left in new[] { true, false })
            {
                int slot = Add(new Vector3(0f, 0f, 20f), ZombieMode.Wander, 70f);
                Step(20);
                _animator.Hit(Blow(slot, new Vector3(left ? -0.1f : 0.1f, 0.5f, 0f), Vector3.back, WeaponId.Rifle));
                float lowest = 0f, other = 0f, slips = 0f;
                for (int i = 0; i < 20; i++)
                {
                    Step();
                    lowest = Mathf.Min(lowest, Moved(slot, Bone("Pelvis"), new Vector3(left ? -0.1f : 0.1f, 0.95f, 0f)).y);
                    other = Mathf.Min(other, Moved(slot, Bone("Pelvis"), new Vector3(left ? 0.1f : -0.1f, 0.95f, 0f)).y);
                    foreach (string foot in new[] { "L Foot", "R Foot" }) slips = Mathf.Max(slips, Moved(slot, Bone(foot), _bodies[_animator.Asset(slot)].BoneRest[Bone(foot)]).magnitude);
                }
                Assert.That(lowest, Is.InRange(-0.09f, -0.03f), "The hip on that side.");
                Assert.Less(lowest, other - 0.008f, "More than the other one.");
                Assert.Less(slips, 0.002f, "Its feet stay.");
                _horde.Remove(slot);
                Step();
            }
        }

        [Test]
        public void AHitIsOverAfterAThirdOfASecond()
        {
            Begin();
            foreach (HitZone zone in new[] { HitZone.Body, HitZone.Head })
            {
                int slot = Add(new Vector3(0f, 0f, 20f), ZombieMode.Wander);
                Step(20);
                _animator.Hit(Blow(slot, new Vector3(0f, 1.3f, 0.1f), Vector3.back, WeaponId.Rifle, zone));
                float peak = 0f, peakAt = 0f;
                for (int i = 1; i <= 18; i++)
                {
                    Step();
                    float far = HeadMoved(slot).magnitude;
                    if (far > peak) (peak, peakAt) = (far, i * Frame);
                }
                Assert.LessOrEqual(peakAt, 0.1f, "It snaps.");
                Assert.Less(HeadMoved(slot).magnitude, 0.2f * peak, zone + " after 0.3 s");
                Step(30);
                Assert.AreEqual(0f, _animator.Poses[slot].Jerk.w, "Nothing left to work out.");
                _horde.Remove(slot);
                Step();
            }
        }

        [Test]
        public void TheWeaponAndTheDamageCanBeSeen()
        {
            Begin();
            float smg = Peak(WeaponId.Smg), pistol = Peak(WeaponId.Pistol), rifle = Peak(WeaponId.Rifle), machete = Peak(WeaponId.Machete), pellet = Peak(WeaponId.Shotgun);
            Debug.Log($"Head, one hit in the chest: pellet {pellet * 100f:0.0}, submachine gun {smg * 100f:0.0}, pistol {pistol * 100f:0.0}, rifle {rifle * 100f:0.0}, machete {machete * 100f:0.0} cm");
            Assert.Less(pellet, smg);
            Assert.Less(smg, pistol);
            Assert.Less(pistol, rifle);
            Assert.Less(rifle, machete);
            Assert.Less(Peak(WeaponId.Rifle, HitZone.Body, 0.5f), 0.7f * rifle, "Far away it does less.");
            Assert.Greater(Peak(WeaponId.Rifle, HitZone.Head, 2f), rifle, "The head snaps.");
        }

        // ---- Pushed ----

        /// <summary>Shoves one that comes running, as the match does, and calls "each" after every frame.</summary>
        private int Shove(Vector3 way, float seconds, float far, Action<int, float> each)
        {
            Vector3 prey = _m.Sim.Survivor(0).Position;
            int slot = Add(prey - way.normalized * -4f, ZombieMode.Chase);
            ref ZombieState z = ref _horde.States[slot];
            z.Yaw = Mathf.Atan2(prey.x - z.Position.x, prey.z - z.Position.z) * Mathf.Rad2Deg;
            Walk(slot, 4.4f, 36);
            _animator.Shoved(prey);
            (z.Mode, z.ModeTime) = (ZombieMode.Stagger, 0f);
            for (float left = far, t = 0f; t < seconds; t += Frame)
            {
                float step = Mathf.Min(left, 10f * Frame);
                left -= step;
                z.PrevPosition = z.Position;
                z.Position += way.normalized * step;
                z.ModeTime = t;
                Step();
                each?.Invoke(slot, t);
            }
            z.Mode = ZombieMode.Chase;
            return slot;
        }

        [Test]
        public void HowItStaggersDependsOnThePushAndOnWhoItIs()
        {
            Vector3 ahead = Vector3.forward;
            var back = new Dictionary<ZombieMotion, int>();
            for (uint seed = 0; seed < 6000; seed++)
            {
                ZombieMotion motion = ZombieAnimator.StaggerOf(ZombieAnimator.SeedOf((int)seed % 150, (ushort)(seed / 150)), Vector3.back, ahead);
                back[motion] = back.TryGetValue(motion, out int before) ? before + 1 : 1;
                Assert.AreEqual(ZombieMotion.StaggerSpin, ZombieAnimator.StaggerOf(seed, Vector3.right, ahead));
                Assert.AreEqual(ZombieMotion.StaggerSpinOther, ZombieAnimator.StaggerOf(seed, Vector3.left, ahead));
                Assert.AreEqual(ZombieMotion.Hit, ZombieAnimator.StaggerOf(seed, Vector3.forward, ahead), "From behind.");
                Assert.AreEqual(ZombieMotion.Hit, ZombieAnimator.StaggerOf(seed, Vector3.zero, ahead), "A shot in the head pushes nobody.");
            }
            CollectionAssert.AreEquivalent(new[] { ZombieMotion.StaggerBack, ZombieMotion.StaggerBackOther, ZombieMotion.StaggerSpin, ZombieMotion.StaggerSpinOther }, back.Keys);
            foreach (KeyValuePair<ZombieMotion, int> way in back) Assert.That(way.Value / 6000f, Is.InRange(0.13f, 0.37f), way.Key.ToString());

            Begin();
            var seen = new HashSet<ZombieMotion>();
            for (int i = 0; i < 16; i++) _horde.Remove(Shove(Quaternion.Euler(0f, i * 22f, 0f) * Vector3.forward, 0.2f, 1.5f, (slot, t) => { if (t > 0.05f) seen.Add(_animator.Motion(slot)); }));
            Assert.GreaterOrEqual(seen.Count, 3);
            CollectionAssert.IsSubsetOf(seen, back.Keys);
        }

        [Test]
        public void WhoeverIsPushedKeepsItsFeetOnTheGround()
        {
            Begin();
            float fastest = 0f, highest = 0f;
            for (int i = 0; i < 12; i++)
            {
                var was = new Vector3[2];
                var low = new bool[2];
                int steps = 0;
                bool up = false;
                int slot = Shove(Quaternion.Euler(0f, i * 30f, 0f) * Vector3.forward, 0.8f, 1.5f, (one, t) =>
                {
                    Vector3[] rest = _bodies[_animator.Asset(one)].BoneRest;
                    for (int foot = 0; foot < 2; foot++)
                    {
                        int bone = Bone(foot == 0 ? "L Foot" : "R Foot");
                        Vector3 now = _animator.OnBone(one, bone, rest[bone]);
                        // The ankle of a foot that stands is a hand's breadth above the ground.
                        float height = now.y - _animator.Position(one).y - rest[bone].y;
                        Vector3 moved = now - was[foot];
                        moved.y = 0f;
                        // Down in this frame and in the last one: it stands.
                        if (t > 0.1f && height < 0.015f && low[foot]) fastest = Mathf.Max(fastest, moved.magnitude / Frame);
                        low[foot] = height < 0.015f;
                        if (t > 0.1f) highest = Mathf.Max(highest, height);
                        if (foot == 0 && height > 0.03f != up) (up, steps) = (!up, steps + 1);
                        was[foot] = now;
                    }
                });
                Assert.GreaterOrEqual(steps, 1, "It takes a step to catch itself.");
                Step(30);
                Assert.AreEqual(0f, _animator.Poses[slot].Jerk.w, "Its feet are its own again.");
                _horde.Remove(slot);
            }
            Debug.Log($"A foot on the ground slides with {fastest:0.00} m/s at most, a step goes {highest * 100f:0} cm up.");
            Assert.Less(fastest, 0.1f);
            Assert.Less(highest, 0.2f);
        }

        /// <summary>A client sees the mode change with one packet and the push with the next, and other bodies flinch in the same frames.</summary>
        [Test]
        public void APushThatIsSeenLateStillCountsAndNoFootJumps()
        {
            Begin();
            Vector3 prey = _m.Sim.Survivor(0).Position;
            int calm = Add(prey + new Vector3(-8f, 0f, -9f), ZombieMode.Chase);
            int[] others = Enumerable.Range(0, 6).Select(i => Add(prey + new Vector3(i * 1.5f - 4f, 0f, -9f), ZombieMode.Chase)).ToArray();
            int slot = Add(prey + new Vector3(0f, 0f, 2f), ZombieMode.Chase, 180f), foot = Bone("L Foot");
            Assert.Less(Mathf.Max(calm, others.Max()), slot, "They are worked out before him.");
            Step(30);
            Vector3 Foot() => _animator.OnBone(slot, foot, _bodies[_animator.Asset(slot)].BoneRest[foot]);
            // A step may begin at once, so what counts is how far it has gone along the ground.
            float Gone(Vector3 from) => new Vector2(Foot().x - from.x, Foot().z - from.z).magnitude;
            int thrown = 0;
            void Fly()
            {
                // They leave their feet behind, so their matrices are nothing like his.
                foreach (int one in others)
                {
                    ref ZombieState their = ref _horde.States[one];
                    (their.Mode, their.ModeTime, their.PrevPosition) = (ZombieMode.Stagger, thrown * Frame, their.Position);
                    their.Position += new Vector3(0f, 0f, -0.13f);
                }
                thrown++;
                Step();
            }
            void Hit(int one) => _animator.Hit(Blow(one, new Vector3(0.1f, 1.3f, 0.1f), Vector3.back, WeaponId.Rifle));
            foreach (int one in others.Append(slot)) Hit(one);
            for (int i = 0; i < 5; i++) Fly();
            Vector3 stood = Foot();
            ref ZombieState z = ref _horde.States[slot];
            (z.Mode, z.ModeTime) = (ZombieMode.Stagger, 0f);
            // One more before him: where his matrices were, there are now those of somebody who flies.
            Hit(calm);
            Fly();
            Assert.AreEqual(ZombieMotion.Hit, _animator.Motion(slot));
            Assert.Less(Gone(stood), 0.03f, "It stands where it stood.");
            _animator.Shoved(prey);
            z.ModeTime = Frame;
            Fly();
            Assert.That(_animator.Motion(slot), Is.InRange(ZombieMotion.StaggerBack, ZombieMotion.StaggerSpinOther));
            Assert.Less(Gone(stood), 0.03f);
        }

        [Test]
        public void TheHeavyOnesTakeItAsBefore()
        {
            Begin();
            foreach (SpecialKind kind in new[] { SpecialKind.Porter, SpecialKind.Speaker, SpecialKind.Cable })
            {
                int slot = Add(_m.Sim.Survivor(0).Position + new Vector3(0f, 0f, 2f), ZombieMode.Chase, 180f), index = Array.FindIndex(_horde.Specials, s => s.Kind == SpecialKind.None);
                // The load of the porter is gone, so she goes like the others and can be made to stagger.
                _horde.Specials[index] = new SpecialState { Kind = kind, Phase = kind == SpecialKind.Porter ? SpecialPhase.Broken : SpecialPhase.Active, Slot = (ushort)slot };
                _horde.SpecialIndex[slot] = (sbyte)index;
                _horde.SpecialCount++;
                Step(5);
                _animator.Shoved(_m.Sim.Survivor(0).Position);
                (_horde.States[slot].Mode, _horde.States[slot].ModeTime) = (ZombieMode.Stagger, 0.05f);
                Step(2);
                Assert.AreEqual(ZombieMotion.Hit, _animator.Motion(slot), kind.ToString());
                if (kind != SpecialKind.Porter) continue;
                _animator.Hit(Blow(slot, new Vector3(0.1f, 0.5f, 0f), Vector3.back, WeaponId.Rifle));
                Step(4);
                Assert.AreEqual(0f, Moved(slot, Bone("Pelvis"), new Vector3(0f, 0.95f, 0f)).y, 1e-4f, "Her legs do not give way.");
            }
        }

        [Test]
        public void TheLungeLandsWithBothHandsWhenTheMatchSaysSo()
        {
            Begin();
            foreach (ZombieAnimationAsset body in _bodies)
            {
                ZombieClip clip = body.Clips[(int)ZombieMotion.AttackLunge];
                Assert.AreEqual("AttackLunge", clip.Name);
                Assert.That(clip.ContactTime, Is.InRange(0.3f, 0.6f), body.name);
            }
            float windup = _m.Sim.Config.Zombie.attackWindupSeconds;
            int lunges = 0;
            for (int i = 0; i < 40; i++)
            {
                int slot = Add(_m.Sim.Survivor(0).Position + new Vector3(0f, 0f, 1.2f), ZombieMode.Chase, 180f);
                Step(2);
                ref ZombieState z = ref _horde.States[slot];
                z.Mode = ZombieMode.Attack;
                float furthest = float.MinValue, at = 0f;
                for (float t = 0f; t < windup + 0.2f; t += Frame)
                {
                    if (t >= windup) z.Mode = ZombieMode.Chase;
                    z.ModeTime = t;
                    Step();
                    if (_animator.Motion(slot) != ZombieMotion.AttackLunge) break;
                    // The hand that reaches less: they arrive together.
                    float reach = Mathf.Min(_animator.Position(slot).z - _animator.OnBone(slot, _animator.LeftHand, new Vector3(-0.6f, 0.99f, 0.09f)).z, _animator.Position(slot).z - _animator.OnBone(slot, _animator.RightHand, new Vector3(0.6f, 0.99f, 0.09f)).z);
                    if (reach > furthest) (furthest, at) = (reach, t);
                }
                if (furthest > float.MinValue)
                {
                    lunges++;
                    Assert.AreEqual(windup, at, 0.06f, "When the blow lands.");
                    Assert.Greater(furthest, 0.4f, "Both arms are out.");
                }
                _horde.Remove(slot);
                Step();
            }
            Assert.That(lunges, Is.InRange(4, 18), "About one in four.");
        }

        [Test]
        public void ReducedGoreAndFlashesStillCount()
        {
            Begin();
            int slot = Add(new Vector3(0f, 0f, 20f), ZombieMode.Wander);
            Step(5);
            Vector4 Shown(float blood, float flash)
            {
                (_animator.BloodScale, _animator.FlashScale) = (blood, flash);
                _animator.Hit(Blow(slot, new Vector3(0f, 1.3f, 0.1f), Vector3.back, WeaponId.Rifle));
                Step();
                return _animator.Looks[slot].State;
            }
            Vector4 full = Shown(1f, 1f), less = Shown(0.12f, 0.25f);
            Assert.Less(less.x, 0.2f * full.x);
            Assert.AreEqual(0.25f * full.y, less.y, 0.01f);
        }

        [Test]
        public void NothingIsAllocatedAndNoMoreThanTheMostAreWorkedOut()
        {
            Begin();
            int[] slots = Enumerable.Range(0, 60).Select(i => Add(new Vector3(i % 10 * 1.5f, 0f, 10f + i / 10 * 1.5f), ZombieMode.Chase, i * 31f)).ToArray();
            Step(10);
            void All(int frames)
            {
                for (int i = 0; i < frames; i++)
                {
                    foreach (int slot in slots) _animator.Hit(Blow(slot, new Vector3(0.1f, 1.3f, 0.1f), Vector3.back, (WeaponId)(i % 5)));
                    _animator.Shoved(new Vector3(5f, 0f, 12f));
                    Step();
                }
            }
            All(3);
            Assert.AreEqual(ZombieFlinch.Most, _animator.Flinches.Count);
            long before = GC.GetAllocatedBytesForCurrentThread();
            All(200);
            Assert.Less(GC.GetAllocatedBytesForCurrentThread() - before, 200, "Nothing in a frame.");
        }
    }
}
