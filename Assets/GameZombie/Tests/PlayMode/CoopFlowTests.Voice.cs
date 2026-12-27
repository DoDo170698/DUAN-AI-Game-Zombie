using System;
using System.Collections;
using System.Linq;
using GameZombie.Client;
using GameZombie.Net;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace GameZombie.Tests
{
    /// <summary>Mai speaks and the host hears her, with the real sound system.</summary>
    public partial class CoopFlowTests
    {
        [UnityTest, Timeout(600000)]
        public IEnumerator AGuestIsHeardFromEverywhereInTheLobbyAndFromHerPlaceInTheMatch()
        {
            const byte talk = 120;
            var sound = new float[VoiceFormat.BlockSamples];
            var sender = new VoiceSender((in VoicePacket packet) => _guest.Say(packet));
            int sample = 0;
            Vector3? place = null;
            // One long tone: she must not be in the middle of a pause when somebody looks.
            IEnumerator Speak(float seconds)
            {
                float owed = 0f;
                for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
                {
                    if (place.HasValue)
                    {
                        SimContext context = Match.Runner.Simulation.Context;
                        context.Motors[1].Teleport(place.Value);
                        context.Survivors[1].Position = context.Survivors[1].PrevPosition = place.Value;
                    }
                    for (owed += Time.unscaledDeltaTime; owed >= 0.02f; owed -= 0.02f)
                    {
                        for (int i = 0; i < sound.Length; i++, sample++) sound[i] = 0.3f * Mathf.Sin(2f * Mathf.PI * 200f * (sample % VoiceFormat.SampleRate) / VoiceFormat.SampleRate);
                        sender.Add(sound, talk);
                    }
                    _guest.Update(Time.unscaledDeltaTime);
                    _guest.Match?.Update(Time.unscaledDeltaTime);
                    yield return null;
                }
            }

            yield return OpenRoom();
            TeamVoices team = _shell.Rooms.Voices.Team;
            AudioSource Mouth() => _shell.GetComponentsInChildren<AudioSource>().Single(source => source.name == "Mouth 1");
            yield return Speak(2f);
            Assert.IsTrue(team.IsTalking(1));
            Assert.AreEqual((true, 0f), (Mouth().isPlaying, Mouth().spatialBlend), "In a lobby nobody has a place.");
            Assert.Greater(team[1].Stream.Played.Energy, 0.0, "The sound system has played nothing of it.");
            yield return InterfaceFlowTests.Picture(_shell, "coop-lobby-voice");

            yield return StartMatch();
            Assert.AreSame(team, Match.Hud.Mates);
            Match.Runner.Simulation.Context.Debug.Invulnerable = true;
            Vector3 host = Match.Runner.View.Survivor(0).Position;
            var loudness = new float[2];
            for (int i = 0; i < 2; i++)
            {
                float metres = i == 0 ? 2f : 13f;
                place = host + metres * Vector3.forward;
                yield return Speak(1f);
                (double energy, double samples) = team[1].Stream.Played;
                yield return Speak(4f);
                loudness[i] = Mathf.Sqrt((float)((team[1].Stream.Played.Energy - energy) / Math.Max(1.0, team[1].Stream.Played.Samples - samples)));
                Assert.AreEqual((1 << 1, true, 1f), (team.Near, Mouth().isPlaying, Mouth().spatialBlend));
                Assert.AreEqual(0f, Vector3.Distance(Mouth().transform.position, place.Value + 1.6f * Vector3.up), 0.5f, "It comes from her head.");
                Assert.AreEqual(Match.Runner.View.Config.Survivor.voiceTalkRadius, Mouth().maxDistance, 0.1f, "As far as the zombies hear it.");
                if (i == 0) yield return InterfaceFlowTests.Picture(_shell, "coop-match-voice");
            }
            Debug.Log("A voice from 2 m: " + loudness[0].ToString("0.0000") + ", from 13 m: " + loudness[1].ToString("0.0000"));
            Assert.Greater(loudness[1], 0f);
            Assert.Less(loudness[1], 0.4f * loudness[0], "What is far away has to be softer.");

            _shell.OpenPause();
            yield return Speak(1f);
            yield return InterfaceFlowTests.Picture(_shell, "coop-menu-voice");
            _shell.Menu.CloseTop();
            team.Mute(1, true);
            yield return Speak(1f);
            Assert.IsFalse(team.IsTalking(1) || Mouth().isPlaying);
            team.Mute(1, false);
            yield return Speak(1f);
            Assert.IsTrue(team.IsTalking(1));

            _shell.Rooms.Leave();
            Assert.IsNull(_shell.Rooms.Voices);
            yield return null;
            Assert.IsEmpty(_shell.GetComponentsInChildren<SpeechSource>(true), "The voices have gone with the room.");
        }
    }
}
