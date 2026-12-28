using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Net
{
    /// <summary>
    /// What lies in a place for finds, in one byte: its FindCode, and above it how full a gun is in sevenths, or how many pieces of
    /// gear there are. The kind of rounds and the silencer of a gun that somebody left there show only in the hand of the next.
    /// </summary>
    internal static class FindNet
    {
        public const int Bits = 8;
        private const int CodeBits = 5, CodeMask = (1 << CodeBits) - 1, Most = (1 << (Bits - CodeBits)) - 1;

        public static int Pack(in PickupState pickup, MatchConfig config) => !pickup.Available ? 0
            : FindCode.Of(pickup) | (pickup.Kind == PickupKind.Gear ? Mathf.Clamp(pickup.Count, 1, Most) : Fullness(pickup.Gun, config)) << CodeBits;

        public static bool IsValid(int value) => value == 0 || (value & CodeMask) != 0 && FindCode.IsValid(value & CodeMask);

        /// <summary>What is known already, from the seed or from before, stays as exact as it is.</summary>
        public static void Unpack(int value, ref PickupState pickup, MatchConfig config)
        {
            int code = value & CodeMask, extra = value >> CodeBits;
            pickup.Available = code != 0;
            if (code == 0) return;
            if (FindCode.IsGear(code))
            {
                (pickup.Kind, pickup.Gear, pickup.Count) = (PickupKind.Gear, FindCode.Gear(code), extra);
                return;
            }
            WeaponId id = FindCode.Gun(code);
            if (pickup.Kind == PickupKind.Gun && pickup.Gun.Id == id && Fullness(pickup.Gun, config) == extra) return;
            WeaponConfig numbers = config.Weapons[(int)id];
            int rounds = Mathf.RoundToInt(MostRounds(numbers) * extra / (float)Most);
            pickup.Kind = PickupKind.Gun;
            pickup.Gun = new WeaponState
            {
                Id = id, Magazine = Mathf.Min(rounds, numbers.magazineSize), Reserve = numbers.reserveMax < 0 ? -1 : Mathf.Max(0, rounds - numbers.magazineSize)
            };
        }

        private static int MostRounds(WeaponConfig numbers) => numbers.magazineSize + Mathf.Max(0, numbers.reserveMax);

        private static int Fullness(in WeaponState gun, MatchConfig config) =>
            Mathf.Clamp(Mathf.CeilToInt((gun.Magazine + Mathf.Max(0, gun.Reserve)) * Most / (float)MostRounds(config.Weapons[(int)gun.Id])), 0, Most);
    }
}
