using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using GameZombie.Net;

namespace GameZombie.Client
{
    /// <summary>Seconds, the same ones for the main thread and the sound thread.</summary>
    internal static class VoiceClock
    {
        public static double Now => Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;
    }

    /// <summary>
    /// A table of what was said and what was heard (-gz-voice-log). The tables of two games on one machine show together how
    /// long a voice takes and how loud it is from how far away. Nothing of the sound is in it, and no names.
    /// </summary>
    internal sealed class VoiceLog : IDisposable
    {
        private struct Track { public double At, Energy, Samples; }

        private readonly StreamWriter _file;
        private readonly Track[] _tracks = new Track[RoomState.SeatCount];
        private double _dayBegan = double.NegativeInfinity;

        public VoiceLog(string path)
        {
            path = Path.GetFullPath(path);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            _file = new StreamWriter(path, false, new UTF8Encoding(false)) { AutoFlush = true, NewLine = "\n" };
            _file.WriteLine("utc,what,seat,number,manner,loudness,metres,reach,rms,delay,received,lost,late");
        }

        /// <summary>Once per frame. The clock of the day moves in steps and is behind between them, so the largest difference is the right one.</summary>
        public void Update() => _dayBegan = Math.Max(_dayBegan, (DateTime.UtcNow - DateTime.UnixEpoch).TotalSeconds - VoiceClock.Now);

        /// <summary>A packet leaves. It ends with what the microphone has heard last.</summary>
        public void Said(int seat, in VoicePacket packet) =>
            _file.WriteLine(FormattableString.Invariant($"{VoiceClock.Now + _dayBegan:F4},said,{seat},{packet.Number},,{packet.Loudness},,,,,,,"));

        /// <summary>One line when a packet begins to be played, with how loud each loudspeaker has played this voice since the last one.</summary>
        public void Heard(int seat, TeamVoice voice)
        {
            ref Track track = ref _tracks[seat];
            (ushort number, double at) = voice.Stream.Playing;
            if (at <= track.At) return;
            (double energy, double samples) = voice.Stream.Played;
            // Somebody else has the seat now.
            if (samples < track.Samples) track = default;
            double rms = samples > track.Samples ? Math.Sqrt((energy - track.Energy) / (samples - track.Samples)) : 0.0;
            track = new Track { At = at, Energy = energy, Samples = samples };
            VoiceStream stream = voice.Stream;
            _file.WriteLine(FormattableString.Invariant(
                $"{at + _dayBegan:F4},heard,{seat},{number},{voice.Manner},{voice.Loudness},{voice.Metres:F2},{voice.Reach:F2},{rms:F5},{stream.Delay:F3},{stream.Received},{stream.Lost},{stream.Late}"));
        }

        public void Dispose() => _file.Dispose();
    }
}
