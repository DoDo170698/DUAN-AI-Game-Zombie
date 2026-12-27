using System;
using System.IO;
using UnityEngine;
using UnityEngine.UIElements;

namespace GameZombie.Client
{
    /// <summary>The picture of a run before anybody else sees it (roguelite-run/04-ui-spec.md section 7.5). It goes nowhere but into a folder of the game.</summary>
    internal sealed class PictureScreen : GzScreen
    {
        /// <summary>Until the panel of the picture has surely been drawn.</summary>
        private const long DrawMs = 120;

        private readonly TripSummary _trip;
        private readonly TripPainter _painter;
        private readonly GzButton _save, _open;
        private readonly Label _told;

        public PictureScreen(GameShell shell, TripSummary trip)
        {
            _trip = trip;
            _painter = new TripPainter(trip, shell.MenuBackdrop, shell.Panel);
            style.backgroundColor = Palette.Ink;
            VisualElement preview = UiKit.Block(UiKit.CentredRow(this, 72f), "gz-trip-preview");
            preview.style.backgroundImage = Background.FromRenderTexture(_painter.Texture);
            UiKit.Text(UiKit.CentredRow(this, 886f), "t-small is-second", UiText.PictureStays);

            VisualElement buttons = UiKit.CentredRow(this, 920f);
            buttons.style.flexDirection = FlexDirection.Row;
            buttons.style.justifyContent = Justify.Center;
            _save = Offer(buttons, UiText.SavePicture, Save, "is-primary");
            _open = Offer(buttons, UiText.OpenFolder, () => Application.OpenURL(new Uri(Folder).AbsoluteUri));
            Offer(buttons, UiText.Back, shell.Menu.CloseTop, sound: UiSound.Back).style.marginRight = 0f;
            FirstFocus = _save;
            _told = UiKit.Text(UiKit.CentredRow(this, 1000f), "t-small is-center is-wrapped");
            _told.style.maxWidth = Length.Percent(94f);
            Tell(failed: false);
            // Nothing to save before the first frame of the picture.
            _save.SetEnabled(false);
            schedule.Execute(() =>
            {
                _save.SetEnabled(true);
                if (shell.Menu.Top == this) _save.Focus();
            }).StartingIn(DrawMs);
        }

        /// <summary>With the settings beside the game, so nothing of the player ends up where he does not look for it.</summary>
        internal static string Folder => Path.Combine(Path.GetFullPath(SettingsStore.Folder), Application.isEditor ? "pictures" : "Anh");

        public override void OnClosing() => _painter.Dispose();

        private static GzButton Offer(VisualElement row, string text, Action clicked, string classes = "", UiSound sound = UiSound.Click)
        {
            GzButton button = UiKit.Button(row, text, clicked, classes, sound);
            button.style.width = 280f;
            button.style.marginRight = 24f;
            return button;
        }

        private void Save()
        {
            if (_trip.SavedAs != null) return;
            _save.Title = UiText.SavingPicture;
            _save.SetEnabled(false);
            schedule.Execute(() =>
            {
                bool saved = _trip.Save(Folder, _painter.ToPng());
                _save.SetEnabled(true);
                _save.Focus();
                Tell(failed: !saved);
                UiSoundEvent.Send(this, saved ? UiSound.Notice : UiSound.Reject);
            }).StartingIn(DrawMs);
        }

        private void Tell(bool failed)
        {
            bool saved = _trip.SavedAs != null;
            _save.Title = saved ? UiText.PictureSaved : UiText.SavePicture;
            _told.text = saved ? UiText.PictureSavedAs(_trip.SavedAs) : failed ? UiText.PictureFailed : "";
            _told.EnableInClassList("is-danger-text", failed);
            _open.SetEnabled(Directory.Exists(Folder));
        }
    }
}
