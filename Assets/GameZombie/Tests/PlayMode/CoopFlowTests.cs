using System;
using System.Collections;
using GameZombie.Client;
using GameZombie.Net;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace GameZombie.Tests
{
    /// <summary>The way of a room through menu, lobby, match and back, with one guest that has no picture. Only on this machine.</summary>
    public partial class CoopFlowTests
    {
        private GameShell _shell;
        private RoomClient _guest;
        private PlayerFiles _files;

        [UnitySetUp]
        public IEnumerator OpenMenu()
        {
            _files = new PlayerFiles();
            SceneManager.LoadScene(GameShell.MenuScene);
            yield return null;
            yield return null;
            _shell = Object.FindAnyObjectByType<GameShell>();
            Assert.IsInstanceOf<MainMenuScreen>(_shell.Menu.Top);
        }

        [UnityTearDown]
        public IEnumerator Close()
        {
            _guest?.Dispose();
            _guest = null;
            _lan?.Dispose();
            _lan = null;
            if (_shell != null)
            {
                _shell.Rooms.Leave();
                _shell.Settings.KeepFile();
                _shell.Menu.Clear();
                Object.Destroy(_shell.gameObject);
            }
            SceneManager.LoadScene("PerfHorde");
            yield return null;
            _files.Restore();
            foreach (var session in Object.FindObjectsByType<PerfHordeSession>()) Object.Destroy(session.gameObject);
            yield return null;
        }

        private IEnumerator Until(Func<bool> done, string what, float seconds = 180f)
        {
            for (float t = 0f; !done(); t += Time.unscaledDeltaTime)
            {
                Assert.Less(t, seconds, what);
                _guest?.Update(Time.unscaledDeltaTime);
                _guest?.Match?.Update(Time.unscaledDeltaTime);
                yield return null;
            }
        }

        private static MatchSession Match => Object.FindAnyObjectByType<MatchSession>();

        [UnityTest, Timeout(600000)]
        public IEnumerator ARoomGoesFromTheLobbyToAMatchAndBack()
        {
            _shell.Menu.Open(new CoopScreen(_shell));
            yield return null;
            Assert.IsTrue(_shell.Rooms.Create(localNetwork: false));
            Assert.IsInstanceOf<LobbyScreen>(_shell.Menu.Top);
            _guest = new RoomClient(_line = LineTo(_shell.Rooms.Session.Address), _shell.Rooms.RulesHash, "<b>Mai</b>");
            yield return Until(() => _shell.Rooms.Session.Room.People == 2, "the guest comes in", 5f);
            Assert.AreEqual("Mai", UiText.Name(1));

            yield return StartMatch();
            Assert.IsTrue(Match.Runner.Shared);
            // Nobody brings a big gun along: they lie on the mat.
            Assert.AreEqual(WeaponId.Machete, Match.Runner.View.Survivor(1).Primary.Id);

            _shell.OpenPause();
            yield return null;
            uint tick = Match.Runner.View.Match.Tick;
            yield return Until(() => Match.Runner.View.Match.Tick > tick + 10u, "the match goes on behind the menu", 5f);
            Assert.IsFalse(AudioListener.pause);
            _shell.Menu.CloseTop();

            // Her level goes with the match, and she never loads the next one.
            _guest.Match = null;
            byte round = _shell.Rooms.Session.Room.Round;
            MatchSession before = Match;
            _shell.Play();
            yield return Until(() => !_shell.IsLoading && Match != null && Match != before && Match.Runner.View != null, "the next match starts");
            Assert.AreEqual(round + 1, _shell.Rooms.Session.Room.Round);
            Assert.IsNotNull(_shell.Rooms.Session.Host.Match, "The old scene did not take the new match along.");

            _shell.Rooms.ReturnToLobby();
            yield return Until(() => !_shell.IsLoading && _shell.Menu.Top is LobbyScreen, "back in the lobby");
            Assert.AreEqual(RoomClientState.Inside, _guest.State);
            _shell.Rooms.Leave();
            yield return Until(() => _guest.State == RoomClientState.Closed, "the guest hears that the room is closed", 2f);
            Assert.AreEqual("Hạnh", UiText.Name(1));
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator AGuestWhoCannotGetInIsBackInTheListWithAReason()
        {
            _shell.Menu.Open(new CoopScreen(_shell));
            _shell.Rooms.Join("127.0.0.1:27999", "x");
            Assert.IsInstanceOf<WaitScreen>(_shell.Menu.Top);
            yield return Until(() => _shell.Menu.Top is MessageBox, "ten seconds without an answer");
            Assert.IsNull(_shell.Rooms.Session);
            Assert.IsTrue(_shell.Menu.OnPausePressed());
            Assert.IsInstanceOf<CoopScreen>(_shell.Menu.Top);
        }
    }
}
