#if QA_PAIRS
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GameZombie.Client;
using GameZombie.Host;
using GameZombie.Sim;
using UnityEngine;
using UnityEngine.AI;

namespace GameZombie.Qa
{
    /// <summary>
    /// For the quiet machine. The three views of AC-29 all lie in Level_M1, so they never see the streets of a run. 5.5 hangs cables, washing and
    /// dirt into every one of them, and four of them are new: what does the longest street of each cost at High, with a hundred hunters in it?
    /// </summary>
    public sealed partial class QaAgent
    {
        private IEnumerator StreetsFullOfZombies()
        {
            const int hunters = 100;
            const float warm = 3f, measured = 9f;
            yield return Until(() => Shell != null && !Shell.IsLoading, LoadTimeout, "the game");
            var scenes = new SortedDictionary<string, RunCarry>(StringComparer.Ordinal);
            for (ulong run = 1; run <= 600; run++)
                for (int stage = 0; stage < Stages; stage++)
                    for (int choices = 0; choices < 1 << stage; choices++)
                    {
                        var carry = new RunCarry { RunSeed = run, Stage = (byte)stage, Choices = (byte)choices };
                        string scene = RunDirector.SceneFor(RunStage.Of(carry).Plan(Shell.Config.Run));
                        if (!scenes.ContainsKey(scene)) scenes[scene] = carry;
                    }
            GraphicsTier usual = Shell.Settings.Current.qualityTier;
            var rows = new List<object>();
            var slow = new List<string>();
            foreach (KeyValuePair<string, RunCarry> scene in scenes)
            {
                yield return PlayStage(scene.Value, 1, quietBots: false, noZombies: true, safe: true);
                float most = 0f;
                foreach (RouteNode node in View.Level.Route)
                {
                    if (!FindRoom(node.Position, 5f, 28f, out Vector3 spot, out float yaw)) continue;
                    float free = Free(spot, yaw, 28f, GateMask());
                    if (free <= most) continue;
                    (most, _room, _roomYaw) = (free, spot, yaw);
                }
                Put(_me, _room);
                for (int id = 1; id < View.SurvivorCount; id++) Put(id, _room + Quaternion.Euler(0f, _roomYaw + (id - 3) * 40f, 0f) * Vector3.forward * 2f);
                yield return Face(_roomYaw);
                GraphicsTierApplier.Apply(GraphicsTier.High);
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = -1;
                var street = new List<ZombieHandle>();
                var times = new List<float>();
                int fewest = int.MaxValue, added = 0;
                float began = Now, next = 0f;
                while (Now - began < warm + measured)
                {
                    if (Now >= next)
                    {
                        next = Now + 0.25f;
                        street.RemoveAll(z => !Alive(z));
                        if (Now - began > warm) fewest = Mathf.Min(fewest, street.Count);
                        // Whoever has been shot is replaced farther away, so the street stays as full as it was.
                        for (int i = street.Count; i < hunters; i++, added++)
                        {
                            Vector3 at = Ahead(Mathf.Lerp(9f, Mathf.Max(12f, most - 1f), added * 0.618f % 1f), ((added * 7) % 9 - 4) * 0.9f);
                            if (NavMesh.SamplePosition(at, out NavMeshHit on, 2f, GateMask())) street.Add(NewZombie(on.position, _roomYaw + 180f, added, _room));
                        }
                    }
                    yield return null;
                    if (Now - began > warm) times.Add(Time.unscaledDeltaTime * 1000f);
                }
                times.Sort();
                float mean = times.Average(), low = 1000f / times.Skip(times.Count - Mathf.Max(1, times.Count / 100)).Average();
                rows.Add(new Map
                {
                    ["street"] = scene.Key, ["fps"] = 1000f / mean, ["1 % low fps"] = low, ["ms"] = mean, ["pictures"] = times.Count, ["fewest zombies"] = fewest, ["free metres"] = most,
                    ["render scale"] = GraphicsTierApplier.RenderScale, ["size"] = Screen.width + "x" + Screen.height
                });
                if (1000f / mean < 60f || low < 45f) slow.Add(scene.Key + " " + (1000f / mean).ToString("0") + " / " + low.ToString("0"));
                yield return Shot("street-" + scene.Key, 0f);
                NoZombies();
            }
            GraphicsTierApplier.Apply(usual);
            _here["streets"] = rows;
            Check("PF streets", "the longest street of every stage at High, with " + hunters + " hunters: 60 pictures a second, the slowest hundredth 45", slow.Count == 0 && rows.Count >= 8, slow);
        }
    }
}
#endif
