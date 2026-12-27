using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>
    /// The wheel of words without any drawing (04-game-design.md section 4.1): open as long as its key is held, turned with the
    /// mouse or the right stick, and what it points at is said when the key is let go. The player goes on walking and shooting.
    /// </summary>
    internal sealed class QuickWheelLogic
    {
        /// <summary>From the middle to the edge, in degrees the view would have turned: a flick of the hand.</summary>
        internal const float Reach = 8f;
        /// <summary>Share of the way to the edge below which nothing is meant. Letting go there says nothing.</summary>
        internal const float Nothing = 0.35f;
        /// <summary>The stick counts from here on. It springs back before the other thumb is up, so its choice stays for a moment.</summary>
        internal const float StickFrom = 0.5f, StickMemory = 0.35f;
        private const float Sector = 360f / QuickWords.Count;
        /// <summary>So many degrees beyond the border before the next word takes over.</summary>
        private const float Hold = 5f;
        /// <summary>The host counts the rest from when it hears of a word, and the line is not always equally fast.</summary>
        private const float Margin = 0.15f;

        private bool _spent, _byStick, _stickOut;
        private float _stickLeft;

        public bool IsOpen { get; private set; }
        /// <summary>At most 1 long, y is up.</summary>
        public Vector2 Pointer { get; private set; }
        public QuickWord Choice { get; private set; }
        /// <summary>Seconds until the match hears another word.</summary>
        public float Rest { get; private set; }

        /// <param name="allowed">The player is on his feet, and nothing covers the match.</param>
        /// <param name="restSeconds">Between two words.</param>
        /// <returns>What the player says now.</returns>
        public QuickWord Update(in PlayerInput keys, bool allowed, float restSeconds, float dt)
        {
            Rest = Mathf.Max(0f, Rest - dt);
            _stickOut = IsOpen || _stickOut && keys.Stick != Vector2.zero;
            _spent &= keys.WordsHeld;
            if (!allowed)
            {
                Close();
                // The key may still be down when the match is free again.
                _spent = keys.WordsHeld;
                return QuickWord.None;
            }
            if (!keys.WordsHeld)
            {
                QuickWord said = IsOpen && Rest <= 0f ? Choice : QuickWord.None;
                Close();
                if (said != QuickWord.None) Rest = restSeconds + Margin;
                return said;
            }
            if (_spent) return QuickWord.None;
            IsOpen = true;
            Point(keys, dt);
            return QuickWord.None;
        }

        /// <summary>Without a word. It opens again when the key is pressed anew.</summary>
        public void Cancel()
        {
            Close();
            _spent = true;
        }

        /// <summary>
        /// What is left for the view. While the wheel is open that is nothing, and afterwards the stick has to go back to the
        /// middle first, or the view would jump.
        /// </summary>
        public Vector2 Look(in PlayerInput keys) => IsOpen ? Vector2.zero : _stickOut ? keys.Point : keys.Look;

        /// <summary>For pictures.</summary>
        internal void Pose(QuickWord choice)
        {
            IsOpen = true;
            Choice = choice;
            Pointer = choice == QuickWord.None ? Vector2.zero : Way(choice);
        }

        /// <summary>To the word, y is up.</summary>
        internal static Vector2 Way(QuickWord word)
        {
            float angle = (word - QuickWord.Go) * Sector * Mathf.Deg2Rad;
            return new Vector2(Mathf.Sin(angle), Mathf.Cos(angle));
        }

        private void Close()
        {
            IsOpen = _byStick = false;
            Pointer = Vector2.zero;
            Choice = QuickWord.None;
        }

        private void Point(in PlayerInput keys, float dt)
        {
            if (keys.Stick.magnitude >= StickFrom)
            {
                _byStick = true;
                _stickLeft = StickMemory;
                Pointer = keys.Stick.normalized;
            }
            else if (keys.Point != Vector2.zero)
            {
                _byStick = false;
                Pointer = Vector2.ClampMagnitude(Pointer + keys.Point / Reach, 1f);
            }
            else if (_byStick && (_stickLeft -= dt) <= 0f)
            {
                _byStick = false;
                Pointer = Vector2.zero;
            }
            Choice = Choose();
        }

        private QuickWord Choose()
        {
            if (Pointer.magnitude < Nothing) return QuickWord.None;
            float angle = Mathf.Repeat(Mathf.Atan2(Pointer.x, Pointer.y) * Mathf.Rad2Deg, 360f);
            if (Choice != QuickWord.None && Mathf.Abs(Mathf.DeltaAngle(angle, (Choice - QuickWord.Go) * Sector)) <= Sector * 0.5f + Hold) return Choice;
            return QuickWords.At(Mathf.RoundToInt(angle / Sector) % QuickWords.Count);
        }
    }
}
