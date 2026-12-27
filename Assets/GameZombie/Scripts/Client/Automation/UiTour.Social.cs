using System.Collections;
using GameZombie.Sim;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace GameZombie.Client
{
    /// <summary>The wheel of words, the captions of sounds and what is said about addresses. The names of these pictures begin with W.</summary>
    public sealed partial class UiTour
    {
        /// <summary>In the running match, and it leaves everything as it was.</summary>
        private IEnumerator WordsAndSounds()
        {
            MatchSession session = Session;
            CombatHud hud = session.Hud;
            int said = 0;
            void Count(GameplayEvent e) => said += e.Type == GameplayEventType.QuickWordSaid && e.ActorId == MatchSession.PlayerId ? 1 : 0;
            session.Runner.GameplayEventRaised += Count;
            yield return Hold(0.2f, Key.Q);
            Check(hud.Words.IsOpen && !session.Runner.Paused, "Q opens the wheel of words, and the match goes on");
            float yaw = session.Eyes.transform.eulerAngles.y;
            InputSystem.QueueStateEvent(_mouse, new MouseState { delta = new Vector2(400f, 0f) });
            yield return null;
            InputSystem.QueueStateEvent(_mouse, new MouseState());
            yield return Seconds(0.1f);
            Check(hud.Words.Choice == QuickWord.Follow, "the mouse to the right points at \"follow me\"");
            Check(Mathf.Abs(Mathf.DeltaAngle(yaw, session.Eyes.transform.eulerAngles.y)) < 1f, "the view stays while the mouse chooses");
            yield return Shot("W-01-words-mouse");
            yield return Hold(0.4f);
            Check(said == 1 && !hud.Words.IsOpen, "letting go says it");
            yield return Shot("W-01-words-said");
            yield return Hold(0.2f, Key.Q);
            yield return Shot("W-01-words-rest");
            yield return Hold(0.2f, Key.Q, Key.Escape);
            Check(_shell.Menu.Count == 0 && !hud.Words.IsOpen, "the first Esc closes the wheel and nothing else");
            yield return Hold(0.2f);
            yield return Seconds(2f);
            Check(said == 1, "a wheel that was closed says nothing");
            using (var pad = new VirtualPad())
            {
                pad.Hold(PadButtons.Down);
                yield return Seconds(0.2f);
                yield return Shot("W-02-words-pad");
                pad.Hold(PadButtons.Down, right: Vector2.down);
                yield return Seconds(0.2f);
                Check(hud.Words.Choice == QuickWord.Medkit, "the right stick down points at the medkit");
                yield return Shot("W-02-words-pad-medkit");
                pad.Hold(PadButtons.None);
                yield return Seconds(0.3f);
                Check(said == 2, "letting go of the cross says it");
            }
            // The mouse and the keyboard are in the hand again.
            yield return Hold(0.1f, Key.W);
            yield return Hold(0.2f);
            session.Runner.GameplayEventRaised -= Count;

            session.Runner.Paused = true;
            SoundCaptions own = hud.Captions;
            var captions = new SoundCaptions();
            Transform eyes = session.Eyes.transform;
            foreach ((HeardSound sound, Vector3 way) in new[]
                     { (HeardSound.ShowmanWaveWindup, eyes.forward), (HeardSound.HelmetBreath, -eyes.right), (HeardSound.GuardStep, -eyes.forward) })
                captions.Hear(sound, (int)sound, eyes.position + way * 8f);
            captions.Update(0.01f);
            hud.Captions = captions;
            var stage = new HudStage(session.Runner.View);
            stage.Give(0, CardId.C01, CardId.C07, CardId.C14);
            stage.Offer(0, CardId.C14, CardId.C08, CardId.C12);
            yield return Pose(hud, stage, "W-03-sound-captions");
            hud.Captions = own;
            hud.Staged = null;
            session.Runner.Paused = false;
        }

        /// <summary>Up to three lines for the results, the longest names and the largest numbers there can be.</summary>
        private static readonly Moment[] Telling =
        {
            new Moment(MomentKind.DrawnOff, 1, 2, 23, 0, 312, 0, 80f), new Moment(MomentKind.LastThroughDoor, 0, -1, 1, 3, 805, 1, 60f), new Moment(MomentKind.BossDown, 5, -1, 1, 0, 1571, 3, 100f)
        };

        /// <summary>From the menu and back to it.</summary>
        private IEnumerator Addresses()
        {
            _shell.Menu.Open(new CoopScreen(_shell));
            yield return Shot("W-04-coop");
            _shell.Menu.CloseTop();
            yield return null;
        }
    }
}
