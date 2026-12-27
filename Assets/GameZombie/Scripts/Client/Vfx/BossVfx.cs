using GameZombie.Sim;
using UnityEngine;
using Random = UnityEngine.Random;

namespace GameZombie.Client
{
    /// <summary>The part of the combat effects that the last stand needs. All of it comes from the pools of the others, and one line for the arc.</summary>
    public sealed partial class CombatVfx
    {
        private const int ArcPoints = 9;
        private const float ArcSeconds = 0.09f, SputterSeconds = 0.11f, SmoulderSeconds = 0.35f, BreakLightSeconds = 0.2f;
        private static readonly Color Sequins = new Color(0.45f, 0.02f, 0.08f, 1f), Soot = new Color(0.12f, 0.115f, 0.11f, 0.6f), Wood = new Color(0.3f, 0.13f, 0.11f, 1f), Arc = new Color(0.72f, 0.88f, 1f, 1f);

        private readonly Vector3[] _arcAt = new Vector3[ArcPoints];
        private LineRenderer _arc;
        private float _arcLeft, _sputterIn, _smoulderIn;
        private int _torn, _sputterSide = 1;
        private bool _bossSeen;
        private Vector3 _cart;
        private Quaternion _cartTurn;

        private void CreateBossPools()
        {
            _arc = CreateTracer();
            _arc.name = "Boss Arc";
            _arc.positionCount = ArcPoints;
            _arc.startWidth = _arc.endWidth = 0.03f;
            _arc.startColor = _arc.endColor = Arc * 1.6f;
        }

        private void OnBossEvent(in GameplayEvent e)
        {
            switch (e.Type)
            {
                case GameplayEventType.BossWave:
                    DustWave(e.Position, e.Direction);
                    break;
                case GameplayEventType.BossShorted:
                    for (int side = -1; side <= 1; side += 2) SparkFromSide(side, 30, 7f);
                    break;
                case GameplayEventType.BossSpeakerBroken:
                    TearSpeaker(Mathf.Clamp(e.Param - 1, 0, BossLayout.Speakers - 1));
                    break;
                case GameplayEventType.BossKilled:
                    for (int i = 0; i < BossLayout.Speakers; i++) Spark(OnCart(BossLayout.Hole[i]), Vector3.up + _cartTurn * Vector3.forward * 0.5f, 14, 6f);
                    break;
                case GameplayEventType.SwitchThrown:
                    Spark(e.Position, Vector3.up * 0.5f, 10, 3.5f);
                    break;
                case GameplayEventType.SwitchBurnt:
                    Spark(e.Position, Vector3.up, 36, 6f);
                    for (int i = 0; i < 7; i++) Puff(e.Position, Vector3.up * 0.9f, 0.35f, 2f, Soot);
                    break;
            }
        }

        /// <summary>From the upper edge of the speaker that is open now.</summary>
        private Vector3 SparkFromSide(int side, int count, float speed)
        {
            Bounds box = BossLayout.BoxOf(Mathf.Min(_torn, BossLayout.Speakers - 1));
            Vector3 at = OnCart(box.center + Vector3.Scale(box.extents, new Vector3(side, Random.Range(0.2f, 0.9f), Random.Range(-0.8f, 0.8f))));
            Spark(at, _cartTurn * new Vector3(side, 0.45f, 0f), count, speed);
            return at;
        }

        private Vector3 OnCart(Vector3 local) => _cart + _cartTurn * local;

        private void Puff(Vector3 at, Vector3 way, float size, float seconds, Color color) =>
            Emit(_smoke, at + Random.insideUnitSphere * 0.12f, way + Random.insideUnitSphere * 0.35f, size * Random.Range(0.7f, 1.2f), seconds * Random.Range(0.7f, 1.2f), color);

        /// <summary>Dust that is blown out of the fan and stops at its rim.</summary>
        private void DustWave(Vector3 feet, Vector3 way)
        {
            BossConfig config = _runner.View.Config.Boss;
            way.y = 0f;
            Quaternion ahead = way.sqrMagnitude > 0.01f ? Quaternion.LookRotation(way) : Quaternion.identity;
            const int rays = 13;
            for (int ray = 0; ray < rays; ray++)
            {
                Vector3 to = ahead * Quaternion.Euler(0f, config.waveAngle * ((ray + 0.5f) / rays - 0.5f), 0f) * Vector3.forward;
                for (int k = 0; k < 3; k++)
                {
                    float start = config.waveRange * (0.12f + 0.27f * k);
                    Emit(_smoke, feet + to * start + Vector3.up * 0.15f, to * ((config.waveRange - start) * 1.5f) + Vector3.up * 0.4f, 0.3f + 0.1f * k, Random.Range(0.6f, 0.95f), new Color(0.6f, 0.57f, 0.52f, 0.38f));
                }
            }
        }

        private void TearSpeaker(int speaker)
        {
            _torn = Mathf.Max(_torn, speaker + 1);
            Vector3 hole = OnCart(BossLayout.Hole[speaker]), front = _cartTurn * Vector3.forward;
            Spark(hole, front + Vector3.up * 0.5f, 48, 9f);
            for (int i = 0; i < 4; i++) Chip(hole + Random.insideUnitSphere * 0.25f, front, 9, i % 2 == 0 ? Wood : Housing, Plaster);
            for (int i = 0; i < 10; i++) Puff(hole, front * 0.8f + Vector3.up * 0.6f, 0.45f, 1.9f, Soot);
            _burst.transform.position = hole + front * 0.5f;
            _burstLeft = BreakLightSeconds;
        }

        private void DrawBossEffects(float dt)
        {
            ref readonly BossState boss = ref _runner.View.Boss.State;
            if (boss.Act != BossAct.None)
            {
                ref readonly ZombieState body = ref _runner.View.Zombies.Get(boss.Slot);
                if (body.Mode != ZombieMode.Inactive)
                {
                    _cartTurn = Quaternion.Euler(0f, body.Yaw, 0f);
                    _cart = BossLayout.CartOf(body.Position, _cartTurn);
                    _bossSeen = true;
                }
                // Whoever joins late sees the smoke too.
                _torn = Mathf.Max(_torn, BossLayout.BrokenIn(boss));
            }
            if (!_bossSeen) return;
            if (_torn > 0 && (_smoulderIn -= dt) <= 0f)
            {
                _smoulderIn = SmoulderSeconds;
                Puff(OnCart(BossLayout.Hole[Random.Range(0, _torn)]), Vector3.up * 0.8f, 0.22f, 1.8f, Soot * new Color(1f, 1f, 1f, 0.6f));
            }
            bool shorted = boss.Act == BossAct.Shorted;
            if (shorted && (_sputterIn -= dt) <= 0f)
            {
                _sputterIn = SputterSeconds;
                // Out of the open one only, to the left and to the right in turn: that is where to shoot.
                _sputterSide = -_sputterSide;
                Vector3 at = SparkFromSide(_sputterSide, 6, 4.5f);
                if (Random.value < 0.2f) Puff(at, Vector3.up, 0.2f, 1f, Soot);
            }
            ShowArc(shorted, dt);
        }

        /// <summary>A crooked line of light that jumps from the speaker that is open now to the arch, never to a closed one. It never blinks.</summary>
        private void ShowArc(bool shorted, float dt)
        {
            if (_arc.enabled != shorted) _arc.enabled = shorted;
            if (!shorted || (_arcLeft -= dt) > 0f) return;
            _arcLeft = _flashScale < 1f ? 0.5f : ArcSeconds;
            int open = Mathf.Min(_torn, BossLayout.Speakers - 1);
            Vector3 from = OnCart(BossLayout.Hole[open]), to = OnCart(Vector3.Scale(BossLayout.Post, new Vector3(Random.value < 0.5f ? 1f : -1f, 1f, 1f)));
            for (int i = 0; i < ArcPoints; i++)
            {
                float t = i / (ArcPoints - 1f);
                _arcAt[i] = Vector3.Lerp(from, to, t) + (i == 0 || i == ArcPoints - 1 ? Vector3.zero : Random.insideUnitSphere * 0.16f) + _cartTurn * Vector3.forward * (0.25f * 4f * t * (1f - t));
            }
            _arc.SetPositions(_arcAt);
        }
    }
}
