using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace GameZombie.Editor
{
    public static class PlayerBuilder
    {
        public static void BuildWindows() => Build("Builds/Windows/GameZombie.exe", BuildOptions.None);

        /// <summary>For reading profiler counters, such as GC allocation per frame, that a release player does not have.</summary>
        public static void BuildWindowsDevelopment() => Build("Builds/WindowsDev/GameZombie.exe", BuildOptions.Development);

        private static void Build(string output, BuildOptions options)
        {
            CreditsBuilder.Build();
            string[] scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray();
            if (scenes.Length == 0) throw new InvalidOperationException("No scenes to build. Run ProjectBuilder.BuildAll first.");
            // AC-36: nothing without a licence row leaves this machine.
            AssetLedgerAudit.Run();
            EnvBake.RequireCurrent(scenes);
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes, locationPathName = output, target = BuildTarget.StandaloneWindows64,
                targetGroup = BuildTargetGroup.Standalone, options = options
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException("Build " + report.summary.result + " with " + report.summary.totalErrors + " errors.");
            CreditsBuilder.CopyLicences(Path.GetDirectoryName(output));
            Debug.Log("Built " + output + ", " + report.summary.totalSize / (1024 * 1024) + " MB.");
        }
    }
}
