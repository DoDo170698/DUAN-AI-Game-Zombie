using System.IO;
using GameZombie.Client;
using GameZombie.Editor;
using GameZombie.Host;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace GameZombie.Tests
{
    /// <summary>
    /// What the player looks at for the whole match: at the hip the gun leaves the middle of the picture free, aimed the
    /// front post stands on the middle and is seen through the rear notch, and a shot does not take the target away.
    /// </summary>
    public sealed class ViewModelAimTests
    {
        // Real metres; the near plane of the camera cuts at 0.03 / 0.35.
        private const float NearPlane = 0.0858f, LooseSkin = 0.12f;

        private readonly ViewModelMeasure _measure = new ViewModelMeasure();
        private MatchConfig _config;
        private GameFeelConfig _feel;
        private Transform _view;
        private ViewModelRig _rig;

        [OneTimeSetUp]
        public void LoadConfig()
        {
            _config = AssetDatabase.LoadAssetAtPath<MatchConfigAsset>("Assets/GameZombie/Config/CFG_Match.asset").CreateMatchConfig();
            _feel = AssetDatabase.LoadAssetAtPath<GameFeelConfigAsset>("Assets/GameZombie/Config/CFG_GameFeel.asset").Values;
        }

        [TearDown]
        public void Clear()
        {
            if (_view != null) Object.DestroyImmediate(_view.gameObject);
        }

        private void Take(WeaponId weapon)
        {
            // Boxes stand in for a weapon whose files are not in the project; nobody has to like the look of those.
            Assume.That(File.Exists("Assets/GameZombie/Art/Weapons/Weapon_" + weapon + "/MS_Weapon_" + weapon + ".fbx"));
            _view = new GameObject("View").transform;
            _rig = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/GameZombie/Prefabs/PF_ViewModel_" + weapon + ".prefab"), _view).GetComponent<ViewModelRig>();
        }

        private static readonly WeaponId[] Guns = { WeaponId.Pistol, WeaponId.Rifle, WeaponId.Shotgun, WeaponId.Smg };

        [Test]
        public void AimedFrontSightStandsOnTheMiddle([ValueSource(nameof(Guns))] WeaponId weapon)
        {
            Take(weapon);
            ViewModelReport seen = _measure.Measure(_rig, ViewModelMeasure.AimPose(_rig), _view, _feel.adsFieldOfView, 1f);
            string numbers = JsonUtility.ToJson(seen);
            Assert.That(Mathf.Abs(seen.tipRight), Is.LessThanOrEqualTo(4f), numbers);
            Assert.That(Mathf.Abs(seen.tipDown), Is.LessThanOrEqualTo(4f), numbers);
            Assert.That(seen.tipVisible, "Nothing of the gun may stand in front of the front sight. " + numbers);
            Assert.That(seen.circleHands, Is.Zero, "Hands in the middle of the picture. " + numbers);
            Assert.That(seen.circleUpperHalf, Is.LessThan(6f), "Something hides the target above the sights. " + numbers);
            Assert.That(seen.leftArm, Is.GreaterThanOrEqualTo(62f), numbers);
            Assert.That(seen.nearest, Is.GreaterThan(NearPlane), "The near plane cuts into the model. " + numbers);
            if (weapon != WeaponId.Pistol)
            {
                Assert.That(seen.rightArm, Is.GreaterThanOrEqualTo(90f), "The trigger hand fills the picture below the target. " + numbers);
                return;
            }
            // The elbows point outwards, so the sleeves reach further to the sides than the hands do.
            Assert.That(seen.handsWide, Is.LessThanOrEqualTo(60f), "Two arms on a pistol are easily too large. " + numbers);
            Assert.That(seen.rightArm, Is.GreaterThanOrEqualTo(58f), numbers);
        }

        [Test]
        public void AimedMuzzleFlashStaysBelowTheTarget([ValueSource(nameof(Guns))] WeaponId weapon)
        {
            Take(weapon);
            var eye = new GameObject("Eye").AddComponent<Camera>();
            try
            {
                eye.fieldOfView = _feel.adsFieldOfView;
                WeaponViewModel.Draw(_rig, ViewModelMeasure.AimPose(_rig), _view, _rig.Magnification(eye.fieldOfView, 1f));
                (Vector3 place, float width) = CombatVfx.OwnFlash(eye, weapon, _rig.Muzzle.position, 1f);
                float height = 2f * place.z * Mathf.Tan(eye.fieldOfView * 0.5f * Mathf.Deg2Rad);
                Assert.That(-place.y / height, Is.GreaterThan(0.06f), "The flames start inside the circle of 3 degrees around the target.");
                Assert.That(width / height, Is.LessThan(0.45f));
            }
            finally
            {
                Object.DestroyImmediate(eye.gameObject);
            }
        }

        [Test]
        public void GunAtTheHipLeavesTheMiddleFree([ValueSource(nameof(Guns))] WeaponId weapon)
        {
            Take(weapon);
            ViewModelReport seen = _measure.Measure(_rig, ViewModelMeasure.HipPose(_rig), _view, _config.Survivor.baseFieldOfView, 0f);
            string numbers = JsonUtility.ToJson(seen);
            Assert.That(seen.area, Is.LessThanOrEqualTo(24f), numbers);
            Assert.That(seen.middleBox, Is.LessThan(0.1f), numbers);
            Assert.That(seen.body, Is.GreaterThanOrEqualTo(53f), numbers);
            Assert.That(seen.leftArm, Is.LessThan(100f), "The left hand belongs in the picture. " + numbers);
            Assert.That(seen.nearest, Is.GreaterThan(NearPlane), numbers);
        }

        [Test]
        public void ShotGivesTheTargetBackAtOnce([ValueSource(nameof(Guns))] WeaponId weapon)
        {
            Take(weapon);
            float hidden = _measure.HiddenSeconds(_rig, _config.Weapons[(int)weapon], _feel, _view, out float most);
            Assert.That(hidden, Is.LessThanOrEqualTo(0.15f), "Covered for that long, at most by " + most + " %.");
        }

        [Test]
        public void SkinStaysOnTheBonesThroughTheReload([ValueSource(nameof(Guns))] WeaponId weapon)
        {
            Take(weapon);
            WeaponConfig stats = _config.Weapons[(int)weapon];
            for (float t = 0.05f; t < 1f; t += 0.1f)
            {
                ViewModelPose pose = ViewModelMeasure.ReloadPose(_rig, stats, t);
                ViewModelReport seen = _measure.Measure(_rig, pose, _view, _config.Survivor.baseFieldOfView, 0f);
                Assert.That(seen.stretch, Is.LessThan(LooseSkin), "t = " + t);
                Assert.That(seen.nearest, Is.GreaterThan(NearPlane), "The near plane cuts into the model at t = " + t);
            }
        }

        [Test]
        public void RaisedBladeLeavesTheMiddleFreeAndShowsOneHand()
        {
            Take(WeaponId.Machete);
            foreach (bool running in new[] { false, true })
            {
                ViewModelPose pose = ViewModelMeasure.HipPose(_rig);
                if (running)
                {
                    pose.Position += _rig.RunShift;
                    pose.Rotation *= _rig.RunTurn;
                }
                ViewModelReport seen = _measure.Measure(_rig, pose, _view, _config.Survivor.baseFieldOfView, 0f);
                string numbers = (running ? "Running. " : "Standing. ") + JsonUtility.ToJson(seen);
                Assert.That(seen.middleBox, Is.LessThan(0.1f), numbers);
                Assert.That(seen.area, Is.InRange(2f, 16f), numbers);
                Assert.That(seen.rightArm, Is.LessThan(100f), "Nobody holds the blade. " + numbers);
                Assert.That(seen.leftArm, Is.EqualTo(100f), "The left arm has nothing to do here. " + numbers);
                Assert.That(seen.nearest, Is.GreaterThan(NearPlane), numbers);
            }
        }

        [Test]
        public void HitZombiesDoNotFlashForLong() => Assert.That(_feel.hitFlashSeconds, Is.LessThanOrEqualTo(0.06f));
    }
}
