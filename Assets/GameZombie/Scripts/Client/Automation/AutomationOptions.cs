using System;
using System.Globalization;
using System.IO;
using GameZombie.Net;
using GameZombie.Sim;

namespace GameZombie.Client
{
    /// <summary>Command-line options of the build (03-architecture.md section 4).</summary>
    public sealed class AutomationOptions
    {
        public bool Perf { get; private set; }
        /// <summary>Films the whole square from a corner, because in first person the nearest zombies hide the rest.</summary>
        public bool PerfWide { get; private set; }
        /// <summary>Plays the level from start to rescue with a virtual keyboard and mouse.</summary>
        public bool Walkthrough { get; private set; }
        /// <summary>Six bots play whole matches.</summary>
        public bool AutoPlay { get; private set; }
        /// <summary>With AutoPlay: the stages of a run one after another, whatever the config says.</summary>
        public bool WholeRun { get; private set; }
        /// <summary>
        /// Straight into this stage of a run, 1 for the first, with what a team could own by then. Zero plays as usual. The kept
        /// run is neither read nor written.
        /// </summary>
        public int Stage { get; private set; }
        /// <summary>With Stage or WholeRun: how hard the nights are, 0 to 2. All cards are open.</summary>
        internal RunVariant Variant => _night.With(LongWarnings);
        internal bool LongWarnings { get; private set; }
        private RunVariant _night = RunVariant.Usual;
        /// <summary>The road into that stage. Null takes the one the seed gives; otherwise the run may get a later seed that has such a road.</summary>
        public RouteMark? Road { get; private set; }
        /// <summary>This kind of special zombie comes again and again, and no other. None: what the night brings.</summary>
        public SpecialKind Special { get; private set; }
        /// <summary>What the player has picked up when the match begins. A walkthrough also throws it.</summary>
        public GearKind Gear { get; private set; }
        /// <summary>With a walkthrough of a stage or a run: the bots play, and the camera looks through the eyes of survivor 0.</summary>
        internal bool RidesAlong => Walkthrough && (Stage > 0 || AutoPlay);
        /// <summary>Plays menu, match, results and replay with a virtual keyboard and takes a picture of every screen.</summary>
        public bool UiTour { get; private set; }
        /// <summary>A machine is playing: settings.json is neither read nor written, and the real mouse stays free.</summary>
        public bool Automated => RunsAlone || UiTour;
        /// <summary>Started by a player, without any -gz- option but the one for the language. Only then something goes into his profile.</summary>
        public bool Plain { get; private set; } = true;
        /// <summary>Modes that go straight to the level.</summary>
        public bool SkipsMenu => (RunsAlone || Stage > 0) && !Host && Join == null;
        private bool RunsAlone => Perf || View != null || AutoPlay || Walkthrough || Duration > 0f || NetBench;
        /// <summary>For this run; the saved one stays. Null uses the settings, and Vietnamese when a machine plays.</summary>
        public GameLanguage? Language { get; private set; }
        /// <summary>Opens a room at once.</summary>
        public bool Host { get; private set; }
        /// <summary>Host only: also machines of the local network, not just programs on this one.</summary>
        public bool LocalNetwork { get; private set; }
        public int Port { get; private set; } = UdpTransport.DefaultPort;
        /// <summary>Host: starts the match as soon as this many people are in the room. Zero waits for the host to press the button.</summary>
        public int Players { get; private set; }
        /// <summary>Name of the player for this run, or null. The saved one stays.</summary>
        public string Name { get; private set; }
        /// <summary>Address of the host to join, or the code of his room. Null joins nobody.</summary>
        public string Join { get; private set; }
        /// <summary>Host: also friends in other networks, by a code. Without it nothing that was started with options asks a server on the Internet, unless Join is a code.</summary>
        public bool Online { get; private set; }
        /// <summary>The code the room gets, for a second machine that has to know it in advance. Null makes a new one.</summary>
        public string OnlineCode { get; private set; }
        /// <summary>Added to everything this end sends: seconds one way, and the share that gets lost.</summary>
        public float NetDelay { get; private set; }
        public float NetLoss { get; private set; }
        /// <summary>Network measurement: the host keeps 150 zombies and only bots, a client plays by itself.</summary>
        public bool NetBench { get; private set; }
        /// <summary>JSON lines of the match, for auto-play and for a normal game.</summary>
        public string LogPath { get; private set; }
        /// <summary>WAV file for everything the listener hears during the match. Null records nothing.</summary>
        public string MixPath { get; private set; }
        /// <summary>Folder for a film of the walkthrough. Null films nothing.</summary>
        public string FilmFolder { get; private set; }
        /// <summary>A <see cref="FilmScript"/>: the camera flies by itself, or the film begins later. Null films what the player sees from the start.</summary>
        public string CameraFile { get; private set; }
        /// <summary>With CameraFile: writes down when each shot began and where everybody was. Null writes nothing.</summary>
        public string CameraLog { get; private set; }
        /// <summary>For films: no HUD, subtitles or sounds of the interface. Always so while a camera flies by itself.</summary>
        public bool NoHud { get; private set; }
        /// <summary>For films that get music of their own.</summary>
        public bool NoMusic { get; private set; }
        /// <summary>Auto-play faster than real time; not for performance or memory runs.</summary>
        public float Speed { get; private set; } = 1f;
        public ulong Seed { get; private set; } = 1;
        public bool HasSeed { get; private set; }
        /// <summary>Zero runs until the window is closed.</summary>
        public float Duration { get; private set; }
        public string ReportPath { get; private set; }
        public string ShotsFolder { get; private set; }
        /// <summary>Null keeps the default Quality Level.</summary>
        public GraphicsTier? Quality { get; private set; }
        /// <summary>Name of a PerfViewPoint. With -gz-perf it is measured, otherwise only the camera moves there.</summary>
        public string View { get; private set; }
        /// <summary>Gun of the walkthrough: rifle, shotgun or pistol. Null keeps the usual primary.</summary>
        public WeaponId? Weapon { get; private set; }
        /// <summary>Loudness from 0 to 255 of a player who never stops talking; no microphone is opened then. Null uses the settings.</summary>
        public byte? Voice { get; private set; }
        /// <summary>A WAV file, or "synth" with an optional loudness as in "synth:-40", that takes the place of the microphone: always on, and the room hears it. Null uses the settings.</summary>
        public string VoiceWav { get; private set; }
        /// <summary>Table of the voices this machine sends and plays in a room. Null writes none.</summary>
        public string VoiceLog { get; private set; }

        public static AutomationOptions FromCommandLine() => Parse(Environment.GetCommandLineArgs());

        public static AutomationOptions Parse(string[] args)
        {
            var options = new AutomationOptions();
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i].StartsWith("-gz-", StringComparison.Ordinal) && args[i] != "-gz-language") options.Plain = false;
                switch (args[i])
                {
                    case "-gz-walkthrough": options.Walkthrough = true; break;
                    case "-gz-perf": options.Perf = true; break;
                    case "-gz-perf-wide": options.PerfWide = true; break;
                    case "-gz-seed":
                        options.Seed = ulong.Parse(Value(args, ref i), CultureInfo.InvariantCulture);
                        options.HasSeed = true;
                        break;
                    case "-gz-duration": options.Duration = float.Parse(Value(args, ref i), CultureInfo.InvariantCulture); break;
                    case "-gz-report": options.ReportPath = Value(args, ref i); break;
                    case "-gz-shots": options.ShotsFolder = Value(args, ref i); break;
                    case "-gz-quality": options.Quality = Tier(Value(args, ref i)); break;
                    case "-gz-view": options.View = Value(args, ref i); break;
                    case "-gz-weapon": options.Weapon = (WeaponId)Enum.Parse(typeof(WeaponId), Value(args, ref i), ignoreCase: true); break;
                    case "-gz-gear": options.Gear = (GearKind)Enum.Parse(typeof(GearKind), Value(args, ref i), ignoreCase: true); break;
                    case "-gz-voice": options.Voice = Loudness(Value(args, ref i)); break;
                    case "-gz-voice-wav": options.VoiceWav = Sound(Value(args, ref i)); break;
                    case "-gz-voice-log": options.VoiceLog = Value(args, ref i); break;
                    case "-gz-autoplay": options.AutoPlay = true; break;
                    case "-gz-run": options.AutoPlay = options.WholeRun = true; break;
                    case "-gz-stage": options.Stage = StageNumber(Value(args, ref i)); break;
                    case "-gz-difficulty": options._night = new RunVariant(DifficultyNumber(Value(args, ref i)), RunVariant.EveryCard); break;
                    case "-gz-long-warnings": options.LongWarnings = true; break;
                    case "-gz-road": options.Road = RoadNamed(Value(args, ref i)); break;
                    case "-gz-special": options.Special = SpecialNamed(Value(args, ref i)); break;
                    case "-gz-uitour": options.UiTour = true; break;
                    case "-gz-log": options.LogPath = Value(args, ref i); break;
                    case "-gz-record-mix": options.MixPath = Value(args, ref i); break;
                    case "-gz-film": options.FilmFolder = Value(args, ref i); break;
                    case "-gz-camera": options.CameraFile = Existing(Value(args, ref i)); break;
                    case "-gz-camera-log": options.CameraLog = Value(args, ref i); break;
                    case "-gz-no-hud": options.NoHud = true; break;
                    case "-gz-no-music": options.NoMusic = true; break;
                    case "-gz-language": options.Language = Tongue(Value(args, ref i)); break;
                    case "-gz-host":
                        options.Host = true;
                        // The port may be left out.
                        if (i + 1 < args.Length && !args[i + 1].StartsWith("-")) options.Port = PortNumber(args[++i]);
                        break;
                    case "-gz-name": options.Name = PlayerName.Clean(Value(args, ref i)); break;
                    case "-gz-players": options.Players = int.Parse(Value(args, ref i), CultureInfo.InvariantCulture); break;
                    case "-gz-lan": options.LocalNetwork = true; break;
                    case "-gz-port": options.Port = PortNumber(Value(args, ref i)); break;
                    case "-gz-join": options.Join = Value(args, ref i); break;
                    case "-gz-online":
                        options.Online = options.LocalNetwork = true;
                        // The code may be left out.
                        if (i + 1 < args.Length && !args[i + 1].StartsWith("-")) options.OnlineCode = CodeOf(args[++i]);
                        break;
                    case "-gz-net-sim": options.SetPoorLine(Value(args, ref i)); break;
                    case "-gz-net-bench": options.NetBench = true; break;
                    case "-gz-speed": options.Speed = float.Parse(Value(args, ref i), CultureInfo.InvariantCulture); break;
                }
            }
            if (options.NetBench && options.Players == 0) options.Players = 1;
            // These two views are places in a stage.
            if (options.Stage == 0 && options.View == PerfViewPoint.Boss) options.Stage = LastStage;
            if (options.Stage == 0 && options.View == PerfViewPoint.Room) options.Stage = 1;
            if (options.Road.HasValue)
            {
                if (options.Stage == 0) options.Stage = 2;
                if (options.Stage == 1 && options.Road != RouteMark.Familiar) throw new ArgumentException("The road into the first stage is always quen.");
                if (options.Stage == LastStage && options.Road == RouteMark.Rain) throw new ArgumentException("It rains in stages 2 and 3 only.");
                if (options.Stage == LastStage && options.Road == RouteMark.Jam) throw new ArgumentException("Roads are jammed in stages 2 and 3 only.");
                if (options.Stage == LastStage && options.Road == RouteMark.Blackout) throw new ArgumentException("The power is out in stages 2 and 3 only.");
            }
            if (options.Special == SpecialKind.Showman && options.Stage > 0 && options.Stage < LastStage) throw new ArgumentException("The showman comes to a quick match and to stage " + LastStage + " only.");
            if (options.Special != SpecialKind.None && options.Join != null) throw new ArgumentException("-gz-special is for the host of the room.");
            if (options.Stage > 0 && (options.Host || options.Join != null)) throw new ArgumentException("-gz-stage is for one player, not for a room.");
            if (options.Host && options.Join != null) throw new ArgumentException("-gz-host and -gz-join exclude each other.");
            if (options.Voice.HasValue && options.VoiceWav != null) throw new ArgumentException("-gz-voice and -gz-voice-wav exclude each other.");
            return options;
        }

        private const int LastStage = 4;

        private static int StageNumber(string text)
        {
            if (int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out int stage) && stage >= 1 && stage <= LastStage) return stage;
            throw new ArgumentException("-gz-stage must be 1 to " + LastStage + ", not " + text + ".");
        }

        private static byte DifficultyNumber(string text)
        {
            if (byte.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out byte difficulty) && difficulty < RunVariant.Difficulties) return difficulty;
            throw new ArgumentException("-gz-difficulty must be 0 to " + (RunVariant.Difficulties - 1) + ", not " + text + ".");
        }

        private static RouteMark RoadNamed(string name)
        {
            switch (name)
            {
                case "quen": return RouteMark.Familiar;
                case "dong": return RouteMark.Crowded;
                case "imang": return RouteMark.Quiet;
                case "mua": return RouteMark.Rain;
                case "ketxe": return RouteMark.Jam;
                case "cupdien": return RouteMark.Blackout;
                default: throw new ArgumentException("-gz-road must be quen, dong, imang, mua, ketxe or cupdien, not " + name + ".");
            }
        }

        private static SpecialKind SpecialNamed(string name)
        {
            switch (name)
            {
                case "helmet": return SpecialKind.Helmet;
                case "speaker": return SpecialKind.Speaker;
                case "mannequin": return SpecialKind.Mannequin;
                case "guard": return SpecialKind.Guard;
                case "showman": return SpecialKind.Showman;
                case "cable": return SpecialKind.Cable;
                case "porter": return SpecialKind.Porter;
                default: throw new ArgumentException("-gz-special must be helmet, speaker, mannequin, guard, showman, cable or porter, not " + name + ".");
            }
        }

        private static int PortNumber(string text)
        {
            if (int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out int port) && port > 0 && port < 65536) return port;
            throw new ArgumentException(text + " is not a port.");
        }

        private static string CodeOf(string text) => RoomCode.TryRead(text, out string code) ? code : throw new ArgumentException(text + " is not the code of a room.");

        /// <param name="text">Milliseconds one way and percent lost: "75,5".</param>
        private void SetPoorLine(string text)
        {
            string[] parts = text.Split(',');
            if (parts.Length != 2 || !float.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out float delay) ||
                !float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float loss) || !(delay >= 0f && delay <= 2000f && loss >= 0f && loss <= 100f))
                throw new ArgumentException("-gz-net-sim needs milliseconds and percent, for example 75,5, not " + text + ".");
            NetDelay = delay / 1000f;
            NetLoss = loss / 100f;
        }

        private static GraphicsTier Tier(string name)
        {
            switch (name)
            {
                case "low": return GraphicsTier.Low;
                case "medium": return GraphicsTier.Medium;
                case "high": return GraphicsTier.High;
                case "ultra": return GraphicsTier.Ultra;
                default: throw new ArgumentException("-gz-quality must be low, medium, high or ultra, not " + name + ".");
            }
        }

        private static GameLanguage Tongue(string name)
        {
            switch (name)
            {
                case "vi": return GameLanguage.Vi;
                case "en": return GameLanguage.En;
                default: throw new ArgumentException("-gz-language must be vi or en, not " + name + ".");
            }
        }

        private static byte Loudness(string text)
        {
            if (byte.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out byte level)) return level;
            throw new ArgumentException("-gz-voice must be a whole number from 0 to 255, not " + text + ".");
        }

        private static string Sound(string source)
        {
            if (source.Split(':')[0] == TestMicrophone.Synthetic || File.Exists(source)) return source;
            throw new ArgumentException("-gz-voice-wav needs a WAV file or " + TestMicrophone.Synthetic + ", and there is no " + source + ".");
        }

        private static string Existing(string path)
        {
            if (File.Exists(path)) return path;
            throw new ArgumentException("-gz-camera needs a file, and there is no " + path + ".");
        }

        private static string Value(string[] args, ref int index)
        {
            if (index + 1 >= args.Length) throw new ArgumentException(args[index] + " needs a value.");
            return args[++index];
        }
    }
}
