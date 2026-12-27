#if QA_NEXT
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GameZombie.Client;
using GameZombie.Net;
using GameZombie.Sim;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace GameZombie.Qa
{
    /// <summary>
    /// People in a room who hear each other. Two starts of the game: "speaking" is the host, with a recording as his microphone
    /// (-gz-voice-wav), "hearing" the guest, whose voice goes through the real settings. Between them tools/qa/qa.py carries the
    /// packets, counts the voices by the phase that is written in a file, and forges some of its own when a phase asks for it.
    /// </summary>
    public sealed partial class QaAgent
    {
        // A guest of another version -----------------------------------------------------------------------------------------------

        private IEnumerator TurnedAway()
        {
            yield return Until(() => Shell != null && Shell.Menu != null, LoadTimeout, "the menu");
            float after = -1f;
            yield return Try(() => Shell.Menu.Top != null && MenuSays(Plain(UiText.OtherVersion)), 40f, (ok, s) => after = ok ? s : -1f);
            Check("coop", "whoever has another version of the game is told so and does not get in", after >= 0f && Shell.Rooms.Session == null, new Map { ["after"] = after, ["menu"] = MenuTexts() });
            yield return Shot("voice-other-version", 0.4f);
            Tell("turned away");
        }

        private IEnumerator Refusing()
        {
            yield return Until(() => Shell != null && Shell.Rooms.Session != null && Shell.Menu.Top is LobbyScreen, LoadTimeout, "the lobby");
            Tell("open");
            yield return Told("turned away", 200f);
            Check("coop", "the room of the host is as it was before", TheRoom.People == 1 && Shell.Menu.Top is LobbyScreen, TheRoom.People);
        }

#if QA_VOICE
        // What both do ----------------------------------------------------------------------------------------------------------------

        private sealed class Hearer
        {
            public int Frames, Talks, Near, Radio, Heard;
            public float Closest = 999f, Farthest, Reach, First = -1f;
            public readonly HashSet<string> Manners = new HashSet<string>();
            public int Received = -1, Lost, Late, ReceivedSince, LostSince, LateSince;
        }

        /// <summary>Half as many metres again as anybody can hear.</summary>
        private const float OutOfHearing = 45f;
        private static readonly float[] Distances = { 2f, 5f, 8f, 12f, 15f, 18f, 26f, OutOfHearing };

        private readonly List<object> _phases = new List<object>();
        private Dictionary<string, Hearer> _ears;
        private string _phase = "";
        private float _phaseSince, _phaseRead;
        private int _other;
        /// <summary>Whoever does nothing for 20 seconds gives his body to a bot.</summary>
        private bool _fidgets;
        private PlayerVoice _own;
        private bool _ownKey;

        private void Phase(string name)
        {
            File.WriteAllText(Signal("phase"), name);
            _phases.Add(new Map { ["name"] = name, ["utc"] = (DateTime.UtcNow - DateTime.UnixEpoch).TotalSeconds });
            _here["phases"] = _phases;
        }

        /// <summary>Once per frame: what this machine hears of the other one.</summary>
        private void WatchVoices()
        {
            if (_fidgets && Mathf.Repeat(Now, 3f) < Time.unscaledDeltaTime) _turn += new Vector2(Mathf.Repeat(Now, 6f) < 3f ? 3f : -3f, 0f);
            if (_ears == null || Shell == null) return;
            if (_own != null)
            {
                bool plays = Session != null && Session.CanTalk;
                if (plays) _own.Speak(_ownKey, false);
                _own.Update(Time.unscaledDeltaTime, plays, false, true, _ownKey);
            }
            if (Now >= _phaseRead)
            {
                _phaseRead = Now + 0.05f;
                string phase = _phase;
                try
                {
                    if (File.Exists(Signal("phase"))) phase = File.ReadAllText(Signal("phase"));
                }
                catch (IOException)
                {
                    // It is being written right now.
                }
                if (phase != _phase && phase.Length > 0)
                {
                    _phase = phase;
                    _phaseSince = Now;
                }
            }
            RoomVoices voices = Shell.Rooms.Voices;
            if (voices == null || _phase.Length == 0) return;
            if (!_ears.TryGetValue(_phase, out Hearer ear)) _ears[_phase] = ear = new Hearer();
            TeamVoice voice = voices.Team[_other];
            if (voice != null && voice.Talks && ear.First < 0f) ear.First = Now - _phaseSince;
            // What the last phase has left behind is over by then.
            if (Now - _phaseSince < 1.2f) return;
            ear.Frames++;
            if (voice == null) return;
            VoiceStream stream = voice.Stream;
            if (ear.Received < 0) (ear.ReceivedSince, ear.LostSince, ear.LateSince) = (stream.Received, stream.Lost, stream.Late);
            (ear.Received, ear.Lost, ear.Late) = (stream.Received - ear.ReceivedSince, stream.Lost - ear.LostSince, stream.Late - ear.LateSince);
            if (voices.Team.IsHeard) ear.Heard++;
            if (!voice.Talks) return;
            ear.Talks++;
            ear.Manners.Add(voice.Manner.ToString());
            if ((voices.Team.Near >> voice.Body & 1) != 0) ear.Near++;
            if ((voices.Team.Radio >> voice.Body & 1) != 0) ear.Radio++;
            if (voice.Manner != VoiceManner.Near) return;
            ear.Closest = Mathf.Min(ear.Closest, voice.Metres);
            ear.Farthest = Mathf.Max(ear.Farthest, voice.Metres);
            ear.Reach = Mathf.Max(ear.Reach, voice.Reach);
        }

        private Hearer EarOf(string phase) => _ears.TryGetValue(phase, out Hearer ear) ? ear : new Hearer();

        private void WriteEars()
        {
            var all = new Map();
            foreach (KeyValuePair<string, Hearer> e in _ears)
                all[e.Key] = new Map
                {
                    ["frames"] = e.Value.Frames, ["talks"] = e.Value.Talks, ["near"] = e.Value.Near, ["radio"] = e.Value.Radio, ["heard"] = e.Value.Heard, ["manners"] = e.Value.Manners.ToList(), ["closest"] = e.Value.Closest, ["farthest"] = e.Value.Farthest,
                    ["reach"] = e.Value.Reach, ["first"] = e.Value.First, ["received"] = Mathf.Max(0, e.Value.Received), ["lost"] = e.Value.Lost, ["late"] = e.Value.Late
                };
            _here["ears"] = all;
        }

        private IEnumerator WaitForPhase(string name, float timeout) => Until(() => _phase == name, timeout, "the phase " + name);

        // The host ----------------------------------------------------------------------------------------------------------------------

        /// <summary>A place on the way through the stage so far from another one.</summary>
        private bool SpotAway(Vector3 from, float metres, out Vector3 spot)
        {
            spot = default;
            float best = 1f;
            var route = View.Level.Route;
            for (int i = 0; i + 1 < route.Count; i++)
                for (float t = 0f; t < 1f; t += 0.01f)
                {
                    Vector3 point = Vector3.Lerp(route[i].Position, route[i + 1].Position, t);
                    if (Mathf.Abs(Vector3.Distance(point, from) - metres) > best + 0.5f || !NavMeshSpot(point, out Vector3 on)) continue;
                    float wrong = Mathf.Abs(Vector3.Distance(on, from) - metres);
                    if (wrong >= best) continue;
                    best = wrong;
                    spot = on;
                }
            return best < 1f;
        }

        private IEnumerator Speaking()
        {
            yield return Until(() => Shell != null && Shell.Rooms.Session != null && Shell.Menu.Top is LobbyScreen, LoadTimeout, "the lobby");
            PlugIn();
            Shell.Profile.Edit(p => p.lastDifficulty = RunVariant.Easy);
            Shell.Rooms.TellNext();
            Tell("open");
            yield return Until(() => TheRoom.People == 2, 240f, "the guest");
            int guest = _other = Enumerable.Range(1, 5).First(seat => TheRoom.Seats[seat].Holder == SeatHolder.Person);
            _ears = new Dictionary<string, Hearer>();
            yield return Told("lobby done", 120f);
            yield return Judge("voice-lobby-host");
            yield return Until(() => TheRoom.Seats[guest].Ready, 30f, "the guest to be ready");
            Phase("loading");
            yield return Press(Key.Enter);
            yield return InTheRoom();
            _fidgets = true;
            _noZombies = true;
            Sim.Context.Debug.Invulnerable = true;
            for (int id = 1; id < 6; id++) if (id != guest) Runner.SetBrain(id, new ScriptBrain());
            yield return Told("guest is in", 120f);

            // Farther and farther away ----------------------------------------------------------------------------------------------------
            Vector3 here = View.Level.Route[Mathf.Min(1, View.Level.Route.Count - 1)].Position;
            if (NavMeshSpot(here, out Vector3 ground)) here = ground;
            Put(0, here);
            var places = new List<string>();
            foreach (float metres in Distances)
            {
                bool found = SpotAway(here, metres, out Vector3 there);
                if (found) Put(guest, there);
                places.Add(metres + " m: " + (found ? Vector3.Distance(here, there).ToString("0.0") : "no place"));
                Phase("at-" + metres.ToString("00"));
                if (metres == 5f)
                {
                    yield return Seconds(1.5f);
                    Check("voice UI", "the HUD of whoever speaks says that the team hears him", HudSays(UiText.TeamHearsTag) && Shell.Voice.View.ToTeam, HudTexts());
                    yield return Shot("voice-hud-host");
                }
                yield return Seconds(5f);
            }
            _here["places"] = places;

            // A whisper, a word, a shout: as far for the team as for the zombies ------------------------------------------------------------------
            SpotAway(here, 2f, out Vector3 beside);
            Put(guest, beside);
            foreach (string how in new[] { "whisper", "talk", "shout" })
            {
                Phase("say-" + how);
                yield return Seconds(6f);
                VoiceLoudness loudness = how == "whisper" ? VoiceLoudness.Whisper : how == "talk" ? VoiceLoudness.Talk : VoiceLoudness.Shout;
                float wanted = CardRules.VoiceRadius(View, guest, loudness);
                Check("VC-03", "a " + how + " of the guest carries as far for the host as for the zombies", Mathf.Abs(EarOf("say-" + how).Reach - wanted) < 0.6f && EarOf("say-" + how).Talks > 20, new Map { ["reach"] = EarOf("say-" + how).Reach, ["zombies"] = wanted, ["frames with a voice"] = EarOf("say-" + how).Talks });
            }

            // From which side, and how loud, in the loudspeakers of the guest ------------------------------------------------------------------------------
            foreach ((string side, float metres, float _) in Sides)
            {
                if (SpotAway(here, metres, out Vector3 place)) Put(guest, place);
                Phase("ear-" + side);
                yield return Seconds(5.5f);
            }

            // He switches the host off and on again -----------------------------------------------------------------------------------------------------
            Phase("mute");
            yield return Told("mute done", 60f);

            // What nobody honest sends: see tools/qa/voice.py -----------------------------------------------------------------------------------------------
            RoomHost host = Shell.Rooms.Session.Host;
            foreach (string attack in new[] { "copies", "forged", "garbage", "flood" })
            {
                int dropped = host.DroppedVoices, errors = _errorCount;
                uint tick = View.Match.Tick;
                Phase("attack-" + attack);
                yield return Seconds(5f);
                Hearer ear = EarOf("attack-" + attack);
                float ran = (View.Match.Tick - tick) / 60f;
                bool strangers = Enumerable.Range(0, 6).Any(seat => seat != guest && Shell.Rooms.Voices.Team[seat] != null);
                Check("VC-04", "packets that somebody has forged (" + attack + ") harm nobody: no other voice appears, the match goes on, no error", !strangers && ran > 4.5f && _errorCount == errors && TheRoom.People == 2,
                    new Map { ["dropped by the host"] = host.DroppedVoices - dropped, ["voices of others"] = strangers, ["seconds of the match"] = ran, ["received"] = ear.Received });
            }
            Phase("quiet");
            yield return Seconds(2.5f);

            // The host is dead: the radio, however far away -----------------------------------------------------------------------------------------------------
            if (SpotAway(here, OutOfHearing, out Vector3 away)) Put(guest, away);
            Sim.Context.Debug.Invulnerable = false;
            for (int i = 0; i < 400 && View.Survivor(0).Life != LifeState.Dead; i++)
            {
                Hurt(0, 1000);
                yield return null;
            }
            Phase("radio");
            yield return Seconds(2f);
            Check("voice UI", "the dead read that they speak over the radio", HudSays(UiText.OnRadio) || HudSays(UiText.ByRadio), HudTexts());
            yield return Shot("voice-radio-host");
            yield return Seconds(4f);
            Check("VC-03", "the dead host hears the guest " + OutOfHearing + " m away over the radio", EarOf("radio").Radio > 20 && EarOf("radio").Near == 0, new Map { ["frames"] = EarOf("radio").Radio, ["manners"] = EarOf("radio").Manners.ToList() });

            // The end: everybody is together again ------------------------------------------------------------------------------------------------------------------------
            for (int i = 0; i < 600 && View.Match.Phase != MatchPhase.Ended; i++)
            {
                for (int id = 0; id < 6; id++) if (View.Survivor(id).Life != LifeState.Dead) Hurt(id, 1000);
                yield return null;
            }
            Phase("results");
            yield return Seconds(6f);
            Check("VC-03", "after the end all hear each other as in the lobby", EarOf("results").Talks > 20 && EarOf("results").Manners.SetEquals(new[] { "Room" }), EarOf("results").Manners.ToList());
            yield return Judge("voice-results-host");
            Phase("leaving");
            yield return Told("has left", 90f);
            Phase("left");
            yield return Seconds(4f);
            WriteEars();
            Shell.Rooms.Leave();
            Phase("alone");
            yield return Seconds(1.5f);
            Check("VC-08", "without a room there is nobody to hear and nothing is sent", Shell.Rooms.Voices == null && !Shell.Voice.View.ToTeam && !Shell.Voice.View.Sending && Shell.Voice.View.State != MicState.Listening,
                new Map { ["to the team"] = Shell.Voice.View.ToTeam, ["sending"] = Shell.Voice.View.Sending, ["microphone"] = Shell.Voice.View.State });
            Tell("done");
        }

        // The guest -----------------------------------------------------------------------------------------------------------------------------------------------------------

        /// <summary>Where the host stands for the guest: how far, and how the guest has turned away from him.</summary>
        private static readonly (string Side, float Metres, float Turn)[] Sides = { ("right", 4f, -90f), ("left", 4f, 90f), ("behind", 4f, 180f), ("near", 2f, 0f), ("far", 8f, 0f), ("gone", 18f, 0f) };

        /// <summary>The only place where the real sound system is measured: what comes out of both loudspeakers while the host talks and everything else is silent.</summary>
        private IEnumerator Directions()
        {
            var map = new Map();
            _here["what the loudspeakers of the guest play"] = map;
            var heard = new Dictionary<string, Ear.Heard>();
            foreach ((string side, float metres, float turn) in Sides)
            {
                yield return WaitForPhase("ear-" + side, 60f);
                if (_ear == null) Listen("of the guest");
                _fidgets = false;
                yield return Seconds(0.8f);
                Vector3 to = View.Survivor(_other).Position - Me.Position;
                yield return Face(Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg + turn);
                StartCoroutine(OnlyVoices(3f));
                yield return Seconds(0.2f);
                yield return Hear(map, side + ", " + to.magnitude.ToString("0.0") + " m", 2.6f, null, h => heard[side] = h);
                _fidgets = true;
            }
            Check("VC-03", "the voice of the host comes from where he stands: from the right, from the left, from behind", heard["right"].RightMinusLeft > 3f && heard["left"].RightMinusLeft < -3f && Mathf.Abs(heard["behind"].RightMinusLeft) < 3f,
                new Map { ["right"] = heard["right"].RightMinusLeft, ["left"] = heard["left"].RightMinusLeft, ["behind"] = heard["behind"].RightMinusLeft });
            float softer = heard["near"].Loudest - heard["far"].Loudest;
            Check("VC-03", "in the loudspeakers it is 6 to 12 dB softer from 8 m than from 2 m, and silent from beyond its reach", softer > 6f && softer < 12f && heard["near"].Loudest > -50f && heard["gone"].Loudest < -70f,
                new Map { ["2 m"] = heard["near"].Loudest, ["8 m"] = heard["far"].Loudest, ["18 m"] = heard["gone"].Loudest, ["softer by"] = softer });
        }

        private IEnumerator OnlyVoices(float seconds)
        {
            var silenced = new HashSet<AudioSource>();
            for (float until = Now + seconds; Now < until;)
            {
                foreach (AudioSource source in FindObjectsByType<AudioSource>())
                    if (!source.mute && source.GetComponent<SpeechSource>() == null)
                    {
                        source.mute = true;
                        silenced.Add(source);
                    }
                yield return null;
            }
            foreach (AudioSource source in silenced) if (source != null) source.mute = false;
        }

        private void SpeakWith(string sound) => _own.Use(new TestMicrophone(TestMicrophone.Load(sound, 77), () => VoiceClock.Now));

        private IEnumerator Hearing()
        {
            yield return Until(() => Shell != null && Shell.Voice != null, LoadTimeout, "the game");
            // The microphone of whoever sits here stays closed, whatever the settings say from now on.
            Shell.Voice.Use(null);
            GameSettings settings = Shell.Settings.Current;
            Check("VC-03", "as the game is delivered nobody else hears the player: microphone off, switch off; the others are at full volume", settings.micMode == MicMode.Off && !settings.voiceToTeam && settings.voiceVolume == 100,
                new Map { ["microphone"] = settings.micMode, ["to the team"] = settings.voiceToTeam, ["volume of the others"] = settings.voiceVolume });
            yield return Until(() => Shell.Rooms.Session != null && Shell.Rooms.Voices != null && Shell.Menu.Top is LobbyScreen, LoadTimeout, "the lobby");
            PlugIn();
            _other = 0;
            _ears = new Dictionary<string, Hearer>();
            _own = new PlayerVoice(Shell.Settings, null);
            SpeakWith("synth:-25");
            _own.SpeakTo(Shell.Rooms.Voices.Say);

            // The switch, the microphone and the key, one after the other ------------------------------------------------------------------------------
            Shell.Settings.Edit(s => { s.micMode = MicMode.Open; s.voiceToTeam = false; });
            Phase("lobby-switch-off");
            yield return Seconds(4f);
            Check("VC-03", "in the lobby the guest hears the host at once and from everywhere", EarOf("lobby-switch-off").Talks > 20 && EarOf("lobby-switch-off").Manners.SetEquals(new[] { "Room" }), EarOf("lobby-switch-off").Manners.ToList());
            Shell.Settings.Edit(s => s.voiceToTeam = true);
            Phase("lobby-switch-on");
            yield return Seconds(5f);
            yield return Judge("voice-lobby-guest");
            Shell.Settings.Edit(s => s.micMode = MicMode.Off);
            Phase("lobby-microphone-off");
            yield return Seconds(3f);
            Check("VC-03", "whoever switches the microphone off takes back that the others hear him", !Shell.Settings.Current.voiceToTeam, Shell.Settings.Current.voiceToTeam);
            Shell.Settings.Edit(s => { s.micMode = MicMode.Hold; s.voiceToTeam = true; });
            Phase("lobby-key-up");
            yield return Seconds(3f);
            _ownKey = true;
            Phase("lobby-key-down");
            yield return Seconds(4f);
            _ownKey = false;
            Shell.Settings.Edit(s => { s.micMode = MicMode.Open; s.voiceToTeam = true; });
            if (!Shell.Rooms.Session.Client.Ready) yield return Press(Key.Enter);
            Tell("lobby done");
            yield return InTheRoom();
            _fidgets = true;
            Tell("guest is in");

            yield return WaitForPhase("at-05", 120f);
            yield return Seconds(1.8f);
            Check("voice UI", "the guest sees who speaks near him", (Shell.Rooms.Voices.Team.Near & 1) != 0 || EarOf("at-05").Near > 0, EarOf("at-05").Near);
            yield return Shot("voice-hud-guest", 0f);
            yield return WaitForPhase("say-whisper", 90f);
            SpeakWith("synth:-42");
            yield return WaitForPhase("say-talk", 30f);
            SpeakWith("synth:-25");
            yield return WaitForPhase("say-shout", 30f);
            SpeakWith("synth:-9");
            yield return Directions();
            yield return WaitForPhase("mute", 30f);
            SpeakWith("synth:-25");

            // The list of the players in the menu --------------------------------------------------------------------------------------------------------------
            _playsOn = false;
            yield return Tap(Key.Escape, 0.06f);
            yield return Until(() => Shell.Menu.Top is PauseScreen, 5f, "the menu of the match");
            yield return Seconds(0.4f);
            GzButton button = Shell.Menu.Top.Query<PlayerList>().First()?.Query<GzButton>().ToList().FirstOrDefault(b => b.resolvedStyle.display != DisplayStyle.None && b.worldBound.height > 1f);
            VisualElement focused() => Shell.Menu.Top.focusController.focusedElement as VisualElement;
            for (int i = 0; i < 10 && button != null && focused() != button; i++) yield return Press(Key.DownArrow);
            bool reached = button != null && focused() == button;
            Check("voice UI", "the keyboard reaches the button beside the host that switches his voice off", reached, reached ? "" : Focused());
            yield return Judge("voice-list-guest");
            if (button != null && !reached) button.Focus();
            yield return Frames(2);
            yield return Press(Key.Enter);
            float off = Now;
            bool muted = Shell.Rooms.Voices.Team.IsMuted(0);
            Phase("mute-on");
            yield return Seconds(4f);
            Check("VC-03", "a voice that is switched off is silent here at once", muted && EarOf("mute-on").Talks == 0 && EarOf("mute-on").Received == 0, new Map { ["switched off"] = muted, ["frames with a voice"] = EarOf("mute-on").Talks, ["received"] = EarOf("mute-on").Received });
            yield return Judge("voice-list-muted");
            yield return Press(Key.Enter);
            Phase("mute-off");
            float again = -1f;
            yield return Try(() => Shell.Rooms.Voices.Team.IsTalking(0), 4f, (ok, s) => again = ok ? s : -1f);
            Check("VC-03", "switched on again it is there with the next word", !Shell.Rooms.Voices.Team.IsMuted(0) && again >= 0f && again <= 2f, new Map { ["after"] = again, ["seconds without it"] = Now - off });
            yield return Seconds(1f);
            yield return Press(Key.Escape);
            _playsOn = true;
            Tell("mute done");

            yield return WaitForPhase("quiet", 90f);
            // The numbers of the forger are ahead of the own ones. After a second without a word the host takes any number.
            Shell.Settings.Edit(s => s.voiceToTeam = false);
            yield return WaitForPhase("radio", 60f);
            Shell.Settings.Edit(s => s.voiceToTeam = true);
            yield return Seconds(3f);
            yield return Shot("voice-radio-guest", 0f);
            yield return WaitForPhase("results", 60f);
            Check("VC-03", "the living guest hears the dead host over the radio, " + OutOfHearing + " m away", EarOf("radio").Radio > 20 && EarOf("radio").Near == 0, new Map { ["frames"] = EarOf("radio").Radio, ["manners"] = EarOf("radio").Manners.ToList() });
            yield return WaitForPhase("leaving", 60f);
            Check("VC-03", "after the end the guest hears the host as in the lobby", EarOf("results").Talks > 20 && EarOf("results").Manners.SetEquals(new[] { "Room" }), EarOf("results").Manners.ToList());
            WriteEars();
            _own.SpeakTo(null);
            _own.Close();
            _own = null;
            _playsOn = false;
            Shell.Rooms.Leave();
            Tell("has left");
            yield return Seconds(1f);
            Check("VC-08", "whoever has left the room hears nobody any more", Shell.Rooms.Voices == null, null);
            yield return Told("done", 60f);
        }
#endif
    }
}
#endif
