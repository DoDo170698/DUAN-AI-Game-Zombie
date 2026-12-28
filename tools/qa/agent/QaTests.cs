#if QA_TESTS
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using GameZombie.Client;
using GameZombie.Host;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace GameZombie.Qa
{
    /// <summary>Runs PlayMode tests that are compiled into the agent inside a copy of the player, while Unity is busy elsewhere.</summary>
    public sealed partial class QaAgent
    {
        private IEnumerator PlayModeTests()
        {
            string[] wanted = (_args.Text("-qa-test") ?? "").Split('|');
            yield return AtMenu();
            foreach (MethodInfo test in typeof(QaAgent).Assembly.GetTypes().SelectMany(t => t.GetMethods()).Where(m => m.GetCustomAttribute<UnityTestAttribute>() != null))
            {
                string method = test.DeclaringType.Name + "." + test.Name;
                if (!wanted.Any(method.Contains)) continue;
                foreach (object[] values in Values(test))
                {
                    string name = method + (values.Length == 0 ? "" : "(" + string.Join(", ", values) + ")");
                    // As in the Editor every test begins without a menu and makes its own.
                    if (Shell != null) Destroy(Shell.gameObject);
                    yield return null;
                    float from = Now;
                    object fixture = Activator.CreateInstance(test.DeclaringType);
                    string message = null;
                    foreach (MethodInfo step in Marked<SetUpAttribute, UnitySetUpAttribute>(test).Append(test))
                        if (message == null) yield return Run(step, fixture, step == test ? values : null, error => message = error);
                    foreach (MethodInfo step in Marked<TearDownAttribute, UnityTearDownAttribute>(test))
                        yield return Run(step, fixture, null, error => message = message ?? error);
                    Check("test", name + " (" + (Now - from).ToString("0.0") + " s)", message == null, message);
                }
            }
            if (Shell == null) SceneManager.LoadScene(GameShell.MenuScene);
            yield return AtMenu();
        }

        private static MethodInfo[] Marked<TPlain, TOverFrames>(MethodInfo test) where TPlain : Attribute where TOverFrames : Attribute =>
            test.DeclaringType.GetMethods().Where(m => m.GetCustomAttribute<TPlain>() != null || m.GetCustomAttribute<TOverFrames>() != null).ToArray();

        /// <summary>One method of a test, over as many frames as it takes. What goes wrong is told, not thrown.</summary>
        private IEnumerator Run(MethodInfo method, object fixture, object[] values, Action<string> failed)
        {
            float height = _args.Number("-qa-height", 0f);
            var stack = new Stack<IEnumerator>();
            bool begun = false;
            while (!begun || stack.Count > 0)
            {
                object current = null;
                // -qa-height 2.6: with another limit for the height of a blow than the build has. A test starts its own match.
                MatchRunner runner = height > 0f ? FindAnyObjectByType<MatchRunner>() : null;
                if (runner != null && runner.Simulation != null) runner.Simulation.Config.Tech.attackMaxHeightDelta = height;
                try
                {
                    if (!begun)
                    {
                        begun = true;
                        if (method.Invoke(fixture, values) is IEnumerator over) stack.Push(over);
                        continue;
                    }
                    if (!stack.Peek().MoveNext())
                    {
                        stack.Pop();
                        continue;
                    }
                    current = stack.Peek().Current;
                }
                catch (Exception error)
                {
                    failed((error is TargetInvocationException ? error.InnerException : error).ToString());
                    yield break;
                }
                if (current is IEnumerator inner) stack.Push(inner);
                else yield return current;
            }
        }

        /// <summary>Every combination of what stands in [Values] before the parameters of a test; one empty list for a test without any.</summary>
        private static object[][] Values(MethodInfo test)
        {
            FieldInfo data = typeof(ValuesAttribute).GetField("data", BindingFlags.Instance | BindingFlags.NonPublic);
            var all = new[] { new object[0] };
            foreach (ParameterInfo parameter in test.GetParameters())
            {
                var choices = (object[])data.GetValue(parameter.GetCustomAttribute<ValuesAttribute>());
                if (choices.Length == 0) choices = parameter.ParameterType == typeof(bool) ? new object[] { true, false } : Enum.GetValues(parameter.ParameterType).Cast<object>().ToArray();
                all = all.SelectMany(some => choices.Select(choice => some.Append(choice).ToArray())).ToArray();
            }
            return all;
        }
    }
}
#endif
