using GameZombie.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace GameZombie.Client
{
    /// <summary>H12: crosshair, hit marker and where the last hits came from. Durations are in GameFeelConfig.</summary>
    internal sealed class CombatOverlay : VisualElement
    {
        private struct Arc { public Vector3 Source; public float Left; }
        /// <summary>Flesh gives a cross, a helmet a hollow arc, a speaker a cross in a box.</summary>
        private enum Mark { Cross, Helmet, Box }

        private const float WordSeconds = 1f, ScopeAim = 0.9f;

        private readonly GameFeelConfig _feel;
        private readonly HudConfig _hud;
        private readonly Arc[] _arcs;
        private int _nextArc;
        private float _markerLeft, _aim, _gap, _yaw;
        private bool _markerKill, _markerHead, _crosshair, _helmetTold, _shieldTold, _closedTold, _scoped;
        private Mark _mark;
        private readonly Label _word;
        private float _wordLeft;

        public CombatOverlay(GameFeelConfig feel, HudConfig hud)
        {
            _feel = feel;
            _hud = hud;
            _arcs = new Arc[hud.damageArcMax];
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
            VisualElement row = UiKit.At(UiKit.Block(this), left: 0f, right: 0f);
            row.style.top = Length.Percent(50f);
            row.style.marginTop = 40f;
            row.style.alignItems = Align.Center;
            _word = UiKit.Text(row, "t-body is-bold is-plated", UiText.HelmetStops);
            UiKit.Show(_word, false);
        }

        public void MarkHit(bool killed, bool head) => Show(Mark.Cross, killed, head);

        /// <summary>The shot hit what a special zombie carries, not the zombie.</summary>
        /// <param name="shielded">It was the speaker of the boss, and nothing shorts it now.</param>
        /// <param name="closed">It is shorted, but this is not the speaker that is open.</param>
        public void MarkPart(SpecialKind kind, bool shielded = false, bool closed = false)
        {
            Show(kind == SpecialKind.Helmet || shielded || closed ? Mark.Helmet : Mark.Box, false, false);
            if (kind == SpecialKind.Helmet && !_helmetTold) Say(UiText.HelmetStops, ref _helmetTold);
            else if (shielded && !_shieldTold) Say(UiText.ShortFirst, ref _shieldTold);
            // Every time: there are only seconds to find the right one.
            else if (closed) Say(UiText.SpeakerClosed, ref _closedTold);
        }

        private void Say(string word, ref bool told)
        {
            told = true;
            _word.text = word;
            _wordLeft = WordSeconds;
        }

        private void Show(Mark mark, bool killed, bool head)
        {
            float seconds = killed ? _feel.killMarkerSeconds : _feel.hitMarkerSeconds;
            // The other pellets of the shot must not turn a kill back into a plain hit.
            if (!killed && _markerLeft > _feel.hitMarkerSeconds) return;
            _markerLeft = seconds;
            _mark = mark;
            _markerKill = killed;
            _markerHead = head;
        }

        public void MarkDamage(Vector3 towardAttacker)
        {
            _arcs[_nextArc] = new Arc { Source = towardAttacker, Left = _feel.damageArcSeconds };
            _nextArc = (_nextArc + 1) % _arcs.Length;
        }

        /// <param name="scope">The gun in the hands has a scope.</param>
        public void Refresh(in SurvivorState self, bool own, bool scope, float cameraYaw, float fieldOfView, float dt)
        {
            _scoped = scope && self.Life == LifeState.Healthy && self.AdsProgress > ScopeAim && !self.Reloading;
            _yaw = cameraYaw;
            _markerLeft -= dt;
            _wordLeft -= dt;
            UiKit.Show(_word, own && _wordLeft > 0f);
            for (int i = 0; i < _arcs.Length; i++) _arcs[i].Left -= dt;
            _aim = self.AdsProgress;
            _crosshair = own && self.Life != LifeState.Dead && self.Action == HoldAction.None;
            // The gap shows the real cone of fire at the current field of view.
            float halfHeight = float.IsNaN(layout.height) ? 540f : layout.height * 0.5f;
            _gap = Mathf.Tan(self.SpreadDeg * Mathf.Deg2Rad) / Mathf.Tan(fieldOfView * 0.5f * Mathf.Deg2Rad) * halfHeight;
            MarkDirtyRepaint();
        }

        private void Draw(MeshGenerationContext context)
        {
            Painter2D painter = context.painter2D;
            Vector2 center = contentRect.center;
            painter.lineCap = LineCap.Butt;
            if (_scoped) DrawScope(painter, contentRect, center);
            else if (_crosshair) DrawCrosshair(painter, center);
            if (_markerLeft > 0f) DrawMarker(painter, center);
            foreach (Arc arc in _arcs)
                if (arc.Left > 0f) DrawArc(painter, center, arc);
        }

        /// <summary>The picture in a scope: black around it, a soft rim, thin wires with dots, and a red point where the shot goes.</summary>
        private static void DrawScope(Painter2D painter, Rect all, Vector2 center)
        {
            float radius = all.height * 0.47f;
            painter.fillColor = Color.black;
            painter.BeginPath();
            painter.MoveTo(new Vector2(all.xMin, all.yMin));
            painter.LineTo(new Vector2(all.xMax, all.yMin));
            painter.LineTo(new Vector2(all.xMax, all.yMax));
            painter.LineTo(new Vector2(all.xMin, all.yMax));
            painter.ClosePath();
            painter.MoveTo(center + new Vector2(radius, 0f));
            painter.Arc(center, radius, 0f, 360f);
            painter.ClosePath();
            painter.Fill(FillRule.OddEven);
            const int rings = 9;
            float each = radius * 0.02f;
            for (int i = 0; i < rings; i++)
            {
                float share = 1f - i / (float)rings;
                painter.strokeColor = new Color(0f, 0f, 0f, 0.8f * share * share);
                painter.lineWidth = each + 1f;
                painter.BeginPath();
                painter.Arc(center, radius - each * (i + 0.5f), 0f, 360f);
                painter.Stroke();
            }
            painter.strokeColor = new Color(0f, 0f, 0f, 0.92f);
            for (int side = 0; side < 4; side++)
            {
                Vector2 way = On(side * 90f, 1f);
                painter.lineWidth = 1.6f;
                Line(painter, center + way * (radius * 0.02f), center + way * (radius * 0.5f));
                painter.lineWidth = 7f;
                // Nothing hangs from above.
                if (side != 3) Line(painter, center + way * (radius * 0.5f), center + way * radius);
                painter.fillColor = painter.strokeColor;
                for (int dot = 1; dot < 5 && side != 3; dot++)
                {
                    painter.BeginPath();
                    painter.Arc(center + way * (radius * 0.1f * dot), 3.2f, 0f, 360f);
                    painter.Fill();
                }
            }
            painter.fillColor = new Color(0.95f, 0.13f, 0.08f, 0.95f);
            painter.BeginPath();
            painter.Arc(center, 2.2f, 0f, 360f);
            painter.Fill();
        }

        private void DrawCrosshair(Painter2D painter, Vector2 center)
        {
            const float length = 9f;
            painter.fillColor = Palette.Text;
            painter.BeginPath();
            painter.Arc(center, 1.5f, 0f, 360f);
            painter.Fill();
            float alpha = 1f - _aim;
            if (alpha < 0.02f) return;
            float inner = _gap + 3f;
            for (int pass = 0; pass < 2; pass++)
            {
                painter.strokeColor = pass == 0 ? new Color(0f, 0f, 0f, 0.6f * alpha) : Palette.Fade(Palette.Text, alpha);
                painter.lineWidth = pass == 0 ? 4f : 2f;
                Line(painter, center + new Vector2(inner, 0f), center + new Vector2(inner + length, 0f));
                Line(painter, center - new Vector2(inner, 0f), center - new Vector2(inner + length, 0f));
                Line(painter, center + new Vector2(0f, inner), center + new Vector2(0f, inner + length));
                Line(painter, center - new Vector2(0f, inner), center - new Vector2(0f, inner + length));
            }
        }

        // Told apart by shape as well as by colour: a head hit has a dot, a kill has four extra strokes.
        private void DrawMarker(Painter2D painter, Vector2 center)
        {
            float scale = _markerHead ? _feel.headshotMarkerScale : 1f, inner = 7f * scale, outer = 17f * scale;
            Color color = _markerKill ? Palette.Danger : _markerHead ? Palette.Warn : _mark == Mark.Helmet ? Palette.Text2 : Palette.Text;
            for (int pass = 0; pass < 2; pass++)
            {
                painter.strokeColor = painter.fillColor = pass == 0 ? new Color(0f, 0f, 0f, 0.6f) : color;
                painter.lineWidth = pass == 0 ? 5f : 3f;
                if (_mark == Mark.Helmet)
                {
                    painter.BeginPath();
                    painter.Arc(center, 16f, 190f, 350f);
                    painter.Stroke();
                    continue;
                }
                if (_mark == Mark.Box) Square(painter, center, 20f);
                for (int i = 0; i < 4; i++)
                {
                    var diagonal = new Vector2((i & 1) == 0 ? 0.7f : -0.7f, (i & 2) == 0 ? 0.7f : -0.7f);
                    Line(painter, center + diagonal * inner, center + diagonal * outer);
                    if (!_markerKill) continue;
                    var straight = new Vector2(i == 0 ? 1f : i == 1 ? -1f : 0f, i == 2 ? 1f : i == 3 ? -1f : 0f);
                    Line(painter, center + straight * (outer + 2f), center + straight * (outer + 9f));
                }
                if (!_markerHead) continue;
                painter.BeginPath();
                painter.Arc(center, pass == 0 ? 3.5f : 2.5f, 0f, 360f);
                painter.Fill();
            }
        }

        private void DrawArc(Painter2D painter, Vector2 center, in Arc arc)
        {
            // Screen angles start on the right and grow clockwise; straight ahead is up.
            float angle = Mathf.Atan2(arc.Source.x, arc.Source.z) * Mathf.Rad2Deg - _yaw - 90f;
            float alpha = Mathf.Clamp01(arc.Left / _feel.damageArcSeconds), radius = _hud.damageArcRadius;
            for (int pass = 0; pass < 2; pass++)
            {
                float edge = pass == 0 ? 2f : 0f;
                painter.strokeColor = painter.fillColor = pass == 0 ? new Color(0f, 0f, 0f, alpha) : Palette.Fade(Palette.Danger, alpha);
                painter.lineWidth = 12f + edge * 2f;
                painter.BeginPath();
                painter.Arc(center, radius, angle - 25f - edge * 0.4f, angle + 25f + edge * 0.4f);
                painter.Stroke();
                painter.BeginPath();
                painter.MoveTo(center + On(angle, radius + 22f + edge * 1.6f));
                painter.LineTo(center + On(angle - 6f - edge * 0.5f, radius + 5f));
                painter.LineTo(center + On(angle + 6f + edge * 0.5f, radius + 5f));
                painter.ClosePath();
                painter.Fill();
            }
        }

        private static void Square(Painter2D painter, Vector2 center, float half)
        {
            painter.BeginPath();
            painter.MoveTo(center + new Vector2(-half, -half));
            painter.LineTo(center + new Vector2(half, -half));
            painter.LineTo(center + new Vector2(half, half));
            painter.LineTo(center + new Vector2(-half, half));
            painter.ClosePath();
            painter.Stroke();
        }

        private static Vector2 On(float degrees, float radius) =>
            new Vector2(Mathf.Cos(degrees * Mathf.Deg2Rad), Mathf.Sin(degrees * Mathf.Deg2Rad)) * radius;

        private static void Line(Painter2D painter, Vector2 from, Vector2 to)
        {
            painter.BeginPath();
            painter.MoveTo(from);
            painter.LineTo(to);
            painter.Stroke();
        }
    }
}
