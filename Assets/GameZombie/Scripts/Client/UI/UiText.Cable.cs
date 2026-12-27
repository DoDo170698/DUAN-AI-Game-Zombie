namespace GameZombie.Client
{
    /// <summary>How to deal with the cable and the porter. The voices speak of him and of her (roguelite-run/06-loi-thoai.md), so English does too.</summary>
    internal static partial class UiText
    {
        private static string HintCable => T("Câu Điện: hắn nạp điện thì tản ra hoặc bấm ", "Live Wire: if he charges, spread out or press ") + KeyInText(KeyAction.Shove) +
                                           T(" đẩy. Hạ xong đừng lại gần.", " to shove. He bursts on death.");
        private static string HintPorter => T("Gánh: bắn vỡ cả hai thúng trước rồi mới bắn thân. Thấy gồng lên thì lùi lại.",
            "Shoulder Pole: break both baskets, then the body. Back off when she braces.");
    }
}
