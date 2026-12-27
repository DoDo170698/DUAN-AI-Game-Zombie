using UnityEditor;
using UnityEngine;

namespace GameZombie.Editor
{
    /// <summary>Placeholder materials and meshes. The graphics seat replaces them in slice 6.</summary>
    public static class ArtBuilder
    {
        private const string Lit = "Universal Render Pipeline/Lit", Unlit = "Universal Render Pipeline/Unlit";
        public const string BoxMesh = BuildPaths.Meshes + "/MS_Box.asset";

        public static void Build()
        {
            BuildPaths.EnsureFolder(BuildPaths.Materials);
            BuildPaths.EnsureFolder(BuildPaths.Meshes);
            SaveMaterial("M_Ground", new Color(0.42f, 0.40f, 0.37f));
            SaveMaterial("M_Wall", new Color(0.72f, 0.62f, 0.42f));
            SaveMaterial("M_Stall", new Color(0.25f, 0.42f, 0.50f));
            SaveMaterial("M_Gun", new Color(0.12f, 0.12f, 0.13f));
            SaveMaterial("M_Stock", new Color(0.33f, 0.20f, 0.11f));
            SaveMaterial("M_Gate", new Color(0.34f, 0.40f, 0.44f));
            SaveMaterial("M_Interactable", new Color(0.95f, 0.75f, 0.15f));
            SaveMaterial("M_Medkit", new Color(0.92f, 0.92f, 0.90f));
            SaveMaterial("M_Ammo", new Color(0.30f, 0.38f, 0.18f));
            SaveMaterial("M_Zone", new Color(0.20f, 0.62f, 0.32f));
            SaveMaterial("M_LampClosed", new Color(1f, 0.10f, 0.06f), Unlit);
            SaveMaterial("M_LampOpen", new Color(0.15f, 1f, 0.25f), Unlit);
            SaveMaterial("M_Flash", new Color(1f, 0.85f, 0.45f), Unlit);
            SaveMaterial("M_Tracer", new Color(1f, 0.90f, 0.60f), Unlit);
            SaveMaterial("M_Blood", new Color(0.35f, 0.02f, 0.02f), Unlit);
            SaveMaterial("M_Dust", new Color(0.62f, 0.57f, 0.48f), Unlit);
            SaveMaterial("M_Hole", new Color(0.05f, 0.05f, 0.05f), Unlit);
            SaveBoxMesh();
        }

        public static Material Material(string name) => BuildPaths.Load<Material>(BuildPaths.Materials + "/" + name + ".mat");

        private static void SaveMaterial(string name, Color color, string shader = Lit)
        {
            string path = BuildPaths.Materials + "/" + name + ".mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find(shader));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetColor("_BaseColor", color);
            if (shader == Lit) material.SetFloat("_Smoothness", 0.1f);
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
        }

        private static void SaveBoxMesh()
        {
            if (AssetDatabase.LoadAssetAtPath<Mesh>(BoxMesh) != null) return;
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Mesh copy = Object.Instantiate(cube.GetComponent<MeshFilter>().sharedMesh);
            Object.DestroyImmediate(cube);
            copy.name = "MS_Box";
            AssetDatabase.CreateAsset(copy, BoxMesh);
        }
    }
}
