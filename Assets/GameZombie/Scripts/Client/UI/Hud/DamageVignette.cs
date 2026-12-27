using GameZombie.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace GameZombie.Client
{
    /// <summary>The red edge of the screen: a short one for every hit, a beating one while health is low.</summary>
    internal sealed class DamageVignette : VisualElement
    {
        private static readonly Color Red = new Color(0.85f, 0.05f, 0.03f);

        private readonly GameFeelConfig _feel;
        private float _hitLeft, _beat, _strength;

        public DamageVignette(GameFeelConfig feel)
        {
            _feel = feel;
            this.StretchToParentSize();
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
        }

        public void Hurt() => _hitLeft = _feel.damageVignetteSeconds;

        /// <param name="still">Weaker and without the beat ("Giảm chớp sáng").</param>
        public void Refresh(in SurvivorState self, bool still, float dt)
        {
            _hitLeft -= dt;
            float strength = Mathf.Clamp01(_hitLeft / _feel.damageVignetteSeconds) * 0.55f;
            if (self.Life == LifeState.Healthy && self.Health < _feel.lowHealthThreshold)
            {
                _beat = Mathf.Repeat(_beat + dt / _feel.heartbeatInterval, 1f);
                strength = Mathf.Max(strength, 0.2f + 0.25f * (still ? 1f : Mathf.Exp(-5f * _beat)));
            }
            if (self.Life == LifeState.Dead) strength = 0f;
            if (still) strength *= _feel.reducedFlashScale;
            if (Mathf.Abs(strength - _strength) < 0.004f) return;
            _strength = strength;
            MarkDirtyRepaint();
        }

        private void Draw(MeshGenerationContext context)
        {
            if (_strength <= 0.01f) return;
            Rect outer = contentRect;
            var inset = new Vector2(outer.width * 0.24f, outer.height * 0.28f);
            Color edge = new Color(Red.r, Red.g, Red.b, _strength), clear = new Color(Red.r, Red.g, Red.b, 0f);
            MeshWriteData mesh = context.Allocate(8, 24);
            for (int ring = 0; ring < 2; ring++)
            for (int i = 0; i < 4; i++)
            {
                bool right = i == 1 || i == 2, bottom = i >= 2;
                float x = right ? outer.xMax - inset.x * ring : outer.xMin + inset.x * ring;
                float y = bottom ? outer.yMax - inset.y * ring : outer.yMin + inset.y * ring;
                mesh.SetNextVertex(new Vertex { position = new Vector3(x, y, Vertex.nearZ), tint = ring == 0 ? edge : clear });
            }
            for (int i = 0; i < 4; i++)
            {
                int next = (i + 1) % 4;
                mesh.SetNextIndex((ushort)i);
                mesh.SetNextIndex((ushort)next);
                mesh.SetNextIndex((ushort)(next + 4));
                mesh.SetNextIndex((ushort)i);
                mesh.SetNextIndex((ushort)(next + 4));
                mesh.SetNextIndex((ushort)(i + 4));
            }
        }
    }
}
