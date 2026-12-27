using System.Collections.Generic;
using System.Linq;
using GameZombie.Net;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;

namespace GameZombie.Tests
{
    public partial class RunNetTests
    {
        [Test]
        public void ADeadGuestWhoGoesOnAsABotSpeaksAndHearsFromThere()
        {
            var party = new Party(loss: 0f);
            Guest guest = party.Enter("Mai"), far = party.Enter("Vinh");
            party.Until(() => party.Host.State.People == 3, 3f);
            party.Start(RunCarry.Begin(7));
            party.Until(() => far.Net != null && far.Net.Begun && guest.Net != null && guest.Net.Begun, 5f);
            // The dead body lies far from everybody, and next to it is the bot she takes.
            for (int id = 0; id < 6; id++) party.Pinned[id] = new Vector3(id == 1 ? 60f : id == 3 ? 62f : id == 2 ? 0f : 200f + 40f * id, 0f, 0f);
            party.Run(0.5f);
            var heard = new List<VoicePacket>();
            var hers = new List<VoicePacket>();
            far.Room.Heard += (in VoicePacket packet) => heard.Add(packet);
            guest.Room.Heard += (in VoicePacket packet) => hers.Add(packet);
            ushort number = 0;
            void Talk()
            {
                heard.Clear();
                hers.Clear();
                for (int i = 0; i < 25; i++)
                {
                    var packet = new VoicePacket { Number = ++number, Time = (ushort)(2 * number), Loudness = 120, Data = new byte[VoiceFormat.MostDataBytes], Length = VoiceFormat.MostDataBytes };
                    guest.Room.Say(packet);
                    far.Room.Say(packet);
                    party.Run(0.03f);
                }
                party.Run(0.2f);
            }
            Talk();
            Assert.AreEqual((0, 0), (heard.Count, hers.Count), "60 m apart.");
            party.Kill(1);
            party.Run(0.2f);
            Talk();
            Assert.IsTrue(heard.Count > 20 && heard.All(packet => packet.Manner == VoiceManner.Radio && packet.Body == 1));
            Assert.IsTrue(hers.Count > 20 && hers.All(packet => packet.Manner == VoiceManner.Radio && packet.Body == 2));

            guest.Brain.Command = Hold(InteractKind.TakeBody);
            party.Until(() => party.Host.Match.BodyOf(guest.Wire.Number) == 3, 20f);
            guest.Brain.Command = default;
            Talk();
            Assert.AreEqual((0, 0), (heard.Count, hers.Count), "Alive again, and still far away.");
            party.Pinned[3] = new Vector3(5f, 0f, 0f);
            party.Run(0.2f);
            Talk();
            Assert.IsTrue(heard.Count > 20 && heard.All(packet => (packet.Seat, packet.Body, packet.Manner) == (1, 3, VoiceManner.Near)));
            Assert.IsTrue(hers.Count > 20 && hers.All(packet => packet.Manner == VoiceManner.Near));
        }
    }
}
