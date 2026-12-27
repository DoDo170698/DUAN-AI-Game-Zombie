using System;
using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>
    /// What a hit does to a body that goes on with whatever it is doing: the trunk gives way along the bullet, the shoulder that was hit
    /// goes back, the head snaps, a leg buckles, an arm flies. It comes on top of the clip as one matrix for each part of the body, worked
    /// out here and applied by CS_ZombiePalette. Only a picture: what a bullet hits is up to the simulation, so neither head nor chest may
    /// leave their place by more than <see cref="Limit"/>. A body that is pushed also keeps its feet on the ground here.
    /// </summary>
    internal sealed class ZombieFlinch
    {
        /// <summary>Bones that move as one, in the order of the matrices.</summary>
        private enum Part { Hips, Spine, Chest, UpperChest, Neck, Head, LeftArm, RightArm, LeftThigh, LeftShin, LeftFoot, RightThigh, RightShin, RightFoot, Count }

        /// <summary>Two numbers that swing back to nothing, and their speeds.</summary>
        public struct Swing { public float X, Z, FastX, FastZ; }

        /// <summary>Where a foot stands in the world, and how much of a step is still ahead of it.</summary>
        public struct Foot { public Vector3 At; public float Step; }

        public struct State
        {
            /// <summary>Radians about the X and Z of the world. The head and the arms do this beyond what the chest does.</summary>
            public Swing Lean, Head, LeftArm, RightArm;
            /// <summary>X: about the axis of the body, to the right.</summary>
            public Swing Twist;
            /// <summary>X the left one, Z the right one. 1: as far as a leg gives way.</summary>
            public Swing Knees;
            public bool Moves;
            public Foot LeftFoot, RightFoot;
            /// <summary>How much of <see cref="LeftFoot"/> and <see cref="RightFoot"/> counts; 0 for a body whose clip moves its feet.</summary>
            public float Hold;
        }

        /// <summary>The joints as the clip has them, seen from the spot the body stands on.</summary>
        public struct Joints
        {
            public Vector3 Spine, Chest, UpperChest, Neck, Head, Skull, LeftArm, RightArm, LeftHip, LeftKnee, LeftAnkle, RightHip, RightKnee, RightAnkle;
        }

        public const int RowsPerBody = (int)Part.Count * 3;
        /// <summary>So many at once. More of them nobody can tell apart, and the worst frame stays cheap.</summary>
        public const int Most = 32;
        /// <summary>Metres that a hit may move the head or the chest away from where the simulation hits them.</summary>
        public const float Limit = 0.12f;
        /// <summary>Lower than this a hit is one in the leg.</summary>
        private const float LegsEnd = 0.82f;
        private const float MostLean = 0.22f, MostHead = 0.42f, MostTwist = 0.4f, MostArm = 0.75f, MostKnee = 1.1f;
        // What a leg that gives way does to the hips: metres down, radians to its side. And how many metres they go back for each radian of lean.
        private const float KneeDrop = 0.045f, KneeRoll = 0.1f, HipsGive = 0.16f;
        // A foot is dragged along once it is so far from where it belongs, and steps there once the other one stands.
        private const float Reach = 0.36f, Slack = 0.07f, StepSeconds = 0.14f, StepLift = 0.09f, DragLift = 0.05f, MostSag = 0.07f, LetGoSeconds = 0.15f;
        /// <summary>How far a normal hit leans a body at rest, in radians: pistol, rifle, one pellet of the shotgun, submachine gun, machete.</summary>
        private static readonly float[] Leans = { 0.1f, 0.13f, 0.045f, 0.08f, 0.17f };

        private Spring _lean = new Spring(18f, 0.7f), _head = new Spring(32f, 0.5f), _arm = new Spring(17f, 0.6f), _twist = new Spring(22f, 0.65f), _knee = new Spring(17f, 0.8f);
        private float _dt, _passed;

        /// <summary>For each body that moves and each of its parts the three rows of a matrix around the spot it stands on.</summary>
        public readonly Vector4[] Rows = new Vector4[Most * RowsPerBody];
        public int Count { get; private set; }

        /// <summary>Which matrix a bone takes.</summary>
        public static int PartOf(string bone)
        {
            bool left = bone.Contains(" L ");
            if (bone.EndsWith("Spine")) return (int)Part.Spine;
            if (bone.EndsWith("Spine1")) return (int)Part.Chest;
            if (bone.EndsWith("Spine2") || bone.EndsWith("Clavicle")) return (int)Part.UpperChest;
            if (bone.EndsWith("Neck")) return (int)Part.Neck;
            if (bone.EndsWith("Head") || bone.EndsWith("MJaw")) return (int)Part.Head;
            if (bone.EndsWith("Arm") || bone.EndsWith("Forearm") || bone.EndsWith("Hand")) return (int)(left ? Part.LeftArm : Part.RightArm);
            if (bone.EndsWith("Thigh")) return (int)(left ? Part.LeftThigh : Part.RightThigh);
            if (bone.EndsWith("Calf")) return (int)(left ? Part.LeftShin : Part.RightShin);
            if (bone.EndsWith("Foot") || bone.EndsWith("Toe0")) return (int)(left ? Part.LeftFoot : Part.RightFoot);
            return (int)Part.Hips;
        }

        public void Begin(float dt)
        {
            (Count, _dt) = (0, dt);
            _lean.Over(dt);
            _head.Over(dt);
            _arm.Over(dt);
            _twist.Over(dt);
            _knee.Over(dt);
        }

        // ---- Hits ----

        /// <param name="way">Of the bullet.</param>
        /// <param name="point">Where it went in, seen from the spot the body stands on.</param>
        /// <param name="ahead">Where the body looks.</param>
        /// <param name="force">1 for the usual damage of the weapon and a body of the usual weight.</param>
        public void Hit(ref State state, Vector3 way, Vector3 point, Vector3 ahead, HitZone zone, WeaponId weapon, float force)
        {
            if (!Flat(ref way)) way = -ahead;
            float lean = Leans[Mathf.Min((int)weapon, Leans.Length - 1)] * force;
            // Turned about this axis, whatever is above the hips goes the way of the bullet, hanging arms stay behind and raised ones fly up.
            float x = way.z, z = -way.x, side = point.x * ahead.z - point.z * ahead.x;
            state.Moves = true;
            if (zone == HitZone.Head)
            {
                _head.Push(ref state.Head, x * lean * 2.4f, z * lean * 2.4f, MostHead);
                _lean.Push(ref state.Lean, x * lean * 0.5f, z * lean * 0.5f, MostLean);
                _arm.Push(ref state.LeftArm, x * lean, z * lean, MostArm);
                _arm.Push(ref state.RightArm, x * lean, z * lean, MostArm);
                return;
            }
            if (point.y < LegsEnd)
            {
                // The leg goes from under him, and the rest falls towards the shooter.
                float knee = lean * 7f;
                _knee.Push(ref state.Knees, side < 0f ? knee : 0f, side < 0f ? 0f : knee, MostKnee);
                _lean.Push(ref state.Lean, -x * lean * 0.45f, -z * lean * 0.45f, MostLean);
                return;
            }
            // How far beside the axis of the body: the shoulder that was hit goes back. Where he is along the bullet does not matter, and
            // that is what a client knows least about somebody who runs.
            float beside = Mathf.Clamp(point.z * way.x - point.x * way.z, -0.22f, 0.22f) / 0.22f, arm = Mathf.Clamp01((Mathf.Abs(side) - 0.05f) / 0.1f) * 2.2f;
            _twist.Push(ref state.Twist, beside * lean * 2.8f, 0f, MostTwist);
            _lean.Push(ref state.Lean, x * lean, z * lean, MostLean);
            // The head stays behind at first and is then taken along.
            _head.Push(ref state.Head, -x * lean * 0.6f, -z * lean * 0.6f, MostHead);
            float left = lean * (1.2f + (side < 0f ? arm : 0f)), right = lean * (1.2f + (side < 0f ? 0f : arm));
            _arm.Push(ref state.LeftArm, x * left, z * left, MostArm);
            _arm.Push(ref state.RightArm, x * right, z * right, MostArm);
        }

        /// <summary>A push at the trunk or, for somebody with a helmet, at the head.</summary>
        public void Jolt(ref State state, Vector3 way, float lean, float head)
        {
            if (!Flat(ref way)) return;
            state.Moves = true;
            _lean.Push(ref state.Lean, way.z * lean, -way.x * lean, MostLean);
            _head.Push(ref state.Head, way.z * head, -way.x * head, MostHead);
        }

        private static bool Flat(ref Vector3 way)
        {
            float length = Mathf.Sqrt(way.x * way.x + way.z * way.z);
            if (length < 0.01f) return false;
            way = new Vector3(way.x / length, 0f, way.z / length);
            return true;
        }

        // ---- Feet ----

        /// <summary>From now on the feet stay where they are seen and follow one after the other, whatever the clip does with them.</summary>
        /// <param name="left">In the world, as the clip has it.</param>
        public static void Plant(ref State state, Vector3 left, Vector3 right)
        {
            // Pushed again before it had let go of the last places.
            state.LeftFoot = new Foot { At = Vector3.Lerp(left, state.LeftFoot.At, state.Hold) };
            state.RightFoot = new Foot { At = Vector3.Lerp(right, state.RightFoot.At, state.Hold) };
            state.Hold = 1f;
        }

        private void Walk(ref State state, Vector3 left, Vector3 right, bool thrown)
        {
            // As long as he flies both feet trail behind; nobody puts one down at that speed.
            if (!thrown && state.LeftFoot.Step <= 0f && state.RightFoot.Step <= 0f)
            {
                float leftFar = Away(state.LeftFoot.At, left), rightFar = Away(state.RightFoot.At, right);
                if (Mathf.Max(leftFar, rightFar) > Slack)
                {
                    if (leftFar > rightFar) state.LeftFoot.Step = 1f;
                    else state.RightFoot.Step = 1f;
                }
            }
            Go(ref state.LeftFoot, left);
            Go(ref state.RightFoot, right);
        }

        private void Go(ref Foot foot, Vector3 to)
        {
            Vector3 way = to - foot.At;
            way.y = 0f;
            if (foot.Step > 0f)
            {
                // Off gently and down gently. The place it steps to may still move, and it gets there all the same.
                float next = Mathf.Max(0f, foot.Step - _passed / StepSeconds);
                foot.At += way * (1f - next * next * (3f - 2f * next) / (foot.Step * foot.Step * (3f - 2f * foot.Step)));
                foot.Step = next;
                return;
            }
            float far = way.magnitude;
            if (far > Reach) foot.At += way * (1f - Reach / far);
        }

        private static float Away(Vector3 a, Vector3 b) => Mathf.Sqrt((a.x - b.x) * (a.x - b.x) + (a.z - b.z) * (a.z - b.z));

        /// <summary>Where the foot is seen: a step goes through the air, and one that trails far behind is on its toes.</summary>
        private static Vector3 Seen(in Foot foot, Vector3 clip, Vector3 stands, float hold)
        {
            Vector3 at = foot.At - stands;
            float behind = Mathf.Clamp01((Away(at, clip) - 0.6f * Reach) / (0.4f * Reach));
            at.y = clip.y + Mathf.Max(4f * StepLift * foot.Step * (1f - foot.Step), DragLift * behind * behind * (3f - 2f * behind));
            return Vector3.Lerp(clip, at, hold);
        }

        // ---- The matrices ----

        /// <summary>Lets the time of this frame pass for a body. True: it has to be solved.</summary>
        /// <param name="planted">False once it walks by itself again.</param>
        /// <param name="held">For this one time stands still.</param>
        public bool Step(ref State state, bool planted, bool held)
        {
            _passed = held ? 0f : _dt;
            if (!planted && state.Hold > 0f) state.Hold = Mathf.Max(0f, state.Hold - _passed / LetGoSeconds);
            if (state.Moves && !held)
            {
                float left = _lean.Step(ref state.Lean) + _head.Step(ref state.Head) + _arm.Step(ref state.LeftArm) + _arm.Step(ref state.RightArm) + _twist.Step(ref state.Twist) + _knee.Step(ref state.Knees);
                if (left < 2e-5f)
                {
                    state.Moves = false;
                    state.Lean = state.Head = state.LeftArm = state.RightArm = state.Twist = state.Knees = default;
                }
            }
            return (state.Moves || state.Hold > 0f) && Count < Most;
        }

        /// <summary>Writes the matrices of one body and says at which place, from 1 on.</summary>
        /// <param name="stands">The spot it stands on; its feet are kept in the world.</param>
        /// <param name="thrown">Faster than anybody walks backwards.</param>
        public int Solve(ref State state, in Joints at, Vector3 stands, Vector3 ahead, bool thrown)
        {
            Vector3 leftAnkle = at.LeftAnkle, rightAnkle = at.RightAnkle;
            float sag = 0f;
            if (state.Hold > 0f)
            {
                Walk(ref state, stands + leftAnkle, stands + rightAnkle, thrown);
                leftAnkle = Seen(state.LeftFoot, leftAnkle, stands, state.Hold);
                rightAnkle = Seen(state.RightFoot, rightAnkle, stands, state.Hold);
                sag = Mathf.Min(MostSag, Mathf.Max(Sag(at.LeftHip, at.LeftKnee, at.LeftAnkle, leftAnkle), Sag(at.RightHip, at.RightKnee, at.RightAnkle, rightAnkle)));
            }
            int row = Count * RowsPerBody;
            Vector3 pelvis = (at.LeftHip + at.RightHip) * 0.5f;
            var lean = new Vector3(state.Lean.X, state.Twist.X, state.Lean.Z);
            var nod = new Vector3(state.Head.X, 0f, state.Head.Z);
            float room = 1f;
            Move hips = default, spine = default, chest = default, upper = default, neck = default, head = default;
            for (int pass = 0; pass < 4; pass++)
            {
                Vector3 turn = lean * room;
                hips = new Move(ahead * ((state.Knees.X - state.Knees.Z) * KneeRoll * room), pelvis,
                    pelvis + new Vector3(-turn.z * HipsGive, -sag - (state.Knees.X + state.Knees.Z) * KneeDrop * room, turn.x * HipsGive));
                spine = new Move(turn * 0.4f, at.Spine, hips.Of(at.Spine));
                chest = new Move(turn * 0.72f, at.Chest, spine.Of(at.Chest));
                upper = new Move(turn, at.UpperChest, chest.Of(at.UpperChest));
                // The face keeps some of its way to the prey.
                neck = new Move(turn * 0.8f + nod * (0.45f * room), at.Neck, upper.Of(at.Neck));
                head = new Move(turn * 0.6f + nod * room, at.Head, neck.Of(at.Head));
                float far = Mathf.Sqrt(Mathf.Max((head.Of(at.Skull) - at.Skull).sqrMagnitude, (upper.Of(at.Neck) - at.Neck).sqrMagnitude));
                if (far <= Limit) break;
                room *= 0.96f * Limit / far;
            }
            Vector3 whole = lean * room;
            hips.Write(Rows, row + (int)Part.Hips * 3);
            spine.Write(Rows, row + (int)Part.Spine * 3);
            chest.Write(Rows, row + (int)Part.Chest * 3);
            upper.Write(Rows, row + (int)Part.UpperChest * 3);
            neck.Write(Rows, row + (int)Part.Neck * 3);
            head.Write(Rows, row + (int)Part.Head * 3);
            new Move(whole + new Vector3(state.LeftArm.X, 0f, state.LeftArm.Z), at.LeftArm, upper.Of(at.LeftArm)).Write(Rows, row + (int)Part.LeftArm * 3);
            new Move(whole + new Vector3(state.RightArm.X, 0f, state.RightArm.Z), at.RightArm, upper.Of(at.RightArm)).Write(Rows, row + (int)Part.RightArm * 3);
            Leg(row + (int)Part.LeftThigh * 3, at.LeftHip, at.LeftKnee, at.LeftAnkle, hips.Of(at.LeftHip), leftAnkle, ahead);
            Leg(row + (int)Part.RightThigh * 3, at.RightHip, at.RightKnee, at.RightAnkle, hips.Of(at.RightHip), rightAnkle, ahead);
            return ++Count;
        }

        /// <summary>How far the hips have to come down for a leg to reach its foot.</summary>
        private static float Sag(Vector3 hip, Vector3 knee, Vector3 ankle, Vector3 foot)
        {
            float length = ((knee - hip).magnitude + (ankle - knee).magnitude) * 0.995f, aside = Away(hip, foot);
            return Mathf.Max(0f, hip.y - foot.y - Mathf.Sqrt(Mathf.Max(0f, length * length - aside * aside)));
        }

        /// <summary>Thigh and shin so that the foot stays where it is while the hip moves. The knee points where it did.</summary>
        private void Leg(int row, Vector3 hip, Vector3 knee, Vector3 ankle, Vector3 newHip, Vector3 foot, Vector3 ahead)
        {
            Vector3 thigh = knee - hip, shin = ankle - knee, was = ankle - hip, way = foot - newHip;
            float upper = thigh.magnitude, lower = shin.magnitude, far = way.magnitude, most = Mathf.Max((upper + lower) * 0.998f, was.magnitude);
            if (far > most)
            {
                way *= most / far;
                (far, foot) = (most, newHip + way);
            }
            way /= far;
            Vector3 bend = thigh - was * (Vector3.Dot(thigh, was) / was.sqrMagnitude);
            // A straight leg has no knee to go by.
            bend += ahead * Mathf.Max(0f, 0.02f - bend.magnitude);
            bend = (bend - way * Vector3.Dot(bend, way)).normalized;
            float cos = Mathf.Clamp((upper * upper + far * far - lower * lower) / (2f * upper * far), -1f, 1f);
            Vector3 up = way * cos + bend * Mathf.Sqrt(1f - cos * cos), newKnee = newHip + up * upper;
            new Move(thigh / upper, up, hip, newHip).Write(Rows, row);
            new Move(shin / lower, (foot - newKnee).normalized, knee, newKnee).Write(Rows, row + 3);
            new Move(Vector3.zero, ankle, foot).Write(Rows, row + 6);
        }

        /// <summary>A point that moves with a part, both seen from the spot the body stands on.</summary>
        /// <param name="place">As <see cref="Solve"/> said.</param>
        public Vector3 Moved(int place, int part, Vector3 point)
        {
            int row = (place - 1) * RowsPerBody + part * 3;
            var p = new Vector4(point.x, point.y, point.z, 1f);
            return new Vector3(Vector4.Dot(Rows[row], p), Vector4.Dot(Rows[row + 1], p), Vector4.Dot(Rows[row + 2], p));
        }

        /// <summary>A turn about a point that is itself moved.</summary>
        private readonly struct Move
        {
            private readonly float _xx, _xy, _xz, _yx, _yy, _yz, _zx, _zy, _zz, _x, _y, _z;

            /// <param name="turn">Along the axis, as long as the angle in radians. Meant for less than one.</param>
            public Move(Vector3 turn, Vector3 from, Vector3 to)
            {
                float x = turn.x, y = turn.y, z = turn.z, angle = x * x + y * y + z * z;
                // sin(a) / a and (1 - cos(a)) / a², without the root and the two functions.
                float a = 1f - angle * (1f / 6f - angle * (1f / 120f)), b = 0.5f - angle * (1f / 24f - angle * (1f / 720f));
                (_xx, _xy, _xz) = (1f - b * (y * y + z * z), b * x * y - a * z, b * x * z + a * y);
                (_yx, _yy, _yz) = (b * x * y + a * z, 1f - b * (x * x + z * z), b * y * z - a * x);
                (_zx, _zy, _zz) = (b * x * z - a * y, b * y * z + a * x, 1f - b * (x * x + y * y));
                _x = to.x - _xx * from.x - _xy * from.y - _xz * from.z;
                _y = to.y - _yx * from.x - _yy * from.y - _yz * from.z;
                _z = to.z - _zx * from.x - _zy * from.y - _zz * from.z;
            }

            /// <summary>The shortest turn from one direction to another; both have the length 1.</summary>
            public Move(Vector3 was, Vector3 now, Vector3 from, Vector3 to)
            {
                Vector3 c = Vector3.Cross(was, now);
                float d = Vector3.Dot(was, now), k = 1f / Mathf.Max(0.01f, 1f + d);
                (_xx, _xy, _xz) = (d + k * c.x * c.x, k * c.x * c.y - c.z, k * c.x * c.z + c.y);
                (_yx, _yy, _yz) = (k * c.x * c.y + c.z, d + k * c.y * c.y, k * c.y * c.z - c.x);
                (_zx, _zy, _zz) = (k * c.x * c.z - c.y, k * c.y * c.z + c.x, d + k * c.z * c.z);
                _x = to.x - _xx * from.x - _xy * from.y - _xz * from.z;
                _y = to.y - _yx * from.x - _yy * from.y - _yz * from.z;
                _z = to.z - _zx * from.x - _zy * from.y - _zz * from.z;
            }

            public Vector3 Of(Vector3 p) => new Vector3(_xx * p.x + _xy * p.y + _xz * p.z + _x, _yx * p.x + _yy * p.y + _yz * p.z + _y, _zx * p.x + _zy * p.y + _zz * p.z + _z);

            public void Write(Vector4[] rows, int at)
            {
                rows[at] = new Vector4(_xx, _xy, _xz, _x);
                rows[at + 1] = new Vector4(_yx, _yy, _yz, _y);
                rows[at + 2] = new Vector4(_zx, _zy, _zz, _z);
            }
        }

        /// <summary>A damped spring, worked out exactly: a slow frame changes the number of pictures and nothing else.</summary>
        private struct Spring
        {
            private readonly float _beat, _fade, _pull, _kick;
            private float _stay, _go, _back, _keep;

            public Spring(float perSecond, float damping)
            {
                float rest = Mathf.Sqrt(1f - damping * damping);
                (_beat, _fade, _pull) = (perSecond * rest, perSecond * damping, perSecond * perSecond);
                // The speed that takes it from rest to 1 and no further.
                _kick = perSecond * Mathf.Exp(damping / rest * Mathf.Acos(damping));
                (_stay, _go, _back, _keep) = (1f, 0f, 0f, 1f);
            }

            public void Over(float dt)
            {
                float left = Mathf.Exp(-_fade * dt), sin = left * Mathf.Sin(_beat * dt) / _beat, cos = left * Mathf.Cos(_beat * dt);
                (_stay, _go, _back, _keep) = (cos + _fade * sin, sin, -_pull * sin, cos - _fade * sin);
            }

            /// <summary>Returns how much there is left of it.</summary>
            public float Step(ref Swing swing)
            {
                float x = swing.X, z = swing.Z;
                swing.X = x * _stay + swing.FastX * _go;
                swing.Z = z * _stay + swing.FastZ * _go;
                swing.FastX = x * _back + swing.FastX * _keep;
                swing.FastZ = z * _back + swing.FastZ * _keep;
                return swing.X * swing.X + swing.Z * swing.Z + (swing.FastX * swing.FastX + swing.FastZ * swing.FastZ) / (_kick * _kick);
            }

            /// <summary>One hit after another adds up, but not beyond "most".</summary>
            public void Push(ref Swing swing, float x, float z, float most)
            {
                swing.FastX += x * _kick;
                swing.FastZ += z * _kick;
                float fast = swing.FastX * swing.FastX + swing.FastZ * swing.FastZ, room = Mathf.Max(0f, most * most - swing.X * swing.X - swing.Z * swing.Z) * _kick * _kick;
                if (fast <= room) return;
                float less = Mathf.Sqrt(room / fast);
                swing.FastX *= less;
                swing.FastZ *= less;
            }
        }
    }
}
