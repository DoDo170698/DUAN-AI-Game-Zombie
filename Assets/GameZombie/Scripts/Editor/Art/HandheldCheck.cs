using System.Linq;
using UnityEditor;
using UnityEngine;

namespace GameZombie.Editor
{
    /// <summary>In the copy only: the weapon materials get their shader without rebuilding the weapons.</summary>
    internal static class HandheldCheck
    {
        public static void Run()
        {
            var shader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/GameZombie/Art/Shaders/Weapons/GZ_HandheldLit.shader");
            foreach (string path in AssetDatabase.FindAssets("t:Material", new[] { "Assets/GameZombie/Art/Weapons" }).Select(AssetDatabase.GUIDToAssetPath))
            {
                var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (!path.Contains("M_Arms_FP") && !path.Contains("M_Weapon_")) continue;
                material.shader = shader;
                for (int pass = 0; pass < material.passCount; pass++) ShaderUtil.CompilePass(material, pass, true);
                Debug.Log("Handheld " + path + " passes " + material.passCount + " " + string.Join(",", material.shaderKeywords));
            }
            foreach (string name in new[] { "Weapons/GZ_HandheldLit", "Zombie/GZ_ZombieLit", "Zombie/GZ_StageCircle" })
            {
                var one = AssetDatabase.LoadAssetAtPath<Shader>("Assets/GameZombie/Art/Shaders/" + name + ".shader");
                Debug.Log("Handheld shader " + name + " errors: " + string.Join(" / ", ShaderUtil.GetShaderMessages(one).Select(m => m.severity + " " + m.message + " line " + m.line)));
            }
            AssetDatabase.SaveAssets();
        }
    }
}
