using System;
using UnityEditor;
using UnityEngine;

namespace GameZombie.Editor
{
    /// <summary>Every set of pictures that is looked at before an exe is made, with one start of the Editor. For batch mode, but it needs a graphics device.</summary>
    public static class AllShots
    {
        public static void Run()
        {
            int failed = 0;
            foreach ((string name, Action take) in new (string, Action)[]
            {
                ("the poses of the horde", ZombiePoseShots.Capture), ("the cable thief and the porter", SpecialShots.Capture),
                ("the view of the player", ViewModelPreview.Run), ("the survivors", SurvivorPreview.Run)
            })
            {
                double start = EditorApplication.timeSinceStartup;
                try
                {
                    take();
                    Debug.Log($"All shots: {name}, {EditorApplication.timeSinceStartup - start:0} s.");
                }
                catch (Exception e)
                {
                    failed++;
                    Debug.LogError($"All shots: {name} failed: {e}");
                }
            }
            // One set that fails must not take the others along, but the turn has to know.
            if (failed > 0 && Application.isBatchMode) EditorApplication.Exit(3);
        }
    }
}
