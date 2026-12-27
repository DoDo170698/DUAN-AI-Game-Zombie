using System;
using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>The bodies only special zombies have, in the order of <see cref="SpecialZombieArt.Bodies"/>.</summary>
    public enum SpecialBody : byte { Helmet, HelmetBare, Speaker, SpeakerBroken, Mannequin, Showman, Guard, GuardWhistle, Cable, Porter, Count }

    /// <summary>
    /// What the horde needs beside its ordinary bodies: those of the special zombies and the patch under everybody. Written by
    /// ZombieSpecialBuilder. The first ordinary body refers to it, so that no scene has to change.
    /// </summary>
    public sealed class SpecialZombieArt : ScriptableObject
    {
        [Tooltip("In the order of SpecialBody.")]
        [SerializeField] private ZombieAnimationAsset[] _bodies = Array.Empty<ZombieAnimationAsset>();
        [Tooltip("One per body.")]
        [SerializeField] private Material[] _materials = Array.Empty<Material>();
        [Tooltip("The helmet on its own, from fine to coarse.")]
        [SerializeField] private Mesh[] _looseHelmet = Array.Empty<Mesh>();
        [SerializeField] private Material _looseHelmetMaterial;
        [SerializeField] private Material _contactShadow, _stunWave;
        [SerializeField] private BossArt _boss = new BossArt();
        [Tooltip("Electricity, light trails and glowing spots.")]
        [SerializeField] private Material _arc;
        [SerializeField] private PorterArt _porter = new PorterArt();
        [Tooltip("The loudspeaker the team can leave somewhere as a decoy, from fine to coarse.")]
        [SerializeField] private Mesh[] _decoy = Array.Empty<Mesh>();
        [SerializeField] private Material _decoyMaterial;

        public ZombieAnimationAsset[] Bodies => _bodies;
        public Material[] Materials => _materials;
        public Mesh[] LooseHelmet => _looseHelmet;
        public Material LooseHelmetMaterial => _looseHelmetMaterial;
        public Material ContactShadow => _contactShadow;
        public Material StunWave => _stunWave;
        public BossArt Boss => _boss;
        public Material Arc => _arc;
        public PorterArt Porter => _porter;
        public Mesh[] Decoy => _decoy;
        public Material DecoyMaterial => _decoyMaterial;

        /// <summary>The body follows the phase, so whoever joins late sees the same as everybody else.</summary>
        public static SpecialBody BodyOf(SpecialKind kind, SpecialPhase phase)
        {
            bool broken = phase == SpecialPhase.Broken;
            switch (kind)
            {
                case SpecialKind.Helmet: return broken ? SpecialBody.HelmetBare : SpecialBody.Helmet;
                case SpecialKind.Speaker: return broken ? SpecialBody.SpeakerBroken : SpecialBody.Speaker;
                case SpecialKind.Mannequin: return SpecialBody.Mannequin;
                case SpecialKind.Showman: return SpecialBody.Showman;
                // The whistle on its cord has moved from the chest to the lips.
                case SpecialKind.Guard: return phase == SpecialPhase.Alerted ? SpecialBody.GuardWhistle : SpecialBody.Guard;
                case SpecialKind.Cable: return SpecialBody.Cable;
                // Her pole and her baskets are things of their own, see PorterLoad.
                case SpecialKind.Porter: return SpecialBody.Porter;
                default: throw new ArgumentOutOfRangeException(nameof(kind));
            }
        }

        /// <summary>
        /// How bright the red, green and blue lamps of the speaker are: each colour jumps up on its own beat of the music
        /// (120 a minute) and fades. Never faster than twice a second. calm: 1 with "reduce flashes", then they only glow.
        /// </summary>
        public static Vector3 Lamps(float seconds, float calm)
        {
            float Lamp(float beats, float offset) => 0.12f + 0.88f * Mathf.Exp(-3.2f * Mathf.Repeat(beats + offset, 1f));
            var dance = new Vector3(Lamp(seconds * 2f, 0f), Lamp(seconds, 0.5f), Lamp(seconds, 0f));
            return Vector3.Lerp(dance, Vector3.one * 0.45f, calm);
        }

        /// <summary>
        /// The cable thief: X the burns and the meter, Y the bare copper. They swell with the charge and only tremble a little, so
        /// nothing about them is a flash. calm: with "reduce flashes" they do not even tremble.
        /// </summary>
        public static Vector3 Copper(float charge, float seconds, bool calm)
        {
            float tremble = calm ? 0.8f : 1f + 0.1f * Mathf.Sin(seconds * 47f) * Mathf.Sin(seconds * 17f);
            return new Vector3(0.4f + 0.75f * charge * charge, 0.55f + 1.1f * charge, 0f) * tremble;
        }

        /// <summary>Beats a second of the music of the last stand, 144 a minute.</summary>
        public const float BossBeats = 2.4f;

        /// <summary>
        /// The bulbs of the showman and his cart: X and Y are two groups that take turns with every beat, Z are those that stay
        /// on. While he is shorted all of them sputter, two or three times a second and never evenly. calm: with "reduce flashes" they only glow.
        /// </summary>
        public static Vector3 BossLamps(float seconds, bool calm, bool shorted)
        {
            if (calm) return Vector3.one * (shorted ? 0.18f : 0.5f);
            if (shorted)
            {
                float beat = seconds * 2.6f, step = Mathf.Floor(beat), odd = Mathf.Repeat(Mathf.Sin(step * 12.99f) * 437.58f, 1f);
                return Vector3.one * (0.05f + 1.1f * odd * Mathf.Exp(-6f * (beat - step)));
            }
            float at = Mathf.Repeat(seconds * BossBeats * 0.5f, 1f);
            float one = 0.22f + 0.78f * Mathf.Exp(-3f * at), other = 0.22f + 0.78f * Mathf.Exp(-3f * Mathf.Repeat(at + 0.5f, 1f));
            return new Vector3(one, other, 0.75f);
        }

#if UNITY_EDITOR
        public void WriteBoss(BossArt boss) => _boss = boss;

        public void WriteProps(Material arc, PorterArt porter, Mesh[] decoy, Material decoyMaterial)
        {
            _arc = arc;
            _porter = porter;
            _decoy = decoy;
            _decoyMaterial = decoyMaterial;
        }

        public void Write(ZombieAnimationAsset[] bodies, Material[] materials, Mesh[] looseHelmet, Material looseHelmetMaterial, Material contactShadow, Material stunWave)
        {
            _bodies = bodies;
            _materials = materials;
            _looseHelmet = looseHelmet;
            _looseHelmetMaterial = looseHelmetMaterial;
            _contactShadow = contactShadow;
            _stunWave = stunWave;
        }
#endif
    }
}
