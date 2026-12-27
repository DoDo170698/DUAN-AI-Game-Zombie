#if QA_WORDS && QA_CAPTIONS && QA_MOMENTS && QA_KEYS && QA_LANG && QA_JOBS
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GameZombie.Client;
using GameZombie.Host;
using GameZombie.Sim;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GameZombie.Qa
{
    /// <summary>
    /// Build 5.5, what people have to do with one another (04-game-design.md of the roguelite run, sections 4, 7 and 8): the wheel of
    /// words with every kind of hand, the captions of sounds, the moments on the results, and longer warnings. How the bots obey and
    /// what a word does in the match is checked by Rogue55.cs.
    /// </summary>
    public sealed partial class QaAgent
    {
        // The wheel of words ------------------------------------------------------------------------------------------------------

        private QuickWheelLogic Wheel => Session.Hud.Words;
        private static AudioSource[] WordSources() => FindObjectsByType<AudioSource>().Where(s => s.name == "Word" && s.isPlaying && s.clip != null).ToArray();
        private static List<VoiceBank.Line> LinesOf(VoiceBank bank, int speaker, QuickWord word) =>
            Enumerable.Range(0, bank.Count).Select(i => bank[i]).Where(l => l.Speaker == (Speaker)speaker && l.Bark == Barks.Of(word)).ToList();
        private float LooksTo => Session.Eyes.transform.eulerAngles.y;

        /// <summary>Holds the key of the wheel and pushes the mouse, or the right stick, towards a word.</summary>
        private IEnumerator PointAt(QuickWord word)
        {
            _keys.Add(Key.Q);
            yield return Seconds(0.08f);
            if (word != QuickWord.None)
            {
                Vector2 way = QuickWheelLogic.Way(word);
                if (_hands == Hands.Pad) _rightStick = way;
                else _turn = way * (QuickWheelLogic.Reach * 1.2f) / Session.DegreesPerPixel;
            }
            yield return Seconds(0.1f);
        }

        private IEnumerator LetGoOfTheWheel()
        {
            _keys.Remove(Key.Q);
            yield return Frames(3);
            _rightStick = null;
            yield return Frames(2);
        }

        private int Said(int from, int who, QuickWord word = QuickWord.None) =>
            Count(GameplayEventType.QuickWordSaid, from, e => e.ActorId == who && (word == QuickWord.None || e.Param == (byte)word));

        private IEnumerator QuickWordsInTheGame()
        {
            yield return Fresh(5, quietBots: true, noZombies: true);
            FindRoom(View.Level.Route[Mathf.Min(1, View.Level.Route.Count - 1)].Position, 12f, 10f, out Vector3 room, out float yaw);
            for (int id = 0; id < View.SurvivorCount; id++) if (id != _me) Put(id, View.Level.SurvivorSpawns[id].Position);
            Put(_me, room);
            yield return Face(yaw);
            float rest = View.Config.Survivor.quickWordRest + 0.35f;
            yield return EveryWord(rest);
            yield return RestOfTheWheel(rest);
            yield return WalksOnWithTheWheel(room, rest);
            yield return ShutWheel(rest);
            yield return WordOfSomebodyElse(room, rest);
            yield return WheelInBothLanguages();
            if (_hands == Hands.Usual) yield return WheelOfTheStick(rest);
        }

        private IEnumerator EveryWord(float rest)
        {
            var bank = (VoiceBank)Shell.Lines;
            var wrong = new List<string>();
            var mute = new List<string>();
            for (int place = 0; place < QuickWords.Count; place++)
            {
                QuickWord word = QuickWords.At(place);
                yield return Seconds(rest);
                int from = _events.Count;
                float looked = LooksTo;
                yield return PointAt(word);
                if (!Wheel.IsOpen || Wheel.Choice != word) wrong.Add(word + ": the wheel points at " + Wheel.Choice + (Wheel.IsOpen ? "" : " and is shut"));
                if (!HudSays(UiText.Word(word))) wrong.Add(word + " is not written on it");
                if (!HudSays(UiText.WordsLetGo)) wrong.Add(word + ": the middle does not say how to say it");
                if (Mathf.Abs(Mathf.DeltaAngle(looked, LooksTo)) > 1f) wrong.Add(word + ": the view turned by " + Mathf.DeltaAngle(looked, LooksTo).ToString("0.0") + " degrees");
                if (place == 4) yield return Shot("words-open", 0f);
                yield return LetGoOfTheWheel();
                List<VoiceBank.Line> lines = LinesOf(bank, _me, word);
                bool read = false, heard = false;
                yield return Try(() =>
                {
                    read |= lines.Count > 0 ? lines.Any(l => HudSays(Words(l))) : HudSays(UiText.WordSaid(word));
                    heard |= WordSources().Any(s => s.volume > 0.01f && lines.Any(l => l.Clip == s.clip));
                    return read && heard && Said(from, _me, word) == 1;
                }, 1.2f, (ok, s) => { });
                if (place == 4) yield return Shot("words-said", 0f);
                if (Said(from, _me, word) != 1 || Said(from, _me) != 1) wrong.Add(word + " was said " + Said(from, _me, word) + " times, and " + Said(from, _me) + " words in all");
                if (!read) wrong.Add(word + " cannot be read afterwards");
                if (!heard) mute.Add(word + " (" + lines.Count + " lines)");
                if (Wheel.IsOpen) wrong.Add(word + ": the wheel stays open");
            }
            Check("WORDS", "each of the eight words can be pointed at, is written there, and is said once when the key is let go; the view stays where it was", wrong.Count == 0, wrong);
            Check("WORDS", "each of them is heard in the voice of the character", mute.Count == 0, mute);
        }

        private IEnumerator RestOfTheWheel(float rest)
        {
            yield return Seconds(rest);
            int from = _events.Count;
            bool told = false;
            for (float until = Now + 7f; Now < until;)
            {
                yield return PointAt(QuickWord.Go);
                told |= HudSays(UiText.WordsRest);
                yield return LetGoOfTheWheel();
            }
            List<GameplayEvent> said = _events.Skip(from).Where(e => e.Type == GameplayEventType.QuickWordSaid && e.ActorId == _me).ToList();
            float least = said.Count < 2 ? 0f : Enumerable.Range(1, said.Count - 1).Min(i => Between(said[i - 1], said[i]));
            Check("WORDS", "whoever hammers on the key for 7 s is heard three or four times, never twice within two seconds, and the wheel says that it rests",
                said.Count >= 3 && said.Count <= 4 && least >= View.Config.Survivor.quickWordRest - 0.02f && told, new Map { ["said"] = said.Count, ["shortest pause"] = least, ["told to wait"] = told });
        }

        private IEnumerator WalksOnWithTheWheel(Vector3 room, float rest)
        {
            yield return Seconds(rest);
            Put(_me, room);
            yield return Steps(3);
            int from = _events.Count, fired = Me.Stats.ShotsFired;
            Vector3 stood = Me.Position;
            yield return PointAt(QuickWord.None);
            _keys.Add(Key.W);
            _left = true;
            yield return Seconds(0.8f);
            bool open = Wheel.IsOpen;
            float walked = Flat(Me.Position, stood);
            int shots = Me.Stats.ShotsFired - fired;
            LetGo();
            yield return Seconds(0.4f);
            Check("WORDS", "with the wheel open he walks and shoots on, and letting go in the middle says nothing", open && walked > 1f && shots > 0 && Said(from, _me) == 0,
                new Map { ["open"] = open, ["metres"] = walked, ["shots"] = shots, ["words"] = Said(from, _me) });
            Put(_me, room);
            yield return Seconds(0.2f);
        }

        /// <summary>Esc, a menu, the board with the cards, and a player on the ground.</summary>
        private IEnumerator ShutWheel(float rest)
        {
            yield return Seconds(rest);
            int from = _events.Count;
            yield return PointAt(QuickWord.Careful);
            bool was = Wheel.IsOpen;
            yield return Tap(Key.Escape);
            bool closed = !Wheel.IsOpen && Shell.Menu.Count == 0;
            yield return Seconds(0.15f);
            bool stays = !Wheel.IsOpen;
            yield return LetGoOfTheWheel();
            yield return Seconds(0.3f);
            Check("WORDS", "the first Esc closes the wheel and nothing else, and then nothing is said", was && closed && stays && Said(from, _me) == 0,
                new Map { ["was open"] = was, ["closed, and no menu"] = closed, ["stays closed"] = stays, ["words"] = Said(from, _me), ["menu"] = Shell.Menu.Top?.GetType().Name });

            Shell.OpenPause();
            yield return Seconds(0.3f);
            _keys.Add(Key.Q);
            yield return Seconds(0.2f);
            bool inMenu = Wheel.IsOpen;
            Shell.Menu.Clear();
            yield return Seconds(0.25f);
            bool after = Wheel.IsOpen;
            _keys.Remove(Key.Q);
            yield return Seconds(0.15f);
            yield return PointAt(QuickWord.None);
            bool anew = Wheel.IsOpen;
            yield return LetGoOfTheWheel();
            Check("WORDS", "there is no wheel over a menu, nor after it until the key is pressed anew", !inMenu && !after && anew, new Map { ["over the menu"] = inMenu, ["after it"] = after, ["pressed anew"] = anew });

            _keys.Add(Key.Tab);
            yield return Seconds(0.3f);
            bool board = Session.Hud.Context.BoardOpen;
            _keys.Add(Key.Q);
            yield return Seconds(0.2f);
            bool both = Wheel.IsOpen;
            LetGo();
            yield return Seconds(0.3f);
            if (Session.Hud.Context.BoardOpen) yield return Tap(Key.Escape);
            if (board) Check("WORDS", "there is no wheel over the cards", !both, both);
            else _here["no wheel over the cards"] = "not tried: this match had no cards to choose from";

            yield return Seconds(rest);
            from = _events.Count;
            yield return PointAt(QuickWord.Medkit);
            was = Wheel.IsOpen;
            Hurt(_me, 1000);
            yield return Seconds(0.25f);
            bool stillOpen = Wheel.IsOpen;
            yield return LetGoOfTheWheel();
            bool down = Me.Life == LifeState.Downed;
            yield return PointAt(QuickWord.Medkit);
            bool opened = Wheel.IsOpen;
            yield return Shot("words-on-the-ground", 0f);
            yield return LetGoOfTheWheel();
            yield return Seconds(0.3f);
            Check("WORDS", "whoever goes down loses the wheel, cannot open it on the ground and says nothing", was && down && !stillOpen && !opened && Said(from, _me) == 0,
                new Map { ["was open"] = was, ["on the ground"] = down, ["still open"] = stillOpen, ["opened there"] = opened, ["words"] = Said(from, _me) });
            Restore(_me);
            yield return Seconds(0.3f);
        }

        private IEnumerator WordOfSomebodyElse(Vector3 room, float rest)
        {
            var bank = (VoiceBank)Shell.Lines;
            var order = new SurvivorCommand { SelectWeapon = WeaponSlot.Primary };
            Runner.SetBrain(1, new ScriptBrain((in BrainContext ctx) => order, human: true));
            List<VoiceBank.Line> lines = LinesOf(bank, 1, QuickWord.Careful);
            foreach ((float metres, bool near) in new[] { (12f, true), (20f, false) })
            {
                if (!FarSpot(room, metres, out Vector3 there))
                {
                    _here["a word from " + metres + " m"] = "not tried: no place that far away";
                    continue;
                }
                Put(1, there);
                yield return Seconds(rest);
                int from = _events.Count;
                order.Word = QuickWord.Careful;
                yield return Steps(3);
                order.Word = QuickWord.None;
                bool read = false, heard = false;
                for (float until = Now + 1f; Now < until;)
                {
                    read |= lines.Any(l => HudSays(Words(l)));
                    heard |= WordSources().Any(s => lines.Any(l => l.Clip == s.clip));
                    yield return null;
                }
                float away = Flat(View.Survivor(1).Position, Me.Position), range = View.Config.Survivor.quickWordRange;
                Check("WORDS", "a word of somebody " + metres + " m away is " + (near ? "read and heard" : "neither read nor heard"), Said(from, 1) == 1 && away < range == near && read == near && heard == near,
                    new Map { ["said"] = Said(from, 1), ["metres"] = away, ["range"] = range, ["read"] = read, ["heard"] = heard });
            }
            Runner.SetBrain(1, new ScriptBrain());
            Put(1, View.Level.SurvivorSpawns[1].Position);
        }

        private IEnumerator WheelInBothLanguages()
        {
            GameLanguage own = InEnglish ? GameLanguage.En : GameLanguage.Vi;
            foreach (GameLanguage language in new[] { GameLanguage.Vi, GameLanguage.En })
            {
                Shell.Speak(language);
                yield return Seconds(0.4f);
                foreach (Vector2Int size in Sizes)
                {
                    yield return Resize(size);
                    string where = language.ToString().ToLowerInvariant() + "-" + Screen.width + "x" + Screen.height;
                    yield return PointAt(QuickWord.Medkit);
                    var missing = Enumerable.Range(0, QuickWords.Count).Select(QuickWords.At).Where(w => !HudSays(UiText.Word(w))).Select(w => w + " does not say \"" + UiText.Word(w) + "\"").ToList();
                    if (!HudSays(UiText.WordsLetGo)) missing.Add("the middle does not say \"" + UiText.WordsLetGo + "\"");
                    List<object> problems = TextProblems(Session.Hud.Root);
                    Check("AC-25", "the wheel of words, " + where + ": its words are in this language", missing.Count == 0, missing);
                    Check("AC-25", "the wheel of words, " + where + ": every text fits, stays in the window and overlaps nothing", problems.Count == 0, problems.Take(12).ToList());
                    yield return Shot("S-words-" + where, 0f);
                    yield return Tap(Key.Escape);
                    yield return LetGoOfTheWheel();
                    yield return Seconds(0.15f);
                }
                yield return Resize(Sizes[0]);
            }
            Shell.Speak(own);
            yield return Seconds(0.3f);
        }

        private IEnumerator WheelOfTheStick(float rest)
        {
            TakeThePad();
            yield return Seconds(rest);
            int from = _events.Count;
            // It springs back before the other thumb is up.
            yield return PointAt(QuickWord.Medkit);
            QuickWord pointed = Wheel.Choice;
            yield return Shot("words-pad", 0f);
            bool hint = HudSays(UiText.WordsLetGo);
            _rightStick = Vector2.zero;
            yield return Seconds(0.12f);
            yield return LetGoOfTheWheel();
            yield return Seconds(0.3f);
            Check("WORDS", "on a gamepad: down on the cross opens it, the right stick chooses, and a stick that springs back a moment too early does not take the word away",
                pointed == QuickWord.Medkit && Said(from, _me, QuickWord.Medkit) == 1 && Said(from, _me) == 1, new Map { ["points at"] = pointed, ["said"] = Said(from, _me), ["names the buttons of the pad"] = hint });

            yield return Seconds(rest);
            from = _events.Count;
            yield return PointAt(QuickWord.Thanks);
            _rightStick = Vector2.zero;
            yield return Seconds(0.8f);
            QuickWord left = Wheel.Choice;
            yield return LetGoOfTheWheel();
            yield return Seconds(0.3f);
            Check("WORDS", "on a gamepad: a stick that has gone back to the middle for good means nothing", left == QuickWord.None && Said(from, _me) == 0, new Map { ["points at"] = left, ["said"] = Said(from, _me) });

            yield return PointAt(QuickWord.Follow);
            float looked = LooksTo;
            _keys.Remove(Key.Q);
            yield return Seconds(0.35f);
            float jumped = Mathf.Abs(Mathf.DeltaAngle(looked, LooksTo));
            _rightStick = Vector2.zero;
            yield return Seconds(0.2f);
            looked = LooksTo;
            _rightStick = Vector2.right;
            yield return Seconds(0.35f);
            float turned = Mathf.Abs(Mathf.DeltaAngle(looked, LooksTo));
            _rightStick = null;
            Check("WORDS", "on a gamepad: the view waits until the stick has been in the middle, then it turns again", jumped < 1f && turned > 5f, new Map { ["degrees after the word"] = jumped, ["degrees afterwards"] = turned });
            TakeTheKeyboard();
            yield return Seconds(0.2f);
        }

        // Captions of sounds ------------------------------------------------------------------------------------------------------

        private static readonly (SpecialKind Kind, HeardSound About, HeardSound Blow)[] Captioned =
        {
            (SpecialKind.Helmet, HeardSound.HelmetBreath, HeardSound.None), (SpecialKind.Speaker, HeardSound.KeoKeoMusic, HeardSound.None),
            (SpecialKind.Mannequin, HeardSound.MannequinStep, HeardSound.MannequinWindup), (SpecialKind.Guard, HeardSound.GuardStep, HeardSound.GuardWhistle),
            (SpecialKind.Cable, HeardSound.CableHum, HeardSound.CableCharge), (SpecialKind.Porter, HeardSound.PorterStep, HeardSound.PorterWindup)
        };

        private IEnumerator SoundCaptionsInTheGame()
        {
            yield return Fresh(AskedSeed, quietBots: true, noZombies: true);
            Check("CAPTIONS", "a new player has none of them", !Shell.Settings.Current.soundCaptions && Session.Hud.Captions == null);
            Shell.Settings.Edit(s => s.soundCaptions = true);
            yield return Seconds(0.3f);
            Check("CAPTIONS", "the setting turns them on in the match that is running", Session.Hud.Captions != null);
            if (Session.Hud.Captions == null) yield break;
            for (int id = 0; id < View.SurvivorCount; id++) if (id != _me) Put(id, View.Level.SurvivorSpawns[id].Position);
            float most = LongestWay(24f);
            var report = new Map();
            var wrong = new List<string>();
            foreach ((SpecialKind kind, HeardSound about, HeardSound blow) in Captioned)
            {
                NoZombies();
                Put(_me, Ahead(0f));
                yield return Face(_roomYaw);
                yield return Try(() => Session.Hud.Captions.Count == 0, 6f, (ok, s) => { if (!ok) wrong.Add("before " + kind + " the captions of the last one stay for more than 6 s"); });
                ZombieHandle zombie = NewSpecial(kind, Ahead(Mathf.Min(9f, most - 1f)), _roomYaw + 180f, Me.Position);
                var seen = new HashSet<HeardSound>();
                float began = Now, wound = -1f, shown = -1f, astray = 0f;
                bool behind = false;
                while (Now - began < 20f && !(seen.Contains(about) && (blow == HeardSound.None || shown >= 0f)))
                {
                    Restore(_me);
                    SoundCaptions captions = Session.Hud.Captions;
                    for (int row = 0; row < captions.Count; row++)
                    {
                        HeardSound sound = captions[row].Sound;
                        if (seen.Add(sound) && !HudSays(UiText.Heard(sound))) wrong.Add(sound + " is not on the HUD");
                        if (sound == about && Alive(zombie)) astray = Mathf.Max(astray, Flat(captions[row].Place, Seen(zombie).Position));
                        behind |= row > 0 && SoundCaptions.Warns(sound) && !SoundCaptions.Warns(captions[row - 1].Sound);
                    }
                    if (wound < 0f && SpecialOf(zombie).Phase == SpecialPhase.Windup) wound = Now;
                    if (shown < 0f && blow != HeardSound.None && seen.Contains(blow)) shown = Now;
                    yield return null;
                }
                yield return Shot("captions-" + kind, 0f);
                report[kind.ToString()] = new Map { ["captions"] = string.Join(" ", seen), ["blow seen after"] = wound < 0f ? -1f : wound - began, ["its caption later"] = shown < 0f || wound < 0f ? -1f : shown - wound, ["metres beside it"] = astray };
                if (!seen.Contains(about)) wrong.Add(kind + ": nothing says that it is about");
                if (blow != HeardSound.None && (shown < 0f || wound >= 0f && shown - wound > 0.35f)) wrong.Add(kind + ": the caption of its blow " + (shown < 0f ? "never comes" : "comes " + (shown - wound).ToString("0.00") + " s after it has begun"));
                if (astray > 3f) wrong.Add(kind + ": the arrow points " + astray.ToString("0.0") + " m beside it");
                if (behind) wrong.Add(kind + ": a warning stands below something else");
            }
            _here["captions"] = report;
            Check("CAPTIONS", "every special zombie is written on the HUD when it is about, and its blow within 0.35 s of the moment it begins, above everything else, with an arrow to where it stands", wrong.Count == 0, new Map { ["wrong"] = wrong, ["all"] = report });

            // One behind the back: the arrow points down.
            NoZombies();
            Put(_me, Ahead(Mathf.Min(8f, most * 0.5f)));
            yield return Face(_roomYaw);
            NewSpecial(SpecialKind.Cable, Ahead(0.5f), _roomYaw, Me.Position);
            yield return Try(() => { Restore(_me); return Session.Hud.Captions.Count > 0; }, 8f, (ok, s) => { });
            yield return Shot("captions-behind", 0.1f);
            NoZombies();
            yield return EveryCaption();
            Shell.Settings.Edit(s => s.soundCaptions = false);
            yield return Seconds(0.3f);
            Check("CAPTIONS", "and the setting turns them off again", Session.Hud.Captions == null);
        }

        /// <summary>All of them, three at a time, beside the cards of the player and the cards on offer.</summary>
        private IEnumerator EveryCaption()
        {
            Runner.Paused = true;
            GameLanguage own = InEnglish ? GameLanguage.En : GameLanguage.Vi;
            HeardSound[] all = Enum.GetValues(typeof(HeardSound)).Cast<HeardSound>().Where(s => s != HeardSound.None).ToArray();
            Transform eyes = Session.Eyes.transform;
            var stage = new HudStage(View);
            stage.Give(_me, CardId.C01, CardId.C07, CardId.C14);
            stage.Offer(_me, CardId.C14, CardId.C08, CardId.C12);
            Session.Hud.Staged = stage;
            foreach (GameLanguage language in new[] { GameLanguage.Vi, GameLanguage.En })
            {
                Shell.Speak(language);
                yield return Seconds(0.4f);
                foreach (Vector2Int size in Sizes)
                {
                    yield return Resize(size);
                    string where = language.ToString().ToLowerInvariant() + "-" + Screen.width + "x" + Screen.height;
                    var problems = new List<object>();
                    for (int i = 0; i < all.Length; i += SoundCaptions.Rows)
                    {
                        var captions = new SoundCaptions();
                        HeardSound[] three = Enumerable.Range(0, SoundCaptions.Rows).Select(k => all[(i + k) % all.Length]).ToArray();
                        for (int k = 0; k < three.Length; k++) captions.Hear(three[k], k, eyes.position + Quaternion.Euler(0f, k * 100f, 0f) * eyes.forward * 8f);
                        captions.Update(0.01f);
                        Session.Hud.Captions = captions;
                        yield return Frames(4);
                        foreach (HeardSound sound in three) if (!HudSays(UiText.Heard(sound))) problems.Add(sound + " is not written: \"" + UiText.Heard(sound) + "\"");
                        problems.AddRange(TextProblems(Session.Hud.Root));
                        if (i == 0) yield return Shot("S-captions-" + where, 0.1f);
                    }
                    Check("AC-25", "all " + all.Length + " captions, " + where + ": each is written, fits, stays in the window and overlaps nothing", problems.Count == 0, problems.Take(12).ToList());
                }
                yield return Resize(Sizes[0]);
            }
            Shell.Speak(own);
            Session.Hud.Staged = null;
            Runner.Paused = false;
            yield return Seconds(0.3f);
        }

        // Longer warnings ---------------------------------------------------------------------------------------------------------

        /// <summary>The setting, the match that is begun with it, and how long the three who strike take to do it.</summary>
        private IEnumerator LongerWarningsInTheGame()
        {
            // Who plays with strangers must read in the menu that addresses can be seen.
            yield return AtMenu();
            GameLanguage own = InEnglish ? GameLanguage.En : GameLanguage.Vi;
            foreach (GameLanguage language in new[] { GameLanguage.Vi, GameLanguage.En })
            {
                Shell.Speak(language);
                Shell.Menu.Open(new CoopScreen(Shell));
                yield return Seconds(0.4f);
                Check("SOCIAL", "the screen for playing with friends tells that addresses can be seen, " + language, MenuHas(UiText.AddressNote), UiText.AddressNote);
                yield return Judge("warnings-coop-" + language.ToString().ToLowerInvariant());
                Shell.Menu.CloseTop();
            }
            Shell.Speak(own);
            yield return Seconds(0.3f);
            var took = new Dictionary<bool, Dictionary<SpecialKind, float>>();
            SpecialKind[] kinds = { SpecialKind.Mannequin, SpecialKind.Cable, SpecialKind.Porter };
            foreach (bool on in new[] { false, true })
            {
                yield return Until(() => Shell != null && !Shell.IsLoading, LoadTimeout, "the game");
                Shell.Settings.Edit(s => s.longWarnings = on);
                MatchSession old = Session;
                LoadLevel();
                yield return IntoTheMatch(old);
                QuietBots();
                for (int id = 0; id < View.SurvivorCount; id++) if (id != _me) Put(id, View.Level.SurvivorSpawns[id].Position);
                LongestWay(20f);
                var times = took[on] = new Dictionary<SpecialKind, float>();
                foreach (SpecialKind kind in kinds)
                {
                    NoZombies();
                    Put(_me, Ahead(0f));
                    yield return Face(_roomYaw);
                    ZombieHandle zombie = NewSpecial(kind, Ahead(5f), _roomYaw + 180f, Me.Position);
                    uint begins = 0u, ends = 0u;
                    void Watch()
                    {
                        Restore(_me);
                        bool winds = SpecialOf(zombie).Phase == SpecialPhase.Windup;
                        if (winds && begins == 0u) begins = View.Match.Tick;
                        else if (!winds && begins != 0u && ends == 0u) ends = View.Match.Tick;
                    }
                    Runner.TickCompleted += Watch;
                    yield return Try(() => ends != 0u, 25f, (ok, s) => { });
                    Runner.TickCompleted -= Watch;
                    times[kind] = ends == 0u ? 0f : (ends - begins) * SimTime.TickSeconds;
                }
                NoZombies();
                _playsOn = false;
            }
            var wrong = new List<string>();
            foreach (SpecialKind kind in kinds)
                if (took[false][kind] <= 0f || Mathf.Abs(took[true][kind] / took[false][kind] - View.Config.Run.longWarningScale) > 0.12f) wrong.Add(kind + ": " + took[false][kind].ToString("0.00") + " s, then " + took[true][kind].ToString("0.00") + " s");
            _here["seconds of warning"] = kinds.ToDictionary(k => k.ToString(), k => (object)(took[false][k].ToString("0.00") + " -> " + took[true][k].ToString("0.00")));
            Check("WARNINGS", "with \"" + UiText.LongWarnings + "\" a blow is announced " + View.Config.Run.longWarningScale + " times as long in the next match", wrong.Count == 0, wrong.Count == 0 ? _here["seconds of warning"] : wrong);
            Shell.Settings.Edit(s => s.longWarnings = false);
        }

        // Moments -----------------------------------------------------------------------------------------------------------------

        /// <summary>The longest names and the largest numbers there can be.</summary>
        private static readonly Moment[] LongestMoments =
        {
            new Moment(MomentKind.DrawnOff, 1, 2, 23, 0, 312, 0, 80f), new Moment(MomentKind.HordeFrozen, 4, -1, 25, 0, 805, 1, 60f), new Moment(MomentKind.LastThroughDoor, 2, -1, 1, 3, 1105, 2, 100f)
        };

        private IEnumerator MomentsInTheGame()
        {
            yield return Fresh(5, quietBots: true, noZombies: true);
            LongestWay(16f);
            Check("MOMENTS", "a match begins without any", Shell.Moments.Best().Count == 0);

            // Two on the ground, up again within 20 seconds, with the key.
            Put(_me, Ahead(0f));
            yield return Face(_roomYaw);
            Put(1, Ahead(1.2f, -0.8f));
            Put(2, Ahead(1.2f, 0.8f));
            yield return Steps(3);
            Hurt(1, 1000);
            Hurt(2, 1000);
            yield return Steps(5);
            foreach (int id in new[] { 1, 2 })
            {
                yield return FacePoint(View.Survivor(id).Position + Vector3.up * 0.3f);
                _keys.Add(Key.E);
                yield return Try(() => View.Survivor(id).Life == LifeState.Healthy, 9f, (ok, s) => { });
                _keys.Remove(Key.E);
                yield return Seconds(0.15f);
            }
            List<Moment> found = Shell.Moments.Best().Where(m => m.Kind == MomentKind.Revives).ToList();
            Check("MOMENTS", "two teammates up again within 20 s are one", found.Count == 1 && found[0].Who == _me && found[0].Count == 2 && found[0].Seconds > 3 && found[0].Seconds <= 20, Tell(Shell.Moments.Best()));

            // His box broken among ten that stand around him.
            NoZombies();
            Put(1, View.Level.SurvivorSpawns[1].Position);
            Put(2, View.Level.SurvivorSpawns[2].Position);
            ZombieHandle speaker = NewSpecial(SpecialKind.Speaker, Ahead(8f), _roomYaw + 180f);
            for (int i = 0; i < 10; i++) NewZombie(Ahead(6.5f + i / 5 * 3f, (i % 5 - 2) * 0.9f), _roomYaw + 180f, i);
            yield return Steps(4);
            Wound(speaker, HitZone.Part, 5000);
            yield return Steps(4);
            found = Shell.Moments.Best().Where(m => m.Kind == MomentKind.HordeFrozen).ToList();
            Check("MOMENTS", "a speaker broken among ten of them is one", found.Count == 1 && found[0].Who == 0 && found[0].Count >= 8, Tell(Shell.Moments.Best()));

            // Down, and still three of them.
            NoZombies();
            Hurt(_me, 1000);
            yield return Until(() => Me.Life == LifeState.Downed, 3f, "the player on the ground");
            for (int i = 0; i < 3; i++)
            {
                ZombieHandle zombie = NewZombie(Ahead(5f, (i - 1) * 1.2f), _roomYaw + 180f, i);
                yield return Steps(3);
                Wound(zombie, HitZone.Head, 5000);
                yield return Steps(3);
            }
            found = Shell.Moments.Best().Where(m => m.Kind == MomentKind.KillsWhileDown).ToList();
            Check("MOMENTS", "three killed by somebody on the ground are one", found.Count == 1 && found[0].Who == 0 && found[0].Count == 3, Tell(Shell.Moments.Best()));

            // The results name them in the order they happened.
            for (int id = 0; id < View.SurvivorCount; id++) if (View.Survivor(id).Life != LifeState.Dead) yield return Kill(id);
            yield return Until(() => Shell.Menu.Top is ResultsScreen, 30f, "the results");
            yield return Seconds(1f);
            List<Moment> best = Shell.Moments.Best();
            List<string> says = MenuTexts();
            List<int> places = best.Select(m => says.IndexOf(Plain(UiText.MomentLine(m, _me)))).ToList();
            Check("MOMENTS", "the results tell of three of them, one line each, in the order they happened", best.Count == 3 && places.All(p => p >= 0) && places.SequenceEqual(places.OrderBy(p => p)) && best.Select(m => m.At).SequenceEqual(best.Select(m => m.At).OrderBy(t => t)),
                new Map { ["moments"] = Tell(best), ["places"] = string.Join(" ", places) });
            yield return Judge("moments-results");
            yield return LongestMomentsOnTheResults();
        }

        private List<string> Tell(List<Moment> moments) => moments.Select(m => m.At + " s: " + Plain(UiText.MomentLine(m, _me))).ToList();

        private IEnumerator LongestMomentsOnTheResults()
        {
            GameLanguage own = InEnglish ? GameLanguage.En : GameLanguage.Vi;
            var stage = new HudStage(View);
            stage.Now.Phase = MatchPhase.Ended;
            stage.Now.Result = MatchResult.Won;
            stage.Now.Reason = LossReason.None;
            stage.Now.Seed = ulong.MaxValue;
            stage.Now.Elapsed = 1799f;
            stage.Now.ZombiesKilled = 2345;
            stage.Now.EscapedCount = 5;
            for (int id = 0; id < 6; id++) stage.Survivors[id].Stats = new SurvivorStats { Kills = 388 + id, TimesDowned = 10 + id, RevivesDone = 12, Outcome = id == 3 ? SurvivorOutcome.LeftBehind : SurvivorOutcome.Escaped };
            foreach (GameLanguage language in new[] { GameLanguage.Vi, GameLanguage.En })
            {
                Shell.Speak(language);
                yield return Seconds(0.3f);
                foreach (Vector2Int size in Sizes)
                {
                    yield return Resize(size);
                    Shell.Menu.Clear();
                    Shell.Moments.Show(LongestMoments);
                    Shell.ShowResults(stage, 0, default);
                    yield return Judge("moments-" + language.ToString().ToLowerInvariant() + "-" + Screen.width + "x" + Screen.height);
                    List<string> says = MenuTexts();
                    Check("MOMENTS", "the three longest are all on the results, " + language + " " + Screen.width + "x" + Screen.height, LongestMoments.All(m => says.Contains(Plain(UiText.MomentLine(m, 0)))), says.Take(30).ToList());
                }
                yield return Resize(Sizes[0]);
            }
            Shell.Speak(own);
            Shell.Moments.Show();
            Shell.Menu.Clear();
        }
    }
}
#endif
