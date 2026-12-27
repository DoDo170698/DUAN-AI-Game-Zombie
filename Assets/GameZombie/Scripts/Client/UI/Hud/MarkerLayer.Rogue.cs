using GameZombie.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace GameZombie.Client
{
    /// <summary>What a mannequin marker says, and the one who watches or how many do.</summary>
    internal enum WatchKind { None, You, OnlyYou, Someone, Several, Nobody, Cracked }

    /// <summary>Who keeps an eye on a mannequin, calm enough to read: only "nobody" is told at once.</summary>
    internal struct WatchSign
    {
        private const float SteadySeconds = 0.2f;

        private WatchKind _nextKind;
        private int _nextNumber;
        private float _nextFor;

        public WatchKind Kind { get; private set; }
        /// <summary>The id of someone, or how many several are.</summary>
        public int Number { get; private set; }

        /// <param name="playerId">-1 while the player only watches a teammate play.</param>
        /// <returns>True when what is shown has changed.</returns>
        public bool Next(in SpecialState special, int playerId, float dt)
        {
            (WatchKind kind, int number) = Read(special, playerId);
            if (kind == Kind && number == Number)
            {
                _nextKind = WatchKind.None;
                return false;
            }
            if (kind != _nextKind || number != _nextNumber) (_nextKind, _nextNumber, _nextFor) = (kind, number, 0f);
            else _nextFor += dt;
            if (Kind != WatchKind.None && kind != WatchKind.Nobody && kind != WatchKind.Cracked && _nextFor < SteadySeconds) return false;
            (Kind, Number, _nextKind) = (kind, number, WatchKind.None);
            return true;
        }

        private static (WatchKind, int) Read(in SpecialState special, int playerId)
        {
            if (special.Phase == SpecialPhase.Cracked) return (WatchKind.Cracked, 0);
            int count = 0, last = 0;
            for (int id = 0; id < 8; id++)
            {
                if ((special.Watchers >> id & 1) == 0) continue;
                count++;
                last = id;
            }
            if (count == 0) return (WatchKind.Nobody, 0);
            if (playerId >= 0 && (special.Watchers >> playerId & 1) != 0) return (count == 1 ? WatchKind.OnlyYou : WatchKind.You, 0);
            return count == 1 ? (WatchKind.Someone, last) : (WatchKind.Several, count);
        }

        public string Text()
        {
            switch (Kind)
            {
                case WatchKind.You: return UiText.YouWatch;
                case WatchKind.OnlyYou: return UiText.OnlyYouWatch;
                case WatchKind.Someone: return UiText.Watches(Number);
                case WatchKind.Several: return UiText.WatchCount(Number);
                case WatchKind.Cracked: return UiText.ShellCracked;
                default: return UiText.NobodyWatches;
            }
        }
    }

    /// <summary>
    /// The places of the roguelite: cabinets that can be opened, mannequins and who watches them, and a helmet that flies off
    /// (roguelite-run/04-ui-spec.md sections 2.2 and 4).
    /// </summary>
    internal sealed partial class MarkerLayer
    {
        private const float EyeHeight = 2.2f, CabinetHeight = 0.5f, HelmetSeconds = 0.8f, HelmetRange = 25f, ScreenMargin = 30f;

        private sealed class Eye
        {
            public Marker Marker;
            public WatchSign Sign;
        }

        private readonly Marker[] _cabinets = new Marker[8];
        private readonly Eye[] _eyes = new Eye[8];
        private readonly VisualElement[] _helmets = new VisualElement[2];
        private readonly Vector3[] _helmetsAt = new Vector3[2];
        private readonly float[] _helmetsLeft = new float[2];
        private int _nextHelmet;

        private void CreateRogue()
        {
            for (int i = 0; i < _helmets.Length; i++)
            {
                VisualElement box = _helmets[i] = UiKit.At(UiKit.Block(this), 0f, 0f, width: 200f);
                box.style.alignItems = Align.Center;
                UiKit.Text(box, "t-body is-bold is-plated", UiText.HelmetOff);
                UiKit.Show(box, false);
            }
        }

        public void HelmetOff(Vector3 at)
        {
            _helmetsAt[_nextHelmet] = at;
            _helmetsLeft[_nextHelmet] = HelmetSeconds;
            _nextHelmet = (_nextHelmet + 1) % _helmets.Length;
        }

        private void RefreshRogue(HudContext hud, float quiet)
        {
            for (int i = 0; i < _cabinets.Length; i++)
            {
                bool wanted = CanBeOpened(hud.View, i);
                if (_cabinets[i] == null)
                {
                    if (!wanted) continue;
                    Add(_cabinets[i] = new Marker(44f));
                }
                UiKit.Show(_cabinets[i], wanted);
                if (!wanted) continue;
                Vector3 at = hud.View.Level.Cabinets[i].Position;
                int metres = hud.Metres(at);
                _cabinets[i].Set(Icon.Cabinet, Palette.Text, Palette.Action, -1f, -1, metres);
                Put(_cabinets[i], hud, at + Vector3.up * CabinetHeight, quiet, atHand: metres <= AtHandMetres);
            }
            ISpecialView specials = hud.View.Specials;
            for (int i = 0; i < _eyes.Length; i++)
            {
                bool wanted = i < specials.Capacity && IsWatched(hud, specials.Get(i));
                if (_eyes[i] == null)
                {
                    if (!wanted) continue;
                    _eyes[i] = new Eye { Marker = new Marker(44f) };
                    Add(_eyes[i].Marker);
                }
                UiKit.Show(_eyes[i].Marker, wanted);
                if (wanted) Refresh(_eyes[i], hud, specials.Get(i));
                else _eyes[i].Sign = default;
            }
            for (int i = 0; i < _helmets.Length; i++)
            {
                if (_helmetsLeft[i] > 0f) _helmetsLeft[i] -= hud.Dt;
                bool shown = _helmetsLeft[i] > 0f && (_helmetsAt[i] - hud.Camera.transform.position).sqrMagnitude < HelmetRange * HelmetRange;
                if (shown)
                {
                    Vector2 at = Project(hud.Camera, _helmetsAt[i], out bool behind);
                    shown = !behind;
                    _helmets[i].style.translate = new Translate(at.x - 100f, at.y - 44f);
                }
                UiKit.Show(_helmets[i], shown);
            }
        }

        /// <summary>The gate beside it is up and nobody has been there.</summary>
        internal static bool CanBeOpened(IMatchView view, int cabinet) =>
            cabinet < view.Level.Cabinets.Count && view.Config.Roguelite.enabled && (view.Cards.Team.OpenedCabinets & (1 << cabinet)) == 0 &&
            view.Gate(view.Level.Cabinets[cabinet].GateId).Mode == GateMode.Open;

        /// <summary>One that still plays dead gets no sign: that would give it away.</summary>
        private static bool IsWatched(HudContext hud, in SpecialState special)
        {
            if (special.Kind != SpecialKind.Mannequin || !special.Revealed || special.Phase == SpecialPhase.Dormant) return false;
            Vector3 offset = hud.View.Zombies.Get(special.Slot).Position - hud.Watched.Position;
            float range = hud.View.Config.Specials.stalkRange;
            return offset.x * offset.x + offset.z * offset.z <= range * range;
        }

        private void Refresh(Eye eye, HudContext hud, in SpecialState special)
        {
            if (eye.Sign.Next(special, hud.Spectating ? -1 : hud.PlayerId, hud.Dt)) eye.Marker.Say(eye.Sign.Text());
            Vector3 at = hud.View.Zombies.Get(special.Slot).Position + Vector3.up * EyeHeight;
            WatchKind kind = eye.Sign.Kind;
            if (kind == WatchKind.Nobody)
            {
                eye.Marker.Look(Icon.EyeShut, Palette.Text, Palette.Danger, -1f, Marker.Thick, crossed: true);
                Put(eye.Marker, hud, at, 1f);
                return;
            }
            if (kind == WatchKind.Cracked)
                eye.Marker.Look(Icon.Crack, Palette.Warn, Palette.Warn, special.PhaseLeft / hud.View.Config.Specials.crackedSeconds, Marker.Thick);
            else
                eye.Marker.Look(Icon.Eye, Palette.Text, Palette.Text, -1f, kind == WatchKind.You || kind == WatchKind.OnlyYou ? Marker.Thick : Marker.Thin);
            // Somebody has it in sight, so the sign only stands over its head and is never pinned to the edge.
            Vector2 position = Project(hud.Camera, at, out bool behind);
            bool visible = !behind && position.x > ScreenMargin && position.y > ScreenMargin && position.x < layout.width - ScreenMargin && position.y < layout.height - ScreenMargin;
            UiKit.Show(eye.Marker, visible);
            if (visible) eye.Marker.Place(position, false, 0f, 1f);
        }
    }
}
