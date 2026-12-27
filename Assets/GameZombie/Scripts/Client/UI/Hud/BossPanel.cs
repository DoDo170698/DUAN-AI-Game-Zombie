using GameZombie.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace GameZombie.Client
{
    /// <summary>
    /// H16: Bầu Sô. Whom he follows, his three speakers, and the three circles that can short them. Stands under the goal, where
    /// the clock of an ordinary rescue would be.
    /// </summary>
    internal sealed class BossPanel : VisualElement
    {
        private const float Top = 56f, Width = 700f, Height = 84f, LampSize = 40f, LampWidth = 71f, Side = 14f, NameWidth = 240f, NameHeight = 48f;
        /// <summary>Of a circle that has to cool down.</summary>
        private const float Dimmed = 0.45f;
        /// <summary>The packets have no room for more either.</summary>
        private const int MostCircles = 3;

        /// <summary>One of the three circles: a lamp, and beside it the seconds until it changes. The lamps keep their places.</summary>
        private sealed class Lamp : VisualElement
        {
            private const float Step = 1f / 90f, Line = 4f;

            private readonly VisualElement _picture;
            private readonly Label _seconds;
            private CircleMode? _mode;
            private int _secondsShown = -1;
            private float _ring;
            private Color _color;

            public Lamp()
            {
                style.width = LampWidth;
                style.height = LampSize;
                style.justifyContent = Justify.Center;
                pickingMode = PickingMode.Ignore;
                generateVisualContent += Draw;
                _picture = UiKit.At(UiKit.Block(this, "gz-lamp"), 5f, 5f, width: LampSize - 10f, height: LampSize - 10f);
                _seconds = UiKit.Text(this, "t-label");
                // Two digits of the larger letters of a small window need 27.
                _seconds.style.marginLeft = LampSize + 2f;
            }

            public void Set(in CircleState circle, BossConfig config, bool hinted, float pulse)
            {
                bool cools = circle.Mode == CircleMode.Cooling, lit = circle.Mode == CircleMode.Powered;
                if (_mode != circle.Mode)
                {
                    _mode = circle.Mode;
                    _picture.EnableInClassList("is-lit", lit);
                    _picture.EnableInClassList("is-burnt", circle.Mode == CircleMode.Burnt);
                    _seconds.EnableInClassList("is-second", cools);
                    UiKit.Show(_seconds, cools || lit);
                }
                _picture.style.opacity = cools ? Dimmed : hinted ? pulse : 1f;
                int seconds = cools || lit ? Mathf.CeilToInt(circle.Left) : 0;
                if (UiKit.Changed(ref _secondsShown, seconds)) _seconds.text = seconds.ToString();
                // No ring while it cools: with one fuse for all of them the others wait longer than their own cooldown.
                float ring = lit ? BossGround.LeftOf(circle, config) : hinted ? 1f : 0f;
                Color color = lit ? Palette.Action : Palette.Fade(Palette.Warn, pulse);
                if (Mathf.Abs(ring - _ring) < Step && color == _color) return;
                _ring = ring;
                _color = color;
                MarkDirtyRepaint();
            }

            private void Draw(MeshGenerationContext context)
            {
                if (_ring <= 0f) return;
                Painter2D p = context.painter2D;
                p.strokeColor = _color;
                p.lineWidth = Line;
                p.BeginPath();
                p.Arc(new Vector2(LampSize * 0.5f, LampSize * 0.5f), LampSize * 0.5f - Line * 0.5f, -90f, -90f + 360f * _ring);
                p.Stroke();
            }
        }

        /// <summary>Broken ones are gone from the right. The one whose turn it is can only lose health while it is open.</summary>
        private sealed class Speakers : VisualElement
        {
            private const float Gap = 6f, Hatch = 9f;
            private int _stage;
            private float _health;
            private bool _open;

            public Speakers()
            {
                pickingMode = PickingMode.Ignore;
                style.overflow = Overflow.Hidden;
                generateVisualContent += Draw;
            }

            public void Set(int stage, float health, bool open)
            {
                if (stage == _stage && open == _open && Mathf.Abs(health - _health) < 0.002f) return;
                (_stage, _health, _open) = (stage, health, open);
                MarkDirtyRepaint();
            }

            private void Draw(MeshGenerationContext context)
            {
                Painter2D p = context.painter2D;
                float width = (contentRect.width - Gap * (BossConfig.Stages - 1)) / BossConfig.Stages, height = contentRect.height;
                for (int i = 0; i < BossConfig.Stages; i++)
                {
                    int stage = BossConfig.Stages - i;
                    float left = i * (width + Gap), share = stage < _stage ? 0f : stage == _stage ? _health : 1f;
                    bool now = stage == _stage;
                    Fill(p, left, width, height, Palette.Fade(Palette.Line, 0.35f));
                    if (share > 0f) Fill(p, left, width * share, height, now && _open ? Palette.Warn : now ? Palette.Text2 : Palette.Fade(Palette.Text2, 0.45f));
                    if (now && !_open) Stripes(p, left, width * share, height);
                }
            }

            private static void Fill(Painter2D p, float left, float width, float height, Color color)
            {
                p.fillColor = color;
                p.BeginPath();
                p.MoveTo(new Vector2(left, 0f));
                p.LineTo(new Vector2(left + width, 0f));
                p.LineTo(new Vector2(left + width, height));
                p.LineTo(new Vector2(left, height));
                p.ClosePath();
                p.Fill();
            }

            /// <summary>The grille in front of a speaker nobody can hurt now.</summary>
            private static void Stripes(Painter2D p, float left, float width, float height)
            {
                p.strokeColor = Palette.Fade(Palette.Ink, 0.55f);
                p.lineWidth = 3f;
                for (float x = left + Hatch * 0.5f; x < left + width - height; x += Hatch)
                {
                    p.BeginPath();
                    p.MoveTo(new Vector2(x, height));
                    p.LineTo(new Vector2(x + height, 0f));
                    p.Stroke();
                }
            }
        }

        private readonly Label _follows;
        private readonly GzIcon _arrow;
        private readonly Lamp[] _lamps = new Lamp[MostCircles];
        private readonly Speakers _speakers;
        private readonly GzBar _open;
        private int _followsShown = int.MinValue;

        public BossPanel()
        {
            UiKit.At(this, 0f, Top, 0f);
            pickingMode = PickingMode.Ignore;
            style.alignItems = Align.Center;
            VisualElement box = UiKit.Block(this, "gz-panel is-solid");
            box.style.width = Width;
            box.style.height = Height;
            UiKit.At(UiKit.Block(box, "gz-boss-name"), (Width - NameWidth) * 0.5f, 2f, width: NameWidth, height: NameHeight);

            VisualElement ears = UiKit.At(UiKit.Block(box, "gz-row"), Side, 6f, height: LampSize, width: (Width - NameWidth) * 0.5f - Side);
            var loud = new GzIcon(Icon.Loud, 24f);
            loud.style.marginRight = 8f;
            ears.Add(loud);
            _follows = UiKit.Text(ears, "t-small is-bold gz-name");
            _arrow = new GzIcon(Icon.Arrow, 22f);
            _arrow.style.marginLeft = 6f;
            ears.Add(_arrow);

            VisualElement lamps = UiKit.At(UiKit.Block(box, "gz-row"), Width - Side - LampWidth * MostCircles, 7f, height: LampSize);
            for (int i = 0; i < _lamps.Length; i++) lamps.Add(_lamps[i] = new Lamp());
            box.Add(_speakers = UiKit.At(new Speakers(), Side, 54f, Side, height: 16f));
            box.Add(_open = UiKit.At(new GzBar(6f), Side, 73f, Side));
            UiKit.Show(this, false);
        }

        public void Refresh(HudContext hud)
        {
            ref readonly BossState boss = ref hud.View.Boss.State;
            bool there = hud.View.Match.Phase == MatchPhase.Holdout && boss.Act != BossAct.None && boss.Act != BossAct.Dying;
            UiKit.Show(this, there);
            if (!there) return;
            BossConfig config = hud.View.Config.Boss;
            int stage = Mathf.Clamp(boss.Stage, 1, BossConfig.Stages);
            bool open = boss.Act == BossAct.Shorted;
            _speakers.Set(stage, (float)boss.SpeakerHealth / config.speakerHealth[stage - 1], open);
            UiKit.Show(_open, open);
            if (open) _open.Set(boss.ActLeft / config.shortedSeconds, Palette.Text);

            bool you = boss.LouderId == hud.WatchedId;
            if (UiKit.Changed(ref _followsShown, boss.LouderId * 2 + (you ? 1 : 0)))
            {
                _follows.text = UiText.Follows(boss.LouderId, hud.WatchedId);
                _follows.EnableInClassList("is-warn", you);
            }
            Vector3 him = hud.View.Zombies.Get(boss.Slot).Position + Vector3.up * 1.5f;
            bool inView = hud.InView(him);
            UiKit.Show(_arrow, !inView);
            if (!inView) _arrow.Set(Icon.Arrow, Palette.Text, angle: hud.Bearing(him));

            for (int i = 0; i < _lamps.Length; i++)
            {
                bool known = i < hud.View.Boss.CircleCount;
                UiKit.Show(_lamps[i], known);
                if (!known) continue;
                ref readonly CircleState circle = ref hud.View.Boss.Circle(i);
                _lamps[i].Set(circle, config, boss.HintCircle == i && circle.Mode == CircleMode.Ready, hud.Pulse);
            }
        }
    }
}
