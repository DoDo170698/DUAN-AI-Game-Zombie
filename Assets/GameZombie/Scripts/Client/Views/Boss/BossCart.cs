using GameZombie.Sim;
using UnityEngine;
using UnityEngine.Rendering;

namespace GameZombie.Client
{
    /// <summary>
    /// The cart behind the showman: one mesh for everything on it, moved by the same bone palette as the horde, in a slot of its
    /// own after the corpses. One batch, however many speakers and wheels there are. It stays where he falls.
    /// </summary>
    internal sealed class BossCart
    {
        private const float LampsDieSeconds = 0.8f, NightGlow = 4f, GlowSeconds = 1.2f, HotBeats = 2.2f, ShortedLamps = 0.08f;
        private const int CablePoints = 12;

        private readonly BossArt _art;
        private readonly LineRenderer _cable;
        private readonly Vector3[] _cableAt = new Vector3[CablePoints];
        private Vector3 _place;
        private Quaternion _turn = Quaternion.identity;
        private float _roll, _power = 1f, _clock, _glow = 1f;
        private bool _dead;

        /// <summary>Three rows of a matrix for each bone, and how the lamps shine; both go behind those of the last zombie.</summary>
        public readonly Vector4[] Rows;
        public readonly ZombieAnimator.Look[] Look = new ZombieAnimator.Look[1];

        public BossCart(BossArt art, Transform parent, int bones)
        {
            _art = art;
            Rows = new Vector4[bones * 3];
            _cable = new GameObject("Boss Cable").AddComponent<LineRenderer>();
            _cable.transform.SetParent(parent, false);
            _cable.sharedMaterial = art.Cable;
            _cable.positionCount = CablePoints;
            _cable.widthMultiplier = 0.028f;
            _cable.shadowCastingMode = ShadowCastingMode.Off;
            _cable.motionVectorGenerationMode = MotionVectorGenerationMode.Camera;
            _cable.enabled = false;
        }

        public bool IsShown { get; private set; }
        public int Broken { get; private set; }
        public Vector3 Place => _place;
        public Quaternion Turn => _turn;
        /// <summary>Brightness of the two groups of bulbs that blink and of those that do not.</summary>
        public Vector3 Lamps { get; private set; }

        /// <param name="slot">Of the showman, -1 once he is gone.</param>
        public void Update(in BossState boss, ZombieAnimator animator, int slot, bool calm, float dt)
        {
            bool alive = slot >= 0;
            if (!alive && !IsShown) return;
            bool appears = alive && (!IsShown || _dead);
            if (alive)
            {
                Vector3 before = _place;
                _turn = Quaternion.Euler(0f, animator.Yaw(slot), 0f);
                _place = BossLayout.CartOf(animator.Position(slot), _turn);
                if (appears) (_roll, _power, _clock, _glow, Broken) = (0f, 1f, 0f, 1f, 0);
                else _roll = Mathf.Repeat(_roll + Vector3.Dot(_place - before, _turn * Vector3.forward) / BossLayout.WheelRadius, Mathf.PI * 2f);
                Broken = Mathf.Max(Broken, BossLayout.BrokenIn(boss));
            }
            else Broken = BossLayout.Speakers;
            _dead = !alive;
            IsShown = true;
            _clock += dt;
            if (_dead || boss.Act == BossAct.Dying) _power = Mathf.Max(0f, _power - dt / LampsDieSeconds);
            bool shorted = alive && boss.Act == BossAct.Shorted;
            Lamps = SpecialZombieArt.BossLamps(_clock, calm, shorted) * _power;
            // The yard is dark from the first broken speaker on: now the cart is the brightest thing in it, and its bulbs run in
            // a ring, one round for each pair of beats. In the last number: 0 by day, to 1 where the light is, 2 at night without running.
            _glow = Mathf.MoveTowards(_glow, Broken > 0 ? NightGlow : 1f, dt * (NightGlow - 1f) / GlowSeconds);
            Vector3 bulbs = Lamps * _glow;
            float runs = Broken == 0 ? 0f : calm || shorted ? 2f : 1f - Mathf.Repeat(_clock * SpecialZombieArt.BossBeats * 0.5f, 1f);
            // While it is shorted all is dark but the speaker that can be hurt; the last number is 3 and which one it is. Its hot
            // edges swell a little more than twice a second, and stand still for whoever asked for fewer flashes.
            if (shorted && Broken < BossLayout.Speakers)
            {
                float swell = calm ? 0.8f : 0.7f + 0.3f * Mathf.Cos(_clock * HotBeats * Mathf.PI * 2f);
                (bulbs, runs) = (new Vector3(swell, 0f, ShortedLamps), 3f + Broken);
            }
            Look[0] = new ZombieAnimator.Look { Tint = new Vector4(bulbs.x, bulbs.y, bulbs.z, runs), State = new Vector4(0f, 0f, 1f, appears ? 1f : 0f) };

            Vector3 speed = alive ? _turn * Vector3.forward * animator.Speed(slot) : Vector3.zero;
            float shake = Mathf.Clamp01(speed.magnitude / 3f), beat = shorted || _power <= 0f ? 0f : Mathf.Exp(-5f * Mathf.Repeat(_clock * SpecialZombieArt.BossBeats, 1f));
            // Iron tyres on paving stones.
            Quaternion rattle = _turn * Quaternion.Euler(Mathf.Sin(_clock * 23f) * 0.35f * shake, 0f, Mathf.Sin(_clock * 17f) * 0.5f * shake);
            Write(BossLayout.BodyBone, Matrix4x4.TRS(_place, rattle, Vector3.one));
            for (int i = 0; i < BossLayout.Wheels; i++)
                Write(BossLayout.FirstWheel + i, Matrix4x4.TRS(_place + _turn * BossLayout.Wheel[i], _turn * Quaternion.Euler(_roll * Mathf.Rad2Deg, 0f, 0f), Vector3.one));
            for (int i = 0; i < BossLayout.Speakers; i++)
            {
                // What still plays jumps on the beat.
                float thump = i < Broken ? 0f : beat;
                Write(BossLayout.FirstSpeaker + i, Matrix4x4.TRS(_place + rattle * BossLayout.Speaker[i], rattle, new Vector3(1f + 0.012f * thump, 1f + 0.02f * thump, 1f + 0.03f * thump)));
            }
            DrawCable(animator, slot);
        }

        private void Write(int bone, in Matrix4x4 m)
        {
            Rows[bone * 3] = m.GetRow(0);
            Rows[bone * 3 + 1] = m.GetRow(1);
            Rows[bone * 3 + 2] = m.GetRow(2);
        }

        /// <summary>From the harness on his back to the post of the arch: it says that both belong together.</summary>
        private void DrawCable(ZombieAnimator animator, int slot)
        {
            _cable.enabled = slot >= 0 && !animator.IsFallen(slot);
            if (!_cable.enabled) return;
            Vector3 from = animator.Position(slot) + _turn * new Vector3(0.12f, 1.85f, -0.3f), to = _place + _turn * BossLayout.Post;
            for (int i = 0; i < CablePoints; i++)
            {
                float t = i / (CablePoints - 1f);
                _cableAt[i] = Vector3.Lerp(from, to, t) + Vector3.down * (0.55f * 4f * t * (1f - t));
            }
            _cable.SetPositions(_cableAt);
        }

        public Mesh MeshFor(float distance) => _art.Cart[Broken * BossArt.CartLods + (distance < 11f ? 0 : distance < 26f ? 1 : 2)];
        public Mesh ShadowMesh => _art.Cart[Broken * BossArt.CartLods + 2];
        public Material Material => _art.CartMaterial;
        public Bounds Bounds => new Bounds(_place + Vector3.up * 2f, new Vector3(6f, 5f, 6f));
    }
}
