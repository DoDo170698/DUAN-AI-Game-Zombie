using UnityEngine;

namespace GameZombie.Editor
{
    /// <summary>The merged meshes of a dressed stage lie under this in one file. Binary, because the same meshes as text take five times the room in Git.</summary>
    [PreferBinarySerialization]
    internal sealed class DressMeshes : ScriptableObject
    {
    }
}
