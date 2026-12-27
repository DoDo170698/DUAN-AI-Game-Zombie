using GameZombie.Sim;
using UnityEngine;
using Random = UnityEngine.Random;

namespace GameZombie.Client
{
    /// <summary>The part of the combat effects that special zombies need: hard shells, the bursting speaker, current, and baskets.</summary>
    public sealed partial class CombatVfx
    {
        private const float BurstSeconds = 0.14f;
        private static readonly Color Plastic = new Color(0.72f, 0.6f, 0.5f, 1f), Plaster = new Color(0.62f, 0.57f, 0.52f, 0.5f), Shell = new Color(0.5f, 0.11f, 0.07f, 1f), Housing = new Color(0.07f, 0.07f, 0.075f, 1f),
            Hot = new Color(1f, 0.74f, 0.38f, 1f), Dull = new Color(0.4f, 0.42f, 0.45f, 1f),
            Rattan = new Color(0.46f, 0.35f, 0.19f, 1f), Leaf = new Color(0.17f, 0.33f, 0.1f, 1f), Live = new Color(0.55f, 0.8f, 1f, 1f), Smoke = new Color(0.16f, 0.155f, 0.15f, 0.65f);

        private Light _burst;
        private float _burstLeft;
        // The match first tells what the bullet rang off, then that the zombie was hit.
        private int _hardSlot = -1;
        private Vector3 _hardPoint;

        private void CreateSpecialPools()
        {
            _burst = CreateLight();
            _burst.name = "Speaker Burst";
            CreateBossPools();
        }

        private void OnSpecialEvent(in GameplayEvent e)
        {
            var kind = (SpecialKind)e.Param;
            if (e.Type == GameplayEventType.SpecialPartHit) (_hardSlot, _hardPoint) = (e.TargetId, e.Position);
            switch (e.Type)
            {
                case GameplayEventType.SpecialPartHit when kind == SpecialKind.Porter:
                    // Splints and leaves: neither the ring of a shell nor blood.
                    Chip(e.Position, -e.Direction, 4, Rattan, Plaster);
                    Chip(e.Position, -e.Direction, 2, Leaf, Plaster);
                    break;
                case GameplayEventType.SpecialPartHit:
                    if (IsClosedSpeaker(_runner.View, e))
                    {
                        // Grey and few: this box loses nothing, the one with the hot edges does.
                        Spark(e.Position, -e.Direction, 5, 3.5f, Dull);
                        Chip(e.Position, -e.Direction, 2, Dull, Plaster);
                        break;
                    }
                    // Bullets ring off a shell: sparks, never blood, so that nobody mistakes it for a hit that counts.
                    Spark(e.Position, -e.Direction, 9, 5f);
                    Chip(e.Position, -e.Direction, 3, kind == SpecialKind.Helmet ? Shell : Housing, Plaster);
                    break;
                case GameplayEventType.SpecialPartBroken when kind == SpecialKind.Helmet:
                    Chip(e.Position, e.Direction, 8, Shell, Plaster);
                    break;
                case GameplayEventType.SpecialPartBroken when kind == SpecialKind.Mannequin:
                    for (int i = 0; i < 4; i++) Chip(e.Position + Vector3.up * (0.45f - i * 0.28f), Random.onUnitSphere, 11, Plastic, Plaster);
                    break;
                case GameplayEventType.SpecialPartBroken when kind == SpecialKind.Speaker:
                    BurstSpeaker(e);
                    break;
                case GameplayEventType.SpecialPartBroken when kind == SpecialKind.Porter:
                    // What stays on the ground belongs to SpecialProps.
                    for (int i = 0; i < 4; i++) Chip(e.Position + Random.insideUnitSphere * 0.2f, e.Direction * 0.5f + Vector3.up * 0.3f, 8, i == 3 ? Leaf : Rattan, Plaster);
                    for (int i = 0; i < 5; i++) Emit(_smoke, e.Position + Random.insideUnitSphere * 0.2f, e.Direction * 0.4f + Random.insideUnitSphere * 0.8f, Random.Range(0.2f, 0.35f), Random.Range(0.5f, 1f), Plaster);
                    break;
                case GameplayEventType.ShockArc:
                    Vector3 way = e.Direction.normalized;
                    Spark(e.Position + e.Direction, Vector3.up * 0.3f - way * 0.4f, 12, 4.5f, Live);
                    if (e.Param == 0) Spark(e.Position, way * 0.5f + Vector3.up * 0.2f, 10, 5f, Live);
                    Emit(_smoke, e.Position + e.Direction, Vector3.up * 0.5f, 0.18f, 0.9f, Smoke * 0.6f);
                    break;
                case GameplayEventType.ShockBurst:
                    Spark(e.Position + Vector3.up * 0.9f, Vector3.up * 0.3f, 48, 9f, Live);
                    for (int i = 0; i < 7; i++) Emit(_smoke, e.Position + Vector3.up * Random.Range(0.5f, 1.5f) + Random.insideUnitSphere * 0.2f, Random.insideUnitSphere * 0.6f + Vector3.up * 0.7f, Random.Range(0.25f, 0.5f), Random.Range(0.9f, 1.8f), Smoke);
                    DustRing(e.Position, e.Value, 0f);
                    break;
                case GameplayEventType.PorterSweep:
                    // The baskets fly round to the right and take the dust with them.
                    DustRing(e.Position, e.Value, 3.4f);
                    break;
            }
        }

        /// <summary>The boss is shorted, and the shot went into a speaker whose turn has not come.</summary>
        internal static bool IsClosedSpeaker(IMatchView view, in GameplayEvent e) =>
            e.Type == GameplayEventType.SpecialPartHit && e.Param == (byte)SpecialKind.Showman && e.Amount == 0 && view != null && view.Boss.State.Act == BossAct.Shorted;

        private bool IsShell(int slot, out bool cracked)
        {
            ISpecialView specials = _runner.View.Specials;
            int index = specials.IndexOf(slot);
            cracked = index >= 0 && specials.Get(index).Phase == SpecialPhase.Cracked;
            return index >= 0 && specials.Get(index).Kind == SpecialKind.Mannequin;
        }

        /// <summary>A helmet and a speaker do not bleed, and plastic only does once it is cracked.</summary>
        private bool HitShell(in GameplayEvent e)
        {
            if (_runner.View.Specials.IndexOf(e.TargetId) is var index && index >= 0 && _runner.View.Specials.Get(index).Kind == SpecialKind.Showman)
            {
                // Only his speakers can be hurt: dust off his coat, never blood.
                Chip(e.Position, -e.Direction, 2, Sequins, Plaster);
                return true;
            }
            if (!IsShell(e.TargetId, out bool cracked)) return e.TargetId == _hardSlot && e.Position == _hardPoint;
            Chip(e.Position, -e.Direction, cracked ? 6 : 3, Plastic, Plaster);
            return !cracked;
        }

        private void Chip(Vector3 point, Vector3 way, int count, Color color, Color dust)
        {
            Emit(_smoke, point, way * 0.5f + Random.insideUnitSphere * 0.3f, Random.Range(0.1f, 0.17f), Random.Range(0.3f, 0.6f), dust);
            for (int i = count; i > 0; i--)
                Emit(_drops, point, (way + Random.insideUnitSphere * 0.8f) * Random.Range(0.9f, 3.2f) + Vector3.up * 0.7f, Random.Range(0.025f, 0.07f), Random.Range(0.35f, 0.75f), color * Random.Range(0.8f, 1.1f));
        }

        private void Spark(Vector3 point, Vector3 way, int count, float speed) => Spark(point, way, count, speed, Hot);

        private void Spark(Vector3 point, Vector3 way, int count, float speed, Color color)
        {
            Color hot = color * Mathf.Lerp(0.5f, 1f, _flashScale);
            for (int i = count; i > 0; i--)
                Emit(_sparks, point, (way + Random.insideUnitSphere * 0.95f) * Random.Range(0.3f * speed, speed), Random.Range(0.006f, 0.013f), Random.Range(0.12f, 0.4f), hot);
        }

        private void BurstSpeaker(in GameplayEvent e)
        {
            ZombieState zombie = _runner.View.Zombies.Get(e.TargetId);
            Vector3 back = Quaternion.Euler(0f, zombie.Yaw, 0f) * Vector3.back;
            Vector3 box = e.Position + back * 0.1f;
            Spark(box, back * 0.4f + Vector3.up * 0.4f, 44, 8f);
            for (int i = 0; i < 3; i++) Chip(box, back, 8, Housing, Plaster);
            for (int i = 0; i < 9; i++)
                Emit(_smoke, box + Random.insideUnitSphere * 0.15f, back * 0.7f + Random.insideUnitSphere + Vector3.up * 0.5f, Random.Range(0.25f, 0.5f), Random.Range(0.8f, 1.7f), Smoke);
            float radius = _runner.View.Config.Specials.burstRadius;
            _burstLeft = BurstSeconds;
            // The wave itself belongs to SpecialProps; dust along its way says how far it reached after it is gone.
            DustRing(zombie.Position, radius, 0f);
            _burst.transform.position = box + Vector3.up * 0.35f;
        }

        /// <param name="swirl">Metres a second round the middle, to the right.</param>
        private void DustRing(Vector3 feet, float radius, float swirl)
        {
            for (int i = 0; i < 28; i++)
            {
                float angle = i * Mathf.PI * 2f / 28f;
                var way = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                Emit(_smoke, feet + Vector3.up * 0.12f + way * (radius * 0.55f), way * (radius * 1.5f) + Vector3.Cross(Vector3.up, way) * swirl + Vector3.up * 0.3f, 0.3f, Random.Range(0.7f, 1.1f), Plaster);
            }
        }

        private void DrawSpecialEffects(float dt)
        {
            DrawBossEffects(dt);
            if (_burstLeft <= 0f) return;
            _burstLeft -= Mathf.Min(dt, 0.6f * BurstSeconds);
            _burst.enabled = _burstLeft > 0f && _flashScale >= 1f;
        }
    }
}
