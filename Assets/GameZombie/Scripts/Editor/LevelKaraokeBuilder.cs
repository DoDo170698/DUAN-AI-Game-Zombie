using System;
using System.Collections.Generic;
using System.Linq;
using GameZombie.Host;
using GameZombie.Sim;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

namespace GameZombie.Editor
{
    /// <summary>
    /// The rooms to sing in. A piece hangs two empty objects into each, and they are all that this reads: KaraokeSwitch_n where
    /// the hand goes, with its Z axis towards whoever stands before it, and KaraokeLoudspeaker_n in the middle of the box. They
    /// belong to the environment, so they are there whether it was built again or kept with its light. The rest is measured on
    /// the NavMesh.
    /// </summary>
    internal static class LevelKaraokeBuilder
    {
        internal const string Switch = "KaraokeSwitch_", Speaker = "KaraokeLoudspeaker_";
        /// <summary>LevelValidator lets no more pass.</summary>
        internal const int Most = 8;
        /// <summary>Arm's length, how far the floor may be from there, and how far into the room the zombies run.</summary>
        private const float Arm = 0.75f, Slack = 0.7f, Deepest = 2.6f;

        public static void Add(LevelDefinition level, Transform root)
        {
            Dictionary<string, Transform> marks = root.gameObject.scene.GetRootGameObjects().SelectMany(o => o.GetComponentsInChildren<Transform>(true))
                .Where(t => t.name.StartsWith(Switch, StringComparison.Ordinal) || t.name.StartsWith(Speaker, StringComparison.Ordinal)).GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.First());
            var sets = new List<KaraokeDef>();
            for (int n = 1; n <= Most; n++)
            {
                bool hasSwitch = marks.TryGetValue(Switch + n, out Transform hand), hasSpeaker = marks.TryGetValue(Speaker + n, out Transform speaker);
                if (!hasSwitch && !hasSpeaker) continue;
                if (!hasSwitch || !hasSpeaker) Debug.LogWarning("Karaoke " + n + " has no " + (hasSwitch ? Speaker : Switch) + n + " and stays silent.");
                else if (TryMeasure(hand, speaker, out KaraokeDef set))
                {
                    set.Id = sets.Count;
                    sets.Add(set);
                }
                else Debug.LogWarning("Karaoke " + n + ": there is no floor before the switch at " + hand.position + ", so it stays silent.");
            }
            level.Karaoke = sets.ToArray();
            EditorUtility.SetDirty(level);
            if (sets.Count > 0) Debug.Log("Karaoke sets in the level: " + sets.Count);
        }

        private static bool TryMeasure(Transform hand, Transform speaker, out KaraokeDef set)
        {
            set = default;
            Vector3 front = LevelRogueBuilder.Flat(hand.forward).normalized;
            if (!NavMesh.SamplePosition(LevelRogueBuilder.Flat(hand.position) + front * Arm, out NavMeshHit stand, Slack, NavMesh.AllAreas)) return false;
            // The middle of the free floor ahead: the sofas are on the other side of the room.
            float free = NavMesh.Raycast(stand.position, stand.position + front * (Deepest * 2f), out NavMeshHit edge, NavMesh.AllAreas) ? edge.distance : Deepest * 2f;
            set = new KaraokeDef
            {
                Switch = hand.position, Speaker = speaker.position, Stand = LevelRogueBuilder.Flat(stand.position), Room = LevelRogueBuilder.Flat(stand.position + front * (free * 0.5f))
            };
            return true;
        }
    }
}
