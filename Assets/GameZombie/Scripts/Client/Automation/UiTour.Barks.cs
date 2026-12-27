using System;
using System.Collections;
using GameZombie.Sim;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GameZombie.Client
{
    /// <summary>Subtitles on the tour: the longest lines there are, in every place where they can stand.</summary>
    public sealed partial class UiTour
    {
        private IEnumerator StageSpeech(MatchSession session)
        {
            VoiceBank bank = _shell.Lines;
            Check(bank != null && bank.Count > 0, "the voice bank has lines");
            if (bank == null || bank.Count == 0) yield break;
            IMatchView real = session.Runner.View;
            CombatHud hud = session.Hud;
            uint serial = 0;
            Subtitle Longest(Predicate<Speaker> whose)
            {
                int best = -1;
                for (int i = 0; i < bank.Count; i++)
                    if (whose(bank[i].Speaker) && (best < 0 || bank[i].Words.Length > bank[best].Words.Length)) best = i;
                return best < 0 ? default : new Subtitle { Serial = ++serial, Speaker = bank[best].Speaker, Text = bank[best].Words, IsUp = true };
            }

            foreach (Speaker who in new[] { Speaker.S1, Speaker.S2, Speaker.S3, Speaker.S4, Speaker.S5, Speaker.S6 })
            {
                hud.StagedSpeech = (Longest(s => s == who), default);
                yield return Pose(hud, new HudStage(real), "V-01-speech-" + who);
            }
            foreach (Speaker who in new[] { Speaker.Ward, Speaker.Radio, Speaker.Showman })
            {
                hud.StagedSpeech = (default, Longest(s => s == who));
                yield return Pose(hud, new HudStage(real), "V-01-speech-" + who);
            }

            // Two at once, first alone, then with everything else that stands low in the middle.
            hud.StagedSpeech = (Longest(s => s <= Speaker.S6), Longest(s => s > Speaker.S6));
            yield return Pose(hud, new HudStage(real), "V-01-speech-both");
            var stage = new HudStage(real);
            Vector3 gate = real.Level.Gates[0].SwitchPosition;
            stage.Place(0, gate + new Vector3(0.8f, -1.2f, -0.6f));
            Vector3 aim = gate - (stage.Survivors[0].Position + Vector3.up * 1.6f);
            stage.Survivors[0].Yaw = Mathf.Atan2(aim.x, aim.z) * Mathf.Rad2Deg;
            yield return Pose(hud, stage, "V-01-speech-over-prompt");
            stage = new HudStage(real);
            stage.Down(0, 30f, 2, 0.5f);
            yield return Pose(hud, stage, "V-01-speech-while-downed");
            stage = new HudStage(real);
            stage.Offer(0, CardId.C01, CardId.C14, CardId.C07);
            hud.Staged = stage;
            yield return Hold(0.4f, Key.Tab);
            yield return Shot("V-01-speech-over-cards");
            yield return Hold(0.2f);
            stage = new HudStage(real);
            stage.Survivors[0].Life = LifeState.Dead;
            hud.Staged = stage;
            yield return Wait(() => hud.Context.Spectating, 3f, "the camera changes to a teammate");
            yield return Seconds(0.8f);
            yield return Shot("V-01-speech-spectating");
            hud.StagedSpeech = null;
        }
    }
}
