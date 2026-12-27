using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GameZombie.Client
{
    /// <summary>First scene of the build: shows the menu, or sends an automated run straight on to the level.</summary>
    public sealed class MainMenuSession : MonoBehaviour
    {
        [SerializeField] private GameShell _shellPrefab;

        private void Start()
        {
            AutomationOptions options;
            try
            {
                options = AutomationOptions.FromCommandLine();
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                Application.Quit(1);
                return;
            }
            // The session of the level knows every other mode and passes performance runs on.
            if (options.SkipsMenu && options.Automated)
            {
                SceneManager.LoadScene(_shellPrefab.FirstScene(options));
                return;
            }
            GameShell shell = GameShell.GetOrCreate(_shellPrefab, options);
            if (options.SkipsMenu)
            {
                shell.LoadStage(shell.Run.Stage);
                return;
            }
            shell.ShowMainMenu();
            if (options.UiTour) UiTour.GetOrCreate(shell, options);
        }
    }
}
