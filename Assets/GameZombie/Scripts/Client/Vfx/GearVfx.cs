using System.Collections.Generic;
using GameZombie.Host;
using GameZombie.Sim;
using UnityEngine;
using Random = UnityEngine.Random;

namespace GameZombie.Client
{
    /// <summary>
    /// The part of the combat effects that belongs to what one finds: things thrown and where they would land, shells and arrows
    /// on their way, explosions, burning petrol, burning zombies, and the marks of special rounds.
    /// </summary>
    public sealed partial class CombatVfx
    {
        private const int FireLights = 4, MostArrows = 14;
        private const float ArrowSpeed = 75f, ArrowSeconds = 25f, BlastSeconds = 0.26f, FlamesOfBody = 15f;
        private static readonly Color Flame = new Color(1f, 0.46f, 0.13f, 0.85f), FlameCore = new Color(1f, 0.72f, 0.32f, 0.9f), BlackSmoke = new Color(0.075f, 0.07f, 0.068f, 0.6f),
            Dirt = new Color(0.17f, 0.14f, 0.11f, 1f), GlassGreen = new Color(0.2f, 0.36f, 0.2f, 1f), White = new Color(0.86f, 0.93f, 1f, 1f);

        private struct Thrown { public Transform Body; public GearKind Kind; public Vector3 From, Way; public float Age, Seconds; }
        private struct Lying { public Transform Body; public GearKind Kind; public Vector3 Place; public float Left, Next; public int Light; }
        private struct Blaze { public Vector3 Place; public float Left, Flames, Fumes; public int Light; }
        private struct Shot { public Transform Body; public Vector3 From, To; public float Age, Seconds, Left; public bool Bursts; }

        private readonly List<Thrown> _thrown = new List<Thrown>(8);
        private readonly List<Lying> _lying = new List<Lying>(8);
        private readonly List<Blaze> _blazes = new List<Blaze>(8);
        private readonly List<Shot> _shotsOnTheWay = new List<Shot>(MostArrows + 4);
        private readonly Light[] _fires = new Light[FireLights];
        private readonly bool[] _fireTaken = new bool[FireLights];
        private readonly Vector3[] _arcPoints = new Vector3[ThrowPath.MostPoints];
        private float[] _burnLeft, _burnDue;
        private ParticleSystem _fire;
        private Light _blast;
        private float _blastLeft, _blastStrength;
        private LineRenderer _throwArc, _landing;

        /// <summary>The player holds the button for throwing: show where it would land.</summary>
        internal bool Raising { get; set; }

        private void CreateGearPools()
        {
            _fire = CreateParticles("Fire", _art.Fire != null ? _art.Fire : _art.Glow, 900, -0.12f, 2, stretch: 0f, grow: 1.5f);
            for (int i = 0; i < FireLights; i++)
            {
                _fires[i] = CreateLight();
                _fires[i].name = "Fire Light";
                _fires[i].color = new Color(1f, 0.55f, 0.22f);
                _fires[i].range = 11f;
            }
            _blast = CreateLight();
            _blast.name = "Blast Light";
            _blast.range = 24f;
            _throwArc = CreateLine("Throw Arc", 0.012f, 0.022f);
            _landing = CreateLine("Throw Landing", 0.02f, 0.02f);
            _landing.loop = true;
            _landing.positionCount = 28;
        }

        private LineRenderer CreateLine(string label, float from, float to)
        {
            LineRenderer line = CreateTracer();
            line.name = label;
            line.startWidth = from;
            line.endWidth = to;
            line.startColor = new Color(1f, 0.86f, 0.55f, 0.12f);
            line.endColor = new Color(1f, 0.78f, 0.4f, 0.75f);
            return line;
        }

        /// <returns>False for an event that is none of this part's business.</returns>
        private bool OnGearEvent(in GameplayEvent e)
        {
            switch (e.Type)
            {
                case GameplayEventType.GearThrown: Launch(e); return true;
                case GameplayEventType.GearLanded: Land(e); return true;
                case GameplayEventType.Exploded: Explode(e); return true;
                case GameplayEventType.ZombieBurning:
                    Burns(e.TargetId, e.Value);
                    return true;
                default: return false;
            }
        }

        private void Burns(int slot, float seconds)
        {
            if (_burnLeft == null || slot >= _burnLeft.Length)
            {
                System.Array.Resize(ref _burnLeft, slot + 64);
                System.Array.Resize(ref _burnDue, slot + 64);
            }
            _burnLeft[slot] = Mathf.Max(_burnLeft[slot], seconds);
        }

        // ------------------------------------------------------------------------------------------- bullets

        private void Impact(in GameplayEvent e)
        {
            var weapon = (WeaponId)e.Param;
            Vector3 from = Muzzle(e.ActorId);
            if (weapon == WeaponId.Launcher || weapon == WeaponId.Crossbow)
            {
                Shoot(weapon, from, e.Position, stays: e.Direction != Vector3.zero);
                return;
            }
            ShowTracer(from, e.Position, e.Rounds);
            if (e.Direction != Vector3.zero) HitWorld(e.Position, e.Direction, weapon);
            Vector3 back = (from - e.Position).normalized;
            switch (e.Rounds)
            {
                case RoundKind.Fire:
                    for (int i = 0; i < 3; i++) Emit(_fire, e.Position + back * 0.05f, back * 0.6f + Random.insideUnitSphere * 0.7f, Random.Range(0.14f, 0.28f), Random.Range(0.14f, 0.3f), Flame);
                    Spark(e.Position, back * 0.6f, 3, 4f, Hot);
                    break;
                case RoundKind.Blast when e.Amount == 0:
                    Vector3 middle = e.Position + back * 0.2f;
                    for (int i = 0; i < 7; i++) Emit(_fire, middle + Random.insideUnitSphere * 0.1f, Random.insideUnitSphere * 2.6f + back, Random.Range(0.3f, 0.6f), Random.Range(0.1f, 0.2f), i < 3 ? FlameCore : Flame);
                    for (int i = 0; i < 4; i++) Emit(_smoke, middle, Random.insideUnitSphere * 1.2f + Vector3.up * 0.4f, Random.Range(0.35f, 0.6f), Random.Range(0.5f, 1f), BlackSmoke);
                    Spark(middle, back * 0.4f, 12, 8f, Hot);
                    FlashOf(middle, 0.35f);
                    break;
                case RoundKind.Pierce:
                    Spark(e.Position, back * 0.5f, 4, 6f, White);
                    break;
            }
        }

        private static Color TracerColor(RoundKind rounds) =>
            rounds == RoundKind.Fire ? new Color(1f, 0.45f, 0.12f, 1f) : rounds == RoundKind.Blast ? new Color(1f, 0.7f, 0.3f, 0.9f)
            : rounds == RoundKind.Pierce ? new Color(0.62f, 0.85f, 1f, 0.95f) : new Color(1f, 0.82f, 0.5f, 0.55f);

        /// <summary>A shell bursts where it arrives, an arrow stays in the wall.</summary>
        private void Shoot(WeaponId weapon, Vector3 from, Vector3 to, bool stays)
        {
            bool shell = weapon == WeaponId.Launcher;
            GameObject prefab = _loot == null ? null : shell ? _loot.Shell : _loot.Arrow;
            if (prefab == null) return;
            Vector3 way = to - from;
            float reach = way.magnitude;
            if (reach < 0.3f) return;
            Transform body = Instantiate(prefab, from, Quaternion.LookRotation(way), transform).transform;
            float speed = shell ? _runner.View.Config.Gear.shellSpeed : ArrowSpeed;
            _shotsOnTheWay.Add(new Shot { Body = body, From = from, To = to, Seconds = reach / speed, Left = shell ? 0f : stays ? ArrowSeconds : 0f, Bursts = shell });
            if (_shotsOnTheWay.Count <= MostArrows) return;
            Destroy(_shotsOnTheWay[0].Body.gameObject);
            _shotsOnTheWay.RemoveAt(0);
        }

        private void FollowShots(float dt)
        {
            for (int i = _shotsOnTheWay.Count - 1; i >= 0; i--)
            {
                Shot shot = _shotsOnTheWay[i];
                bool flies = shot.Age < shot.Seconds;
                shot.Age += dt;
                if (flies)
                {
                    float t = Mathf.Clamp01(shot.Age / shot.Seconds);
                    Vector3 place = Vector3.Lerp(shot.From, shot.To, t);
                    // Its point goes in a hand's breadth.
                    if (t >= 1f && !shot.Bursts) place -= (shot.To - shot.From).normalized * 0.13f;
                    if (shot.Bursts) Emit(_smoke, shot.Body.position, Random.insideUnitSphere * 0.15f, 0.12f, Random.Range(0.4f, 0.8f), Plaster);
                    shot.Body.position = place;
                }
                _shotsOnTheWay[i] = shot;
                if (shot.Age < shot.Seconds + shot.Left) continue;
                Destroy(shot.Body.gameObject);
                _shotsOnTheWay.RemoveAt(i);
            }
        }

        // -------------------------------------------------------------------------------------------- throwing

        private void Launch(in GameplayEvent e)
        {
            var kind = (GearKind)e.Param;
            Transform body = _loot != null ? _loot.Loose(kind, transform, GameLayers.Interactable) : null;
            if (body == null) return;
            body.position = e.Position;
            _thrown.Add(new Thrown { Body = body, Kind = kind, From = e.Position, Way = e.Direction, Seconds = Mathf.Max(0.05f, e.Value) });
        }

        private void FollowThrown(float dt)
        {
            float gravity = _runner.View.Config.Gear.throwGravity;
            for (int i = _thrown.Count - 1; i >= 0; i--)
            {
                Thrown thing = _thrown[i];
                thing.Age += dt;
                float t = Mathf.Clamp01(thing.Age / thing.Seconds);
                // The fall is the same as in the match; only where it bounced off a wall does it cut the corner.
                Vector3 up = Vector3.up * (0.5f * gravity * thing.Seconds * thing.Seconds * t * (1f - t));
                thing.Body.position = thing.From + thing.Way * t + up;
                Vector3 side = Vector3.Cross(Vector3.up, thing.Way);
                thing.Body.rotation = Quaternion.AngleAxis(thing.Age * 620f, side.sqrMagnitude > 1e-4f ? side.normalized : Vector3.right);
                if (thing.Kind == GearKind.Molotov) Emit(_fire, thing.Body.position + thing.Body.up * 0.15f, Vector3.up * 0.4f, Random.Range(0.1f, 0.18f), 0.2f, Flame);
                _thrown[i] = thing;
                // The event of its landing takes it away; this is for one that never came.
                if (thing.Age < thing.Seconds + 1f) continue;
                Destroy(thing.Body.gameObject);
                _thrown.RemoveAt(i);
            }
        }

        private void Land(in GameplayEvent e)
        {
            var kind = (GearKind)e.Param;
            Transform body = null;
            for (int i = 0; i < _thrown.Count && body == null; i++)
            {
                if (_thrown[i].Kind != kind || (_thrown[i].From + _thrown[i].Way - e.Position).sqrMagnitude > 0.05f) continue;
                body = _thrown[i].Body;
                _thrown.RemoveAt(i);
            }
            if (kind == GearKind.Molotov)
            {
                if (body != null) Destroy(body.gameObject);
                Chip(e.Position + Vector3.up * 0.05f, Vector3.up * 1.2f, 16, GlassGreen, Plaster);
                for (int i = 0; i < 26; i++)
                {
                    Vector2 way = Random.insideUnitCircle;
                    Emit(_fire, e.Position + Vector3.up * 0.15f, new Vector3(way.x * 7f, Random.Range(0.6f, 3.4f), way.y * 7f), Random.Range(0.4f, 0.9f), Random.Range(0.25f, 0.55f), i % 3 == 0 ? FlameCore : Flame);
                }
                Scorch(e.Position, 3.4f, 0.8f);
                _blazes.Add(new Blaze { Place = e.Position, Left = e.Value, Light = TakeLight() });
                return;
            }
            if (body == null) body = _loot != null ? _loot.Loose(kind, transform, GameLayers.Interactable) : null;
            if (body != null) body.SetPositionAndRotation(e.Position + Vector3.up * 0.045f, Quaternion.Euler(90f, Random.Range(0f, 360f), 0f));
            _lying.Add(new Lying { Body = body, Kind = kind, Place = e.Position, Left = e.Value, Light = kind == GearKind.Firecracker ? TakeLight() : -1 });
        }

        private void FollowLying(float dt)
        {
            for (int i = _lying.Count - 1; i >= 0; i--)
            {
                Lying thing = _lying[i];
                thing.Left -= dt;
                if (thing.Kind == GearKind.Firecracker) Crackle(ref thing, dt);
                _lying[i] = thing;
                // A grenade waits for its explosion.
                if (thing.Left > (thing.Kind == GearKind.Grenade ? -1f : 0f)) continue;
                TakeAway(i);
            }
        }

        private void TakeAway(int lying)
        {
            if (_lying[lying].Body != null) Destroy(_lying[lying].Body.gameObject);
            FreeLight(_lying[lying].Light);
            _lying.RemoveAt(lying);
        }

        private void Crackle(ref Lying thing, float dt)
        {
            thing.Next -= dt;
            if (thing.Light >= 0) _fires[thing.Light].enabled = false;
            if (thing.Next > 0f) return;
            thing.Next = Random.Range(0.035f, 0.11f);
            Vector2 around = Random.insideUnitCircle * 0.3f;
            Vector3 at = thing.Place + new Vector3(around.x, 0.06f, around.y);
            Emit(_fire, at, Vector3.up * 0.2f, Random.Range(0.12f, 0.26f), 0.06f, FlameCore * Mathf.Lerp(0.4f, 1f, _flashScale));
            Spark(at, Vector3.up * 0.8f, 5, 4.5f, Hot);
            Emit(_drops, at, new Vector3(around.x * 5f, Random.Range(1.2f, 2.6f), around.y * 5f), Random.Range(0.012f, 0.03f), 0.6f, new Color(0.55f, 0.05f, 0.04f, 1f));
            if (Random.value < 0.5f) Emit(_smoke, at, new Vector3(around.x, 0.6f, around.y), Random.Range(0.25f, 0.45f), Random.Range(0.8f, 1.6f), Plaster);
            if (_flashScale < 1f || thing.Light < 0) return;
            Light(thing.Light, at + Vector3.up * 0.35f, 1.6f);
        }

        // ------------------------------------------------------------------------------------- bangs and fires

        private void Explode(in GameplayEvent e)
        {
            if (e.Param == (byte)GearKind.Grenade)
            {
                for (int i = 0; i < _lying.Count; i++)
                {
                    if (_lying[i].Kind != GearKind.Grenade || (_lying[i].Place - e.Position).sqrMagnitude > 0.05f) continue;
                    TakeAway(i);
                    break;
                }
            }
            float size = e.Value / 5.5f;
            Vector3 place = e.Position + Vector3.up * 0.35f;
            for (int i = 0; i < 30; i++)
                Emit(_fire, place + Random.insideUnitSphere * (0.4f * size), (Random.insideUnitSphere + Vector3.up * 0.5f) * (Random.Range(2.5f, 9f) * size), Random.Range(0.8f, 1.9f) * size, Random.Range(0.16f, 0.42f),
                    (i % 3 == 0 ? FlameCore : Flame) * Mathf.Lerp(0.5f, 1f, _flashScale));
            for (int i = 0; i < 20; i++)
                Emit(_smoke, place + Random.insideUnitSphere * (0.7f * size), (Random.insideUnitSphere + Vector3.up * 0.7f) * (Random.Range(1f, 4.5f) * size), Random.Range(0.9f, 1.8f) * size, Random.Range(1.1f, 2.8f), BlackSmoke);
            Spark(place, Vector3.up * 0.5f, 46, 15f, Hot);
            for (int i = 0; i < 22; i++)
                Emit(_drops, place, (Random.insideUnitSphere + Vector3.up * 0.9f) * Random.Range(3f, 8f), Random.Range(0.02f, 0.07f), Random.Range(0.6f, 1.2f), Dirt * Random.Range(0.7f, 1.3f));
            DustRing(e.Position, e.Value * 0.8f, 0f);
            Scorch(e.Position, 2.8f * size, 1f);
            FlashOf(place + Vector3.up * 0.8f, 1f);
        }

        private void FlashOf(Vector3 place, float strength)
        {
            if (_flashScale < 1f || strength * BlastSeconds < _blastStrength * _blastLeft) return;
            _blastLeft = BlastSeconds;
            _blastStrength = strength;
            _blast.transform.position = place;
            _blast.enabled = true;
        }

        private void Scorch(Vector3 place, float size, float opacity)
        {
            if (Physics.Raycast(place + Vector3.up * 0.5f, Vector3.down, out RaycastHit floor, 1.6f, GameLayers.WorldMask))
                _bulletMarks.Add(floor.point, floor.normal, Random.onUnitSphere, size, 8 + Random.Range(0, 2), opacity, 0f);
        }

        private void FollowBlazes(float dt)
        {
            float radius = _runner.View.Config.Gear.fireRadius;
            for (int i = _blazes.Count - 1; i >= 0; i--)
            {
                Blaze blaze = _blazes[i];
                blaze.Left -= dt;
                float strength = Mathf.Clamp01(blaze.Left / 1.2f);
                blaze.Flames += dt * 85f * strength;
                blaze.Fumes += dt * 8f;
                for (; blaze.Flames > 1f; blaze.Flames--)
                {
                    // Lower at the rim.
                    Vector2 around = Random.insideUnitCircle;
                    float high = 1f - 0.55f * around.magnitude;
                    Emit(_fire, blaze.Place + new Vector3(around.x * radius, 0.06f, around.y * radius), new Vector3(Random.Range(-0.2f, 0.2f), Random.Range(0.9f, 2.1f) * high, Random.Range(-0.2f, 0.2f)),
                        Random.Range(0.35f, 0.85f) * high * Mathf.Lerp(0.6f, 1f, strength), Random.Range(0.35f, 0.75f), Random.value < 0.25f ? FlameCore : Flame);
                }
                for (; blaze.Fumes > 1f; blaze.Fumes--)
                {
                    Vector2 around = Random.insideUnitCircle * (radius * 0.6f);
                    Emit(_smoke, blaze.Place + new Vector3(around.x, 0.9f, around.y), Vector3.up * Random.Range(0.9f, 1.6f) + Random.insideUnitSphere * 0.2f, Random.Range(0.6f, 1.1f), Random.Range(1.4f, 2.6f), BlackSmoke);
                    if (Random.value < 0.6f) Spark(blaze.Place + new Vector3(around.x, 0.5f, around.y), Vector3.up * 0.8f, 1, 2.5f, Hot);
                }
                if (blaze.Light >= 0)
                {
                    float flicker = _flashScale < 1f ? 1f : 0.82f + 0.36f * Mathf.PerlinNoise(Time.time * 9f, i * 7.3f);
                    Light(blaze.Light, blaze.Place + new Vector3(0f, 1.25f, 0f), 4.6f * strength * flicker);
                }
                _blazes[i] = blaze;
                if (blaze.Left > 0f) continue;
                FreeLight(blaze.Light);
                _blazes.RemoveAt(i);
            }
        }

        private void FollowBurning(float dt)
        {
            if (_burnLeft == null) return;
            IZombieHordeView zombies = _runner.View.Zombies;
            for (int slot = 0; slot < _burnLeft.Length; slot++)
            {
                if (_burnLeft[slot] <= 0f) continue;
                ZombieState zombie = slot < zombies.Capacity ? zombies.Get(slot) : default;
                _burnLeft[slot] = zombie.Mode == ZombieMode.Inactive ? 0f : _burnLeft[slot] - dt;
                if (_burnLeft[slot] <= 0f) continue;
                for (_burnDue[slot] += dt * FlamesOfBody; _burnDue[slot] > 1f; _burnDue[slot]--)
                {
                    Vector2 around = Random.insideUnitCircle * 0.24f;
                    Emit(_fire, zombie.Position + new Vector3(around.x, Random.Range(0.35f, 1.65f), around.y), new Vector3(around.x, Random.Range(0.6f, 1.4f), around.y),
                        Random.Range(0.24f, 0.5f), Random.Range(0.25f, 0.5f), Random.value < 0.3f ? FlameCore : Flame);
                    if (Random.value < 0.12f) Emit(_smoke, zombie.Position + Vector3.up * 1.7f, Vector3.up * 0.9f, Random.Range(0.3f, 0.55f), Random.Range(0.7f, 1.4f), BlackSmoke);
                }
            }
        }

        // ---------------------------------------------------------------------------------------------- lights

        private int TakeLight()
        {
            for (int i = 0; i < FireLights; i++)
            {
                if (_fireTaken[i]) continue;
                _fireTaken[i] = true;
                return i;
            }
            return -1;
        }

        private void FreeLight(int light)
        {
            if (light < 0) return;
            _fireTaken[light] = _fires[light].enabled = false;
        }

        private void Light(int light, Vector3 place, float strength)
        {
            _fires[light].transform.position = place;
            _fires[light].intensity = strength;
            _fires[light].enabled = true;
        }

        // ------------------------------------------------------------------------------------------- per frame

        private void DrawGear(float dt)
        {
            FollowShots(dt);
            FollowThrown(dt);
            FollowLying(dt);
            FollowBlazes(dt);
            FollowBurning(dt);
            if (_blastLeft > 0f)
            {
                _blastLeft -= Mathf.Min(dt, 0.4f * BlastSeconds);
                float left = Mathf.Clamp01(_blastLeft / BlastSeconds);
                _blast.intensity = 46f * _blastStrength * left * left;
                _blast.enabled = left > 0f;
            }
            DrawArc();
        }

        private void DrawArc()
        {
            IMatchView view = _runner.View;
            bool shows = Raising && _playerId >= 0 && IsFirstPerson(_playerId);
            if (shows)
            {
                ref readonly SurvivorState self = ref view.Survivor(_playerId);
                shows = self.Life == LifeState.Healthy && self.Throwables > 0 && self.Action == HoldAction.None;
                if (shows)
                {
                    Transform eye = _viewModel.Eye.transform;
                    Vector3 way = eye.forward;
                    float yaw = Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg, pitch = -Mathf.Asin(Mathf.Clamp(way.y, -1f, 1f)) * Mathf.Rad2Deg;
                    Vector3 hand = ThrowPath.Hand(self, yaw, view.Config.Survivor) + eye.position - SurvivorGeometry.EyePosition(self, view.Config.Survivor);
                    int count = ThrowPath.Trace(_runner.Place.World, hand, ThrowPath.Velocity(yaw, pitch, view.Config.Gear), view.Config.Gear.throwGravity, _arcPoints, out Vector3 landing, out _);
                    // The first piece would hang before the eyes.
                    int skip = Mathf.Min(1, count - 2);
                    _throwArc.positionCount = count - skip;
                    for (int i = skip; i < count; i++) _throwArc.SetPosition(i - skip, _arcPoints[i]);
                    float ring = self.Throwable == GearKind.Molotov ? view.Config.Gear.fireRadius : 0.45f;
                    for (int i = 0; i < _landing.positionCount; i++)
                    {
                        float angle = i * Mathf.PI * 2f / _landing.positionCount;
                        _landing.SetPosition(i, landing + new Vector3(Mathf.Cos(angle) * ring, 0.05f, Mathf.Sin(angle) * ring));
                    }
                    _landing.startColor = _landing.endColor = new Color(1f, 0.78f, 0.4f, 0.75f);
                }
            }
            _throwArc.enabled = _landing.enabled = shows;
        }
    }
}
