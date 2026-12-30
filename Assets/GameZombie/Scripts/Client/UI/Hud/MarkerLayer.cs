using GameZombie.Host;
using GameZombie.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace GameZombie.Client
{
    /// <summary>H13: signs that belong to a place in the world, pinned to the edge of a safe area when out of view.</summary>
    internal sealed partial class MarkerLayer : VisualElement
    {
        // The safe area around the centre of a 1080-high screen. 520 keeps a marker and its label off the team panel.
        private const float HalfWidth = 520f, Up = 270f, Down = 150f;
        private const float QuietRadius = 180f, ApartX = 130f, ApartY = 88f, BetweenNames = 8f, NameAngle = 4f, NameRange = 25f;
        // Someone lying at the player's feet needs no sign, and the prompt to help stands in the same place.
        private const int AtHandMetres = 2;

        private sealed class Marker : VisualElement
        {
            private readonly GzIcon _icon, _arrow;
            private readonly Label _text;
            private Color _border, _ringColor;
            private float _ring = -1f, _width = Thin;
            private readonly float _size;
            private (int, int) _shown = (-1, -1);

            public const float Thin = 2f, Thick = 4f;

            public Marker(float size, float iconSize = 32f)
            {
                _size = size;
                pickingMode = PickingMode.Ignore;
                UiKit.At(this, 0f, 0f, width: size, height: size);
                generateVisualContent += Draw;
                _icon = UiKit.At(new GzIcon(Icon.None, iconSize), (size - iconSize) * 0.5f, (size - iconSize) * 0.5f);
                Add(_icon);
                _arrow = UiKit.At(new GzIcon(Icon.Arrow, 20f), 0f, 0f);
                Add(_arrow);
                VisualElement row = UiKit.At(UiKit.Block(this), width: 400f, top: size + 2f);
                row.style.left = (size - 400f) * 0.5f;
                row.style.alignItems = Align.Center;
                _text = UiKit.Text(row, "t-small is-plated");
            }

            public void Set(Icon icon, Color color, Color border, float ring, int id, int metres)
            {
                if (UiKit.Changed(ref _shown, (id, metres))) Say(id < 0 ? UiText.Distance(metres) : UiText.DownedMarker(id, metres));
                Look(icon, color, border, ring, Thin);
            }

            /// <param name="ring">0 to 1 draws that part of the ring; below zero all of it.</param>
            public void Look(Icon icon, Color color, Color border, float ring, float width, bool crossed = false)
            {
                _icon.Set(icon, color, crossed: crossed);
                if (_border == border && Mathf.Abs(_ring - ring) < 0.004f && _width == width) return;
                _border = _ringColor = border;
                _ring = ring;
                _width = width;
                MarkDirtyRepaint();
            }

            public void Say(string text) => _text.text = text;

            /// <summary>Without its words it covers less of what it stands over.</summary>
            public void Hush(bool quiet) => UiKit.Show(_text, !quiet);

            /// <summary>Of the words as they were drawn last. Zero in the first frame.</summary>
            public float Width => _text.layout.width > 0f ? _text.layout.width : 0f;

            /// <summary>For something that ends soon.</summary>
            public void Count(Icon icon, Color color, Color border, float ring, int seconds, int metres)
            {
                if (UiKit.Changed(ref _shown, (-2 - seconds, metres))) Say(UiText.TimeAndDistance(seconds, metres));
                Look(icon, color, border, ring, Thick);
            }

            public void Place(Vector2 position, bool pinned, float angle, float opacity)
            {
                style.translate = new Translate(position.x - _size * 0.5f, position.y - _size * 0.5f);
                style.opacity = opacity;
                UiKit.Show(_arrow, pinned);
                if (!pinned) return;
                float radians = angle * Mathf.Deg2Rad;
                // Pointing down it has to clear the label.
                float reach = _size * 0.5f + 14f + 30f * Mathf.Max(0f, -Mathf.Cos(radians));
                _arrow.style.left = _size * 0.5f - 10f + Mathf.Sin(radians) * reach;
                _arrow.style.top = _size * 0.5f - 10f - Mathf.Cos(radians) * reach;
                _arrow.Set(Icon.Arrow, Palette.Text, angle: angle);
            }

            private void Draw(MeshGenerationContext context)
            {
                Painter2D p = context.painter2D;
                var center = new Vector2(_size * 0.5f, _size * 0.5f);
                p.fillColor = Palette.Scrim;
                p.BeginPath();
                p.Arc(center, _size * 0.5f, 0f, 360f);
                p.ClosePath();
                p.Fill();
                p.lineWidth = _ring >= 0f ? Thick : _width;
                p.strokeColor = _ringColor;
                p.BeginPath();
                p.Arc(center, _size * 0.5f - 2f, -90f, -90f + 360f * (_ring >= 0f ? Mathf.Max(0.001f, _ring) : 1f));
                p.Stroke();
            }
        }

        private readonly Marker _goal = new Marker(44f);
        private readonly Marker[] _downed = new Marker[6];
        private readonly Label[] _names = new Label[6];
        private readonly (Vector2 At, float Width)[] _taken = new (Vector2, float)[24];
        private int _takenCount;

        public MarkerLayer()
        {
            this.StretchToParentSize();
            pickingMode = PickingMode.Ignore;
            Add(_speaker);
            UiKit.Show(_speaker, false);
            Add(_goal);
            for (int i = 0; i < _names.Length; i++)
            {
                VisualElement box = UiKit.At(UiKit.Block(this), 0f, 0f, width: 200f);
                box.style.alignItems = Align.Center;
                _names[i] = UiKit.Text(box, "t-small is-plated");
                UiKit.Show(box, false);
            }
            for (int i = 0; i < _downed.Length; i++)
            {
                Add(_downed[i] = new Marker(52f));
                UiKit.Show(_downed[i], false);
            }
            CreateRogue();
            CreateMarks();
            CreateGuns();
            CreateTeam();
            CreateKaraoke();
        }

        public void Refresh(HudContext hud, Goal goal, TeamPanel team)
        {
            if (float.IsNaN(layout.width)) return;
            _takenCount = 0;
            float quiet = hud.Watched.AdsProgress > 0.5f ? 0f : 0.35f;
            for (int id = 0; id < hud.View.SurvivorCount; id++)
            {
                ref readonly SurvivorState mate = ref hud.View.Survivor(id);
                bool downed = id != hud.WatchedId && mate.Life == LifeState.Downed;
                UiKit.Show(_downed[id], downed);
                if (downed)
                {
                    bool reviving = mate.ReviverId >= 0;
                    Color color = reviving ? Palette.Action : Palette.Danger;
                    float ring = reviving ? hud.View.Survivor(mate.ReviverId).ActionProgress : team.BleedoutShare(mate);
                    int metres = hud.Metres(mate.Position);
                    _downed[id].Set(reviving ? Icon.Reviving : Icon.Downed, color, color, ring, id, metres);
                    Put(_downed[id], hud, mate.Position + Vector3.up, quiet, atHand: metres <= AtHandMetres);
                }
                RefreshName(hud, mate, id);
            }
            bool wanted = ObjectiveTracker.Target(hud.View, goal, out Vector3 target, out Icon icon, hud.GoalCircle);
            // Nobody who sees the boss needs a sign over him, and it would stand in front of his speakers.
            if (goal == Goal.BossShoot) wanted = !hud.InView(target);
            UiKit.Show(_goal, wanted);
            if (wanted && ObjectiveTracker.IsFight(goal)) PointToFight(hud, goal, icon, target, quiet);
            else if (wanted)
            {
                Color border = icon == Icon.Bus ? Palette.Action : Palette.Text;
                _goal.Set(icon, border, border, -1f, -1, hud.Metres(target));
                Put(_goal, hud, target, quiet);
            }
            RefreshRogue(hud, quiet);
            RefreshMarks(hud);
            RefreshGuns(hud);
            RefreshTeam(hud, quiet);
            RefreshKaraoke(hud, quiet);
            RefreshSpeaker(hud);
        }

        /// <param name="lift">How far above the place it stands, in panel units.</param>
        /// <param name="stays">While it is in view it belongs to one place only and makes no room for others.</param>
        /// <returns>True when it is near the crosshair.</returns>
        private bool Put(Marker marker, HudContext hud, Vector3 world, float quietOpacity, bool atHand = false, float lift = 0f, bool stays = false)
        {
            Vector2 center = layout.size * 0.5f;
            Vector2 offset = Project(hud.Camera, world, out bool behind) - center;
            // Behind the camera the projection is mirrored. Down means back, also for what stands higher than the eye.
            if (behind) offset = new Vector2(-offset.x, Mathf.Abs(offset.y));
            else offset.y -= lift;
            float half = Mathf.Min(HalfWidth, center.x - 80f);
            bool outside = behind || Mathf.Abs(offset.x) > half || offset.y < -Up || offset.y > Down;
            if (outside)
            {
                if (offset.sqrMagnitude < 1f) offset = Vector2.up;
                float limit = offset.y < 0f ? Up : Down;
                float scale = Mathf.Max(Mathf.Abs(offset.x) / half, Mathf.Abs(offset.y) / limit);
                offset /= Mathf.Max(0.0001f, scale);
            }
            Vector2 position = center + offset;
            if (atHand && !outside)
            {
                marker.Place(position, false, 0f, 0f);
                return true;
            }
            bool near = !outside && offset.sqrMagnitude < QuietRadius * QuietRadius;
            if (stays && !outside)
            {
                marker.Place(position, false, 0f, near ? quietOpacity : 1f);
                return near;
            }
            // One that is in the way of another moves on, never across the crosshair. A long name takes more room, and the row
            // that is full goes on in a second one, further out.
            bool sideways = outside && Mathf.Abs(offset.x) < half - 1f;
            float width = marker.Width, stepY = offset.y < 0f ? -ApartY : ApartY;
            for (int i = 0; i < _takenCount; i++)
            {
                (Vector2 other, float otherWidth) = _taken[i];
                float apart = Mathf.Max(ApartX, (width + otherWidth) * 0.5f + BetweenNames);
                if (Mathf.Abs(other.x - position.x) >= apart - 0.5f || Mathf.Abs(other.y - position.y) >= ApartY - 0.5f) continue;
                if (sideways) position.x = other.x + (offset.x < 0f ? -apart : apart);
                else position.y = other.y + stepY;
                if (sideways && Mathf.Abs(position.x - center.x) > half + 0.5f) position = new Vector2(center.x + offset.x, position.y + stepY);
                i = -1;
            }
            if (_takenCount < _taken.Length) _taken[_takenCount++] = (position, width);
            marker.Place(position, outside, Mathf.Atan2(offset.x, -offset.y) * Mathf.Rad2Deg, near ? quietOpacity : 1f);
            return near;
        }

        private void RefreshName(HudContext hud, in SurvivorState mate, int id)
        {
            VisualElement box = _names[id].parent;
            Vector3 chest = mate.Position + Vector3.up * 1.4f, eye = hud.Camera.transform.position;
            bool visible = id != hud.WatchedId && mate.Life == LifeState.Healthy && (chest - eye).sqrMagnitude < NameRange * NameRange &&
                           Vector3.Angle(hud.Camera.transform.forward, chest - eye) < NameAngle &&
                           !Physics.Linecast(eye, chest, GameLayers.WorldMask);
            UiKit.Show(box, visible);
            if (!visible) return;
            string name = UiText.Name(id);
            if (_names[id].text != name) _names[id].text = name;
            Vector2 at = Project(hud.Camera, mate.Position + Vector3.up * 1.95f, out _);
            box.style.translate = new Translate(at.x - 100f, at.y - 30f);
        }

        /// <summary>In panel units. The camera may be narrower than the window, which then shows bars.</summary>
        private Vector2 Project(Camera camera, Vector3 world, out bool behind)
        {
            Vector3 view = camera.WorldToViewportPoint(world);
            behind = view.z <= 0f;
            Rect rect = camera.rect;
            float x = rect.x + view.x * rect.width, y = rect.y + view.y * rect.height;
            // This layer may be narrower than the screen as well, but both are centred.
            float screenWidth = layout.height * Screen.width / Mathf.Max(1, Screen.height);
            return new Vector2((x - 0.5f) * screenWidth + layout.width * 0.5f, (1f - y) * layout.height);
        }
    }
}
