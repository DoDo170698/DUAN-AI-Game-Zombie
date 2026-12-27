using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>
    /// Whether a survivor could see a zombie-sized body at a point. Used for spawning, removal, bot warping (BR-15, BR-21) and mannequins.
    /// Many places are looked over with a few points of the body; the one where something is about to come or go gets a close look.
    /// </summary>
    internal static class VisibilityCheck
    {
        /// <summary>Head, chest and shoulders are enough to look over many places. The feet complete a look at one.</summary>
        private const int RoughPoints = 4, BodyPoints = 5;
        private const float HeadHeight = 1.65f, ChestHeight = 1.1f, FeetHeight = 0.1f, ShoulderHeight = 1.4f, ShoulderOffset = 0.3f;

        /// <summary>
        /// The close look: each point has a row and a column of its own, so neither a slit between two walls nor a gap under a car hides
        /// a body. From one row to the next the column moves on by 21 of 34, which spreads the points evenly.
        /// </summary>
        private const int ClosePoints = 34, ColumnStep = 21;
        private const float LegsTop = 0.8f, TrunkTop = 1.48f, BodyTop = 1.75f, HalfLegs = 0.17f, HalfTrunk = 0.26f, HalfHead = 0.11f;

        /// <summary>What happens now is on the screen of the host one or two steps later.</summary>
        private const int ShownAfterTicks = 2;

        public static bool AnyoneSees(IMatchView view, IWorldQuery world, Vector3 feet) => AnyoneSees(view, world, feet, BodyPoints);

        /// <summary>For looking over many places. What it takes for hidden needs <see cref="AnyoneNotices"/> before something appears there.</summary>
        public static bool AnyoneSeesRoughly(IMatchView view, IWorldQuery world, Vector3 feet) => AnyoneSees(view, world, feet, RoughPoints);

        private static bool AnyoneSees(IMatchView view, IWorldQuery world, Vector3 feet, int points)
        {
            float margin = view.Config.Director.spawnViewMarginDegrees;
            for (int id = 0; id < view.SurvivorCount; id++)
                if (view.Survivor(id).Life != LifeState.Dead && Sees(new Picture(view, id, margin), world, feet, points)) return true;
            return false;
        }

        public static bool Sees(IMatchView view, IWorldQuery world, int survivorId, Vector3 feet) =>
            Sees(view, world, survivorId, feet, view.Config.Director.spawnViewMarginDegrees);

        /// <param name="world">Null leaves the walls out.</param>
        /// <param name="margin">Degrees added around the picture of a player. The view of a bot has no picture and no margin.</param>
        public static bool Sees(IMatchView view, IWorldQuery world, int survivorId, Vector3 feet, float margin) =>
            Sees(new Picture(view, survivorId, margin), world, feet, BodyPoints);

        /// <summary>Whether somebody would notice a body that appears or vanishes there in this step.</summary>
        public static bool AnyoneNotices(SimContext ctx, Vector3 feet)
        {
            for (int id = 0; id < ctx.Survivors.Length; id++)
                if (ctx.Survivors[id].Life != LifeState.Dead && Notices(ctx, id, feet)) return true;
            return false;
        }

        /// <summary>
        /// The close look of one survivor. A player gets to see what happens now a little later, on another machine by as much as his
        /// picture is old. Until then his view turns on and he walks on.
        /// </summary>
        public static bool Notices(SimContext ctx, int survivorId, Vector3 feet)
        {
            SurvivorRuntime runtime = ctx.Runtime[survivorId];
            int age = ctx.Survivors[survivorId].IsHuman ? runtime.PictureAge : 0;
            float margin = ctx.Config.Director.spawnViewMarginDegrees + runtime.TurnPerTick * (age + ShownAfterTicks);
            var picture = new Picture(ctx.View, survivorId, margin);
            if (ShowsPartOf(picture, ctx.World, feet)) return true;
            Vector3 walked = ctx.Survivors[survivorId].Velocity * (age * SimTime.TickSeconds);
            walked.y = 0f;
            return walked.sqrMagnitude > 0.01f && ShowsPartOf(picture.MovedBy(walked), ctx.World, feet);
        }

        /// <summary>The close look of a survivor as he stands and looks in this state, without what the next moments bring.</summary>
        public static bool ShowsBody(in SurvivorState survivor, MatchConfig config, IWorldQuery world, Vector3 feet) =>
            ShowsPartOf(new Picture(survivor, config, config.Director.spawnViewMarginDegrees), world, feet);

        private static bool Sees(in Picture picture, IWorldQuery world, Vector3 feet, int points)
        {
            Vector3 side = Across(picture.Eye, feet) * ShoulderOffset;
            for (int i = 0; i < points; i++)
            {
                Vector3 point = BodyPoint(i, feet, side);
                if (picture.Shows(point) && (world == null || world.HasLineOfSight(picture.Eye, point))) return true;
            }
            return false;
        }

        private static bool ShowsPartOf(in Picture picture, IWorldQuery world, Vector3 feet)
        {
            Vector3 across = Across(picture.Eye, feet);
            for (int i = 0; i < ClosePoints; i++)
            {
                float height = BodyTop * (i + 0.5f) / ClosePoints;
                float column = (2 * (i * ColumnStep % ClosePoints) + 1f) / ClosePoints - 1f;
                float half = height < LegsTop ? HalfLegs : height < TrunkTop ? HalfTrunk : HalfHead;
                Vector3 point = feet + Vector3.up * height + across * (column * half);
                if (picture.Shows(point) && world.HasLineOfSight(picture.Eye, point)) return true;
            }
            return false;
        }

        /// <summary>To the side of a body, for somebody who looks at it.</summary>
        private static Vector3 Across(Vector3 eye, Vector3 feet)
        {
            Vector3 side = Vector3.Cross(Vector3.up, feet - eye);
            side.y = 0f;
            return side.sqrMagnitude > 1e-6f ? side.normalized : Vector3.right;
        }

        private static Vector3 BodyPoint(int index, Vector3 feet, Vector3 side)
        {
            switch (index)
            {
                case 0: return feet + Vector3.up * HeadHeight;
                case 1: return feet + Vector3.up * ChestHeight;
                case 2: return feet + Vector3.up * ShoulderHeight + side;
                case 3: return feet + Vector3.up * ShoulderHeight - side;
                default: return feet + Vector3.up * FeetHeight;
            }
        }

        /// <summary>From where and how far around a survivor looks.</summary>
        private readonly struct Picture
        {
            public readonly Vector3 Eye;
            private readonly Quaternion _toView;
            private readonly float _halfWidth, _halfHeight;

            public Picture(IMatchView view, int survivorId, float margin) : this(view.Survivor(survivorId), view.Config, margin) { }

            public Picture(in SurvivorState survivor, MatchConfig config, float margin)
            {
                Eye = SurvivorGeometry.EyePosition(survivor, config.Survivor);
                if (survivor.IsHuman)
                {
                    float halfHeight = config.Survivor.baseFieldOfView * 0.5f;
                    _halfHeight = halfHeight + margin;
                    _halfWidth = Mathf.Atan(Mathf.Tan(halfHeight * Mathf.Deg2Rad) * config.Tech.spawnViewAspect) * Mathf.Rad2Deg + margin;
                    _toView = Quaternion.Inverse(Quaternion.Euler(survivor.Pitch + survivor.RecoilPitch, survivor.Yaw + survivor.RecoilYaw, 0f));
                }
                else
                {
                    _halfHeight = 180f;
                    _halfWidth = config.Director.botSpawnViewAngle * 0.5f;
                    _toView = Quaternion.Inverse(Quaternion.Euler(0f, survivor.Yaw, 0f));
                }
            }

            private Picture(in Picture from, Vector3 eye)
            {
                this = from;
                Eye = eye;
            }

            public Picture MovedBy(Vector3 way) => new Picture(this, Eye + way);

            public bool Shows(Vector3 point)
            {
                Vector3 local = _toView * (point - Eye);
                return Mathf.Abs(Mathf.Atan2(local.x, local.z)) * Mathf.Rad2Deg <= _halfWidth &&
                       Mathf.Abs(Mathf.Atan2(local.y, Mathf.Abs(local.z))) * Mathf.Rad2Deg <= _halfHeight;
            }
        }
    }
}
