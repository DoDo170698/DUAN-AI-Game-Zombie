using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>Everything of the last stand that is not a body: cart, ground, lamps. Costs nothing while there is neither boss nor guard.</summary>
    internal sealed class BossStage
    {
        private readonly BossCart _cart;
        private readonly BossGround _ground;
        private readonly StageLights _lights;
        private readonly GuardLamp _torches;
        private readonly ZombieAnimator _animator;
        private Vector3 _feet;

        public BossStage(BossArt art, Transform parent, Mesh quad, ZombieAnimator animator, IMatchView view, int bones)
        {
            _animator = animator;
            _cart = new BossCart(art, parent, bones);
            _ground = new BossGround(art, quad, view.Level.Circles.Count);
            _lights = new StageLights(parent, view.Level.Circles);
            _torches = new GuardLamp(art, parent, view.Level.Circles.Count);
        }

        public BossCart Cart => _cart;
        /// <summary>Of the last frame, without the bodies and the cart: the fan, the circles, the beams.</summary>
        public int DrawCalls { get; private set; }

        public void Release() => _lights.Release();

        public void OnEvent(in GameplayEvent e)
        {
            if (e.Type == GameplayEventType.BossWave) _ground.Sweep(new Vector3(e.Position.x, _feet.y, e.Position.z), e.Direction);
        }

        /// <summary>After the animator, before the palette is filled.</summary>
        public void Update(IMatchView view, bool calm, float dt)
        {
            ref readonly BossState boss = ref view.Boss.State;
            int slot = boss.Act != BossAct.None && _animator.IsShowman(boss.Slot) ? boss.Slot : -1;
            if (slot >= 0) _feet = _animator.Position(slot);
            _cart.Update(boss, _animator, slot, calm, dt);
        }

        public void Draw(IMatchView view, Vector3 eye, bool calm, float dt)
        {
            ref readonly BossState boss = ref view.Boss.State;
            DrawCalls = _torches.Draw(view, _animator, eye);
            if (!_cart.IsShown && view.Boss.CircleCount == 0) return;
            DrawCalls += _ground.Draw(boss, view.Boss, view.Level.Circles, view.Config.Boss, _feet, calm ? 0.6f : 1f, dt);
            _lights.Update(boss, view.Boss, _cart, eye, calm, dt);
        }
    }
}
