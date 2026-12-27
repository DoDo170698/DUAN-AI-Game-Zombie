using GameZombie.Host;
using GameZombie.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace GameZombie.Client
{
    /// <summary>
    /// Four corners around the speaker of Bầu Sô that can be hurt now. From behind and from the side the three boxes look the
    /// same, and there are only a few seconds.
    /// </summary>
    internal sealed partial class MarkerLayer
    {
        private const float FrameSeconds = 0.22f, FrameFrom = 1.6f, HiddenOpacity = 0.55f;

        private sealed class Frame : VisualElement
        {
            private const float Least = 30f, Air = 7f, Margin = 18f;
            private Rect _around;
            private float _width;

            public Frame()
            {
                this.StretchToParentSize();
                pickingMode = PickingMode.Ignore;
                generateVisualContent += Draw;
            }

            public void Set(Rect around, bool aimed, float opacity)
            {
                style.opacity = opacity;
                Vector2 size = Vector2.Max(around.size + Vector2.one * (2f * Air), Vector2.one * Least);
                around = new Rect(around.center - size * 0.5f, size);
                // Close to him the box is larger than the screen; its corners stay on it.
                around = Rect.MinMaxRect(Mathf.Clamp(around.xMin, Margin, layout.width - Margin), Mathf.Clamp(around.yMin, Margin, layout.height - Margin),
                    Mathf.Clamp(around.xMax, Margin, layout.width - Margin), Mathf.Clamp(around.yMax, Margin, layout.height - Margin));
                float width = aimed ? 7f : 4f;
                if (around == _around && width == _width) return;
                (_around, _width) = (around, width);
                MarkDirtyRepaint();
            }

            private void Draw(MeshGenerationContext context)
            {
                Painter2D p = context.painter2D;
                p.lineCap = LineCap.Butt;
                p.lineJoin = LineJoin.Miter;
                float arm = Mathf.Clamp(Mathf.Min(_around.width, _around.height) * 0.28f, 9f, 60f);
                for (int pass = 0; pass < 2; pass++)
                {
                    p.strokeColor = pass == 0 ? new Color(0f, 0f, 0f, 0.7f) : Palette.Warn;
                    p.lineWidth = pass == 0 ? _width + 4f : _width;
                    // The dark line looks out at both ends as well.
                    float reach = pass == 0 ? arm + 2f : arm;
                    p.BeginPath();
                    for (int i = 0; i < 4; i++)
                    {
                        float x = (i & 1) == 0 ? _around.xMin : _around.xMax, y = (i & 2) == 0 ? _around.yMin : _around.yMax;
                        p.MoveTo(new Vector2(x + ((i & 1) == 0 ? reach : -reach), y));
                        p.LineTo(new Vector2(x, y));
                        p.LineTo(new Vector2(x, y + ((i & 2) == 0 ? reach : -reach)));
                    }
                    p.Stroke();
                }
            }
        }

        private readonly Frame _speaker = new Frame();
        private float _speakerFor;

        private void RefreshSpeaker(HudContext hud)
        {
            ref readonly BossState boss = ref hud.View.Boss.State;
            int open = BossLayout.BrokenIn(boss);
            Rect around = default;
            bool aimed = false, hidden = false;
            bool shown = boss.Act == BossAct.Shorted && open < BossLayout.Speakers && FindSpeaker(hud, open, out around, out aimed, out hidden);
            UiKit.Show(_speaker, shown);
            _speakerFor = boss.Act == BossAct.Shorted ? _speakerFor + hud.Dt : 0f;
            if (!shown) return;
            // It closes in on the box, which leads the eye there.
            Vector2 middle = around.center;
            around.size *= hud.Still ? 1f : Mathf.Lerp(FrameFrom, 1f, _speakerFor / FrameSeconds);
            around.center = middle;
            _speaker.Set(around, aimed, hidden && !aimed ? HiddenOpacity : 1f);
        }

        /// <param name="around">On the panel.</param>
        /// <param name="aimed">A shot from here would reach it before any other speaker.</param>
        /// <param name="hidden">Something of the level stands in front of its middle.</param>
        private bool FindSpeaker(HudContext hud, int open, out Rect around, out bool aimed, out bool hidden)
        {
            (around, aimed, hidden) = (default, false, false);
            ref readonly ZombieState him = ref hud.View.Zombies.Get(hud.View.Boss.State.Slot);
            if (him.Mode == ZombieMode.Inactive) return false;
            Quaternion turn = Quaternion.Euler(0f, him.Yaw, 0f);
            Vector3 cart = BossLayout.CartOf(him.Position, turn);
            Bounds box = BossLayout.BoxOf(open);
            Vector2 least = Vector2.positiveInfinity, most = Vector2.negativeInfinity;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = box.center + Vector3.Scale(box.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1));
                Vector2 at = Project(hud.Camera, cart + turn * corner, out bool behind);
                if (behind) return false;
                least = Vector2.Min(least, at);
                most = Vector2.Max(most, at);
            }
            if (most.x < 0f || most.y < 0f || least.x > layout.width || least.y > layout.height) return false;
            around = Rect.MinMaxRect(least.x, least.y, most.x, most.y);

            Transform eye = hud.Camera.transform;
            Quaternion back = Quaternion.Inverse(turn);
            aimed = BossLayout.FirstBox(new Ray(back * (eye.position - cart), back * eye.forward), open) == open;
            hidden = Physics.Linecast(eye.position, cart + turn * box.center, GameLayers.WorldMask);
            return true;
        }
    }
}
