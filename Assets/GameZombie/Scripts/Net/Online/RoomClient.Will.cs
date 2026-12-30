namespace GameZombie.Net
{
    /// <summary>What a guest keeps in case the host goes.</summary>
    public sealed partial class RoomClient
    {
        private readonly WillParts _willParts = new WillParts();
        private byte _willId;

        /// <summary>The newest one of the host. Null until the first has arrived.</summary>
        public RoomWill Will { get; private set; }
        /// <summary>This machine sits behind a router that makes it hard for others to get in, see OnlineGuest.IsHard.</summary>
        public bool IsHard { get; set; }

        private void ReadWill(byte[] packet, int length)
        {
            Silence = 0f;
            Match?.HostIsThere();
            RoomWill will = _willParts.Add(packet, length, out byte id);
            if (will != null) (Will, _willId) = (will, id);
        }
    }
}
