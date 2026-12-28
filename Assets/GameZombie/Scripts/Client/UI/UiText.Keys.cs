using System;
using GameZombie.Net;
using GameZombie.Sim;

namespace GameZombie.Client
{
    /// <summary>Every text that names a key or a button. The names are those of what the player has bound and holds in his hands.</summary>
    internal static partial class UiText
    {
        private const string Board = "<Keyboard>/", Mouse = "<Mouse>/";
        /// <summary>
        /// No font has the arrows, so a sign draws them (KeySign): those of a keyboard, and the cross of a gamepad with one arm lit.
        /// Up, down, left, right.
        /// </summary>
        public const char ArrowSign = '\u2190', CrossSign = '\uE000';
        /// <summary>The four buttons of a PlayStation gamepad, drawn as well: cross, circle, square, triangle.</summary>
        public const char ShapeSign = '\uE004';

        private static KeyMap _keys = new KeyMap();
        private static Func<string, string> _printed;
        private static readonly string[] Signs = new string[KeyMap.Count], InTexts = new string[KeyMap.Count];
        private static int _keysVersion, _namedFor = -1;

        /// <summary>The player holds a gamepad.</summary>
        public static bool ForPad { get; private set; }
        private static PadMake _make;
        /// <summary>Another number whenever a sign may read differently. Whoever shows one draws it anew then.</summary>
        public static int KeysVersion => _keysVersion * 2 + (English ? 1 : 0);

        /// <summary>The signs read differently from now on. Whoever listens has to stop when it leaves the screen.</summary>
        public static event Action KeysChanged;
        private static int _toldVersion;

        /// <param name="printed">What is printed on a key of this keyboard, by its path. Null when nobody knows.</param>
        /// <param name="make">What is written on the gamepad he holds.</param>
        public static void UseKeys(KeyMap keys, bool pad, Func<string, string> printed = null, PadMake make = PadMake.Xbox)
        {
            (_keys, ForPad, _printed, _make) = (keys, pad, printed, make);
            _keysVersion++;
            TellKeys();
        }

        /// <summary>Once a frame: another language changes the signs too.</summary>
        public static void TellKeys()
        {
            if (_toldVersion == KeysVersion) return;
            _toldVersion = KeysVersion;
            KeysChanged?.Invoke();
        }

        /// <summary>For a sign with a frame around it.</summary>
        public static string Key(KeyAction action)
        {
            NameKeys();
            return Signs[(int)action];
        }

        /// <summary>In the middle of a sentence.</summary>
        public static string KeyInText(KeyAction action)
        {
            NameKeys();
            return InTexts[(int)action];
        }

        /// <summary>At the beginning of a sentence.</summary>
        private static string KeyFirst(KeyAction action) => Capital(KeyInText(action));

        private static void NameKeys()
        {
            if (_namedFor == KeysVersion) return;
            _namedFor = KeysVersion;
            for (int i = 0; i < KeyMap.Count; i++)
            {
                string path = _keys[(KeyAction)i];
                InTexts[i] = ForPad ? PadInText((KeyAction)i) : KeyInText(path);
                Signs[i] = ForPad ? PadSign((KeyAction)i) : KeySign(path);
            }
        }

        private static string Capital(string text) => text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text.Substring(1);

        /// <summary>What stands on the sign of any key or mouse button there is.</summary>
        public static string KeySign(string path)
        {
            switch (path)
            {
                case Board + "upArrow": return ArrowSign.ToString();
                case Board + "downArrow": return ((char)(ArrowSign + 1)).ToString();
                case Board + "leftArrow": return ((char)(ArrowSign + 2)).ToString();
                case Board + "rightArrow": return ((char)(ArrowSign + 3)).ToString();
                default: return Capital(KeyInText(path));
            }
        }

        private static string KeyInText(string path)
        {
            if (path.StartsWith(Mouse, StringComparison.Ordinal))
                switch (path.Substring(Mouse.Length))
                {
                    case "leftButton": return T("chuột trái", "left mouse");
                    case "rightButton": return T("chuột phải", "right mouse");
                    case "middleButton": return T("chuột giữa", "middle mouse");
                    case "backButton": return T("chuột 4", "mouse 4");
                    default: return T("chuột 5", "mouse 5");
                }
            string key = path.StartsWith(Board, StringComparison.Ordinal) ? path.Substring(Board.Length) : path;
            // On another keyboard another letter stands in the same place. The digits stay: Windows gives them the letters of its Vietnamese layout.
            if (key.Length == 1) return char.IsDigit(key[0]) ? key : Printed(path) ?? key.ToUpperInvariant();
            if (key.StartsWith("numpad", StringComparison.Ordinal))
            {
                string rest = key.Substring("numpad".Length);
                return "Num " + (rest == "Divide" ? "/" : rest == "Multiply" ? "*" : rest == "Plus" ? "+" : rest == "Minus" ? "-" : rest == "Period" ? "." : rest);
            }
            switch (key)
            {
                case "leftShift": return "Shift";
                case "rightShift": return T("Shift phải", "right Shift");
                case "leftCtrl": return "Ctrl";
                case "rightCtrl": return T("Ctrl phải", "right Ctrl");
                case "leftAlt": return "Alt";
                case "rightAlt": return T("Alt phải", "right Alt");
                case "upArrow": return T("mũi tên lên", "up arrow");
                case "downArrow": return T("mũi tên xuống", "down arrow");
                case "leftArrow": return T("mũi tên trái", "left arrow");
                case "rightArrow": return T("mũi tên phải", "right arrow");
                case "capsLock": return "Caps Lock";
                case "pageUp": return "Page Up";
                case "pageDown": return "Page Down";
                case "backquote": return Printed(path) ?? "`";
                case "minus": return Printed(path) ?? "-";
                case "equals": return Printed(path) ?? "=";
                case "leftBracket": return Printed(path) ?? "[";
                case "rightBracket": return Printed(path) ?? "]";
                case "backslash": return Printed(path) ?? "\\";
                case "semicolon": return Printed(path) ?? ";";
                case "quote": return Printed(path) ?? "'";
                case "comma": return Printed(path) ?? ",";
                case "period": return Printed(path) ?? ".";
                case "slash": return Printed(path) ?? "/";
                default: return Printed(path) ?? Capital(key);
            }
        }

        /// <summary>Null unless it is one sign that every font has.</summary>
        private static string Printed(string path)
        {
            string text = _printed?.Invoke(path);
            return text != null && text.Length == 1 && text[0] > ' ' && text[0] < '\u007F' && !char.IsDigit(text[0]) ? text.ToUpperInvariant() : null;
        }

        // The buttons are where they are: only the keys can be changed.

        /// <summary>What is written on a button of the gamepad in his hands. The shapes of a PlayStation one are drawn on a sign and spelled in a sentence.</summary>
        private static string PadName(PadButtons button, bool spelled = false)
        {
            bool xbox = _make == PadMake.Xbox;
            string Shape(int index, string name) => spelled ? name : ((char)(ShapeSign + index)).ToString();
            switch (button)
            {
                // Its lowest button is an X to everybody here, and "chữ thập" already means the D-pad.
                case PadButtons.A: return xbox ? "A" : Shape(0, T("nút X", "Cross"));
                case PadButtons.B: return xbox ? "B" : Shape(1, T("nút tròn", "Circle"));
                case PadButtons.X: return xbox ? "X" : Shape(2, T("nút vuông", "Square"));
                case PadButtons.Y: return xbox ? "Y" : Shape(3, T("nút tam giác", "Triangle"));
                case PadButtons.LeftShoulder: return xbox ? "LB" : "L1";
                case PadButtons.RightShoulder: return xbox ? "RB" : "R1";
                case PadButtons.LeftTrigger: return xbox ? "LT" : "L2";
                case PadButtons.RightTrigger: return xbox ? "RT" : "R2";
                default: return xbox ? "View" : _make == PadMake.DualSense ? "Create" : "Share";
            }
        }

        private static string PadSign(KeyAction action)
        {
            switch (action)
            {
                case KeyAction.UseMedkit: return CrossSign.ToString();
                case KeyAction.Whistle: return ((char)(CrossSign + 2)).ToString();
                case KeyAction.Talk: return ((char)(CrossSign + 3)).ToString();
                case KeyAction.Jump: return PadName(PadButtons.A);
                case KeyAction.Crouch: return PadName(PadButtons.B);
                case KeyAction.Interact: return PadName(PadButtons.X);
                case KeyAction.SelectPrimary:
                case KeyAction.SelectPistol:
                case KeyAction.ThirdCard: return PadName(PadButtons.Y);
                case KeyAction.Words: return ((char)(CrossSign + 1)).ToString();
                default: return Capital(PadInText(action));
            }
        }

        private static string PadInText(KeyAction action)
        {
            switch (action)
            {
                case KeyAction.Forward:
                case KeyAction.Back:
                case KeyAction.Left:
                case KeyAction.Right: return T("cần trái", "left stick");
                case KeyAction.Sprint: return T("nhấn cần trái", "left stick press");
                case KeyAction.Mark: return T("nhấn cần phải", "right stick press");
                case KeyAction.Attack: return PadName(PadButtons.RightTrigger);
                case KeyAction.Aim: return PadName(PadButtons.LeftTrigger);
                case KeyAction.Reload: return PadName(PadButtons.RightShoulder);
                case KeyAction.Shove: return PadName(PadButtons.LeftShoulder);
                case KeyAction.Throw: return PadName(PadButtons.LeftTrigger) + " + " + PadName(PadButtons.RightShoulder);
                case KeyAction.Jump: return PadName(PadButtons.A, spelled: true);
                case KeyAction.Crouch: return PadName(PadButtons.B, spelled: true);
                case KeyAction.Interact: return PadName(PadButtons.X, spelled: true);
                case KeyAction.UseMedkit: return T("chữ thập lên", "D-pad up");
                case KeyAction.Whistle: return T("chữ thập trái", "D-pad left");
                case KeyAction.Talk: return T("chữ thập phải", "D-pad right");
                case KeyAction.Words: return T("chữ thập xuống", "D-pad down");
                case KeyAction.Cards: return PadName(PadButtons.View);
                default: return PadName(PadButtons.Y, spelled: true);
            }
        }

        /// <summary>Leads out of everything and cannot be changed.</summary>
        public static string PauseKey => !ForPad ? "Esc" : _make == PadMake.Xbox ? "Menu" : "Options";
        public static string TalkKey => Key(KeyAction.Talk);
        public static string BoardKey => Key(KeyAction.Cards);
        public static string WhistleKey => Key(KeyAction.Whistle);
        /// <summary>Three other cards. The gamepad reloads with a button that is not at hand there.</summary>
        public static string RerollKey => ForPad ? PadName(PadButtons.X) : Key(KeyAction.Reload);
        /// <summary>The same before a match.</summary>
        public static string OpeningRerollKey => ForPad ? PadName(PadButtons.X) : KeySign(_keys.InMenus(KeyAction.Reload));
        /// <summary>Takes the card that is chosen. A keyboard has a number for each.</summary>
        public static string PadTakes => PadName(PadButtons.A);
        /// <summary>The number of a card, 0 to 2, on the board of a match.</summary>
        public static string CardKey(int index) => Key(KeyAction.SelectPrimary + index);

        /// <summary>The four keys to walk with.</summary>
        private static string Walk(string between)
        {
            if (ForPad) return Key(KeyAction.Forward);
            bool letters = true, arrows = true;
            for (KeyAction action = KeyAction.Forward; action <= KeyAction.Right; action++)
            {
                letters &= KeyInText(action).Length == 1;
                arrows &= _keys[action].EndsWith("Arrow", StringComparison.Ordinal);
            }
            if (arrows) return T("Các phím mũi tên", "Arrow keys");
            if (!letters) between = " / ";
            return KeyFirst(KeyAction.Forward) + between + KeyInText(KeyAction.Left) + between + KeyInText(KeyAction.Back) + between + KeyInText(KeyAction.Right);
        }

        private static string HoldDown => T("Giữ ", "Hold ");
        private static string Press => T("Nhấn ", "Press ");
        /// <summary>The thumb that would hold View down is the one that chooses, so on a gamepad it is tapped.</summary>
        private static string OpenCards => ForPad ? Press + BoardKey : HoldDown + KeyInText(KeyAction.Cards);

        // HUD
        public static string SpectatingTip => (ForPad ? PadName(PadButtons.LeftTrigger) + ", " + PadName(PadButtons.RightTrigger) : _keys[KeyAction.Attack] == Mouse + "leftButton" && _keys[KeyAction.Aim] == Mouse + "rightButton"
            ? T("Chuột trái/phải", "Left/right click") : KeyFirst(KeyAction.Attack) + ", " + KeyInText(KeyAction.Aim)) + T(" để đổi người", " to switch");
        public static string TakeBody => Press + KeyInText(KeyAction.Interact) + T(" để chơi tiếp bằng một BOT", " to play on as a BOT");

        /// <summary>In the order of Hint.</summary>
        public static string[] Hints => new[]
        {
            Walk("") + T(" để đi, ", " to move, ") + (ForPad ? T("nhấn cần để chạy", "press it to sprint") : KeyInText(KeyAction.Sprint) + T(" để chạy", " to sprint")),
            T("Súng nằm trên tấm bạt: lại gần rồi nhấn ", "Guns on the mat: get close and press ") + KeyInText(KeyAction.Interact) + T(" để lấy", " to take one"),
            KeyFirst(KeyAction.Shove) + T(" để đẩy lùi", " to shove them back"),
            HoldDown + KeyInText(KeyAction.Throw) + T(" để ngắm, thả ra là ném", " to aim, let go to throw"),
            HoldDown + KeyInText(KeyAction.UseMedkit) + T(" để tự băng bó", " to heal yourself"),
            T("Nhắm vào đầu để hạ nhanh hơn", "Aim for the head to drop them faster"),
            KeyFirst(KeyAction.Reload) + T(" để nạp đạn", " to reload"),
            T("Lại gần và giữ ", "Get close and hold ") + KeyInText(KeyAction.Interact) + T(" để cứu", " to revive")
        };
        public static string HintShelf => HoldDown + KeyInText(KeyAction.UseMedkit) + T(" để tự băng bó. Túi dùng trong phòng này được bù lại.", " to heal yourself. Medkits used in this room are replaced.");
        public static string HintCards => T("Bạn còn thẻ chưa chọn. ", "You have a card to pick. ") + OpenCards + ".";
        public static string AlertCabinet => T("Tủ đồ đã mở. ", "Locker open. ") + OpenCards + T(" để chọn thẻ.", " to pick a card.");
        public static string NoticeBotCards => T("BOT đã chọn thẻ. ", "BOTs have picked. ") + OpenCards + T(" để xem.", " to look.");
        /// <summary>In the order of SpecialKind.</summary>
        public static string[] SpecialHints => new[]
        {
            "", T("Nón Bảo Hiểm: bấm ", "Helmethead: press ") + KeyInText(KeyAction.Shove) + T(" đẩy cho rơi mũ, rồi bắn đầu.", " to knock the helmet off, then shoot the head."),
            T("Kẹo Kéo: bắn vỡ loa để choáng cả bầy.", "Taffy Man: shoot his speaker to stun the whole horde."),
            T("Ma-nơ-canh: phải có người nhìn thì nó mới đứng im. Đẩy cho nứt vỏ rồi bắn.", "Mannequin: moves when nobody looks. Shove it to crack the shell, then shoot."),
            T("Ông Gác: đừng nói to, tránh đèn. Hắn đưa còi lên thì bấm ", "Watchman: keep quiet, avoid his light. If he lifts the whistle, ") + KeyInText(KeyAction.Shove) + T(" đẩy.", " to shove."),
            T("Bầu Sô: gây ồn dụ vào vòng đèn, bật điện, rồi bắn loa.", "Bầu Sô: lure him with noise to a light ring, power it, shoot his speakers."),
            HintCable, HintPorter
        };

        // Cards. A long name would push the sentence into the price below it; the whistle has a sign on the screen as well.
        private static string WhistleInBrackets => ForPad || KeyInText(KeyAction.Whistle).Length > 6 ? "" : " (" + KeyInText(KeyAction.Whistle) + ")";
        public static string OtherPage => ForPad ? T("Chữ thập lên, xuống: đổi trang", "D-pad up, down: other page") : T("Lăn chuột: đổi trang", "Mouse wheel: other page");
        public static string TeamPage => ForPad ? T("Chữ thập xuống: thẻ của đội", "D-pad down: the team's") : T("Lăn chuột: thẻ của đội", "Mouse wheel: the team's");

        // Microphone
        /// <summary>In the order of MicMode.</summary>
        public static string[] MicModes => new[]
        {
            T("Tắt", "Off"), ForPad ? T("Giữ nút nói", "Hold to talk") : (_keys[KeyAction.Talk].StartsWith(Board, StringComparison.Ordinal) ? T("Giữ phím ", "Hold ") : HoldDown) + KeyInText(KeyAction.Talk),
            T("Luôn mở", "Always on")
        };
        /// <param name="toTeam">The others in the room hear the player too.</param>
        public static string VoiceHint(MicMode mode, bool toTeam = false) => mode == MicMode.Hold
            ? HoldDown + KeyInText(KeyAction.Talk) + (toTeam ? T(" để nói với đồng đội. Càng to, zombie càng dễ nghe thấy.", " to talk to your team. The louder you are, the more zombies hear.")
                : T(" để nói. Càng to, zombie ở càng xa càng nghe thấy.", " to talk. The louder you are, the farther zombies hear you."))
            : toTeam ? T("Micro đang mở. Cả đồng đội lẫn zombie đều nghe thấy bạn.", "Your mic is live. Your team hears you, and so do the zombies.")
                : T("Micro đang mở. Bạn nói to là zombie nghe thấy.", "Your mic is live. Get loud and the zombies hear you.");

        public static string BrightnessNote => T("Vào trận rồi bấm " + PauseKey + " để vừa chỉnh vừa nhìn cảnh.", "Press " + PauseKey + " during a match to adjust it with the scene in view.");

        /// <summary>Key and what it does, in reading order (section 6.2).</summary>
        public static (string Key, string Does)[] Controls => ForPad ? PadControls : new[]
        {
            (Walk(" "), T("Di chuyển", "Move")), (Key(KeyAction.Attack), T("Bắn", "Shoot")), (Key(KeyAction.Sprint), T("Chạy", "Sprint")),
            (Key(KeyAction.Aim), T("Ngắm (bật/tắt)", "Aim (toggle)")), (Key(KeyAction.Jump), T("Nhảy", "Jump")), (Key(KeyAction.Reload), T("Nạp đạn", "Reload")),
            (Key(KeyAction.Crouch), T("Ngồi (giữ)", "Crouch (hold)")), (Key(KeyAction.Shove), T("Đẩy lùi", "Shove")), (Key(KeyAction.Throw), T("Ném (giữ để ngắm)", "Throw (hold to aim)")),
            (Key(KeyAction.Interact), T("Tương tác, giữ để cứu", "Use, hold to revive")),
            (KeyFirst(KeyAction.SelectPrimary) + " / " + KeyInText(KeyAction.SelectPistol) + T(" / lăn chuột", " / wheel"), T("Đổi súng", "Switch weapon")),
            (Key(KeyAction.UseMedkit), T("Băng bó (giữ)", "Heal (hold)")), (Key(KeyAction.Cards), T("Thẻ (giữ hoặc chạm)", "Cards (hold or tap)")),
            (Key(KeyAction.Whistle), T("Thổi còi", "Whistle")), (Key(KeyAction.Mark), T("Chỉ mục tiêu", "Mark a target")),
            (Key(KeyAction.Words), T("Câu nhanh (giữ)", "Quick phrases (hold)")), (PauseKey, T("Tạm dừng", "Pause")),
            (Key(KeyAction.Talk), T("Nói (khi bật micro trong Cài đặt)", "Talk (turn on the mic in Settings)"))
        };

        private static (string Key, string Does)[] PadControls => new[]
        {
            (T("Cần trái", "Left stick"), T("Di chuyển", "Move")), (T("Cần phải", "Right stick"), T("Nhìn", "Look")), (Key(KeyAction.Attack), T("Bắn", "Shoot")), (Key(KeyAction.Aim), T("Ngắm (giữ)", "Aim (hold)")),
            (Key(KeyAction.Reload), T("Nạp đạn", "Reload")), (Key(KeyAction.Shove), T("Đẩy lùi", "Shove")), (Key(KeyAction.Throw), T("Ném (giữ để ngắm)", "Throw (hold to aim)")),
            (Key(KeyAction.Jump), T("Nhảy", "Jump")), (Key(KeyAction.Crouch), T("Ngồi hoặc đứng", "Crouch or stand")),
            (Key(KeyAction.Interact), T("Tương tác, giữ để cứu", "Use, hold to revive")), (Key(KeyAction.SelectPrimary), T("Đổi súng", "Switch weapon")),
            (Key(KeyAction.Sprint), T("Chạy", "Sprint")), (Key(KeyAction.Mark), T("Chỉ mục tiêu", "Mark a target")),
            (Key(KeyAction.UseMedkit), T("Băng bó (giữ)", "Heal (hold)")), (Key(KeyAction.Whistle), T("Thổi còi", "Whistle")),
            (Key(KeyAction.Words), T("Câu nhanh (giữ)", "Quick phrases (hold)")), (BoardKey, T("Bảng thẻ", "Cards")), (PauseKey, T("Tạm dừng", "Pause")),
            (Key(KeyAction.Talk), T("Nói (khi bật micro trong Cài đặt)", "Talk (turn on the mic in Settings)"))
        };

        // The screen where they are changed -----------------------------------------------------
        public static string ControlSettings => T("Điều khiển", "Controls");
        public static string KeysTitle => T("Bàn phím và chuột", "Keyboard and mouse");
        public static string KeysNote => T("Chọn một hàng rồi nhấn phím mới. Lăn chuột luôn đổi súng.", "Pick a row, then press the new key. The wheel always switches weapons.");
        public static string PadTitle => T("Tay cầm", "Gamepad");
        public static string PadNote => T("Nút của tay cầm không đổi được. Khi cầm tay cầm, bảng nút nằm ở menu Tạm dừng.", "The buttons can't be changed. While you play with one, the pause menu lists them.");
        public static string PadSpeed => T("Tốc độ xoay", "Look sensitivity");
        public static string PadInvert => T("Đảo trục dọc", "Invert Y axis");
        public static string PadInvertNote => T("Đẩy cần lên thì nhìn xuống.", "Push the stick up to look down.");
        public static string PadHelp => T("Trợ ngắm", "Aim assist");
        public static string PadHelpNote => T("Xoay chậm lại khi tâm ngắm lướt qua zombie. Không tự kéo tâm.", "Turning slows down as the crosshair passes over a zombie. It never aims for you.");
        public static string Rumble => T("Rung tay cầm", "Vibration");
        public static string ResetKeys => T("Về mặc định", "Reset to defaults");
        public static string ResetKeysAsk => T("Đưa phím và tay cầm về mặc định?", "Reset keys and gamepad to defaults?");
        public static string ResetKeepsKeys => T("Phím và tay cầm giữ nguyên. Đặt lại chúng trong mục Điều khiển.", "Keys and gamepad stay as they are. Reset them under Controls.");
        public static string PressNewKey(KeyAction action) => T("Phím mới cho: ", "New key for: ") + ActionName(action);
        public static string PressNewKeyNote(KeyAction action) =>
            T("Nhấn một phím hoặc nút chuột. Đang dùng: ", "Press a key or a mouse button. Now: ") + KeyInText(_keys[action]) + ". " + (ForPad ? Capital(PadName(PadButtons.B, spelled: true)) : "Esc") + ": " + T("thôi.", "cancel.");
        public static string KeyIsTaken => T("Phím này không dùng được. Hãy chọn phím khác.", "That key can't be used. Pick another one.");
        public static string KeyChanged(KeyAction action) => ActionName(action) + ": " + KeyInText(_keys[action]) + ".";
        /// <summary>Two have changed places, and the player must not find out in the match.</summary>
        public static string KeysSwapped(KeyAction action, KeyAction other) =>
            T("Đã đổi chỗ. ", "Swapped. ") + ActionName(action) + ": " + KeyInText(_keys[action]) + " · " + ActionName(other) + ": " + KeyInText(_keys[other]) + ".";
        public static string PadUnplugged => T("Tay cầm đã bị rút. Cắm lại hoặc dùng bàn phím.", "Gamepad disconnected. Plug it back in, or use the keyboard.");

        public static string ActionName(KeyAction action)
        {
            switch (action)
            {
                case KeyAction.Forward: return T("Đi tới", "Forward");
                case KeyAction.Back: return T("Đi lùi", "Back");
                case KeyAction.Left: return T("Sang trái", "Left");
                case KeyAction.Right: return T("Sang phải", "Right");
                case KeyAction.Sprint: return T("Chạy", "Sprint");
                case KeyAction.Crouch: return T("Ngồi (giữ)", "Crouch (hold)");
                case KeyAction.Jump: return T("Nhảy", "Jump");
                case KeyAction.Attack: return T("Bắn", "Shoot");
                case KeyAction.Aim: return T("Ngắm (bật/tắt)", "Aim (toggle)");
                case KeyAction.Reload: return T("Nạp đạn, đổi 3 lá", "Reload, redraw 3 cards");
                case KeyAction.Shove: return T("Đẩy lùi", "Shove");
                case KeyAction.Throw: return T("Ném (giữ để ngắm)", "Throw (hold to aim)");
                case KeyAction.SelectPrimary: return T("Súng chính, thẻ 1", "Primary weapon, card 1");
                case KeyAction.SelectPistol: return T("Súng phụ, thẻ 2", "Sidearm, card 2");
                case KeyAction.ThirdCard: return T("Thẻ 3", "Card 3");
                case KeyAction.Interact: return T("Tương tác, giữ để cứu", "Use, hold to revive");
                case KeyAction.UseMedkit: return T("Băng bó (giữ)", "Heal (hold)");
                case KeyAction.Whistle: return T("Thổi còi", "Whistle");
                case KeyAction.Mark: return T("Chỉ mục tiêu", "Mark a target");
                case KeyAction.Talk: return T("Nói (khi bật micro)", "Talk (with the mic on)");
                case KeyAction.Words: return T("Câu nhanh (giữ)", "Quick phrases (hold)");
                default: return T("Bảng thẻ (giữ hoặc chạm)", "Cards (hold or tap)");
            }
        }
    }
}
