using System;
using System.Collections.Generic;
using GameZombie.Client;
using GameZombie.Host;
using GameZombie.Sim;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace GameZombie.Editor
{
    /// <summary>
    /// First-person guns: moving parts, sockets, and arms whose fingers are closed onto the gun until they touch it. A gun
    /// whose files are not in the project yet is built from boxes and gets the same hands.
    /// </summary>
    public static class WeaponArtBuilder
    {
        /// <summary>Middle of the top edge of the rear notch and tip of the front post, from tools/blender/_sights.py.</summary>
        internal const string RearSight = "Socket_Sight", FrontSight = "Socket_Front";
        private const string Arms = WeaponAssetImport.Weapons + "/Arms_FP/";
        private sealed class Spec
        {
            public string Name, Slide = "";
            public Hold Right, Left, Magazine;
            /// <summary>Ways the bones of the thumbs point in; without them a thumb folds across the palm.</summary>
            public Vector3[] RightThumb, LeftThumb;
            /// <summary>The hands of the bodies seen from outside, whose palms and thumbs are built differently.</summary>
            public Hold BodyRight, BodyLeft;
            public Vector3 BodyIndexCurl;
            /// <summary>OneHanded: a blade. No sights, no magazine, no left hand.</summary>
            public bool LeftOnSlide, LeftOverRight, ShellByShell, SlideLocksOpen, PumpAction, OneHanded;
            /// <summary>SightDistance: from the eye to the rear sight of an aimed gun. The nearer, the sooner stock and trigger hand, which
            /// lie below the line of sight, fall out of the picture; the near plane sets the limit (ViewModelAimTests).</summary>
            public float SightDistance;
            public float SlideTravel, TriggerDegrees, HammerDegrees, KickScale, KickPitch, SteadyDegrees;
            public float HipFieldOfView, AimFieldOfView;
            public Vector3 Hip, HipEuler, ReloadShift, AimLeftShift, MagazineOut, IndexCurl;
            public Vector3 RunShift = new Vector3(-0.06f, -0.075f, -0.02f), RunTurn = new Vector3(-12f, -36f, 14f);
            public Vector3 LeftToElbow = new Vector3(-0.42f, -0.68f, -0.6f), RightToElbow = new Vector3(0.35f, -0.6f, -0.7f);
            public Action<Transform> Boxes;
            /// <summary>BoltReach: from the grip to the handle of the bolt. SlideFolds: the slide is a string. SingleShot: one round at a time.</summary>
            public Vector3 BoltReach;
            public bool SlideFolds, SingleShot;
        }

        /// <summary>
        /// A right hand behind the grip, web of the thumb on the middle: turned by some degrees from lying flat on the right
        /// side, fingers pointing down by some degrees.
        /// </summary>
        private static Hold Behind(float turned, float down, Vector3 point)
        {
            Vector3 knuckles = Quaternion.Euler(down, turned, 0f) * Vector3.forward;
            return new Hold(point, Quaternion.Euler(0f, turned, 0f) * Vector3.left, knuckles);
        }

        // Pictures and numbers of every pose: ViewModelPreview. In first person the gun is drawn with a narrower angle than the
        // world: hands and stock stay small in the corner, the barrel does not shrink away.
        private static Spec Describe(WeaponId weapon)
        {
            switch (weapon)
            {
                case WeaponId.Rifle:
                    return new Spec
                    {
                        Name = "Rifle", Slide = "Bolt", SlideTravel = 0.1f, TriggerDegrees = -15f, KickScale = 0.8f, KickPitch = 2.2f, SteadyDegrees = 1f,
                        SightDistance = 0.33f, HipFieldOfView = 44.8f, AimFieldOfView = 33.1f,
                        Hip = new Vector3(0.284f, -0.174f, 0.4f), HipEuler = new Vector3(0f, -4f, 4f), ReloadShift = new Vector3(-0.179f, 0.009f, -0.086f),
                        Right = Behind(20f, 8f, new Vector3(0.012f, -0.013f, -0.012f)), IndexCurl = new Vector3(38f, 58f, 30f),
                        RightThumb = new[] { new Vector3(-0.36f, 0.1f, 0.93f), new Vector3(0.05f, -0.2f, 1f), new Vector3(0.3f, -0.4f, 0.87f) },
                        Left = new Hold(new Vector3(-0.008f, 0.056f, 0.285f), new Vector3(0.42f, 0.9f, 0f), new Vector3(0.64f, -0.28f, 0.71f)),
                        BodyRight = new Hold(new Vector3(0.014f, -0.004f, -0.006f), new Vector3(-0.99f, 0f, -0.12f), new Vector3(-0.12f, -0.1f, 0.99f)),
                        BodyLeft = new Hold(new Vector3(-0.016f, 0.062f, 0.32f), new Vector3(0.7f, 0.72f, 0f), new Vector3(0.6f, -0.45f, 0.66f)),
                        BodyIndexCurl = new Vector3(22f, 40f, 24f),
                        Magazine = new Hold(new Vector3(-0.013f, -0.035f, 0.2f), Vector3.right, new Vector3(0f, 0.25f, 0.97f)),
                        MagazineOut = new Vector3(-0.1f, -0.42f, -0.08f), Boxes = RifleBoxes
                    };
                case WeaponId.Shotgun:
                    return new Spec
                    {
                        Name = "Shotgun", Slide = "Pump", SlideTravel = 0.1f, TriggerDegrees = -12f, KickScale = 1.7f, KickPitch = 6f, SteadyDegrees = 6f,
                        LeftOnSlide = true, ShellByShell = true, PumpAction = true,
                        SightDistance = 0.21f, HipFieldOfView = 43.4f, AimFieldOfView = 33.1f,
                        Hip = new Vector3(0.289f, -0.143f, 0.36f), HipEuler = new Vector3(-0.5f, -3f, 3f), ReloadShift = new Vector3(-0.179f, -0.007f, -0.064f),
                        AimLeftShift = new Vector3(0f, -0.024f, 0f),
                        Right = Behind(24f, 8f, new Vector3(0.011f, -0.026f, 0.002f)), IndexCurl = new Vector3(28f, 52f, 32f),
                        RightThumb = new[] { new Vector3(-0.18f, 0.3f, 0.93f), new Vector3(0.22f, 0.1f, 0.97f), new Vector3(0.38f, -0.1f, 0.92f) },
                        Left = new Hold(new Vector3(-0.002f, 0.002f, 0.4f), new Vector3(0.14f, 0.99f, 0f), new Vector3(0.3f, -0.2f, 0.93f)),
                        LeftThumb = new[] { new Vector3(0.1f, 0.45f, 0.88f), new Vector3(0.35f, 0.08f, 0.93f), new Vector3(0.35f, -0.05f, 0.93f) },
                        BodyRight = new Hold(new Vector3(0.016f, -0.014f, -0.012f), new Vector3(-0.99f, 0f, -0.12f), new Vector3(-0.12f, -0.26f, 0.96f)),
                        BodyLeft = new Hold(new Vector3(-0.016f, 0.016f, 0.43f), new Vector3(0.7f, 0.72f, 0f), new Vector3(0.6f, -0.45f, 0.66f)),
                        BodyIndexCurl = new Vector3(22f, 40f, 24f),
                        Magazine = new Hold(new Vector3(-0.006f, 0.004f, 0.18f), new Vector3(0.35f, 0.94f, 0f), new Vector3(0.6f, 0f, 0.8f)),
                        MagazineOut = new Vector3(-0.1f, -0.3f, -0.06f), Boxes = ShotgunBoxes
                    };
                case WeaponId.Smg:
                    return new Spec
                    {
                        Name = "Smg", Slide = "Bolt", SlideTravel = 0.075f, TriggerDegrees = -14f, KickScale = 0.6f, KickPitch = 1.6f, SteadyDegrees = 1f,
                        SightDistance = 0.18f, HipFieldOfView = 44f, AimFieldOfView = 33f, LeftToElbow = new Vector3(-0.3f, -0.78f, -0.55f), AimLeftShift = new Vector3(0f, -0.012f, 0f),
                        Hip = new Vector3(0.24f, -0.17f, 0.38f), HipEuler = new Vector3(0f, -4f, 4f), ReloadShift = new Vector3(-0.15f, 0.01f, -0.06f),
                        Right = Behind(20f, 8f, new Vector3(0.013f, -0.012f, -0.014f)), IndexCurl = new Vector3(30f, 42f, 24f),
                        RightThumb = new[] { new Vector3(-0.36f, 0.1f, 0.93f), new Vector3(0.05f, -0.2f, 1f), new Vector3(0.3f, -0.4f, 0.87f) },
                        Left = new Hold(new Vector3(-0.004f, 0.038f, 0.225f), new Vector3(0.22f, 0.975f, 0f), new Vector3(0.56f, -0.3f, 0.77f)),
                        BodyRight = new Hold(new Vector3(0.015f, -0.004f, -0.008f), new Vector3(-0.99f, 0f, -0.12f), new Vector3(-0.12f, -0.1f, 0.99f)),
                        BodyLeft = new Hold(new Vector3(-0.015f, 0.046f, 0.235f), new Vector3(0.7f, 0.72f, 0f), new Vector3(0.6f, -0.45f, 0.66f)),
                        BodyIndexCurl = new Vector3(22f, 40f, 24f),
                        Magazine = new Hold(new Vector3(-0.012f, -0.06f, 0.142f), Vector3.right, new Vector3(0f, 0.25f, 0.97f)),
                        MagazineOut = new Vector3(-0.08f, -0.4f, -0.04f), Boxes = SmgBoxes
                    };
                case WeaponId.Machete:
                    // Held like a hammer: palm to the left, knuckles above the edge. The tip points up, because a level blade
                    // would lie across the middle of the picture.
                    return new Spec
                    {
                        Name = "Machete", OneHanded = true, HipFieldOfView = 44f, AimFieldOfView = 44f,
                        Hip = new Vector3(0.22f, -0.2f, 0.42f), HipEuler = new Vector3(-55f, -20f, 12f),
                        // The hand starts at 86 % of the height, and each step moves it by another 4 %: lower, and the blade flies alone.
                        RunShift = new Vector3(0.02f, -0.012f, 0.01f), RunTurn = new Vector3(2f, 24f, -10f),
                        Right = new Hold(new Vector3(0.015f, 0.024f, -0.008f), Vector3.left, new Vector3(0f, -0.94f, 0.34f)), IndexCurl = new Vector3(36f, 48f, 50f),
                        RightThumb = new[] { new Vector3(-0.55f, -0.35f, 0.75f), new Vector3(-0.45f, -0.85f, 0.25f), new Vector3(-0.1f, -0.98f, -0.1f) },
                        BodyRight = new Hold(new Vector3(0.016f, 0.024f, -0.004f), Vector3.left, new Vector3(0f, -0.94f, 0.34f)), BodyIndexCurl = new Vector3(36f, 48f, 50f),
                        Boxes = MacheteBoxes
                    };
                case WeaponId.Pistol:
                    return new Spec
                    {
                        Name = "Pistol", Slide = "Slide", SlideTravel = 0.035f, TriggerDegrees = -12f, HammerDegrees = -40f, KickScale = 0.8f, KickPitch = 6f, SteadyDegrees = 1.5f,
                        SlideLocksOpen = true, LeftOverRight = true, LeftToElbow = new Vector3(-0.45f, -0.62f, -0.64f), RightToElbow = new Vector3(0.40f, -0.60f, -0.69f),
                        SightDistance = 0.54f, HipFieldOfView = 42.1f, AimFieldOfView = 31.1f,
                        Hip = new Vector3(0.096f, -0.135f, 0.35f), HipEuler = new Vector3(-1f, -4f, 2f), ReloadShift = new Vector3(-0.016f, 0.015f, 0.07f), RunShift = new Vector3(-0.04f, -0.03f, 0.06f),
                        Right = Behind(20f, 6f, new Vector3(0.012f, -0.016f, -0.016f)), IndexCurl = new Vector3(34f, 62f, 30f),
                        RightThumb = new[] { new Vector3(-0.42f, 0.12f, 0.9f), new Vector3(0f, -0.02f, 1f), new Vector3(0.12f, -0.15f, 1f) },
                        Left = new Hold(new Vector3(-0.02f, -0.048f, 0.022f), new Vector3(0.9f, 0.36f, -0.24f), new Vector3(0.34f, -0.3f, 0.9f)),
                        LeftThumb = new[] { new Vector3(-0.02f, 0.38f, 0.92f), new Vector3(0.04f, 0.05f, 1f), new Vector3(0.06f, -0.05f, 1f) },
                        BodyRight = new Hold(new Vector3(0.014f, -0.014f, -0.008f), new Vector3(-0.98f, 0f, -0.18f), new Vector3(-0.18f, -0.04f, 0.98f)),
                        BodyLeft = new Hold(new Vector3(-0.034f, -0.03f, 0.014f), new Vector3(0.95f, 0.1f, -0.3f), new Vector3(0.3f, -0.2f, 0.93f)),
                        BodyIndexCurl = new Vector3(20f, 38f, 26f),
                        Magazine = new Hold(new Vector3(-0.012f, -0.05f, -0.004f), new Vector3(0.9f, 0.4f, 0f), new Vector3(0f, 0.2f, 0.98f)),
                        MagazineOut = new Vector3(-0.06f, -0.3f, -0.08f), Boxes = PistolBoxes
                    };
                default: return DescribeLike(weapon);
            }
        }

        /// <summary>The later weapons are held like one of the first five, with what is different about them.</summary>
        private static Spec DescribeLike(WeaponId weapon)
        {
            Spec spec = Describe(weapon == WeaponId.Sniper || weapon == WeaponId.Crossbow ? WeaponId.Shotgun : weapon.Like());
            spec.Name = weapon.ToString();
            switch (weapon)
            {
                case WeaponId.Carbine:
                    (spec.SlideTravel, spec.KickScale, spec.KickPitch, spec.SightDistance) = (0.08f, 0.65f, 1.7f, 0.19f);
                    spec.Hip = new Vector3(0.276f, -0.198f, 0.4f);
                    spec.Left = new Hold(new Vector3(-0.008f, 0.072f, 0.29f), new Vector3(0.42f, 0.9f, 0f), new Vector3(0.64f, -0.28f, 0.71f));
                    spec.BodyLeft = new Hold(new Vector3(-0.016f, 0.078f, 0.31f), new Vector3(0.7f, 0.72f, 0f), new Vector3(0.6f, -0.45f, 0.66f));
                    spec.Magazine = new Hold(new Vector3(-0.013f, -0.02f, 0.165f), Vector3.right, new Vector3(0f, 0.25f, 0.97f));
                    break;
                case WeaponId.Lmg:
                    (spec.KickScale, spec.KickPitch) = (0.7f, 1.6f);
                    spec.Hip = new Vector3(0.29f, -0.176f, 0.41f);
                    spec.Magazine = new Hold(new Vector3(-0.06f, -0.02f, 0.157f), Vector3.right, new Vector3(0f, 0.25f, 0.97f));
                    spec.MagazineOut = new Vector3(-0.12f, -0.44f, -0.05f);
                    break;
                case WeaponId.Sniper:
                    (spec.Slide, spec.SlideTravel, spec.LeftOnSlide, spec.ShellByShell) = ("Bolt", 0.085f, false, false);
                    (spec.KickScale, spec.KickPitch, spec.SteadyDegrees, spec.SightDistance) = (1.5f, 5f, 5f, 0.2f);
                    spec.BoltReach = new Vector3(0.035f, 0.05f, 0.05f);
                    spec.AimLeftShift = Vector3.zero;
                    spec.Hip = new Vector3(0.284f, -0.152f, 0.37f);
                    Forward(spec, -0.008f);
                    spec.Left = new Hold(new Vector3(-0.006f, 0.002f, 0.32f), new Vector3(0.3f, 0.95f, 0f), new Vector3(0.5f, -0.25f, 0.83f));
                    spec.LeftThumb = null;
                    spec.BodyLeft = new Hold(new Vector3(-0.018f, 0.008f, 0.34f), new Vector3(0.7f, 0.72f, 0f), new Vector3(0.6f, -0.45f, 0.66f));
                    spec.Magazine = new Hold(new Vector3(-0.014f, -0.008f, 0.17f), new Vector3(0.7f, 0.7f, 0f), new Vector3(0.2f, 0.1f, 0.97f));
                    spec.MagazineOut = new Vector3(-0.08f, -0.32f, -0.06f);
                    break;
                case WeaponId.Launcher:
                    (spec.Slide, spec.LeftOnSlide, spec.ShellByShell, spec.PumpAction, spec.SingleShot) = ("", false, false, false, true);
                    (spec.KickScale, spec.KickPitch, spec.SightDistance) = (1.8f, 6.5f, 0.46f);
                    spec.AimLeftShift = Vector3.zero;
                    Forward(spec, -0.01f);
                    spec.Left = new Hold(new Vector3(-0.004f, 0.004f, 0.24f), new Vector3(0.2f, 0.98f, 0f), new Vector3(0.42f, -0.2f, 0.89f));
                    spec.LeftThumb = null;
                    spec.BodyLeft = new Hold(new Vector3(-0.018f, 0.012f, 0.26f), new Vector3(0.7f, 0.72f, 0f), new Vector3(0.6f, -0.45f, 0.66f));
                    spec.Magazine = new Hold(new Vector3(-0.022f, 0.045f, 0.185f), new Vector3(0.94f, 0.35f, 0f), new Vector3(0f, 0.2f, 0.98f));
                    spec.MagazineOut = new Vector3(-0.12f, -0.32f, -0.14f);
                    break;
                case WeaponId.Crossbow:
                    // Drawn, the string is a V behind the limbs; let go it lies flat between their ends.
                    (spec.Slide, spec.SlideTravel, spec.SlideFolds, spec.SlideLocksOpen) = ("Bolt", -0.147f, true, true);
                    (spec.LeftOnSlide, spec.ShellByShell, spec.PumpAction, spec.SingleShot) = (false, false, false, true);
                    (spec.KickScale, spec.KickPitch, spec.SteadyDegrees, spec.SightDistance) = (0.5f, 1.5f, 1.5f, 0.17f);
                    spec.AimLeftShift = Vector3.zero;
                    spec.Hip = new Vector3(0.262f, -0.17f, 0.36f);
                    Forward(spec, -0.008f);
                    spec.Left = new Hold(new Vector3(-0.004f, -0.006f, 0.21f), new Vector3(0.2f, 0.98f, 0f), new Vector3(0.42f, -0.2f, 0.89f));
                    spec.LeftThumb = null;
                    spec.BodyLeft = new Hold(new Vector3(-0.018f, 0.002f, 0.23f), new Vector3(0.7f, 0.72f, 0f), new Vector3(0.6f, -0.45f, 0.66f));
                    spec.Magazine = new Hold(new Vector3(-0.012f, 0.058f, 0.14f), new Vector3(0.94f, 0.35f, 0f), new Vector3(0f, 0.12f, 0.99f));
                    spec.MagazineOut = new Vector3(-0.1f, -0.3f, -0.12f);
                    break;
                case WeaponId.Sawed:
                    (spec.KickScale, spec.KickPitch) = (1.9f, 7f);
                    spec.Hip = new Vector3(0.27f, -0.146f, 0.35f);
                    break;
                case WeaponId.Axe: break;
                case WeaponId.Revolver:
                    (spec.Slide, spec.SlideTravel, spec.SlideLocksOpen) = ("", 0f, false);
                    (spec.KickScale, spec.KickPitch, spec.SteadyDegrees) = (1.3f, 10f, 4f);
                    spec.Magazine = new Hold(new Vector3(-0.022f, 0.056f, 0.04f), Vector3.right, new Vector3(0f, 0.3f, 0.95f));
                    spec.MagazineOut = new Vector3(-0.042f, -0.012f, 0f);
                    break;
                default: throw new ArgumentOutOfRangeException(nameof(weapon), weapon, "Nobody has described how this weapon is held.");
            }
            return spec;
        }

        /// <summary>The trigger sits a little further ahead, and the hand behind it with it.</summary>
        private static void Forward(Spec spec, float metres)
        {
            spec.Right.Point += Vector3.forward * metres;
            spec.BodyRight.Point += Vector3.forward * metres;
        }

        public static void BuildViewModel(WeaponId weapon, string path)
        {
            ViewModelRig rig = BuildGun(weapon, "PF_ViewModel_" + Describe(weapon).Name, lod: 0, FirstPersonArms);
            GameObject root = rig.gameObject;
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true)) child.gameObject.layer = GameLayers.ViewModel;
            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true)) renderer.shadowCastingMode = ShadowCastingMode.Off;
            PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
        }

        /// <summary>A gun at the origin with the given hands closed on it. The caller puts the hands back.</summary>
        internal static ViewModelRig BuildBodyGun(WeaponId weapon, HandPoser right, HandPoser left) =>
            BuildGun(weapon, Describe(weapon).Name, lod: 1, (rig, visual) => (right, left));

        internal static bool HasModel(WeaponId weapon) =>
            AssetDatabase.LoadAssetAtPath<GameObject>(WeaponAssetImport.Weapons + "/Weapon_" + weapon + "/MS_Weapon_" + weapon + ".fbx") != null;

        private static ViewModelRig BuildGun(WeaponId weapon, string name, int lod, Func<ViewModelRig, Transform, (HandPoser Right, HandPoser Left)> arms)
        {
            Spec spec = Describe(weapon);
            var root = new GameObject(name);
            Transform visual = Child(root.transform, "Visual");
            var rig = root.AddComponent<ViewModelRig>();
            string folder = WeaponAssetImport.Weapons + "/Weapon_" + spec.Name + "/";
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(folder + "MS_Weapon_" + spec.Name + ".fbx");
            Dictionary<string, Transform> parts = source != null ? FromModel(source, lod, SaveMaterial(folder, "Weapon_" + spec.Name), visual) : FromBoxes(spec, visual);

            // Sockets sit beside Visual, where the contract wants them (03-architecture.md section 3).
            rig._muzzle = Socket(root.transform, parts, WeaponViewModel.MuzzleSocket);
            rig._eject = Socket(root.transform, parts, WeaponViewModel.EjectSocket);
            Vector3 rear = Socket(root.transform, parts, RearSight).position, front = Socket(root.transform, parts, FrontSight).position;
            rig._slide = Find(parts, spec.Slide);
            rig._trigger = Find(parts, "Trigger");
            rig._hammer = Find(parts, "Hammer");
            rig._magazine = Find(parts, spec.ShellByShell ? "Shell" : "Magazine");
            if (spec.ShellByShell) rig._magazine.position = Socket(root.transform, parts, "Socket_Load").position;
            rig._slideTravel = spec.SlideTravel;
            rig._triggerDegrees = spec.TriggerDegrees;
            rig._hammerDegrees = spec.HammerDegrees;
            rig._hipPosition = spec.Hip;
            rig._hipEuler = spec.HipEuler;
            // The line from the rear notch over the tip of the front post becomes the line of sight.
            Quaternion aim = Quaternion.Inverse(Quaternion.LookRotation(front - rear));
            rig._aimPosition = spec.OneHanded ? spec.Hip : Vector3.forward * spec.SightDistance - aim * rear;
            rig._aimEuler = spec.OneHanded ? spec.HipEuler : aim.eulerAngles;
            rig._hipFieldOfView = spec.HipFieldOfView;
            rig._aimFieldOfView = spec.AimFieldOfView;
            rig._reloadShift = spec.ReloadShift;
            rig._runShift = spec.RunShift;
            rig._runTurn = spec.RunTurn;
            rig._aimLeftShift = spec.AimLeftShift;
            rig._steadyDegrees = spec.SteadyDegrees;
            rig._kickScale = spec.KickScale;
            rig._kickPitch = spec.KickPitch;
            rig._magazineOut = spec.MagazineOut;
            rig._shellByShell = spec.ShellByShell;
            rig._slideLocksOpen = spec.SlideLocksOpen;
            rig._pumpAction = spec.PumpAction;
            rig._oneHanded = spec.OneHanded;
            rig._boltReach = spec.BoltReach;
            rig._slideFolds = spec.SlideFolds;
            rig._singleShot = spec.SingleShot;

            (HandPoser right, HandPoser left) = arms(rig, visual);
            Hands(rig, spec, visual, parts, right, left);
            foreach (Collider collider in root.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(collider);
            return rig;
        }

        // ---------------------------------------------------------------------------------------------- gun

        private static Dictionary<string, Transform> FromModel(GameObject source, int lod, Material material, Transform visual)
        {
            var parts = new Dictionary<string, Transform>();
            foreach (Transform node in source.transform)
            {
                string suffix = "_LOD" + lod;
                if (node.name.Contains("_LOD") && !node.name.EndsWith(suffix)) continue;
                Transform part = Child(visual, node.name.Replace(suffix, ""));
                part.SetPositionAndRotation(node.position, node.rotation);
                parts[part.name] = part;
                if (!node.TryGetComponent(out MeshFilter filter)) continue;
                part.gameObject.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                part.gameObject.AddComponent<MeshRenderer>().sharedMaterial = material;
                part.gameObject.AddComponent<MeshCollider>().sharedMesh = filter.sharedMesh;
            }
            return parts;
        }

        private static Dictionary<string, Transform> FromBoxes(Spec spec, Transform visual)
        {
            spec.Boxes(visual);
            var parts = new Dictionary<string, Transform>();
            foreach (Transform part in visual) parts[part.name] = part;
            return parts;
        }

        private static Transform Find(Dictionary<string, Transform> parts, string name) => parts.TryGetValue(name, out Transform part) ? part : null;

        private static Transform Socket(Transform root, Dictionary<string, Transform> parts, string name)
        {
            Transform socket = Find(parts, name) ?? throw new InvalidOperationException(root.name + " has no " + name);
            socket.SetParent(root, true);
            return socket;
        }

        internal static Material SaveMaterial(string folder, string name)
        {
            string path = folder + "M_" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            // Like URP Lit, but what one holds before the eyes never burns out.
            var shader = BuildPaths.Load<Shader>("Assets/GameZombie/Art/Shaders/Weapons/GZ_HandheldLit.shader");
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = shader;
            var surface = BuildPaths.Load<Texture2D>(folder + "T_" + name + "_MOS.png");
            material.SetTexture("_BaseMap", BuildPaths.Load<Texture2D>(folder + "T_" + name + "_BC.png"));
            material.SetTexture("_BumpMap", BuildPaths.Load<Texture2D>(folder + "T_" + name + "_N.png"));
            // The Lit shader reads metal from R, occlusion from G and smoothness from A, just as this map is packed.
            material.SetTexture("_MetallicGlossMap", surface);
            material.SetTexture("_OcclusionMap", surface);
            material.SetFloat("_Smoothness", 1f);
            material.EnableKeyword("_NORMALMAP");
            material.EnableKeyword("_METALLICSPECGLOSSMAP");
            material.EnableKeyword("_OCCLUSIONMAP");
            EditorUtility.SetDirty(material);
            return material;
        }

        // -------------------------------------------------------------------------------------------- hands

        private static (HandPoser, HandPoser) FirstPersonArms(ViewModelRig rig, Transform visual)
        {
            var arms = (GameObject)Object.Instantiate(BuildPaths.Load<GameObject>(Arms + "MS_Arms_FP.fbx"), visual);
            arms.name = "Arms";
            var skin = arms.GetComponentInChildren<SkinnedMeshRenderer>();
            skin.sharedMaterial = SaveMaterial(Arms, "Arms_FP");
            skin.updateWhenOffscreen = true;
            skin.quality = SkinQuality.Bone4;
            rig._arms = arms.transform;
            Transform[] bones = arms.GetComponentsInChildren<Transform>();
            HandPoser Side(string side)
            {
                Transform Bone(string name) => Array.Find(bones, bone => bone.name.StartsWith(name + "." + side + "_"))
                    ?? throw new InvalidOperationException("The arms have no bone " + name + "." + side);
                string[] names = { "point", "middle", "ring", "pink", "thumb" };
                // At rest the fingers point ahead, the thumbs up, the palms at each other.
                return new HandPoser(Bone("arm"), Bone("elbow"), Bone("forearm"), Bone("hand"),
                    Array.ConvertAll(names, name => new[] { Bone(name + "1"), Bone(name + "2"), Bone(name + "3") }), skin,
                    Vector3.forward, side == "L" ? Vector3.right : Vector3.left, Array.Find(bones, bone => bone.name == "Socket_Weapon_" + side).position);
            }
            return (Side("R"), Side("L"));
        }

        private static void Hands(ViewModelRig rig, Spec spec, Transform visual, Dictionary<string, Transform> parts, HandPoser right, HandPoser left)
        {
            Vector3 rightRest = right.Hand.localPosition, leftRest = left.Hand.localPosition;
            bool own = rig._arms != null;
            Hold leftHold = own ? spec.Left : spec.BodyLeft;

            rig._right = Arm(right, spec.RightToElbow, new Vector3(0.2f, 0f, -1f));
            right.Relax(0.6f);
            rig._right.Open = right.Rotations();
            right.Place(own ? spec.Right : spec.BodyRight);
            right.Close(own ? spec.IndexCurl : spec.BodyIndexCurl, own ? spec.RightThumb : null);
            rig._right.Closed = right.Rotations();
            rig._right.Grip = Target("Hand_R", visual, right.Hand);

            rig._left = Arm(left, spec.LeftToElbow, new Vector3(-0.35f, -0.35f, -0.87f));
            left.Relax(0.6f);
            rig._left.Open = left.Rotations();
            if (spec.OneHanded)
            {
                // A body goes on moving its left arm itself. In first person nobody misses it: an arm without size is not drawn.
                rig._left.Closed = rig._left.OnMagazine = rig._left.Open;
                if (own) left.Upper.localScale = Vector3.zero;
                right.Hand.localPosition = rightRest;
                return;
            }
            GameObject fingers = own && spec.LeftOverRight ? right.Solid() : null;
            left.Place(leftHold);
            left.Close(null, own ? spec.LeftThumb : null);
            if (fingers != null) Object.DestroyImmediate(fingers);
            rig._left.Closed = left.Rotations();
            rig._left.Grip = Target("Hand_L", spec.LeftOnSlide ? parts[spec.Slide] : visual, left.Hand);
            left.Place(spec.Magazine);
            left.Close(null);
            rig._left.OnMagazine = left.Rotations();
            rig._magazineGrip = Target("Hand_L_Magazine", rig._magazine, left.Hand);
            left.Place(leftHold);
            Quaternion[] closed = rig._left.Closed;
            for (int i = 0; i < closed.Length; i++) rig._left.Fingers[i].localRotation = closed[i];

            // The reach at run time starts from the arm as it was modelled.
            right.Hand.localPosition = rightRest;
            left.Hand.localPosition = leftRest;
        }

        private static ViewModelRig.Arm Arm(HandPoser limb, Vector3 toElbow, Vector3 toShoulder)
        {
            Transform[] joints = limb.Joints();
            return new ViewModelRig.Arm { Upper = limb.Upper, Elbow = limb.Elbow, Forearm = limb.Forearm, Hand = limb.Hand, Fingers = joints, ToElbow = toElbow, ToShoulder = toShoulder };
        }

        private static Transform Target(string name, Transform parent, Transform hand)
        {
            Transform target = Child(parent, name);
            target.SetPositionAndRotation(hand.position, hand.rotation);
            return target;
        }

        // -------------------------------------------------------------------------------------- placeholders

        private static void RifleBoxes(Transform v)
        {
            Box(v, "Body", new Vector3(0f, 0.09f, 0.1f), new Vector3(0.04f, 0.07f, 0.36f), "M_Gun");
            Grips(v, 0.33f, 0.085f);
            Box(v, "Barrel", new Vector3(0f, 0.081f, 0.5f), new Vector3(0.016f, 0.016f, 0.26f), "M_Gun");
            Box(v, "Magazine", new Vector3(0f, -0.02f, 0.18f), new Vector3(0.026f, 0.17f, 0.07f), "M_Gun");
            Box(v, "Bolt", new Vector3(0.024f, 0.105f, 0.167f), new Vector3(0.02f, 0.01f, 0.012f), "M_Gun");
            Sockets(v, new Vector3(0f, 0.081f, 0.63f), new Vector3(0.022f, 0.107f, 0.167f), new Vector3(0f, 0.136f, 0.2f), new Vector3(0f, 0.13f, 0.58f));
        }

        private static void ShotgunBoxes(Transform v)
        {
            Box(v, "Body", new Vector3(0f, 0.045f, 0.13f), new Vector3(0.034f, 0.06f, 0.24f), "M_Gun");
            Box(v, "Grip", new Vector3(0f, 0.004f, -0.02f), new Vector3(0.032f, 0.055f, 0.07f), "M_Stock");
            Box(v, "Stock", new Vector3(0f, -0.02f, -0.18f), new Vector3(0.036f, 0.09f, 0.26f), "M_Stock");
            Box(v, "Barrel", new Vector3(0f, 0.059f, 0.5f), new Vector3(0.02f, 0.02f, 0.56f), "M_Gun");
            Box(v, "Tube", new Vector3(0f, 0.031f, 0.42f), new Vector3(0.024f, 0.024f, 0.36f), "M_Gun");
            Box(v, "Pump", new Vector3(0f, 0.031f, 0.45f), new Vector3(0.04f, 0.04f, 0.17f), "M_Stock");
            Box(v, "Shell", new Vector3(0f, 0.016f, 0.198f), new Vector3(0.019f, 0.019f, 0.06f), "M_LampClosed");
            Box(v, "Bead", new Vector3(0f, 0.073f, 0.77f), new Vector3(0.004f, 0.008f, 0.004f), "M_Stock");
            Sockets(v, new Vector3(0f, 0.059f, 0.78f), new Vector3(0.016f, 0.058f, 0.225f), new Vector3(0f, 0.078f, 0.084f), new Vector3(0f, 0.077f, 0.77f));
            Empty(v, "Socket_Load", new Vector3(0f, 0.016f, 0.198f), Vector3.forward);
        }

        private static void PistolBoxes(Transform v)
        {
            Box(v, "Body", new Vector3(0f, 0.035f, 0.06f), new Vector3(0.024f, 0.02f, 0.13f), "M_Gun");
            Transform grip = Box(v, "Grip", new Vector3(0f, -0.012f, -0.006f), new Vector3(0.028f, 0.095f, 0.046f), "M_Stock");
            grip.localRotation = Quaternion.Euler(14f, 0f, 0f);
            Box(v, "Slide", new Vector3(0f, 0.058f, 0.07f), new Vector3(0.026f, 0.028f, 0.19f), "M_Gun");
            Transform magazine = Box(v, "Magazine", new Vector3(0f, -0.02f, -0.007f), new Vector3(0.02f, 0.1f, 0.034f), "M_Gun");
            magazine.localRotation = Quaternion.Euler(14f, 0f, 0f);
            Box(v, "Guard", new Vector3(0f, 0.012f, 0.05f), new Vector3(0.008f, 0.004f, 0.05f), "M_Gun");
            Box(v, "Front Sight", new Vector3(0f, 0.075f, 0.158f), new Vector3(0.004f, 0.006f, 0.006f), "M_Stock");
            Sockets(v, new Vector3(0f, 0.058f, 0.17f), new Vector3(0.014f, 0.067f, 0.064f), new Vector3(0f, 0.078f, 0f), new Vector3(0f, 0.078f, 0.158f));
        }

        private static void SmgBoxes(Transform v)
        {
            Box(v, "Body", new Vector3(0f, 0.07f, 0.03f), new Vector3(0.036f, 0.056f, 0.3f), "M_Gun");
            Grips(v, 0.225f, 0.066f);
            Box(v, "Barrel", new Vector3(0f, 0.078f, 0.32f), new Vector3(0.016f, 0.016f, 0.04f), "M_Gun");
            Box(v, "Magazine", new Vector3(0f, -0.02f, 0.131f), new Vector3(0.022f, 0.15f, 0.036f), "M_Gun");
            Box(v, "Bolt", new Vector3(-0.024f, 0.078f, 0.09f), new Vector3(0.02f, 0.01f, 0.012f), "M_Gun");
            Box(v, "Front Sight", new Vector3(0f, 0.1035f, 0.297f), new Vector3(0.004f, 0.022f, 0.004f), "M_Gun");
            Sockets(v, new Vector3(0f, 0.078f, 0.338f), new Vector3(0.0195f, 0.084f, 0.1f), new Vector3(0f, 0.1145f, -0.058f), new Vector3(0f, 0.1145f, 0.297f));
        }

        private static void MacheteBoxes(Transform v)
        {
            Box(v, "Body", new Vector3(0f, -0.02f, 0.28f), new Vector3(0.003f, 0.04f, 0.4f), "M_Gun");
            Box(v, "Grip", new Vector3(0f, 0f, -0.02f), new Vector3(0.026f, 0.034f, 0.144f), "M_Stock");
            Sockets(v, new Vector3(0f, -0.018f, 0.48f), new Vector3(0f, 0f, 0.1f), new Vector3(0f, 0.004f, 0.08f), new Vector3(0f, 0f, 0.44f));
        }

        private static void Grips(Transform v, float guard, float height)
        {
            Transform grip = Box(v, "Grip", new Vector3(0f, 0f, 0f), new Vector3(0.028f, 0.1f, 0.042f), "M_Stock");
            grip.localRotation = Quaternion.Euler(15f, 0f, 0f);
            Box(v, "Guard", new Vector3(0f, height, guard), new Vector3(0.04f, 0.052f, 0.17f), "M_Stock");
            Box(v, "Stock", new Vector3(0f, 0.06f, -0.17f), new Vector3(0.036f, 0.08f, 0.2f), "M_Stock");
        }

        private static void Sockets(Transform v, Vector3 muzzle, Vector3 eject, Vector3 rear, Vector3 front)
        {
            Empty(v, WeaponViewModel.MuzzleSocket, muzzle, Vector3.forward);
            Empty(v, WeaponViewModel.EjectSocket, eject, new Vector3(0.94f, 0.33f, 0f));
            Empty(v, RearSight, rear, Vector3.forward);
            Empty(v, FrontSight, front, Vector3.forward);
        }

        private static void Empty(Transform parent, string name, Vector3 position, Vector3 forward)
        {
            Transform socket = Child(parent, name);
            socket.localPosition = position;
            socket.localRotation = Quaternion.LookRotation(forward);
        }

        private static Transform Box(Transform parent, string name, Vector3 center, Vector3 size, string material)
        {
            // The box is a child, so that the part itself has no scale and hands can hang on it.
            Transform part = Child(parent, name);
            part.localPosition = center;
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.layer = GameLayers.ViewModel;
            box.transform.SetParent(part, false);
            box.transform.localScale = size;
            box.GetComponent<MeshRenderer>().sharedMaterial = ArtBuilder.Material(material);
            return part;
        }

        private static Transform Child(Transform parent, string name)
        {
            Transform child = new GameObject(name) { layer = GameLayers.ViewModel }.transform;
            child.SetParent(parent, false);
            return child;
        }
    }
}
