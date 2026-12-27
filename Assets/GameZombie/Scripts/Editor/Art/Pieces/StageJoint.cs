using GameZombie.Sim;
using UnityEngine;
using static GameZombie.Editor.EnvLevelArt;
using static GameZombie.Editor.LevelFurniture;

namespace GameZombie.Editor
{
    /// <summary>
    /// A street of 44 x 8 m that joins any door of the piece before it to any door of the one behind. Two sheets of tin stop
    /// the eye. The second one of a stage ends at the safe room and is where the team holds out. South edge at z 0.
    /// </summary>
    internal sealed class StageJoint : ILevelPiece
    {
        internal const float Depth = 8f, DoorWidth = 4f, BreakerX = -3.6f;
        internal static readonly float[] Doors = { -20f, 0f, 20f };
        private readonly bool _last;
        private readonly string _name, _sign;

        /// <param name="sign">Over the way into the next piece; null in front of the safe room, which has its own.</param>
        public StageJoint(string name, bool last, string sign)
        {
            _name = name;
            _last = last;
            _sign = sign;
        }

        public void Plan(LevelPlan p)
        {
            p.Area(_name, ZoneKind.Cross, -22, 22, 0, Depth);
            // Nothing may hang in front of the one sign that tells where to go.
            p.HidesSigns.Add((p.At(_last ? 0f : 10f, Depth), 4.6f));
            p.BlindAlley(-22, 4, Vector3.left);
            p.BlindAlley(22, 4, Vector3.right);
            foreach (float x in Doors)
            {
                p.DoorAlongX(0f, x - DoorWidth * 0.5f, x + DoorWidth * 0.5f, LevelBuilder.GateHeight, leaf: true);
                if (!_last) p.DoorAlongX(Depth, x - DoorWidth * 0.5f, x + DoorWidth * 0.5f, LevelBuilder.GateHeight, leaf: true);
            }
            var tin = new Vector3(LevelBuilder.WallThickness, LevelBuilder.WallHeight, LevelBuilder.BaffleLength);
            if (!_last)
            {
                p.Solid(_name, "Baffle 1", new Vector3(-10f, tin.y * 0.5f, 6.6f), tin, "M_Wall");
                p.Solid(_name, "Baffle 2", new Vector3(10f, tin.y * 0.5f, 1.4f), tin, "M_Wall");
                p.Obstacle(_name, "Crates 1", -10.9f, 7.3f, 1f, 1f, 1.2f);
                p.Furnish(new[]
                {
                    new Item(_name, "Trash_Pile", 12f, 0.75f, 0f, Heap), new Item(_name, "Motorbike_Street", -7f, 0.65f, 3f, Parked), new Item(_name, "Motorbike_Covered", -4.8f, 0.65f, -2f, Parked),
                    new Item(_name, "Motorbike_Fallen", 6.4f, 7.2f, 180f, Fallen)
                });
                p.Lamp(_name, LampKind.Wall, -6f, 0f, 0f);
                p.Lamp(_name, LampKind.Wall, 14.5f, 8f, 180f, live: true);
                p.Lamp(_name, LampKind.Wall, -15f, 8f, 180f);
                p.Pickup(PickupKind.AmmoBox, 11.2f, 1.9f);
                p.Stain(3.6f, 4.4f, 1.9f);
                foreach (float x in Doors) p.TubeLamp(_name, x, 3.35f, Depth - 0.2f, 180f, 4f);
                return;
            }
            // The last stand: cover on both sides of the breaker, and light to shoot by.
            p.Obstacle(_name, "Barrier 1", -8.5f, 3.2f, 0.6f, 3f, 1.2f);
            p.Obstacle(_name, "Barrier 2", 8.5f, 3.2f, 0.6f, 3f, 1.2f);
            p.Furnish(new[]
            {
                new Item(_name, "Sandbag_Wall_2m", -5.3f, 2.4f, 180f, Sandbags), new Item(_name, "Sandbag_Wall_2m", 5.3f, 2.4f, 180f, Sandbags),
                new Item(_name, "Floodlight_Tripod", -9f, 7.3f, 200f, Mast), new Item(_name, "Generator_Portable", -7.6f, 7.35f, 180f, Generator), new Item(_name, "Floodlight_Tripod", 9f, 7.3f, 160f, Mast),
                new Item(_name, "Bench_Waiting", 4.6f, 7.45f, 180f, Bench)
            });
            p.Lamp(_name, LampKind.Wall, -14f, 0f, 0f);
            p.Lamp(_name, LampKind.Wall, 14f, 0f, 0f);
            p.Lamp(_name, LampKind.Wall, 16f, 8f, 180f, live: true);
            p.Lamp(_name, LampKind.Wall, -16f, 8f, 180f);
            p.TubeLamp(_name, 0f, 2.95f, Depth - 0.15f, 180f, 6f);
            p.Pickup(PickupKind.AmmoBox, 6.4f, 7.3f);
            p.Pickup(PickupKind.AmmoBox, -6.2f, 7.4f);
            p.Pickup(PickupKind.Medkit, 2.6f, 7.4f);
            p.Stain(-12f, 4.6f, 2f);
            p.Stain(1.6f, 1.9f, 1.6f);
            foreach ((string piece, float x, float z, float yaw) in new[]
                     { ("Luggage_Set", 7f, 1.2f, 20f), ("Sack_Rice", -6.6f, 1.6f, 70f), ("Stool_Red", 3f, 6.9f, 0f), ("Stool_Blue", 6.2f, 6.5f, 30f), ("Crate_Bottle", 1.6f, 7.6f, 0f), ("Trash_Bag", -11f, 7.5f, 0f) })
                p.Put(_name, piece, x, z, yaw);
        }

        public void Dress(LevelPlan p)
        {
            Transform signs = Group("Openings", "Signs");
            if (!_last)
            {
                // Between the middle and the east door, where both can see it.
                Place(signs, _sign, p.At(10f, 4.6f, Depth - 0.18f), 180f, _sign == "Sign_Wide_ChoBenSuong" ? Vector3.one : Vector3.one * 1.3f);
                foreach (float x in new[] { 8.8f, 11.2f }) Light(signs, "Sign", LightType.Point, p.At(x, 3.7f, Depth - 1.4f), Vector3.down, Warm, 3f, 7f);
                return;
            }
            Place(signs, "Sign_Wide_TapHoa", p.At(0f, 3.45f, Depth - 0.36f), 180f, new Vector3(1.15f, 1.15f, 1f));
            // The brightest door of the row, from two lamps far enough out not to burn the wall.
            foreach (float x in new[] { -2.4f, 2.4f }) Light(signs, "Sign", LightType.Point, p.At(x, 3.5f, Depth - 2.3f), Vector3.down, Warm, 7f, 11f);
            Swap(Place(signs, "Awning_Tarp_3m", p.At(4.6f, 3.05f, Depth - 0.15f), 180f), "TarpStripe", "TarpStripe");
            PlaceAll(Group("Openings", "Switches"), "K01_Breaker", p.At(BreakerX, 1.2f, Depth - 0.15f), 180f);
            Transform yard = Group(_name, "Props");
            Bulbs(yard, p.At(-9f, 3.9f, 7.8f), p.At(0f, 4.4f, 7.7f), 0.4f, 8);
            Bulbs(yard, p.At(0f, 4.4f, 7.7f), p.At(9f, 3.9f, 7.8f), 0.4f, 8);
        }
    }
}
