using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;

namespace GameZombie.Net
{
    /// <summary>
    /// The servers of others that help two players to find each other: the only addresses on the Internet this game knows. They
    /// are asked for a room with a code and for nothing else, and none of them carries the game itself.
    /// </summary>
    public static class OnlineServices
    {
        /// <summary>They tell a machine under which address the Internet sees it (STUN, RFC 5389). All are asked, and one answer is enough.</summary>
        public static readonly string[] Stun = { "stun.cloudflare.com:3478", "stun.l.google.com:19302", "stun1.l.google.com:19302" };

        /// <summary>
        /// They pass sealed notes on (ntfy, https://docs.ntfy.sh). ntfy.sh may be used by any app for free and without an account as
        /// long as it is not abused; a public server of somebody else needs the leave of its owner before it stands here. With more
        /// than one, both sides use all of them, so one that works is enough.
        /// </summary>
        public static readonly string[] Mail = { "https://ntfy.sh" };

        /// <summary>The addresses behind the names, of both kinds. Names that cannot be found are left out.</summary>
        internal static async Task<IPEndPoint[]> FindStun(IEnumerable<string> servers)
        {
            var found = new List<IPEndPoint>();
            var asked = new List<(Task<IPAddress[]> Addresses, int Port)>();
            foreach (string server in servers)
            {
                int colon = server.LastIndexOf(':');
                asked.Add((Dns.GetHostAddressesAsync(server.Substring(0, colon)), int.Parse(server.Substring(colon + 1))));
            }
            foreach ((Task<IPAddress[]> addresses, int port) in asked)
                try
                {
                    IPAddress[] all = await addresses.ConfigureAwait(false);
                    // One of each kind: the others are the same server.
                    foreach (AddressFamily kind in new[] { AddressFamily.InterNetwork, AddressFamily.InterNetworkV6 })
                    {
                        IPAddress first = Array.Find(all, address => address.AddressFamily == kind);
                        if (first != null) found.Add(new IPEndPoint(first, port));
                    }
                }
                catch (Exception error) when (error is SocketException || error is ArgumentException)
                {
                    // No network, or this one is gone. Whoever asked sees that nobody answers.
                }
            return found.ToArray();
        }
    }
}
