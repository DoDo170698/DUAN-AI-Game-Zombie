using GameZombie.Net;
using UnityEngine;
using UnityEngine.UIElements;

namespace GameZombie.Client
{
    /// <summary>
    /// What friends need to get into this room, ready to be copied: its code, or where there is none the address of the host. A
    /// guest hears of the code a moment after he has come in, and the door of the host takes a while to open.
    /// </summary>
    internal sealed class InvitePart : VisualElement
    {
        private const float CopiedSeconds = 2f, Width = 510f;

        private readonly RoomSession _room;
        private readonly Label _title, _code, _address, _note;
        private readonly GzButton _copy;
        private string _shown = "";
        private bool _copied;

        public InvitePart(RoomSession room)
        {
            _room = room;
            pickingMode = PickingMode.Ignore;
            _title = UiKit.At(UiKit.Text(this, "t-label is-plated", UiText.RoomCodeTitle), left: 0f, top: 56f);
            _code = UiKit.At(UiKit.Text(this, "t-title is-plated"), left: 0f, top: 100f);
            _code.style.letterSpacing = 6f;
            _address = UiKit.At(UiKit.Text(this, "t-label is-plated"), left: 0f, top: 170f);
            _copy = UiKit.At(UiKit.Button(this, "", Copy), left: 0f, width: Width);
            _note = UiKit.At(UiKit.Text(this, "t-small is-second is-plated is-wrapped"), left: 0f, width: Width);
            Refresh();
        }

        private bool HasCode => _room.Code != null;

        /// <summary>Once a frame.</summary>
        public void Refresh()
        {
            string code = _room.Code, shown = code ?? _room.Address;
            if (shown != _shown)
            {
                _shown = shown;
                bool byCode = code != null;
                UiKit.Show(this, shown != null);
                // What is not there must not hold up the arrow keys.
                _copy.SetEnabled(shown != null);
                UiKit.Show(_title, byCode);
                UiKit.Show(_code, byCode);
                UiKit.Show(_address, !byCode);
                _code.text = byCode ? RoomCode.Show(code) : "";
                _address.text = _room.Address ?? "";
                _copy.style.top = byCode ? 170f : 214f;
                _note.style.top = byCode ? 240f : 275f;
                Name();
            }
            string note = _room.Door != null ? UiText.Door(_room.Door.State, _room.Address) : HasCode ? UiText.CodeToPassOn : _room.IsHost ? UiText.SameNetworkOnly : "";
            if (_note.text == note) return;
            _note.text = note;
            UiKit.Show(_note, note.Length > 0);
        }

        private void Name() => _copy.Title = _copied ? UiText.Copied : HasCode ? UiText.CopyCode : UiText.CopyAddress;

        private void Copy()
        {
            GUIUtility.systemCopyBuffer = HasCode ? RoomCode.Show(_room.Code) : _room.Address;
            _copied = true;
            Name();
            schedule.Execute(() =>
            {
                _copied = false;
                Name();
            }).ExecuteLater((long)(CopiedSeconds * 1000f));
        }
    }
}
