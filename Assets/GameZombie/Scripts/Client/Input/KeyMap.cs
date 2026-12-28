using System;
using System.Collections.Generic;
using System.Text;

namespace GameZombie.Client
{
    /// <summary>What a player can put on another key, in the order of the rows.</summary>
    public enum KeyAction
    {
        Forward, Back, Left, Right, Sprint, Crouch, Jump, Attack, Aim, Reload, Shove, Throw, SelectPrimary, SelectPistol, ThirdCard,
        Interact, UseMedkit, Whistle, Mark, Talk, Cards, Words
    }

    /// <summary>
    /// Which key or mouse button does what. Every action always has exactly one: a key that is taken changes places with the one
    /// it replaces. Keys go by their place on the board, as the Input System names them, whatever is printed on them.
    /// </summary>
    public sealed class KeyMap
    {
        public const int Count = (int)KeyAction.Words + 1;
        private const string Keyboard = "<Keyboard>/", Mouse = "<Mouse>/";

        /// <summary>By KeyAction.</summary>
        private static readonly string[] Defaults =
        {
            Keyboard + "w", Keyboard + "s", Keyboard + "a", Keyboard + "d", Keyboard + "leftShift", Keyboard + "leftCtrl", Keyboard + "space",
            Mouse + "leftButton", Mouse + "rightButton", Keyboard + "r", Keyboard + "f", Keyboard + "g", Keyboard + "1", Keyboard + "2", Keyboard + "3",
            Keyboard + "e", Keyboard + "4", Keyboard + "t", Mouse + "middleButton", Keyboard + "v", Keyboard + "tab", Keyboard + "q"
        };

        /// <summary>
        /// All there is to choose from. Not Esc, which always leads out, and not what belongs to Windows. A key that no keyboard
        /// has would leave its action without one.
        /// </summary>
        private static readonly HashSet<string> Known = List();
        private static readonly HashSet<string> OfMenus = new HashSet<string>(Array.ConvertAll(
            "w a s d upArrow downArrow leftArrow rightArrow tab enter numpadEnter space 1 2 3 numpad1 numpad2 numpad3".Split(' '), key => Keyboard + key), StringComparer.Ordinal);

        private readonly string[] _paths = (string[])Defaults.Clone();

        public string this[KeyAction action] => _paths[(int)action];

        public static bool MayBind(string path) => path != null && Known.Contains(path);

        /// <summary>
        /// The same key in a menu. There the left mouse button belongs to the pointer, and an action that has got it listens to its
        /// usual key instead: else every click would do it as well. The keys that walk through a menu and choose in it do not ask for
        /// three other cards either, nor do they talk: only these two actions listen there. They never share a key.
        /// </summary>
        public string InMenus(KeyAction action)
        {
            if (!IsBusyInMenus(action)) return this[action];
            if (action != KeyAction.Reload && action != KeyAction.Talk) return Defaults[(int)action];
            KeyAction other = action == KeyAction.Reload ? KeyAction.Talk : KeyAction.Reload;
            return !IsBusyInMenus(other) && this[other] == Defaults[(int)action] ? Defaults[(int)other] : Defaults[(int)action];
        }

        private bool IsBusyInMenus(KeyAction action) =>
            this[action] == Mouse + "leftButton" || (action == KeyAction.Reload || action == KeyAction.Talk) && OfMenus.Contains(this[action]);

        public bool Uses(string path) => Array.IndexOf(_paths, path) >= 0;

        public bool IsDefault
        {
            get
            {
                for (int i = 0; i < Count; i++) if (_paths[i] != Defaults[i]) return false;
                return true;
            }
        }

        /// <summary>Puts an action on a key. What was there before gets the old key of this one, so nothing is ever left without.</summary>
        /// <returns>The action that had to change places, or null.</returns>
        public KeyAction? Bind(KeyAction action, string path)
        {
            string old = this[action];
            if (!MayBind(path) || path == old) return null;
            int other = Array.IndexOf(_paths, path);
            if (other >= 0) _paths[other] = old;
            _paths[(int)action] = path;
            return other < 0 ? (KeyAction?)null : (KeyAction)other;
        }

        /// <summary>For settings.json: only what differs from the defaults, such as "Reload=&lt;Keyboard&gt;/k;Mark=&lt;Mouse&gt;/backButton".</summary>
        public string ToText()
        {
            var text = new StringBuilder();
            for (int i = 0; i < Count; i++)
            {
                if (_paths[i] == Defaults[i]) continue;
                if (text.Length > 0) text.Append(';');
                text.Append((KeyAction)i).Append('=').Append(_paths[i]);
            }
            return text.ToString();
        }

        /// <summary>
        /// One entry after the other on top of the defaults. That gives back every map there can be, and a broken entry costs only
        /// itself: whatever the text says, no two actions share a key and none is without.
        /// </summary>
        public static KeyMap Parse(string text)
        {
            var map = new KeyMap();
            foreach (string entry in (text ?? "").Split(';'))
            {
                int at = entry.IndexOf('=');
                if (at <= 0) continue;
                // Numbers would pass for names.
                int action = Array.IndexOf(Names, entry.Substring(0, at).Trim());
                if (action >= 0) map.Bind((KeyAction)action, entry.Substring(at + 1).Trim());
            }
            return map;
        }

        private static readonly string[] Names = Enum.GetNames(typeof(KeyAction));

        private static HashSet<string> List()
        {
            var list = new HashSet<string>(StringComparer.Ordinal);
            void Add(string device, string names)
            {
                foreach (string name in names.Split(' ')) list.Add(device + name);
            }
            for (char letter = 'a'; letter <= 'z'; letter++) list.Add(Keyboard + letter);
            for (int i = 0; i <= 9; i++) Add(Keyboard, i + " numpad" + i);
            for (int i = 1; i <= 12; i++) list.Add(Keyboard + "f" + i);
            Add(Keyboard, "space enter tab backspace capsLock leftShift rightShift leftCtrl rightCtrl leftAlt rightAlt upArrow downArrow leftArrow rightArrow");
            Add(Keyboard, "insert delete home end pageUp pageDown backquote minus equals leftBracket rightBracket backslash semicolon quote comma period slash");
            Add(Keyboard, "numpadEnter numpadDivide numpadMultiply numpadPlus numpadMinus numpadPeriod OEM1 OEM2");
            Add(Mouse, "leftButton rightButton middleButton backButton forwardButton");
            return list;
        }
    }
}
