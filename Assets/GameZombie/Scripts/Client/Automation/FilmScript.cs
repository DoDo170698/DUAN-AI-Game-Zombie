using System;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using GameZombie.Sim;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GameZombie.Client
{
    /// <summary>What a shot goes along with or looks at. Level: nothing, its numbers are places in the level.</summary>
    internal enum FilmSubject { Level, Player, Team, Front, Special, Boss, Horde, Downed, Event, Mat }

    internal readonly struct FilmFocus
    {
        public readonly FilmSubject Subject;
        /// <summary>Of a player, 0 to 5.</summary>
        public readonly int Id;
        /// <summary>None stands for whichever is nearest to the team.</summary>
        public readonly SpecialKind Kind;

        private FilmFocus(FilmSubject subject, int id, SpecialKind kind) => (Subject, Id, Kind) = (subject, id, kind);

        /// <param name="text">"team", "front", "boss", "horde", "downed", "event", "mat" (the guns near the start), "player:3", "special" or "special:Speaker"; nothing is the level.</param>
        public static FilmFocus Parse(string text)
        {
            if (string.IsNullOrEmpty(text)) return default;
            string[] parts = text.Split(':');
            if (parts.Length > 2 || !Enum.TryParse(parts[0], ignoreCase: true, out FilmSubject subject)) throw new FormatException("unknown subject " + text);
            int id = 0;
            var kind = SpecialKind.None;
            bool ok = parts.Length == 1 ? subject != FilmSubject.Player
                : subject == FilmSubject.Player ? int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out id)
                : subject == FilmSubject.Special && Enum.TryParse(parts[1], ignoreCase: true, out kind);
            if (!ok) throw new FormatException("unknown subject " + text);
            return new FilmFocus(subject, id, kind);
        }
    }

    /// <summary>
    /// When a shot is due: "12.5" seconds into the film; "BossArrived+1", so long after something in the match;
    /// "SpecialSpawned:Speaker#2", only that kind and only the second time; or "team&lt;12", once somebody is that near to where
    /// the camera begins.
    /// </summary>
    internal sealed class FilmCue
    {
        private static readonly Regex Moment = new Regex(@"^([A-Za-z]+)(?::(\w+))?(?:#(\d+))?(?:\+(\d+(?:\.\d+)?))?$", RegexOptions.CultureInvariant);
        private static readonly Regex Meeting = new Regex(@"^(\w+(?::\w+)?)<(\d+(?:\.\d+)?)$", RegexOptions.CultureInvariant);

        private bool _waitsForEvent;
        private GameplayEventType _event;
        private int _target = -1, _which, _seen;
        private SpecialKind _kind;
        private float _after;

        /// <summary>Second of the film from which on the shot may begin.</summary>
        public float Due { get; private set; } = float.PositiveInfinity;
        /// <summary>A clock does not run away: such a shot is never too late.</summary>
        public bool ByClock { get; private set; }
        public FilmFocus Who { get; private set; }
        /// <summary>Metres; 0 when nobody has to come near.</summary>
        public float Near { get; private set; }

        public static FilmCue Parse(string text)
        {
            var cue = new FilmCue();
            if (float.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out float second))
            {
                cue.Due = second;
                cue.ByClock = true;
                return cue;
            }
            Match m = Meeting.Match(text);
            if (m.Success)
            {
                cue.Who = FilmFocus.Parse(m.Groups[1].Value);
                cue.Near = Number(m.Groups[2].Value);
                return cue;
            }
            m = Moment.Match(text);
            if (!m.Success || !Enum.TryParse(m.Groups[1].Value, out cue._event)) throw new FormatException("unknown moment " + text);
            cue._waitsForEvent = true;
            string value = m.Groups[2].Value;
            if (value.Length > 0 && !int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out cue._target))
            {
                cue._target = -1;
                if (!Enum.TryParse(value, ignoreCase: true, out cue._kind)) throw new FormatException("unknown kind in " + text);
            }
            if (m.Groups[3].Success) cue._which = int.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture);
            if (m.Groups[4].Success) cue._after = Number(m.Groups[4].Value);
            return cue;
        }

        private static float Number(string text) => float.Parse(text, CultureInfo.InvariantCulture);

        /// <returns>True when this is what it waits for.</returns>
        public bool Hears(in GameplayEvent e, float now)
        {
            if (!_waitsForEvent || e.Type != _event || _target >= 0 && e.TargetId != _target || _kind != SpecialKind.None && e.Param != (byte)_kind) return false;
            if (_which > 0 && ++_seen != _which) return false;
            Due = now + _after;
            return true;
        }

        public void Meet(float now) => Due = Mathf.Min(Due, now);

        public void Forget()
        {
            if (!ByClock) Due = float.PositiveInfinity;
        }
    }

    /// <summary>The camera at one moment of a shot. Read by JsonUtility: what is left out is null or 0 and stays as in the key before.</summary>
    [Serializable]
    internal sealed class FilmKey
    {
        /// <summary>Seconds into the shot.</summary>
        public float t;
        /// <summary>x, y, z in metres: the camera, and the point it looks at.</summary>
        public float[] pos, look;
        /// <summary>Degrees from the lower to the upper edge of the picture, and how far it tilts.</summary>
        public float fov, roll;
        /// <summary>Metres to what is sharp; 0 is the point it looks at.</summary>
        public float focus;
        /// <summary>Where in the picture that point is: from -1, the left or lower edge, to 1. Left out it is the middle.</summary>
        public float[] aside;
    }

    /// <summary>A lamp that the film crew holds as long as a shot is on: against black faces, and to lift somebody off a dark wall.</summary>
    [Serializable]
    internal sealed class FilmLight
    {
        private const float UsualAngle = 60f;

        /// <summary>Metres, counted like those of the camera, or from the camera itself (right, up, ahead). Without look it shines where the camera looks.</summary>
        public float[] pos, look;
        public bool camera;
        /// <summary>How bright it is where it shines; the lamp of a teammate gives 0.7 at most.</summary>
        public float strength;
        /// <summary>Degrees of its cone.</summary>
        public float angle;
        /// <summary>Like "FFD9A0". Left out it is the grey blue of the night.</summary>
        public string colour;
        public bool shadow;

        public Vector3 Place { get; private set; }
        public Vector3? Point { get; private set; }
        public Color Tint { get; private set; }
        public float Angle => angle > 0f ? angle : UsualAngle;

        internal void Prepare(string shot)
        {
            if (pos == null || pos.Length != 3) throw new FormatException(shot + ": pos of a light needs x, y and z");
            Place = new Vector3(pos[0], pos[1], pos[2]);
            if (look != null && look.Length == 3) Point = new Vector3(look[0], look[1], look[2]);
            if (!uint.TryParse(string.IsNullOrEmpty(colour) ? "C4D4FF" : colour, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out uint rgb) || rgb > 0xFFFFFF)
                throw new FormatException(shot + ": " + colour + " is no colour");
            Tint = new Color((rgb >> 16) / 255f, (rgb >> 8 & 0xFF) / 255f, (rgb & 0xFF) / 255f);
        }
    }

    /// <summary>One shot of the camera (-gz-camera). Read by JsonUtility, so nothing but plain fields; tools/film/cameras/README.md explains them.</summary>
    [Serializable]
    internal sealed class FilmShot
    {
        private const float UsualView = 40f, UsualLag = 0.35f, UsualPatience = 2f, GlideSeconds = 0.8f;

        public string name;
        /// <summary>A <see cref="FilmCue"/>, or several with | between them. Empty: at once, or for a loop when nothing else is on.</summary>
        public string at;
        /// <summary>What pos counts from, and what look counts from when it is not the same.</summary>
        public string on, aim;
        /// <summary>How the axes of pos and look lie: empty as in the level, "face" ahead of the subject, "team" towards the team.</summary>
        public string turn;
        public FilmKey[] keys;
        /// <summary>Left out it has those of the film.</summary>
        public FilmLight[] lights;
        /// <summary>Seconds the camera is behind what it follows. Negative is not at all.</summary>
        public float lag;
        /// <summary>Degrees it may go round its subject for a free sight, looked for once at the start.</summary>
        public float swing;
        /// <summary>How restless the hand is; 1 is a calm one.</summary>
        public float shake;
        /// <summary>Of the lens, like 1.8; 0 keeps everything sharp.</summary>
        public float stop;
        /// <summary>Share of the usual speed; 0 is the usual one.</summary>
        public float slow;
        /// <summary>Seconds it may wait for the shot before it, until its moment is over.</summary>
        public float late;
        /// <summary>Begins and ends at rest. Otherwise the camera is on its way already when the picture begins.</summary>
        public bool ease;
        /// <summary>Does not wait until the shot before it is over.</summary>
        public bool now;
        /// <summary>Comes again: a loop whenever nothing else is on, the others every time they are due.</summary>
        public bool loop, again;

        private FilmCue[] _cues = Array.Empty<FilmCue>();
        private float[] _times;
        private Vector3[] _places, _points, _lens, _asides;
        private bool _shown;

        public FilmFocus On { get; private set; }
        public FilmFocus Aim { get; private set; }
        public float Length => _times[_times.Length - 1];
        public float Lag => lag < 0f ? 0f : lag > 0f ? lag : UsualLag;
        public float Speed => slow > 0f ? slow : 1f;
        internal FilmCue[] Cues => _cues;

        /// <summary>Checks everything once, so that a mistake ends the run before anything is filmed.</summary>
        internal void Prepare(int index, FilmLight[] usual)
        {
            if (string.IsNullOrEmpty(name)) name = "shot" + index.ToString(CultureInfo.InvariantCulture);
            if (keys == null || keys.Length == 0) throw new FormatException(name + " has no keys");
            On = FilmFocus.Parse(on);
            Aim = string.IsNullOrEmpty(aim) ? On : FilmFocus.Parse(aim);
            if (!string.IsNullOrEmpty(turn) && turn != "face" && turn != "team") throw new FormatException(name + ": turn is face or team, not " + turn);
            if (!string.IsNullOrEmpty(at)) _cues = Array.ConvertAll(at.Split('|'), part => FilmCue.Parse(part.Trim()));
            else if (!loop) _cues = new[] { FilmCue.Parse("0") };
            foreach (FilmCue cue in _cues)
                if (cue.Near > 0f && On.Subject != FilmSubject.Level) throw new FormatException(name + ": only a camera that stands in the level can wait for somebody to come near");
            if (lights == null || lights.Length == 0) lights = usual ?? Array.Empty<FilmLight>();
            foreach (FilmLight light in lights) light.Prepare(name);
            _times = new float[keys.Length];
            _places = new Vector3[keys.Length];
            _points = new Vector3[keys.Length];
            _lens = new Vector3[keys.Length];
            _asides = new Vector3[keys.Length];
            for (int i = 0; i < keys.Length; i++)
            {
                FilmKey key = keys[i];
                if (i > 0 && key.t <= keys[i - 1].t) throw new FormatException(name + ": the times of its keys must rise");
                _times[i] = key.t;
                _places[i] = Point(key.pos, i > 0 ? _places[i - 1] : (Vector3?)null, "pos");
                _points[i] = Point(key.look, i > 0 ? _points[i - 1] : (Vector3?)null, "look");
                _lens[i] = new Vector3(key.fov > 0f ? key.fov : i > 0 ? _lens[i - 1].x : UsualView, key.roll, key.focus);
                _asides[i] = key.aside != null && key.aside.Length == 2 ? new Vector3(key.aside[0], key.aside[1], 0f) : i > 0 ? _asides[i - 1] : Vector3.zero;
            }
        }

        private Vector3 Point(float[] numbers, Vector3? before, string field)
        {
            if (numbers != null && numbers.Length == 3) return new Vector3(numbers[0], numbers[1], numbers[2]);
            if ((numbers == null || numbers.Length == 0) && before.HasValue) return before.Value;
            throw new FormatException(name + ": " + field + " needs x, y and z");
        }

        public Vector3 Place(float t) => FilmPath.At(_times, _places, ease, GlideSeconds, t);
        public Vector3 Point(float t) => FilmPath.At(_times, _points, ease, GlideSeconds, t);
        /// <summary>Angle of the picture, tilt, metres to what is sharp.</summary>
        public Vector3 Lens(float t) => FilmPath.At(_times, _lens, ease, 0f, t);
        public Vector3 Aside(float t) => FilmPath.At(_times, _asides, ease, 0f, t);

        public bool IsDue(float now)
        {
            if (_shown && !again) return false;
            foreach (FilmCue cue in _cues)
                if (cue.Due <= now) return true;
            return false;
        }

        internal void Begin()
        {
            _shown = true;
            foreach (FilmCue cue in _cues) cue.Forget();
        }

        /// <summary>Another shot was on for too long: what this one was for is over.</summary>
        internal void GiveUp(float now)
        {
            foreach (FilmCue cue in _cues)
                if (now - cue.Due > (late > 0f ? late : UsualPatience)) cue.Forget();
        }
    }

    /// <summary>
    /// Keys the virtual player of a walkthrough presses for the film, once, besides what he does anyway: the wheel of words, the
    /// cards. With -gz-stage a bot plays, and a bot has no keys.
    /// </summary>
    [Serializable]
    internal sealed class FilmHand
    {
        /// <summary>The mouse waits until the wheel has been seen, and then takes this long.</summary>
        internal const float MouseAfter = 0.4f, MouseSeconds = 0.25f;

        /// <summary>A <see cref="FilmCue"/>, only a second or something that happens.</summary>
        public string at;
        /// <summary>Seconds they stay down.</summary>
        public float hold;
        /// <summary>As the Input System calls them: "Q", "Tab", "Digit2".</summary>
        public string[] keys;
        /// <summary>Pixels the mouse goes meanwhile: right, up. Left out the view turns as usual.</summary>
        public float[] mouse;

        private FilmCue _cue;

        public Key[] Keys { get; private set; }
        public bool Points => mouse != null && mouse.Length == 2;
        public override string ToString() => string.Join("+", Keys);

        internal void Prepare(int index)
        {
            string name = "hand" + index.ToString(CultureInfo.InvariantCulture);
            if (string.IsNullOrEmpty(at) || keys == null || keys.Length == 0 || hold <= 0f) throw new FormatException(name + " needs at, keys and hold");
            _cue = FilmCue.Parse(at);
            if (_cue.Near > 0f) throw new FormatException(name + " cannot wait for somebody to come near");
            Keys = Array.ConvertAll(keys, key => Enum.TryParse(key, out Key found) ? found : throw new FormatException(name + ": no key is called " + key));
        }

        internal void OnEvent(in GameplayEvent e, float now)
        {
            if (float.IsPositiveInfinity(_cue.Due)) _cue.Hears(e, now);
        }

        public bool IsDown(float now) => now >= _cue.Due && now < _cue.Due + hold;

        /// <summary>How far the mouse goes in a picture that stands for so many seconds.</summary>
        public Vector2 Move(float now, float dt)
        {
            float t = (now - _cue.Due - MouseAfter) / MouseSeconds;
            return new Vector2(mouse[0], mouse[1]) * (Mathf.Clamp01(t + dt / MouseSeconds) - Mathf.Clamp01(t));
        }
    }

    /// <summary>
    /// The shots of one film and which of them is on. A shot is over when its last key has passed. Then comes whichever is due,
    /// or else the next loop, or else it stays where it is.
    /// </summary>
    [Serializable]
    internal sealed class FilmScript
    {
        /// <summary>A <see cref="FilmCue"/> that the match runs up to before anything is filmed. Seconds count from the start of the match here.</summary>
        public string from;
        public FilmShot[] shots;
        public FilmHand[] hands;
        /// <summary>For every shot that has none of its own.</summary>
        public FilmLight[] lights;
        /// <summary>Strength of the lamps on the guns; 0 is the usual one. How many of them throw shadows: 0 is all, below it none.</summary>
        public float lamps;
        public int lampShadows;

        private int _on = -1, _nextLoop;

        public FilmCue From { get; private set; }
        /// <summary>False when the film looks through the eyes of the player as usual, and only begins later.</summary>
        public bool Flies => shots != null && shots.Length > 0;
        public FilmShot Current => _on < 0 ? null : shots[_on];
        public float Lamps => lamps > 0f ? lamps : 1f;
        public int LampShadows => lampShadows == 0 ? int.MaxValue : Mathf.Max(0, lampShadows);
        /// <summary>Second of the film in which the present shot has begun.</summary>
        public float Since { get; private set; }

        public static FilmScript Load(string path)
        {
            try
            {
                return Parse(File.ReadAllText(path));
            }
            catch (Exception error) when (error is FormatException || error is ArgumentException)
            {
                throw new ArgumentException(path + ": " + error.Message, error);
            }
        }

        internal static FilmScript Parse(string json)
        {
            FilmScript script = JsonUtility.FromJson<FilmScript>(json) ?? throw new FormatException("nothing in it");
            if (!string.IsNullOrEmpty(script.from)) script.From = FilmCue.Parse(script.from);
            if (script.From != null && script.From.Near > 0f) throw new FormatException("from is a second or something that happens in the match");
            for (int i = 0; script.shots != null && i < script.shots.Length; i++) script.shots[i].Prepare(i, script.lights);
            script.hands ??= Array.Empty<FilmHand>();
            for (int i = 0; i < script.hands.Length; i++) script.hands[i].Prepare(i);
            if (!script.Flies && script.From == null && script.hands.Length == 0) throw new FormatException("neither shots, nor a moment to begin at, nor hands");
            return script;
        }

        public void OnEvent(in GameplayEvent e, float now)
        {
            foreach (FilmHand hand in hands) hand.OnEvent(e, now);
            if (!Flies) return;
            foreach (FilmShot shot in shots)
                foreach (FilmCue cue in shot.Cues) cue.Hears(e, now);
        }

        /// <returns>True when another shot has begun.</returns>
        public bool Step(float now)
        {
            bool over = _on < 0 || now - Since >= shots[_on].Length;
            for (int i = 0; i < shots.Length; i++)
            {
                if (!shots[i].IsDue(now)) continue;
                if (over || shots[i].now && i != _on) return Begin(i, now);
                shots[i].GiveUp(now);
            }
            for (int n = 0; over && n < shots.Length; n++)
            {
                int i = (_nextLoop + n) % shots.Length;
                // The only one just stays: starting over would be a jump.
                if (!shots[i].loop || i == _on) continue;
                _nextLoop = i + 1;
                return Begin(i, now);
            }
            return false;
        }

        private bool Begin(int index, float now)
        {
            _on = index;
            Since = now;
            shots[index].Begin();
            return true;
        }
    }

    internal static class FilmPath
    {
        /// <summary>
        /// A smooth way through points at uneven times: Catmull-Rom as cubic Hermite pieces, with the speed at each point taken
        /// from both its neighbours. Before the first point it waits there.
        /// </summary>
        /// <param name="ease">At rest in the first and the last point; otherwise it leaves and arrives at full speed.</param>
        /// <param name="glide">Seconds in which it comes to rest behind the last point.</param>
        public static Vector3 At(float[] times, Vector3[] points, bool ease, float glide, float t)
        {
            int last = points.Length - 1;
            if (last == 0 || t <= times[0]) return points[0];
            if (t >= times[last]) return points[last] + Speed(times, points, ease, last) * (glide > 0f ? glide * (1f - Mathf.Exp((times[last] - t) / glide)) : 0f);
            int i = 0;
            while (t >= times[i + 1]) i++;
            float step = times[i + 1] - times[i], s = (t - times[i]) / step, s2 = s * s, s3 = s2 * s;
            return points[i] * (2f * s3 - 3f * s2 + 1f) + points[i + 1] * (3f * s2 - 2f * s3) +
                   Speed(times, points, ease, i) * (step * (s3 - 2f * s2 + s)) + Speed(times, points, ease, i + 1) * (step * (s3 - s2));
        }

        private static Vector3 Speed(float[] times, Vector3[] points, bool ease, int i)
        {
            int last = points.Length - 1;
            if (i > 0 && i < last)
            {
                float before = times[i] - times[i - 1], after = times[i + 1] - times[i];
                return ((points[i] - points[i - 1]) * (after / before) + (points[i + 1] - points[i]) * (before / after)) / (before + after);
            }
            if (ease) return Vector3.zero;
            return i == 0 ? (points[1] - points[0]) / (times[1] - times[0]) : (points[last] - points[last - 1]) / (times[last] - times[last - 1]);
        }

        /// <summary>Degrees to turn away, so that what was in the middle of a 16:9 picture is at this place of it.</summary>
        /// <param name="angle">Degrees from the lower to the upper edge.</param>
        public static Vector3 Aside(Vector3 place, float angle)
        {
            float half = Mathf.Tan(angle * 0.5f * Mathf.Deg2Rad);
            return new Vector3(Mathf.Atan(place.y * half), -Mathf.Atan(place.x * half * 16f / 9f), 0f) * Mathf.Rad2Deg;
        }

        /// <summary>Three numbers between -1 and 1 that wander like a hand: a slow sway, a faster one and a little tremor.</summary>
        public static Vector3 Hand(float t) => new Vector3(Sway(t, 0f), Sway(t, 11.3f), Sway(t, 23.9f));

        private static float Sway(float t, float place) =>
            0.6f * Mathf.Sin(1.9f * t + place) + 0.3f * Mathf.Sin(4.7f * t + 1.7f * place) + 0.1f * Mathf.Sin(11.9f * t + 2.3f * place);
    }
}
