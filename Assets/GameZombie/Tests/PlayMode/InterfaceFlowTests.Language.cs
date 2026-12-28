using System.Collections;
using System.Linq;
using GameZombie.Client;
using GameZombie.Net;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace GameZombie.Tests
{
    /// <summary>The language changes while the game runs. What the texts themselves say is in LanguageTests.</summary>
    public partial class InterfaceFlowTests
    {
        /// <summary>What can be read there and has a letter that English does not have. The name of the game may be Vietnamese.</summary>
        private static string[] NotEnglish(VisualElement on) =>
            on.Query<Label>().ToList().Where(l => Visible(l) && l.text.Any(c => char.IsLetter(c) && c > '\u007F') && l.text != UiText.GameTitle && l.text != UiText.OtherTitle).Select(l => l.text).ToArray();

        [UnityTest]
        public IEnumerator TheMenuChangesTheLanguageAtOnceAndBack()
        {
            GameShell shell = null;
            yield return OpenMenu(s => shell = s);
            foreach ((string press, GameLanguage language) in new[] { ("English", GameLanguage.En), ("Tiếng Việt", GameLanguage.Vi) })
            {
                GzButton button = Named(shell.Menu.Top, press);
                Assert.IsNotNull(button, "In the language it leads to.");
                button.Focus();
                Submit(button);
                yield return null;
                yield return null;
                GzScreen menu = shell.Menu.Top;
                Assert.AreEqual((true, 1, language, language == GameLanguage.En), (menu is MainMenuScreen, shell.Menu.Count, shell.Settings.Current.language, UiText.English));
                Assert.AreSame(Named(menu, UiText.SwitchLanguage), Focused(shell), "Whoever has hit it by mistake hits it once more.");
                Assert.IsNotNull(Named(menu, UiText.Settings));
                if (language == GameLanguage.En) CollectionAssert.AreEqual(new[] { "Tiếng Việt" }, NotEnglish(menu), "Only the way back is left.");
            }
        }

        /// <summary>Below the settings lies the pause menu, and below that the match.</summary>
        [UnityTest]
        public IEnumerator TheLanguageChangesInTheMiddleOfAMatch()
        {
            yield return Load();
            yield return null;
            MenuStack menu = Shell.Menu;
            string Goal() => UiText.Objective(_session.Hud.Root.Q<ObjectivePanel>().Goal);
            string before = Goal();
            Assert.IsTrue(Shows(before));
            menu.OnPausePressed();
            yield return null;
            menu.Open(new SettingsScreen(Shell));
            yield return null;
            VisualElement Row() => menu.Top.Query(className: "gz-control").Where(c => c is IAdjustable).First();
            Assert.AreNotSame(Row(), Focused(Shell), "Nobody changes it by accident.");
            Row().Focus();
            ((IAdjustable)Row()).Adjust(1);
            yield return null;
            yield return null;
            Assert.AreEqual((GameLanguage.En, true, 2), (Shell.Settings.Current.language, UiText.English, menu.Count));
            Assert.AreSame(Row(), Focused(Shell));
            Assert.IsTrue(Says(menu.Top, "Mouse sensitivity"));
            menu.OnPausePressed();
            yield return null;
            Assert.IsInstanceOf<PauseScreen>(menu.Top);
            Assert.IsNotNull(Named(menu.Top, "Resume"));
            CollectionAssert.IsEmpty(NotEnglish(menu.Top));
            yield return Picture(Shell, "pause");
            menu.OnPausePressed();
            yield return null;
            yield return null;
            Assert.AreEqual(0, menu.Count);
            Assert.AreNotEqual(before, Goal());
            Assert.IsTrue(Shows(Goal()) && !Shows(before));

            Shell.Speak(GameLanguage.Vi);
            yield return null;
            yield return null;
            Assert.IsTrue(Shows(before));
        }

        /// <summary>The word for people without a name is shown in the language of the reader and never becomes a name.</summary>
        [UnityTest]
        public IEnumerator SomebodyWithoutANameHasNoneInAnyLanguage()
        {
            GameShell shell = null;
            yield return OpenMenu(s => shell = s);
            shell.Settings.Edit(s => s.playerName = PlayerName.Default);
            shell.Menu.Open(new CoopScreen(shell));
            yield return null;
            foreach ((GameLanguage language, string word) in new[] { (GameLanguage.En, "Player"), (GameLanguage.Vi, PlayerName.Default) })
            {
                shell.Speak(language);
                yield return null;
                yield return null;
                Assert.AreEqual(word, shell.Menu.Top.Q<TextField>().value);
                Assert.AreEqual(PlayerName.Default, shell.Settings.Current.playerName);
            }
            shell.ShowMainMenu();
        }
    }
}
