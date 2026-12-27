namespace GameZombie.Client
{
    /// <summary>The parking lot and the jammed road.</summary>
    internal static partial class UiText
    {
        private static string ParkingLot => T("Bãi Giữ Xe", "Bike Parking");
        private static string Jam => T("Kẹt Xe", "Traffic Jam");
        private static string JamRisk => T("Xe bỏ lại chắn đường, lối đi hẹp và nhiều góc khuất", "Abandoned vehicles: tight gaps and blind corners");
        private static string JamGain(int boxes) => T("Thêm " + boxes + Nb + "hộp đạn trên xe", Many(boxes, "extra ammo box", "extra ammo boxes") + " on the vehicles");
    }
}
