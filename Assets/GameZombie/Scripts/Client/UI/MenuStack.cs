using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace GameZombie.Client
{
    /// <summary>A panel on the stack. Fills the screen, so the mouse cannot reach what is below it.</summary>
    internal abstract class GzScreen : VisualElement
    {
        protected GzScreen() => AddToClassList("gz-screen");

        /// <summary>The menu and the results cannot be left with Esc.</summary>
        public virtual bool ClosesOnEscape => true;
        public Focusable FirstFocus { get; protected set; }
        /// <summary>Where the focus returns to when the panel above closes.</summary>
        public Focusable LastFocus { get; set; }
        public Action Closed { get; set; }
        /// <summary>
        /// Makes the panel once more after the language has changed. Null for a panel that can be neither below the settings nor
        /// change the language itself.
        /// </summary>
        public Func<GzScreen> Again { get; protected set; }
        public virtual void OnClosing() { }

        /// <summary>A control goes away while the panel is open. Whoever stood on it is back at the first one.</summary>
        public void Release(VisualElement control)
        {
            if (LastFocus == control) LastFocus = null;
            if (control.focusController != null && control.focusController.focusedElement == control) FirstFocus?.Focus();
        }

        /// <summary>True when the panel answered the key itself, for example with a question.</summary>
        public virtual bool OnEscape() => false;
        /// <summary>Once a frame while the panel is on top, for keys that no control answers to.</summary>
        public virtual void OnFrame() { }
        /// <summary>Tab always moves the focus here; else it acts like the arrows.</summary>
        public virtual bool TabLeavesLists => false;
        /// <summary>Only the arrows up (-1) and down (1), before anything else. True when the panel used it.</summary>
        public virtual bool OnRow(int direction) => false;
        /// <summary>Up (-1) and down (1). True when the panel used it for something else than moving the focus.</summary>
        public virtual bool OnMove(int direction) => false;
        /// <summary>Left (-1) and right (1), when the control with the focus has no use for them. True when the panel used it.</summary>
        public virtual bool OnSide(int direction) => false;
    }

    /// <summary>
    /// Open panels, the topmost last. The only place that acts on the Pause key: one press goes back exactly one level,
    /// or opens the pause menu when nothing is open.
    /// </summary>
    internal sealed class MenuStack
    {
        private readonly VisualElement _layer;
        private readonly List<GzScreen> _screens = new List<GzScreen>();

        public MenuStack(VisualElement layer)
        {
            _layer = layer;
            layer.RegisterCallback<NavigationMoveEvent>(OnMove, TrickleDown.TrickleDown);
            // The same Esc press also arrives as a cancel event; acting on both would go back two levels.
            layer.RegisterCallback<NavigationCancelEvent>(e => e.StopPropagation(), TrickleDown.TrickleDown);
        }

        public int Count => _screens.Count;
        public GzScreen Top => _screens.Count > 0 ? _screens[_screens.Count - 1] : null;
        /// <summary>Asked several times per frame, so it allocates nothing.</summary>
        public bool Contains<T>() where T : GzScreen
        {
            foreach (GzScreen screen in _screens) if (screen is T) return true;
            return false;
        }
        /// <summary>The uppermost one of its kind, or null.</summary>
        public T Find<T>() where T : GzScreen => _screens.OfType<T>().LastOrDefault();

        /// <summary>Null when the match cannot be paused now.</summary>
        public Func<GzScreen> PauseScreen { get; set; }

        public void Open(GzScreen screen)
        {
            if (Top != null && Focused is VisualElement focused && Top.Contains(focused)) Top.LastFocus = focused;
            _screens.Add(screen);
            _layer.Add(screen);
            screen.FirstFocus?.Focus();
        }

        public void CloseTop()
        {
            GzScreen screen = Top;
            if (screen == null) return;
            _screens.RemoveAt(_screens.Count - 1);
            screen.OnClosing();
            screen.RemoveFromHierarchy();
            (Top?.LastFocus ?? Top?.FirstFocus)?.Focus();
            screen.Closed?.Invoke();
        }

        /// <summary>Panels read their texts when they are made. In another language they are made again, and the focus stays where it was.</summary>
        public void Reword()
        {
            for (int i = 0; i < _screens.Count; i++)
            {
                GzScreen old = _screens[i];
                if (old.Again == null) continue;
                bool top = old == Top;
                int place = Controls(old).IndexOf((top && Focused is VisualElement focused && old.Contains(focused) ? focused : old.LastFocus) as VisualElement);
                // First it lets go of what the new one needs as well.
                old.OnClosing();
                GzScreen fresh = old.Again();
                fresh.Closed = old.Closed;
                _screens[i] = fresh;
                _layer.Insert(_layer.IndexOf(old), fresh);
                old.RemoveFromHierarchy();
                List<VisualElement> controls = Controls(fresh);
                if (place >= 0 && place < controls.Count) fresh.LastFocus = controls[place];
                if (top) (fresh.LastFocus ?? fresh.FirstFocus)?.Focus();
            }
        }

        private static List<VisualElement> Controls(GzScreen screen) => screen.Query(className: "gz-control").ToList();

        /// <summary>For scene changes: nothing is asked and nothing gets the focus back.</summary>
        public void Clear()
        {
            foreach (GzScreen screen in _screens)
            {
                screen.OnClosing();
                screen.RemoveFromHierarchy();
            }
            _screens.Clear();
        }

        /// <returns>True when a panel was closed or opened.</returns>
        public bool OnPausePressed()
        {
            if (Top != null)
            {
                if (Top.OnEscape()) return true;
                if (!Top.ClosesOnEscape) return false;
                UiSoundEvent.Send(Top, UiSound.Back);
                CloseTop();
                return true;
            }
            GzScreen pause = PauseScreen?.Invoke();
            if (pause == null) return false;
            Open(pause);
            return true;
        }

        /// <summary>A click beside the buttons takes the focus away; the keyboard must never lose its place.</summary>
        public void KeepFocus()
        {
            if (Top == null) return;
            if (Focused is VisualElement focused && Top.Contains(focused)) Top.LastFocus = focused;
            else if ((Top.LastFocus ?? Top.FirstFocus) is VisualElement last && last.enabledInHierarchy) last.Focus();
        }

        private Focusable Focused => _layer.focusController?.focusedElement;

        private void OnMove(NavigationMoveEvent e)
        {
            e.StopPropagation();
            _layer.focusController.IgnoreEvent(e);
            // In a text field left and right move the cursor, and W, A, S and D are letters.
            if (Focused is TextField && (e.direction == NavigationMoveEvent.Direction.Left || e.direction == NavigationMoveEvent.Direction.Right || LetterPressed)) return;
            bool panelFirst = Top != null && !Top.TabLeavesLists;
            switch (e.direction)
            {
                case NavigationMoveEvent.Direction.Up when Top == null || !Top.OnRow(-1): Move(-1); break;
                case NavigationMoveEvent.Direction.Down when Top == null || !Top.OnRow(1): Move(1); break;
                case NavigationMoveEvent.Direction.Previous: Move(-1, panelFirst); break;
                case NavigationMoveEvent.Direction.Next: Move(1, panelFirst); break;
                case NavigationMoveEvent.Direction.Left: Sideways(-1); break;
                case NavigationMoveEvent.Direction.Right: Sideways(1); break;
            }
        }

        private static bool LetterPressed => Keyboard.current is Keyboard keys && (keys.wKey.isPressed || keys.aKey.isPressed || keys.sKey.isPressed || keys.dKey.isPressed);

        private void Sideways(int direction)
        {
            if (Focused is IAdjustable control) control.Adjust(direction);
            else if (Top == null || !Top.OnSide(direction)) Move(direction);
        }

        private void Move(int direction, bool panelFirst = true)
        {
            if (Top == null || panelFirst && Top.OnMove(direction)) return;
            List<VisualElement> controls = Top.Query(className: "gz-control").Where(c => c.enabledInHierarchy).ToList();
            if (controls.Count == 0) return;
            int index = controls.IndexOf(Focused as VisualElement);
            index = index < 0 ? 0 : (index + direction + controls.Count) % controls.Count;
            controls[index].Focus();
            UiSoundEvent.Send(controls[index], UiSound.Hover);
        }
    }
}
