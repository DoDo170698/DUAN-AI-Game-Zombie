using System.Collections.Generic;
using System.IO;
using System.Linq;
using GameZombie.Client;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace GameZombie.Tests
{
    /// <summary>The bodies of the survivors hold their guns, stand on the ground and stay in budget.</summary>
    public sealed class TeammateBodyTests
    {
        private const float Step = 1f / 60f;
        private readonly MatchConfig _config = new MatchConfig();
        private SurvivorBody _body;

        public static IEnumerable<string> Bodies() =>
            Directory.GetFiles("Assets/GameZombie/Prefabs", "PF_Body_*.prefab").Select(path => Path.GetFileNameWithoutExtension(path));

        [TearDown]
        public void Destroy()
        {
            if (_body != null) Object.DestroyImmediate(_body.gameObject);
        }

        private void Create(string prefab) =>
            _body = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/GameZombie/Prefabs/" + prefab + ".prefab")).GetComponent<SurvivorBody>();

        private static SurvivorState Standing(WeaponId weapon) => new SurvivorState
        {
            Grounded = true, Aiming = true, AdsProgress = 1f, Active = weapon == WeaponId.Pistol ? WeaponSlot.Pistol : WeaponSlot.Primary,
            Primary = new WeaponState { Id = weapon == WeaponId.Pistol ? WeaponId.Rifle : weapon, Magazine = 5 },
            Pistol = new WeaponState { Id = WeaponId.Pistol, Magazine = 5 }
        };

        private void Run(SurvivorState s, float seconds)
        {
            for (float t = 0f; t < seconds; t += Step) _body.Animate(s, _config, s.Position, Step);
        }

        [Test]
        public void BodyHasFourLevelsAndNoCollider([ValueSource(nameof(Bodies))] string prefab)
        {
            Create(prefab);
            LOD[] lods = _body.GetComponent<LODGroup>().GetLODs();
            Assert.That(lods.Length, Is.EqualTo(4));
            Assert.That(_body.GetComponentsInChildren<Collider>(true), Is.Empty);
            int[] budgets = { 25000, 10000, 4000, 4000 };
            for (int i = 0; i < 4; i++)
                Assert.That(((SkinnedMeshRenderer)lods[i].renderers[0]).sharedMesh.triangles.Length / 3, Is.LessThanOrEqualTo(budgets[i]), "LOD" + i);
        }

        [Test]
        public void AimedGunPointsWhereTheSurvivorLooks([ValueSource(nameof(Bodies))] string prefab,
            [Values(WeaponId.Pistol, WeaponId.Rifle, WeaponId.Shotgun, WeaponId.Smg)] WeaponId weapon, [Values(-40f, 0f, 35f)] float pitch)
        {
            Create(prefab);
            SurvivorState s = Standing(weapon);
            s.Position = new Vector3(3f, 1f, -2f);
            s.Yaw = 70f;
            s.Pitch = pitch;
            Run(s, 1f);
            Assert.That(Vector3.Angle(_body.Muzzle.forward, Quaternion.Euler(pitch, 70f, 0f) * Vector3.forward), Is.LessThan(2f));
            foreach (string side in new[] { "R", "L" })
            {
                Transform grip = _body.Muzzle.parent.GetComponentsInChildren<Transform>().First(t => t.name == "Hand_" + side);
                Vector3 hand = _body.Joint(side == "R" ? BodyJoint.RightHand : BodyJoint.LeftHand).position;
                // The left hand may hold a long gun a little further back than its model does.
                Assert.That(Vector3.Distance(hand, grip.position), Is.LessThan(side == "R" ? 0.02f : 0.12f), side + " hand");
            }
        }

        [Test]
        public void BladeCutsToTheFrontAndTheOtherHandHangs([ValueSource(nameof(Bodies))] string prefab)
        {
            Create(prefab);
            SurvivorState s = Standing(WeaponId.Machete);
            s.Aiming = false;
            s.AdsProgress = 0f;
            Run(s, 1f);
            Transform right = _body.Joint(BodyJoint.RightHand), left = _body.Joint(BodyJoint.LeftHand), grip = _body.Muzzle.parent.GetComponentsInChildren<Transform>().First(t => t.name == "Hand_R");
            Assert.That(left.position.y, Is.LessThan(_body.Joint(BodyJoint.LeftLowerArm).position.y), "The free arm hangs.");
            for (int blow = 0; blow < 2; blow++)
            {
                _body.OnGameplayEvent(new GameplayEvent { Type = GameplayEventType.ShotFired, Param = (byte)WeaponId.Machete }, 0);
                float ahead = 180f;
                for (float t = 0f; t < 0.6f; t += Step)
                {
                    Run(s, Step * 0.5f);
                    Assert.That(Vector3.Distance(right.position, grip.position), Is.LessThan(0.03f), "The hand lets go of the blade.");
                    if (t < 0.085f) ahead = Mathf.Min(ahead, Vector3.Angle(Vector3.ProjectOnPlane(_body.Muzzle.forward, Vector3.up), Vector3.forward));
                }
                Assert.That(ahead, Is.LessThan(12f), "Blow " + blow + " does not reach the zombies in front in time.");
            }
        }

        [Test]
        public void FeetStandOnTheGround([ValueSource(nameof(Bodies))] string prefab, [Values(0f, 1.5f)] float speed, [Values] bool crouching)
        {
            Create(prefab);
            SurvivorState s = Standing(WeaponId.Rifle);
            s.Position = Vector3.up * 2f;
            s.Velocity = Vector3.forward * speed;
            s.Crouching = crouching;
            for (int i = 0; i < 20; i++)
            {
                Run(s, 0.1f);
                float toes = Mathf.Min(_body.Joint(BodyJoint.LeftToes).position.y, _body.Joint(BodyJoint.RightToes).position.y);
                Assert.That(toes - 2f, Is.InRange(-0.02f, 0.08f));
            }
        }

        [Test]
        public void ThrownByABlowHeTipsOverLeavesTheGroundAndStandsAgain([ValueSource(nameof(Bodies))] string prefab, [Values(0f, 90f, 180f)] float way)
        {
            Create(prefab);
            SurvivorState s = Standing(WeaponId.Rifle);
            Run(s, 1f);
            Vector3 flight = Quaternion.Euler(0f, way, 0f) * Vector3.forward, rest = _body.Joint(BodyJoint.Head).position, last = rest;
            _body.OnGameplayEvent(new GameplayEvent { Type = GameplayEventType.SurvivorThrown, Direction = flight, Value = 3f }, 0);
            float farthest = 0f, highest = 0f, lowest = 1f;
            for (float t = Step; t < 2f; t += Step)
            {
                Run(s, Step * 0.5f);
                Vector3 head = _body.Joint(BodyJoint.Head).position;
                float toes = Mathf.Min(_body.Joint(BodyJoint.LeftToes).position.y, _body.Joint(BodyJoint.RightToes).position.y);
                if (t < 0.3f) farthest = Mathf.Max(farthest, Vector3.Dot(head - rest, flight));
                if (t < 0.3f) highest = Mathf.Max(highest, toes);
                lowest = Mathf.Min(lowest, toes);
                Assert.That(Vector3.Distance(head, last), Is.LessThan(0.15f), "The head jumps at " + t + " s.");
                last = head;
            }
            Assert.That(farthest, Is.GreaterThan(0.3f));
            Assert.That(highest, Is.GreaterThan(0.1f), "His toes drag along the ground.");
            Assert.That(lowest, Is.GreaterThan(-0.02f));
            Assert.That(Vector3.Distance(last, rest), Is.LessThan(0.06f));
        }

        [Test]
        public void AShockAndAHitLetNoHeadJump([ValueSource(nameof(Bodies))] string prefab, [Values] bool shock)
        {
            Create(prefab);
            SurvivorState s = Standing(WeaponId.Rifle);
            Run(s, 1f);
            Vector3 rest = _body.Joint(BodyJoint.Head).position, last = rest;
            _body.OnGameplayEvent(new GameplayEvent { Type = GameplayEventType.SurvivorDamaged, Amount = 15 }, 0);
            if (shock) _body.OnGameplayEvent(new GameplayEvent { Type = GameplayEventType.ShockArc, Amount = 15 }, 0);
            float farthest = 0f;
            for (float t = Step; t < 1f; t += Step)
            {
                Run(s, Step * 0.5f);
                Vector3 head = _body.Joint(BodyJoint.Head).position;
                Assert.That(Vector3.Distance(head, last), Is.LessThan(0.08f), "The head jumps at " + t + " s.");
                farthest = Mathf.Max(farthest, Vector3.Distance(head, rest));
                last = head;
            }
            Assert.That(farthest, Is.GreaterThan(0.08f));
            Assert.That(Vector3.Distance(last, rest), Is.LessThan(0.04f));
        }

        [Test]
        public void DownedSurvivorLiesAndStillAims()
        {
            Create(Bodies().First());
            SurvivorState s = Standing(WeaponId.Pistol);
            s.Life = LifeState.Downed;
            Run(s, 4f);
            Assert.That(_body.Joint(BodyJoint.Head).position.y, Is.LessThan(0.9f));
            Assert.That(Vector3.Angle(_body.Muzzle.forward, Vector3.forward), Is.LessThan(2f));
            s.Life = LifeState.Dead;
            Run(s, 3f);
            Assert.That(_body.Joint(BodyJoint.Head).position.y, Is.LessThan(0.35f));
            s.Life = LifeState.Healthy;
            Run(s, 2f);
            Assert.That(_body.Joint(BodyJoint.Head).position.y, Is.GreaterThan(1.2f));
        }

        /// <summary>C11: on the ground with a long gun both hands stay on it, and the barrel passes the knee.</summary>
        [Test]
        public void DownedWithALongGunHoldsItWithBothHands([ValueSource(nameof(Bodies))] string prefab,
            [Values(WeaponId.Rifle, WeaponId.Shotgun, WeaponId.Smg)] WeaponId weapon, [Values(-30f, 0f)] float pitch)
        {
            Create(prefab);
            SurvivorState s = Standing(weapon);
            s.Pitch = pitch;
            s.Life = LifeState.Downed;
            Run(s, 4f);
            Assert.That(_body.Joint(BodyJoint.Head).position.y, Is.LessThan(0.9f));
            Assert.That(Vector3.Angle(_body.Muzzle.forward, Quaternion.Euler(pitch, 0f, 0f) * Vector3.forward), Is.LessThan(2f));
            foreach (string side in new[] { "R", "L" })
            {
                Transform grip = _body.Muzzle.parent.GetComponentsInChildren<Transform>().First(t => t.name == "Hand_" + side);
                Vector3 hand = _body.Joint(side == "R" ? BodyJoint.RightHand : BodyJoint.LeftHand).position;
                Assert.That(Vector3.Distance(hand, grip.position), Is.LessThan(side == "R" ? 0.03f : 0.15f), side + " hand");
            }
            foreach (BodyJoint knee in new[] { BodyJoint.LeftLowerLeg, BodyJoint.RightLowerLeg })
            {
                Vector3 from = _body.Muzzle.position, along = _body.Muzzle.forward, to = _body.Joint(knee).position - from;
                Assert.That((to - along * Vector3.Dot(to, along)).magnitude, Is.GreaterThan(0.09f), knee + " is in the way");
            }
        }
    }
}
