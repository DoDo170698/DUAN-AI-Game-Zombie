using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using GameZombie.Net;
using NUnit.Framework;

namespace GameZombie.Tests
{
    /// <summary>Two machines that know the same code find a way to each other, or say quickly why not.</summary>
    public sealed class OnlineTests
    {
        private const float Frame = 1f / 60f;
        private const string Code = "K7XM4QPT";

        // The code --------------------------------------------------------------------------------

        [Test]
        public void Code_IsReadAsPeopleTypeIt()
        {
            foreach (string typed in new[] { "K7XM-4QPT", "k7xm4qpt", " k7xm 4qpt ", "K7XM – 4QPT", "k-7-x-m-4-q-p-t" })
            {
                Assert.That(RoomCode.TryRead(typed, out string code), Is.True, typed);
                Assert.That(code, Is.EqualTo(Code));
                Assert.That(RoomCode.IsWrong(typed), Is.False, typed);
            }
            Assert.That(RoomCode.Show(Code), Is.EqualTo("K7XM-4QPT"));
        }

        [TestCase("", false)]
        [TestCase(null, false)]
        [TestCase("K7XM-4Q", false)]
        [TestCase("K7XM-4QPTT", true)]
        [TestCase("K0XM-4QPT", true)]
        [TestCase("192.168.1.20", true)]
        [TestCase("KĐXM-4QPT", true)]
        public void Code_TellsUnfinishedFromWrong(string typed, bool wrong)
        {
            Assert.That(RoomCode.TryRead(typed, out _), Is.False);
            Assert.That(RoomCode.IsWrong(typed), Is.EqualTo(wrong));
        }

        [TestCase("K7XM-4QPT")]
        [TestCase("Mã phòng: k7xm-4qpt nha")]
        [TestCase("My code K7XM 4QPT")]
        [TestCase("Vào đi\r\nk7xm – 4qpt\r\n")]
        [TestCase("(K7XM4QPT)")]
        public void Code_IsFoundInWhatAFriendWrote(string copied)
        {
            Assert.That(RoomCode.TryFind(copied, out string code), Is.True);
            Assert.That(code, Is.EqualTo(Code));
        }

        [TestCase("")]
        [TestCase(null)]
        [TestCase("1234 5678")]
        [TestCase("Đơn hàng K7XM4QPTT đã giao")]
        [TestCase("https://example.com/xK7XM-4QPT")]
        public void Code_IsNotFoundWhereThereIsNone(string copied) => Assert.That(RoomCode.TryFind(copied, out _), Is.False);

        [Test]
        public void Code_UsesEverySignAndNoOther()
        {
            var seen = new HashSet<char>();
            var codes = new HashSet<string>();
            for (int i = 0; i < 2000; i++)
            {
                string code = RoomCode.New();
                Assert.That(RoomCode.TryRead(RoomCode.Show(code), out string read) && read == code, code);
                codes.Add(code);
                foreach (char sign in code) seen.Add(sign);
            }
            Assert.That(codes.Count, Is.EqualTo(2000), "No code comes twice.");
            Assert.That(seen.Count, Is.EqualTo(RoomCode.Signs.Length));
            Assert.That(RoomCode.Signs.Intersect("0O1ILAEUYDW"), Is.Empty);
        }

        [Test]
        public void Keys_AreTheSameForTheSameCodeOnly()
        {
            RoomKeys one = RoomKeys.From(Code), same = RoomKeys.From(Code), other = RoomKeys.From("K7XM4QPV");
            Assert.That(same.Topic, Is.EqualTo(one.Topic));
            Assert.That(same.Line, Is.EqualTo(one.Line));
            Assert.That(one.Topic, Does.Match("^[0-9a-f]{32}$"), "The name of the topic gives nothing away.");
            foreach (byte[] key in new[] { one.Way, one.Line, other.Mail }) Assert.That(key, Is.Not.EqualTo(one.Mail));
            Assert.That(other.Topic, Is.Not.EqualTo(one.Topic));
        }

        // Letters and packets ------------------------------------------------------------------------

        private static byte[] Key(byte first) => Enumerable.Range(first, 32).Select(i => (byte)i).ToArray();
        private static IPEndPoint At(string address, int port) => new IPEndPoint(IPAddress.Parse(address), port);

        [Test]
        public void Letter_ArrivesAsItWasWrittenAndHidesEverything()
        {
            var letter = new Letter { Kind = LetterKind.Knock, Session = 0xFEDCBA9876543210ul, Reign = 3, Addresses = new List<IPEndPoint> { At("192.168.1.10", 27015), At("198.51.100.7", 40001), At("2001:db8::7", 65535) } };
            string text = letter.Seal(Key(1)), again = letter.Seal(Key(1)), empty = new Letter { Kind = LetterKind.Moved }.Seal(Key(1));
            Assert.That(Letter.TryOpen(Key(1), text, out Letter read), Is.True);
            Assert.That((read.Kind, read.Session, read.Reign), Is.EqualTo((letter.Kind, letter.Session, letter.Reign)));
            Assert.That(read.Addresses, Is.EqualTo(letter.Addresses));
            Assert.That(text, Does.Match("^[A-Za-z0-9_-]+$").And.Not.EqualTo(again), "The same words look different every time.");
            Assert.That(empty.Length, Is.EqualTo(text.Length).And.LessThan(4096), "The length says nothing either.");
            Assert.That(Letter.TryOpen(Key(2), text, out _), Is.False, "another key");
        }

        [Test]
        public void Letter_OfSomebodyElseIsNoLetter()
        {
            string text = new Letter { Kind = LetterKind.Answer, Session = 5ul, Addresses = new List<IPEndPoint> { At("198.51.100.7", 40001) } }.Seal(Key(1));
            var random = new Random(3);
            for (int i = 0; i < 300; i++)
            {
                char[] changed = text.ToCharArray();
                int at = random.Next(changed.Length - 1);
                changed[at] = changed[at] == 'A' ? 'B' : 'A';
                Assert.That(Letter.TryOpen(Key(1), new string(changed), out _), Is.False);
                Assert.DoesNotThrow(() => Letter.TryOpen(Key(1), new string(Enumerable.Range(0, random.Next(400)).Select(_ => (char)random.Next(32, 300)).ToArray()), out _));
            }
            Assert.That(Letter.TryOpen(Key(1), null, out _), Is.False);
        }

        /// <summary>Nobody gets a player's machine to send packets to a group, to everybody or to itself.</summary>
        [Test]
        public void Letter_NamesOnlySingleMachines()
        {
            var places = new List<IPEndPoint> { At("127.0.0.1", 9), At("224.0.0.1", 9), At("255.255.255.255", 9), At("0.0.0.0", 9), At("::1", 9), At("ff02::1", 9), At("fe80::1", 9), At("::ffff:127.0.0.1", 9), At("10.0.0.1", 9) };
            Assert.That(Letter.TryOpen(Key(1), new Letter { Kind = LetterKind.Knock, Addresses = places }.Seal(Key(1)), out Letter read), Is.True);
            Assert.That(read.Addresses, Is.EqualTo(new[] { At("10.0.0.1", 9) }));
        }

        [Test]
        public void Mailbox_ReadsTheLinesOfTheServer()
        {
            Assert.That(NtfyMailbox.TryReadLine("{\"id\":\"sPs71M8A2T\",\"time\":1643935928,\"expires\":1643936928,\"event\":\"message\",\"topic\":\"mytopic\",\"message\":\"abcdefghijklmnop_-09\"}", out string text), Is.True);
            Assert.That(text, Is.EqualTo("abcdefghijklmnop_-09"));
            foreach (string other in new[]
                { "{\"id\":\"x\",\"time\":1,\"event\":\"open\",\"topic\":\"mytopic\"}", "{\"id\":\"x\",\"time\":1,\"event\":\"keepalive\",\"topic\":\"mytopic\"}", "{\"event\":\"message\",\"message\":\"Hello, somebody else\"}", "", "<html>" })
                Assert.That(NtfyMailbox.TryReadLine(other, out _), Is.False, other);
        }

        [Test]
        public void Way_IsOpenedOnlyByWhoKnowsTheCode()
        {
            var packet = new byte[64];
            int length = Way.Write(packet, Key(1), WayKind.Asks, 77ul);
            Assert.That(Way.TryRead(packet, length, Key(1), out WayKind kind, out ulong session), Is.True);
            Assert.That((kind, session), Is.EqualTo((WayKind.Asks, 77ul)));
            Assert.That(Way.TryRead(packet, length, Key(2), out _, out _), Is.False);
            Assert.That(Way.TryRead(packet, length - 1, Key(1), out _, out _), Is.False);
            for (int i = 0; i < length; i++)
            {
                packet[i] ^= 1;
                Assert.That(Way.TryRead(packet, length, Key(1), out _, out _), Is.False, "byte " + i);
                packet[i] ^= 1;
            }
        }

        // RFC 5769 ----------------------------------------------------------------------------------

        [TestCase("192.0.2.1", "01 01 00 3c 21 12 a4 42 b7 e7 a7 01 bc 34 d6 86 fa 87 df ae 80 22 00 0b 74 65 73 74 20 76 65 63 74 6f 72 20 00 20 00 08 00 01 a1 47 e1 12 a6 43" +
            "00 08 00 14 2b 91 f5 99 fd 9e 90 c3 8c 74 89 f9 2a f9 ba 53 f0 6b e7 d7 80 28 00 04 c0 7d 4c 96")]
        [TestCase("2001:db8:1234:5678:11:2233:4455:6677", "01 01 00 48 21 12 a4 42 b7 e7 a7 01 bc 34 d6 86 fa 87 df ae 80 22 00 0b 74 65 73 74 20 76 65 63 74 6f 72 20 00 20 00 14 00 02 a1 47" +
            "01 13 a9 fa a5 d3 f1 79 bc 25 f4 b5 be d2 b9 d9 00 08 00 14 a3 82 95 4e 4b e6 7b f1 17 84 c9 7c 82 92 c2 75 bf e3 ed 41 80 28 00 04 c8 fb 0b 4c")]
        public void Stun_ReadsTheAnswersOfTheRfc(string address, string answer)
        {
            byte[] packet = CryptoTests.Hex(answer), id = CryptoTests.Hex("b7 e7 a7 01 bc 34 d6 86 fa 87 df ae");
            Assert.That(Stun.TryRead(packet, packet.Length, id, out IPEndPoint seen), Is.True);
            Assert.That(seen, Is.EqualTo(At(address, 32853)));
            for (int length = 0; length < packet.Length; length++) Assert.That(Stun.TryRead(packet, length, id, out _), Is.False, "cut off after " + length);
            id[3] ^= 1;
            Assert.That(Stun.TryRead(packet, packet.Length, id, out _), Is.False, "the answer to another question");
        }

        [Test]
        public void Stun_AsksInTwentyBytesAndSurvivesNoise()
        {
            byte[] packet = new byte[64], id = Key(5).Take(12).ToArray();
            Assert.That(Stun.WriteRequest(packet, id), Is.EqualTo(20));
            Assert.That(packet.Take(20), Is.EqualTo(CryptoTests.Hex("00 01 00 00 21 12 a4 42").Concat(id)));
            var random = new Random(4);
            for (int i = 0; i < 5000; i++)
            {
                random.NextBytes(packet);
                (packet[0], packet[1], packet[2]) = (1, 1, 0);
                CryptoTests.Hex("21 12 a4 42").CopyTo(packet, 4);
                id.CopyTo(packet, 8);
                Assert.DoesNotThrow(() => Stun.TryRead(packet, random.Next(packet.Length + 1), id, out _));
            }
        }

        // Ways through routers ------------------------------------------------------------------------

        private sealed class Meeting
        {
            public readonly NatLab Lab = new NatLab();
            public OnlineHost Host;
            public OnlineGuest Guest;

            public void Begin(NatLab.Machine host, NatLab.Machine guest, string code = Code)
            {
                Host = new OnlineHost(host, Code, 0, Lab.World(host));
                Guest = new OnlineGuest(guest, code, 10f, 0, Lab.World(guest));
            }

            public float Run(float seconds = 30f)
            {
                for (float left = seconds; left > 0f && Guest.State < SearchState.Found; left -= Frame) Step();
                return Lab.Now;
            }

            public void Step()
            {
                Lab.Step(Frame);
                Host?.Update(Frame);
                Guest.Update(Frame);
            }

            public void ExpectFound(string address)
            {
                float seconds = Run();
                Assert.That((Guest.State, Guest.Trouble), Is.EqualTo((SearchState.Found, SearchTrouble.None)));
                Assert.That(Guest.Host.Address, Is.EqualTo(IPAddress.Parse(address)));
                Assert.That(seconds, Is.LessThan(3f), "Nobody waits long.");
                Assert.That(Lab.Letters.Count, Is.EqualTo(2), "One knock and one answer.");
            }

            public void ExpectNoWay()
            {
                float seconds = Run();
                Assert.That((Guest.State, Guest.Trouble), Is.EqualTo((SearchState.Failed, SearchTrouble.NoWay)));
                Assert.That(seconds, Is.LessThan(12f));
            }
        }

        [Test]
        public void Way_InTheSameHouse()
        {
            var meeting = new Meeting();
            NatLab.Network home = meeting.Lab.Home(out _);
            meeting.Begin(meeting.Lab.Computer(home, "192.168.1.10"), meeting.Lab.Computer(home, "192.168.1.11"));
            meeting.ExpectFound("192.168.1.10");
        }

        /// <summary>Two houses with the same addresses inside, as most have. The strictest filter there is without other ports.</summary>
        [Test]
        public void Way_BetweenTwoUsualRouters()
        {
            var meeting = new Meeting();
            meeting.Begin(meeting.Lab.Computer(meeting.Lab.Home(out _), "192.168.1.10"), meeting.Lab.Computer(meeting.Lab.Home(out _), "192.168.1.10"));
            meeting.ExpectFound("198.51.100.1");
            Assert.That((meeting.Host.IsHard, meeting.Guest.IsHard), Is.EqualTo((false, false)));
        }

        /// <summary>One of the two takes a new port for everybody. The other lets the address in, whatever the port.</summary>
        [TestCase(true, false, NatFilter.Address)]
        [TestCase(true, false, NatFilter.Open)]
        [TestCase(false, true, NatFilter.Address)]
        [TestCase(false, true, NatFilter.Open)]
        public void Way_WhenOneRouterChangesPorts(bool hostIsHard, bool guestIsHard, NatFilter other)
        {
            var meeting = new Meeting();
            NatLab.Machine host = meeting.Lab.Computer(meeting.Lab.Home(out NatLab.Router ofHost), "192.168.1.10"), guest = meeting.Lab.Computer(meeting.Lab.Home(out NatLab.Router ofGuest), "10.0.0.2");
            (ofHost.Symmetric, ofGuest.Symmetric) = (hostIsHard, guestIsHard);
            (ofHost.Filter, ofGuest.Filter) = (hostIsHard ? NatFilter.Port : other, guestIsHard ? NatFilter.Port : other);
            meeting.Begin(host, guest);
            meeting.ExpectFound("198.51.100.1");
            Assert.That((meeting.Host.IsHard, meeting.Guest.IsHard), Is.EqualTo((hostIsHard, guestIsHard)));
        }

        [TestCase(true, true)]
        [TestCase(true, false)]
        [TestCase(false, true)]
        public void Way_IsNotThereBetweenHardRouters(bool hostIsHard, bool guestIsHard)
        {
            var meeting = new Meeting();
            NatLab.Machine host = meeting.Lab.Computer(meeting.Lab.Home(out NatLab.Router ofHost), "192.168.1.10"), guest = meeting.Lab.Computer(meeting.Lab.Home(out NatLab.Router ofGuest), "10.0.0.2");
            (ofHost.Symmetric, ofGuest.Symmetric) = (hostIsHard, guestIsHard);
            meeting.Begin(host, guest);
            meeting.ExpectNoWay();
        }

        [Test]
        public void Way_OverIPv6DoesNotMindHardRouters()
        {
            var meeting = new Meeting();
            NatLab.Machine host = meeting.Lab.Computer(meeting.Lab.Home(out NatLab.Router ofHost), "192.168.1.10", "2001:db8:1::10"), guest = meeting.Lab.Computer(meeting.Lab.Home(out NatLab.Router ofGuest), "192.168.1.10", "2001:db8:2::10");
            ofHost.Symmetric = ofGuest.Symmetric = true;
            meeting.Begin(host, guest);
            meeting.ExpectFound("2001:db8:1::10");
        }

        /// <summary>Two customers of a provider who gives them no address of their own: both are behind his router as well.</summary>
        [TestCase(true)]
        [TestCase(false)]
        public void Way_BehindTheRouterOfTheSameProvider(bool hairpin)
        {
            var meeting = new Meeting();
            NatLab.Network provider = meeting.Lab.Home(out NatLab.Router shared);
            shared.Hairpin = hairpin;
            meeting.Begin(meeting.Lab.Computer(meeting.Lab.Home(out _, provider, "100.64.0.5"), "192.168.1.10"), meeting.Lab.Computer(meeting.Lab.Home(out _, provider, "100.64.0.6"), "192.168.1.20"));
            if (hairpin) meeting.ExpectFound("198.51.100.1");
            else meeting.ExpectNoWay();
        }

        [Test]
        public void Way_IsFoundOnABadLine()
        {
            var meeting = new Meeting();
            meeting.Lab.Loss = 0.4f;
            meeting.Begin(meeting.Lab.Computer(meeting.Lab.Home(out _), "192.168.1.10"), meeting.Lab.Computer(meeting.Lab.Home(out _), "192.168.1.11"));
            Assert.That(meeting.Run(), Is.LessThan(6f));
            Assert.That(meeting.Guest.State, Is.EqualTo(SearchState.Found));
        }

        [Test]
        public void Knock_IsRepeatedWhenALetterGetsLost()
        {
            var meeting = new Meeting();
            meeting.Begin(meeting.Lab.Computer(meeting.Lab.Home(out _), "192.168.1.10"), meeting.Lab.Computer(meeting.Lab.Home(out _), "192.168.1.11"));
            meeting.Lab.LetterLoss = 1f;
            for (int i = 0; i < 120; i++) meeting.Step();
            Assert.That(meeting.Lab.Letters.Count, Is.EqualTo(1));
            meeting.Lab.LetterLoss = 0f;
            Assert.That(meeting.Run(), Is.LessThan(8f));
            Assert.That(meeting.Guest.State, Is.EqualTo(SearchState.Found));
        }

        // When there is no room -------------------------------------------------------------------------

        [Test]
        public void Search_SaysThatNobodyAnswers()
        {
            var meeting = new Meeting();
            meeting.Begin(meeting.Lab.Computer(meeting.Lab.Home(out _), "192.168.1.10"), meeting.Lab.Computer(meeting.Lab.Home(out _), "192.168.1.11"), "K7XM4QPV");
            Assert.That(meeting.Run(), Is.LessThan(12f));
            Assert.That((meeting.Guest.State, meeting.Guest.Trouble), Is.EqualTo((SearchState.Failed, SearchTrouble.NoRoom)));
            Assert.That(meeting.Lab.Letters.Count, Is.LessThanOrEqualTo(3), "The server of somebody else is not flooded.");
        }

        [Test]
        public void Search_SaysThatTheServersAreAway()
        {
            var meeting = new Meeting();
            meeting.Lab.BoardWorks = meeting.Lab.StunWorks = false;
            meeting.Begin(meeting.Lab.Computer(meeting.Lab.Home(out _), "192.168.1.10"), meeting.Lab.Computer(meeting.Lab.Home(out _), "192.168.1.11"));
            Assert.That(meeting.Run(), Is.LessThan(13f));
            Assert.That((meeting.Guest.State, meeting.Guest.Trouble), Is.EqualTo((SearchState.Failed, SearchTrouble.NoService)));
            Assert.That(meeting.Host.State, Is.EqualTo(DoorState.Unreachable));
            foreach (string report in new[] { meeting.Host.Report, meeting.Guest.Report }) Assert.That(report, Is.EqualTo("letters Failed (no board), no word from STUN"), "The log says why.");
            meeting.Lab.BoardWorks = true;
            meeting.Step();
            Assert.That(meeting.Host.State, Is.EqualTo(DoorState.Open), "The door opens as soon as it can.");
        }

        /// <summary>Players send their log around. It must not tell where they live, nor let anybody into the room.</summary>
        [Test]
        public void Report_NamesNeitherAnAddressNorTheCode()
        {
            var meeting = new Meeting();
            meeting.Begin(meeting.Lab.Computer(meeting.Lab.Home(out _), "192.168.1.10"), meeting.Lab.Computer(meeting.Lab.Home(out _), "192.168.1.11"), "K7XM4QPV");
            meeting.Run();
            foreach (string report in new[] { meeting.Host.Report, meeting.Guest.Report }) Assert.That(report, Is.EqualTo("letters Open, STUN answers"));
        }

        /// <summary>The servers that tell addresses are away, but in one house the own ones are enough.</summary>
        [Test]
        public void Way_InTheSameHouseWithoutStun()
        {
            var meeting = new Meeting();
            meeting.Lab.StunWorks = false;
            NatLab.Network home = meeting.Lab.Home(out _);
            meeting.Begin(meeting.Lab.Computer(home, "192.168.1.10"), meeting.Lab.Computer(home, "192.168.1.11"));
            meeting.ExpectFound("192.168.1.10");
        }

        // Another host ----------------------------------------------------------------------------------

        [Test]
        public void Search_FindsTheNewHostOfARoom()
        {
            var meeting = new Meeting();
            NatLab lab = meeting.Lab;
            NatLab.Machine old = lab.Computer(lab.Home(out _), "192.168.1.10"), heir = lab.Computer(lab.Home(out _), "192.168.1.11"), third = lab.Computer(lab.Home(out _), "192.168.1.12");
            // The old host is cut off but does not know it yet, so it still answers letters. A friend looks for the next one.
            meeting.Host = new OnlineHost(old, Code, 0, lab.World(old));
            meeting.Guest = new OnlineGuest(third, Code, 20f, 1, lab.World(third));
            for (int i = 0; i < 180; i++) meeting.Step();
            Assert.That(meeting.Guest.State, Is.EqualTo(SearchState.Asking), "The old one is not meant.");
            Assert.That(meeting.Host.IsReplaced, Is.False);
            var next = new OnlineHost(heir, Code, 1, lab.World(heir));
            for (int i = 0; i < 180 && meeting.Guest.State != SearchState.Found; i++)
            {
                next.Update(Frame);
                meeting.Step();
            }
            Assert.That(meeting.Guest.State, Is.EqualTo(SearchState.Found));
            Assert.That(meeting.Guest.Host.Address, Is.EqualTo(IPAddress.Parse("198.51.100.2")));
            Assert.That(meeting.Host.IsReplaced, Is.True, "Who has been away learns that the room has gone on.");
        }

        /// <summary>His line was away when the room went on without him, so he has not heard who has it now.</summary>
        [Test]
        public void Door_OfAnOldHostAsksWhoHasTheRoom()
        {
            var meeting = new Meeting();
            NatLab lab = meeting.Lab;
            meeting.Begin(lab.Computer(lab.Home(out _), "192.168.1.10"), lab.Computer(lab.Home(out _), "192.168.1.11"));
            for (int i = 0; i < 600; i++) meeting.Step();
            meeting.Host.AskWhoIsHost();
            for (int i = 0; i < 60; i++) meeting.Step();
            Assert.That(meeting.Host.IsReplaced, Is.False, "Nobody has it.");

            // The next one opens the door while no letter arrives anywhere.
            NatLab.Machine heir = lab.Computer(lab.Home(out _), "192.168.1.12");
            lab.LetterLoss = 1.1f;
            var next = new OnlineHost(heir, Code, 1, lab.World(heir));
            void Both(int frames)
            {
                for (int i = 0; i < frames; i++)
                {
                    next.Update(Frame);
                    meeting.Step();
                }
            }
            Both(600);
            // A line that hangs looks like an open one: the first question goes nowhere.
            meeting.Host.AskWhoIsHost();
            Both(60);
            lab.LetterLoss = 0f;
            int letters = lab.Letters.Count;
            Both(120);
            Assert.That(meeting.Host.IsReplaced, Is.False);
            Both((int)(45f / Frame));
            Assert.That((meeting.Host.IsReplaced, next.IsReplaced), Is.EqualTo((true, false)));
            Both((int)(90f / Frame));
            Assert.That(lab.Letters.Count - letters, Is.EqualTo(2), "One question and one answer, and no more questions after that.");
        }

        /// <summary>The last guest of a host has gone while another one is on his way in.</summary>
        [Test]
        public void Search_GoesOnWhenItsOwnHostAsks()
        {
            var meeting = new Meeting();
            NatLab.Machine host = meeting.Lab.Computer(meeting.Lab.Home(out NatLab.Router ofHost), "192.168.1.10"), guest = meeting.Lab.Computer(meeting.Lab.Home(out NatLab.Router ofGuest), "10.0.0.2");
            ofHost.Symmetric = ofGuest.Symmetric = true;
            meeting.Begin(host, guest);
            for (int i = 0; i < 600 && meeting.Guest.State != SearchState.Connecting; i++) meeting.Step();
            meeting.Host.AskWhoIsHost();
            for (int i = 0; i < 60; i++) meeting.Step();
            Assert.That(meeting.Lab.Letters.Count, Is.EqualTo(3), "A knock, an answer and the question.");
            Assert.That(meeting.Guest.State, Is.EqualTo(SearchState.Connecting));
            meeting.ExpectNoWay();
        }

        // Strangers -------------------------------------------------------------------------------------

        [Test]
        public void Door_IsDeafToWhoeverDoesNotKnowTheCode()
        {
            var meeting = new Meeting();
            NatLab lab = meeting.Lab;
            NatLab.Machine host = lab.Computer(lab.Home(out _), "192.168.1.10");
            meeting.Begin(host, lab.Computer(lab.Home(out _), "192.168.1.11"));
            for (int i = 0; i < 30; i++) meeting.Step();
            int packets = host.Packets, letters = lab.Letters.Count;
            var random = new Random(9);
            for (int i = 0; i < 300; i++)
            {
                lab.PostToAll(new Letter { Kind = LetterKind.Knock, Session = (ulong)i, Addresses = new List<IPEndPoint> { At("198.51.100.99", 7) } }.Seal(Key((byte)i)));
                var packet = new byte[Way.Bytes];
                random.NextBytes(packet);
                (packet[0], packet[1]) = (Way.Mark, (byte)(1 + i % 3));
                // Past the router, as if it let everything in.
                host.Network.Send(At("198.51.100.99", 7), At("192.168.1.10", host.Port), packet);
            }
            lab.PostToAll(new string('A', 4096));
            lab.Step(0.1f);
            meeting.Host.Update(Frame);
            Assert.That((host.Packets, lab.Letters.Count), Is.EqualTo((packets, letters)));
        }

        /// <summary>More guests at once than there are seats: all get in, and the server sees two letters for each.</summary>
        [Test]
        public void Door_LetsManyInAtOnce()
        {
            var lab = new NatLab();
            NatLab.Machine at = lab.Computer(lab.Home(out _), "192.168.1.10");
            var host = new OnlineHost(at, Code, 0, lab.World(at));
            List<OnlineGuest> guests = Enumerable.Range(0, 7).Select(i => lab.Computer(lab.Home(out _), "192.168.1." + (20 + i))).Select(machine => new OnlineGuest(machine, Code, 10f, 0, lab.World(machine))).ToList();
            for (int i = 0; i < 240; i++)
            {
                lab.Step(Frame);
                host.Update(Frame);
                foreach (OnlineGuest guest in guests) guest.Update(Frame);
            }
            Assert.That(guests.Select(guest => guest.State), Is.All.EqualTo(SearchState.Found));
            Assert.That(lab.Letters.Count, Is.EqualTo(14));
            Assert.That(host.Knocks, Is.EqualTo(7));
            // Nobody new has come, so it falls silent.
            for (int i = 0; i < 900; i++)
            {
                lab.Step(Frame);
                host.Update(Frame);
            }
            int packets = at.Packets;
            for (int i = 0; i < 300; i++) host.Update(Frame);
            Assert.That(at.Packets, Is.EqualTo(packets));
        }
    }
}
