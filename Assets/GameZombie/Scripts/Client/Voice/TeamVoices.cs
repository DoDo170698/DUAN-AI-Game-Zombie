using System;
using System.Collections.Generic;
using GameZombie.Net;
using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>Another person in the room, as this machine hears him.</summary>
    internal sealed class TeamVoice
    {
        /// <summary>Between two words nobody has stopped speaking.</summary>
        private const float HoldSeconds = 0.3f;
        // Microphones differ by 20 dB and more. The loud syllables of everybody are brought most of the way to where the recorded
        // lines of the characters have theirs. Until somebody has spoken, he is taken for the usual one.
        private const float WantedPower = 0.18f, UsualPower = 0.06f, Evening = 0.75f, Softest = 0.5f, Loudest = 5f;
        /// <summary>The narrow band of the radio makes a voice denser; this leaves it behind those that are near.</summary>
        private const float RadioVolume = 0.4f;

        private double _until = double.NegativeInfinity;
        private float _power = UsualPower;
        private VoiceReach _reach;

        public TeamVoice(int person) => Person = person;

        /// <summary>See RoomSeat.</summary>
        public int Person { get; }
        public VoiceStream Stream { get; } = new VoiceStream();
        /// <summary>The survivor whose mouth it is.</summary>
        public int Body { get; private set; }
        public VoiceManner Manner { get; private set; }
        public byte Loudness { get; private set; }
        /// <summary>There is something to hear, or was a moment ago.</summary>
        public bool Talks { get; private set; }
        /// <summary>From the ears of the player to the mouth, and how far away nothing is heard any more. For those who are near.</summary>
        public float Metres { get; private set; }
        public float Reach => _reach.Metres;
        public Vector3 Place { get; private set; }

        public void Hear(in VoicePacket packet, float volume, double now)
        {
            Stream.Add(packet, now);
            (Body, Manner, Loudness) = (packet.Body, packet.Manner, packet.Loudness);
            _until = now + Stream.Delay + VoiceFormat.PacketSeconds + HoldSeconds;
            // Loud syllables count at once, and a pause hardly at all.
            _power = Stream.Power > _power ? Mathf.Lerp(_power, Stream.Power, 0.3f) : _power * 0.99f;
            SetVolume(volume);
        }

        public void SetVolume(float volume) =>
            Stream.Volume = volume * Mathf.Clamp(Mathf.Pow(WantedPower / _power, Evening), Softest, Loudest) * (Manner == VoiceManner.Radio ? RadioVolume : 1f);

        /// <param name="view">Null without a match. Nobody is near then.</param>
        public void Update(IMatchView view, Vector3 ear, float farthest, float dt, double now)
        {
            bool near = Manner == VoiceManner.Near;
            Talks = now < _until && (view != null || !near);
            _reach.Follow(Talks && near ? Mathf.Min(farthest, CardRules.VoiceRadius(view, Body, VoiceScale.Step(view.Config.Survivor, Loudness))) : 0f, dt);
            if (!Talks || !near) return;
            Place = view.Survivor(Body).Position + Vector3.up * BarkVoices.HeadHeight;
            Metres = Vector3.Distance(Place, ear);
        }

        public void FallSilent() => _until = double.NegativeInfinity;
    }

    /// <summary>
    /// The voices of the others in a room, by seat: who speaks, from where, and how loud he has to be played. Muting happens
    /// here, before anything is unpacked, and nobody else learns of it. The sound itself comes from RoomVoices.
    /// </summary>
    internal sealed class TeamVoices
    {
        /// <summary>Beyond this share of its reach a voice is too faint to make the music step back.</summary>
        private const float FaintShare = 0.8f;
        private static readonly float Farthest = new NetSettings().VoiceRange;

        private readonly TeamVoice[] _voices = new TeamVoice[RoomState.SeatCount];
        private readonly HashSet<int> _muted = new HashSet<int>();
        private readonly Func<int, int> _personOf;
        private float _volume = 1f;

        /// <param name="personOf">Who has a seat now, or 0. Not by name: that goes to somebody else when he leaves.</param>
        public TeamVoices(Func<int, int> personOf) => _personOf = personOf;

        /// <summary>Null until whoever has the seat has spoken.</summary>
        public TeamVoice this[int seat] => _voices[seat];
        /// <summary>One bit for every survivor whose player speaks now: from where he stands, and over the radio.</summary>
        public int Near { get; private set; }
        public int Radio { get; private set; }
        /// <summary>Somebody speaks and is not too far away to be understood.</summary>
        public bool IsHeard { get; private set; }

        public bool IsTalking(int seat) => _voices[seat] != null && _voices[seat].Talks;
        public bool IsMuted(int seat) => _muted.Contains(_personOf(seat));

        /// <summary>Holds as long as this player stays in the room, also when the other one goes and comes back.</summary>
        public void Mute(int seat, bool muted)
        {
            int person = _personOf(seat);
            if (person == 0) return;
            if (!muted) _muted.Remove(person);
            else if (_muted.Add(person) && _voices[seat] != null)
            {
                // What has arrived already is not played any more.
                _voices[seat].Stream.Volume = 0f;
                _voices[seat].FallSilent();
            }
        }

        public void Apply(GameSettings settings)
        {
            float volume = settings.voiceVolume / 100f;
            _volume = volume * volume;
            for (int seat = 0; seat < _voices.Length; seat++) if (IsTalking(seat)) _voices[seat].SetVolume(_volume);
        }

        public void Hear(in VoicePacket packet, double now)
        {
            int person = _personOf(packet.Seat);
            if (person == 0 || _muted.Contains(person)) return;
            ref TeamVoice voice = ref _voices[packet.Seat];
            // Somebody else has the seat now.
            if (voice == null || voice.Person != person) voice = new TeamVoice(person);
            voice.Hear(packet, _volume, now);
        }

        /// <summary>Once per frame, after everybody has moved.</summary>
        /// <param name="view">Null without a match.</param>
        public void Update(IMatchView view, Vector3 ear, float dt, double now)
        {
            Near = Radio = 0;
            IsHeard = false;
            foreach (TeamVoice voice in _voices)
            {
                if (voice == null) continue;
                voice.Update(view, ear, Farthest, dt, now);
                if (!voice.Talks) continue;
                if (voice.Manner == VoiceManner.Radio) Radio |= 1 << voice.Body;
                else Near |= 1 << voice.Body;
                IsHeard |= voice.Manner != VoiceManner.Near || voice.Metres < voice.Reach * FaintShare;
            }
        }
    }
}
