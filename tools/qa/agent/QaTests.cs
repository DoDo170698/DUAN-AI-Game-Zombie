#if QA_TESTS
using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using GameZombie.Host;
using UnityEngine;
using UnityEngine.TestTools;

namespace GameZombie.Qa
{
    /// <summary>Runs PlayMode tests that are compiled into the agent inside a copy of the player, while Unity is busy elsewhere.</summary>
    public sealed partial class QaAgent
    {
        private IEnumerator PlayModeTests()
        {
            string wanted = _args.Text("-qa-test") ?? "";
            float height = _args.Number("-qa-height", 0f);
            foreach (MethodInfo test in typeof(QaAgent).Assembly.GetTypes().SelectMany(t => t.GetMethods()).Where(m => m.GetCustomAttribute<UnityTestAttribute>() != null))
            {
                string name = test.DeclaringType.Name + "." + test.Name;
                if (!name.Contains(wanted)) continue;
                yield return AtMenu();
                float from = Now;
                object fixture = Activator.CreateInstance(test.DeclaringType);
                var run = (IEnumerator)test.Invoke(fixture, null);
                string message = null;
                var stack = new System.Collections.Generic.Stack<IEnumerator>();
                stack.Push(run);
                while (stack.Count > 0 && message == null)
                {
                    object current = null;
                    // -qa-height 2.6: with another limit for the height of a blow than the build has. A test starts its own match.
                    MatchRunner runner = height > 0f ? FindAnyObjectByType<MatchRunner>() : null;
                    if (runner != null && runner.Simulation != null) runner.Simulation.Config.Tech.attackMaxHeightDelta = height;
                    try
                    {
                        if (!stack.Peek().MoveNext())
                        {
                            stack.Pop();
                            continue;
                        }
                        current = stack.Peek().Current;
                    }
                    catch (Exception error)
                    {
                        message = error is TargetInvocationException ? error.InnerException.ToString() : error.ToString();
                    }
                    if (message == null && current is IEnumerator inner) stack.Push(inner);
                    else if (message == null) yield return current;
                }
                Check("test", name + " (" + (Now - from).ToString("0.0") + " s)", message == null, message);
            }
        }
    }
}
#endif
