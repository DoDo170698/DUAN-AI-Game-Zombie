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
        public static void BuildWindows() => Build("Builds/Windows/DeadWayOut.exe", BuildOptions.None);

        /// <summary>For reading profiler counters, such as GC allocation per frame, that a release player does not have.</summary>
        public static void BuildWindowsDevelopment() => Build("Builds/WindowsDev/DeadWayOut.exe", BuildOptions.Development);

        /// <summary>
        /// One app for Intel and Apple processors. Needs "Mac Build Support (Mono)" in the Editor and a start with -buildTarget OSXUniversal, see
        /// tools/build-mac.cmd. What macOS wants on top, a signature and the rights in Info.plist, comes from tools/pack-mac.py.
        /// </summary>
        public static void BuildMac()
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, BuildTarget.StandaloneOSX)) throw new InvalidOperationException("This Editor has no Mac Build Support (Mono).");
            // The type lives in the module, so it is not there for whoever opens the project without it.
            System.Reflection.PropertyInfo architecture = Type.GetType("UnityEditor.OSXStandalone.UserBuildSettings, UnityEditor.OSXStandalone.Extensions")?.GetProperty("architecture");
            if (architecture == null) throw new InvalidOperationException("The macOS module has no setting for the architecture any more.");
            architecture.SetValue(null, Enum.Parse(architecture.PropertyType, "x64ARM64"));
            ProjectSetup.ApplyMac();
            Build("Builds/macOS/DeadWayOut.app", BuildOptions.None, BuildTarget.StandaloneOSX);
        }

        private static void Build(string output, BuildOptions options, BuildTarget target = BuildTarget.StandaloneWindows64)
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
                scenes = scenes, locationPathName = output, target = target,
                targetGroup = BuildTargetGroup.Standalone, options = options
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException("Build " + report.summary.result + " with " + report.summary.totalErrors + " errors.");
            // Unity calls it a success when the shader compiler was cut off, for lack of memory for example. The player then draws that thing wrong or not at all.
            string[] broken = report.steps.SelectMany(step => step.messages).Select(message => message.content).Where(text => text.StartsWith("Shader error in", StringComparison.Ordinal)).ToArray();
            if (broken.Length > 0) throw new InvalidOperationException("The build lacks shader variants, build again:\n" + string.Join("\n", broken));
            CreditsBuilder.CopyLicences(Path.GetDirectoryName(output));
            Debug.Log("Built " + output + ", " + report.summary.totalSize / (1024 * 1024) + " MB.");
        }
    }
}
