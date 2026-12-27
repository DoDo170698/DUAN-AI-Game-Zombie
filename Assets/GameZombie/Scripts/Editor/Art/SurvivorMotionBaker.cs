using System;
using System.Collections.Generic;
using System.Linq;
using GameZombie.Client;
using UnityEditor;
using UnityEngine;

namespace GameZombie.Editor
{
    /// <summary>Reads the clips of the survivors off the Quaternius skeleton into SM_Survivor.asset.</summary>
    internal static class SurvivorMotionBaker
    {
        public const string Asset = BuildPaths.Root + "/Art/Characters/Survivors/SM_Survivor.asset";
        private const string Source = ZombieAssetImport.Clips + "/A_Quaternius_UAL1.fbx";
        private const float Fps = 30f;

        // In the order of SurvivorMotion.
        private static readonly (SurvivorMotion Motion, string Clip, bool Loop, bool Walks)[] Clips =
        {
            (SurvivorMotion.Idle, "Idle_Loop", true, false), (SurvivorMotion.Walk, "Walk_Loop", true, true), (SurvivorMotion.Jog, "Jog_Fwd_Loop", true, true),
            (SurvivorMotion.Sprint, "Sprint_Loop", true, true), (SurvivorMotion.CrouchIdle, "Crouch_Idle_Loop", true, false),
            (SurvivorMotion.CrouchWalk, "Crouch_Fwd_Loop", true, true), (SurvivorMotion.Air, "Jump_Loop", true, false), (SurvivorMotion.Aim, "Pistol_Idle_Loop", true, false),
            (SurvivorMotion.Kneel, "Fixing_Kneeling", true, false), (SurvivorMotion.Fall, "Death01", false, false), (SurvivorMotion.Hit, "Hit_Chest", false, false)
        };

        public static SurvivorMotionAsset Bake()
        {
            var clips = new List<SurvivorClip>();
            var hips = new List<Vector3>();
            var turns = new List<Quaternion>();
            AnimationClip[] all = AssetDatabase.LoadAllAssetsAtPath(Source).OfType<AnimationClip>().Where(clip => !clip.name.StartsWith("__preview__")).ToArray();
            GameObject instance = UnityEngine.Object.Instantiate(BuildPaths.Load<GameObject>(Source));
            try
            {
                var rig = new ZombieRig(instance, ZombieRig.Quaternius);
                foreach ((SurvivorMotion motion, string name, bool loop, bool walks) in Clips)
                {
                    if ((int)motion != clips.Count) throw new InvalidOperationException("The clips must follow the order of SurvivorMotion.");
                    AnimationClip clip = all.FirstOrDefault(c => c.name == name || c.name.EndsWith("|" + name)) ?? throw new InvalidOperationException(Source + " has no clip " + name);
                    int count = Mathf.RoundToInt(clip.length * Fps) + 1;
                    var marks = new List<Vector3[]>(count);
                    var frames = new List<RigPose>(count);
                    for (int i = 0; i < count; i++)
                    {
                        clip.SampleAnimation(instance, Mathf.Min(i / Fps, clip.length));
                        frames.Add(rig.Read());
                        marks.Add(ZombieAnimBaker.Marks(rig));
                    }
                    float speed = walks ? ZombieAnimBaker.StanceSpeed(marks) / rig.LegLength : 0f;
                    // The last frame of a loop repeats the first.
                    if (loop) frames.RemoveAt(count - 1);
                    if (motion == SurvivorMotion.Kneel)
                    {
                        // The clip gets down, works and gets up again; only the work is wanted, there and back so that it closes.
                        frames = frames.GetRange(count / 4, count / 2);
                        frames.AddRange(Enumerable.Reverse(frames).Skip(1).Take(frames.Count - 2).ToList());
                    }
                    // A body that falls a metre behind itself lies where nobody looks for it.
                    if (motion == SurvivorMotion.Fall)
                        foreach (RigPose pose in frames) pose.Hips -= new Vector3(pose.Hips.x - frames[0].Hips.x, 0f, pose.Hips.z - frames[0].Hips.z) * 0.65f;
                    Vector3 middle = loop ? frames.Aggregate(Vector3.zero, (sum, pose) => sum + pose.Hips / frames.Count) : frames[0].Hips;
                    middle.y = 0f;
                    var record = new SurvivorClip { Name = name, Start = hips.Count, Count = frames.Count, Loop = loop, Seconds = loop ? frames.Count / Fps : clip.length };
                    record.Stride = speed * record.Seconds;
                    foreach (RigPose pose in frames)
                    {
                        hips.Add(pose.Hips - middle);
                        turns.AddRange(pose.Turns);
                    }
                    clips.Add(record);
                    Vector3 facing = frames[0].Turns[(int)BodyJoint.UpperChest] * Vector3.forward, end = frames[^1].Turns[0] * Vector3.up;
                    Debug.Log($"Survivor clip {motion}: {clip.name} {record.Seconds:0.00} s, {speed * rig.LegLength:0.00} m/s, chest looks {facing.ToString("0.00")}, hips end up {end.ToString("0.00")}");
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(instance);
            }
            var asset = AssetDatabase.LoadAssetAtPath<SurvivorMotionAsset>(Asset);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<SurvivorMotionAsset>();
                AssetDatabase.CreateAsset(asset, Asset);
            }
            asset.Write(clips.ToArray(), hips.ToArray(), turns.ToArray());
            EditorUtility.SetDirty(asset);
            return asset;
        }
    }
}
