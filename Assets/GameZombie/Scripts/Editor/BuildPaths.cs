using System;
using System.IO;
using UnityEditor;

namespace GameZombie.Editor
{
    internal static class BuildPaths
    {
        public const string Root = "Assets/GameZombie";
        public const string Config = Root + "/Config";
        public const string Materials = Root + "/Art/Materials";
        public const string Meshes = Root + "/Art/Meshes";
        public const string Prefabs = Root + "/Prefabs";
        public const string Scenes = Root + "/Scenes";
        public const string UI = Root + "/UI";
        public const string LevelScene = Scenes + "/Level_M1.unity";
        public const string PerfScene = Scenes + "/PerfHorde.unity";

        public static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        public static T Load<T>(string path) where T : UnityEngine.Object
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            return asset != null ? asset : throw new InvalidOperationException("Missing asset: " + path);
        }

        /// <summary>Assigns a private serialized field; throws when the name is wrong.</summary>
        public static void Assign(UnityEngine.Object owner, string field, params UnityEngine.Object[] values)
        {
            var serialized = new SerializedObject(owner);
            SerializedProperty property = serialized.FindProperty(field)
                ?? throw new InvalidOperationException(owner.GetType().Name + " has no serialized field " + field);
            if (property.isArray)
            {
                property.arraySize = values.Length;
                for (int i = 0; i < values.Length; i++) property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            }
            else property.objectReferenceValue = values[0];
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void AssignInt(UnityEngine.Object owner, string field, int value)
        {
            var serialized = new SerializedObject(owner);
            serialized.FindProperty(field).intValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
