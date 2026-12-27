using System;
using System.Linq;
using System.Reflection;
using GameZombie.Client;
using GameZombie.Editor;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GameZombie.Tests
{
    public class SpecialZombieViewTests
    {
        private const float Frame = 1f / 60f;
        private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

        private MatchFixture _m;
        private HordeData _horde;
        private ZombieAnimationAsset[] _bodies;
        private ZombieAnimator _animator;
        private GameObject _scene;

        [SetUp]
        public void SetUp()
        {
            _m = new MatchFixture(realHorde: true, beforeStart: m =>
            {
                m.Level.MannequinSpots = new[] { new MannequinSpot { Position = new Vector3(50f, 0f, 0f), Pose = 3 }, new MannequinSpot { Position = new Vector3(60f, 0f, 0f), Pose = 2 } };
                m.Level.Circles = Enumerable.Range(0, 3).Select(i => new CircleDef { Id = i, Center = new Vector3(i * 14f - 14f, 0f, 12f) }).ToArray();
            });
            _horde = (HordeData)typeof(ZombieHorde).GetField("_data", Hidden).GetValue(_m.RealHorde);
            foreach (int slot in Enumerable.Range(0, HordeData.Capacity).Where(_horde.IsAlive)) _horde.Remove(slot);
            _bodies = ZombieAnimBaker.BodyNames.Select(body => AssetDatabase.LoadAssetAtPath<ZombieAnimationAsset>(ZombieAnimBaker.AssetPath(body))).ToArray();
            SpecialZombieArt art = _bodies[0].Specials;
            Assert.IsNotNull(art, "Run ZombieArtBuilder.Build.");
            _animator = new ZombieAnimator(_bodies.Concat(art.Bodies).ToArray(), _bodies.Length, new GameFeelConfig(), HordeData.Capacity, 20);
        }

        [TearDown]
        public void TearDown()
        {
            if (_scene != null) Object.DestroyImmediate(_scene);
        }

        private int Add(SpecialKind kind, SpecialPhase phase, Vector3 at)
        {
            int slot = _m.Spawn(at), index = Array.FindIndex(_horde.Specials, s => s.Kind == SpecialKind.None);
            _horde.Specials[index] = new SpecialState { Kind = kind, Phase = phase, Slot = (ushort)slot };
            _horde.SpecialIndex[slot] = (sbyte)index;
            _horde.SpecialCount++;
            return slot;
        }

        private ref SpecialState Special(int slot) => ref _horde.Specials[_horde.SpecialIndex[slot]];
        private void Step(int frames = 1) { for (int i = 0; i < frames; i++) _animator.Update(_m.Sim, 1f, Frame); }
        private SpecialBody Shown(int slot) => (SpecialBody)(_animator.Asset(slot) - _bodies.Length);

        [Test]
        public void TheDeadDissolveUnlessAMeasuringViewKeepsThem()
        {
            foreach (bool keep in new[] { false, true })
            {
                _animator.KeepCorpses = keep;
                int slot = _m.Spawn(Vector3.zero);
                Step();
                _animator.Kill(slot, Vector3.forward, 4f, false);
                _horde.Remove(slot);
                Step();
                Assert.AreEqual(1, _animator.CorpseCount);
                Step(Mathf.CeilToInt((_m.Config.Zombie.corpseSeconds + _m.Config.Zombie.corpseFadeSeconds) / Frame) + 2);
                Assert.AreEqual(keep ? 1 : 0, _animator.CorpseCount, "kept: " + keep);
            }
        }

        [Test]
        public void ABrokenPartChangesTheBodyInTheSameFrame()
        {
            int ordinary = _m.Spawn(Vector3.zero), helmet = Add(SpecialKind.Helmet, SpecialPhase.Active, Vector3.right * 3f),
                speaker = Add(SpecialKind.Speaker, SpecialPhase.Active, Vector3.right * 6f), mannequin = Add(SpecialKind.Mannequin, SpecialPhase.Dormant, Vector3.right * 9f);
            Step();
            Assert.Less(_animator.Asset(ordinary), _bodies.Length);
            Assert.AreEqual(SpecialBody.Helmet, Shown(helmet));
            Assert.AreEqual(SpecialBody.Speaker, Shown(speaker));
            Assert.AreEqual(SpecialBody.Mannequin, Shown(mannequin));
            Assert.AreEqual(ZombieHeadwear.None, _animator.Headwear(helmet));
            Assert.Greater(_animator.Lamps(speaker).magnitude, 0.1f);
            Special(helmet).Phase = Special(speaker).Phase = SpecialPhase.Broken;
            Step();
            Assert.AreEqual(SpecialBody.HelmetBare, Shown(helmet));
            Assert.AreEqual(SpecialBody.SpeakerBroken, Shown(speaker));
            Assert.AreEqual(Vector3.zero, _animator.Lamps(speaker));
            // The next zombie in this slot is an ordinary one again.
            _horde.Remove(helmet);
            Assert.AreEqual(helmet, _m.Spawn(Vector3.zero));
            Step();
            Assert.Less(_animator.Asset(helmet), _bodies.Length);
            Assert.IsFalse(_animator.IsSpecial(helmet));
        }

        [Test]
        public void AWatchedMannequinHoldsItsFrame()
        {
            int slot = Add(SpecialKind.Mannequin, SpecialPhase.Dormant, new Vector3(59f, 0f, 0f));
            ZombieAnimator.Pose Pose() => _animator.Poses[slot];
            Step();
            ZombieAnimator.Pose standing = Pose();
            int own = _bodies.Sum(b => b.FrameCount) + _bodies[0].Specials.Bodies.Take((int)SpecialBody.Mannequin).Sum(b => b.FrameCount);
            Assert.AreEqual(own + 2, standing.ClipB.x, "Pose of the nearest place.");
            Step(30);
            Assert.AreEqual(standing.ClipB, Pose().ClipB);

            // It wakes, somebody still looks: not a hair moves. Then nobody looks and it runs.
            Special(slot).Phase = SpecialPhase.Active;
            Special(slot).Watchers = 4;
            Step(30);
            Assert.AreEqual(standing.ClipB, Pose().ClipB);
            Special(slot).Watchers = 0;
            ref ZombieState zombie = ref _horde.States[slot];
            void Run(int frames)
            {
                for (int i = 0; i < frames; i++)
                {
                    ref ZombieState z = ref _horde.States[slot];
                    z.Mode = ZombieMode.Chase;
                    z.Position += Vector3.back * (5.2f * Frame);
                    z.PrevPosition = z.Position;
                    Step();
                }
            }
            Run(40);
            Assert.AreNotEqual(standing.ClipB.x, Pose().ClipB.x);
            Special(slot).Watchers = 1;
            Step();
            ZombieAnimator.Pose caught = Pose();
            _animator.Hit(new GameplayEvent { Type = GameplayEventType.ZombieHit, TargetId = slot, Direction = Vector3.forward, Position = zombie.Position + Vector3.up * 1.3f, Amount = 34, Param2 = (byte)WeaponId.Rifle });
            Step(30);
            Assert.AreEqual(caught.ClipA, Pose().ClipA);
            Assert.AreEqual(caught.ClipB, Pose().ClipB);
            Assert.AreEqual(0f, Pose().Jerk.w, "A shell does not flinch.");

            Special(slot).Phase = SpecialPhase.Cracked;
            Step(20);
            Assert.AreEqual(0.85f, _animator.Looks[slot].Tint.x, 0.01f, "The shell is open.");
            Special(slot).Phase = SpecialPhase.Active;
            Step(90);
            Assert.AreEqual(0.4f, _animator.Looks[slot].Tint.x, 0.01f, "It closes, but not quite.");
        }

        [Test]
        public void SpecialBodiesFitTheClipsOfTheirBase()
        {
            SpecialZombieArt art = _bodies[0].Specials;
            Assert.AreEqual((int)SpecialBody.Count, art.Bodies.Length);
            Assert.AreEqual(art.Bodies.Length, art.Materials.Length);
            Assert.AreEqual(3, art.LooseHelmet.Length);
            for (int i = 0; i < art.Bodies.Length; i++)
            {
                ZombieAnimationAsset body = art.Bodies[i];
                Assert.Contains(body.Motions, _bodies, body.name);
                Assert.AreNotSame(body, body.Motions);
                CollectionAssert.AreEqual(body.Motions.BoneNames, body.BoneNames);
                Assert.AreEqual(i == (int)SpecialBody.Mannequin ? 4 : 0, body.FrameCount);
                Assert.AreEqual(4, body.Lods.Length);
                Assert.IsTrue(art.Materials[i].IsKeywordEnabled("_SPECIAL"));
                // Standing, in metres: a wrong bind pose shows as a giant or as somebody lying on the floor. A cap or a quiff comes on top.
                Bounds bounds = Skinned(body.Lods[1], body.Motions, body.Motions.Clips[(int)ZombieMotion.Idle].Start);
                Assert.AreEqual(0f, bounds.min.y, 0.08f, body.name);
                Assert.AreEqual(i >= (int)SpecialBody.Showman ? 1.82f : 1.75f, bounds.max.y, 0.25f, body.name);
            }
            // The showman is that much taller in all his own clips.
            ZombieAnimationAsset showman = art.Bodies[(int)SpecialBody.Showman];
            Bounds hauling = Skinned(showman.Lods[1], showman.Motions, showman.Motions.Clips[(int)ZombieMotion.ShowmanHaul].Start);
            Assert.AreEqual(0f, hauling.min.y, 0.12f);
            Assert.That(hauling.max.y, Is.InRange(1.95f, 2.75f));
        }

        [Test]
        public void TheCartIsOneMeshWithEveryPartInItsPlace()
        {
            BossArt art = _bodies[0].Specials.Boss;
            Assert.AreEqual((BossLayout.Speakers + 1) * BossArt.CartLods, art.Cart.Length);
            foreach (Mesh mesh in art.Cart)
            {
                var bones = new System.Collections.Generic.List<Vector4>();
                mesh.GetUVs(2, bones);
                CollectionAssert.AreEquivalent(Enumerable.Range(0, BossLayout.Bones), bones.Select(b => (int)b.x).Distinct(), mesh.name);
                var bounds = new Bounds(Vector3.up, Vector3.zero);
                Vector3[] points = mesh.vertices;
                for (int i = 0; i < points.Length; i++)
                {
                    int bone = (int)bones[i].x;
                    Vector3 of = bone >= BossLayout.FirstSpeaker ? BossLayout.Speaker[bone - BossLayout.FirstSpeaker] : bone >= BossLayout.FirstWheel ? BossLayout.Wheel[bone - BossLayout.FirstWheel] : Vector3.zero;
                    bounds.Encapsulate(points[i] + of);
                }
                Assert.AreEqual(0f, bounds.min.y, 0.05f, mesh.name + " stands on its wheels.");
                Assert.That(bounds.max.y, Is.InRange(2.6f, 4f), mesh.name);
                Assert.That(bounds.size.x, Is.InRange(1.6f, 3.2f), mesh.name);
            }
        }

        [Test]
        public void EachStageHasLostOneSpeakerMore()
        {
            for (byte stage = 1; stage <= 3; stage++) Assert.AreEqual(stage - 1, BossLayout.BrokenIn(new BossState { Act = BossAct.Roaming, Stage = stage }));
            Assert.AreEqual(3, BossLayout.BrokenIn(new BossState { Act = BossAct.Dying, Stage = 3 }));
        }

        [Test]
        public void TheBulbsOfTheShowmanBlinkInTurnAndNeverFast([Values] bool shorted)
        {
            // Three flashes a second are the limit for whoever cannot stand them.
            int flashes = 0;
            for (float t = 0f; t < 10f; t += Frame)
                if (SpecialZombieArt.BossLamps(t + Frame, false, shorted).x > SpecialZombieArt.BossLamps(t, false, shorted).x + 0.15f) flashes++;
            Assert.That(flashes, Is.InRange(5, 30));
            Assert.AreEqual(SpecialZombieArt.BossLamps(1f, true, shorted), SpecialZombieArt.BossLamps(1.3f, true, shorted));
        }

        [Test]
        public void ZombiesThatComeTogetherDoNotWearTheSame()
        {
            for (int i = 0; i < 60; i++) _m.Spawn(new Vector3(i, 0f, 5f));
            Step();
            var last = new System.Collections.Generic.Dictionary<int, int>();
            var looks = new System.Collections.Generic.HashSet<(int, int)>();
            for (int slot = 0; slot < 60; slot++)
            {
                int body = _animator.Asset(slot), outfit = _animator.Outfit(slot);
                Assert.Less(outfit, _bodies[body].Outfits);
                if (last.TryGetValue(body, out int before) && _bodies[body].Outfits > 1) Assert.AreNotEqual(before, outfit, "The last one with this body came just before.");
                last[body] = outfit;
                looks.Add((body, outfit));
            }
            Assert.AreEqual(last.Keys.Sum(body => _bodies[body].Outfits), looks.Count, "Every outfit is seen.");
        }

        [Test]
        public void ThePatchIsUnderTheFeetAndTheTorchInTheHand()
        {
            int slot = _m.Spawn(new Vector3(4f, 0f, 5f)), guard = Add(SpecialKind.Guard, SpecialPhase.Patrol, new Vector3(9f, 0f, 5f));
            for (int i = 0; i < 40; i++)
            {
                foreach (int walker in new[] { slot, guard })
                {
                    ref ZombieState z = ref _horde.States[walker];
                    z.Mode = ZombieMode.Chase;
                    z.PrevPosition = z.Position += Vector3.back * (2.8f * Frame);
                    z.Yaw = 180f;
                }
                Step();
            }
            Vector3 center = _animator.GroundMark(slot).Center, body = _animator.Position(slot);
            Assert.AreEqual(body.y, center.y, 0.001f);
            Assert.Less(Vector3.Distance(center, body), 0.6f);
            _animator.Torch(guard, out Vector3 lens, out Quaternion turn);
            lens -= _animator.Position(guard);
            Assert.That(lens.y, Is.InRange(0.7f, 1.5f));
            Assert.That(new Vector2(lens.x, lens.z).magnitude, Is.InRange(0.15f, 0.8f));
            Assert.Less(Vector3.Angle(turn * Vector3.forward, Vector3.back), 60f);
        }

        [Test]
        public void TheLastStandStaysInItsBudgetAndAllocatesNothing()
        {
            ZombieRenderer renderer = CreateRenderer();
            var flood = new GameObject("Flood").AddComponent<Light>();
            var beam = new GameObject("Light Cone").AddComponent<MeshRenderer>();
            flood.transform.SetParent(_scene.transform);
            beam.transform.SetParent(_scene.transform);
            int slot = Add(SpecialKind.Showman, SpecialPhase.Active, new Vector3(0f, 0f, 7f));
            var view = new StagedView(_m.Sim) { Stage = new BossState { Act = BossAct.WaveWindup, Stage = 2, Slot = (ushort)slot, ActLeft = 0.4f, WaveDirection = Vector3.back, HintCircle = 2, LouderId = 0 } };
            view.Circles[0] = new CircleState { Mode = CircleMode.Powered, Left = 6f };
            view.Circles[1] = new CircleState { Mode = CircleMode.Cooling, Left = 9f };
            Action<IMatchView, float, float> draw = Allocate(renderer);
            for (int i = 0; i < 5; i++) draw(view, 1f, Frame);
            BossCart cart = renderer.Boss.Cart;
            Assert.IsTrue(cart.IsShown);
            Assert.AreEqual(1, cart.Broken);
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 20; i++) draw(view, 1f, Frame);
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            int cable = renderer.GetComponentsInChildren<LineRenderer>().Count(line => line.enabled), all = renderer.DrawCalls + renderer.Boss.DrawCalls + cable;
            Debug.Log($"Boss alone: {renderer.DrawCalls} for body and cart, {renderer.Boss.DrawCalls} for ground and beams, {cable} cable, {allocated} bytes in 20 frames");
            Assert.LessOrEqual(all, 14, "One of the fifteen is for the sparks.");
            Assert.AreEqual(0, allocated);
            Assert.LessOrEqual(renderer.GetComponentsInChildren<Light>().Count(light => light.enabled && light.shadows != LightShadows.None), 1);

            // He is gone, the wreck stays and is dark.
            view.Stage = new BossState { Act = BossAct.None, LouderId = -1, HintCircle = -1 };
            _horde.Remove(slot);
            for (int i = 0; i < 90; i++) draw(view, 1f, Frame);
            Assert.IsTrue(cart.IsShown);
            Assert.AreEqual(3, cart.Broken);
            Assert.AreEqual(Vector3.zero, cart.Lamps);
            Assert.IsFalse(flood.enabled || beam.enabled, "The yard is dark since the first speaker broke.");
        }

        [Test]
        public void TheOpenSpeakerIsMarkedWhereTheMatchHitsIt()
        {
            var feet = new Vector3(3f, 0f, -7f);
            const float yaw = 130f;
            Quaternion turn = Quaternion.Euler(0f, yaw, 0f), back = Quaternion.Inverse(turn);
            Vector3 cart = BossLayout.CartOf(feet, turn);
            for (int i = 0; i < BossLayout.Speakers; i++)
                Assert.Less(Vector3.Distance(BossSpeakers.Center(feet, yaw, i), cart + turn * BossLayout.BoxOf(i).center), 0.01f);
            var random = new System.Random(7);
            float Any() => (float)random.NextDouble() * 2f - 1f;
            for (int n = 0; n < 3000; n++)
            {
                int broken = n % 3;
                Vector3 eye = cart + new Vector3(Any(), 0f, Any()).normalized * (6f + 30f * Mathf.Abs(Any())) + Vector3.up * 1.6f, dir = (cart + new Vector3(Any(), 1.8f + 1.5f * Any(), Any()) - eye).normalized;
                Assert.AreEqual(BossSpeakers.RaycastWhole(eye, dir, 100f, feet, yaw, broken, out _), BossLayout.FirstBox(new Ray(back * (eye - cart), back * dir), broken));
            }
        }

        [Test]
        public void AMannequinStandsLikeTheRealOneNextToIt([NUnit.Framework.Range(0, 3)] int pose)
        {
            string name = "MS_Env_Mannequin_" + "ABCD"[pose];
            string path = AssetDatabase.FindAssets(name + " t:GameObject").Select(AssetDatabase.GUIDToAssetPath).FirstOrDefault(p => p.EndsWith(".fbx"));
            if (path == null) Assert.Ignore(name + " is not in the project yet.");
            MeshFilter real = AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponentsInChildren<MeshFilter>(true).First(f => f.name.EndsWith("_LOD0") || f.sharedMesh.name.EndsWith("_LOD0"));
            Vector3[] points = real.sharedMesh.vertices.Select(real.transform.localToWorldMatrix.MultiplyPoint3x4).ToArray();
            ZombieAnimationAsset live = _bodies[0].Specials.Bodies[(int)SpecialBody.Mannequin];
            Vector3[] own = SkinnedPoints(live.Lods[0], live, pose);
            float worst = 0f;
            for (int i = 0; i < points.Length; i += 11) worst = Mathf.Max(worst, own.Min(p => Vector3.Distance(p, points[i])));
            Debug.Log($"{name}: at most {worst * 1000f:0} mm between the two");
            Assert.Less(worst, 0.05f);
        }

        private static Bounds Skinned(Mesh mesh, ZombieAnimationAsset rows, int frame)
        {
            Vector3[] points = SkinnedPoints(mesh, rows, frame);
            var bounds = new Bounds(points[0], Vector3.zero);
            foreach (Vector3 point in points) bounds.Encapsulate(point);
            return bounds;
        }

        private static Vector3[] SkinnedPoints(Mesh mesh, ZombieAnimationAsset rows, int frame)
        {
            var bones = new System.Collections.Generic.List<Vector4>();
            var weights = new System.Collections.Generic.List<Vector4>();
            mesh.GetUVs(2, bones);
            mesh.GetUVs(3, weights);
            return mesh.vertices.Select((v, i) =>
            {
                Vector3 sum = Vector3.zero;
                for (int k = 0; k < 4; k++)
                {
                    if (weights[i][k] <= 0f) continue;
                    int row = (frame * rows.BoneCount + (int)bones[i][k]) * 3;
                    var p = new Vector4(v.x, v.y, v.z, 1f);
                    sum += weights[i][k] * new Vector3(Vector4.Dot(rows.Rows[row], p), Vector4.Dot(rows.Rows[row + 1], p), Vector4.Dot(rows.Rows[row + 2], p));
                }
                return sum;
            }).ToArray();
        }

        private ZombieRenderer CreateRenderer()
        {
            _scene = new GameObject("Horde");
            var eye = new GameObject("Eye").AddComponent<Camera>();
            eye.transform.SetParent(_scene.transform);
            eye.transform.position = new Vector3(0f, 1.6f, -3f);
            var renderer = _scene.AddComponent<ZombieRenderer>();
            void Set(string field, object value) => typeof(ZombieRenderer).GetField(field, Hidden).SetValue(renderer, value);
            Set("_camera", eye);
            Set("_feelAsset", AssetDatabase.LoadAssetAtPath<GameFeelConfigAsset>(ConfigBuilder.FeelAsset));
            Set("_paletteShader", AssetDatabase.LoadAssetAtPath<ComputeShader>(ZombieArtBuilder.Shaders + "/CS_ZombiePalette.compute"));
            Set("_assets", _bodies);
            Set("_materials", ZombieAnimBaker.BodyNames.Select(body => AssetDatabase.LoadAssetAtPath<Material>(ZombieArtBuilder.MaterialPath(body))).ToArray());
            return renderer;
        }

        private Action<IMatchView, float, float> Allocate(ZombieRenderer renderer)
        {
            typeof(ZombieRenderer).GetMethod("Allocate", Hidden).Invoke(renderer, new object[] { _m.Sim });
            return (Action<IMatchView, float, float>)Delegate.CreateDelegate(typeof(Action<IMatchView, float, float>), renderer, typeof(ZombieRenderer).GetMethod("DrawFrame", Hidden));
        }

        [Test]
        public void ACrowdWithAllKindsStaysInTheBudgetAndAllocatesNothing()
        {
            ZombieRenderer renderer = CreateRenderer();
            Vector3 eye = new Vector3(0f, 1.6f, -3f);
            Add(SpecialKind.Speaker, SpecialPhase.Active, new Vector3(-2f, 0f, 6f));
            Add(SpecialKind.Mannequin, SpecialPhase.Dormant, new Vector3(2f, 0f, 5f));
            Add(SpecialKind.Mannequin, SpecialPhase.Active, new Vector3(3f, 0f, 14f));
            for (int i = 0; i < 5; i++) Add(SpecialKind.Helmet, i < 2 ? SpecialPhase.Broken : SpecialPhase.Active, new Vector3(i * 1.5f - 3f, 0f, 3f + i * 4f));
            var random = new System.Random(5);
            while (_horde.AliveCount < HordeData.Capacity)
            {
                float far = 25f * (float)random.NextDouble();
                _m.Spawn(new Vector3(((float)random.NextDouble() - 0.5f) * (3f + far), 0f, far));
            }
            Action<IMatchView, float, float> draw = Allocate(renderer);
            var animator = (ZombieAnimator)typeof(ZombieRenderer).GetField("_animator", Hidden).GetValue(renderer);
            for (int i = 0; i < 5; i++) draw(_m.Sim, 1f, Frame);
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 20; i++) draw(_m.Sim, 1f, Frame);
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < 200; i++) renderer.ContactShadows.Draw(_m.Sim, animator, eye, 0);
            double shadows = clock.Elapsed.TotalMilliseconds / 200;
            int with = renderer.DrawCalls;
            renderer.ShowHeadwear = false;
            draw(_m.Sim, 1f, Frame);
            Debug.Log($"Crowd of 150 with 8 specials: {with} draw calls, {renderer.DrawCalls} without hats, {allocated} bytes in 20 frames, contact shadows {shadows:0.000} ms");
            Assert.Less(with, ZombieRenderer.MaxDrawCalls, "At the limit something is missing.");
            Assert.Less(renderer.DrawCalls, ZombieRenderer.MaxDrawCalls, "Bodies alone must never reach the limit, or some would vanish.");
            Assert.AreEqual(0, allocated);
            Assert.Greater(renderer.ContactShadows.Count, 100);
            Assert.AreEqual(1, renderer.GetComponentsInChildren<Light>(true).Count(light => light.enabled));
        }

        [Test]
        public void SixLooseHelmetsAtMostAndForTwentySeconds()
        {
            SpecialZombieArt art = _bodies[0].Specials;
            var helmets = new LooseHelmets(art.LooseHelmet, art.LooseHelmetMaterial);
            for (int i = 0; i < 9; i++) helmets.Throw(new Vector3(i, 1.7f, 0f), Quaternion.identity, Vector3.forward);
            Assert.AreEqual(LooseHelmets.Capacity, helmets.Count);
            for (float t = 0f; t < LooseHelmets.Seconds - 0.5f; t += 0.05f) helmets.Step(0.05f);
            Assert.AreEqual(LooseHelmets.Capacity, helmets.Count);
            for (float t = 0f; t < 1f; t += 0.05f) helmets.Step(0.05f);
            Assert.AreEqual(0, helmets.Count);
        }
    }
}
