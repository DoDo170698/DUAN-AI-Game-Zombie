using System;
using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Net
{
    /// <summary>
    /// The host's rules for voices: who may speak how often, and who hears whom. The host alone decides, so a changed game
    /// cannot listen to people who are out of reach. It reads the match and never changes it.
    /// </summary>
    internal sealed class VoiceRelay
    {
        private struct Speaker
        {
            public double At; public float Allowance; public ushort Newest; public uint Seen; public VoiceReach Reach;
        }

        /// <summary>Without a packet for so long, any number may come next.</summary>
        private const double RestSeconds = 1.0;

        private readonly NetSettings _settings;
        private readonly Speaker[] _speakers = new Speaker[RoomState.SeatCount];

        public VoiceRelay(NetSettings settings)
        {
            _settings = settings;
            for (int seat = 0; seat < _speakers.Length; seat++) Forget(seat);
        }

        /// <summary>Packets that came too often, twice or much too late.</summary>
        public int Dropped { get; private set; }

        /// <summary>Somebody else has the seat now.</summary>
        public void Forget(int seat) => _speakers[seat] = new Speaker { At = double.NegativeInfinity };

        /// <summary>Every packet once, not too old and not too often.</summary>
        public bool Accepts(int seat, ushort number, double now)
        {
            ref Speaker speaker = ref _speakers[seat];
            double passed = now - speaker.At;
            bool rested = passed > RestSeconds;
            speaker.Allowance = rested ? _settings.VoiceBurst : Mathf.Min(_settings.VoiceBurst, speaker.Allowance + (float)passed * _settings.VoicePacketsPerSecond);
            speaker.At = now;
            speaker.Reach.Follow(0f, rested ? 1000f : (float)passed);
            int ahead = (short)(number - speaker.Newest);
            bool known = !rested && ahead <= 0 && (ahead <= -32 || (speaker.Seen >> -ahead & 1u) != 0u);
            if (known || speaker.Allowance < 1f)
            {
                Dropped++;
                return false;
            }
            speaker.Allowance -= 1f;
            if (!rested && ahead <= 0)
            {
                speaker.Seen |= 1u << -ahead;
                return true;
            }
            speaker.Seen = rested || ahead >= 32 ? 1u : speaker.Seen << ahead | 1u;
            speaker.Newest = number;
            return true;
        }

        /// <summary>Everybody within this distance of the speaker gets the packet.</summary>
        public float Reach(int seat, IMatchView view, int body, byte loudness)
        {
            ref VoiceReach reach = ref _speakers[seat].Reach;
            reach.Follow(CardRules.VoiceRadius(view, body, VoiceScale.Step(view.Config.Survivor, loudness)), 0f);
            return Mathf.Min(reach.Metres + _settings.VoiceMargin, _settings.VoiceRange);
        }

        /// <summary>The living hear each other when they are near. Whoever is dead takes part by radio.</summary>
        public static bool Hears(IMatchView view, int listener, int speaker, float reach, out VoiceManner manner)
        {
            ref readonly SurvivorState to = ref view.Survivor(listener), from = ref view.Survivor(speaker);
            manner = to.Life == LifeState.Dead || from.Life == LifeState.Dead ? VoiceManner.Radio : VoiceManner.Near;
            return manner == VoiceManner.Radio || (to.Position - from.Position).sqrMagnitude <= reach * reach;
        }
    }
}
