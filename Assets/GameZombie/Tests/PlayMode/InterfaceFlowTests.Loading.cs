using System.Collections;
using GameZombie.Client;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace GameZombie.Tests
{
    /// <summary>The way into a stage. Leaves pictures of the map and of the place behind it for the eye.</summary>
    public partial class InterfaceFlowTests
    {
        [UnityTest]
        public IEnumerator TheWayIntoAStageShowsItsMapAndThenItsPlace([Values(false, true)] bool english)
        {
            _english = english;
            GameShell shell = null;
            yield return OpenMenu(s => shell = s);
            LoadingScreen screen = shell.CreateLoading();
            float now = 0f;
            screen.Clock = () => now;
            shell.Menu.Open(screen);
            VisualElement sheet = screen.Q<RunMap>().parent;
            // The third stage has two roads.
            (string Name, RunStage Stage)[] ways =
            {
                ("hem-gap", new RunStage(7, 0, 0)), ("san-cho", new RunStage(7, 1, 0)), ("xom-tro", new RunStage(7, 2, 0)), ("pho-quan", new RunStage(7, 2, 2)), ("ben-xe", new RunStage(7, 3, 0))
            };
            foreach ((string name, RunStage stage) in ways)
            {
                screen.SayStage(stage, shell.Config.Run, stage.Stage % 2 == 0 ? UiText.NightOfHost(RunVariant.Hard) : null);
                // The road is drawn by then. The first pictures are taken before the screen looks at its clock by itself.
                now += 1.9f;
                screen.SetProgress(0.4f);
                yield return Draw(shell, "way-" + name + "-map");
                Assert.AreEqual(1f, sheet.resolvedStyle.opacity, 0.01f, name);
                now += LoadingScreen.MapSeconds - 1.9f;
                screen.SetProgress(0.9f);
                yield return Draw(shell, "way-" + name + "-place");
                Assert.AreEqual(0f, sheet.resolvedStyle.opacity, 0.01f, "No picture of " + name);
            }

            screen.Say(UiText.Loading, null);
            screen.SetProgress(0.4f);
            yield return null;
            Assert.IsFalse(Visible(sheet), "A match on its own has no map.");
            shell.ShowMainMenu();
        }
    }
}
