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
using Object = UnityEngine.Object;

namespace GameZombie.Tests
{
    /// <summary>What the cable thief and the porter look like: the clips they play, the load, the current, and what it all costs.</summary>
    public class CablePorterViewTests
    {
        private const float Frame = 1f / 60f;
        private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

        private MatchFixture _m;
        private HordeData _horde;
        private ZombieAnimationAsset[] _bodies;
        private SpecialZombieArt _art;
        private ZombieAnimator _animator;
        private SpecialProps _props;
        private GameObject _scene;
        private readonly Vector3 _eye = new Vector3(0f, 1.6f, -6f);

        [SetUp]
        public void SetUp()
        {
            _m = new MatchFixture(realHorde: true);
            _horde = (HordeData)typeof(ZombieHorde).GetField("_data", Hidden).GetValue(_m.RealHorde);
            foreach (int slot in Enumerable.Range(0, HordeData.Capacity).Where(_horde.IsAlive)) _horde.Remove(slot);
            _bodies = ZombieAnimBaker.BodyNames.Select(body => AssetDatabase.LoadAssetAtPath<ZombieAnimationAsset>(ZombieAnimBaker.AssetPath(body))).ToArray();
            _art = _bodies[0].Specials;
            Assert.IsNotNull(_art, "Run ZombieArtBuilder.Build.");
            _animator = new ZombieAnimator(_bodies.Concat(_art.Bodies).ToArray(), _bodies.Length, new GameFeelConfig(), HordeData.Capacity, 20);
            _scene = new GameObject("Special Props");
            _props = new SpecialProps(_art, _scene.transform);
        }

        [TearDown]
        public void TearDown()
        {
            _props.Release();
            Object.DestroyImmediate(_scene);
        }

        private int Add(SpecialKind kind, Vector3 at)
        {
            int slot = _m.Spawn(at), index = Array.FindIndex(_horde.Specials, s => s.Kind == SpecialKind.None);
            _horde.Specials[index] = new SpecialState { Kind = kind, Phase = SpecialPhase.Active, Slot = (ushort)slot, Generation = _horde.States[slot].Generation, PartHealth = 200, OtherPartHealth = kind == SpecialKind.Porter ? 200 : 0 };
            _horde.SpecialIndex[slot] = (sbyte)index;
            _horde.SpecialCount++;
            ref ZombieState z = ref _horde.States[slot];
            (z.Mode, z.Yaw, z.PrevPosition) = (ZombieMode.Chase, 0f, z.Position);
            return slot;
        }

        private ref SpecialState Special(int slot) => ref _horde.Specials[_horde.SpecialIndex[slot]];
        private void Enter(int slot, SpecialPhase phase, float seconds = 0f) => (Special(slot).Phase, Special(slot).PhaseLeft) = (phase, seconds);

        /// <param name="speed">Straight ahead, in metres a second.</param>
        private void Step(int slot, int frames, float speed = 0f, bool calm = false, Action each = null)
        {
            for (int i = 0; i < frames; i++)
            {
                ref ZombieState z = ref _horde.States[slot];
                z.PrevPosition = z.Position += Vector3.forward * (speed * Frame);
                if (_horde.SpecialIndex[slot] >= 0) Special(slot).PhaseLeft = Mathf.Max(0f, Special(slot).PhaseLeft - Frame);
                _animator.FlashScale = calm ? 0f : 1f;
                _animator.Update(_m.Sim, 1f, Frame);
                _props.Update(_m.Sim, _animator, _eye, calm, Frame);
                each?.Invoke();
            }
        }

        [Test]
        public void EveryClipIsWhereItsMotionLooksItUp()
        {
            foreach (ZombieAnimationAsset body in _bodies)
            {
                Assert.AreEqual((int)ZombieMotion.Count, body.Clips.Length, body.name);
                for (int i = 0; i < body.Clips.Length; i++)
                    if (body.Clips[i].Name.Length > 0) Assert.AreEqual(((ZombieMotion)i).ToString(), body.Clips[i].Name, body.name);
            }
            ZombieClip cable(ZombieMotion motion) => _art.Bodies[(int)SpecialBody.Cable].Clips[(int)motion];
            ZombieClip porter(ZombieMotion motion) => _art.Bodies[(int)SpecialBody.Porter].Clips[(int)motion];
            Assert.AreEqual(_m.Config.Specials.Cable.windupSeconds, cable(ZombieMotion.CableCharge).Seconds, 0.05f);
            Assert.AreEqual(_m.Config.Specials.dyingSeconds, cable(ZombieMotion.CableDying).Seconds, 0.05f);
            Assert.AreEqual("CableDischarge", cable(ZombieMotion.CableDischarge).Name);
            Assert.AreEqual(_m.Config.Specials.Porter.windupSeconds, porter(ZombieMotion.PorterBrace).Seconds, 0.05f);
            Assert.AreEqual(1.2f, porter(ZombieMotion.PorterSweep).Seconds, 0.05f);
            Assert.IsTrue(porter(ZombieMotion.PorterCarry).Loop && porter(ZombieMotion.PorterEmpty).Loop);
            Assert.AreEqual(2.2f, porter(ZombieMotion.PorterCarry).GroundSpeed, 0.4f);
        }

        [Test]
        public void ThePorterHoldsHisPoleAndIsWhereTheMatchHitsHim()
        {
            int slot = Add(SpecialKind.Porter, Vector3.zero);
            Step(slot, 90, 2.6f);
            float handOff = 0f, headOff = 0f;
            var basketsOff = new float[2];
            void Look()
            {
                Quaternion turn = Quaternion.Euler(0f, _animator.Yaw(slot) + _animator.PoleYaw(slot), 0f);
                Vector3 shoulder = _animator.OnBone(slot, _animator.Chest, SpecialLayout.Shoulder), hand = _animator.OnBone(slot, _animator.RightHand, s_Grip);
                handOff = Mathf.Max(handOff, Vector3.Cross(hand - shoulder, turn * Vector3.forward).magnitude);
                if (_animator.SweepTime(slot) >= 0f) return;
                for (int part = 0; part < 2; part++)
                    basketsOff[part] = Mathf.Max(basketsOff[part], Vector3.Distance(_props.Porter.MiddleOf(slot, part), PorterBaskets.Center(_animator.Position(slot), _animator.Yaw(slot), Special(slot), part, _m.Config.Specials)));
            }
            void Say(string what) => Debug.Log($"Porter, {what}: hand at most {handOff * 1000f:0} mm off the pole, baskets {basketsOff[0] * 1000f:0} and {basketsOff[1] * 1000f:0} mm off the spheres of the match");
            Step(slot, 60, 2.6f, each: Look);
            Say("walking");
            Assert.Less(handOff, 0.1f);
            // They swing by up to 15 cm; half of the basket stays in the sphere, which has 34.
            Assert.Less(basketsOff.Max(), 0.25f);
            (handOff, basketsOff[0], basketsOff[1]) = (0f, 0f, 0f);
            Step(slot, 90);
            Enter(slot, SpecialPhase.Windup, 0.7f);
            Step(slot, 42, each: Look);
            Say("bracing");
            Assert.Less(basketsOff.Max(), 0.25f);
            Enter(slot, SpecialPhase.Active);
            Step(slot, 60, each: Look);
            Assert.Less(handOff, 0.12f, "Brace and sweep");

            // Without the load the head is what one shoots at.
            Special(slot).PartHealth = Special(slot).OtherPartHealth = 0;
            Enter(slot, SpecialPhase.Broken);
            Step(slot, 60, 2.6f);
            Step(slot, 40, 2.6f, each: () => headOff = Mathf.Max(headOff, Vector3.Distance(_animator.OnBone(slot, _animator.Head, s_Skull) - _animator.Position(slot), new Vector3(0f, 1.64f, 0f))));
            Assert.Less(headOff, 0.11f);
        }

        // Where the right hand closes, special_porter_carry.json; the middle of the skull, see ZombieAnimBaker.
        private static readonly Vector3 s_Grip = new Vector3(0.5605f, 1.0287f, 0.0535f), s_Skull = new Vector3(-0.0029f, 1.6733f, -0.0405f);

        [Test]
        public void TheSweepIsOneWholeTurnToTheRight([Values(24, 60, 144)] int rate)
        {
            int slot = Add(SpecialKind.Porter, Vector3.zero);
            Step(slot, 60, 2.6f);
            Enter(slot, SpecialPhase.Windup, 0.7f);
            Step(slot, 42);
            Enter(slot, SpecialPhase.Active);
            float before = _animator.Yaw(slot) + _animator.PoleYaw(slot), turned = 0f, widest = 0f;
            for (int i = 0; i < rate; i++)
            {
                _animator.Update(_m.Sim, 1f, 1f / rate);
                _props.Update(_m.Sim, _animator, _eye, false, 1f / rate);
                float now = _animator.Yaw(slot) + _animator.PoleYaw(slot), step = Mathf.DeltaAngle(before, now);
                turned += step;
                before = now;
                widest = Mathf.Max(widest, _props.Porter.Swing(slot, 0));
            }
            Assert.That(turned, Is.InRange(370f, 402f));
            Assert.That(widest, Is.InRange(0.35f, 0.451f), "Flung out, but the ropes are no longer than that.");
            Step(slot, 90, 2.6f);
            Assert.AreEqual(SpecialLayout.PoleYaw, Mathf.DeltaAngle(_animator.Yaw(slot), _animator.Yaw(slot) + _animator.PoleYaw(slot)), 0.5f);
        }

        [Test]
        public void EachBasketSpillsWhatIsInItAndTheRestFallsWithThePole()
        {
            int slot = Add(SpecialKind.Porter, Vector3.zero);
            Step(slot, 30, 2.6f);
            Assert.AreEqual(1, _props.Porter.Count);
            Special(slot).PartHealth = 0;
            _props.BreakBasket(slot, 0, Vector3.forward);
            Assert.AreEqual(6, _props.Goods.Count);
            Assert.AreEqual(1, _props.Porter.Count, "The pole stays on the shoulder.");
            Step(slot, 30, 2.6f);
            Special(slot).OtherPartHealth = 0;
            Enter(slot, SpecialPhase.Broken);
            _props.BreakBasket(slot, 1, Vector3.back);
            Step(slot, 10, 2.6f);
            Assert.AreEqual(0, _props.Porter.Count);
            Assert.AreEqual(6 + 4 + 3, _props.Goods.Count);
            for (int i = 0; i < 40; i++) _props.Goods.Throw(Good.Tomato, Vector3.up, Quaternion.identity, Vector3.up, 90f);
            Assert.AreEqual(LooseGoods.Capacity, _props.Goods.Count);
            Step(slot, Mathf.CeilToInt(LooseGoods.Seconds / Frame) + 2);
            Assert.AreEqual(0, _props.Goods.Count);
        }

        [Test]
        public void WhoeverDiesUnderHisLoadDropsAllOfIt()
        {
            int slot = Add(SpecialKind.Porter, Vector3.zero);
            Step(slot, 30, 2.6f);
            _props.DropLoad(slot, Vector3.forward);
            _animator.Kill(slot, Vector3.forward, 4f, false);
            _horde.Remove(slot);
            Step(slot, 5);
            Assert.AreEqual(0, _props.Porter.Count);
            Assert.AreEqual(6 + 4 + 3, _props.Goods.Count, "What was in the two baskets, both of them empty, and the pole.");
        }

        [Test]
        public void TheChargeGrowsAndNothingAboutItIsAFlash([Values] bool calm)
        {
            int slot = Add(SpecialKind.Cable, Vector3.zero);
            Step(slot, 60, 3.6f, calm);
            var light = new List<float>();
            Light lamp = _scene.GetComponentsInChildren<Light>(true).Single(l => l.name == "Cable Light");
            void Note() => light.Add(lamp.enabled ? lamp.intensity : 0f);
            Vector3 quiet = _animator.Lamps(slot);
            int walking = _props.Arcs.Points;
            for (int round = 0; round < 3; round++)
            {
                Enter(slot, SpecialPhase.Windup, 1.2f);
                Step(slot, 70, 0f, calm, Note);
                Assert.Greater(_animator.Lamps(slot).y, quiet.y * 1.8f, "The copper glows.");
                Assert.Greater(_props.Arcs.Points, walking * 3);
                Enter(slot, SpecialPhase.Active);
                for (int link = 0; link < 6; link++)
                    _props.Strike(_animator, new GameplayEvent { Type = GameplayEventType.ShockArc, TargetId = slot, Position = new Vector3(link, 1f, 1f), Direction = Vector3.right, Param = (byte)link });
                Step(slot, 1, 0f, calm, Note);
                Assert.AreEqual(6, _props.Cable.Count);
                Step(slot, 100, 0f, calm, Note);
                Assert.AreEqual(0, _props.Cable.Count);
            }
            // A flash: up and down again by more than a tenth of the brightest.
            float step = light.Max() * 0.1f, low = light[0], high = light[0];
            var turns = new List<int>();
            bool rises = false;
            for (int i = 1; i < light.Count; i++)
            {
                (low, high) = (Mathf.Min(low, light[i]), Mathf.Max(high, light[i]));
                if (rises ? high - light[i] <= step : light[i] - low <= step) continue;
                rises = !rises;
                turns.Add(i);
                low = high = light[i];
            }
            foreach (int turn in turns) Assert.LessOrEqual(turns.Count(t => t >= turn && t < turn + 60), 4, "Two flashes in one second.");
        }

        [Test]
        public void StreetLampsSinkLessThanThreeTimesASecondAndNotAtAllWhenCalm()
        {
            for (int start = 0; start < 20; start++)
            {
                int falls = 0;
                for (int i = 0; i < 60; i++)
                    if (NervousLamps.Power(start * 0.31f + (i + 1) * Frame, false) < NervousLamps.Power(start * 0.31f + i * Frame, false) - 0.1f) falls++;
                Assert.LessOrEqual(falls, 2);
            }
            Assert.AreEqual(NervousLamps.Power(1f, true), NervousLamps.Power(1.37f, true));
        }

        [Test]
        public void TheRingOfTheDyingOneReachesAsFarAsTheMatchDoes()
        {
            int slot = Add(SpecialKind.Cable, Vector3.zero);
            Step(slot, 10);
            Enter(slot, SpecialPhase.Dying, _m.Config.Specials.dyingSeconds);
            float reach = 0f;
            var points = new List<Vector3>();
            SpecialDraw.Recorder = (mesh, material, at) =>
            {
                if (material != _art.Arc) return;
                // The buffer is longer than what is drawn of it.
                mesh.GetVertices(points);
                foreach (int index in mesh.GetIndices(0)) reach = Mathf.Max(reach, new Vector2(points[index].x, points[index].z).magnitude);
            };
            try { Step(slot, 5); }
            finally { SpecialDraw.Recorder = null; }
            // The line lies at that distance, and its glow ends a quarter of a metre further out.
            Assert.AreEqual(_m.Config.Specials.shockBurstRadius, reach, 0.3f);
        }

        [Test]
        public void TheDecoyKnowsTheModesOfTheCard()
        {
            Type mode = typeof(IMatchView).Assembly.GetType("GameZombie.Sim.HornMode");
            if (mode == null) Assert.Ignore("The card is not in this tree yet.");
            CollectionAssert.AreEqual(Enum.GetNames(mode), Enum.GetNames(typeof(DecoyMode)));
        }

        [Test]
        public void TheDecoyStandsOnItsWheelsAndIsOnlyLitWhileItCanBeUsed()
        {
            Assert.AreEqual(BossArt.CartLods, _art.Decoy.Length);
            foreach (Mesh mesh in _art.Decoy)
            {
                Assert.AreEqual(0f, mesh.bounds.min.y, 0.03f, mesh.name);
                Assert.That(mesh.bounds.max.y, Is.InRange(0.8f, 1.1f), mesh.name);
                Assert.AreEqual(0f, mesh.bounds.center.x, 0.05f, mesh.name);
            }
            int slot = _m.Spawn(new Vector3(30f, 0f, 30f));
            foreach (DecoyMode mode in Enum.GetValues(typeof(DecoyMode)))
            {
                _props.ShowDecoy(new Vector3(500f, 0f, 500f), mode);
                Step(slot, 3);
                Assert.AreEqual(mode == DecoyMode.Ready || mode == DecoyMode.Playing, _props.Decoy.IsLit, mode.ToString());
            }
        }

        [Test]
        public void BothAtTheirWorstAllocateNothing()
        {
            int cable = Add(SpecialKind.Cable, new Vector3(-2f, 0f, 4f)), porter = Add(SpecialKind.Porter, new Vector3(2f, 0f, 4f));
            _props.ShowDecoy(new Vector3(500f, 0f, 500f), DecoyMode.Playing);
            void Fight(int rounds)
            {
                for (int round = 0; round < rounds; round++)
                {
                    Enter(cable, SpecialPhase.Windup, 1.2f);
                    Enter(porter, SpecialPhase.Windup, 0.7f);
                    Step(cable, 60);
                    Enter(cable, SpecialPhase.Active);
                    Enter(porter, SpecialPhase.Active);
                    _props.Strike(_animator, new GameplayEvent { Type = GameplayEventType.ShockArc, TargetId = cable, Direction = Vector3.forward });
                    _props.KnockBasket(porter, 1, Vector3.right);
                    Step(cable, 60);
                }
            }
            Fight(1);
            _props.BreakBasket(porter, 0, Vector3.forward);
            Special(porter).PartHealth = 0;
            Fight(1);
            long before = GC.GetAllocatedBytesForCurrentThread();
            var clock = System.Diagnostics.Stopwatch.StartNew();
            Fight(3);
            double each = clock.Elapsed.TotalMilliseconds / 360;
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            Debug.Log($"Cable thief, porter and decoy: {each:0.000} ms a frame for 150 bodies and all props, {allocated} bytes in 360 frames");
            Assert.AreEqual(0, allocated);
            Assert.IsFalse(_scene.GetComponentsInChildren<Light>(true).Any(light => light.shadows != LightShadows.None));
        }
    }
}
