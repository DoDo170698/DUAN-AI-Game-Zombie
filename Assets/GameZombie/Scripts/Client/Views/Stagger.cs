using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>
    /// What a blow that throws somebody does to him: he tips over the way he flies while his arms stay behind, his feet catch him,
    /// he sways to the side and stands again. The same for the eyes and hands of the player and for the bodies of the others. It
    /// only illustrates; the match moves him. Directions are those of the world, so whoever turns while he reels tips the same way.
    /// </summary>
    internal struct Stagger
    {
        /// <summary>SpecialConfig.throwSeconds and throwDistance: so long he has no ground under his feet, and so far is a full blow.</summary>
        private const float Flight = 0.35f, FullDistance = 3f;
        private const float Seconds = 1.7f;
        /// <summary>So long the blow pushes. With the springs below this speed then tips him by 1.</summary>
        private const float PushSeconds = 0.08f, TipSpeed = 14.8f;

        private WeaponViewModel.Spring _body, _arms;
        private Vector3 _way;
        private float _since, _force;
        private bool _running, _landed;

        public bool Running => _running;
        /// <summary>How far he is off his balance, level: 1 = as far as a full blow tips him.</summary>
        public Vector3 Lean => _body.Value;
        /// <summary>1 = no ground under his feet.</summary>
        public float Airborne => _running ? WeaponViewModel.Ease(_since / 0.07f) * (1f - WeaponViewModel.Ease(WeaponViewModel.Between(_since, Flight - 0.08f, Flight))) : 0f;
        /// <summary>Metres off the ground: as high as somebody gets who is in the air for so long.</summary>
        public float Height => _running && _since < Flight ? 0.6f * _force * (_since / Flight) * (1f - _since / Flight) : 0f;
        /// <summary>1 = deep in his knees, right after his feet are back.</summary>
        public float Caught => _running ? Mathf.Min(1f, _force) * WeaponViewModel.Ease(WeaponViewModel.Between(_since, Flight - 0.1f, Flight + 0.18f)) *
                                          (1f - WeaponViewModel.Ease(WeaponViewModel.Between(_since, Flight + 0.18f, Flight + 0.65f))) : 0f;
        /// <summary>1 = the left hand has let go of the gun and looks for a hold.</summary>
        public float LetGo => _running ? WeaponViewModel.Ease(WeaponViewModel.Between(_since, 0.02f, 0.18f)) * (1f - WeaponViewModel.Ease(WeaponViewModel.Between(_since, 0.34f, 0.7f))) : 0f;

        public void Throw(Vector3 way, float metres)
        {
            way.y = 0f;
            if (way.sqrMagnitude < 1e-6f) return;
            _way = way.normalized;
            _force = Mathf.Clamp(metres / FullDistance, 0.5f, 1.25f);
            _since = 0f;
            _running = true;
            _landed = false;
            _arms.Speed += (Vector3.up * 0.85f - _way * 1.15f) * _force;
        }

        public void Step(float dt)
        {
            if (!_running) return;
            for (float left = dt; left > 0f; left -= 0.005f)
            {
                float h = Mathf.Min(left, 0.005f), push = Mathf.Min(h, PushSeconds - _since);
                if (push > 0f) _body.Speed += _way * (TipSpeed * _force * push / PushSeconds);
                _since += h;
                if (!_landed && _since >= Flight) Land();
                _body.Step(Vector3.zero, 81f, 6.3f, h);
                _arms.Step(Vector3.zero, 95f, 8f, h);
            }
            if (_since >= Seconds) this = default;
        }

        /// <summary>One foot comes down too late: a sway across the way he came. The arms fly on.</summary>
        private void Land()
        {
            _landed = true;
            _body.Speed += new Vector3(_way.z, 0f, -_way.x) * (TipSpeed * 0.6f * _force);
            _arms.Speed += (_way * 0.6f + Vector3.down * 0.5f) * _force;
        }

        /// <summary>
        /// Degrees the view of somebody who looks along yaw tips. pitch has to stay small: bullets go to where he looks, not to the
        /// middle of a picture that has tipped away from there. roll turns the picture around that middle and does no harm.
        /// </summary>
        public Vector3 Tilt(float yaw, float pitch, float roll)
        {
            Vector3 lean = Quaternion.Inverse(Quaternion.Euler(0f, yaw, 0f)) * _body.Value;
            return new Vector3(lean.z * pitch, 0f, -lean.x * roll);
        }

        /// <summary>Metres the eyes go along. A survivor is 0.35 m thick, so they never get into a wall he is thrown against.</summary>
        public Vector3 EyeShift => _body.Value * 0.1f + Vector3.up * (0.5f * Height - 0.09f * Caught);

        /// <summary>
        /// The gun goes where the arms go. yaw: of the space of the pose. aim: with the sights up it sinks instead of rising into
        /// the middle of the view. most: 1 for the player, more where it is seen from far away.
        /// </summary>
        public void Fling(ref ViewModelPose pose, float yaw, float aim, float most)
        {
            if (!_running) return;
            Vector3 arms = Quaternion.Inverse(Quaternion.Euler(0f, yaw, 0f)) * _arms.Value * (most * Mathf.Lerp(1f, 0.6f, aim));
            arms.y = Mathf.Lerp(arms.y, -0.8f * Mathf.Abs(arms.y), aim);
            // Not into his own eyes.
            if (arms.z < 0f) arms.z *= 0.5f;
            pose.Position += arms;
            pose.Rotation = Quaternion.Euler(arms.y * -190f, arms.x * 130f, arms.x * -210f) * pose.Rotation;
            float off = LetGo * Mathf.Lerp(1f, 0.5f, aim) * most;
            pose.LeftShift += new Vector3(-0.09f, -0.02f, 0.03f) * off;
            pose.LeftOpen = Mathf.Max(pose.LeftOpen, Mathf.Clamp01(off));
        }
    }
}
