using UnityEngine;
using UnityEngine.UIElements;

namespace GameZombie.Client
{
    /// <summary>The face of a survivor, or of whoever else speaks, as a square. Takes no room as long as there is no picture of him.</summary>
    internal sealed class Portrait : VisualElement
    {
        private int _shown = -1;

        /// <summary>By <see cref="Speaker"/>, so the survivors are there by their ids. Set once by the shell; pictures may be missing.</summary>
        public static Texture2D[] Pictures { get; set; }
        /// <summary>There is a picture, and it takes its room.</summary>
        public bool IsUp { get; private set; }

        public Portrait(float size)
        {
            pickingMode = PickingMode.Ignore;
            style.width = style.height = size;
            style.flexShrink = 0f;
            style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);
            UiKit.Show(this, false);
        }

        /// <param name="id">-1 for nobody.</param>
        public void Set(int id)
        {
            if (!UiKit.Changed(ref _shown, id)) return;
            Texture2D picture = id >= 0 && Pictures != null && id < Pictures.Length ? Pictures[id] : null;
            style.backgroundImage = picture;
            // The pictures look to the left, but the words about him stand on his other side. The radio has numbers on it.
            style.scale = new Scale(new Vector3(id == (int)Speaker.Radio ? 1f : -1f, 1f, 1f));
            UiKit.Show(this, IsUp = picture != null);
        }
    }
}
