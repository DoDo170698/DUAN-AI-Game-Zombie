using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>
    /// Turns the state of a survivor into a pose: legs from clips that follow the ground speed, an upper body that looks
    /// where the survivor aims, and the gun in front of it. Only reads the match; the bones are SurvivorBody's business.
    /// </summary>
    internal sealed class SurvivorAnimator
    {
        /// <summary>How a gun is carried. Positions are metres from the base of the neck in the space of the aim, for a man of 1.72 m.</summary>
        private struct Carry
        {
            public Vector3 Low, LowEuler, Ready, ReadyEuler, Aim, Run, RunEuler;
            /// <summary>Degrees the chest turns to the right, so that both hands reach a long gun.</summary>
            public float Twist;
        }

        private static readonly Carry[] Carries =
        {
            new Carry
            {
                Low = new Vector3(0.05f, -0.33f, 0.27f), LowEuler = new Vector3(38f, -12f, 0f), Ready = new Vector3(0.04f, -0.06f, 0.4f),
                Aim = new Vector3(0.02f, 0.045f, 0.42f), Run = new Vector3(0.13f, -0.26f, 0.22f), RunEuler = new Vector3(-48f, -10f, 0f), Twist = 4f
            },
            new Carry
            {
                Low = new Vector3(0.12f, -0.29f, 0.12f), LowEuler = new Vector3(26f, -24f, 0f), Ready = new Vector3(0.1f, -0.13f, 0.17f),
                Aim = new Vector3(0.055f, -0.03f, 0.18f), Run = new Vector3(0.13f, -0.32f, 0.12f), RunEuler = new Vector3(-28f, -52f, 10f), Twist = 32f
            },
            new Carry
            {
                Low = new Vector3(0.12f, -0.28f, 0.1f), LowEuler = new Vector3(26f, -24f, 0f), Ready = new Vector3(0.1f, -0.12f, 0.14f),
                Aim = new Vector3(0.055f, -0.02f, 0.12f), Run = new Vector3(0.13f, -0.32f, 0.1f), RunEuler = new Vector3(-28f, -52f, 10f), Twist = 36f
            },
            new Carry
            {
                Low = new Vector3(0.12f, -0.28f, 0.14f), LowEuler = new Vector3(26f, -24f, 0f), Ready = new Vector3(0.1f, -0.11f, 0.19f),
                Aim = new Vector3(0.055f, -0.005f, 0.2f), Run = new Vector3(0.13f, -0.31f, 0.13f), RunEuler = new Vector3(-28f, -52f, 10f), Twist = 28f
            },
            // The blade: low beside the leg, or raised in front of the shoulder.
            new Carry
            {
                Low = new Vector3(0.27f, -0.4f, 0.16f), LowEuler = new Vector3(38f, -6f, 8f), Ready = new Vector3(0.23f, -0.17f, 0.3f), ReadyEuler = new Vector3(-58f, -16f, 10f),
                Aim = new Vector3(0.23f, -0.15f, 0.31f), Run = new Vector3(0.26f, -0.27f, 0.2f), RunEuler = new Vector3(-66f, 6f, 6f), Twist = 0f
            }
        };

        /// <summary>Seen from outside a blow needs the whole arm, and the chest turns along by so many degrees.</summary>
        private static readonly BladeSwing.Arc CutArc = new BladeSwing.Arc(new Vector3(0.1f, -0.1f, 0f), 0.44f, 0.9f);
        private const float CutTurn = 28f;
        /// <summary>On the ground with a long gun: further from the chest than on two feet, because the chest leans back, and turned behind the stock.</summary>
        private static readonly Vector3 s_LyingShift = new Vector3(0.03f, 0.04f, 0.07f);
        private const float LyingTwist = 30f;

        /// <summary>How far a blow tips the body that it throws, and how much farther than those of the player his arms fly: he is seen from across the street.</summary>
        private const float TipDegrees = 26f, FlingScale = 2f;

        private const float FallRate = 1.3f, RiseSeconds = 1.2f, ReadySeconds = 2.5f, ShoveSeconds = 0.45f, TossSeconds = 0.75f, BackwardsAngle = 100f;

        private readonly SurvivorMotionAsset _clips;
        private readonly float _leg, _size;
        private readonly SurvivorPose _a = new SurvivorPose(), _b = new SurvivorPose();
        private WeaponViewModel.Spring _kick, _turn;
        private BladeSwing _cut;
        private ShockTremor _shock;
        private Stagger _stagger;
        private bool _started, _backwards, _turning, _emptyReload;
        private float _speed, _legs, _phase, _clock, _crouch, _air, _ready, _run, _kneel, _busy, _lying, _fallTime, _prop, _both, _sinceShot = 10f, _sinceHit = 10f;
        private float _shove = 1f, _slide, _toss = 1f, _tossing;

        /// <summary>The body in world directions.</summary>
        public readonly SurvivorPose Pose = new SurvivorPose();
        /// <summary>The gun in the space of GunRotation around the base of the neck.</summary>
        public ViewModelPose Gun;
        public Quaternion GunRotation { get; private set; }
        /// <summary>False while the hands are needed for something else.</summary>
        public bool Armed { get; private set; }
        /// <summary>1 = the lowest foot always touches the ground; a run and a jump leave it.</summary>
        public float Grounded { get; private set; }
        public bool Lying => _lying > 0.5f;
        /// <summary>Metres a blow has lifted him off the ground.</summary>
        public float Lift => _stagger.Height * (1f - _lying);

        /// <param name="leg">Hip to ankle in metres.</param>
        public SurvivorAnimator(SurvivorMotionAsset clips, float leg)
        {
            _clips = clips;
            _leg = leg;
            _size = leg / 0.756f;
        }

        public void Fire(ViewModelRig gun)
        {
            if (gun.OneHanded) _cut.Start();
            _kick.Speed += new Vector3(Random.Range(-0.2f, 0.2f), 0.25f, -1f) * (0.75f * gun.KickScale);
            _turn.Speed += new Vector3(-gun.KickPitch, Random.Range(-0.4f, 0.4f) * gun.KickPitch, 0f) * 26f;
            _sinceShot = 0f;
            _slide = 1f;
        }

        public void Shove() => _shove = 0f;
        /// <summary>The left arm throws something.</summary>
        public void Toss() => _toss = 0f;
        public void Hit() => _sinceHit = 0f;
        public void Shock() => _shock.Start();
        /// <param name="way">In the world.</param>
        public void Throw(Vector3 way, float metres) => _stagger.Throw(way, metres);
        public void StartReload(bool empty) => _emptyReload = empty;

        public void Step(in SurvivorState s, MatchConfig config, ViewModelRig gun, float dt)
        {
            float yaw = s.Yaw + s.RecoilYaw, pitch = Mathf.Clamp(s.Pitch + s.RecoilPitch, -75f, 70f);
            if (!_started)
            {
                _started = true;
                _legs = yaw;
            }
            WeaponState weapon = s.Held;
            _clock += dt;
            _sinceShot += dt;
            _sinceHit += dt;
            _cut.Step(dt);
            _shock.Step(dt);
            _stagger.Step(dt);
            bool healthy = s.Life == LifeState.Healthy, kneeling = healthy && s.Action == HoldAction.Revive;
            bool busy = healthy && s.Action != HoldAction.None;
            Follow(ref _crouch, healthy && s.Crouching, dt / 0.18f);
            Follow(ref _air, healthy && !s.Grounded, dt / 0.12f);
            if (healthy && _stagger.Running)
            {
                // Loose legs in the air, then down into the knees.
                _air = Mathf.Max(_air, _stagger.Airborne);
                _crouch = Mathf.Max(_crouch, _stagger.Caught * 0.65f);
            }
            // The knees give way for a moment.
            if (healthy && _shock.Running) _crouch = Mathf.Max(_crouch, _shock.Clenched * 0.35f);
            Follow(ref _kneel, kneeling, dt / 0.35f);
            Follow(ref _busy, busy, dt / 0.22f);
            Follow(ref _ready, s.Aiming || _sinceShot < ReadySeconds || !healthy, dt / 0.16f);
            var flat = new Vector2(s.Velocity.x, s.Velocity.z);
            Follow(ref _run, healthy && s.Grounded && flat.magnitude > (config.Survivor.walkSpeed + config.Survivor.sprintSpeed) * 0.5f
                && _sinceShot > 0.4f && !s.Reloading && !busy, dt / 0.2f);

            Legs(flat, yaw, dt);
            UpperBody(yaw, pitch, Carries[(int)weapon.Id.Like()].Twist, gun.OneHanded);
            Fling(yaw, pitch, healthy, dt);
            Kneel(yaw);
            Flinch(yaw);
            Reel(yaw);
            LieDown(s.Life, yaw, pitch, !gun.OneHanded && !weapon.Id.IsSidearm(), dt);
            Tremble();
            Hold(s, config.Weapons[(int)weapon.Id], weapon, gun, yaw, pitch, dt);
        }

        private static void Follow(ref float value, bool on, float step) => value = Mathf.MoveTowards(value, on ? 1f : 0f, step);

        // ------------------------------------------------------------------------------------------------ legs

        private void Legs(Vector2 flat, float yaw, float dt)
        {
            _speed = Mathf.MoveTowards(_speed, flat.magnitude, 14f * dt);
            float steps = _speed;
            if (_speed > 0.25f && flat.sqrMagnitude > 0.04f)
            {
                // There are only forward clips: the hips turn into the way, and beyond the side the clip runs in reverse.
                float way = Mathf.DeltaAngle(yaw, Mathf.Atan2(flat.x, flat.y) * Mathf.Rad2Deg);
                _backwards = Mathf.Abs(way) > (_backwards ? BackwardsAngle - 20f : BackwardsAngle);
                if (_backwards) way = Mathf.DeltaAngle(180f, way);
                _legs = Mathf.LerpAngle(_legs, yaw + Mathf.Clamp(way, -75f, 75f), 1f - Mathf.Exp(-11f * dt));
                _turning = false;
            }
            else
            {
                // Standing still the feet stay where they are until the body has turned too far away from them.
                float off = Mathf.Abs(Mathf.DeltaAngle(_legs, yaw));
                _turning = off > (_turning ? 3f : 50f);
                if (_turning)
                {
                    _legs = Mathf.MoveTowardsAngle(_legs, yaw, Mathf.Max(220f, off * 5f) * dt);
                    steps = Mathf.Max(steps, 0.7f);
                }
            }

            _clips.Sample(SurvivorMotion.Idle, _clock, Pose);
            float cycles = Walk(SurvivorMotion.Walk, steps, out float inRun);
            if (_crouch > 0f)
            {
                _clips.Sample(SurvivorMotion.CrouchIdle, _clock, _b);
                ref readonly SurvivorClip crouched = ref _clips.Clip(SurvivorMotion.CrouchWalk);
                _clips.Sample(SurvivorMotion.CrouchWalk, _phase * crouched.Seconds, _a);
                _b.Blend(_a, Mathf.Clamp01(steps / 0.8f));
                Pose.Blend(_b, WeaponViewModel.Ease(_crouch));
                cycles = Mathf.Lerp(cycles, steps / (crouched.Stride * _leg), _crouch);
            }
            // The rate has a ceiling so that nobody's legs whirl when he is pushed along.
            _phase = Mathf.Repeat(_phase + Mathf.Min(cycles, 2.4f) * (_backwards ? -dt : dt), 1f);
            if (_air > 0f)
            {
                _clips.Sample(SurvivorMotion.Air, _clock, _a);
                Pose.Blend(_a, _air);
            }
            Pose.TurnAround(Quaternion.Euler(0f, _legs, 0f));
            Grounded = (1f - _air) * (1f - inRun * (1f - _crouch));
        }

        /// <summary>Blends the two clips next to this speed over the idle pose. Returns rounds per second without sliding feet.</summary>
        private float Walk(SurvivorMotion first, float speed, out float inRun)
        {
            ref readonly SurvivorClip walk = ref _clips.Clip(first);
            float walkSpeed = walk.Stride * _leg / walk.Seconds;
            _clips.Sample(first, _phase * walk.Seconds, _a);
            Pose.Blend(_a, Mathf.SmoothStep(0f, 1f, speed / (walkSpeed * 0.7f)));
            inRun = 0f;
            float stride = walk.Stride;
            for (SurvivorMotion next = first + 1; next <= SurvivorMotion.Sprint; next++)
            {
                ref readonly SurvivorClip clip = ref _clips.Clip(next);
                float nextSpeed = clip.Stride * _leg / clip.Seconds, t = Mathf.InverseLerp(walkSpeed, nextSpeed, speed);
                if (t <= 0f) break;
                _clips.Sample(next, _phase * clip.Seconds, _a);
                Pose.Blend(_a, t);
                stride = Mathf.Lerp(stride, clip.Stride, t);
                walkSpeed = nextSpeed;
                inRun = Mathf.Max(inRun, t);
            }
            return speed / (stride * _leg);
        }

        // ------------------------------------------------------------------------------------------ upper body

        private void UpperBody(float yaw, float pitch, float twist, bool oneHanded)
        {
            float run = WeaponViewModel.Ease(_run), firm = Mathf.Lerp(1f, 0.55f, run);
            Quaternion look = Quaternion.Euler(0f, yaw, 0f);
            // At rest the chest hardly turns away from the way ahead.
            twist *= Mathf.Lerp(0.55f, 1f, _ready) * (1f - _busy);
            if (oneHanded) twist += _cut.Side * CutTurn;
            Quaternion before = Pose[BodyJoint.UpperChest];
            _clips.Sample(SurvivorMotion.Aim, _clock, _a);
            Quaternion Torso(float share) => look * Quaternion.Euler(pitch * share, 0f, 0f) * Quaternion.Euler(-_turn.Value.x * 0.25f * share, twist, 0f);
            void Set(BodyJoint joint, Quaternion torso, float weight) => Pose[joint] = Quaternion.Slerp(Pose[joint], torso * _a[joint], weight * firm);

            Set(BodyJoint.Spine, Torso(0.2f), 0.4f);
            Set(BodyJoint.Chest, Torso(0.4f), 0.75f);
            Quaternion top = Torso(0.55f);
            Set(BodyJoint.UpperChest, top, 0.92f);
            // A free left arm goes on swinging with the steps, on the turned chest.
            Quaternion turned = Pose[BodyJoint.UpperChest] * Quaternion.Inverse(before);
            for (BodyJoint joint = BodyJoint.LeftShoulder; joint <= BodyJoint.RightHand; joint++)
                Pose[joint] = oneHanded && joint <= BodyJoint.LeftHand ? turned * Pose[joint] : top * _a[joint];
            // The eyes stay level and on the target; with the sights up the cheek goes to the stock.
            Quaternion head = look * Quaternion.Euler(pitch * 0.85f, 0f, twist > 10f ? -9f * _ready : 0f);
            Pose[BodyJoint.Neck] = Quaternion.Slerp(top, head, 0.55f);
            Pose[BodyJoint.Head] = head;
        }

        /// <summary>Over the shoulder and forward with the left arm, which lets go of the gun for it.</summary>
        private void Fling(float yaw, float pitch, bool healthy, float dt)
        {
            _toss = healthy ? Mathf.Min(1f, _toss + dt / TossSeconds) : 1f;
            _tossing = _toss >= 1f ? 0f : WeaponViewModel.Ease(WeaponViewModel.Between(_toss, 0f, 0.16f)) * (1f - WeaponViewModel.Ease(WeaponViewModel.Between(_toss, 0.62f, 1f)));
            if (_tossing <= 0f) return;
            float swing = WeaponViewModel.Ease(WeaponViewModel.Between(_toss, 0.14f, 0.5f)), weight = _tossing;
            Quaternion look = Quaternion.Euler(pitch * 0.3f, yaw, 0f);
            void Aim(BodyJoint joint, Vector3 from, Vector3 to) =>
                Pose[joint] = Quaternion.Slerp(Pose[joint], look * Quaternion.FromToRotation(Vector3.left, Vector3.Slerp(from.normalized, to.normalized, swing)), weight);
            Aim(BodyJoint.LeftUpperArm, new Vector3(-0.6f, 0.7f, -0.35f), new Vector3(-0.25f, 0.2f, 0.95f));
            Aim(BodyJoint.LeftLowerArm, new Vector3(-0.1f, 0.85f, -0.5f), new Vector3(0.05f, -0.2f, 1f));
            Aim(BodyJoint.LeftHand, new Vector3(0f, 0.8f, -0.6f), new Vector3(0.05f, -0.5f, 0.9f));
        }

        private void Kneel(float yaw)
        {
            if (_busy <= 0f) return;
            _clips.Sample(SurvivorMotion.Kneel, _clock, _a);
            _a.TurnAround(Quaternion.Euler(0f, yaw, 0f));
            float hands = WeaponViewModel.Ease(_busy);
            for (BodyJoint joint = BodyJoint.LeftShoulder; joint <= BodyJoint.RightHand; joint++) Pose[joint] = Quaternion.Slerp(Pose[joint], _a[joint], hands);
            Pose.Blend(_a, WeaponViewModel.Ease(_kneel));
            Grounded = Mathf.Lerp(Grounded, 1f, _kneel);
        }

        /// <summary>What the hit clip adds to its own first frame goes on top of whatever the body is doing. The clip ends bent over, so he straightens up from there.</summary>
        private void Flinch(float yaw)
        {
            float seconds = _clips.Clip(SurvivorMotion.Hit).Seconds, bent = 1f - WeaponViewModel.Ease(WeaponViewModel.Between(_sinceHit, seconds * 0.7f, seconds + 0.2f));
            if (bent <= 0f) return;
            _clips.Sample(SurvivorMotion.Hit, 0f, _a);
            _clips.Sample(SurvivorMotion.Hit, _sinceHit, _b);
            Quaternion look = Quaternion.Euler(0f, yaw, 0f), back = Quaternion.Inverse(look);
            for (BodyJoint joint = BodyJoint.Spine; joint <= BodyJoint.RightHand; joint++)
                Pose[joint] = Quaternion.Slerp(Quaternion.identity, look * _b[joint] * Quaternion.Inverse(_a[joint]) * back, bent) * Pose[joint];
        }

        /// <summary>A current in the muscles: everything above the hips shakes, the arms most of all.</summary>
        private void Tremble()
        {
            if (!_shock.Running) return;
            for (BodyJoint joint = BodyJoint.Spine; joint <= BodyJoint.RightHand; joint++)
                Pose[joint] = Quaternion.Euler(_shock.Tremble((int)joint * 1.7f) * (joint < BodyJoint.LeftShoulder ? 4f : 9f)) * Pose[joint];
        }

        /// <summary>Thrown by a blow: from the feet up he tips over the way he flies, the free arm looks for a hold, and the eyes stay on what hit him.</summary>
        private void Reel(float yaw)
        {
            if (!_stagger.Running) return;
            Quaternion look = Quaternion.Euler(0f, yaw, 0f), head = Pose[BodyJoint.Head];
            void Reach(BodyJoint joint, Vector3 way) => Pose[joint] = Quaternion.Slerp(Pose[joint], look * Quaternion.FromToRotation(Vector3.left, way), _stagger.LetGo);
            Reach(BodyJoint.LeftUpperArm, new Vector3(-0.9f, 0.3f, 0.1f));
            Reach(BodyJoint.LeftLowerArm, new Vector3(-0.75f, 0.6f, 0.3f));
            Reach(BodyJoint.LeftHand, new Vector3(-0.8f, 0.5f, 0.3f));
            Vector3 lean = _stagger.Lean;
            Pose.TurnAround(Quaternion.AngleAxis(lean.magnitude * TipDegrees, Vector3.Cross(Vector3.up, lean)));
            Pose[BodyJoint.Head] = Quaternion.Slerp(Pose[BodyJoint.Head], head, 0.6f);
        }

        // ---------------------------------------------------------------------------------------- on the ground

        private void LieDown(LifeState life, float yaw, float pitch, bool longGun, float dt)
        {
            bool down = life != LifeState.Healthy;
            _lying = Mathf.MoveTowards(_lying, down ? 1f : 0f, dt / (down ? 0.15f : RiseSeconds));
            if (_lying <= 0f)
            {
                _fallTime = _prop = _both = 0f;
                return;
            }
            float fall = _clips.Clip(SurvivorMotion.Fall).Seconds;
            if (down) _fallTime += dt * FallRate;
            // On the way up the body sits up, gathers its legs into a crouch and stands, instead of swinging up like a plank.
            else _crouch = Mathf.Max(_crouch, Mathf.Clamp01(_lying * 3f));
            Follow(ref _prop, life == LifeState.Downed && _fallTime > fall * 0.8f, dt / 0.5f);
            // Getting up, the hands stay where they were.
            if (life == LifeState.Downed) Follow(ref _both, longGun, dt / 0.3f);
            _clips.Sample(SurvivorMotion.Fall, _fallTime, _a);
            _a.TurnAround(Quaternion.Euler(0f, yaw, 0f));
            if (_prop > 0f) Prop(yaw, pitch, WeaponViewModel.Ease(_prop), WeaponViewModel.Ease(_both));
            if (down) Pose.Blend(_a, WeaponViewModel.Ease(_lying));
            else
            {
                float torso = WeaponViewModel.Ease(WeaponViewModel.Between(_lying, 0.55f, 1f)), legs = WeaponViewModel.Ease(WeaponViewModel.Between(_lying, 0.2f, 0.75f));
                Pose.Hips = Vector3.Lerp(Pose.Hips, _a.Hips, legs);
                for (BodyJoint joint = 0; joint < BodyJoint.Count; joint++)
                    Pose[joint] = Quaternion.Slerp(Pose[joint], _a[joint], joint > BodyJoint.Hips && joint < BodyJoint.LeftUpperLeg ? torso : legs);
            }
            Grounded = Mathf.Lerp(Grounded, 1f, _lying);
        }

        /// <summary>
        /// Downed, not dead: half sitting on the left arm, with the pistol up. A long gun takes both hands: the chest turns
        /// behind it, and the other knee is the one that is up, out of the way of the barrel.
        /// </summary>
        private void Prop(float yaw, float pitch, float weight, float both)
        {
            Quaternion look = Quaternion.Euler(0f, yaw, 0f);
            float twist = LyingTwist * both;
            void Set(BodyJoint joint, Quaternion turn, float share = 1f) => _a[joint] = Quaternion.Slerp(_a[joint], look * turn, weight * share);
            void Knee(BodyJoint thigh, float outward, float share)
            {
                Set(thigh, Quaternion.Euler(-128f, outward, 0f), share);
                Set(thigh + 1, Quaternion.Euler(-28f, outward, 0f), share);
                Set(thigh + 2, Quaternion.Euler(0f, outward, 0f), share);
                Set(thigh + 3, Quaternion.Euler(0f, outward, 0f), share);
            }
            Set(BodyJoint.Hips, Quaternion.Euler(-66f, 0f, 0f));
            Set(BodyJoint.Spine, Quaternion.Euler(-56f, twist * 0.3f, 0f));
            Set(BodyJoint.Chest, Quaternion.Euler(-44f, 6f + twist * 0.6f, 0f));
            Set(BodyJoint.UpperChest, Quaternion.Euler(-34f, 10f + twist, 0f));
            Set(BodyJoint.Neck, Quaternion.Euler(-16f + pitch * 0.4f, 0f, 0f));
            Set(BodyJoint.Head, Quaternion.Euler(-4f + pitch * 0.7f, 0f, 0f));
            Set(BodyJoint.LeftShoulder, Quaternion.Euler(-34f, 10f + twist, 0f));
            Set(BodyJoint.LeftUpperArm, Quaternion.FromToRotation(Vector3.left, new Vector3(-0.75f, -0.5f, -0.42f)));
            Set(BodyJoint.LeftLowerArm, Quaternion.FromToRotation(Vector3.left, new Vector3(-0.2f, -0.95f, 0.02f)));
            Set(BodyJoint.LeftHand, Quaternion.Euler(0f, -35f, 0f));
            Set(BodyJoint.RightShoulder, Quaternion.Euler(-20f, 6f + twist, 0f));
            Set(BodyJoint.RightUpperArm, Quaternion.FromToRotation(Vector3.right, new Vector3(0.35f, -0.3f, 0.9f)));
            Set(BodyJoint.RightLowerArm, Quaternion.FromToRotation(Vector3.right, new Vector3(-0.05f, 0.1f, 1f)));
            Set(BodyJoint.RightHand, Quaternion.FromToRotation(Vector3.right, Vector3.forward));
            // One knee up, or the body looks dead from afar.
            Knee(BodyJoint.RightUpperLeg, 8f, 1f - both);
            Knee(BodyJoint.LeftUpperLeg, -8f, both);
        }

        // ------------------------------------------------------------------------------------------------- gun

        private void Hold(in SurvivorState s, WeaponConfig config, in WeaponState weapon, ViewModelRig gun, float yaw, float pitch, float dt)
        {
            for (float left = dt; left > 0f; left -= 0.005f)
            {
                float h = Mathf.Min(left, 0.005f);
                _kick.Step(Vector3.zero, 420f, 30f, h);
                _turn.Step(Vector3.zero, 380f, 24f, h);
            }
            ref readonly Carry carry = ref Carries[(int)weapon.Id.Like()];
            float ready = WeaponViewModel.Ease(_ready), aim = WeaponViewModel.Ease(s.AdsProgress), run = WeaponViewModel.Ease(_run), up = Mathf.Max(ready, aim);
            Vector3 position = Vector3.Lerp(Vector3.Lerp(Vector3.Lerp(carry.Low, carry.Ready, ready), carry.Aim, aim), carry.Run, run);
            Quaternion rotation = Quaternion.Slerp(Quaternion.Slerp(Quaternion.Euler(carry.LowEuler), Quaternion.Euler(carry.ReadyEuler), up), Quaternion.Euler(carry.RunEuler), run);
            if (_lying > 0f) position = Vector3.Lerp(position, Vector3.Lerp(new Vector3(0.12f, 0.02f, 0.44f), carry.Aim + s_LyingShift, _both), _lying);
            GunRotation = Quaternion.Euler(pitch * Mathf.Lerp(0.35f, 1f, up) * (1f - 0.7f * run), yaw, 0f);

            Gun = ViewModelPose.At(position, rotation);
            if (gun.OneHanded) _cut.Apply(ref Gun, CutArc);
            Gun.MagazineShown = gun.SingleShot ? weapon.Magazine > 0 || s.Reloading : !gun.ShellByShell;
            Gun.Trigger = Mathf.Clamp01(1f - _sinceShot / 0.12f);
            Gun.Slide = Slide(gun, s, weapon, dt);
            if (s.Reloading && !gun.OneHanded)
            {
                if (gun.ShellByShell) WeaponViewModel.LoadShell(gun, s.ReloadLeft, config, ref Gun);
                else WeaponViewModel.ChangeMagazine(gun, 1f - s.ReloadLeft / config.reloadSeconds, _emptyReload, ref Gun);
            }
            Thrust(dt);
            float equip = config.equipSeconds > 0f ? WeaponViewModel.Ease(s.EquipLeft / config.equipSeconds) : 0f;
            Gun.Position += new Vector3(0.02f, -0.22f, -0.1f) * equip;
            Gun.Rotation = Quaternion.Euler(34f * equip, 0f, 0f) * Gun.Rotation;
            Gun.Position = (Gun.Position + _kick.Value) * _size;
            Gun.Rotation *= Quaternion.Euler(_turn.Value);
            _shock.Clench(ref Gun, FlingScale);
            _stagger.Fling(ref Gun, yaw, 0f, FlingScale);

            Armed = s.Life != LifeState.Dead && _busy < 0.5f && (s.Life == LifeState.Healthy ? _lying < 0.25f : _prop > 0f);
            float hold = Armed ? Mathf.Clamp01(1f - _busy * 2f) : 0f;
            if (_lying > 0f) hold *= s.Life == LifeState.Downed ? _prop : 1f - _lying * 4f;
            Gun.RightHold = hold;
            Gun.LeftHold = hold * Mathf.Max(1f - Mathf.Clamp01(_lying * 2f), _both) * (1f - _stagger.LetGo) * (1f - _tossing);
        }

        private float Slide(ViewModelRig gun, in SurvivorState s, in WeaponState weapon, float dt)
        {
            if (gun.PumpAction) return WeaponViewModel.Pump(_sinceShot);
            _slide = Mathf.MoveTowards(_slide, 0f, dt / 0.07f);
            if (gun.SlideLocksOpen && weapon.Magazine == 0 && !s.Reloading) return 1f;
            return Mathf.Sin(_slide * Mathf.PI * 0.5f);
        }

        private void Thrust(float dt)
        {
            if (_shove >= 1f) return;
            _shove = Mathf.Min(1f, _shove + dt / ShoveSeconds);
            float across = Mathf.Sin(WeaponViewModel.Between(_shove, 0f, 0.28f) * Mathf.PI * 0.5f) * (1f - WeaponViewModel.Ease(WeaponViewModel.Between(_shove, 0.45f, 1f)));
            float thrust = WeaponViewModel.Ease(WeaponViewModel.Between(_shove, 0.1f, 0.32f)) * (1f - WeaponViewModel.Ease(WeaponViewModel.Between(_shove, 0.45f, 0.95f)));
            Gun.Position += new Vector3(-0.02f * across, 0.03f * across, 0.17f * thrust);
            Gun.Rotation *= Quaternion.Euler(-10f * across, -58f * across, 15f * across);
        }
    }
}
