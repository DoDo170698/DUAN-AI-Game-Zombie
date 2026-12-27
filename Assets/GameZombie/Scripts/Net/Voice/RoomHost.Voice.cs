using GameZombie.Sim;

namespace GameZombie.Net
{
    /// <summary>Voices go through the host, who passes them on only to those who can hear them.</summary>
    public sealed partial class RoomHost
    {
        private readonly VoiceRelay _relay;
        private readonly byte[] _voice = new byte[VoicePacket.MostBytes];

        /// <summary>Somebody spoke whom the host's own player can hear. What the packet points to is used again after the call.</summary>
        public event HandleVoice Heard;
        /// <summary>Voices that came too often, twice or much too late.</summary>
        public int DroppedVoices => _relay.Dropped;

        /// <summary>The host's own player speaks.</summary>
        public void Say(in VoicePacket packet)
        {
            VoicePacket said = packet;
            said.Seat = State.HostSeat;
            if (!_closed && _relay.Accepts(said.Seat, said.Number, _seconds)) PassOn(said, _match?.OwnBody ?? said.Seat);
        }

        private void OnVoice(Guest guest, byte[] packet, int length)
        {
            // Nobody speaks for somebody else.
            if (!VoicePacket.TryRead(packet, length, out VoicePacket said) || said.Seat != guest.Seat || !_relay.Accepts(said.Seat, said.Number, _seconds)) return;
            PassOn(said, _match?.BodyOf(guest.Peer) ?? said.Seat);
        }

        private void PassOn(VoicePacket said, int body)
        {
            // In the lobby, while a match loads and after its end everybody is together. Else only those hear and speak who are in the match.
            bool together = _match == null || Holds || _view.Match.Phase == MatchPhase.Ended;
            if (!together && body < 0) return;
            said.Body = together ? said.Seat : body;
            float reach = together ? 0f : _relay.Reach(said.Seat, _view, body, said.Loudness);
            int length = 0;
            foreach (Guest guest in _guests)
            {
                if (guest.Seat == said.Seat || !together && IsBusy(guest) || !Hears(_match?.BodyOf(guest.Peer) ?? -1, out VoiceManner manner)) continue;
                if (length == 0 || manner != said.Manner)
                {
                    said.Manner = manner;
                    length = NetProtocol.Seal(_voice, said.Write(_voice));
                    (said.Data, said.At) = (_voice, VoicePacket.HeaderBytes);
                }
                _line.Send(guest.Peer, _voice, length);
            }
            if (said.Seat == State.HostSeat || Heard == null || !Hears(_match?.OwnBody ?? -1, out said.Manner)) return;
            Heard(said);

            bool Hears(int ear, out VoiceManner manner)
            {
                manner = VoiceManner.Room;
                return together || ear >= 0 && VoiceRelay.Hears(_view, ear, body, reach, out manner);
            }
        }

        /// <summary>The state of the match goes first: a line that loses much of it carries no voices until it has recovered.</summary>
        private bool IsBusy(Guest guest)
        {
            float lost = _match.SenderOf(guest.Peer)?.Lost ?? 1f;
            return guest.Busy = lost > (guest.Busy ? _settings.VoiceLossLimit * 0.4f : _settings.VoiceLossLimit);
        }
    }
}
