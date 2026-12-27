using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GameZombie.Editor
{
    /// <summary>
    /// Can a shop sign be read from the street, and how does a thing with these vertices lie on the ground? Only numbers:
    /// no scene and no call into the engine, so it gives the same answer in a build, in a test and outside the Editor.
    /// </summary>
    internal static class SignSight
    {
        /// <summary>A sign or an awning as a box. Right, up and front are those of the piece; its back is at the wall.</summary>
        internal sealed class Panel
        {
            public string Name;
            public Vector3 Middle, Right, Up, Front, Half;
            /// <summary>Hung by the dice, so it may go somewhere else. The others belong to a piece of the map.</summary>
            public bool Loose;

            public bool IsSign => Name.StartsWith("Sign_", StringComparison.Ordinal) || Name.StartsWith("St_Sign_", StringComparison.Ordinal);
            /// <summary>Stands out from the wall and is read along the street, from both sides.</summary>
            public bool IsTall => Name.StartsWith("Sign_Tall", StringComparison.Ordinal) || Name == "St_Sign_Bia";
            public bool IsSafe => Name == SafeSign;

            public Panel At(Vector3 middle) => new Panel { Name = Name, Middle = middle, Right = Right, Up = Up, Front = Front, Half = Half, Loose = Loose };
        }

        internal const string SafeSign = "Sign_Wide_TapHoa";
        /// <summary>Metres to either side of the middle of the safe sign that stay bare.</summary>
        internal const float SafeReach = 3f;
        internal const float EyeHeight = 1.65f;
        /// <summary>Part of a sign that may be hidden from the worst place: the rim, never a letter of the name.</summary>
        internal const float Tolerated = 0.14f;

        private static readonly float[] Distances = { 3f, 5f, 8f }, Angles = { -35f, 0f, 35f }, Lanes = { 1.2f, 2.6f };

        /// <summary>Where somebody in the street looks at the sign from. Inside decides whether a spot is in the same street.</summary>
        internal static IEnumerable<(Vector3 Eye, Vector3 Face)> Eyes(Panel sign, Func<Vector3, bool> inside)
        {
            Vector3 foot = new Vector3(sign.Middle.x, EyeHeight, sign.Middle.z);
            if (sign.IsTall)
            {
                foreach (float turn in new[] { -1f, 1f })
                foreach (float distance in Distances)
                foreach (float lane in Lanes)
                {
                    Vector3 eye = foot + sign.Right * (turn * distance) + sign.Front * lane;
                    if (inside(eye)) yield return (eye, sign.Right * turn);
                }
                yield break;
            }
            foreach (float distance in Distances)
            foreach (float angle in Angles)
            {
                float turn = angle * Mathf.Deg2Rad;
                Vector3 eye = foot + (sign.Front * Mathf.Cos(turn) + sign.Right * Mathf.Sin(turn)) * distance;
                if (inside(eye)) yield return (eye, sign.Front);
            }
        }

        /// <summary>The largest part of the sign, 0 to 1, that the other thing hides from one of the places in the street.</summary>
        internal static float Hidden(Panel sign, Panel other, Func<Vector3, bool> inside)
        {
            // Farther away than any eye: it cannot be in between.
            if ((sign.Middle - other.Middle).sqrMagnitude > 100f) return 0f;
            float worst = 0f;
            Vector3 across = sign.IsTall ? sign.Front * sign.Half.z : sign.Right * sign.Half.x, up = sign.Up * sign.Half.y;
            foreach ((Vector3 eye, Vector3 face) in Eyes(sign, inside))
            {
                Vector3 middle = sign.Middle + face * ((sign.IsTall ? sign.Half.x : sign.Half.z) + 0.02f);
                int hidden = 0;
                for (int i = -3; i <= 3; i++)
                for (int j = -1; j <= 1; j++)
                    if (Hits(other, eye, middle + across * (i * 0.29f) + up * (j * 0.7f))) hidden++;
                worst = Mathf.Max(worst, hidden / 21f);
            }
            return worst;
        }

        /// <summary>Does the straight line between two points pass through the box?</summary>
        internal static bool Hits(Panel box, Vector3 from, Vector3 to)
        {
            Vector3 start = from - box.Middle, way = to - from;
            float near = 0f, far = 1f;
            for (int axis = 0; axis < 3; axis++)
            {
                Vector3 direction = axis == 0 ? box.Right : axis == 1 ? box.Up : box.Front;
                float s = Vector3.Dot(start, direction), w = Vector3.Dot(way, direction), half = box.Half[axis];
                if (Mathf.Abs(w) < 1e-6f)
                {
                    if (Mathf.Abs(s) > half) return false;
                    continue;
                }
                float a = (-half - s) / w, b = (half - s) / w;
                near = Mathf.Max(near, Mathf.Min(a, b));
                far = Mathf.Min(far, Mathf.Max(a, b));
                if (near > far) return false;
            }
            return true;
        }

        /// <summary>Is the way clear from this spot to the street before the sign? Then whoever stands there can look at it.</summary>
        internal static Func<Vector3, bool> Street(Panel sign, IReadOnlyList<Bounds> walls)
        {
            Vector3 front = sign.Middle + sign.Front * (sign.Half.z + 0.5f);
            front.y = EyeHeight;
            return eye => !walls.Any(wall => Hits(wall, eye, front));
        }

        /// <summary>Is there wall behind the whole width of it, and no other wall in front?</summary>
        internal static bool Hangs(Panel panel, IReadOnlyList<Bounds> walls)
        {
            Vector3 back = panel.Middle - panel.Front * (panel.Half.z + 0.05f);
            back.y = 1f;
            float half = panel.Half.x + 0.3f;
            return new[] { -half, half }.All(x => walls.Any(wall => Within(wall, back + panel.Right * x)) && !walls.Any(wall => Within(wall, back + panel.Right * x + panel.Front * 0.6f)));
        }

        private static bool Within(Bounds box, Vector3 point)
        {
            Vector3 apart = point - box.center, half = box.extents;
            return Mathf.Abs(apart.x) <= half.x && Mathf.Abs(apart.y) <= half.y && Mathf.Abs(apart.z) <= half.z;
        }

        private static bool Hits(Bounds box, Vector3 from, Vector3 to) =>
            Hits(new Panel { Middle = box.center, Right = Vector3.right, Up = Vector3.up, Front = Vector3.forward, Half = box.extents }, from, to);

        /// <summary>Do two boxes stand in each other? Everything in a street is turned by right angles, so world boxes will do.</summary>
        internal static bool Touch(Panel a, Panel b, float gap = 0f)
        {
            Vector3 reach = World(a) + World(b), apart = a.Middle - b.Middle;
            return Mathf.Abs(apart.x) < reach.x + gap && Mathf.Abs(apart.y) < reach.y + gap && Mathf.Abs(apart.z) < reach.z + gap;
        }

        private static Vector3 World(Panel p) => new Vector3(
            Mathf.Abs(p.Right.x) * p.Half.x + Mathf.Abs(p.Up.x) * p.Half.y + Mathf.Abs(p.Front.x) * p.Half.z,
            Mathf.Abs(p.Right.y) * p.Half.x + Mathf.Abs(p.Up.y) * p.Half.y + Mathf.Abs(p.Front.y) * p.Half.z,
            Mathf.Abs(p.Right.z) * p.Half.x + Mathf.Abs(p.Up.z) * p.Half.y + Mathf.Abs(p.Front.z) * p.Half.z);

        /// <summary>Within three metres of the sign over the safe room, on the same wall?</summary>
        internal static bool Crowds(Panel safe, Panel other)
        {
            Vector3 apart = other.Middle - safe.Middle;
            float half = Vector3.Dot(World(other), new Vector3(Mathf.Abs(safe.Right.x), Mathf.Abs(safe.Right.y), Mathf.Abs(safe.Right.z)));
            return !other.IsSafe && Vector3.Dot(other.Front, safe.Front) > 0.9f && Mathf.Abs(Vector3.Dot(apart, safe.Front)) < 2f
                && Mathf.Abs(Vector3.Dot(apart, safe.Right)) - half < SafeReach - 0.01f;
        }

        /// <summary>What is wrong between two things, or null.</summary>
        internal static string Problem(Panel a, Panel b, Func<Panel, Func<Vector3, bool>> street)
        {
            if (a.IsSafe && Crowds(a, b)) return b.Name + " is within 3 m of the safe sign";
            if (b.IsSafe && Crowds(b, a)) return a.Name + " is within 3 m of the safe sign";
            // Two roofs may meet.
            if (!a.IsSign && !b.IsSign) return null;
            if (Touch(a, b)) return a.Name + " stands in " + b.Name;
            foreach ((Panel sign, Panel other) in new[] { (a, b), (b, a) })
            {
                if (!sign.IsSign) continue;
                float hidden = Hidden(sign, other, street(sign));
                if (hidden > Tolerated) return other.Name + " hides " + Mathf.RoundToInt(hidden * 100f) + "% of " + sign.Name;
            }
            return null;
        }

        /// <summary>
        /// Ends every conflict. A loose sign slides along its wall to the nearest free place, up to seven metres; if there is
        /// none, it goes. An awning belongs over its shop and cannot slide. Returns the new middles, null for what has to go.
        /// </summary>
        internal static Dictionary<Panel, Vector3?> Solve(List<Panel> panels, Func<Panel, Func<Vector3, bool>> street, Func<Panel, bool> fits)
        {
            var moves = new Dictionary<Panel, Vector3?>();
            // What the map itself hangs up comes first, then the wide signs over their shops, then roofs, then what stands out.
            List<Panel> order = panels.Where(p => !p.Loose).Concat(panels.Where(p => p.Loose && p.IsSign && !p.IsTall)).Concat(panels.Where(p => p.Loose && !p.IsSign))
                .Concat(panels.Where(p => p.Loose && p.IsTall)).ToList();
            var placed = new List<Panel>();
            foreach (Panel panel in order)
            {
                if (!panel.Loose || placed.All(old => Problem(panel, old, street) == null))
                {
                    placed.Add(panel);
                    continue;
                }
                Panel found = null;
                for (int step = 1; step <= 28 && found == null && panel.IsTall; step++)
                    foreach (float side in new[] { -1f, 1f })
                    {
                        Panel moved = panel.At(panel.Middle + panel.Right * (side * step * 0.25f));
                        Vector3 before = moved.Middle + moved.Front;
                        before.y = EyeHeight;
                        if (!street(panel)(before) || !fits(moved) || placed.Any(old => Problem(moved, old, street) != null)) continue;
                        found = moved;
                        break;
                    }
                moves[panel] = found?.Middle;
                if (found != null) placed.Add(found);
            }
            return moves;
        }

        // ---- Lying on the ground

        /// <summary>
        /// The direction, in the axes of the thing, that points up when it lies still on its left side: of all the ways to
        /// lie, the one where its weight is lowest. It then touches the ground on both sides of that weight.
        /// </summary>
        internal static Vector3 Rest(IReadOnlyList<Vector3> points)
        {
            Vector3 weight = Vector3.zero;
            foreach (Vector3 point in points) weight += point / points.Count;
            float roll = 85f, pitch = 0f;
            for (float step = 8f; step > 0.05f; step *= 0.5f)
            {
                float centerRoll = roll, centerPitch = pitch, best = float.MaxValue;
                for (int i = -4; i <= 4; i++)
                for (int j = -4; j <= 4; j++)
                {
                    float a = Mathf.Clamp(centerRoll + i * step, 50f, 130f), b = Mathf.Clamp(centerPitch + j * step, -25f, 25f);
                    Vector3 up = Up(a, b);
                    float height = Vector3.Dot(weight, up) - Lowest(points, up);
                    if (height >= best) continue;
                    (best, roll, pitch) = (height, a, b);
                }
            }
            return Up(roll, pitch);
        }

        private static Vector3 Up(float roll, float pitch)
        {
            float a = roll * Mathf.Deg2Rad, b = pitch * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(b), Mathf.Cos(b) * Mathf.Cos(a), -Mathf.Cos(b) * Mathf.Sin(a));
        }

        internal static float Lowest(IReadOnlyList<Vector3> points, Vector3 up)
        {
            float lowest = float.MaxValue;
            foreach (Vector3 point in points) lowest = Mathf.Min(lowest, Vector3.Dot(point, up));
            return lowest;
        }
    }
}
