using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using GameZombie.Host;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;

namespace GameZombie.Tests
{
    public class ArchitectureTests
    {
        [Serializable] private sealed class Asmdef { public string name = ""; public string[] references = new string[0]; }

        private static string Root => Path.Combine(Application.dataPath, "GameZombie");
        private static Asmdef Read(string path) => JsonUtility.FromJson<Asmdef>(File.ReadAllText(Path.Combine(Root, path)));

        [Test]
        public void AC05_SimAsmdefReferencesNothing()
        {
            Asmdef sim = Read("Scripts/Sim/GameZombie.Sim.asmdef");
            Assert.AreEqual("GameZombie.Sim", sim.name);
            CollectionAssert.IsEmpty(sim.references);
        }

        [Test]
        public void HostAsmdefDoesNotSeeClientOrInput()
        {
            CollectionAssert.AreEquivalent(new[] { "GameZombie.Sim", "Unity.AI.Navigation" },
                Read("Scripts/Host/GameZombie.Host.asmdef").references);
        }

        /// <summary>The network layer knows no transport, no scene and no simulation internals.</summary>
        [Test]
        public void NetSeesOnlyThePublicSimulation()
        {
            CollectionAssert.AreEqual(new[] { "GameZombie.Sim" }, Read("Scripts/Net/GameZombie.Net.asmdef").references);
            string[] unexpected = typeof(GameZombie.Net.NetHost).Assembly.GetReferencedAssemblies().Select(a => a.Name)
                .Where(n => n != "GameZombie.Sim" && n != "UnityEngine.CoreModule" && n != "mscorlib" && n != "netstandard" && n != "System" && !n.StartsWith("System.")).ToArray();
            CollectionAssert.IsEmpty(unexpected);
        }

        [Test]
        public void AC05_CompiledSimUsesOnlyCoreModule()
        {
            string[] allowed = { "mscorlib", "netstandard", "UnityEngine.CoreModule" };
            string[] unexpected = typeof(SurvivorState).Assembly.GetReferencedAssemblies().Select(a => a.Name)
                .Where(n => !allowed.Contains(n) && n != "System" && !n.StartsWith("System.")).ToArray();
            CollectionAssert.IsEmpty(unexpected);
        }

        [Test]
        public void AC05_SimSourceAvoidsForbiddenApis()
        {
            var forbidden = new Regex(@"\b(MonoBehaviour|ScriptableObject|GameObject|Physics|NavMesh|NavMeshAgent|HumanBrain|InputSystem)\b" +
                                      @"|\bTime\s*\.|\bDebug\s*\.\s*Log|(UnityEngine|System)\.Random\b|\bnew\s+Random\b|(?<![\w.])Random\s*\.");
            string[] files = Directory.GetFiles(Path.Combine(Root, "Scripts/Sim"), "*.cs", SearchOption.AllDirectories);
            Assert.Greater(files.Length, 10);
            foreach (string file in files)
            {
                string code = Regex.Replace(File.ReadAllText(file), @"//[^\n]*|/\*.*?\*/", "", RegexOptions.Singleline);
                Match match = forbidden.Match(code);
                Assert.IsFalse(match.Success, Path.GetFileName(file) + " uses " + match.Value);
            }
        }

        [Test]
        public void AC05_BodyCodeDoesNotKnowAnyBrainClass()
        {
            foreach (string folder in new[] { "Survivors", "Combat" })
            foreach (string file in Directory.GetFiles(Path.Combine(Root, "Scripts/Sim", folder), "*.cs"))
                if (Path.GetFileName(file) != "SurvivorBrain.cs")
                    Assert.IsFalse(Regex.IsMatch(File.ReadAllText(file), @"\b(BotBrain|HumanBrain|IdleBrain)\b"), file);
        }

        [Test]
        public void AC06_ClientHasNoAccessToSimInternals()
        {
            string[] friends = typeof(SurvivorState).Assembly.GetCustomAttributes<InternalsVisibleToAttribute>()
                .Select(a => a.AssemblyName).ToArray();
            CollectionAssert.AreEquivalent(
                new[] { "GameZombie.Host", "GameZombie.Tests.EditMode", "GameZombie.Tests.PlayMode" }, friends);
            foreach (Type writer in new[] { typeof(MatchSimulation), typeof(SimContext), typeof(IDamageService), typeof(IZombieHorde), typeof(INoiseBus) })
                Assert.IsFalse(writer.IsPublic, writer.Name);
        }

        [Test]
        public void AC06_ViewsAreReadOnly()
        {
            foreach (Type view in new[] { typeof(IMatchView), typeof(IZombieHordeView) })
            {
                Assert.IsFalse(view.GetProperties().Any(p => p.CanWrite), view.Name);
                foreach (MethodInfo method in view.GetMethods().Where(m => m.ReturnType.IsByRef))
                    Assert.IsTrue(method.ReturnParameter.GetRequiredCustomModifiers().Any(m => m.Name == "InAttribute"),
                        view.Name + "." + method.Name + " returns a writable reference");
            }
        }

        [Test]
        public void AC06_NothingReachableFromTheViewOrConfigAssetsIsWritable()
        {
            Type[] assets = typeof(MatchConfigAsset).Assembly.GetTypes().Where(t => t.Name.EndsWith("ConfigAsset")).ToArray();
            Assert.AreEqual(15, assets.Length);
            var seen = new HashSet<Type>();
            var queue = new Queue<Type>(assets.Append(typeof(IMatchView)));
            var problems = new List<string>();
            while (queue.Count > 0)
            {
                Type type = queue.Dequeue();
                if (type.IsByRef) type = type.GetElementType();
                if (type.IsArray) problems.Add("array of " + type.GetElementType().Name + " is exposed");
                foreach (Type argument in type.GetGenericArguments()) queue.Enqueue(argument);
                if (type.Namespace == null || !type.Namespace.StartsWith("GameZombie") || type.IsEnum || !seen.Add(type)) continue;

                const BindingFlags own = BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly;
                foreach (PropertyInfo property in type.GetProperties(own))
                {
                    if (!type.IsValueType && property.GetSetMethod() != null) problems.Add(type.Name + "." + property.Name + " has a public setter");
                    queue.Enqueue(property.PropertyType);
                }
                foreach (FieldInfo field in type.GetFields(own))
                {
                    if (!type.IsValueType && !field.IsInitOnly) problems.Add(type.Name + "." + field.Name + " is a writable field");
                    queue.Enqueue(field.FieldType);
                }
                foreach (MethodInfo method in type.GetMethods(own)) queue.Enqueue(method.ReturnType);
            }
            CollectionAssert.IsEmpty(problems);
            CollectionAssert.IsSubsetOf(new[] { typeof(LevelData), typeof(MatchConfig), typeof(WeaponConfig), typeof(GearConfig), typeof(TechConfig) }, seen);
        }

        [Test]
        public void NetworkStructsAreBlittable()
        {
            Assert.IsFalse(RuntimeHelpers.IsReferenceOrContainsReferences<SurvivorCommand>());
            Assert.IsFalse(RuntimeHelpers.IsReferenceOrContainsReferences<GameplayEvent>());
            Assert.IsFalse(RuntimeHelpers.IsReferenceOrContainsReferences<SurvivorState>());
            Assert.IsFalse(RuntimeHelpers.IsReferenceOrContainsReferences<ZombieState>());
        }
    }
}
