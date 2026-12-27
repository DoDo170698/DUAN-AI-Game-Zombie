using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>04-game-design.md of the roguelite run, section 6.5. Lists hold one number for each stage of the fight.</summary>
    [Serializable]
    public sealed class BossConfig : ICheckedConfig
    {
        public const int Stages = 3;

        /// <summary>Off keeps the last stand as it was. Without the roguelite rules there is no boss either.</summary>
        [field: SerializeField] public bool enabled { get; internal set; }
        /// <summary>Zombies alive at once while the boss is there.</summary>
        [field: SerializeField] public int bossMaxAlive { get; internal set; } = 90;

        // Arrival
        /// <summary>In a match on its own: what there is to fight before the call, see <see cref="LeftBehind"/>. In a run every stage has its own number.</summary>
        [field: SerializeField] [MayBeZero] public int wayZombies { get; internal set; } = 100;
        /// <summary>With the call everybody gets at least this share of the ammunition he can carry, as in a safe room.</summary>
        [field: SerializeField] [MayBeZero] public float callAmmoShare { get; internal set; } = 0.7f;
        /// <summary>From the call to the moment he drives in.</summary>
        [field: SerializeField] [MayBeZero] public float arrivalDelaySeconds { get; internal set; } = 4f;
        /// <summary>He stands at the entrance and turns the music up before he comes.</summary>
        [field: SerializeField] [MayBeZero] public float arrivalSeconds { get; internal set; } = 3f;

        // Body
        public IReadOnlyList<int> speakerHealth { get => _speakerHealth; internal set => _speakerHealth = value?.ToArray(); }
        [SerializeField] private int[] _speakerHealth = { 2000, 2000, 2000 };
        public IReadOnlyList<float> speed { get => _speed; internal set => _speed = value?.ToArray(); }
        [SerializeField] private float[] _speed = { 2.8f, 3.2f, 3.8f };
        /// <summary>With the cart behind him he does not turn on the spot.</summary>
        [field: SerializeField] public float turnSpeedDeg { get; internal set; } = 150f;
        /// <summary>He stops this far from the one he follows.</summary>
        [field: SerializeField] public float closestDistance { get; internal set; } = 2.5f;
        /// <summary>What a hit on the open speaker counts while he is shorted, and what it counts otherwise. It only ever breaks while he is.</summary>
        [field: SerializeField] public float shortedDamageScale { get; internal set; } = 0.65f;
        [field: SerializeField] [MayBeZero] public float shieldedDamageScale { get; internal set; } = 0.03f;
        /// <summary>He comes to as soon as the speaker has lost this share of its health, so that nobody can skip a part of the fight.</summary>
        [field: SerializeField] public float shortedMaxShare { get; internal set; } = 0.6f;
        /// <summary>Half boxes of ammunition that fall out of a broken speaker. There are places for four on the ground at once.</summary>
        [field: SerializeField] [MayBeZero] public int speakerAmmoDrops { get; internal set; } = 2;

        // Wave
        [field: SerializeField] public float waveAngle { get; internal set; } = 90f;
        [field: SerializeField] public float waveRange { get; internal set; } = 8f;
        /// <summary>He winds up when somebody is this near, so that stepping back is not always enough.</summary>
        [field: SerializeField] public float waveTriggerRange { get; internal set; } = 6.5f;
        [field: SerializeField] public int waveDamage { get; internal set; } = 20;
        /// <summary>How far it throws somebody.</summary>
        [field: SerializeField] [MayBeZero] public float wavePushDistance { get; internal set; } = 4f;
        [field: SerializeField] public float wavePushSeconds { get; internal set; } = 0.4f;
        [field: SerializeField] public float waveWarningSeconds { get; internal set; } = 0.7f;
        public IReadOnlyList<float> waveInterval { get => _waveInterval; internal set => _waveInterval = value?.ToArray(); }
        [SerializeField] private float[] _waveInterval = { 7f, 6f, 6f };
        /// <summary>Waves in a row, and the time between them.</summary>
        public IReadOnlyList<int> waveCount { get => _waveCount; internal set => _waveCount = value?.ToArray(); }
        [SerializeField] private int[] _waveCount = { 1, 1, 2 };
        [field: SerializeField] public float waveGapSeconds { get; internal set; } = 0.6f;
        /// <summary>For somebody with the card C04.</summary>
        [field: SerializeField] public float waveBarefootScale { get; internal set; } = 1.5f;

        // Chorus
        /// <summary>From the end of his arrival to the first one. After a speaker broke the next one is never further away than this either.</summary>
        [field: SerializeField] [MayBeZero] public float firstChorusSeconds { get; internal set; } = 12f;
        /// <summary>For all six. He calls as many as he thinks he needs, see <see cref="chorusShare"/>.</summary>
        public IReadOnlyList<int> chorusSize { get => _chorusSize; internal set => _chorusSize = value?.ToArray(); }
        [SerializeField] private int[] _chorusSize = { 36, 45, 54 };
        /// <summary>Part of it by the number of survivors he counts, from one to six. Whoever lies on the ground or has kept quiet does not count.</summary>
        public IReadOnlyList<float> chorusShare { get => _chorusShare; internal set => _chorusShare = value?.ToArray(); }
        [SerializeField] private float[] _chorusShare = { 0.25f, 0.25f, 0.25f, 0.45f, 0.65f, 1f };
        /// <summary>How long he counts somebody after the last sound.</summary>
        [field: SerializeField] public float chorusHeardSeconds { get; internal set; } = 30f;
        /// <summary>At the end of a run the team brings twice as many cards as to a single match. So many times larger is his chorus then.</summary>
        [field: SerializeField] public float runChorusScale { get; internal set; } = 1.04f;
        public IReadOnlyList<float> chorusInterval { get => _chorusInterval; internal set => _chorusInterval = value?.ToArray(); }
        [SerializeField] private float[] _chorusInterval = { 40f, 35f, 30f };
        /// <summary>Helmets that come with it.</summary>
        [MayBeZero] public IReadOnlyList<int> chorusHelmets { get => _chorusHelmets; internal set => _chorusHelmets = value?.ToArray(); }
        [SerializeField] private int[] _chorusHelmets = { 0, 0, 1 };

        // Circles
        [field: SerializeField] public float circleRadius { get; internal set; } = 5f;
        [field: SerializeField] public float switchHoldSeconds { get; internal set; } = 2f;
        [field: SerializeField] public float circlePoweredSeconds { get; internal set; } = 10f;
        [field: SerializeField] [MayBeZero] public float circleCooldownSeconds { get; internal set; } = 20f;
        /// <summary>All of them hang on one fuse: while one has power or cools down, no other can be switched on.</summary>
        [field: SerializeField] public bool circlesShareFuse { get; internal set; } = true;
        /// <summary>The one that was used rests this much longer than the others, so that the fight does not stay in one place.</summary>
        [field: SerializeField] [MayBeZero] public float circleRestSeconds { get; internal set; } = 15f;
        /// <summary>Circles that are burnt for good by then.</summary>
        [MayBeZero] public IReadOnlyList<int> burntCircles { get => _burntCircles; internal set => _burntCircles = value?.ToArray(); }
        [SerializeField] private int[] _burntCircles = { 0, 0, 1 };
        [field: SerializeField] public float shortedSeconds { get; internal set; } = 8f;
        /// <summary>After this long without a circle the nearest one is pointed out.</summary>
        [field: SerializeField] public float hintAfterSeconds { get; internal set; } = 45f;

        // Hearing
        /// <summary>
        /// How long a sound stays in his ears. Longer than the pause between two whistles, so that one survivor can keep him.
        /// </summary>
        [field: SerializeField] public float hearingWindowSeconds { get; internal set; } = 3.5f;
        [field: SerializeField] [MayBeZero] public float shoutScale { get; internal set; } = 1.5f;
        [field: SerializeField] [MayBeZero] public float gunshotScale { get; internal set; } = 0.5f;
        /// <summary>Somebody else has to be louder by this share to draw it away.</summary>
        [field: SerializeField] [MayBeZero] public float louderMargin { get; internal set; } = 0.2f;
        /// <summary>After this long without a sound it goes for the nearest one.</summary>
        [field: SerializeField] public float silenceSeconds { get; internal set; } = 6f;

        // A long fight, and the end
        [field: SerializeField] public float overtimeSeconds { get; internal set; } = 240f;
        [field: SerializeField] public float overtimeStepSeconds { get; internal set; } = 30f;
        /// <summary>Share added to the chorus with every step.</summary>
        [field: SerializeField] [MayBeZero] public float overtimeSizeStep { get; internal set; } = 0.25f;
        /// <summary>For every zombie, once the music is off.</summary>
        [field: SerializeField] [MayBeZero] public float deathStunSeconds { get; internal set; } = 5f;
        /// <summary>The bus takes this long to get here once he is dead.</summary>
        [field: SerializeField] [MayBeZero] public float rescueDelaySeconds { get; internal set; } = 7f;

        internal BossConfig Copy() => (BossConfig)MemberwiseClone();

        void ICheckedConfig.Check(string path, List<string> errors)
        {
            void OnePerStage(string name, int count)
            {
                if (count != Stages) errors.Add(path + "." + name + " must hold " + Stages + " entries.");
            }
            OnePerStage(nameof(speakerHealth), speakerHealth.Count);
            OnePerStage(nameof(speed), speed.Count);
            OnePerStage(nameof(waveInterval), waveInterval.Count);
            OnePerStage(nameof(waveCount), waveCount.Count);
            OnePerStage(nameof(chorusSize), chorusSize.Count);
            OnePerStage(nameof(chorusInterval), chorusInterval.Count);
            OnePerStage(nameof(chorusHelmets), chorusHelmets.Count);
            OnePerStage(nameof(burntCircles), burntCircles.Count);
            if (chorusShare.Count != MatchSimulation.TeamSize) errors.Add(path + ".chorusShare must hold " + MatchSimulation.TeamSize + " entries.");
            for (int i = 0; i < waveInterval.Count; i++)
                ConfigValidator.Ordered(path + ".waveInterval[" + i + "]", waveWarningSeconds, waveInterval[i], errors);
            ConfigValidator.Ordered(path + ".waveAngle", waveAngle, 360f, errors);
            ConfigValidator.Ordered(path + ".waveTriggerRange", waveTriggerRange, waveRange, errors);
            ConfigValidator.Ordered(path + ".closestDistance", closestDistance, circleRadius, errors);
            ConfigValidator.Ordered(path + ".shieldedDamageScale", shieldedDamageScale, shortedDamageScale, errors);
            ConfigValidator.Ordered(path + ".shortedMaxShare", shortedMaxShare, 1f, errors);
            ConfigValidator.Ordered(path + ".callAmmoShare", callAmmoShare, 1f, errors);
        }
    }
}
