using System.Collections.Generic;
using System.Linq;
using GameZombie.Net;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;

namespace GameZombie.Tests
{
    /// <summary>The wheel of words on its way through the network.</summary>
    public class QuickWordNetTests
    {
        private static InputPacket Through(InputPacket packet, out int bytes)
        {
            var data = new byte[256];
            bytes = packet.Write(data);
            var reader = new BitReader(data, bytes);
            reader.Read(8);
            var copy = new InputPacket();
            Assert.IsTrue(copy.Read(ref reader));
            return copy;
        }

        [Test]
        public void AWordGoesWithTheCommandAndSilenceCostsOneBit()
        {
            InputPacket Packet(QuickWord word)
            {
                var packet = new InputPacket { Count = 8, NewestCommand = 20 };
                for (int i = 0; i < 8; i++) packet.Commands[i] = new SurvivorCommand { Yaw = 10f, Word = i == 5 ? word : QuickWord.None };
                return packet;
            }
            Through(Packet(QuickWord.None), out int silent);
            for (int place = 0; place < QuickWords.Count; place++)
            {
                QuickWord word = QuickWords.At(place);
                InputPacket copy = Through(Packet(word), out int bytes);
                for (int i = 0; i < 8; i++) Assert.AreEqual(i == 5 ? word : QuickWord.None, copy.Commands[i].Word);
                Assert.That(bytes - silent, Is.InRange(3, 5));
                Assert.AreEqual(word, InputPacket.Rounded(new SurvivorCommand { Word = word }).Word);
            }
        }

        [Test]
        public void EverybodyIsToldOnceEvenOnABadLine()
        {
            var match = new NetFixture(crowd: false);
            TestClient speaker = match.Connect(1, loss: 0.2f, delay: 0.06f, jitter: 0.03f), listener = match.Connect(2, loss: 0.2f, delay: 0.1f);
            match.Seconds(3f);
            var said = new List<QuickWord>();
            for (int place = 0; place < QuickWords.Count; place++)
            {
                QuickWord word = QuickWords.At(place);
                said.Add(word);
                speaker.Brain.Command.Word = word;
                match.Ticks(1);
                speaker.Brain.Command.Word = QuickWord.None;
                match.Seconds(2.6f);
            }
            QuickWord[] Heard(IEnumerable<GameplayEvent> events) => events.Where(e => e.Type == GameplayEventType.QuickWordSaid).Select(e => (QuickWord)e.Param).ToArray();
            CollectionAssert.AreEqual(said, Heard(match.Events), "The host.");
            CollectionAssert.AreEqual(said, Heard(speaker.Events), "Whoever said it.");
            CollectionAssert.AreEqual(said, Heard(listener.Events), "Another player.");
            Assert.AreEqual(1, listener.Events.First(e => e.Type == GameplayEventType.QuickWordSaid).ActorId);
        }

        /// <summary>A guest who sends a word with every command is heard as often as everybody else.</summary>
        [Test]
        public void TheHostKeepsTheRestBetweenTwoWords()
        {
            var match = new NetFixture(crowd: false);
            TestClient loud = match.Connect(1);
            match.Seconds(1f);
            int step = 0;
            match.Seconds(10f, () => loud.Brain.Command.Word = (QuickWord)(++step % 9));
            Assert.That(match.Events.Count(e => e.Type == GameplayEventType.QuickWordSaid), Is.InRange(4, 6));
        }

        [Test]
        public void AWordThatDoesNotExistIsRefused()
        {
            var layout = new WorldLayout(6, 1, 2, 150, 0, WorldLayout.MostCircles);
            bool Reads(int actor, byte word)
            {
                var data = new byte[256];
                var writer = new BitWriter(data);
                EventCodec.Write(writer, new GameplayEvent { Type = GameplayEventType.QuickWordSaid, Tick = 4, ActorId = actor, Param = word, Value = 8f }, 5);
                var reader = new BitReader(data, writer.Bytes);
                EventCodec.Read(ref reader, 5, layout);
                return !reader.Failed;
            }
            Assert.IsTrue(Reads(0, 1) && Reads(5, 8));
            Assert.IsFalse(Reads(-1, 1) || Reads(6, 1) || Reads(0, 0) || Reads(0, 9));
        }
    }
}
