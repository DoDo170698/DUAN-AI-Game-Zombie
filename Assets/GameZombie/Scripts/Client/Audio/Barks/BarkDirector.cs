using System;
using System.Collections.Generic;
using GameZombie.Net;
using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>One line on its way out of a mouth. Times are simulation steps.</summary>
    internal struct Utterance
    {
        /// <summary>Counts up from 1; 0 while nobody has said anything.</summary>
        public uint Serial;
        /// <summary>The index in the bank.</summary>
        public int Line;
        public Speaker Speaker;
        public Bark Bark;
        public int Priority;
        public uint Start, End;
    }

    /// <summary>
    /// Decides who says what (roguelite-run/06-loi-thoai.md): at most one line of the team and one of the ward, the radio or
    /// the boss at a time. It reads the match and changes nothing in it. In a room every machine runs its own and comes to the
    /// same lines: choices follow from the seed and from events that reach everybody, never from the clock, the settings or
    /// the player of this machine. Allocates nothing after construction.
    /// </summary>
    internal sealed partial class BarkDirector
    {
        private struct Asked
        {
            public Bark Bark;
            public uint Due, Until, Key;
            public int Priority;
            /// <summary>Who: nobody else can say it. First: his turn if he can. Not: anybody but him. -1 for none.</summary>
            public int Who, First, Not;
            /// <summary>Which line, counted from 0 in the order of the bank: part of a story, so it needs no luck and is heard once. -1 for any.</summary>
            public int Number;
            public Vector3 Place;
            /// <summary>Reply: goes with what was just said, even if the speaker has only just spoken.</summary>
            public bool HasPlace, Reply;
        }

        /// <summary>
        /// Guests see the match in pictures that are sent every so many steps (NetSettings.SnapshotEveryTicks), with lengths in
        /// centimetres. So everybody decides at those steps and measures in centimetres, the host as well. A step or a hair's
        /// breadth beside them somebody is on his feet on one machine and on the ground on another.
        /// </summary>
        internal const uint PictureTicks = 3;
        private const uint LineDraw = 1, ChanceDraw = 2, SpeakerDraw = 3, OtherDraw = 4;
        private const uint CutTicks = 4;
        private const int MostWaiting = 16;

        private readonly BarkScript _script;
        private readonly BarkConfig _config;
        private readonly BarkRule[] _rules = new BarkRule[Barks.Count];
        private readonly uint[] _barkRest = new uint[Barks.Count];
        private readonly uint[] _ownRest = new uint[Barks.TeamSize * Barks.Count];
        private readonly uint[] _personRest = new uint[Barks.TeamSize];
        private readonly uint[] _lineRest;
        /// <summary>Of each line that is heard once: it has been, or it belongs to another stage of the run.</summary>
        private readonly bool[] _spent;
        private readonly Asked[] _asked = new Asked[MostWaiting];
        private Utterance _team, _others;
        private uint _serial;
        /// <summary>
        /// The step of what is being told, looked at or said, and how far this machine is. Now is earlier when news came late.
        /// Every rule goes by it, so a line that is late here does not make the next ones late as well.
        /// </summary>
        private uint _now, _reached;
        /// <summary>What happened after this step cannot be in the picture yet.</summary>
        private uint _pictured;
        /// <summary>How much this director has heard of what the player of this machine has seen before.</summary>
        private int _known;
        private ulong _seed;
        private bool _started, _crowded, _hushed;

        public BarkDirector(BarkScript script, BarkConfig config)
        {
            _script = script;
            _config = config;
            _lineRest = new uint[script.Length];
            _spent = new bool[script.Length];
            for (int i = 0; i < _rules.Length; i++) _rules[i] = config.RuleOf((Bark)i);
        }

        /// <summary>The newest line of a survivor. It is over at its End.</summary>
        public ref readonly Utterance Team => ref _team;
        /// <summary>The newest line of the ward, the radio or the boss.</summary>
        public ref readonly Utterance Others => ref _others;

        /// <summary>A clear line between two points. Null: everything can be seen.</summary>
        public Func<Vector3, Vector3, bool> Sees { get; set; }

        /// <summary>Once a frame, after the events of the frame.</summary>
        public void Update(IMatchView view)
        {
            view = Shared(view, view.Match.Tick);
            Advance(view.Match.Tick, view);
        }

        /// <summary>
        /// On his own machine a player is ahead of the match: he fires, reloads and bleeds there before anybody else sees it. Who
        /// says what follows from the match that all of them see, so the director takes him from there too, with what he did.
        /// </summary>
        /// <param name="until">The step up to which that is due.</param>
        private IMatchView Shared(IMatchView view, uint until)
        {
            _pictured = view.Match.Tick;
            if (!(view is RemoteMatchView remote)) return view;
            _pictured = remote.SnapshotTick;
            if (!_started) _known = remote.KnownCount;
            _known = Math.Max(_known, remote.KnownCount - RemoteMatchView.MostKnown);
            while (_known < remote.KnownCount && remote.Known(_known).Tick <= until) Hear(remote.Known(_known++), remote.Shared);
            return remote.Shared;
        }

        /// <summary>Everything that was due up to a step, each at its own step, however many steps a frame takes.</summary>
        private void Advance(uint to, IMatchView view)
        {
            if (!_started) Begin(to, view);
            // After a long break there is nothing to catch up on.
            if (to > _reached + 10 * SimTime.TicksPerSecond) _nextLook = Next(to, LookTicks);
            while (true)
            {
                int first = -1;
                for (int i = 0; i < _asked.Length; i++)
                    if (_asked[i].Bark != Bark.None && (first < 0 || IsBefore(_asked[i], _asked[first]))) first = i;
                bool looks = first < 0 || _nextLook < _asked[first].Due;
                uint due = looks ? _nextLook : _asked[first].Due;
                if (due > to) break;
                _now = due;
                _reached = Math.Max(_reached, due);
                if (looks)
                {
                    LookAround(view);
                    _nextLook += LookTicks;
                    continue;
                }
                Asked asked = _asked[first];
                _asked[first] = default;
                Try(asked, view);
            }
            _now = _reached = Math.Max(_reached, to);
        }

        private static bool IsBefore(in Asked a, in Asked b) =>
            a.Due != b.Due ? a.Due < b.Due : a.Priority != b.Priority ? a.Priority > b.Priority : a.Bark < b.Bark;

        /// <param name="key">What all machines know of the occasion; the same key gives the same line.</param>
        /// <param name="again">It has been seen before.</param>
        private void Ask(Bark bark, uint key, float delay = 0f, int who = -1, int first = -1, int not = -1, Vector3? near = null, int number = -1, bool reply = false, bool again = false)
        {
            BarkRule rule = _rules[(int)bark];
            uint due = _now + SimTime.ToTicks(delay);
            if (delay > 0f) due = Next(due, PictureTicks);
            if (due < _barkRest[(int)bark] || number < 0 && Share(key, bark, ChanceDraw) >= rule.chance * (again ? _config.seenBeforeShare : 1f)) return;
            Put(new Asked
            {
                Bark = bark, Key = key, Due = due, Until = due + SimTime.ToTicks(rule.waitSeconds), Priority = rule.priority - (again ? 1 : 0),
                Who = who, First = first, Not = not, Number = number, Place = near ?? Vector3.zero, HasPlace = near.HasValue, Reply = reply
            });
        }

        private void Put(in Asked asked)
        {
            int free = -1, least = -1;
            for (int i = 0; i < _asked.Length; i++)
            {
                if (_asked[i].Bark == asked.Bark && _asked[i].Who == asked.Who && _asked[i].Number == asked.Number) return;
                if (_asked[i].Bark == Bark.None) free = i;
                else if (least < 0 || _asked[i].Priority < _asked[least].Priority) least = i;
            }
            if (free < 0 && _asked[least].Priority < asked.Priority) free = least;
            if (free >= 0) _asked[free] = asked;
        }

        private void Try(Asked asked, IMatchView view)
        {
            if (_now < _barkRest[(int)asked.Bark] || !Holds(ref asked, view)) return;
            bool team = Barks.IsOfTheTeam(asked.Bark);
            ref Utterance channel = ref (team ? ref _team : ref _others);
            bool breath = team && _crowded && asked.Priority < BarkConfig.Important && !asked.Reply;
            uint gap = SimTime.ToTicks(breath ? _config.breathSeconds : _config.gapSeconds);
            bool cuts = channel.Serial != 0 && _now < channel.End && asked.Priority - channel.Priority >= _config.cutsFrom;
            uint free = channel.Serial == 0 || cuts ? 0 : channel.End + gap;
            if (asked.Priority == 0) free = Math.Max(_team.End, _others.End) + SimTime.ToTicks(_config.silenceSeconds);
            if (_now < free)
            {
                if (free > asked.Until) return;
                asked.Due = Next(free, PictureTicks);
                Put(asked);
                return;
            }
            int speaker = Choose(asked, view);
            if (speaker >= 0) Say(asked, (Speaker)speaker, LineFor(speaker, asked, view), cuts, ref channel, view);
        }

        private void Say(in Asked asked, Speaker speaker, int line, bool cuts, ref Utterance channel, IMatchView view)
        {
            BarkRule rule = _rules[(int)asked.Bark];
            // Whoever begins late ends late. The pause after him makes up for it, but he is not talked over.
            uint pause = SimTime.ToTicks(_config.gapSeconds), end = Next(Math.Max(_now + pause, _reached) - pause + _script.TicksOf(line) + (cuts ? CutTicks : 0), PictureTicks);
            channel = new Utterance { Serial = ++_serial, Line = line, Speaker = speaker, Bark = asked.Bark, Priority = asked.Priority, Start = _reached, End = end };
            _lineRest[line] = _now + SimTime.ToTicks(_config.lineRestSeconds);
            _spent[line] |= rule.oncePerRun || asked.Number >= 0;
            _barkRest[(int)asked.Bark] = _now + SimTime.ToTicks(rule.restSeconds);
            if (speaker <= Speaker.S6)
            {
                _ownRest[(int)speaker * Barks.Count + (int)asked.Bark] = _now + SimTime.ToTicks(rule.ownRestSeconds);
                _personRest[(int)speaker] = end + SimTime.ToTicks(_config.personRestSeconds);
            }
            Follow(asked, (int)speaker, line, SimTime.ToSeconds(end - _now), view);
        }

        // Who ---------------------------------------------------------------------------------------------

        /// <summary>
        /// The nearest, but in bands: pictures of two machines differ by a few centimetres. Among those of one band the seed
        /// decides. A player hears his company rather than somebody at the other end of the street, and bots rather than himself.
        /// </summary>
        /// <returns>-1 when nobody has anything to say.</returns>
        private int Choose(in Asked asked, IMatchView view)
        {
            if (!Barks.IsOfTheTeam(asked.Bark))
            {
                int owner = (int)Barks.OwnerOf(asked.Bark);
                return LineFor(owner, asked, view) >= 0 ? owner : -1;
            }
            int best = -1, least = int.MaxValue;
            uint highest = 0;
            for (int id = 0; id < view.SurvivorCount; id++)
            {
                if (!MaySpeak(id, asked, view) || LineFor(id, asked, view) < 0) continue;
                ref readonly SurvivorState s = ref view.Survivor(id);
                int far = asked.HasPlace ? 2 * (int)(Flat(s.Position, asked.Place) / _config.nearBand) : 0;
                if (s.IsHuman) far += 1000;
                else if (!IsInCompany(id, view)) far += 4;
                if (id == asked.First) far -= 100;
                uint draw = Draw(_seed, asked.Key, asked.Bark, SpeakerDraw + 16u * (uint)(id + 1));
                if (far > least || far == least && draw <= highest) continue;
                (best, least, highest) = (id, far, draw);
            }
            return best;
        }

        private bool MaySpeak(int id, in Asked asked, IMatchView view)
        {
            if (id == asked.Not || asked.Who >= 0 && id != asked.Who || _now < _ownRest[id * Barks.Count + (int)asked.Bark]) return false;
            ref readonly SurvivorState s = ref view.Survivor(id);
            LifeState life = LifeOf(id, view);
            // Somebody just brought back may still lie in the picture of this machine.
            bool fromTheGround = asked.Bark == Bark.HelpMe || asked.Bark == Bark.Thanks;
            if (life == LifeState.Dead || life != LifeState.Healthy && !fromTheGround) return false;
            if (s.IsHuman && id == asked.Who && Share(asked.Key, asked.Bark, SpeakerDraw) >= _config.playerShare) return false;
            return asked.Priority >= BarkConfig.Urgent || asked.Reply || asked.Bark == Bark.HelpMe || _now >= _personRest[id];
        }

        /// <summary>Near a player, whichever. True when only bots play.</summary>
        private bool IsInCompany(int id, IMatchView view)
        {
            bool players = false;
            for (int other = 0; other < view.SurvivorCount; other++)
            {
                ref readonly SurvivorState s = ref view.Survivor(other);
                if (!s.IsHuman || LifeOf(other, view) == LifeState.Dead) continue;
                players = true;
                if (Flat(s.Position, view.Survivor(id).Position) <= _config.companyRange) return true;
            }
            return !players;
        }

        // Which -------------------------------------------------------------------------------------------

        /// <summary>
        /// One he has not said for a while, or else the one he said longest ago. Every line draws a number for itself, so a
        /// machine that has missed something soon says the same as the others again.
        /// </summary>
        /// <returns>-1 when he has none that fits.</returns>
        private int LineFor(int speaker, in Asked asked, IMatchView view)
        {
            List<int> lines = _script.Lines((Speaker)speaker, asked.Bark);
            if (asked.Number >= 0) return asked.Number < lines.Count && !_spent[lines[asked.Number]] ? lines[asked.Number] : -1;
            int best = -1;
            uint least = uint.MaxValue, highest = 0;
            for (int i = 0; i < lines.Count; i++)
            {
                if (!Fits(asked.Bark, lines[i], i, view)) continue;
                uint rest = Math.Max(_now, _lineRest[lines[i]]), draw = Draw(_seed, asked.Key, asked.Bark, LineDraw + 16u * (uint)(i + 1));
                if (rest > least || rest == least && draw <= highest) continue;
                (best, least, highest) = (lines[i], rest, draw);
            }
            return best;
        }

        private bool Fits(Bark bark, int line, int number, IMatchView view)
        {
            if (_spent[line] || bark == Bark.Taunt && number == DebtTaunt) return false;
            int to = bark == Bark.LureVoice && number < LuredByName.Length ? LuredByName[number] : _script.AddresseeOf(line);
            return to < 0 || LifeOf(to, view) == LifeState.Healthy;
        }

        // Chance ------------------------------------------------------------------------------------------

        /// <summary>See PictureTicks.</summary>
        private static uint Next(uint tick, uint every) => (tick + every - 1) / every * every;
        private static int Centimetres(float metres) => Mathf.RoundToInt(metres * 100f);
        private static Vector2 Way(Vector3 from, Vector3 to) => new Vector2(Centimetres(to.x) - Centimetres(from.x), Centimetres(to.z) - Centimetres(from.z)) * 0.01f;
        private static float Flat(Vector3 a, Vector3 b) => Way(a, b).magnitude;

        private float Share(uint key, Bark bark, uint what) => (Draw(_seed, key, bark, what) >> 8) * (1f / 16777216f);

        private static uint Draw(ulong seed, uint key, Bark bark, uint what)
        {
            ulong z = Mix(seed + 0x9E3779B97F4A7C15UL) ^ Mix(((ulong)key << 32 | (uint)bark << 16) + what);
            return (uint)(Mix(z) >> 32);
        }

        private static ulong Mix(ulong z)
        {
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }
    }
}
