using System;
using GameZombie.Client;
using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Editor
{
    /// <summary>What a first-person pose covers of a 1920 x 1080 picture.</summary>
    [Serializable]
    public sealed class ViewModelReport
    {
        public string weapon, pose;
        /// <summary>Percent of the picture, and of the box in its middle that is 30 % wide and 30 % high.</summary>
        public float area, middleBox;
        /// <summary>Upper edge in percent from the top of the picture, 100 = not in the picture. body: all but the muzzle and front sight.</summary>
        public float body, leftArm, rightArm;
        /// <summary>From the left edge of the hands and sleeves to the right one, percent of the width of the picture.</summary>
        public float handsWide;
        /// <summary>Percent of a circle around the middle with a radius of 6 % of the height, which is 3 degrees with the sights up.</summary>
        public float circleGun, circleHands, circleUpperHalf;
        /// <summary>Tip of the front post, pixels from the middle; visible = nothing of the gun in front of it.</summary>
        public float tipRight, tipDown;
        public bool tipVisible;
        /// <summary>Metres at the true size of the gun: nearest point in the picture (the near plane cuts at 0.086), and the longest way from the skin to a bone.</summary>
        public float nearest, stretch;
        /// <summary>Aimed shots only: seconds in which gun or hands hide what was aimed at.</summary>
        public float hiddenSeconds;
    }

    /// <summary>
    /// Draws a posed view model into a depth buffer on the CPU and counts. It needs no graphics device and always gives the
    /// same numbers, so the tests hold the same limits as the pictures of ViewModelPreview.
    /// </summary>
    public sealed class ViewModelMeasure
    {
        private const int Width = 1920, Height = 1080;
        private const byte Gun = 1, Front = 2, Left = 3, Right = 4;
        private const float NearPlane = 0.03f, FrameSeconds = 1f / 60f;

        private readonly float[] _depth = new float[Width * Height];
        private readonly byte[] _owner = new byte[Width * Height];
        private float _focal;

        /// <summary>view: a transform without a parent, where the eye is.</summary>
        public ViewModelReport Measure(ViewModelRig rig, in ViewModelPose pose, Transform view, float fieldOfView, float aim)
        {
            Vector3 shrink = Draw(rig, pose, view, fieldOfView, aim);
            var report = new ViewModelReport { body = 100f, leftArm = 100f, rightArm = 100f, nearest = float.MaxValue };
            int all = 0, box = 0, circle = 0, gun = 0, hands = 0, upper = 0, handsFrom = Width, handsTo = 0;
            float radius = Height * 0.06f;
            for (int y = 0; y < Height; y++)
                for (int x = 0; x < Width; x++)
                {
                    int at = y * Width + x;
                    byte owner = _owner[at];
                    float right = x + 0.5f - Width * 0.5f, down = y + 0.5f - Height * 0.5f;
                    bool near = right * right + down * down < radius * radius;
                    if (near) circle++;
                    if (owner == 0) continue;
                    all++;
                    report.nearest = Mathf.Min(report.nearest, _depth[at] / shrink.z);
                    float height = y * 100f / Height;
                    if (owner != Front) report.body = Mathf.Min(report.body, height);
                    if (owner == Left) report.leftArm = Mathf.Min(report.leftArm, height);
                    if (owner == Right) report.rightArm = Mathf.Min(report.rightArm, height);
                    if (owner >= Left)
                    {
                        handsFrom = Mathf.Min(handsFrom, x);
                        handsTo = Mathf.Max(handsTo, x + 1);
                    }
                    if (Mathf.Abs(right) < Width * 0.15f && Mathf.Abs(down) < Height * 0.15f) box++;
                    if (!near) continue;
                    if (owner >= Left) hands++; else gun++;
                    if (down < -4f) upper++;
                }
            report.area = all * 100f / (Width * Height);
            report.handsWide = Mathf.Max(0, handsTo - handsFrom) * 100f / Width;
            report.middleBox = box * 100f / (Width * 0.3f * Height * 0.3f);
            report.circleGun = gun * 100f / circle;
            report.circleHands = hands * 100f / circle;
            report.circleUpperHalf = upper * 200f / circle;

            Vector3 tip = Quaternion.Inverse(view.rotation) * (rig.transform.Find(WeaponArtBuilder.FrontSight).position - view.position);
            report.tipRight = _focal * tip.x / tip.z;
            report.tipDown = -_focal * tip.y / tip.z;
            int column = Mathf.FloorToInt(Width * 0.5f + report.tipRight), row = Mathf.FloorToInt(Height * 0.5f + report.tipDown) + 3;
            report.tipVisible = column >= 0 && column < Width && row >= 0 && row < Height && Mathf.Abs(_depth[row * Width + column] - tip.z) < 0.03f * shrink.z;
            report.stretch = Stretch(rig, view, shrink);
            return report;
        }

        /// <summary>
        /// Fires one aimed shot and follows the picture until the view has settled: for how long more than a tenth of what lay
        /// just above the sights is covered. The view climbs and sinks back as in WeaponSystem and FirstPersonCamera.
        /// </summary>
        public float HiddenSeconds(ViewModelRig rig, WeaponConfig weapon, GameFeelConfig feel, Transform view, out float highest)
        {
            var kick = new WeaponViewModel.Spring();
            var turn = new WeaponViewModel.Spring();
            WeaponViewModel.Throw(rig, feel.weaponKickback, 1f, Vector3.one, ref kick, ref turn);
            float recoil = weapon.recoilPitch * weapon.recoilAdsMultiplier, climb = 0f, hidden = 0f, magnification = rig.Magnification(feel.adsFieldOfView, 1f);
            highest = 0f;
            for (float t = 0f; t < 1.2f; t += FrameSeconds)
            {
                recoil = Mathf.MoveTowards(recoil, 0f, weapon.recoilRecoverySpeed * FrameSeconds);
                climb = Mathf.Lerp(climb, recoil, 1f - Mathf.Exp(-45f * FrameSeconds));
                for (int i = 0; i < 4; i++) WeaponViewModel.StepKick(ref kick, ref turn, FrameSeconds * 0.25f);
                ViewModelPose pose = Shot(rig, kick, turn, climb, magnification);
                Draw(rig, pose, view, feel.adsFieldOfView, 1f);

                // What was in the middle of the picture before the shot is now below it.
                float mark = _focal * Mathf.Tan(climb * Mathf.Deg2Rad), radius = Height * 0.06f;
                int circle = 0, covered = 0;
                for (int y = Mathf.FloorToInt(Height * 0.5f + mark - radius); y < Height * 0.5f + mark - 4f; y++)
                    for (int x = Mathf.FloorToInt(Width * 0.5f - radius); x < Width * 0.5f + radius; x++)
                    {
                        float right = x + 0.5f - Width * 0.5f, down = y + 0.5f - Height * 0.5f - mark;
                        if (right * right + down * down >= radius * radius) continue;
                        circle++;
                        if (_owner[y * Width + x] != 0) covered++;
                    }
                float share = covered / (float)circle;
                highest = Mathf.Max(highest, share * 100f);
                if (share > 0.1f) hidden += FrameSeconds;
            }
            return hidden;
        }

        public static ViewModelPose HipPose(ViewModelRig rig)
        {
            ViewModelPose pose = ViewModelPose.At(rig.HipPosition, rig.HipRotation);
            pose.MagazineShown = !rig.ShellByShell;
            return pose;
        }

        public static ViewModelPose AimPose(ViewModelRig rig)
        {
            ViewModelPose pose = ViewModelPose.At(rig.AimPosition, rig.AimRotation);
            pose.MagazineShown = !rig.ShellByShell;
            pose.LeftShift = rig.AimLeftShift;
            return pose;
        }

        /// <summary>t runs from 0 to 1 over the reload, or over one shell of a tube gun.</summary>
        public static ViewModelPose ReloadPose(ViewModelRig rig, WeaponConfig weapon, float t)
        {
            ViewModelPose pose = HipPose(rig);
            float left = (rig.ShellByShell ? weapon.reloadPerShellSeconds : weapon.reloadSeconds) * (1f - t);
            if (rig.ShellByShell) WeaponViewModel.LoadShell(rig, left, weapon, ref pose);
            else WeaponViewModel.ChangeMagazine(rig, t, false, ref pose);
            pose.Position += rig.ReloadShift * WeaponViewModel.ReloadCloseness(rig, left, weapon);
            return pose;
        }

        /// <summary>The aimed gun shortly after a shot.</summary>
        internal static ViewModelPose Shot(ViewModelRig rig, in WeaponViewModel.Spring kick, in WeaponViewModel.Spring turn, float climb, float magnification)
        {
            Quaternion stay = WeaponViewModel.Stay(rig, new Vector2(-climb, 0f), 1f, magnification);
            ViewModelPose pose = AimPose(rig);
            pose.Position = stay * (pose.Position + kick.Value);
            pose.Rotation = stay * pose.Rotation * Quaternion.Euler(turn.Value);
            return pose;
        }

        /// <summary>Returns how much smaller than life the model is drawn along each axis of the view.</summary>
        private Vector3 Draw(ViewModelRig rig, in ViewModelPose pose, Transform view, float fieldOfView, float aim)
        {
            WeaponViewModel.Draw(rig, pose, view, rig.Magnification(fieldOfView, aim));
            _focal = Height * 0.5f / Mathf.Tan(fieldOfView * 0.5f * Mathf.Deg2Rad);
            Array.Fill(_depth, float.MaxValue);
            Array.Clear(_owner, 0, _owner.Length);
            Matrix4x4 toEye = Matrix4x4.TRS(view.position, view.rotation, Vector3.one).inverse;

            float front = rig.transform.Find(WeaponArtBuilder.FrontSight).localPosition.z - 0.035f;
            Matrix4x4 toGun = rig.transform.worldToLocalMatrix;
            foreach (MeshFilter part in rig.GetComponentsInChildren<MeshFilter>())
            {
                Matrix4x4 place = toEye * part.transform.localToWorldMatrix, inGun = toGun * part.transform.localToWorldMatrix;
                Vector3[] points = part.sharedMesh.vertices;
                var owners = new byte[points.Length];
                for (int i = 0; i < points.Length; i++)
                {
                    owners[i] = inGun.MultiplyPoint3x4(points[i]).z > front ? Front : Gun;
                    points[i] = place.MultiplyPoint3x4(points[i]);
                }
                Fill(points, part.sharedMesh.triangles, owners);
            }
            Vector3[] skin = Skin(rig, toEye, out byte[] sides);
            Fill(skin, rig.GetComponentInChildren<SkinnedMeshRenderer>().sharedMesh.triangles, sides);
            return view.localScale;
        }

        private static Vector3[] Skin(ViewModelRig rig, Matrix4x4 toEye, out byte[] sides)
        {
            var skin = rig.GetComponentInChildren<SkinnedMeshRenderer>();
            Mesh mesh = skin.sharedMesh;
            Transform[] bones = skin.bones;
            Matrix4x4[] places = mesh.bindposes;
            for (int i = 0; i < places.Length; i++) places[i] = toEye * bones[i].localToWorldMatrix * places[i];
            Vector3[] points = mesh.vertices;
            BoneWeight[] weights = mesh.boneWeights;
            sides = new byte[points.Length];
            for (int i = 0; i < points.Length; i++)
            {
                Vector3 p = points[i];
                BoneWeight w = weights[i];
                sides[i] = bones[w.boneIndex0].name.Contains(".L") ? Left : Right;
                points[i] = places[w.boneIndex0].MultiplyPoint3x4(p) * w.weight0 + places[w.boneIndex1].MultiplyPoint3x4(p) * w.weight1
                            + places[w.boneIndex2].MultiplyPoint3x4(p) * w.weight2 + places[w.boneIndex3].MultiplyPoint3x4(p) * w.weight3;
            }
            return points;
        }

        /// <summary>A skin point far from every bone means that weights or bones tear the arm apart.</summary>
        private static float Stretch(ViewModelRig rig, Transform view, Vector3 shrink)
        {
            Matrix4x4 toEye = Matrix4x4.TRS(view.position, view.rotation, Vector3.one).inverse;
            Vector3[] points = Skin(rig, toEye, out _);
            Transform[] bones = rig.GetComponentInChildren<SkinnedMeshRenderer>().bones;
            var from = new Vector3[bones.Length];
            var to = new Vector3[bones.Length];
            Vector3 True(Vector3 p) => new Vector3(p.x / shrink.x, p.y / shrink.y, p.z / shrink.z);
            for (int i = 0; i < bones.Length; i++)
            {
                to[i] = True(toEye.MultiplyPoint3x4(bones[i].position));
                from[i] = Array.IndexOf(bones, bones[i].parent) >= 0 ? True(toEye.MultiplyPoint3x4(bones[i].parent.position)) : to[i];
            }
            float most = 0f;
            foreach (Vector3 point in points)
            {
                Vector3 p = True(point);
                float nearest = float.MaxValue;
                for (int i = 0; i < bones.Length; i++)
                {
                    Vector3 way = to[i] - from[i];
                    float t = Mathf.Clamp01(Vector3.Dot(p - from[i], way) / Mathf.Max(way.sqrMagnitude, 1e-9f));
                    nearest = Mathf.Min(nearest, (p - from[i] - way * t).sqrMagnitude);
                }
                most = Mathf.Max(most, nearest);
            }
            return Mathf.Sqrt(most);
        }

        // -------------------------------------------------------------------------------------------- triangles

        private readonly Vector3[] _cut = new Vector3[4];

        private void Fill(Vector3[] points, int[] triangles, byte[] owners)
        {
            for (int i = 0; i < triangles.Length; i += 3)
            {
                Vector3 a = points[triangles[i]], b = points[triangles[i + 1]], c = points[triangles[i + 2]];
                int count = Clip(a, b, c);
                for (int k = 2; k < count; k++) Triangle(_cut[0], _cut[k - 1], _cut[k], owners[triangles[i]]);
            }
        }

        /// <summary>The part of a triangle beyond the near plane.</summary>
        private int Clip(Vector3 a, Vector3 b, Vector3 c)
        {
            if (a.z >= NearPlane && b.z >= NearPlane && c.z >= NearPlane)
            {
                _cut[0] = a;
                _cut[1] = b;
                _cut[2] = c;
                return 3;
            }
            int count = 0;
            Vector3 last = c;
            foreach (Vector3 next in new[] { a, b, c })
            {
                if (last.z >= NearPlane != next.z >= NearPlane) _cut[count++] = Vector3.Lerp(last, next, (NearPlane - last.z) / (next.z - last.z));
                if (next.z >= NearPlane) _cut[count++] = next;
                last = next;
            }
            return count;
        }

        private void Triangle(Vector3 a, Vector3 b, Vector3 c, byte owner)
        {
            Vector2 p = Screen(a), q = Screen(b), r = Screen(c);
            float area = (q.x - p.x) * (r.y - p.y) - (q.y - p.y) * (r.x - p.x);
            if (Mathf.Abs(area) < 1e-6f) return;
            int left = Mathf.Max(0, Mathf.CeilToInt(Mathf.Min(p.x, Mathf.Min(q.x, r.x)) - 0.5f)), right = Mathf.Min(Width - 1, Mathf.FloorToInt(Mathf.Max(p.x, Mathf.Max(q.x, r.x)) - 0.5f));
            int top = Mathf.Max(0, Mathf.CeilToInt(Mathf.Min(p.y, Mathf.Min(q.y, r.y)) - 0.5f)), bottom = Mathf.Min(Height - 1, Mathf.FloorToInt(Mathf.Max(p.y, Mathf.Max(q.y, r.y)) - 0.5f));
            float ia = 1f / a.z, ib = 1f / b.z, ic = 1f / c.z;
            for (int y = top; y <= bottom; y++)
                for (int x = left; x <= right; x++)
                {
                    float px = x + 0.5f, py = y + 0.5f;
                    float u = ((q.x - px) * (r.y - py) - (q.y - py) * (r.x - px)) / area, v = ((r.x - px) * (p.y - py) - (r.y - py) * (p.x - px)) / area, w = 1f - u - v;
                    if (u < 0f || v < 0f || w < 0f) continue;
                    float depth = 1f / (u * ia + v * ib + w * ic);
                    int at = y * Width + x;
                    if (depth >= _depth[at]) continue;
                    _depth[at] = depth;
                    _owner[at] = owner;
                }
        }

        private Vector2 Screen(Vector3 p) => new Vector2(Width * 0.5f + _focal * p.x / p.z, Height * 0.5f - _focal * p.y / p.z);
    }
}
