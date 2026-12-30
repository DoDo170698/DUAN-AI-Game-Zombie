using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>Held actions and pickups. Survivors are processed by id, so simultaneous requests have one winner.</summary>
    internal sealed class InteractionSystem
    {
        private readonly SimContext _ctx;
        private readonly IMatchView _view;
        private readonly SurvivorConfig _config;
        private readonly LifeSystem _life;
        private readonly GateSystem _gates;
        private readonly MatchFlow _flow;
        /// <summary>Who already got a share of the box that is being opened.</summary>
        private readonly bool[] _servedAmmo;

        public InteractionSystem(SimContext ctx, IMatchView view, LifeSystem life, GateSystem gates, MatchFlow flow)
        {
            _ctx = ctx;
            _view = view;
            _config = ctx.Config.Survivor;
            _life = life;
            _gates = gates;
            _flow = flow;
            _servedAmmo = new bool[ctx.Survivors.Length];
        }

        public void Tick(float dt)
        {
            for (int id = 0; id < _ctx.Survivors.Length; id++) Step(id, dt);
        }

        private void Step(int id, float dt)
        {
            ref SurvivorState s = ref _ctx.Survivors[id];
            SurvivorRuntime rt = _ctx.Runtime[id];
            if (!rt.Held(CommandButtons.Interact)) rt.InteractPress = default;
            if (!rt.Held(CommandButtons.UseMedkit)) rt.MedkitPress = default;
            if (s.Life == LifeState.Dead) return;

            if (s.Action != HoldAction.None)
            {
                if (ShouldContinue(id, ref s, rt)) Progress(id, ref s, rt, dt);
                else HoldActions.Cancel(_ctx, id);
                return;
            }

            if (rt.Held(CommandButtons.UseMedkit)) TryHealSelf(id, ref s, rt);
            else if (rt.Held(CommandButtons.Interact) && rt.Command.InteractKind != InteractKind.None) TryInteract(id, rt);
        }

        private void TryHealSelf(int id, ref SurvivorState s, SurvivorRuntime rt)
        {
            if (rt.MedkitPress.Consumed) return;
            if (InteractionRules.CanHeal(_view, id, id, out RejectReason reason)) HoldActions.Begin(_ctx, id, HoldAction.HealSelf, id);
            else RejectOnce(id, ref rt.MedkitPress, reason, InteractKind.None, id);
        }

        private void TryInteract(int id, SurvivorRuntime rt)
        {
            if (rt.InteractPress.Consumed) return;
            InteractKind kind = rt.Command.InteractKind;
            int targetId = rt.Command.InteractTargetId;

            // These are a press; holding the button while walking over items must not collect them.
            bool press = kind == InteractKind.Pickup || kind == InteractKind.OpenCabinet || kind == InteractKind.TakeRoad || kind == InteractKind.StartHorn || kind == InteractKind.StartKaraoke;
            if (press && !rt.Pressed(CommandButtons.Interact)) return;
            if (!InteractionRules.Check(_view, id, kind, targetId, _config.interactRange, out RejectReason reason))
            {
                RejectOnce(id, ref rt.InteractPress, reason, kind, targetId);
                return;
            }
            if (press)
            {
                if (kind == InteractKind.Pickup) TakePickup(id, targetId);
                else if (kind == InteractKind.TakeRoad) _flow.VoteForRoad(id, targetId);
                else if (kind == InteractKind.StartHorn) _ctx.TeamCards.StartHorn(id);
                else if (kind == InteractKind.StartKaraoke) _ctx.Karaoke.Start(targetId, id);
                else _ctx.Cards.OpenCabinet(id, targetId);
                rt.InteractPress.Consumed = true;
                return;
            }
            HoldActions.Begin(_ctx, id, ToAction(kind), HasTarget(kind) ? targetId : 0);
            if (kind == InteractKind.OpenGate || kind == InteractKind.CallRescue || kind == InteractKind.HoldBreaker || kind == InteractKind.ThrowSwitch)
                MakeSwitchNoise(id);
        }

        /// <summary>There is only one radio, one breaker and one door, whatever number a client sends.</summary>
        private static bool HasTarget(InteractKind kind) =>
            kind != InteractKind.CallRescue && kind != InteractKind.HoldBreaker && kind != InteractKind.CloseSafeDoor;

        /// <summary>The price of C13, paid with every press.</summary>
        private void MakeSwitchNoise(int id)
        {
            if (!CardRules.Has(_view, id, CardId.C13)) return;
            _ctx.Noise.Emit(new NoiseEvent
            {
                Position = _ctx.Survivors[id].Position, Radius = _ctx.Config.Cards.quickHoldNoiseRadius, Kind = NoiseKind.Gate,
                SourceSurvivorId = id
            });
        }

        private bool ShouldContinue(int id, ref SurvivorState s, SurvivorRuntime rt)
        {
            if (s.Action == HoldAction.HealSelf)
                return rt.Held(CommandButtons.UseMedkit) && InteractionRules.CanHeal(_view, id, id, out _);

            if (!rt.Held(CommandButtons.Interact)) return false;
            InteractKind kind = ToKind(s.Action);
            // A held button with no target keeps the action: the crosshair may drift off while helping someone.
            if (rt.Command.InteractKind != InteractKind.None &&
                (rt.Command.InteractKind != kind ||
                 (HasTarget(kind) && rt.Command.InteractTargetId != s.ActionTargetId))) return false;
            return InteractionRules.Check(_view, id, kind, s.ActionTargetId, _config.interactCancelRange, out _);
        }

        private void Progress(int id, ref SurvivorState s, SurvivorRuntime rt, float dt)
        {
            s.ActionProgress = Mathf.Min(1f, s.ActionProgress + dt / CardRules.HoldSeconds(_view, id, s.Action));
            if (s.ActionProgress < 1f - SimTime.Epsilon) return;

            HoldAction action = s.Action;
            int targetId = s.ActionTargetId;
            HoldActions.Clear(_ctx, id);
            if (action == HoldAction.HealSelf) rt.MedkitPress.Consumed = true;
            else rt.InteractPress.Consumed = true;

            switch (action)
            {
                case HoldAction.Revive: _life.Revive(targetId, id); break;
                case HoldAction.HealSelf:
                case HoldAction.HealOther: Heal(id, targetId); break;
                case HoldAction.OpenGate: _gates.BeginOpening(targetId, id); break;
                case HoldAction.CallRescue: _flow.CallRescue(id); break;
                case HoldAction.ThrowSwitch: _ctx.Boss?.ThrowSwitch(targetId, id); break;
                case HoldAction.HoldBreaker: _flow.ThrowBreaker(id); break;
                case HoldAction.CloseSafeDoor: _flow.ShutDoor(id); break;
            }
        }

        private void Heal(int id, int targetId)
        {
            _ctx.Survivors[id].Medkits--;
            CardRules.HealAmounts(_view, id, out int treated, out int others);
            AddHealth(id, targetId, treated, true);
            for (int other = 0; other < _ctx.Survivors.Length; other++)
                if (others > 0 && other != targetId && CardRules.SharesHeal(_view, id, other)) AddHealth(id, other, others, false);
        }

        private void AddHealth(int id, int targetId, int amount, bool always)
        {
            ref SurvivorState target = ref _ctx.Survivors[targetId];
            // Whoever took C10 with more health than that keeps it.
            int healed = Mathf.Max(0, Mathf.Min(amount, CardRules.MostHealth(_view, targetId) - target.Health));
            if (healed <= 0 && !always) return;
            target.Health += healed;
            _ctx.Events.Emit(new GameplayEvent
            {
                Type = GameplayEventType.Healed, ActorId = id, TargetId = targetId, Position = target.Position, Amount = healed
            });
        }

        private void TakePickup(int id, int pickupId)
        {
            ref PickupState pickup = ref _ctx.Pickups[pickupId];
            if (pickup.Kind == PickupKind.Gun)
            {
                SwapGun(id, ref pickup);
                EmitTaken(id, pickupId, (int)_ctx.Survivors[id].Held.Id);
                return;
            }
            if (pickup.Kind == PickupKind.Gear)
            {
                GearKind gear = pickup.Gear;
                TakeGear(id, ref pickup);
                EmitTaken(id, pickupId, (int)gear);
                return;
            }
            _ctx.TeamCards?.OnPickup(id, pickupId);
            pickup.Available = false;
            if (pickup.Kind == PickupKind.Medkit)
            {
                _ctx.Survivors[id].Medkits++;
                EmitTaken(id, pickupId, 1);
                return;
            }
            float box = pickup.Kind == PickupKind.AmmoHalf ? 0.5f : 1f;
            bool shared = CardRules.Has(_view, id, CardId.D2);
            CardConfig cards = _ctx.Config.Cards;
            EmitTaken(id, pickupId, AddAmmo(id, shared ? box * cards.shareAmmoTaker : box));
            if (!shared) return;
            _servedAmmo[id] = true;
            for (int n = 0; n < cards.shareAmmoCount; n++)
            {
                int next = NearestInNeed(id, cards.shareAmmoRange);
                if (next < 0) break;
                _servedAmmo[next] = true;
                EmitTaken(next, pickupId, AddAmmo(next, box * cards.shareAmmoOthers));
            }
            System.Array.Clear(_servedAmmo, 0, _servedAmmo.Length);
        }

        /// <summary>The own one stays behind as it is, so a bad choice can be taken back.</summary>
        private void SwapGun(int id, ref PickupState pickup)
        {
            ref SurvivorState s = ref _ctx.Survivors[id];
            SurvivorRuntime rt = _ctx.Runtime[id];
            bool sidearm = pickup.Gun.Id.IsSidearm();
            if (sidearm) (s.Pistol, pickup.Gun) = (pickup.Gun, s.Pistol);
            else (s.Primary, pickup.Gun) = (pickup.Gun, s.Primary);
            pickup.Gun.Cooldown = 0f;
            s.Active = sidearm ? WeaponSlot.Pistol : WeaponSlot.Primary;
            s.Reloading = s.Aiming = false;
            s.ReloadLeft = s.AdsProgress = rt.Bloom = rt.FireBufferLeft = 0f;
            s.EquipLeft = _ctx.Weapon(s.Held.Id).equipSeconds;
        }

        /// <summary>As much of it as one can carry, as if it had lain there.</summary>
        internal void Give(int id, GearKind gear)
        {
            var pickup = new PickupState { Kind = PickupKind.Gear, Gear = gear, Count = _ctx.Config.Gear.throwMost, Available = true };
            TakeGear(id, ref pickup);
        }

        /// <summary>Used at once, except what is thrown. Whoever carries another kind of that leaves it there instead.</summary>
        private void TakeGear(int id, ref PickupState pickup)
        {
            GearConfig config = _ctx.Config.Gear;
            GearKind gear = pickup.Gear;
            ref SurvivorState s = ref _ctx.Survivors[id];
            if (GearRules.IsThrown(gear) && s.Throwables > 0 && s.Throwable != gear)
            {
                (s.Throwable, s.Throwables, pickup.Gear, pickup.Count) = (gear, pickup.Count, s.Throwable, s.Throwables);
                return;
            }
            pickup.Available = false;
            if (GearRules.IsThrown(gear)) (s.Throwable, s.Throwables) = (gear, Mathf.Min(s.Throwables + pickup.Count, config.throwMost));
            else if (gear == GearKind.Vest) s.Armor = config.vestPoints;
            else if (gear == GearKind.Drink)
            {
                s.Health = Mathf.Max(s.Health, Mathf.Min(s.Health + config.drinkHealth, CardRules.MostHealth(_view, id)));
                s.BoostLeft = config.drinkSeconds;
            }
            else if (GearRules.GunFor(_ctx.Config, s, gear) == WeaponSlot.Pistol) Fit(ref s.Pistol, gear);
            else Fit(ref s.Primary, gear);
        }

        private void Fit(ref WeaponState gun, GearKind gear)
        {
            if (gear == GearKind.Silencer) gun.Silenced = true;
            else (gun.Rounds, gun.RoundsLeft) = (GearRules.RoundsOf(gear), GearRules.RoundsInTin(_ctx.Config, gun.Id));
        }

        /// <summary>Everybody gets a share of a box of their own kind. Returns what fitted in.</summary>
        private int AddAmmo(int id, float boxes)
        {
            ref WeaponState weapon = ref _ctx.Survivors[id].Primary;
            WeaponConfig numbers = _ctx.Weapon(weapon.Id);
            int amount = Mathf.Min(Mathf.FloorToInt(numbers.boxRounds * boxes + 0.5f), numbers.reserveMax - weapon.Reserve);
            weapon.Reserve += amount;
            return amount;
        }

        private int NearestInNeed(int id, float range)
        {
            int nearest = -1;
            float best = range * range;
            for (int other = 0; other < _ctx.Survivors.Length; other++)
            {
                ref readonly SurvivorState mate = ref _ctx.Survivors[other];
                if (_servedAmmo[other] || mate.Life != LifeState.Healthy || mate.Primary.Reserve >= _ctx.Weapon(mate.Primary.Id).reserveMax) continue;
                float distance = (mate.Position - _ctx.Survivors[id].Position).sqrMagnitude;
                if (distance > best) continue;
                best = distance;
                nearest = other;
            }
            return nearest;
        }

        /// <summary>One for everybody who got something; ActorId is the one who did. Amount is the WeaponId for a gun and the GearKind for gear.</summary>
        private void EmitTaken(int id, int pickupId, int amount) => _ctx.Events.Emit(new GameplayEvent
        {
            Type = GameplayEventType.PickupTaken, ActorId = id, TargetId = pickupId, Position = _ctx.Pickups[pickupId].Position,
            Param = (byte)_ctx.Pickups[pickupId].Kind, Amount = amount
        });

        private void RejectOnce(int id, ref PressLatch latch, RejectReason reason, InteractKind kind, int targetId)
        {
            if (latch.Rejected) return;
            latch.Rejected = true;
            _ctx.Reject(id, reason, kind, targetId);
        }

        private static HoldAction ToAction(InteractKind kind)
        {
            switch (kind)
            {
                case InteractKind.Revive: return HoldAction.Revive;
                case InteractKind.HealOther: return HoldAction.HealOther;
                case InteractKind.OpenGate: return HoldAction.OpenGate;
                case InteractKind.CallRescue: return HoldAction.CallRescue;
                case InteractKind.ThrowSwitch: return HoldAction.ThrowSwitch;
                case InteractKind.HoldBreaker: return HoldAction.HoldBreaker;
                case InteractKind.CloseSafeDoor: return HoldAction.CloseSafeDoor;
                default: return HoldAction.None;
            }
        }

        private static InteractKind ToKind(HoldAction action)
        {
            switch (action)
            {
                case HoldAction.Revive: return InteractKind.Revive;
                case HoldAction.HealOther: return InteractKind.HealOther;
                case HoldAction.OpenGate: return InteractKind.OpenGate;
                case HoldAction.CallRescue: return InteractKind.CallRescue;
                case HoldAction.ThrowSwitch: return InteractKind.ThrowSwitch;
                case HoldAction.HoldBreaker: return InteractKind.HoldBreaker;
                case HoldAction.CloseSafeDoor: return InteractKind.CloseSafeDoor;
                default: return InteractKind.None;
            }
        }
    }
}
