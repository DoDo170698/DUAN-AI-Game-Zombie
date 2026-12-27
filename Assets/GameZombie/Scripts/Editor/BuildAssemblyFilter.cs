using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;

namespace GameZombie.Editor
{
    /// <summary>Keeps what packages bring for the Editor only out of the game: the MCP bridge and test assemblies.</summary>
    internal sealed class BuildAssemblyFilter : IFilterBuildAssemblies
    {
        public int callbackOrder => 0;

        public string[] OnFilterAssemblies(BuildOptions buildOptions, string[] assemblies) =>
            assemblies.Where(path => !IsUnwanted(Path.GetFileNameWithoutExtension(path))).ToArray();

        internal static bool IsUnwanted(string name) =>
            name.StartsWith("MCPForUnity", StringComparison.Ordinal) || name.EndsWith(".Tests", StringComparison.Ordinal) ||
            name.Contains(".Tests.");
    }
}
