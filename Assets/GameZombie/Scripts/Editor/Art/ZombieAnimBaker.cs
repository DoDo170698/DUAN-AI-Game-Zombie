using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GameZombie.Client;
using GameZombie.Host;
using GameZombie.Sim;
using UnityEditor;
using UnityEngine;
using Joint = GameZombie.Client.BodyJoint;

namespace GameZombie.Editor
{
    /// <summary>
    /// Turns the rigged bodies and the clips of three sources into ZA_[Body].asset: loops cut and closed, every clip moved
    /// onto the Rocketbox skeleton, the head put where the simulation can hit it (03-architecture.md section 3.10).
    /// </summary>
    public static class ZombieAnimBaker
    {
        private const float Fps = 30f;
        private const float MaxLoopError = 0.10f, MaxAttackError = 0.15f, MaxSkinError = 0.005f;
        // The styled runs stay well inside the limit; what their heads bob beyond this is taken out of the whole body.
        private const float MaxStyledError = 0.09f, MaxBob = 0.055f, MaxLift = 0.05f;
        private const float MaxStretch = 1.07f, MaxFlight = 0.04f, MostFlight = 0.16f, MaxStraighten = 40f, EasyStraighten = 32f;

        // Centre of the skull in the rest pose, measured by the Blender build (MS_*.json, head.center*).
        private static readonly (string Name, Vector3 Head)[] Bodies =
        {
            ("Male_Adult_05", new Vector3(0f, 1.6613f, 0.0283f)), ("Male_Adult_01", new Vector3(0.0005f, 1.655f, 0.0207f)),
            ("Female_Adult_01", new Vector3(-0.0022f, 1.6239f, -0.0824f)), ("Female_Adult_05", new Vector3(-0.0029f, 1.6733f, -0.0405f))
        };

        /// <summary>Act: once through, but with the head where it can be hit all the time.</summary>
        private enum Kind { Loop, Sideways, Attack, Free, Act }

        /// <summary>Legs: before the style, so the same steps look different. Whole: after it.</summary>
        private enum Flip { None, Legs, Whole }

        private sealed class Source
        {
            public ZombieMotion Motion; public string File, Clip; public string[] Rig; public Kind Kind; public Vector2 LoopSeconds; public float MinSpeed; public Action<RigPose, float> Style; public float Stride;
            /// <summary>For a style that sets everything above the hips; the clip is only there for its legs.</summary>
            public bool Dressed; public Flip Flip;
            /// <summary>Only these seconds of the clip; zero for all of it.</summary>
            public Vector2 Part;
            /// <summary>So many times through the clip in one loop, and frames a second in the asset.</summary>
            public int Times = 1; public float Rate = Fps;
            /// <summary>Only this body gets it; null for all.</summary>
            public string Body;
            /// <summary>Above 0: made for a body of this size around its own feet. Neither turned nor moved.</summary>
            public float Size;
            /// <summary>In metres a second, where whoever made the clip knows it; the measured one is for clips from elsewhere.</summary>
            public float? Speed;
        }

        internal const string OwnBody = "Male_Adult_05", CableBody = "Male_Adult_01", PorterBody = "Female_Adult_05";
        private const string Style = "A_100STYLE_", Pxl = "A_Zombie_Pxltiger_";
        private static readonly Source[] Sources =
        {
            Cut(ZombieMotion.Idle, "Zombie_ID", 2.5f, 5f, 0f), Cut(ZombieMotion.Walk, "Zombie_FW", 1f, 3f, 0.4f), Cut(ZombieMotion.Drag, "DragLeftLeg_FW", 1f, 3f, 0.4f),
            Cut(ZombieMotion.Hurry, "Zombie_FR", 0.6f, 1.8f, 1.3f), Cut(ZombieMotion.Jog, "Rushed_FW", 0.6f, 1.6f, 1.7f),
            Styled(ZombieMotion.Run, null, Grab, 1f), Whole(ZombieMotion.RunLimp, "Run_InPlace", Kind.Loop),
            Styled(ZombieMotion.RunHunched, "Jog_Fwd_Loop", Hunch, 0.72f), Styled(ZombieMotion.RunReaching, null, Reach, 1f), Styled(ZombieMotion.RunReeling, "Sprint_Loop", Reel, 0.66f),
            Cut(ZombieMotion.Sidestep, "Zombie_SW", 0.8f, 3f, 0.25f, Kind.Sideways),
            Whole(ZombieMotion.Attack, "Attack", Kind.Attack),
            Healthy(ZombieMotion.Hit, "Hit_Chest"),
            Whole(ZombieMotion.FallBack, "FallingBack", Kind.Free), Dress(Whole(ZombieMotion.FallBackOther, "FallingBack", Kind.Free), null, Flip.Whole),
            Whole(ZombieMotion.FallForward, "FallingForward", Kind.Free), Dress(Whole(ZombieMotion.FallForwardOther, "FallingForward", Kind.Free), null, Flip.Whole),
            Healthy(ZombieMotion.FallSink, "Death01", 0.2f, 1.95f), Dress(Healthy(ZombieMotion.FallSinkOther, "Death01", 0.2f, 1.95f), null, Flip.Whole),
            Stand(ZombieMotion.StandArms, false, ZombieStyles.StandArms), Stand(ZombieMotion.StandSlack, false, ZombieStyles.StandSlack, Flip.Legs), Stand(ZombieMotion.StandBent, false, ZombieStyles.StandBent),
            Stand(ZombieMotion.StandReach, true, ZombieStyles.StandReach, Flip.Legs), Stand(ZombieMotion.StandTwitch, false, ZombieStyles.StandTwitch),
            Gait(ZombieMotion.WalkArms, "Zombie_FW", 1f, 3f, 0.4f, ZombieStyles.WalkArms), Gait(ZombieMotion.WalkSlack, "DragLeftLeg_FW", 1f, 3f, 0.4f, ZombieStyles.WalkSlack),
            Gait(ZombieMotion.WalkBent, "Zombie_FW", 1f, 3f, 0.4f, ZombieStyles.WalkBent, Flip.Legs), Gait(ZombieMotion.WalkReach, "Zombie_FW", 1f, 3f, 0.4f, ZombieStyles.WalkReach),
            Gait(ZombieMotion.WalkTwitch, "DragLeftLeg_FW", 1f, 3f, 0.4f, ZombieStyles.WalkTwitch, Flip.Legs),
            Gait(ZombieMotion.HurryArms, "Zombie_FR", 0.6f, 1.8f, 1.3f, ZombieStyles.HurryArms), Gait(ZombieMotion.HurrySlack, "Zombie_FR", 0.6f, 1.8f, 1.3f, ZombieStyles.HurrySlack, Flip.Legs),
            Gait(ZombieMotion.HurryBent, "Zombie_FR", 0.6f, 1.8f, 1.3f, ZombieStyles.HurryBent), Gait(ZombieMotion.HurryReach, "Zombie_FR", 0.6f, 1.8f, 1.3f, ZombieStyles.HurryReach, Flip.Legs),
            Gait(ZombieMotion.HurryReel, "Zombie_FR", 0.6f, 1.8f, 1.3f, ZombieStyles.HurryReel),
            Stand(ZombieMotion.CrowdReachLeft, true, ZombieStyles.CrowdReach), Stand(ZombieMotion.CrowdReachRight, true, ZombieStyles.CrowdReach, Flip.Whole),
            Stand(ZombieMotion.CrowdClawRight, true, ZombieStyles.CrowdClaw), Stand(ZombieMotion.CrowdClawLeft, true, ZombieStyles.CrowdClaw, Flip.Whole),
            Stand(ZombieMotion.CrowdPushRight, false, ZombieStyles.CrowdPush), Stand(ZombieMotion.CrowdPushLeft, false, ZombieStyles.CrowdPush, Flip.Whole),
            Stand(ZombieMotion.CrowdGrab, true, ZombieStyles.CrowdGrab, Flip.Legs),
            Dress(Cut(ZombieMotion.CircleLeft, "Zombie_SW", 0.8f, 3f, 0.25f, Kind.Sideways), ZombieStyles.Circle, Flip.None), Dress(Cut(ZombieMotion.CircleRight, "Zombie_SW", 0.8f, 3f, 0.25f, Kind.Sideways), ZombieStyles.Circle, Flip.Whole),
            Gait(ZombieMotion.ProwlReachLeft, "Zombie_FR", 0.6f, 1.8f, 1.3f, ZombieStyles.ProwlReach), Gait(ZombieMotion.ProwlReachRight, "Zombie_FR", 0.6f, 1.8f, 1.3f, ZombieStyles.ProwlReach, Flip.Whole),
            Gait(ZombieMotion.ProwlLowLeft, "Rushed_FW", 0.6f, 1.6f, 1.7f, ZombieStyles.ProwlLow), Gait(ZombieMotion.ProwlLowRight, "Rushed_FW", 0.6f, 1.6f, 1.7f, ZombieStyles.ProwlLow, Flip.Whole),
            Gait(ZombieMotion.ProwlStareLeft, "Rushed_FW", 0.6f, 1.6f, 1.7f, ZombieStyles.ProwlStare), Gait(ZombieMotion.ProwlStareRight, "Rushed_FW", 0.6f, 1.6f, 1.7f, ZombieStyles.ProwlStare, Flip.Whole),
            Dress(Whole(ZombieMotion.AttackRight, "Attack", Kind.Attack), null, Flip.Whole),
            Own(ZombieMotion.ShowmanHaul, "Showman_Haul", Kind.Loop, BossLayout.BodyScale, 1.808f), Own(ZombieMotion.ShowmanStomp, "Showman_Stomp", Kind.Free, BossLayout.BodyScale),
            Own(ZombieMotion.ShowmanShort, "Showman_Short", Kind.Loop, BossLayout.BodyScale, 0f), Own(ZombieMotion.ShowmanDying, "Showman_Dying", Kind.Free, BossLayout.BodyScale),
            Own(ZombieMotion.GuardPatrol, "Guard_Patrol", Kind.Loop, 0f, 1.161f), Own(ZombieMotion.GuardWhistle, "Guard_Whistle", Kind.Act),
            Own(ZombieMotion.CableCharge, "Cable_Charge", Kind.Act, body: CableBody), Own(ZombieMotion.CableDischarge, "Cable_Discharge", Kind.Free, body: CableBody),
            Own(ZombieMotion.CableDying, "Cable_Dying", Kind.Free, body: CableBody),
            // With the pole in her hand she stays as she was made: bent upright, or moved under the place where a head is hit, she would lose
            // it, and the match hits her baskets where these clips hang them.
            Own(ZombieMotion.PorterCarry, "Porter_Carry", Kind.Loop, 1f, 2.225f, PorterBody), Own(ZombieMotion.PorterBrace, "Porter_Brace", Kind.Free, 1f, body: PorterBody),
            Own(ZombieMotion.PorterSweep, "Porter_Sweep", Kind.Free, 1f, body: PorterBody), Own(ZombieMotion.PorterEmpty, "Porter_Empty", Kind.Loop, 0f, 2.225f, PorterBody),
            Stagger(ZombieMotion.StaggerBack, ZombieStyles.StaggerBack), Stagger(ZombieMotion.StaggerBackOther, ZombieStyles.StaggerBack, Flip.Whole),
            Stagger(ZombieMotion.StaggerSpin, ZombieStyles.StaggerSpin), Stagger(ZombieMotion.StaggerSpinOther, ZombieStyles.StaggerSpin, Flip.Whole),
            Dress(Whole(ZombieMotion.AttackLunge, "Attack", Kind.Attack), ZombieStyles.Lunge, Flip.None)
        };

        private static Source Cut(ZombieMotion motion, string file, float from, float to, float minSpeed, Kind kind = Kind.Loop) =>
            new Source { Motion = motion, File = Style + file, Rig = ZombieRig.Style100, Kind = kind, LoopSeconds = new Vector2(from, to), MinSpeed = minSpeed };

        private static Source Whole(ZombieMotion motion, string file, Kind kind) =>
            new Source { Motion = motion, File = Pxl + file, Rig = ZombieRig.Pxltiger, Kind = kind };

        /// <summary>Once through a clip that was made for a healthy man, or through these seconds of it.</summary>
        private static Source Healthy(ZombieMotion motion, string clip, float from = 0f, float to = 0f) =>
            new Source { Motion = motion, File = "A_Quaternius_UAL1", Clip = clip, Rig = ZombieRig.Quaternius, Kind = Kind.Free, Part = new Vector2(from, to) };

        /// <summary>The legs of a recorded clip under a style that sets the rest.</summary>
        private static Source Gait(ZombieMotion motion, string file, float from, float to, float minSpeed, Action<RigPose, float> style, Flip flip = Flip.None) =>
            Dress(Cut(motion, file, from, to, minSpeed), style, flip);

        /// <summary>Five seconds on the spot, on the legs of the zombie that was recorded or, wide apart, on healthy ones.</summary>
        private static Source Stand(ZombieMotion motion, bool wide, Action<RigPose, float> style, Flip flip = Flip.None)
        {
            Source source = !wide ? Cut(motion, "Zombie_ID", 2.5f, 5f, 0f)
                : new Source { Motion = motion, File = "A_Quaternius_UAL1", Clip = "|Idle_Loop", Rig = ZombieRig.Quaternius, Kind = Kind.Loop, Speed = 0f };
            (source.Times, source.Rate) = (2, 15f);
            return Dress(source, style, flip);
        }

        /// <summary>Once through, on healthy legs that only stand there: the game keeps the feet where they are and lets them step.</summary>
        private static Source Stagger(ZombieMotion motion, Action<RigPose, float> style, Flip flip = Flip.None) =>
            Dress(new Source { Motion = motion, File = "A_Quaternius_UAL1", Clip = "|Idle_Loop", Rig = ZombieRig.Quaternius, Kind = Kind.Act, Part = new Vector2(0f, 0.84f) }, style, flip);

        private static Source Dress(Source source, Action<RigPose, float> style, Flip flip)
        {
            (source.Style, source.Dressed, source.Flip) = (style, true, flip);
            return source;
        }

        /// <summary>Made by tools/blender/special_clips.py on the skeleton of the one body that uses it.</summary>
        private static Source Own(ZombieMotion motion, string file, Kind kind, float size = 0f, float? speed = null, string body = OwnBody) =>
            new Source { Motion = motion, File = "A_Special_" + file, Rig = ZombieRig.Rocketbox, Kind = kind, Body = body, Size = size, Speed = speed };

        /// <summary>A run with another upper body: a named clip of the Quaternius file, or the zombie run. A healthy stride is far too long.</summary>
        private static Source Styled(ZombieMotion motion, string clip, Action<RigPose> style, float stride) => new Source
        {
            Motion = motion, File = clip == null ? Pxl + "Run_InPlace" : "A_Quaternius_UAL1", Clip = clip, Rig = clip == null ? ZombieRig.Pxltiger : ZombieRig.Quaternius,
            Kind = Kind.Loop, Style = (pose, phase) => style(pose), Stride = stride
        };

        private sealed class Motion
        {
            public Source Source; public List<RigPose> Frames; public float Speed;
        }

        public static string AssetPath(string body) => ZombieAssetImport.Bodies + "/" + body + "/ZA_" + body + ".asset";
        public static string[] BodyNames => Bodies.Select(body => body.Name).ToArray();

        internal static int ClipCount(string body) => Sources.Count(source => source.Body == null || source.Body == body);

        [MenuItem("GameZombie/Bake Zombies")]
        public static void Bake()
        {
            var motions = new List<Motion>();
            var recorded = new Dictionary<string, Motion>();
            foreach (Source source in Sources)
            {
                if ((int)source.Motion != motions.Count) throw new InvalidOperationException("Sources must follow the order of ZombieMotion.");
                motions.Add(Load(source, recorded));
            }
            var errors = new List<string>();
            foreach ((string name, Vector3 head) in Bodies) BakeBody(name, head, motions, errors);
            AssetDatabase.SaveAssets();
            if (errors.Count > 0) throw new InvalidOperationException("Zombies baked with errors:\n" + string.Join("\n", errors));
        }

        /// <summary>The frames of a motion as the game plays it, for pictures.</summary>
        internal static List<RigPose> Frames(ZombieMotion motion) => Load(Sources[(int)motion]).Frames;

        // ---- Reading a clip ----

        /// <param name="recorded">Clips read before, as they were: the takes are long, and each serves several styles.</param>
        private static Motion Load(Source source, Dictionary<string, Motion> recorded = null)
        {
            string key = source.File + source.Clip + source.Part;
            if (!source.Dressed)
            {
                Motion plain = Read(source);
                if (source.Style == null && recorded != null) recorded[key] = plain;
                return plain;
            }
            if (recorded == null || !recorded.TryGetValue(key, out Motion legs))
            {
                legs = Read(source);
                if (recorded != null) recorded[key] = legs;
            }
            List<RigPose> frames = ZombieStyles.Resample(legs.Frames, source.Times, Fps, source.Rate);
            if (source.Flip == Flip.Legs) frames.ForEach(ZombieStyles.Mirror);
            for (int i = 0; source.Style != null && i < frames.Count; i++) source.Style(frames[i], i / (float)frames.Count);
            if (source.Flip == Flip.Whole) frames.ForEach(ZombieStyles.Mirror);
            return new Motion { Source = source, Frames = frames, Speed = legs.Speed };
        }

        private static Motion Read(Source source)
        {
            string path = ZombieAssetImport.Clips + "/" + source.File + ".fbx";
            GameObject instance = UnityEngine.Object.Instantiate(BuildPaths.Load<GameObject>(path));
            // Such a file may hold any frame instead of the rest pose; the body it was made for has the real one.
            GameObject rest = source.Body == null ? instance
                : UnityEngine.Object.Instantiate(BuildPaths.Load<GameObject>(ZombieAssetImport.Bodies + "/" + source.Body + "/MS_" + source.Body + ".fbx"));
            try
            {
                // Read before the rig stretches its limbs.
                Quaternion[] limbs = source.Body == null ? null : Array.ConvertAll(Limbs, upper =>
                {
                    Transform[] own = Array.ConvertAll(new[] { 0, 1, 2 }, k => rest.GetComponentsInChildren<Transform>(true).First(t => t.name == source.Rig[(int)upper + k]));
                    return Quaternion.Inverse(Limb(own, 0)) * own[0].rotation;
                });
                var rig = new ZombieRig(rest, source.Rig);
                Transform[] moved = source.Body == null ? null : Array.ConvertAll(rig.Joints, joint => instance.GetComponentsInChildren<Transform>(true).First(t => t.name == joint.name));
                AnimationClip clip = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>()
                    .First(c => !c.name.StartsWith("__preview__") && (source.Clip == null || c.name.EndsWith(source.Clip)));
                bool cut = source.LoopSeconds != Vector2.zero;
                // The takes are minutes long; the first ones are as good as the rest.
                float end = source.Part.y > 0f ? source.Part.y : Mathf.Min(clip.length, cut ? 40f : 100f);
                int count = Mathf.RoundToInt((end - source.Part.x) * Fps) + 1;
                var frames = new List<RigPose>(count);
                var marks = new List<Vector3[]>(count);
                for (int i = 0; i < count; i++)
                {
                    clip.SampleAnimation(instance, Mathf.Min(source.Part.x + i / Fps, clip.length));
                    for (int j = 0; moved != null && j < moved.Length; j++)
                    {
                        if (j == 0) rig.Joints[0].position = moved[0].position;
                        int limb = limbs == null ? -1 : Array.IndexOf(Limbs, (Joint)j);
                        rig.Joints[j].rotation = limb < 0 ? moved[j].rotation : Limb(moved, j) * limbs[limb];
                    }
                    frames.Add(rig.Read());
                    marks.Add(Marks(rig));
                }
                Debug.Log($"Zombie clip {source.Motion}: {clip.name} {clip.length:0.00} s, leg {rig.LegLength:0.000} m");
                var motion = new Motion { Source = source, Frames = frames };
                if (cut) CutLoop(motion, marks, rig.LegLength);
                else if (source.Kind == Kind.Loop)
                {
                    // The last frame repeats the first.
                    frames.RemoveAt(count - 1);
                    if (source.Style != null && !source.Dressed)
                    {
                        if (source.Stride < 1f) Shorten(frames, source.Stride);
                        frames.ForEach(pose => source.Style(pose, 0f));
                        marks = frames.ConvertAll(pose => { rig.Apply(pose); return Marks(rig); });
                        marks.Add(marks[0]);
                    }
                    motion.Speed = (source.Speed ?? StanceSpeed(marks)) / rig.LegLength;
                }
                else if (source.Kind == Kind.Attack)
                {
                    // The clip repeats and starts with the arm already up. Starting late leaves room to see it rise.
                    frames.RemoveAt(count - 1);
                    const int start = 18;
                    motion.Frames = frames.Skip(start).Concat(frames.Take(start)).ToList();
                }
                if (source.Motion == ZombieMotion.RunLimp)
                    for (int i = 0; i < motion.Frames.Count; i++) DropArms(motion.Frames[i], i / (float)motion.Frames.Count);
                // Hips that twist are part of those of the last two bodies; as a whole they look the right way already.
                if (source.Size == 0f && (source.Body == null || source.Motion < ZombieMotion.CableCharge)) Face(motion);
                return motion;
            }
            finally
            {
                if (rest != instance) UnityEngine.Object.DestroyImmediate(rest);
                UnityEngine.Object.DestroyImmediate(instance);
            }
        }

        // The clips of the specials put knees and elbows where they belong and leave the bones above them turned like hips and collarbones.
        // Only turns are kept here, so those four get theirs from the places.
        private static readonly Joint[] Limbs = { Joint.LeftUpperArm, Joint.RightUpperArm, Joint.LeftUpperLeg, Joint.RightUpperLeg };

        /// <summary>Along the upper bone, with the knee or the elbow bent to its side.</summary>
        private static Quaternion Limb(Transform[] joints, int upper)
        {
            Vector3 bone = joints[upper + 1].position - joints[upper].position;
            Vector3 side = Vector3.ProjectOnPlane(bone, joints[upper + 2].position - joints[upper].position);
            // A standing leg is straight, and bends forward.
            return Quaternion.LookRotation(bone, side.magnitude < 0.01f ? Vector3.forward : side);
        }

        /// <summary>The one run clip there is has both arms stretched out; a second look keeps a chasing horde from moving as one.</summary>
        private static void DropArms(RigPose pose, float phase)
        {
            float swing = Mathf.Sin(phase * 2f * Mathf.PI) * 14f;
            void Turn(Joint joint, float down, float inward) =>
                pose.Turns[(int)joint] = Quaternion.Euler(down, inward, 0f) * pose.Turns[(int)joint];
            foreach ((Joint upper, float down, float bend, float side) in new[] { (Joint.LeftUpperArm, 58f + swing, 40f, 12f), (Joint.RightUpperArm, 44f - swing, 62f, -16f) })
            {
                Turn(upper, down, 0f);
                Turn(upper + 1, down - bend, side);
                Turn(upper + 2, down - bend * 0.6f, side);
            }
        }

        // ---- Healthy runs made sick ----

        /// <summary>Legs and hips move less around their middle; the speed on the ground is measured afterwards.</summary>
        private static void Shorten(List<RigPose> frames, float amount)
        {
            float height = frames.Average(pose => pose.Hips.y);
            foreach (RigPose pose in frames) pose.Hips.y = Mathf.Lerp(height, pose.Hips.y, amount * 0.6f);
            for (var joint = Joint.LeftUpperLeg; joint <= Joint.RightToes; joint++)
            {
                Quaternion middle = frames[0].Turns[(int)joint];
                for (int i = 1; i < frames.Count; i++) middle = Quaternion.Slerp(middle, frames[i].Turns[(int)joint], 1f / (i + 1f));
                foreach (RigPose pose in frames) pose.Turns[(int)joint] = Quaternion.Slerp(middle, pose.Turns[(int)joint], amount);
            }
        }

        /// <summary>How far the left foot is ahead, -1 to 1: the beat of the run.</summary>
        private static float Beat(RigPose pose) =>
            Mathf.Clamp((pose.Turns[(int)Joint.LeftUpperLeg] * Vector3.down).z - (pose.Turns[(int)Joint.RightUpperLeg] * Vector3.down).z, -1f, 1f);

        /// <summary>Turns everything above the hips, more with every joint up to the chest; the head turns by its own amount.</summary>
        private static void Bend(RigPose pose, Quaternion trunk, Quaternion head)
        {
            for (var joint = Joint.Spine; joint <= Joint.RightHand; joint++)
            {
                float share = joint == Joint.Spine ? 0.4f : joint == Joint.Chest ? 0.7f : 1f;
                Quaternion turn = joint == Joint.Head ? head : joint == Joint.Neck ? Quaternion.Slerp(trunk, head, 0.5f) : Quaternion.Slerp(Quaternion.identity, trunk, share);
                pose.Turns[(int)joint] = turn * pose.Turns[(int)joint];
            }
        }

        private static void Arm(RigPose pose, bool left, Vector3 upper, Vector3 lower, float amount)
        {
            Joint joint = left ? Joint.LeftUpperArm : Joint.RightUpperArm;
            Vector3 straight = left ? Vector3.left : Vector3.right;
            Quaternion low = Quaternion.FromToRotation(straight, lower.normalized);
            pose.Turns[(int)joint] = Quaternion.Slerp(pose.Turns[(int)joint], Quaternion.FromToRotation(straight, upper.normalized), amount);
            pose.Turns[(int)joint + 1] = Quaternion.Slerp(pose.Turns[(int)joint + 1], low, amount);
            pose.Turns[(int)joint + 2] = Quaternion.Slerp(pose.Turns[(int)joint + 2], low * Quaternion.Euler(0f, 0f, left ? 25f : -25f), amount);
        }

        /// <summary>Bent far over, face up, one arm pumping and the other trailing.</summary>
        private static void Hunch(RigPose pose)
        {
            float beat = Beat(pose);
            Bend(pose, Quaternion.Euler(22f, 8f * beat, 0f), Quaternion.Euler(-4f, 8f, 8f));
            Arm(pose, false, new Vector3(0.3f, -1f, -0.45f - 0.25f * beat), new Vector3(0.12f, -1f, -0.1f - 0.45f * beat), 0.85f);
        }

        /// <summary>Both arms after the prey, the hands together: spread, as they were recorded, he looks like a doll.</summary>
        private static void Grab(RigPose pose)
        {
            float beat = Beat(pose);
            Bend(pose, Quaternion.Euler(6f, 5f * beat, 0f), Quaternion.Euler(1f, -3f * beat, 9f));
            Arm(pose, true, new Vector3(-0.12f, -0.12f - 0.12f * beat, 1f), new Vector3(0.24f, 0.05f - 0.18f * beat, 1f), 0.93f);
            Arm(pose, false, new Vector3(0.12f, -0.3f + 0.12f * beat, 1f), new Vector3(-0.26f, -0.06f + 0.18f * beat, 1f), 0.93f);
        }

        /// <summary>One arm after the prey, the other hanging as if it were broken.</summary>
        private static void Reach(RigPose pose)
        {
            float beat = Beat(pose);
            Bend(pose, Quaternion.Euler(6f, 14f + 5f * beat, 4f), Quaternion.Euler(3f, -6f, -12f));
            Arm(pose, true, new Vector3(-0.22f, -0.12f + 0.12f * beat, 1f), new Vector3(0.1f, 0.12f + 0.2f * beat, 1f), 0.92f);
            Arm(pose, false, new Vector3(0.27f, -1f, 0.1f - 0.18f * beat), new Vector3(0.2f, -1f, 0.16f - 0.35f * beat), 0.95f);
        }

        /// <summary>Thrown from side to side by every step, elbows out, head lolling after the body.</summary>
        private static void Reel(RigPose pose)
        {
            float beat = Beat(pose);
            Bend(pose, Quaternion.Euler(4f, -12f * beat, 8f * beat - 3f), Quaternion.Euler(6f, 4f, 13f - 7f * beat));
            Arm(pose, true, new Vector3(-0.75f, -1f, 0.15f - 0.5f * beat), new Vector3(-0.3f, -0.8f, 0.55f - 0.5f * beat), 0.9f);
            Arm(pose, false, new Vector3(0.45f, -1f, 0.3f * beat - 0.1f), new Vector3(0.6f, -0.7f, 0.25f + 0.55f * beat), 0.9f);
        }

        private static readonly Joint[] MarkJoints =
            { Joint.Hips, Joint.LeftFoot, Joint.RightFoot, Joint.LeftToes, Joint.RightToes, Joint.LeftLowerLeg, Joint.RightLowerLeg, Joint.LeftHand, Joint.RightHand, Joint.Head };

        internal static Vector3[] Marks(ZombieRig rig) => Array.ConvertAll(MarkJoints, rig.Position);

        private static float YawOf(RigPose pose)
        {
            Vector3 forward = pose.Turns[0] * Vector3.forward;
            return Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
        }

        /// <summary>Finds the stretch that ends most like it began, then blends the seam away.</summary>
        private static void CutLoop(Motion motion, List<Vector3[]> marks, float leg)
        {
            const int seam = 8;
            Source source = motion.Source;
            bool standing = source.MinSpeed == 0f;
            var local = new List<Vector3[]>(marks.Count);
            for (int i = 0; i < marks.Count; i++)
            {
                Quaternion toFront = Quaternion.Euler(0f, -YawOf(motion.Frames[i]), 0f);
                Vector3 hips = marks[i][0];
                local.Add(Array.ConvertAll(marks[i], mark => { Vector3 v = mark - hips; v = toFront * v; v.y = mark.y; return v; }));
            }
            float best = float.MaxValue;
            int start = -1, length = 0;
            int shortest = Mathf.RoundToInt(source.LoopSeconds.x * Fps), longest = Mathf.RoundToInt(source.LoopSeconds.y * Fps);
            // The first second is the actor getting going.
            for (int i = 30; i + shortest + seam < marks.Count; i++)
                for (int n = shortest; n <= longest && i + n + 1 < marks.Count; n++)
                {
                    float cost = 0f;
                    for (int k = 0; k < MarkJoints.Length; k++)
                    {
                        cost += (local[i][k] - local[i + n][k]).sqrMagnitude;
                        cost += 9f * (local[i + 1][k] - local[i][k] - local[i + n + 1][k] + local[i + n][k]).sqrMagnitude;
                    }
                    float turn = Mathf.DeltaAngle(YawOf(motion.Frames[i]), YawOf(motion.Frames[i + n])) / 20f;
                    cost += turn * turn;
                    Vector3 travel = marks[i + n][0] - marks[i][0];
                    travel.y = 0f;
                    float speed = travel.magnitude / (n / Fps);
                    // Standing and turning around are also in the takes.
                    if (standing ? speed > 0.12f : speed < source.MinSpeed) continue;
                    if (cost < best) (best, start, length) = (cost, i, n);
                }
            if (start < 0) throw new InvalidOperationException("No loop found in " + source.File);
            List<RigPose> all = motion.Frames;
            Vector3 way = all[start + length].Hips - all[start].Hips;
            way.y = 0f;
            var loop = new List<RigPose>(length);
            for (int i = 0; i < length; i++)
            {
                RigPose pose = all[start + i];
                int left = length - i;
                if (left <= seam)
                {
                    RigPose before = RigPose.Mix(all[start - left], all[start - left], 0f);
                    before.Hips += way;
                    pose = RigPose.Mix(pose, before, 1f - (left - 0.5f) / seam);
                }
                else pose = RigPose.Mix(pose, pose, 0f);
                pose.Hips -= way * (i / (float)length);
                loop.Add(pose);
            }
            motion.Frames = loop;
            motion.Speed = standing ? 0f : way.magnitude / (length / Fps);
            Vector3 mean = Vector3.zero;
            foreach (RigPose pose in loop) mean += pose.Hips / length;
            foreach (RigPose pose in loop) pose.Hips -= new Vector3(mean.x, 0f, mean.z);
            if (source.Kind == Kind.Loop && !standing)
            {
                // Forward is where the feet go.
                Quaternion turn = Quaternion.Inverse(Quaternion.LookRotation(way));
                float off = Mathf.DeltaAngle(MeanYaw(loop), Quaternion.LookRotation(way).eulerAngles.y);
                Debug.Log($"Zombie clip {source.Motion}: walks {off:0} degrees off its facing");
                foreach (RigPose pose in loop) pose.TurnAround(turn);
            }
            Debug.Log($"Zombie clip {source.Motion}: loop from {start / Fps:0.00} s, {length} frames, error {Mathf.Sqrt(best):0.000}, {motion.Speed * leg:0.00} m/s");
        }

        private static float MeanYaw(List<RigPose> frames)
        {
            Vector3 sum = Vector3.zero;
            foreach (RigPose pose in frames) sum += Quaternion.Euler(0f, YawOf(pose), 0f) * Vector3.forward;
            return Mathf.Atan2(sum.x, sum.z) * Mathf.Rad2Deg;
        }

        /// <summary>Bodies look along +Z on average; the first frame decides for a clip that ends elsewhere.</summary>
        private static void Face(Motion motion)
        {
            if (motion.Source.Kind == Kind.Loop && motion.Source.LoopSeconds != Vector2.zero && motion.Speed > 0f) return;
            float yaw = motion.Source.Kind == Kind.Free ? YawOf(motion.Frames[0]) : MeanYaw(motion.Frames);
            foreach (RigPose pose in motion.Frames) pose.TurnAround(Quaternion.Euler(0f, -yaw, 0f));
        }

        /// <summary>Speed of an in-place clip: how fast the foot on the ground slides backwards.</summary>
        internal static float StanceSpeed(List<Vector3[]> marks)
        {
            float sum = 0f;
            int count = 0;
            for (int foot = 3; foot <= 4; foot++)
            {
                float lowest = marks.Min(m => m[foot].y);
                for (int i = 1; i < marks.Count; i++)
                {
                    float back = (marks[i - 1][foot].z - marks[i][foot].z) * Fps;
                    if (marks[i][foot].y > lowest + 0.03f || back <= 0f) continue;
                    sum += back;
                    count++;
                }
            }
            return count > 0 ? sum / count : 0f;
        }

        // ---- Writing a body ----

        private sealed class Skin
        {
            public Mesh Mesh; public SkinnedMeshRenderer Renderer; public int[] BoneOf;
        }

        private static void BakeBody(string name, Vector3 restHead, List<Motion> motions, List<string> errors)
        {
            string folder = ZombieAssetImport.Bodies + "/" + name;
            GameObject instance = UnityEngine.Object.Instantiate(BuildPaths.Load<GameObject>(folder + "/MS_" + name + ".fbx"));
            try
            {
                var rig = new ZombieRig(instance, ZombieRig.Rocketbox);
                Transform headBone = rig.Joints[(int)Joint.Head];
                Vector3 headInBone = headBone.InverseTransformPoint(restHead);

                SkinnedMeshRenderer[] renderers = instance.GetComponentsInChildren<SkinnedMeshRenderer>(true).OrderBy(r => r.name, StringComparer.Ordinal).ToArray();
                if (renderers.Length != 4) throw new InvalidOperationException(name + " has " + renderers.Length + " LOD meshes, not 4.");
                var bones = new List<Transform>();
                var bind = new List<Matrix4x4>();
                var skins = new List<Skin>();
                foreach (SkinnedMeshRenderer renderer in renderers)
                {
                    Matrix4x4[] poses = renderer.sharedMesh.bindposes;
                    var skin = new Skin { Mesh = renderer.sharedMesh, Renderer = renderer, BoneOf = new int[poses.Length] };
                    for (int i = 0; i < poses.Length; i++)
                    {
                        int index = bones.IndexOf(renderer.bones[i]);
                        if (index < 0)
                        {
                            index = bones.Count;
                            bones.Add(renderer.bones[i]);
                            bind.Add(poses[i]);
                        }
                        else if (Difference(bind[index], poses[i]) > 1e-3f) errors.Add(name + ": bind pose of " + bones[index].name + " differs between LODs");
                        skin.BoneOf[i] = index;
                    }
                    skins.Add(skin);
                }
                // The same order in every body, so one table of what belongs to which part serves all.
                int[] order = Enumerable.Range(0, bones.Count).OrderBy(i => bones[i].name, StringComparer.Ordinal).ToArray();
                bones = order.Select(i => bones[i]).ToList();
                bind = order.Select(i => bind[i]).ToList();
                foreach (Skin skin in skins)
                    for (int i = 0; i < skin.BoneOf.Length; i++) skin.BoneOf[i] = Array.IndexOf(order, skin.BoneOf[i]);

                var rows = new List<Vector4>();
                var clips = new List<ZombieClip>();
                var shape = new SkinnedPoints(skins[2]);
                foreach (Motion motion in motions)
                    clips.Add(motion.Source.Body == null || motion.Source.Body == name ? BakeClip(name, rig, headBone, headInBone, motion, bones, bind, shape, skins[0], rows, errors)
                        // Of another body. The place in the table is what the game looks it up by.
                        : new ZombieClip { Name = "", Count = 1, FramesPerSecond = Fps, ContactTime = -1f });

                ZombieAnimationAsset asset = AssetDatabase.LoadAssetAtPath<ZombieAnimationAsset>(AssetPath(name));
                if (asset == null)
                {
                    asset = ScriptableObject.CreateInstance<ZombieAnimationAsset>();
                    AssetDatabase.CreateAsset(asset, AssetPath(name));
                }
                var lods = new Mesh[skins.Count];
                for (int i = 0; i < lods.Length; i++) lods[i] = SaveMesh(asset, "MS_" + name + "_LOD" + i, skins[i].Mesh, skins[i].BoneOf, Matrix4x4.identity);
                asset.Write(lods, bones.Select(b => b.name).ToArray(), bind.Select(b => b.inverse.MultiplyPoint3x4(Vector3.zero)).ToArray(), clips.ToArray(), rows.ToArray());
                EditorUtility.SetDirty(asset);
                Debug.Log($"{name}: {bones.Count} bones, {asset.FrameCount} frames, LOD triangles {string.Join("/", lods.Select(m => m.triangles.Length / 3))}");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(instance);
            }
        }

        private static float Difference(Matrix4x4 a, Matrix4x4 b)
        {
            float worst = 0f;
            for (int i = 0; i < 16; i++) worst = Mathf.Max(worst, Mathf.Abs(a[i] - b[i]));
            return worst;
        }

        private static ZombieClip BakeClip(string body, ZombieRig rig, Transform headBone, Vector3 headInBone, Motion motion, List<Transform> bones,
            List<Matrix4x4> bind, SkinnedPoints shape, Skin check, List<Vector4> rows, List<string> errors)
        {
            Kind kind = motion.Source.Kind;
            bool own = motion.Source.Size > 0f, aimed = kind != Kind.Free && !own, loop = kind == Kind.Loop || kind == Kind.Sideways;
            float hitHeight = BuildPaths.Load<TechConfigAsset>(BuildPaths.Config + "/CFG_Tech.asset").Values.zombieBodyHeight
                - BuildPaths.Load<ZombieConfigAsset>(BuildPaths.Config + "/CFG_Zombie_Common.asset").Values.headHitRadius;
            var target = new Vector3(0f, hitHeight, 0f);

            // Stand up as little as needed for the head to reach its height, stretch for the rest. A short runner that would have to
            // bend over backwards for it leaves the floor a little more instead.
            float straighten = 0f, height = 0f;
            float[] ground = null;
            bool reaches = false;
            for (float flight = MaxFlight; !reaches; flight += 0.02f)
            {
                bool last = !Runs(motion) || flight >= MostFlight;
                for (straighten = 0f; straighten <= (last ? MaxStraighten : EasyStraighten); straighten += 4f)
                {
                    ground = Ground(rig, motion, straighten, shape, flight);
                    height = 0f;
                    for (int i = 0; i < motion.Frames.Count; i++)
                    {
                        rig.Apply(Straightened(motion.Frames[i], straighten));
                        height += (headBone.TransformPoint(headInBone).y + ground[i]) / motion.Frames.Count;
                    }
                    reaches = !aimed || height * MaxStretch >= hitHeight;
                    if (reaches) break;
                }
                if (last) break;
            }
            straighten = Mathf.Min(straighten, MaxStraighten);
            float stretch = aimed ? Mathf.Clamp(hitHeight / height, 0.96f, MaxStretch) : 1f;

            Vector3 mean = Vector3.zero;
            var heads = new Vector3[motion.Frames.Count];
            float reach = float.MinValue, lifted = 0f;
            int contact = -1;
            for (int i = 0; i < heads.Length; i++)
            {
                rig.Apply(Straightened(motion.Frames[i], straighten));
                heads[i] = headBone.TransformPoint(headInBone) + Vector3.up * ground[i];
                heads[i].y *= stretch;
                if (motion.Source.Style != null)
                {
                    float off = heads[i].y - hitHeight, extra = off - Mathf.Clamp(off, -MaxBob, MaxBob);
                    ground[i] -= extra / stretch;
                    heads[i].y -= extra;
                    lifted = Mathf.Max(lifted, Mathf.Abs(extra));
                }
                float hands = Mathf.Max(rig.Position(Joint.LeftHand).z, rig.Position(Joint.RightHand).z) - heads[i].z;
                if (kind == Kind.Attack && hands > reach) (reach, contact) = (hands, i);
            }
            int aimedFrames = kind == Kind.Attack ? contact + 1 : heads.Length;
            if (aimed) for (int i = 0; i < aimedFrames; i++) mean += heads[i] / aimedFrames;
            else if (!own) mean = heads[0];
            mean.y = 0f;
            float tall = own ? stretch * motion.Source.Size : stretch;

            float limit = kind == Kind.Attack ? MaxAttackError : motion.Source.Style != null ? MaxStyledError : MaxLoopError, worst = 0f, worstSkin = 0f, moved = 0f;
            int first = rows.Count / (3 * bones.Count);
            for (int i = 0; i < heads.Length; i++)
            {
                Vector3 shift = -mean;
                Vector3 miss = heads[i] - mean - target;
                if (aimed)
                {
                    // What still swings out too far goes back sideways; that costs a little foot sliding.
                    var flat = new Vector2(miss.x, miss.z);
                    float room = Mathf.Sqrt(Mathf.Max(0f, limit * limit * 0.72f - miss.y * miss.y));
                    if (flat.magnitude > room)
                    {
                        Vector2 back = flat - flat.normalized * room;
                        shift -= new Vector3(back.x, 0f, back.y);
                        miss -= new Vector3(back.x, 0f, back.y);
                        moved = Mathf.Max(moved, back.magnitude);
                    }
                    if (i < aimedFrames) worst = Mathf.Max(worst, miss.magnitude);
                }
                rig.Apply(Straightened(motion.Frames[i], straighten));
                Matrix4x4 fix = Matrix4x4.TRS(new Vector3(shift.x, ground[i] * tall, shift.z), Quaternion.identity, new Vector3(1f, tall, 1f));
                var baked = new Matrix4x4[bones.Count];
                for (int b = 0; b < baked.Length; b++)
                {
                    baked[b] = fix * bones[b].localToWorldMatrix * bind[b];
                    rows.Add(baked[b].GetRow(0));
                    rows.Add(baked[b].GetRow(1));
                    rows.Add(baked[b].GetRow(2));
                }
                if (i % Mathf.Max(1, heads.Length / 3) == 0) worstSkin = Mathf.Max(worstSkin, SkinError(check, baked, fix));
            }
            Debug.Log($"{body} {motion.Source.Motion}: {heads.Length} frames, speed {motion.Speed * rig.LegLength:0.00} m/s, straightened {straighten:0} deg, "
                + $"stretch {stretch:0.00}, head off {worst:0.000} m, moved {moved:0.000} m, lifted {lifted:0.000} m, skin error {worstSkin * 1000f:0.0} mm, contact {(contact < 0 ? -1f : contact / motion.Source.Rate):0.00} s");
            if (aimed && worst > limit) errors.Add($"{body} {motion.Source.Motion}: head {worst:0.000} m from where it can be hit, limit {limit:0.00}");
            if (lifted > MaxLift) errors.Add($"{body} {motion.Source.Motion}: feet {lifted:0.000} m off the ground");
            if (worstSkin > MaxSkinError) errors.Add($"{body} {motion.Source.Motion}: skin off by {worstSkin * 1000f:0.0} mm");
            return new ZombieClip
            {
                Name = motion.Source.Motion.ToString(), Start = first, Count = heads.Length, FramesPerSecond = motion.Source.Rate, Loop = loop,
                GroundSpeed = motion.Speed * rig.LegLength, ContactTime = contact < 0 ? -1f : contact / motion.Source.Rate
            };
        }

        private static bool Runs(Motion motion) => motion.Source.Motion >= ZombieMotion.Jog && motion.Source.Motion <= ZombieMotion.RunReeling;

        /// <summary>Lift per frame that puts the lowest point on the floor. A runner may leave it by so much.</summary>
        private static float[] Ground(ZombieRig rig, Motion motion, float straighten, SkinnedPoints shape, float flight)
        {
            var lift = new float[motion.Frames.Count];
            for (int i = 0; i < lift.Length; i++)
            {
                rig.Apply(Straightened(motion.Frames[i], straighten));
                lift[i] = -shape.LowestPoint();
            }
            if (Runs(motion))
            {
                // Off the floor, but not so far that he hovers: at night, from the side, a hand's breadth looks like a mistake.
                float all = lift.Max(), most = all - lift.Min();
                var low = new float[lift.Length];
                for (int i = 0; i < lift.Length; i++)
                    for (int k = -2; k <= 2; k++) low[i] += Mathf.Min(all, lift[(i + k + lift.Length) % lift.Length] + flight) / 5f;
                if (straighten == 0f) Debug.Log($"{motion.Source.Motion}: {most * 100f:0.0} cm off the floor at most, now {low.Select((l, i) => l - lift[i]).Max() * 100f:0.0}");
                return low;
            }
            if (motion.Source.Kind == Kind.Free) return lift;
            // Smooth the switch from one foot to the other.
            var smooth = new float[lift.Length];
            for (int i = 0; i < lift.Length; i++)
                for (int k = -2; k <= 2; k++) smooth[i] += lift[(i + k + lift.Length) % lift.Length] / 5f;
            return smooth;
        }

        private static RigPose Straightened(RigPose pose, float degrees)
        {
            if (degrees == 0f) return pose;
            RigPose result = RigPose.Mix(pose, pose, 0f);
            for (int i = 0; i < result.Turns.Length; i++)
            {
                var joint = (Joint)i;
                float share = joint == Joint.Spine ? 0.35f : joint == Joint.Chest ? 0.7f : joint == Joint.UpperChest || joint == Joint.Neck ? 1f
                    : joint == Joint.Head ? 0.6f : joint == Joint.LeftShoulder || joint == Joint.RightShoulder ? 1f
                    : joint >= Joint.LeftUpperArm && joint <= Joint.RightHand ? 0.5f : 0f;
                if (share > 0f) result.Turns[i] = Quaternion.AngleAxis(-degrees * share, Vector3.right) * result.Turns[i];
            }
            return result;
        }

        private static float SkinError(Skin skin, Matrix4x4[] baked, Matrix4x4 fix)
        {
            var truth = new Mesh();
            skin.Renderer.quality = SkinQuality.Bone4;
            skin.Renderer.BakeMesh(truth, true);
            Matrix4x4 toWorld = fix * skin.Renderer.transform.localToWorldMatrix;
            Vector3[] expected = truth.vertices, rest = skin.Mesh.vertices;
            BoneWeight[] weights = skin.Mesh.boneWeights;
            float worst = 0f;
            for (int v = 0; v < rest.Length; v += 7)
                worst = Mathf.Max(worst, Vector3.Distance(toWorld.MultiplyPoint3x4(expected[v]), SkinnedPoints.Skinned(rest[v], weights[v], skin.BoneOf, baked)));
            UnityEngine.Object.DestroyImmediate(truth);
            return worst;
        }

        private sealed class SkinnedPoints
        {
            private readonly Skin _skin;
            private readonly Vector3[] _vertices;
            private readonly BoneWeight[] _weights;
            private readonly Matrix4x4[] _bind, _now;

            public SkinnedPoints(Skin skin)
            {
                _skin = skin;
                _vertices = skin.Mesh.vertices;
                _weights = skin.Mesh.boneWeights;
                _bind = skin.Mesh.bindposes;
                _now = new Matrix4x4[_bind.Length];
            }

            public float LowestPoint()
            {
                Transform[] bones = _skin.Renderer.bones;
                for (int i = 0; i < _now.Length; i++) _now[i] = bones[i].localToWorldMatrix * _bind[i];
                float lowest = float.MaxValue;
                for (int v = 0; v < _vertices.Length; v++) lowest = Mathf.Min(lowest, Skinned(_vertices[v], _weights[v], null, _now).y);
                return lowest;
            }

            public static Vector3 Skinned(Vector3 p, in BoneWeight w, int[] boneOf, Matrix4x4[] m)
            {
                int Bone(int i) => boneOf == null ? i : boneOf[i];
                Vector3 sum = m[Bone(w.boneIndex0)].MultiplyPoint3x4(p) * w.weight0;
                if (w.weight1 > 0f) sum += m[Bone(w.boneIndex1)].MultiplyPoint3x4(p) * w.weight1;
                if (w.weight2 > 0f) sum += m[Bone(w.boneIndex2)].MultiplyPoint3x4(p) * w.weight2;
                if (w.weight3 > 0f) sum += m[Bone(w.boneIndex3)].MultiplyPoint3x4(p) * w.weight3;
                return sum;
            }
        }

        /// <summary>A static copy with the bones in UV channels: Unity then treats it like any instanced mesh.</summary>
        /// <param name="boneOf">From the bones of the mesh to those of the asset.</param>
        /// <param name="toBody">From the space of the mesh to that of the body whose bind poses the bone table was baked with.</param>
        internal static Mesh SaveMesh(ZombieAnimationAsset owner, string name, Mesh source, int[] boneOf, Matrix4x4 toBody)
        {
            Mesh mesh = AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GetAssetPath(owner)).OfType<Mesh>().FirstOrDefault(m => m.name == name);
            if (mesh == null)
            {
                mesh = new Mesh { name = name };
                AssetDatabase.AddObjectToAsset(mesh, owner);
            }
            mesh.Clear();
            BoneWeight[] weights = source.boneWeights;
            var bones = new Vector4[weights.Length];
            var amounts = new Vector4[weights.Length];
            for (int i = 0; i < weights.Length; i++)
            {
                BoneWeight w = weights[i];
                bones[i] = new Vector4(boneOf[w.boneIndex0], boneOf[w.boneIndex1], boneOf[w.boneIndex2], boneOf[w.boneIndex3]);
                amounts[i] = new Vector4(w.weight0, w.weight1, w.weight2, w.weight3) / (w.weight0 + w.weight1 + w.weight2 + w.weight3);
            }
            mesh.vertices = Array.ConvertAll(source.vertices, toBody.MultiplyPoint3x4);
            mesh.normals = Array.ConvertAll(source.normals, n => toBody.MultiplyVector(n).normalized);
            mesh.tangents = Array.ConvertAll(source.tangents, t => { Vector3 d = toBody.MultiplyVector(t).normalized; return new Vector4(d.x, d.y, d.z, t.w); });
            mesh.uv = source.uv;
            mesh.SetUVs(2, bones);
            mesh.SetUVs(3, amounts);
            mesh.triangles = source.triangles;
            mesh.bounds = new Bounds(new Vector3(0f, 0.9f, 0f), new Vector3(3f, 2.4f, 3f));
            mesh.UploadMeshData(false);
            EditorUtility.SetDirty(mesh);
            return mesh;
        }
    }
}
