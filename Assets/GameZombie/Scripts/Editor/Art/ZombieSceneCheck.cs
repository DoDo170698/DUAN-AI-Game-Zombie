using GameZombie.Client;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GameZombie.Editor
{
    /// <summary>A player is never built from a scene that was not rebuilt after its zombies or effects changed.</summary>
    internal sealed class ZombieSceneCheck : IProcessSceneWithReport
    {
        public int callbackOrder => 0;

        public void OnProcessScene(Scene scene, BuildReport report)
        {
            // Entering play mode comes here too, without a report; the components speak up themselves then.
            if (report == null) return;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (ZombieRenderer zombies in root.GetComponentsInChildren<ZombieRenderer>(true)) Require(zombies.IsWired, scene, zombies);
                foreach (CombatVfx vfx in root.GetComponentsInChildren<CombatVfx>(true)) Require(vfx.IsWired, scene, vfx);
            }
        }

        private static void Require(bool wired, Scene scene, Component part)
        {
            if (!wired) throw new BuildFailedException(scene.path + ": " + part.GetType().Name + " lacks its assets. Run GameZombie/Build All Content first.");
        }
    }
}
