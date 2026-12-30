using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>
    /// A client's own survivor, ahead of the host. It runs the same movement, weapon and shove code on the commands the host
    /// has not answered yet. When the host's answer differs, it starts again from that answer and repeats the open commands.
    /// Damage, items and held actions are never predicted; of a throw only that the hands are busy after it.
    /// </summary>
    public sealed class SelfPrediction
    {
        private const int History = 128;
        private const float SamePlace = 0.05f, SameSpeed = 1f, SameTime = 2.5f * SimTime.TickSeconds;
        private const float JumpDistance = 2f, ErrorSharpness = 10f;
        /// <summary>The host throws somebody that far before the client hears of it. On the screen that is a flight, not a jump.</summary>
        private const float ThrownDistance = 8f;

        private struct Entry
        {
            public uint Number; public SurvivorCommand Command; public bool Predicted;
            public SurvivorState State; public float FireBufferLeft, Bloom, ReloadScale; public bool DryFireLatched, ReloadFree, HandRaised, HandDropped;
        }

        private readonly SimContext _ctx;
        private readonly IMatchView _view;
        private readonly SurvivorMovement _movement;
        private readonly WeaponSystem _weapons;
        private readonly ShoveSystem _shove;
        private readonly Entry[] _entries = new Entry[History];
        private readonly ISurvivorMotor _motor;
        private readonly int _id;
        private uint _newest;
        private Vector3 _error;

        /// <param name="view">What the client shows: teammates to keep apart from, zombies that stop a bullet.</param>
        public SelfPrediction(IMatchView view, IWorldQuery world, ISurvivorMotor motor, int survivorId)
        {
            _view = view ?? throw new ArgumentNullException(nameof(view));
            _motor = motor ?? throw new ArgumentNullException(nameof(motor));
            _id = survivorId;
            _ctx = new SimContext
            {
                Config = view.Config, Level = view.Level, World = world ?? throw new ArgumentNullException(nameof(world)),
                Motors = new ISurvivorMotor[view.SurvivorCount], Survivors = new SurvivorState[view.SurvivorCount],
                Runtime = new SurvivorRuntime[view.SurvivorCount], Horde = new ShownHorde(view)
            };
            _ctx.View = new PredictedView(view, _ctx);
            _ctx.Motors[survivorId] = motor;
            _ctx.Runtime[survivorId] = new SurvivorRuntime();
            _movement = new SurvivorMovement(_ctx);
            _weapons = new WeaponSystem(_ctx, new NoDamage(view));
            _shove = new ShoveSystem(_ctx);
        }

        /// <summary>False until the host used the first command, and again when a bot took over.</summary>
        public bool Active { get; private set; }
        public ref readonly SurvivorState State => ref _ctx.Survivors[_id];
        /// <summary>Answers of the host that did not match, for measurements.</summary>
        public int Corrections { get; private set; }
        public float LargestCorrection { get; private set; }

        /// <summary>Between the last two steps, with old mistakes fading out.</summary>
        public Vector3 ShownPosition(float share) => Vector3.Lerp(State.PrevPosition, State.Position, share) + _error;

        public void FadeError(float dt) => _error *= Mathf.Exp(-ErrorSharpness * dt);

        /// <summary>Whether this survivor sees somebody who stands there, by the rule of the host.</summary>
        /// <param name="margin">Degrees added around the picture.</param>
        public bool Sees(Vector3 feet, float margin) =>
            State.Life != LifeState.Dead && VisibilityCheck.Sees(_ctx.View, _ctx.World, _id, feet, margin);

        public void Stop() => Active = false;

        /// <param name="raised">Gets the shots, reloads and shoves of this step.</param>
        public void Step(uint number, in SurvivorCommand command, List<GameplayEvent> raised)
        {
            _newest = number;
            ref Entry entry = ref _entries[number % History];
            entry.Number = number;
            entry.Command = command;
            entry.Predicted = false;
            if (!Active) return;
            Run(ref entry);
            foreach (GameplayEvent e in _ctx.Events.Published) if (Predicts(e.Type)) raised.Add(e);
        }

        /// <summary>The client raises these itself, so the host's copies for its own survivor must be left out.</summary>
        public static bool Predicts(GameplayEventType type)
        {
            switch (type)
            {
                case GameplayEventType.ShotFired:
                case GameplayEventType.BulletImpact:
                case GameplayEventType.DryFire:
                case GameplayEventType.ReloadStarted:
                case GameplayEventType.ReloadFinished:
                case GameplayEventType.WeaponSwitched:
                case GameplayEventType.Shoved: return true;
                default: return false;
            }
        }

        /// <summary>The host's state right after it used that command.</summary>
        public void Confirm(uint number, in SurvivorState confirmed)
        {
            if (!confirmed.IsHuman || number == 0 || number > _newest || _newest - number >= History)
            {
                Active = false;
                return;
            }
            ref Entry entry = ref _entries[number % History];
            if (entry.Number != number) return;
            if (Active && entry.Predicted && Agrees(entry.State, confirmed))
            {
                TakeUnpredicted(ref _ctx.Survivors[_id], confirmed);
                return;
            }

            Vector3 before = _ctx.Survivors[_id].Position;
            bool wasActive = Active, thrown = confirmed.PushLeft > SimTime.Epsilon;
            float most = thrown ? ThrownDistance : JumpDistance;
            Active = true;
            _ctx.Survivors[_id] = confirmed;
            _ctx.Survivors[_id].PrevPosition = confirmed.Position;
            _motor.Teleport(confirmed.Position);
            _motor.TrySetCrouched(confirmed.Crouching);
            SurvivorRuntime rt = _ctx.Runtime[_id];
            rt.PreviousButtons = entry.Command.Buttons;
            rt.PreviousSelect = entry.Command.SelectWeapon;
            rt.FireBufferLeft = entry.Predicted ? entry.FireBufferLeft : 0f;
            rt.Bloom = entry.Predicted ? entry.Bloom : 0f;
            rt.DryFireLatched = entry.Predicted && entry.DryFireLatched;
            rt.HandRaised = entry.Predicted ? entry.HandRaised : (entry.Command.Buttons & CommandButtons.Throw) != 0;
            rt.HandDropped = entry.Predicted && entry.HandDropped;
            // Only the start of a reload fixes its speed. Without having seen that, what holds now is the best guess.
            rt.ReloadScale = entry.Predicted && entry.State.Reloading ? entry.ReloadScale : CardRules.ReloadScale(_ctx.View, _id, out _);
            rt.ReloadFree = entry.Predicted && entry.State.Reloading ? entry.ReloadFree : TeamCardRules.IsSpree(_ctx.View);
            entry.State = _ctx.Survivors[_id];
            entry.Predicted = true;
            for (uint next = number; next != _newest;)
            {
                next++;
                if (_entries[next % History].Number == next) Run(ref _entries[next % History]);
            }

            if (!wasActive)
            {
                _error = Vector3.zero;
                return;
            }
            Corrections++;
            Vector3 moved = before - _ctx.Survivors[_id].Position;
            LargestCorrection = Mathf.Max(LargestCorrection, moved.magnitude);
            _error = (_error + moved).sqrMagnitude > most * most ? Vector3.zero : _error + moved;
        }

        private void Run(ref Entry entry)
        {
            const float dt = SimTime.TickSeconds;
            for (int id = 0; id < _ctx.Survivors.Length; id++) if (id != _id) _ctx.Survivors[id] = _view.Survivor(id);
            SurvivorRuntime rt = _ctx.Runtime[_id];
            ref SurvivorState self = ref _ctx.Survivors[_id];
            rt.Command = CommandSanitizer.Clean(entry.Command, self, entry.Number);
            // Repeating a command must give the same kick. The host rolls its own dice, so bullets may land elsewhere.
            rt.WeaponRandom = new SimRandom(entry.Number, RandomStream.Weapon, (uint)_id);
            _movement.Step(_id, dt);
            _weapons.Step(_id, dt);
            _shove.Step(_id, dt);
            if (ThrowSystem.LetsGo(self, rt)) self.EquipLeft = Mathf.Max(self.EquipLeft, _ctx.Config.Gear.throwHandsSeconds);
            rt.PreviousButtons = rt.Command.Buttons;
            rt.PreviousSelect = rt.Command.SelectWeapon;
            _ctx.Noise.Clear();
            _ctx.Events.Publish(_view.Match.Tick);
            entry.State = self;
            entry.FireBufferLeft = rt.FireBufferLeft;
            entry.Bloom = rt.Bloom;
            entry.ReloadScale = rt.ReloadScale;
            entry.ReloadFree = rt.ReloadFree;
            entry.DryFireLatched = rt.DryFireLatched;
            entry.HandRaised = rt.HandRaised;
            entry.HandDropped = rt.HandDropped;
            entry.Predicted = true;
        }

        private static bool Agrees(in SurvivorState a, in SurvivorState b) =>
            (a.Position - b.Position).sqrMagnitude <= SamePlace * SamePlace && (a.Velocity - b.Velocity).sqrMagnitude <= SameSpeed * SameSpeed &&
            a.Life == b.Life && a.Crouching == b.Crouching && a.Grounded == b.Grounded && a.Active == b.Active && a.Reloading == b.Reloading &&
            a.Action == b.Action && SameGun(a.Primary, b.Primary) && SameGun(a.Pistol, b.Pistol) && Mathf.Abs(a.BoostLeft - b.BoostLeft) <= SameTime &&
            Mathf.Abs(a.ReloadLeft - b.ReloadLeft) <= SameTime && Mathf.Abs(a.EquipLeft - b.EquipLeft) <= SameTime &&
            Mathf.Abs(a.ShoveCooldown - b.ShoveCooldown) <= SameTime && Mathf.Abs(a.PushLeft - b.PushLeft) <= SameTime;

        private static bool SameGun(in WeaponState a, in WeaponState b) =>
            a.Id == b.Id && a.Magazine == b.Magazine && a.Reserve == b.Reserve && a.Rounds == b.Rounds && a.RoundsLeft == b.RoundsLeft && a.Silenced == b.Silenced;

        private static void TakeUnpredicted(ref SurvivorState self, in SurvivorState confirmed)
        {
            self.Throwable = confirmed.Throwable;
            self.Throwables = confirmed.Throwables;
            self.Armor = confirmed.Armor;
            self.Health = confirmed.Health;
            self.Medkits = confirmed.Medkits;
            self.BleedoutLeft = confirmed.BleedoutLeft;
            self.InvulnerableLeft = confirmed.InvulnerableLeft;
            self.ReviverId = confirmed.ReviverId;
            self.ActionProgress = confirmed.ActionProgress;
            self.ActionTargetId = confirmed.ActionTargetId;
            self.Stats = confirmed.Stats;
        }

        /// <summary>What the client shows, with the predicted bodies in it.</summary>
        private sealed class PredictedView : IMatchView
        {
            private readonly IMatchView _shown;
            private readonly SimContext _ctx;

            public PredictedView(IMatchView shown, SimContext ctx)
            {
                _shown = shown;
                _ctx = ctx;
            }

            public ref readonly MatchState Match => ref _shown.Match;
            public int SurvivorCount => _ctx.Survivors.Length;
            public ref readonly SurvivorState Survivor(int id) => ref _ctx.Survivors[id];
            public IZombieHordeView Zombies => _shown.Zombies;
            public int PickupCount => _shown.PickupCount;
            public ref readonly PickupState Pickup(int id) => ref _shown.Pickup(id);
            public int GateCount => _shown.GateCount;
            public ref readonly GateState Gate(int id) => ref _shown.Gate(id);
            public PacingPhase Pacing => _shown.Pacing;
            public float TeamIntensity => _shown.TeamIntensity;
            public LevelData Level => _shown.Level;
            public MatchConfig Config => _shown.Config;
            public ICardView Cards => _shown.Cards;
            public ISpecialView Specials => _shown.Specials;
            public IBossView Boss => _shown.Boss;
            public IMarkView Marks => _shown.Marks;
            public IRunView Run => _shown.Run;
            public IKaraokeView Karaoke => _shown.Karaoke;
        }

        private sealed class NoDamage : IDamageService
        {
            private readonly IMatchView _view;
            public NoDamage(IMatchView view) => _view = view;

            public DamageResult DamageSurvivor(int survivorId, in DamageInfo info) => DamageResult.Ignored;

            /// <summary>Whether it would have been hurt: a hit on the head may give the round back (C10).</summary>
            public DamageResult DamageZombie(ZombieHandle zombie, in DamageInfo info)
            {
                int index = _view.Specials.IndexOf(zombie.Slot);
                bool covered = info.Zone == HitZone.Head && index >= 0 && _view.Specials.Get(index).Kind == SpecialKind.Helmet &&
                               _view.Specials.Get(index).Phase != SpecialPhase.Broken;
                return covered ? DamageResult.Ignored : DamageResult.Applied;
            }
        }

        /// <summary>The zombies on the screen. They stop tracers and nothing else.</summary>
        private sealed class ShownHorde : IZombieHordeCombat
        {
            private readonly IMatchView _view;
            public ShownHorde(IMatchView view) => _view = view;

            public int Capacity => _view.Zombies.Capacity;
            public int AliveCount => _view.Zombies.AliveCount;
            public int UndisturbedCount => 0;
            public ref readonly ZombieState Get(int slot) => ref _view.Zombies.Get(slot);
            public bool TrySpawn(in SpawnRequest request, out ZombieHandle handle) { handle = default; return false; }
            public void Despawn(ZombieHandle handle) { }
            public void Tick(uint tick, float dt) { }
            public DamageResult ApplyDamage(ZombieHandle zombie, in DamageInfo info) => DamageResult.Ignored;
            public void ApplyShove(ZombieHandle zombie, Vector3 direction, float knockback, float stunSeconds) { }

            public int RaycastNearest(Vector3 origin, Vector3 dir, float maxDist, out HitZone zone, out float dist) =>
                RaycastNearest(origin, dir, maxDist, null, 0, out zone, out dist);

            public int RaycastNearest(Vector3 origin, Vector3 dir, float maxDist, int[] ignoredSlots, int ignoredCount, out HitZone zone, out float dist)
            {
                ZombieConfig config = _view.Config.Zombie;
                int best = -1;
                zone = HitZone.Body;
                dist = maxDist;
                for (int slot = 0; slot < Capacity; slot++)
                {
                    ref readonly ZombieState zombie = ref Get(slot);
                    if (zombie.Mode == ZombieMode.Inactive || ignoredCount > 0 && Array.IndexOf(ignoredSlots, slot, 0, ignoredCount) >= 0) continue;
                    int special = _view.Specials.IndexOf(slot);
                    // A cable without health is no longer in the way of a bullet.
                    if (special >= 0 && _view.Specials.Get(special).Phase == SpecialPhase.Dying) continue;
                    if (!HitMath.RayZombie(origin, dir, dist, zombie.Position, _view.Config.Tech.zombieBodyHeight, config.bodyHitRadius, config.headHitRadius,
                            out HitZone hitZone, out float hitDist)) continue;
                    best = slot;
                    zone = hitZone;
                    dist = hitDist;
                }
                return best;
            }

            public int QueryRadius(Vector3 center, float radius, int[] slots)
            {
                int count = 0;
                for (int slot = 0; slot < Capacity && count < slots.Length; slot++)
                    if (Get(slot).Mode != ZombieMode.Inactive && (Get(slot).Position - center).sqrMagnitude <= radius * radius) slots[count++] = slot;
                return count;
            }
        }
    }
}
