using GameZombie.Sim;

namespace GameZombie.Client
{
    /// <summary>The road without light.</summary>
    internal static partial class UiText
    {
        private static string RareInText => RaritiesInText.Now[(int)CardRarity.Rare];

        private static string Blackout => T("Cúp Điện", "Blackout");
        private static string BlackoutRisk(RunConfig config) =>
            T("Mất đèn đường, chỉ còn đèn pin. Zombie cũng chỉ thấy bạn trong " + Metres(config.darkVisionRange), "No street lights, only flashlights. Zombies see no farther than " + Metres(config.darkVisionRange));
        private static string BlackoutGain => T("Thẻ đội kế tiếp chắc chắn từ " + RareInText + " trở lên", "The next team card is " + RareInText + " or better");
    }
}
