using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>
    /// Bầu Sô, the end of the last stand (04-game-design.md of the roguelite run, section 6.5). He is blind and follows the
    /// loudest survivor. Whoever leads him into a ring of stage lights while somebody else gives it power shorts his speakers:
    /// for some seconds he stands still and the topmost one can be shot to pieces. Three of them and he is dead.
    /// His body is a zombie of the horde; <see cref="ShowmanAbility"/> moves it. Without him the match has the rules it had before.
    /// </summary>
    internal sealed class BossSystem : IBossView
    {
        private const float HintSeconds = 0.5f, ChestHeight = 1.4f;
        /// <summary>How much higher or lower than his feet somebody may stand and still be in the wave.</summary>
        private const float WaveHeight = 2.5f;
        /// <summary>From his feet to the boxes that fall out of a speaker, to his left and to his right.</summary>
        private const float DropDistance = 1.8f;

        private enum Progress : byte { Waiting, Called, Fighting, Dead, Over }

        private readonly SimContext _ctx;
        private readonly BossConfig _config;
        private readonly IDamageService _damage;
        private readonly PushSystem _push;
        private readonly BossHearing _hearing;
        private readonly CircleState[] _circles;
        /// <summary>By circle: who gave it power, and whether that has shorted him already.</summary>
        private readonly int[] _thrownBy;
        private readonly bool[] _spent;
        private SimRandom _random;
        private BossState _state;
        private Progress _progress;
        private ushort _generation;
        /// <summary>Until he comes, and later until the bus does.</summary>
        private float _wait;
        private float _waveLeft, _fightTime, _sinceShort, _hintLeft;
        private int _wavesLeft;
        /// <summary>What the open speaker may still lose before he comes to.</summary>
        private int _shortedLeft;

        public BossSystem(SimContext ctx, IDamageService damage)
        {
            _ctx = ctx;
            _config = ctx.Config.Boss;
            _damage = damage;
            _push = new PushSystem(ctx);
            _hearing = new BossHearing(ctx);
            _circles = new CircleState[ctx.Level.Circles.Count];
            _thrownBy = new int[_circles.Length];
            _spent = new bool[_circles.Length];
            _random = new SimRandom(ctx.Match.Seed, RandomStream.Boss);
            _state = NoBoss.Instance.State;
        }

        /// <summary>He only comes where there are circles for him, and only to the stand that ends with the rescue.</summary>
        public static bool ComesTo(IMatchView view) => view.Config.Roguelite.enabled && view.Config.Boss.enabled &&
            view.Level.Circles.Count > 0 && !RunRules.LeadsToSafeRoom(view);

        public ref readonly BossState State => ref _state;
        public int CircleCount => _circles.Length;
        public ref readonly CircleState Circle(int id) => ref _circles[id];

        /// <summary>From the call until the bus comes: no other horde, no siren, and no clock.</summary>
        public bool RulesTheStand => _progress != Progress.Waiting && _progress != Progress.Over;
        /// <summary>He is dead and the bus is here.</summary>
        public bool IsOver => _progress == Progress.Over;
        public bool IsAlive => _progress == Progress.Fighting;
        /// <summary>Where his chorus comes from. Null while the horde is held at its cap by the debug filler.</summary>
        public SpawnQueue Queue { get; set; }
        public BossHearing Hearing => _hearing;
        public PushSystem Push => _push;
        /// <summary>The speaker whose turn it is, counted from the top.</summary>
        public int OpenSpeaker => _state.Stage - 1;

        private T Now<T>(System.Collections.Generic.IReadOnlyList<T> perStage) => perStage[Mathf.Clamp(_state.Stage, 1, BossConfig.Stages) - 1];
        private ref readonly ZombieState Body => ref _ctx.Horde.Get(_state.Slot);

        // The course of the fight ------------------------------------------------------------------------------------------

        /// <summary>Somebody has called the rescue.</summary>
        /// <param name="later">Seconds that belong to the zombies the team ran past.</param>
        public void Begin(float later)
        {
            if (_progress != Progress.Waiting) return;
            _progress = Progress.Called;
            _wait = later + _config.arrivalDelaySeconds;
            // From here on nobody comes but his own.
            Queue?.Clear();
            for (int id = 0; id < _ctx.Survivors.Length; id++) Supply(ref _ctx.Survivors[id]);
        }

        /// <summary>However hard the way here was, nobody meets him with an empty rifle: he takes more bullets than there are on the yard.</summary>
        private void Supply(ref SurvivorState s)
        {
            int most = _ctx.Config.Weapons[(int)s.Primary.Id].reserveMax;
            if (s.Life != LifeState.Dead && most > 0) s.Primary.Reserve = Mathf.Max(s.Primary.Reserve, Mathf.CeilToInt(most * _config.callAmmoShare));
        }

        /// <summary>After everybody has made his noise and before the zombies listen.</summary>
        public void Tick(float dt)
        {
            if (_progress == Progress.Waiting || _progress == Progress.Over) return;
            _hearing.Listen(dt);
            if (_progress == Progress.Called)
            {
                _wait -= dt;
                // Without a free place in the horde he waits for one.
                if (_wait <= SimTime.Epsilon) Arrive();
                return;
            }
            TickCircles(dt);
            if (_progress == Progress.Dead)
            {
                _wait -= dt;
                _state.ActLeft = Mathf.Max(0f, _wait);
                if (_wait <= SimTime.Epsilon) _progress = Progress.Over;
                return;
            }
            // Whoever takes his body out of the match has beaten him; the stand must not wait for him for ever.
            if (Body.Mode == ZombieMode.Inactive || Body.Generation != _generation)
            {
                Die(-1, Vector3.zero);
                return;
            }
            _fightTime += dt;
            _state.LouderId = _hearing.Choose(Body.Position, _state.LouderId);
            Chorus(dt);
            Hint(dt);
            TickAct(dt);
        }

        private void Arrive()
        {
            Vector3 toYard = _ctx.Level.RescueZoneCenter - _ctx.Level.BossSpawn;
            bool here = _ctx.Horde.TrySpawn(new SpawnRequest
            {
                Kind = SpawnKind.FinalWave, Position = _ctx.Level.BossSpawn, Yaw = Mathf.Atan2(toYard.x, toYard.z) * Mathf.Rad2Deg,
                ChaseSpeed = _config.speed[0], Special = SpecialKind.Showman
            }, out ZombieHandle handle);
            if (!here) return;
            _progress = Progress.Fighting;
            _generation = handle.Generation;
            _state = new BossState
            {
                Act = BossAct.Arriving, ActLeft = _config.arrivalSeconds, Stage = 1, Slot = handle.Slot, SpeakerHealth = _config.speakerHealth[0],
                ChorusLeft = _config.arrivalSeconds + _config.firstChorusSeconds, LouderId = -1, HintCircle = -1
            };
            Emit(GameplayEventType.BossArrived, -1, default, 0, _config.arrivalSeconds);
        }

        private void TickAct(float dt)
        {
            _state.ActLeft = Mathf.Max(0f, _state.ActLeft - dt);
            bool done = _state.ActLeft <= SimTime.Epsilon;
            switch (_state.Act)
            {
                case BossAct.Arriving:
                    if (done) Roam();
                    break;
                case BossAct.Roaming:
                    _waveLeft = Mathf.Max(0f, _waveLeft - dt);
                    if (TryShort()) break;
                    if (_waveLeft <= SimTime.Epsilon && TryAimWave())
                    {
                        _wavesLeft = Now(_config.waveCount);
                        WindUp(_config.waveWarningSeconds);
                    }
                    break;
                case BossAct.WaveWindup:
                    if (TryShort() || !done) break;
                    Wave();
                    _wavesLeft--;
                    if (_wavesLeft <= 0) Roam();
                    else
                    {
                        // The next one follows at once, but it too can be seen coming.
                        TryAimWave();
                        WindUp(_config.waveGapSeconds);
                    }
                    break;
                case BossAct.Shorted:
                    if (done) Roam();
                    break;
            }
        }

        private void Roam()
        {
            _state.Act = BossAct.Roaming;
            _state.ActLeft = 0f;
        }

        // The wave ---------------------------------------------------------------------------------------------------------

        /// <summary>At the one he follows if he can reach him, otherwise at the nearest. False when nobody is near enough.</summary>
        private bool TryAimWave()
        {
            Vector3 feet = Body.Position;
            int target = _state.LouderId;
            if (target < 0 || !IsInReach(target, feet)) target = NearestInReach(feet);
            if (target < 0) return false;
            Vector3 direction = _ctx.Survivors[target].Position - feet;
            direction.y = 0f;
            _state.WaveDirection = direction.sqrMagnitude > 1e-4f ? direction.normalized : SurvivorGeometry.Forward(Body.Yaw, 0f);
            return true;
        }

        private bool IsInReach(int id, Vector3 feet) => _ctx.Survivors[id].Life == LifeState.Healthy &&
            HordeData.FlatDistance(_ctx.Survivors[id].Position, feet) <= _config.waveTriggerRange && IsExposed(id, feet);

        private int NearestInReach(Vector3 feet)
        {
            int nearest = -1;
            float best = float.MaxValue;
            for (int id = 0; id < _ctx.Survivors.Length; id++)
            {
                float distance = HordeData.FlatDistance(_ctx.Survivors[id].Position, feet);
                if (distance >= best || !IsInReach(id, feet)) continue;
                best = distance;
                nearest = id;
            }
            return nearest;
        }

        private void WindUp(float seconds)
        {
            _state.Act = BossAct.WaveWindup;
            _state.ActLeft = seconds;
            _waveLeft = Now(_config.waveInterval);
            Emit(GameplayEventType.BossWaveWindup, -1, _state.WaveDirection, 0, seconds);
        }

        private void Wave()
        {
            Vector3 feet = Body.Position;
            int hit = 0;
            for (int id = 0; id < _ctx.Survivors.Length; id++)
            {
                if (_ctx.Survivors[id].Life == LifeState.Dead || !IsInFan(_ctx.Survivors[id].Position, feet, _state.WaveDirection, _config, 0f) ||
                    IsProtected(id) || !IsExposed(id, feet)) continue;
                Vector3 away = _ctx.Survivors[id].Position - feet;
                away.y = 0f;
                away = away.sqrMagnitude > 1e-4f ? away.normalized : _state.WaveDirection;
                DamageResult result = _damage.DamageSurvivor(id, new DamageInfo
                {
                    Source = DamageSource.BossWave, SourceId = _state.Slot, Amount = _config.waveDamage, Point = _ctx.Survivors[id].Position, Direction = away
                });
                if (result == DamageResult.Ignored) continue;
                hit++;
                _push.Apply(id, away * (_config.wavePushDistance / _config.wavePushSeconds), _config.wavePushSeconds);
            }
            Emit(GameplayEventType.BossWave, -1, _state.WaveDirection, hit, 0f);
        }

        /// <param name="margin">Metres added on all sides.</param>
        public static bool IsInFan(Vector3 position, Vector3 feet, Vector3 direction, BossConfig config, float margin)
        {
            Vector3 offset = position - feet;
            if (Mathf.Abs(offset.y) > WaveHeight) return false;
            offset.y = 0f;
            float distance = offset.magnitude;
            if (distance > config.waveRange + margin) return false;
            if (distance <= margin + 0.01f) return true;
            float side = Vector3.Angle(direction, offset) - config.waveAngle * 0.5f;
            return side <= 0f || side < 90f && distance * Mathf.Sin(side * Mathf.Deg2Rad) <= margin;
        }

        /// <summary>A wall in between stops the wave.</summary>
        private bool IsExposed(int id, Vector3 feet) => _ctx.World.HasLineOfSight(feet + Vector3.up * ChestHeight, _ctx.Eye(id));

        /// <summary>The lights take the sound out of the air: nobody inside a powered circle feels the wave.</summary>
        public bool IsProtected(int id) => PoweredAt(_ctx.Survivors[id].Position) >= 0;

        // The circles ------------------------------------------------------------------------------------------------------

        private int PoweredAt(Vector3 position)
        {
            for (int i = 0; i < _circles.Length; i++) if (_circles[i].Mode == CircleMode.Powered && Covers(i, position)) return i;
            return -1;
        }

        private bool Covers(int circle, Vector3 position) => HordeData.FlatDistance(_ctx.Level.Circles[circle].Center, position) <= _config.circleRadius;

        /// <summary>False when it has no power to give right now.</summary>
        public bool ThrowSwitch(int circleId, int survivorId)
        {
            if (!IsAlive || circleId < 0 || circleId >= _circles.Length || _circles[circleId].Mode != CircleMode.Ready) return false;
            float pause = _config.circlePoweredSeconds + _config.circleCooldownSeconds;
            for (int i = 0; i < _circles.Length && _config.circlesShareFuse; i++)
                if (_circles[i].Mode != CircleMode.Burnt) _circles[i] = new CircleState { Mode = CircleMode.Cooling, Left = pause };
            _circles[circleId] = new CircleState { Mode = CircleMode.Powered, Left = _config.circlePoweredSeconds };
            _thrownBy[circleId] = survivorId;
            _spent[circleId] = false;
            EmitSwitch(GameplayEventType.SwitchThrown, circleId, survivorId, _config.circlePoweredSeconds);
            return true;
        }

        private void TickCircles(float dt)
        {
            for (int i = 0; i < _circles.Length; i++)
            {
                ref CircleState circle = ref _circles[i];
                if (circle.Mode != CircleMode.Powered && circle.Mode != CircleMode.Cooling) continue;
                circle.Left = Mathf.Max(0f, circle.Left - dt);
                if (circle.Left > SimTime.Epsilon) continue;
                bool cools = circle.Mode == CircleMode.Powered && _config.circleCooldownSeconds > 0f;
                circle = new CircleState { Mode = cools ? CircleMode.Cooling : CircleMode.Ready, Left = cools ? _config.circleCooldownSeconds + _config.circleRestSeconds : 0f };
            }
        }

        /// <summary>One switch shorts him once. If he is still inside when he comes to, he needs another one.</summary>
        private bool TryShort()
        {
            int circle = PoweredAt(Body.Position);
            if (circle < 0 || _spent[circle]) return false;
            _spent[circle] = true;
            _sinceShort = 0f;
            _state.Act = BossAct.Shorted;
            _state.ActLeft = _config.shortedSeconds;
            _state.HintCircle = -1;
            _shortedLeft = Mathf.CeilToInt(Now(_config.speakerHealth) * _config.shortedMaxShare);
            Emit(GameplayEventType.BossShorted, _thrownBy[circle], default, 0, _config.shortedSeconds);
            return true;
        }

        /// <summary>Burnt for good: the one he stands in, if he stands in one, otherwise one of the others.</summary>
        private void BurnCircles(int actorId)
        {
            int burnt = 0, whole = 0, here = -1;
            for (int i = 0; i < _circles.Length; i++)
            {
                if (_circles[i].Mode == CircleMode.Burnt) burnt++;
                else
                {
                    whole++;
                    if (Covers(i, Body.Position)) here = i;
                }
            }
            // One always stays, whatever the numbers say.
            for (int left = Mathf.Min(Now(_config.burntCircles) - burnt, whole - 1); left > 0; left--)
            {
                int pick = here >= 0 ? here : PickWhole(_random.Range(0, whole));
                here = -1;
                whole--;
                _circles[pick] = new CircleState { Mode = CircleMode.Burnt };
                EmitSwitch(GameplayEventType.SwitchBurnt, pick, actorId, 0f);
            }
        }

        private int PickWhole(int number)
        {
            int circle = 0;
            for (; circle < _circles.Length - 1; circle++) if (_circles[circle].Mode != CircleMode.Burnt && number-- == 0) break;
            return circle;
        }

        /// <summary>When it takes the team too long, the nearest circle that works is pointed out.</summary>
        private void Hint(float dt)
        {
            _hintLeft -= dt;
            if (_state.Act == BossAct.Shorted) return;
            _sinceShort += dt;
            if (_sinceShort < _config.hintAfterSeconds || _hintLeft > 0f) return;
            _hintLeft = HintSeconds;
            int nearest = -1;
            float best = float.MaxValue;
            for (int i = 0; i < _circles.Length; i++)
            {
                if (_circles[i].Mode == CircleMode.Burnt || _circles[i].Mode == CircleMode.Powered && _spent[i]) continue;
                float distance = HordeData.FlatDistance(_ctx.Level.Circles[i].Center, Body.Position) + _circles[i].Left * Now(_config.speed) * (_circles[i].Mode == CircleMode.Cooling ? 1f : 0f);
                if (distance >= best) continue;
                best = distance;
                nearest = i;
            }
            _state.HintCircle = nearest;
        }

        // The speakers -----------------------------------------------------------------------------------------------------

        /// <summary>
        /// A shot that reached the cart. Returns what it takes from the open speaker, and tells with the last one that he is dead.
        /// Only so much of it in one go, and the end of it only while he is shorted.
        /// </summary>
        /// <param name="speaker">Counted from the top.</param>
        public int HitSpeaker(int speaker, in DamageInfo info, out bool killed)
        {
            killed = false;
            if (!IsAlive || speaker != OpenSpeaker) return 0;
            bool shorted = _state.Act == BossAct.Shorted;
            int lost = Mathf.FloorToInt(info.Amount * (shorted ? _config.shortedDamageScale : _config.shieldedDamageScale) + 0.5f);
            lost = Mathf.Min(lost, shorted ? Mathf.Min(_shortedLeft, _state.SpeakerHealth) : _state.SpeakerHealth - 1);
            _state.SpeakerHealth -= lost;
            if (!shorted) return lost;
            _shortedLeft -= lost;
            if (_state.SpeakerHealth <= 0) killed = Break(info.SourceId, info.Direction);
            else if (_shortedLeft <= 0) Roam();
            return lost;
        }

        /// <summary>True for the last one.</summary>
        private bool Break(int shooterId, Vector3 direction)
        {
            _ctx.Events.Emit(new GameplayEvent
            {
                Type = GameplayEventType.BossSpeakerBroken, ActorId = shooterId, TargetId = _state.Slot, Position = Body.Position, Direction = direction, Param = _state.Stage
            });
            DropAmmo();
            if (_state.Stage >= BossConfig.Stages)
            {
                Die(shooterId, direction);
                return true;
            }
            _state.Stage++;
            _state.SpeakerHealth = Now(_config.speakerHealth);
            _state.ChorusLeft = Mathf.Min(_state.ChorusLeft, _config.firstChorusSeconds);
            _waveLeft = 0f;
            BurnCircles(shooterId);
            Roam();
            return false;
        }

        private void DropAmmo()
        {
            for (int i = 0; i < _config.speakerAmmoDrops; i++)
            {
                // A second pair falls behind the first one.
                Vector3 side = SurvivorGeometry.Forward(Body.Yaw + (i % 2 == 0 ? 90f : -90f), 0f), back = SurvivorGeometry.Forward(Body.Yaw + 180f, 0f);
                Vector3 place = Body.Position + (side + back * (i / 2)) * DropDistance;
                _ctx.Cards?.DropAmmo(_ctx.Nav.TrySample(place, DropDistance, out Vector3 floor) ? floor : Body.Position);
            }
        }

        private void Die(int shooterId, Vector3 direction)
        {
            _progress = Progress.Dead;
            _wait = _config.rescueDelaySeconds;
            _state.Act = BossAct.Dying;
            _state.ActLeft = _wait;
            _state.ChorusLeft = 0f;
            _state.LouderId = _state.HintCircle = -1;
            Queue?.Clear();
            if (_config.deathStunSeconds > 0f) _ctx.Horde.StunAround(Body.Position, 1000f, _config.deathStunSeconds);
            Emit(GameplayEventType.BossKilled, shooterId, direction, 0, 0f);
        }

        // The chorus -------------------------------------------------------------------------------------------------------

        private void Chorus(float dt)
        {
            _state.ChorusLeft = Mathf.Max(0f, _state.ChorusLeft - dt);
            if (_state.ChorusLeft > SimTime.Epsilon) return;
            _state.ChorusLeft = Now(_config.chorusInterval);
            int human = 0;
            for (int id = 0; id < _ctx.Survivors.Length; id++) if (_ctx.Survivors[id].IsHuman) human++;
            DirectorConfig director = _ctx.Config.Director;
            float scale = director.humanCountSpawnMultiplier[Mathf.Clamp(human, 1, director.humanCountSpawnMultiplier.Count) - 1];
            if (_ctx.View.Run.State.StageCount > 0) scale *= _config.runChorusScale;
            int count = Mathf.Max(1, Mathf.RoundToInt(Now(_config.chorusSize) * HeardShare() * scale * Overtime()));
            Queue?.Add(new SpawnOrder
            {
                Kind = SpawnKind.HoldoutWave, Count = count, Directions = _random.Range(2, 4), ReleaseSeconds = director.hordeReleaseSeconds,
                Helmets = Now(_config.chorusHelmets)
            });
            Emit(GameplayEventType.BossChorus, -1, default, count, _state.ChorusLeft);
        }

        /// <summary>He cannot see how many they are; he goes by those he has heard, and those on the ground are no danger to him.</summary>
        private float HeardShare()
        {
            int heard = 0;
            for (int id = 0; id < _ctx.Survivors.Length; id++)
                if (_ctx.Survivors[id].Life == LifeState.Healthy && _hearing.HasHeard(id, _config.chorusHeardSeconds)) heard++;
            return _config.chorusShare[Mathf.Clamp(heard, 1, _config.chorusShare.Count) - 1];
        }

        /// <summary>There is no clock to lose against, but it gets harder.</summary>
        private float Overtime()
        {
            float over = _fightTime - _config.overtimeSeconds;
            return over < 0f ? 1f : 1f + _config.overtimeSizeStep * (1 + Mathf.FloorToInt(over / _config.overtimeStepSeconds));
        }

        // Events -----------------------------------------------------------------------------------------------------------

        private void Emit(GameplayEventType type, int actorId, Vector3 direction, int amount, float value) => _ctx.Events.Emit(new GameplayEvent
        {
            Type = type, ActorId = actorId, TargetId = _state.Slot, Position = Body.Position, Direction = direction, Amount = amount, Param = _state.Stage, Value = value
        });

        private void EmitSwitch(GameplayEventType type, int circleId, int actorId, float value) => _ctx.Events.Emit(new GameplayEvent
        {
            Type = type, ActorId = actorId, TargetId = circleId, Position = _ctx.Level.Circles[circleId].SwitchPosition, Param = _state.Stage, Value = value
        });
    }
}
