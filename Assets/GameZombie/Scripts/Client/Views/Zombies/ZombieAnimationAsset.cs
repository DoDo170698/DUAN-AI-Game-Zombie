using System;
using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>
    /// What the horde can be seen doing. The order is the order of the clip table that ZombieAnimBaker writes. From StandArms to
    /// AttackRight only ordinary zombies move like that; Stand, Walk and Hurry have one clip for each of the five tempers, in the order
    /// of the runs. From ShowmanHaul to PorterEmpty only the body has them whose special zombies need them; those of the showman are already
    /// as tall as he is. The others have a clip without a name in their place. The staggers and the lunge are for ordinary ones again.
    /// </summary>
    public enum ZombieMotion : byte
    {
        Idle, Walk, Drag, Hurry, Jog, Run, RunLimp, RunHunched, RunReaching, RunReeling, Sidestep, Attack, Hit,
        FallBack, FallBackOther, FallForward, FallForwardOther, FallSink, FallSinkOther,
        StandArms, StandSlack, StandBent, StandReach, StandTwitch, WalkArms, WalkSlack, WalkBent, WalkReach, WalkTwitch,
        HurryArms, HurrySlack, HurryBent, HurryReach, HurryReel,
        CrowdReachLeft, CrowdReachRight, CrowdClawRight, CrowdClawLeft, CrowdPushRight, CrowdPushLeft, CrowdGrab, CircleLeft, CircleRight,
        ProwlReachLeft, ProwlReachRight, ProwlLowLeft, ProwlLowRight, ProwlStareLeft, ProwlStareRight, AttackRight,
        ShowmanHaul, ShowmanStomp, ShowmanShort, ShowmanDying, GuardPatrol, GuardWhistle,
        CableCharge, CableDischarge, CableDying, PorterCarry, PorterBrace, PorterSweep, PorterEmpty,
        StaggerBack, StaggerBackOther, StaggerSpin, StaggerSpinOther, AttackLunge, Count
    }

    [Serializable]
    public struct ZombieClip
    {
        public string Name;
        public int Start, Count;
        public float FramesPerSecond;
        public bool Loop;
        /// <summary>Metres per second at which the feet do not slide; 0 for a clip that stays in place.</summary>
        public float GroundSpeed;
        /// <summary>Second in the clip at which the hands reach furthest; -1 when it is not an attack.</summary>
        public float ContactTime;

        public float Seconds => (Loop ? Count : Count - 1) / FramesPerSecond;
    }

    /// <summary>
    /// One zombie body, ready to draw: its LOD meshes with bones in the UV channels 2 and 3, and the bone matrices of
    /// every frame of every clip. Written by ZombieAnimBaker, never by hand.
    /// </summary>
    [PreferBinarySerialization]
    public sealed class ZombieAnimationAsset : ScriptableObject
    {
        [SerializeField] private Mesh[] _lods = Array.Empty<Mesh>();
        [SerializeField] private string[] _boneNames = Array.Empty<string>();
        [SerializeField] private Vector3[] _boneRest = Array.Empty<Vector3>();
        [SerializeField] private ZombieClip[] _clips = Array.Empty<ZombieClip>();
        // Frame, then bone, then the three rows of root space matrix x bind pose.
        [SerializeField, HideInInspector] private Vector4[] _rows = Array.Empty<Vector4>();
        [Tooltip("In the order of ZombieHeadwears.MeshNames, two levels each.")]
        [SerializeField] private Mesh[] _headwear = Array.Empty<Mesh>();
        [SerializeField] private Material _headwearMaterial;
        [Tooltip("Of the bags and aprons; empty when their files are not in the project.")]
        [SerializeField] private Material _carriedMaterial;
        [Tooltip("Layers of the colour array in the material of this body.")]
        [SerializeField] private int _outfits = 1;
        [Tooltip("A special body has the skeleton of an ordinary one and uses its clips; its own rows are poses to stand in.")]
        [SerializeField] private ZombieAnimationAsset _motions;
        [Tooltip("Only in the first body.")]
        [SerializeField] private SpecialZombieArt _specials;

        public Mesh[] Lods => _lods;
        public string[] BoneNames => _boneNames;
        /// <summary>Where each bone begins in the pose the body was made in, in metres.</summary>
        public Vector3[] BoneRest => _boneRest;
        /// <summary>The body whose clips this one uses; mostly itself.</summary>
        public ZombieAnimationAsset Motions => _motions != null ? _motions : this;
        public SpecialZombieArt Specials => _specials;
        public ZombieClip[] Clips => Motions._clips;
        public Vector4[] Rows => _rows;
        public Mesh[] Headwear => _headwear;
        public Material HeadwearMaterial => _headwearMaterial;
        public Material CarriedMaterial => _carriedMaterial;
        public int Outfits => Mathf.Max(1, _outfits);
        public int BoneCount => _boneNames.Length;
        public int FrameCount => _rows.Length / (3 * Mathf.Max(1, BoneCount));

#if UNITY_EDITOR
        public void Write(Mesh[] lods, string[] boneNames, Vector3[] boneRest, ZombieClip[] clips, Vector4[] rows)
        {
            _lods = lods;
            _boneNames = boneNames;
            _boneRest = boneRest;
            _clips = clips;
            _rows = rows;
        }

        /// <summary>A body that borrows its clips.</summary>
        public void WriteSpecial(Mesh[] lods, ZombieAnimationAsset motions, Vector4[] poses)
        {
            Write(lods, motions._boneNames, motions._boneRest, Array.Empty<ZombieClip>(), poses);
            _motions = motions;
        }

        public void WriteOutfits(int count) => _outfits = count;

        public void WriteSpecials(SpecialZombieArt art) => _specials = art;

        public void WriteHeadwear(Mesh[] meshes, Material material, Material carried)
        {
            _headwear = meshes;
            _headwearMaterial = material;
            _carriedMaterial = carried;
        }
#endif
    }
}
