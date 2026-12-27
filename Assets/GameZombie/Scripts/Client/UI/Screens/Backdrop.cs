using UnityEngine;
using UnityEngine.UIElements;

namespace GameZombie.Client
{
    /// <summary>A picture of the game behind a screen. It covers the panel at any shape, drifts slowly and is dark where text stands.</summary>
    internal sealed class Backdrop : VisualElement
    {
        /// <summary>How dark the whole picture is behind a screen that does not say otherwise.</summary>
        public const float Dimmed = 0.35f;
        private const float DriftSeconds = 48f, DriftScale = 0.06f;

        private readonly VisualElement _image, _shade;

        /// <param name="column">Dark on the left, where the menu column stands. Otherwise evenly dimmed.</param>
        /// <param name="still">No drift, for players who asked for less motion.</param>
        public Backdrop(Texture2D picture, bool column, bool still)
        {
            pickingMode = PickingMode.Ignore;
            style.overflow = Overflow.Hidden;
            this.StretchToParentSize();
            _image = new VisualElement { pickingMode = PickingMode.Ignore, usageHints = UsageHints.DynamicTransform };
            _image.StretchToParentSize();
            Picture = picture;
            _image.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);
            _image.style.backgroundPositionX = new BackgroundPosition(BackgroundPositionKeyword.Center);
            _image.style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Center);
            Add(_image);
            _shade = new VisualElement { pickingMode = PickingMode.Ignore };
            _shade.StretchToParentSize();
            if (column) _shade.generateVisualContent += DrawColumnShade;
            else Shade = Dimmed;
            Add(_shade);
            if (still) return;
            float start = Time.unscaledTime;
            _image.schedule.Execute(() =>
            {
                float drift = 0.5f - 0.5f * Mathf.Cos((Time.unscaledTime - start) * 2f * Mathf.PI / DriftSeconds);
                _image.style.scale = new Scale(Vector3.one * (1f + DriftScale * drift));
            }).Every(16);
        }

        public Texture2D Picture { set => _image.style.backgroundImage = value; }

        /// <summary>From 0, the picture as it is, to 1, nothing of it.</summary>
        public float Shade { set => _shade.style.backgroundColor = Palette.Fade(Palette.Ink, value); }

        private static void DrawColumnShade(MeshGenerationContext context)
        {
            Rect area = context.visualElement.contentRect;
            if (float.IsNaN(area.width) || area.width <= 0f) return;
            // Two strips: nearly solid behind the column, then fading out over the picture.
            float[] x = { 0f, area.width * 0.36f, area.width * 0.72f };
            float[] alpha = { 0.95f, 0.84f, 0.06f };
            MeshWriteData mesh = context.Allocate(6, 12);
            for (int i = 0; i < 3; i++)
            {
                Color32 tint = Palette.Fade(Palette.Ink, alpha[i]);
                mesh.SetNextVertex(new Vertex { position = new Vector3(x[i], 0f, Vertex.nearZ), tint = tint });
                mesh.SetNextVertex(new Vertex { position = new Vector3(x[i], area.height, Vertex.nearZ), tint = tint });
            }
            for (ushort i = 0; i < 4; i += 2)
            {
                mesh.SetNextIndex(i);
                mesh.SetNextIndex((ushort)(i + 2));
                mesh.SetNextIndex((ushort)(i + 3));
                mesh.SetNextIndex(i);
                mesh.SetNextIndex((ushort)(i + 3));
                mesh.SetNextIndex((ushort)(i + 1));
            }
        }
    }
}
