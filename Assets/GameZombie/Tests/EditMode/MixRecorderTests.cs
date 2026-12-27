using System;
using System.IO;
using System.Text;
using GameZombie.Client;
using NUnit.Framework;

namespace GameZombie.Tests
{
    public class MixRecorderTests
    {
        private const string Folder = ".tmp/test-results/mix/";
        private const int Rate = 48000;

        private static float[] Block()
        {
            var block = new float[2048];
            for (int i = 0; i < block.Length; i += 2)
            {
                block[i] = 0.5f;
                block[i + 1] = -0.25f;
            }
            return block;
        }

        [Test]
        public void SavesWhatTheListenerHearsAsAWavFile()
        {
            const int blocks = 3;
            float[] block = Block();
            using (var recorder = new MixRecorder(Folder + "stereo.wav", Rate))
            {
                for (int i = 0; i < blocks; i++)
                {
                    recorder.Push(block, 2);
                    recorder.Save();
                }
                Assert.AreEqual(0, recorder.Dropped);
            }
            byte[] file = File.ReadAllBytes(Folder + "stereo.wav");
            int data = blocks * block.Length * 2;
            Assert.AreEqual(44 + data, file.Length);
            Assert.AreEqual("RIFF", Encoding.ASCII.GetString(file, 0, 4));
            Assert.AreEqual(36 + data, BitConverter.ToInt32(file, 4));
            Assert.AreEqual("WAVEfmt ", Encoding.ASCII.GetString(file, 8, 8));
            Assert.AreEqual(2, BitConverter.ToInt16(file, 22), "Channels");
            Assert.AreEqual(Rate, BitConverter.ToInt32(file, 24));
            Assert.AreEqual(Rate * 4, BitConverter.ToInt32(file, 28), "Bytes per second");
            Assert.AreEqual(data, BitConverter.ToInt32(file, 40));
            Assert.AreEqual(0.5f, BitConverter.ToInt16(file, 44) / 32767f, 1e-4f, "Left");
            Assert.AreEqual(-0.25f, BitConverter.ToInt16(file, file.Length - 2) / 32767f, 1e-4f, "Right");
        }

        [Test]
        public void DropsWholeBlocksInsteadOfWaitingForTheDisk()
        {
            float[] block = Block();
            int kept;
            using (var recorder = new MixRecorder(Folder + "full.wav", Rate))
            {
                int pushes = 0;
                while (recorder.Dropped == 0 && pushes < 100000)
                {
                    recorder.Push(block, 2);
                    pushes++;
                }
                Assert.AreEqual(block.Length, recorder.Dropped);
                kept = pushes - 1;
            }
            Assert.AreEqual(44 + (long)kept * block.Length * 2, new FileInfo(Folder + "full.wav").Length);
        }
    }
}
