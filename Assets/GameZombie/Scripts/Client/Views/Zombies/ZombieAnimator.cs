using System;
using System.Collections.Generic;
using System.Linq;
using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>
    /// Decides what each body looks like this frame: clip, phase, mix, flinch, blood, and the corpses. Living zombies use
    /// the slots of the simulation, corpses the slots after them. Reads the match, never changes it.
    /// </summary>
    internal sealed class ZombieAnimator
    {
        // Same layout as in CS_ZombiePalette and GZ_ZombieSkinning. Jerk.w: which matrices of ZombieFlinch, from 1 on; 0 for none.
        public struct Pose { public Vector3 Position; public float Yaw; public Vector4 ClipA, ClipB, Jerk; public const int Size = 64; }
        public struct Look { public Vector4 Tint, State; public const int Size = 32; }

        private const float AttackHoldSeconds = 0.35f;
        /// <summary>The clip of somebody who was pushed is this much faster than it was made, and a push is remembered for so long.</summary>
        private const float StaggerRate = 1.15f, PushSeconds = 0.25f;
        /// <summary>Metres from one step of the simulation to the next that only a push can explain.</summary>
        private const float PushStep = 0.12f, ThrownSpeed = 3f;
        /// <summary>A shove reaches this far, with something for the way he walked in the meantime.</summary>
        private const float ShoveRadius = 2.4f;
        private const float CorpseDrag = 7f;
        /// <summary>How fast a dying one turns round to where he is going to lie, and how fast he has to run to stumble on.</summary>
        private const float FallTurn = 8f, Stumbles = 2.4f;
        // Shares of a horde in twentieths. Everybody has one of five tempers and keeps it, whether it stands, walks, hurries or runs:
        // arms out, slack, bent over, one arm out, twitching. Only the first few stretch out both arms.
        private static readonly int[] Tempers = { 3, 6, 11, 15, 20 };
        // The same for those within reach of their prey, in the order of the motions from CrowdReachLeft on. The last one uses both hands.
        private static readonly int[] Crowd = { 4, 8, 11, 14, 16, 18, 20 };
        /// <summary>How each temper goes round its prey: one hand after it, stooped, or only staring.</summary>
        private static readonly int[] Prowls = { 0, 2, 1, 0, 2 };
        /// <summary>Whoever hunts and cannot get on so near to its prey reaches for it; a little further away it does not stop at once.</summary>
        internal const float CrowdRadius = 3f, CrowdLeaves = 3.6f;
        /// <summary>So close together two of them never stand alike, as long as there is a choice.</summary>
        internal const float Beside = 1.6f;
        /// <summary>Faster than this nobody can go sideways without his feet sliding, so he turns the way he walks; back again a little slower.</summary>
        private const float SidewaysSpeed = 0.75f, SidewaysAgain = 0.55f;
        // Width of the slow, normal and fast variant, so speed can be read from the silhouette.
        private static readonly float[] VariantWidth = { 1.12f, 1f, 0.92f };
        // Bodies per variant: heavy ones are slow, light ones fast. Indices into the assets.
        private static readonly int[][] VariantBodies = { new[] { 0, 1 }, new[] { 0, 1, 2, 3 }, new[] { 2, 3 } };
        private static readonly Color[] Tints =
        {
            new Color(1f, 1f, 1f), new Color(0.72f, 0.78f, 0.92f), new Color(0.86f, 0.78f, 0.66f), new Color(0.6f, 0.78f, 0.62f),
            new Color(0.55f, 0.55f, 0.58f), new Color(0.92f, 0.94f, 0.74f), new Color(0.46f, 0.64f, 0.74f)
        };

        /// <summary>A body that stands in one of its own poses instead of a clip.</summary>
        private const ZombieMotion Statue = ZombieMotion.Count;
        private static readonly string[] s_joints = { "Spine", "Spine1", "Spine2", "Neck", "L UpperArm", "R UpperArm", "L Thigh", "L Calf", "R Thigh", "R Calf" };
        private static readonly ZombieClip StatueClip = new ZombieClip { Name = "Statue", Count = 1, FramesPerSecond = 1f, ContactTime = -1f };
        private const float CrackOpen = 0.85f, CrackHealed = 0.4f, LampsDieSeconds = 0.7f;
        /// <summary>Second in its clip at which the foot of the showman comes down.</summary>
        private const float StompLands = 0.7f;
        /// <summary>Seconds after a discharge and after a sweep in which the body still finishes the blow, standing and once it has to walk on.</summary>
        private const float DischargeSeconds = 0.6f, DischargeAtLeast = 0.3f, SweepSeconds = 1.1f, SweepAtLeast = 0.66f;

        private struct Layer { public ZombieMotion Motion; public float Time; }

        private struct Body
        {
            public Vector3 Position, Velocity;
            /// <summary>Which way it was pushed last, and for how long that still counts.</summary>
            public Vector3 Push;
            public float PushLeft;
            public float Yaw, Speed, Aside, Width, FlashLeft, Blood, Mix, MixSeconds, HoldLeft;
            public ZombieFlinch.State Flinch;
            public Layer Now, Before;
            public int Asset;
            public ZombieHeadwear Headwear;
            public uint Seed;
            public byte Variant, Tint, Outfit;
            /// <summary>How often it has come to a stop before its prey: after each blow it waits in another way.</summary>
            public byte Stops;
            /// <summary>How long it had been staggering in the last frame.</summary>
            public float StaggerTime;
            public ushort Generation;
            // Corpses only: seconds since the kill; a negative age holds the pose for a moment before the fall.
            public float Age, FallYaw, FallRate;
            public bool Known, Fresh, Thrown;
            // Special zombies only.
            public SpecialKind Kind;
            public SpecialPhase Phase;
            public byte Pose;
            /// <summary>How far the shell is cracked, or how much power the lamps still have.</summary>
            public float Power;
            /// <summary>How near the cable thief is to his discharge, 0 to 1.</summary>
            public float Charge;
            public float Clock;
        }

        private readonly ZombieAnimationAsset[] _assets;
        // Per body: where its own rows begin, and where the rows of the clips it uses begin.
        private readonly int[] _firstFrame, _firstClipFrame;
        /// <summary>From special_guard.json, torchLens; the feet as every Rocketbox adult stands.</summary>
        private static readonly Vector3 TorchLens = new Vector3(-0.5718f, 0.9652f, 0.208f), TorchWay = new Vector3(0.3078f, 0.0941f, 0.9468f), RestFoot = new Vector3(-0.1f, 0.03f, 0.06f), Skull = new Vector3(0f, 1.66f, 0f);
        private readonly int _leftFoot, _rightFoot, _leftHand;
        /// <summary>The bones of <see cref="ZombieFlinch.Joints"/>, without the skull, and to which of its parts each bone belongs.</summary>
        private readonly int[] _joints, _parts;
        private readonly ZombieFlinch _flinch = new ZombieFlinch();
        /// <summary>For <see cref="OnBone"/>.</summary>
        public readonly int LeftHand, RightHand, Chest, Belly, Head;
        private readonly int _ordinary;
        private readonly GameFeelConfig _feel;
        private readonly Body[] _bodies;
        private readonly int _living;
        private int _nextCorpse;
        private float _freezeReadyAt;
        private IMatchView _view;

        public readonly Pose[] Poses;
        public readonly Look[] Looks;
        /// <summary>For the bodies that flinch in this frame: which matrix each bone takes, and all of them.</summary>
        public int[] Parts => _parts;
        public ZombieFlinch Flinches => _flinch;

        public int SlotCount => _bodies.Length;
        public int LivingCount => _living;
        /// <summary>"Reduce flashes" makes the flash of a hit zombie weaker.</summary>
        public float FlashScale { get; set; } = 1f;
        /// <summary>Share of the blood on bodies that is shown.</summary>
        public float BloodScale { get; set; } = 1f;

        /// <summary>For measuring: the dead do not dissolve, the next ones take their places.</summary>
        public bool KeepCorpses { get; set; }

        /// <summary>How many dead lie there in the last frame.</summary>
        public int CorpseCount
        {
            get
            {
                int count = 0;
                for (int slot = _living; slot < _bodies.Length; slot++)
                    if (_bodies[slot].Known) count++;
                return count;
            }
        }

        /// <param name="ordinary">So many bodies at the front are for ordinary zombies, the rest is in the order of SpecialBody.</param>
        public ZombieAnimator(ZombieAnimationAsset[] assets, int ordinary, GameFeelConfig feel, int living, int corpses)
        {
            _assets = assets;
            _ordinary = ordinary;
            _feel = feel;
            _living = living;
            _bodies = new Body[living + Mathf.Max(1, corpses)];
            Poses = new Pose[_bodies.Length];
            Looks = new Look[_bodies.Length];
            _firstFrame = new int[assets.Length];
            for (int i = 1; i < assets.Length; i++) _firstFrame[i] = _firstFrame[i - 1] + assets[i - 1].FrameCount;
            _leftFoot = Array.IndexOf(assets[0].BoneNames, "Bip01 L Foot");
            _rightFoot = Array.IndexOf(assets[0].BoneNames, "Bip01 R Foot");
            _leftHand = LeftHand = Array.IndexOf(assets[0].BoneNames, SpecialLayout.LeftHand);
            RightHand = Array.IndexOf(assets[0].BoneNames, SpecialLayout.RightHand);
            Chest = Array.IndexOf(assets[0].BoneNames, SpecialLayout.Chest);
            Belly = Array.IndexOf(assets[0].BoneNames, SpecialLayout.Belly);
            Head = Array.IndexOf(assets[0].BoneNames, SpecialLayout.Head);
            _joints = Array.ConvertAll(s_joints, name => Array.IndexOf(assets[0].BoneNames, "Bip01 " + name));
            _parts = Array.ConvertAll(assets[0].BoneNames, ZombieFlinch.PartOf);
            if (assets.Any(asset => asset.Motions.BoneRest.Length != _parts.Length)) throw new ArgumentException("The bodies are out of date: run GameZombie/Bake Zombies.");
            if (_joints.Contains(-1) || _leftFoot < 0 || _rightFoot < 0 || _leftHand < 0 || RightHand < 0 || Chest < 0 || Belly < 0 || Head < 0) throw new ArgumentException("The bodies have no Rocketbox skeleton.");
            _firstClipFrame = Array.ConvertAll(assets, asset => _firstFrame[Array.IndexOf(assets, asset.Motions)]);
        }

        /// <summary>
        /// Where a point of the body is now: the same sum as in CS_ZombiePalette. rest: in metres in the pose the body was made in.
        /// </summary>
        public Vector3 OnBone(int slot, int bone, Vector3 rest)
        {
            ref readonly Pose pose = ref Poses[slot];
            int asset = _bodies[slot].Asset;
            Vector3 at = Vector3.Lerp(Row(asset, pose.ClipB.x, bone, rest), Row(asset, pose.ClipB.y, bone, rest), pose.ClipB.z);
            if (pose.ClipA.w < 1f) at = Vector3.Lerp(Vector3.Lerp(Row(asset, pose.ClipA.x, bone, rest), Row(asset, pose.ClipA.y, bone, rest), pose.ClipA.z), at, pose.ClipA.w);
            at = Quaternion.Euler(0f, _bodies[slot].Yaw, 0f) * new Vector3(at.x * pose.ClipB.w, at.y, at.z * pose.ClipB.w);
            return pose.Position + (pose.Jerk.w > 0f ? _flinch.Moved((int)pose.Jerk.w, _parts[bone], at) : at);
        }

        /// <summary>The front of both eyeballs and the way they look. Measured on all bodies: their faces are the same to 3 mm.</summary>
        public void Eyes(int slot, out Vector3 left, out Vector3 right, out Vector3 way)
        {
            Vector3 skull = _assets[_bodies[slot].Asset].Motions.BoneRest[Head];
            left = OnBone(slot, Head, skull + new Vector3(-0.032f, 0.096f, 0.1035f));
            right = OnBone(slot, Head, skull + new Vector3(0.032f, 0.096f, 0.1035f));
            way = OnBone(slot, Head, skull + new Vector3(0f, 0.096f, 1.1035f)) - (left + right) * 0.5f;
        }

        /// <summary>The rows of a body in which a frame of the shared buffer is, and where it begins in them.</summary>
        private (Vector4[] Rows, int First) Find(int asset, float frame)
        {
            ZombieAnimationAsset motions = _assets[asset].Motions;
            int first = (int)frame - _firstClipFrame[asset], perFrame = _parts.Length * 3;
            Vector4[] rows = motions.Rows;
            // A pose of its own instead of a clip.
            if (first < 0 || first * perFrame >= rows.Length) (first, rows) = ((int)frame - _firstFrame[asset], _assets[asset].Rows);
            return (rows, first * perFrame);
        }

        private Vector3 Row(int asset, float frame, int bone, Vector3 rest)
        {
            (Vector4[] rows, int row) = Find(asset, frame);
            row += bone * 3;
            var point = new Vector4(rest.x, rest.y, rest.z, 1f);
            return new Vector3(Vector4.Dot(rows[row], point), Vector4.Dot(rows[row + 1], point), Vector4.Dot(rows[row + 2], point));
        }

        public bool IsShown(int slot) => _bodies[slot].Known;
        public Vector3 Position(int slot) => _bodies[slot].Position;
        public float Yaw(int slot) => _bodies[slot].Yaw;
        public int Asset(int slot) => _bodies[slot].Asset;
        public int Outfit(int slot) => _bodies[slot].Outfit;
        public ZombieMotion Motion(int slot) => _bodies[slot].Now.Motion;
        public bool IsSpecial(int slot) => _bodies[slot].Kind != SpecialKind.None;
        /// <summary>The patch of ground it darkens. It grows while a corpse falls and fades with it.</summary>
        public ContactShadows.Mark GroundMark(int slot)
        {
            ref readonly Body body = ref _bodies[slot];
            if (slot < _living)
            {
                ContactShadows.Mark mark = ContactShadows.MarkOf(body.Position, body.Yaw, body.Speed, 0f, 0f, 1f);
                // Under the feet: whoever leans forward has them well behind his head, and it is the head that stands on the spot.
                Vector3 left = OnBone(slot, _leftFoot, RestFoot), right = OnBone(slot, _rightFoot, new Vector3(-RestFoot.x, RestFoot.y, RestFoot.z)), between = (left + right) * 0.5f;
                mark.Center = new Vector3(between.x, body.Position.y, between.z);
                float apart = Mathf.Abs(Vector3.Dot(left - right, Quaternion.Euler(0f, body.Yaw, 0f) * Vector3.forward));
                mark.Length = mark.Width * 0.8f + apart;
                if (body.Kind == SpecialKind.Showman) (mark.Width, mark.Length) = (mark.Width * BossLayout.BodyScale, mark.Length * BossLayout.BodyScale);
                return mark;
            }
            return ContactShadows.MarkOf(body.Position, body.Yaw, 0f, Mathf.Clamp01(body.Age * 1.6f), IsOntoTheBack(body.Now.Motion) ? -1f : 1f, Looks[slot].State.z);
        }

        public float Speed(int slot) => _bodies[slot].Speed;
        public bool IsShowman(int slot) => _bodies[slot].Known && _bodies[slot].Kind == SpecialKind.Showman;
        /// <summary>On his knees or flat, and no longer in his harness.</summary>
        public bool IsFallen(int slot) => _bodies[slot].Now.Motion == ZombieMotion.ShowmanDying;

        /// <summary>Degrees between the way a porter faces and her pole: two of her clips turn it.</summary>
        public float PoleYaw(int slot)
        {
            ref readonly Body body = ref _bodies[slot];
            float now = SpecialLayout.PoleYawAt(body.Now.Motion, body.Now.Time);
            return body.Mix >= 1f ? now : Mathf.LerpAngle(SpecialLayout.PoleYawAt(body.Before.Motion, body.Before.Time), now, body.Mix * body.Mix * (3f - 2f * body.Mix));
        }

        /// <summary>Seconds since her baskets began to fly around her, -1 when they do not.</summary>
        public float SweepTime(int slot) => _bodies[slot].Now.Motion == ZombieMotion.PorterSweep ? _bodies[slot].Now.Time : -1f;

        /// <summary>The lens of the torch in the left hand of a guard and where it shines. It swings with the clip.</summary>
        public void Torch(int slot, out Vector3 from, out Quaternion turn)
        {
            from = OnBone(slot, _leftHand, TorchLens);
            Vector3 way = OnBone(slot, _leftHand, TorchLens + TorchWay) - from;
            // Where the torch points, but always a little at the ground: a beam into the sky says nothing.
            float flat = new Vector2(way.x, way.z).magnitude;
            way.y = Mathf.Min(way.y, -0.1f * flat);
            turn = way.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(way) : Quaternion.Euler(6f, _bodies[slot].Yaw, 0f);
        }

        public Vector3 Lamps(int slot) => LampsOf(_bodies[slot]);
        public ZombieHeadwear Headwear(int slot) => _bodies[slot].Headwear;

        public void Hit(in GameplayEvent e)
        {
            ref Body body = ref _bodies[e.TargetId];
            // A shell neither bleeds nor flinches.
            bool shell = IsShell(body);
            body.FlashLeft = _feel.hitFlashSeconds * (shell ? 0.3f : 1f);
            if (shell) return;
            body.Blood = Mathf.Min(0.42f, body.Blood + 0.06f);
            Flinch(e);
        }

        /// <summary>The body gives way to a hit, also to the one that kills it.</summary>
        public void Flinch(in GameplayEvent e)
        {
            ref Body body = ref _bodies[e.TargetId];
            if (IsShell(body)) return;
            // She stands like a rock under her load.
            if (body.Kind == SpecialKind.Porter)
            {
                _flinch.Jolt(ref body.Flinch, e.Direction, 0.1f, 0f);
                return;
            }
            WeaponConfig weapon = _view != null && e.Param2 < _view.Config.Weapons.Count ? _view.Config.Weapons[e.Param2] : null;
            float force = weapon == null || weapon.damage <= 0 ? 1f : Mathf.Clamp((float)e.Amount / weapon.damage, 0.5f, 1.4f);
            // The slow ones are heavy, the fast ones light.
            force *= body.Kind == SpecialKind.Speaker ? 0.7f : IsPlain(body) ? 0.85f + 0.15f * body.Variant : 0.9f;
            _flinch.Hit(ref body.Flinch, e.Direction, e.Position - body.Position, Ahead(body), (HitZone)e.Param, ((WeaponId)e.Param2).Like(), force);
            if (weapon == null || weapon.meleeKnockback <= 0f && ((WeaponId)e.Param2).Like() != WeaponId.Shotgun) return;
            (body.Push, body.PushLeft) = (e.Direction, PushSeconds);
        }

        /// <summary>Something hard was hit or broke: the head of whoever wears a helmet, or the whole trunk, is thrown back.</summary>
        public void Jolt(int slot, Vector3 direction, bool head = false) => _flinch.Jolt(ref _bodies[slot].Flinch, direction, head ? 0.06f : 0.18f, head ? 0.32f : 0f);

        /// <summary>A survivor shoved whoever stood before him. The match does not say whom; those he did stagger.</summary>
        public void Shoved(Vector3 from)
        {
            for (int slot = 0; slot < _living; slot++)
            {
                ref Body body = ref _bodies[slot];
                Vector3 way = body.Position - from;
                way.y = 0f;
                if (body.Known && way.sqrMagnitude < ShoveRadius * ShoveRadius) (body.Push, body.PushLeft) = (way, PushSeconds);
            }
        }

        private static bool IsShell(in Body body) => body.Kind == SpecialKind.Mannequin && body.Phase != SpecialPhase.Cracked || body.Kind == SpecialKind.Showman;

        private static Vector3 Ahead(in Body body) => new Vector3(Mathf.Sin(body.Yaw * Mathf.Deg2Rad), 0f, Mathf.Cos(body.Yaw * Mathf.Deg2Rad));

        public void Kill(int slot, Vector3 direction, float impulse, bool mayFreeze)
        {
            // The slot may already be in use again, so the corpse comes from the last drawn pose.
            if (!_bodies[slot].Known) return;
            Body corpse = _bodies[slot];
            _bodies[slot].Known = false;
            if (corpse.Kind == SpecialKind.Showman)
            {
                // He may have gone down already while the match let him live to the end of it.
                if (corpse.Now.Motion != ZombieMotion.ShowmanDying) Switch(ref corpse, ZombieMotion.ShowmanDying, 0.2f, 0f);
                corpse.Age = corpse.Now.Time;
                corpse.FallYaw = corpse.Yaw;
                corpse.FallRate = 1f;
                corpse.Fresh = true;
                Bury(corpse);
                return;
            }
            bool freeze = mayFreeze && Time.time >= _freezeReadyAt;
            if (freeze) _freezeReadyAt = Time.time + _feel.killFreezeCooldown;
            corpse.Age = freeze ? -_feel.killFreezeSeconds : 0f;
            corpse.Velocity = new Vector3(direction.x, 0f, direction.z) * impulse;
            corpse.Blood = Mathf.Min(0.48f, corpse.Blood + 0.08f);
            corpse.Fresh = true;
            // The legs fall as the clip says.
            corpse.Flinch.Knees = default;
            Vector3 own = Quaternion.Euler(0f, corpse.Yaw, 0f) * Vector3.forward;
            bool fromFront = direction.x * own.x + direction.z * own.z <= 0f, plain = IsPlain(corpse), stumbles = false;
            bool runs = corpse.Speed > Stumbles && GearOf(corpse.Now.Motion) >= 3 && HasRoom(corpse.Position + own);
            ZombieMotion fall = !plain ? fromFront ? ZombieMotion.FallBack : ZombieMotion.FallForward : FallOf(corpse.Seed, fromFront, impulse > _feel.corpseImpulse, runs, out stumbles);
            bool sinks = fall == ZombieMotion.FallSink || fall == ZombieMotion.FallSinkOther;
            // He falls the way the bullet flies and turns round for it if need be; who runs may also fall over his own feet.
            if (stumbles) corpse.Velocity = own * (corpse.Speed * 0.9f) + corpse.Velocity * 0.2f;
            corpse.FallYaw = corpse.Yaw;
            if (plain && !stumbles)
            {
                ZombieClip clip = Clip(corpse, fall);
                Vector3 lies = Row(corpse.Asset, _firstClipFrame[corpse.Asset] + clip.Start + clip.Count - 1, Head, Skull);
                corpse.FallYaw = YawTo(direction, corpse.Yaw) - YawTo(lies, 0f) + (Unit(corpse.Seed, 11) - 0.5f) * 40f;
            }
            corpse.FallRate = !plain ? 1.3f : (sinks ? 1.65f : 1.3f) * (0.88f + 0.24f * Unit(corpse.Seed, 12));
            Switch(ref corpse, fall, 0.12f, 0f);
            Bury(corpse);
        }

        /// <summary>
        /// How it goes down; half of all do the same thing with left and right changed. From the front: thrown on the back, the knees
        /// give way, or it is spun round and lands on its face; who runs may stumble on instead. From behind: on the face, or spun
        /// round onto the back. A shotgun lets nobody sink.
        /// </summary>
        internal static ZombieMotion FallOf(uint seed, bool fromFront, bool shotgun, bool runs, out bool stumbles)
        {
            float draw = Unit(seed, 9);
            stumbles = fromFront && !shotgun && runs && draw >= 0.65f;
            ZombieMotion fall = !fromFront ? draw < 0.7f ? ZombieMotion.FallForward : ZombieMotion.FallBack
                : stumbles ? ZombieMotion.FallForward
                : draw < (shotgun ? 0.75f : runs ? 0.3f : 0.4f) ? ZombieMotion.FallBack
                : draw < (shotgun ? 0f : runs ? 0.48f : 0.75f) ? ZombieMotion.FallSink : ZombieMotion.FallForward;
            return Next(fall, Unit(seed, 10) < 0.5f ? 0 : 1);
        }

        private static bool IsOntoTheBack(ZombieMotion fall) =>
            fall == ZombieMotion.FallBack || fall == ZombieMotion.FallBackOther || fall == ZombieMotion.FallSink || fall == ZombieMotion.FallSinkOther;

        /// <summary>Nobody falls through the camera of a player, or onto a survivor.</summary>
        private bool HasRoom(Vector3 at)
        {
            for (int id = 0; _view != null && id < _view.SurvivorCount; id++)
                if ((_view.Survivor(id).Position - at).sqrMagnitude < 2.2f * 2.2f) return false;
            return true;
        }

        private void Bury(in Body corpse)
        {
            _bodies[_living + _nextCorpse] = corpse;
            _nextCorpse = (_nextCorpse + 1) % (_bodies.Length - _living);
        }

        public void Update(IMatchView view, float alpha, float dt)
        {
            _view = view;
            _flinch.Begin(dt);
            ZombieConfig config = view.Config.Zombie;
            ISpecialView specials = view.Specials;
            for (int slot = 0; slot < _living; slot++)
            {
                ref readonly ZombieState zombie = ref view.Zombies.Get(slot);
                ref Body body = ref _bodies[slot];
                if (zombie.Mode == ZombieMode.Inactive)
                {
                    body.Known = false;
                    continue;
                }
                Vector3 position = Vector3.Lerp(zombie.PrevPosition, zombie.Position, alpha);
                int special = _assets.Length > _ordinary ? specials.IndexOf(slot) : -1;
                if (!body.Known || body.Generation != zombie.Generation || special >= 0 && body.Kind == SpecialKind.None)
                {
                    Appear(ref body, slot, zombie, position, view, special >= 0 ? specials.Get(special).Kind : SpecialKind.None);
                    if (special >= 0) AppearSpecial(ref body, specials.Get(special), view.Level);
                }
                float toPrey = Hunts(zombie) ? YawTo(view.Survivor(zombie.TargetSurvivorId).Position - position, zombie.Yaw) : zombie.Yaw;
                if (dt > 0f)
                {
                    Vector3 moved = position - body.Position;
                    moved.y = 0f;
                    body.Thrown = moved.sqrMagnitude > ThrownSpeed * ThrownSpeed * dt * dt;
                    body.Speed = Mathf.Lerp(body.Speed, Mathf.Min(moved.magnitude / dt, 8f), 1f - Mathf.Exp(-12f * dt));
                    float aside = moved.x * Mathf.Cos(toPrey * Mathf.Deg2Rad) - moved.z * Mathf.Sin(toPrey * Mathf.Deg2Rad);
                    body.Aside = Mathf.Lerp(body.Aside, Mathf.Clamp(aside / dt, -8f, 8f), 1f - Mathf.Exp(-6f * dt));
                }
                // The simulation turns in 60 Hz steps; easing hides them at higher frame rates. It also turns whoever waits for his turn the
                // way he walks, but one who gropes for his prey looks at it.
                bool gropes = body.Now.Motion >= ZombieMotion.CrowdReachLeft && body.Now.Motion <= ZombieMotion.CircleRight;
                body.Yaw = Mathf.LerpAngle(body.Yaw, gropes ? toPrey : zombie.Yaw, 1f - Mathf.Exp((gropes ? -9f : -20f) * dt));
                body.Position = position;
                body.PushLeft -= dt;
                float windup = config.attackWindupSeconds;
                if (special >= 0)
                {
                    ref readonly SpecialState state = ref specials.Get(special);
                    SpecialPhase was = body.Phase;
                    Follow(ref body, state, dt);
                    float own = view.Config.Specials.Of(state.Kind).windupSeconds;
                    if (own > 0f) windup = own;
                    if (state.Kind == SpecialKind.Showman)
                    {
                        Perform(ref body, view.Boss.State, view.Config.Boss.waveWarningSeconds, dt);
                        Write(slot, ref body, 1f, dt);
                        continue;
                    }
                    if (state.Kind >= SpecialKind.Cable)
                    {
                        body.Charge = Mathf.Max(CableArcs.ChargeOf(state, view.Config.Specials), Mathf.MoveTowards(body.Charge, 0f, dt * 2.5f));
                        if (ActOut(ref body, state, was, zombie, view.Config.Specials, windup, dt))
                        {
                            Write(slot, ref body, 1f, dt);
                            continue;
                        }
                    }
                    if (state.Kind == SpecialKind.Guard && zombie.Mode != ZombieMode.Stagger && state.Phase >= SpecialPhase.Patrol)
                    {
                        KeepWatch(ref body, state, windup, dt);
                        Write(slot, ref body, 1f, dt);
                        continue;
                    }
                    if (StandsStill(body, state, zombie))
                    {
                        Write(slot, ref body, 1f, dt);
                        continue;
                    }
                }
                Choose(slot, ref body, zombie, view, dt);
                Advance(ref body, zombie, windup, config.staggerSeconds, dt);
                Write(slot, ref body, 1f, dt);
            }
            for (int slot = _living; slot < _bodies.Length; slot++)
            {
                ref Body corpse = ref _bodies[slot];
                if (!corpse.Known) continue;
                corpse.Age += dt;
                corpse.Clock += dt;
                if (corpse.Kind == SpecialKind.Speaker || corpse.Kind == SpecialKind.Showman || corpse.Kind == SpecialKind.Cable) corpse.Power = Mathf.Max(0f, corpse.Power - dt / LampsDieSeconds);
                if (corpse.Age > 0f)
                {
                    corpse.Position += corpse.Velocity * dt;
                    corpse.Velocity *= Mathf.Exp(-CorpseDrag * dt);
                    corpse.Mix = Mathf.Min(1f, corpse.Mix + dt / corpse.MixSeconds);
                    corpse.Now.Time = corpse.Age * corpse.FallRate;
                    corpse.Yaw = Mathf.LerpAngle(corpse.Yaw, corpse.FallYaw, 1f - Mathf.Exp(-FallTurn * dt));
                }
                float fade = (corpse.Age - config.corpseSeconds) / Mathf.Max(0.01f, config.corpseFadeSeconds);
                // The one everybody fought for stays where he fell.
                if (KeepCorpses || corpse.Kind == SpecialKind.Showman) fade = 0f;
                if (fade >= 1f) corpse.Known = false;
                else Write(slot, ref corpse, 1f - Mathf.Clamp01(fade), dt);
            }
        }

        private void Appear(ref Body body, int slot, in ZombieState zombie, Vector3 position, IMatchView view, SpecialKind kind)
        {
            uint seed = SeedOf(slot, zombie.Generation);
            int variant = Mathf.Min(zombie.Variant, VariantBodies.Length - 1);
            int[] choices = VariantBodies[variant];
            body = new Body
            {
                Position = position, Yaw = zombie.Yaw, Speed = zombie.Speed, Variant = (byte)variant, Generation = zombie.Generation, Seed = seed,
                Asset = Mathf.Min(choices[Mix(slot, zombie.Generation) % choices.Length], _ordinary - 1), Tint = (byte)(Mix(slot, zombie.Generation) % Tints.Length), Headwear = HeadwearOf(seed), Width = VariantWidth[variant] * (0.95f + 0.1f * Unit(seed, 6)), Blood = 0.05f + 0.22f * Unit(seed, 1), Mix = 1f, MixSeconds = 1f,
                Kind = kind, Known = true, Fresh = true, Now = new Layer { Motion = ZombieMotion.Idle }
            };
            // The bodies take turns from slot to slot, and each time one comes round it wears the next outfit.
            body.Outfit = (byte)(Mix(slot, zombie.Generation) / choices.Length % _assets[body.Asset].Outfits);
            body.Now.Motion = Gait(body, zombie);
            body.Now.Time = Unit(seed, 2) * Clip(body, body.Now.Motion).Seconds;
            if (IsPlain(body) && body.Now.Motion == ZombieMotion.Idle) body.Now = Stance(slot, ref body, IsClose(body, zombie, view));
        }

        private void AppearSpecial(ref Body body, in SpecialState state, LevelData level)
        {
            body.Phase = state.Phase;
            body.Asset = _ordinary + (int)SpecialZombieArt.BodyOf(state.Kind, state.Phase);
            body.Headwear = ZombieHeadwear.None;
            body.Outfit = 0;
            // One size: it has to fit what it carries, and the real mannequins next to it.
            body.Width = 1f;
            body.Clock = Unit(body.Seed, 7) * 4f;
            body.Power = state.Kind == SpecialKind.Speaker && state.Phase != SpecialPhase.Broken || state.Kind == SpecialKind.Showman || state.Kind == SpecialKind.Guard || state.Kind == SpecialKind.Cable ? 1f : 0f;
            if (state.Kind == SpecialKind.Showman)
            {
                body.Width = BossLayout.BodyScale;
                body.Blood = 0f;
                body.Now = body.Before = new Layer { Motion = ZombieMotion.ShowmanHaul };
            }
            if (state.Kind != SpecialKind.Mannequin) return;
            body.Blood = 0f;
            body.Pose = PoseAt(level.MannequinSpots, body.Position);
            body.Now = body.Before = new Layer { Motion = Statue };
        }

        /// <summary>The match does not say how a mannequin stands, only where; the places know the rest.</summary>
        internal static byte PoseAt(IReadOnlyList<MannequinSpot> spots, Vector3 position)
        {
            byte pose = 0;
            float best = float.MaxValue;
            for (int i = 0; i < spots.Count; i++)
            {
                float distance = (spots[i].Position - position).sqrMagnitude;
                if (distance < best) (pose, best) = (spots[i].Pose, distance);
            }
            return pose;
        }

        private void Follow(ref Body body, in SpecialState state, float dt)
        {
            body.Phase = state.Phase;
            body.Asset = _ordinary + (int)SpecialZombieArt.BodyOf(state.Kind, state.Phase);
            body.Clock += dt;
            // Of these the shell does not crack and the lamps do not break.
            if (state.Kind >= SpecialKind.Guard) return;
            if (state.Kind == SpecialKind.Speaker) body.Power = state.Phase == SpecialPhase.Broken ? 0f : 1f;
            else if (state.Phase == SpecialPhase.Cracked) body.Power = Mathf.MoveTowards(body.Power, CrackOpen, dt * 7f);
            // The shell closes again, but never quite.
            else if (body.Power > CrackHealed) body.Power = Mathf.Max(CrackHealed, body.Power - dt * 1.2f);
        }

        /// <summary>A mannequin holds the very frame it was caught in. It also does when nobody looks and it has nowhere to go.</summary>
        private static bool StandsStill(in Body body, in SpecialState state, in ZombieState zombie)
        {
            if (state.Kind != SpecialKind.Mannequin || state.Phase == SpecialPhase.Windup) return false;
            return state.Phase == SpecialPhase.Dormant || state.Watchers != 0 || zombie.Mode != ZombieMode.Attack && body.Speed < 0.15f;
        }

        /// <summary>The showman does what the match says he does, not what his legs say.</summary>
        private void Perform(ref Body body, in BossState boss, float warning, float dt)
        {
            ZombieMotion now = body.Now.Motion, wanted = boss.Act == BossAct.Dying ? ZombieMotion.ShowmanDying : boss.Act == BossAct.Shorted ? ZombieMotion.ShowmanShort
                : boss.Act == BossAct.WaveWindup ? ZombieMotion.ShowmanStomp : ZombieMotion.ShowmanHaul;
            bool winds = boss.Act == BossAct.WaveWindup;
            // He straightens up again unless he has to go on.
            if (wanted == ZombieMotion.ShowmanHaul && now == ZombieMotion.ShowmanStomp && body.Speed < 1f && body.Now.Time < Clip(body, now).Seconds) wanted = now;
            if (wanted != now || winds && body.Now.Time > StompLands + 0.05f) Switch(ref body, wanted, 0.15f, 0f);
            body.Mix = Mathf.Min(1f, body.Mix + dt / body.MixSeconds);
            body.Before.Time += dt * PaceOf(body, body.Before.Motion);
            // The foot comes down in the frame in which the wave leaves.
            if (winds) body.Now.Time = StompLands * (1f - Mathf.Clamp01(boss.ActLeft / Mathf.Max(0.01f, warning)));
            else body.Now.Time += dt * PaceOf(body, body.Now.Motion);
        }

        private void KeepWatch(ref Body body, in SpecialState state, float windup, float dt)
        {
            bool whistles = state.Phase == SpecialPhase.Alerted;
            ZombieMotion wanted = whistles ? ZombieMotion.GuardWhistle : ZombieMotion.GuardPatrol;
            if (wanted != body.Now.Motion) Switch(ref body, wanted, 0.15f, 0f);
            body.Mix = Mathf.Min(1f, body.Mix + dt / body.MixSeconds);
            body.Before.Time += dt * PaceOf(body, body.Before.Motion);
            if (whistles) body.Now.Time = Mathf.Max(0f, windup - state.PhaseLeft);
            else body.Now.Time += dt * PaceOf(body, body.Now.Motion);
        }

        /// <summary>The blows of the cable thief and of the porter, and the walk of the porter as long as she has a basket. False: like anybody else.</summary>
        private bool ActOut(ref Body body, in SpecialState state, SpecialPhase was, in ZombieState zombie, SpecialConfig config, float windup, float dt)
        {
            ZombieMotion now = body.Now.Motion;
            bool cable = state.Kind == SpecialKind.Cable, dying = state.Phase == SpecialPhase.Dying;
            if (dying || state.Phase == SpecialPhase.Windup)
            {
                // The clip ends in the step in which the blow falls.
                float time = (dying ? config.dyingSeconds : windup) - state.PhaseLeft;
                // Standing she is already in the first frames of the brace, and goes on from there.
                if (now == ZombieMotion.PorterBrace) time = Mathf.Max(time, body.Now.Time);
                Play(ref body, dying ? ZombieMotion.CableDying : cable ? ZombieMotion.CableCharge : ZombieMotion.PorterBrace, 0.12f, time, dt);
                return true;
            }
            if (zombie.Mode == ZombieMode.Stagger || state.Phase == SpecialPhase.Broken) return false;
            ZombieMotion blow = cable ? ZombieMotion.CableDischarge : ZombieMotion.PorterSweep;
            if (was == SpecialPhase.Windup)
            {
                Play(ref body, blow, 0.05f, 0f, dt);
                return true;
            }
            if (now == blow && body.Now.Time < (body.Speed > 0.8f ? cable ? DischargeAtLeast : SweepAtLeast : cable ? DischargeSeconds : SweepSeconds))
            {
                Play(ref body, blow, 0f, body.Now.Time + dt, dt);
                return true;
            }
            if (cable) return false;
            // Standing she shifts her load a little: the first frames of the brace, to and fro.
            bool walks = body.Speed > (now == ZombieMotion.PorterCarry ? 0.15f : 0.25f);
            if (walks) Play(ref body, ZombieMotion.PorterCarry, 0.2f, now == ZombieMotion.PorterCarry ? body.Now.Time + dt * PaceOf(body, now) : 0f, dt);
            else Play(ref body, ZombieMotion.PorterBrace, 0.2f, 0.05f - 0.05f * Mathf.Cos(body.Clock * 1.7f), dt);
            return true;
        }

        /// <param name="time">Second in the clip, whoever decides it.</param>
        private void Play(ref Body body, ZombieMotion motion, float mix, float time, float dt)
        {
            if (body.Now.Motion != motion) Switch(ref body, motion, mix, 0f);
            body.Mix = Mathf.Min(1f, body.Mix + dt / body.MixSeconds);
            body.Before.Time += dt * PaceOf(body, body.Before.Motion);
            body.Now.Time = Mathf.Max(0f, time);
        }

        /// <summary>Unlike a gait it may stand still in the middle of a step.</summary>
        private float PaceOf(in Body body, ZombieMotion motion)
        {
            float ground = Clip(body, motion).GroundSpeed;
            return ground <= 0.05f ? 1f : Mathf.Min(2f, body.Speed / (ground * body.Width));
        }

        private Vector3 LampsOf(in Body body) =>
            (body.Kind == SpecialKind.Showman ? SpecialZombieArt.BossLamps(body.Clock, FlashScale < 1f, body.Now.Motion == ZombieMotion.ShowmanShort)
                : body.Kind == SpecialKind.Cable ? SpecialZombieArt.Copper(body.Charge, body.Clock, FlashScale < 1f)
                : body.Kind == SpecialKind.Guard ? Vector3.one : SpecialZombieArt.Lamps(body.Clock, FlashScale < 1f ? 1f : 0f)) * body.Power;

        /// <summary>Those who come together have neighbouring slots: never the same body next to itself, nor the same shade.</summary>
        private static int Mix(int slot, ushort generation) => slot + generation * 3;

        internal static uint SeedOf(int slot, ushort generation) => Hash((uint)slot * 73856093u ^ (uint)generation * 19349663u);
        internal static ZombieHeadwear HeadwearOf(uint seed) => ZombieHeadwears.Choose(Unit(seed, 5));

        private void Choose(int slot, ref Body body, in ZombieState zombie, IMatchView view, float dt)
        {
            ZombieMotion now = body.Now.Motion;
            bool strikes = now == ZombieMotion.Attack || now == ZombieMotion.AttackRight || now == ZombieMotion.AttackLunge;
            switch (zombie.Mode)
            {
                case ZombieMode.Attack:
                    // A shortened hold means the last blow has landed and this is the next one.
                    if (!strikes || body.HoldLeft < AttackHoldSeconds) Switch(ref body, IsPlain(body) ? AttackOf(body.Seed) : ZombieMotion.Attack, 0.08f, 0f);
                    body.HoldLeft = AttackHoldSeconds;
                    return;
                case ZombieMode.Stagger:
                    if (!IsPlain(body))
                    {
                        if (now != ZombieMotion.Hit) Switch(ref body, ZombieMotion.Hit, 0.06f, 0f);
                        return;
                    }
                    Vector3 pushed = zombie.Position - zombie.PrevPosition;
                    if (pushed.x * pushed.x + pushed.z * pushed.z < PushStep * PushStep) pushed = body.PushLeft > 0f ? body.Push : Vector3.zero;
                    if (Staggers(now) && zombie.ModeTime + 0.05f > body.StaggerTime)
                    {
                        // A client may see that it staggers a moment before it sees or hears of the push.
                        if (now == ZombieMotion.Hit && body.Mix < 1f && pushed != Vector3.zero) body.Now.Motion = StaggerOf(body.Seed + body.Stops, pushed, Ahead(body));
                        return;
                    }
                    if (!Staggers(now) && !body.Fresh) Plant(slot, ref body);
                    // Pushed once more while it still staggers: from where it is into the next one.
                    ZombieMotion next = StaggerOf(body.Seed + body.Stops++, pushed, Ahead(body));
                    Switch(ref body, next == now ? Mirrored(next) : next, 0.07f, 0f);
                    return;
            }
            // The simulation leaves Attack as the blow lands; the arms still have to come down.
            if (strikes && (body.HoldLeft -= dt) > 0f && body.Speed < 2.5f) return;
            ZombieMotion wanted = Gait(body, zombie);
            if (wanted == ZombieMotion.Idle && IsPlain(body))
            {
                bool close = IsClose(body, zombie, view);
                if (GearOf(now) == 0 && IsCrowd(now) == close) return;
                Layer stance = Stance(slot, ref body, close);
                Switch(ref body, stance.Motion, 0.28f, stance.Time);
                return;
            }
            if (wanted == now) return;
            // From one gait to the next at the same point of the stride.
            bool strides = Clip(body, now).Loop;
            float phase = strides ? body.Now.Time / Clip(body, now).Seconds : Unit(body.Seed, 3);
            Switch(ref body, wanted, strides ? 0.2f : 0.15f, Mathf.Repeat(phase, 1f) * Clip(body, wanted).Seconds);
        }

        /// <summary>Moves like all the others. The one with the helmet does: only his head is special.</summary>
        private static bool IsPlain(in Body body) => body.Kind == SpecialKind.None || body.Kind == SpecialKind.Helmet;

        /// <summary>Idle stands for standing: how an ordinary one does that is up to <see cref="Stance"/>.</summary>
        private ZombieMotion Gait(in Body body, in ZombieState zombie)
        {
            float speed = body.Speed;
            // Hysteresis: the gait in use keeps a tenth of the speed range around it.
            ZombieMotion now = body.Now.Motion;
            int gear = GearOf(now);
            // At any speed the same: what carries a box on its back stoops, and a doll reaches out.
            if (body.Kind == SpecialKind.Mannequin) return speed < 1f ? ZombieMotion.Hurry : ZombieMotion.RunReaching;
            if (speed < (gear == 0 ? 0.25f : 0.15f)) return ZombieMotion.Idle;
            bool plain = IsPlain(body);
            int temper = TemperOf(body.Seed);
            if (zombie.Mode == ZombieMode.WaitTurn)
            {
                if (!plain && speed < 1.6f) return ZombieMotion.Sidestep;
                bool sidles = now == ZombieMotion.CircleLeft || now == ZombieMotion.CircleRight, prowls = now >= ZombieMotion.ProwlReachLeft && now <= ZombieMotion.ProwlStareRight;
                // Which way round, for somebody who looks at the prey. Whoever goes to the right has it at his left when he turns the way he goes.
                bool right = body.Aside > (now == ZombieMotion.CircleRight || prowls && (now - ZombieMotion.ProwlReachLeft) % 2 == 0 ? -0.2f : 0.2f);
                if (plain && speed < (sidles ? SidewaysSpeed : SidewaysAgain)) return right ? ZombieMotion.CircleRight : ZombieMotion.CircleLeft;
                if (plain && speed < 3.2f && Mathf.Abs(body.Aside) > speed * (prowls ? 0.45f : 0.65f)) return Next(ZombieMotion.ProwlReachLeft, Prowls[temper] * 2 + (right ? 0 : 1));
            }
            // Without his load he still takes the short quick steps he had with it.
            if (body.Kind == SpecialKind.Porter && speed > (now == ZombieMotion.PorterEmpty ? 0.9f : 1.1f)) return ZombieMotion.PorterEmpty;
            float edge(int upper, float at) => gear >= upper ? at * 0.92f : at * 1.08f;
            if (speed < edge(2, 0.95f)) return plain ? Next(ZombieMotion.WalkArms, temper) : body.Seed % 3 == 0 ? ZombieMotion.Drag : ZombieMotion.Walk;
            if (speed < edge(3, 1.9f)) return plain ? Next(ZombieMotion.HurryArms, temper) : ZombieMotion.Hurry;
            if (body.Kind == SpecialKind.Speaker) return ZombieMotion.RunHunched;
            // A third of the runners stumble after the rest, so a chasing horde does not move as one.
            if (speed < edge(4, body.Seed % 3 == 1 ? 4f : 2.9f)) return ZombieMotion.Jog;
            return RunOf(body.Seed);
        }

        /// <summary>0 stands, 1 walks, 2 hurries, 3 jogs, 4 runs, -1 is something else.</summary>
        private static int GearOf(ZombieMotion motion)
        {
            if (motion >= ZombieMotion.Run && motion <= ZombieMotion.RunReeling) return 4;
            if (motion >= ZombieMotion.StandArms && motion <= ZombieMotion.HurryReel) return (motion - ZombieMotion.StandArms) / Tempers.Length;
            switch (motion)
            {
                case ZombieMotion.Idle: return 0;
                case ZombieMotion.Walk: case ZombieMotion.Drag: return 1;
                case ZombieMotion.Hurry: return 2;
                case ZombieMotion.Jog: return 3;
                default: return IsCrowd(motion) ? 0 : motion >= ZombieMotion.ProwlReachLeft && motion <= ZombieMotion.ProwlStareRight ? 3 : -1;
            }
        }

        private static bool IsCrowd(ZombieMotion motion) => motion >= ZombieMotion.CrowdReachLeft && motion <= ZombieMotion.CrowdGrab;

        private static bool Hunts(in ZombieState zombie) => zombie.TargetSurvivorId >= 0 && (zombie.Mode == ZombieMode.Chase || zombie.Mode == ZombieMode.WaitTurn);

        private static bool IsClose(in Body body, in ZombieState zombie, IMatchView view)
        {
            if (!Hunts(zombie)) return false;
            Vector3 way = view.Survivor(zombie.TargetSurvivorId).Position - body.Position;
            float far = IsCrowd(body.Now.Motion) ? CrowdLeaves : CrowdRadius;
            return way.x * way.x + way.z * way.z < far * far;
        }

        private static float YawTo(Vector3 way, float otherwise) => way.x * way.x + way.z * way.z < 0.01f ? otherwise : Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg;

        /// <summary>
        /// How it stands, and at which moment of that it begins: as its seed wants, unless one right beside it stands like that. Then
        /// it takes the next that is free, but never becomes one more with both arms out. If none is free, at least the moment differs.
        /// </summary>
        private Layer Stance(int slot, ref Body body, bool close)
        {
            ZombieMotion first = close ? ZombieMotion.CrowdReachLeft : ZombieMotion.StandArms;
            uint seed = close && body.Stops > 0 ? Hash(body.Seed + body.Stops) : body.Seed;
            if (close) body.Stops++;
            int count = close ? Crowd.Length : Tempers.Length, wish = close ? CrowdOf(seed) - first : TemperOf(seed), both = close ? count - 1 : 0, chosen = wish;
            uint taken = 0;
            for (int other = 0; other < _living; other++)
            {
                int its = _bodies[other].Now.Motion - first;
                if (its >= 0 && its < count && StandsBeside(other, slot, body.Position)) taken |= 1u << its;
            }
            // Two on, not one: next to each other in the list are the left and the right hand of the same thing.
            for (int i = 0; i < count; i++)
            {
                int next = (wish + i * 2) % count;
                if ((taken & 1u << next) != 0 || i > 0 && next == both) continue;
                chosen = next;
                break;
            }
            ZombieMotion motion = Next(first, chosen);
            float phase = Unit(seed, 3), nearest = float.MaxValue;
            for (int other = 0; other < _living; other++)
            {
                if (_bodies[other].Now.Motion != motion || !StandsBeside(other, slot, body.Position)) continue;
                float away = (_bodies[other].Position - body.Position).sqrMagnitude;
                if (away < nearest) (nearest, phase) = (away, _bodies[other].Now.Time / Clip(_bodies[other], motion).Seconds + 0.35f + 0.3f * Unit(seed, 3));
            }
            return new Layer { Motion = motion, Time = Mathf.Repeat(phase, 1f) * Clip(body, motion).Seconds };
        }

        private bool StandsBeside(int other, int slot, Vector3 position) =>
            other != slot && _bodies[other].Known && (_bodies[other].Position - position).sqrMagnitude < Beside * Beside;

        internal static int TemperOf(uint seed) => Draw(Tempers, (seed >> 4) % 20);
        internal static ZombieMotion RunOf(uint seed) => Next(ZombieMotion.Run, TemperOf(seed));
        internal static ZombieMotion CrowdOf(uint seed) => Next(ZombieMotion.CrowdReachLeft, Draw(Crowd, (seed >> 9) % 20));
        /// <summary>One in four throws itself at its prey with both hands, the others strike with the left or the right.</summary>
        internal static ZombieMotion AttackOf(uint seed) => (seed >> 14 & 3) == 3 ? ZombieMotion.AttackLunge : (seed >> 16 & 1) == 0 ? ZombieMotion.Attack : ZombieMotion.AttackRight;

        /// <summary>
        /// Thrown back when it was pushed from the front, spun round its feet when the push came from the side, and only half of the time
        /// one instead of the other. Nobody pushed it, or from behind: it doubles up over the hit.
        /// </summary>
        internal static ZombieMotion StaggerOf(uint seed, Vector3 push, Vector3 ahead)
        {
            float length = Mathf.Sqrt(push.x * push.x + push.z * push.z);
            if (length < 0.001f) return ZombieMotion.Hit;
            float back = -(push.x * ahead.x + push.z * ahead.z) / length, right = (push.x * ahead.z - push.z * ahead.x) / length;
            if (back < -0.5f) return ZombieMotion.Hit;
            uint draw = Hash(seed) >> 5;
            // The left shoulder goes back when the push comes from the left ahead.
            if (Mathf.Abs(right) > 0.6f) return right > 0f ? ZombieMotion.StaggerSpin : ZombieMotion.StaggerSpinOther;
            return Next(ZombieMotion.StaggerBack, (int)(draw % 3 == 0 ? 2 + (draw >> 3 & 1) : draw >> 3 & 1));
        }

        private static ZombieMotion Mirrored(ZombieMotion stagger) => stagger == ZombieMotion.Hit ? stagger : Next(ZombieMotion.StaggerBack, (stagger - ZombieMotion.StaggerBack) ^ 1);

        private static bool Staggers(ZombieMotion motion) => motion == ZombieMotion.Hit || motion >= ZombieMotion.StaggerBack && motion <= ZombieMotion.StaggerSpinOther;

        private static ZombieMotion Next(ZombieMotion first, int steps) => (ZombieMotion)((int)first + steps);

        private static int Draw(int[] upTo, uint draw)
        {
            int i = 0;
            while (draw >= upTo[i]) i++;
            return i;
        }

        private static void Switch(ref Body body, ZombieMotion motion, float seconds, float time)
        {
            body.Before = body.Now;
            body.Now = new Layer { Motion = motion, Time = time };
            body.Mix = 0f;
            body.MixSeconds = seconds;
        }

        private void Advance(ref Body body, in ZombieState zombie, float windup, float stagger, float dt)
        {
            body.Mix = Mathf.Min(1f, body.Mix + dt / body.MixSeconds);
            body.Before.Time += dt * Rate(body, body.Before.Motion);
            if (zombie.Mode == ZombieMode.Attack)
            {
                // The hands reach furthest exactly when the simulation lets the blow land.
                body.Now.Time = Mathf.Clamp01(zombie.ModeTime / windup) * Clip(body, body.Now.Motion).ContactTime;
                return;
            }
            if (zombie.Mode == ZombieMode.Stagger)
            {
                float length = Clip(body, body.Now.Motion).Seconds;
                body.StaggerTime = zombie.ModeTime;
                body.Now.Time = Mathf.Min(length, body.Now.Motion == ZombieMotion.Hit ? zombie.ModeTime / Mathf.Max(0.01f, stagger) * length : zombie.ModeTime * StaggerRate);
                return;
            }
            body.Now.Time += dt * Rate(body, body.Now.Motion);
        }

        private float Rate(in Body body, ZombieMotion motion)
        {
            ZombieClip clip = Clip(body, motion);
            // Those who stand about soon fall out of step with each other.
            if (IsPlain(body) && GearOf(motion) == 0) return 0.85f + 0.3f * Unit(body.Seed, 8);
            // A wide body also takes longer strides, so everybody has a beat of their own and no foot slides.
            return clip.GroundSpeed <= 0.05f ? 1f : Mathf.Clamp(body.Speed / (clip.GroundSpeed * body.Width), 0.6f, 2f);
        }

        private ZombieClip Clip(in Body body, ZombieMotion motion) => motion == Statue ? StatueClip : _assets[body.Asset].Clips[(int)motion];

        private void Write(int slot, ref Body body, float there, float dt)
        {
            Vector3 now = Frames(body, body.Now), before = body.Mix < 1f ? Frames(body, body.Before) : now;
            float seen = body.Mix * body.Mix * (3f - 2f * body.Mix);
            Poses[slot] = new Pose
            {
                Position = body.Position, Yaw = body.Yaw * Mathf.Deg2Rad,
                ClipA = new Vector4(before.x, before.y, before.z, seen), ClipB = new Vector4(now.x, now.y, now.z, body.Width)
            };
            if (body.Flinch.Moves || body.Flinch.Hold > 0f) Bend(slot, ref body);
            Color tint = Tints[body.Tint];
            // Special zombies wear their own colours; the shader reads the state of the lamps or of the shell here instead.
            Vector3 power = body.Kind == SpecialKind.Speaker || body.Kind >= SpecialKind.Guard ? LampsOf(body) : new Vector3(body.Power, 0f, 0f);
            Looks[slot] = new Look
            {
                Tint = body.Kind != SpecialKind.None ? new Vector4(power.x, power.y, power.z, 0f) : new Vector4(tint.r, tint.g, tint.b, 0.8f + 0.35f * Unit(body.Seed, 4)),
                State = new Vector4(body.Blood * BloodScale, _feel.hitFlashSeconds > 0f ? FlashScale * Mathf.Clamp01(body.FlashLeft / _feel.hitFlashSeconds) : 0f, there, body.Fresh ? 1f : 0f)
            };
            body.Fresh = false;
            body.FlashLeft -= dt;
        }

        /// <summary>Its feet stay where the last frame has shown them.</summary>
        private void Plant(int slot, ref Body body)
        {
            Vector3[] rest = _assets[body.Asset].Motions.BoneRest;
            ref readonly Pose pose = ref Poses[slot];
            var clip = new Clips(this, body.Asset, pose);
            ZombieFlinch.Plant(ref body.Flinch, pose.Position + clip.At(_leftFoot, rest[_leftFoot]), pose.Position + clip.At(_rightFoot, rest[_rightFoot]));
        }

        /// <summary>What a hit or a push adds to the clip.</summary>
        private void Bend(int slot, ref Body body)
        {
            Vector3[] rest = _assets[body.Asset].Motions.BoneRest;
            // One that is held for a moment before it falls is held with all it does.
            if (!_flinch.Step(ref body.Flinch, Staggers(body.Now.Motion), slot >= _living && body.Age <= 0f)) return;
            ref Pose pose = ref Poses[slot];
            var clip = new Clips(this, body.Asset, pose);
            var at = new ZombieFlinch.Joints
            {
                Spine = clip.At(_joints[0], rest[_joints[0]]), Chest = clip.At(_joints[1], rest[_joints[1]]), UpperChest = clip.At(_joints[2], rest[_joints[2]]), Neck = clip.At(_joints[3], rest[_joints[3]]),
                Head = clip.At(Head, rest[Head]), Skull = clip.At(Head, Skull), LeftArm = clip.At(_joints[4], rest[_joints[4]]), RightArm = clip.At(_joints[5], rest[_joints[5]]),
                LeftHip = clip.At(_joints[6], rest[_joints[6]]), LeftKnee = clip.At(_joints[7], rest[_joints[7]]), LeftAnkle = clip.At(_leftFoot, rest[_leftFoot]),
                RightHip = clip.At(_joints[8], rest[_joints[8]]), RightKnee = clip.At(_joints[9], rest[_joints[9]]), RightAnkle = clip.At(_rightFoot, rest[_rightFoot])
            };
            pose.Jerk.w = _flinch.Solve(ref body.Flinch, at, body.Position, Ahead(body), body.Thrown);
        }

        /// <summary>What <see cref="OnBone"/> does, for many bones of one body at once.</summary>
        private readonly struct Clips
        {
            private readonly Vector4[] _now, _before;
            private readonly int _nowLow, _nowHigh, _beforeLow, _beforeHigh;
            private readonly float _nowShare, _beforeShare, _mix, _sin, _cos, _width;

            public Clips(ZombieAnimator owner, int asset, in Pose pose)
            {
                (_now, _nowLow) = owner.Find(asset, pose.ClipB.x);
                _nowHigh = _nowLow + ((int)pose.ClipB.y - (int)pose.ClipB.x) * owner._parts.Length * 3;
                (_before, _beforeLow) = owner.Find(asset, pose.ClipA.x);
                _beforeHigh = _beforeLow + ((int)pose.ClipA.y - (int)pose.ClipA.x) * owner._parts.Length * 3;
                (_nowShare, _beforeShare, _mix, _width) = (pose.ClipB.z, pose.ClipA.z, pose.ClipA.w, pose.ClipB.w);
                (_sin, _cos) = (Mathf.Sin(pose.Yaw), Mathf.Cos(pose.Yaw));
            }

            public Vector3 At(int bone, Vector3 rest)
            {
                Vector3 at = Between(_now, _nowLow + bone * 3, _nowHigh + bone * 3, _nowShare, rest);
                if (_mix < 1f)
                {
                    Vector3 was = Between(_before, _beforeLow + bone * 3, _beforeHigh + bone * 3, _beforeShare, rest);
                    at = was + (at - was) * _mix;
                }
                return new Vector3((at.x * _cos + at.z * _sin) * _width, at.y, (at.z * _cos - at.x * _sin) * _width);
            }

            private static Vector3 Between(Vector4[] rows, int low, int high, float share, Vector3 p) =>
                new Vector3(Between(rows[low], rows[high], share, p), Between(rows[low + 1], rows[high + 1], share, p), Between(rows[low + 2], rows[high + 2], share, p));

            private static float Between(in Vector4 a, in Vector4 b, float share, Vector3 p)
            {
                float x = a.x * p.x + a.y * p.y + a.z * p.z + a.w;
                return x + (b.x * p.x + b.y * p.y + b.z * p.z + b.w - x) * share;
            }
        }

        // Two frames in the shared buffer and how far between them.
        private Vector3 Frames(in Body body, in Layer layer)
        {
            if (layer.Motion == Statue)
            {
                int pose = _firstFrame[body.Asset] + Mathf.Min(body.Pose, _assets[body.Asset].FrameCount - 1);
                return new Vector3(pose, pose, 0f);
            }
            ZombieClip clip = Clip(body, layer.Motion);
            float frame = layer.Time * clip.FramesPerSecond;
            frame = clip.Loop ? Mathf.Repeat(frame, clip.Count) : Mathf.Clamp(frame, 0f, clip.Count - 1);
            int low = Mathf.Min((int)frame, clip.Count - 1);
            int high = clip.Loop ? (low + 1) % clip.Count : Mathf.Min(low + 1, clip.Count - 1);
            int start = _firstClipFrame[body.Asset] + clip.Start;
            return new Vector3(start + low, start + high, frame - low);
        }

        private static float Unit(uint seed, uint salt) => (Hash(seed + salt * 2654435769u) & 0xffff) / 65535f;

        private static uint Hash(uint x)
        {
            x = (x ^ (x >> 16)) * 0x45d9f3bu;
            x = (x ^ (x >> 16)) * 0x45d9f3bu;
            return x ^ (x >> 16);
        }
    }
}
