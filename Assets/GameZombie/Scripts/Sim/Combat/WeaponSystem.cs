using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>Switching, reloading, aiming, spread, recoil, hitscan fire and the swing of a blade for every survivor.</summary>
    internal sealed class WeaponSystem
    {
        /// <summary>What the cards make of all pellets of one shot.</summary>
        private struct Shot { public bool BodyAsHead, Surprises, Silenced; public float FalloffStart; public RoundKind Rounds; }

        private readonly SimContext _ctx;
        private readonly SurvivorConfig _config;
        private readonly IDamageService _damage;
        private readonly int[] _piercedSlots;
        /// <summary>Zombies this shot has reached: the slot of one that had noticed nobody, its complement for the others.</summary>
        private readonly int[] _reached;
        private int _reachedCount;
        private readonly ReachQuery _reach;

        public WeaponSystem(SimContext ctx, IDamageService damage)
        {
            _ctx = ctx;
            _config = ctx.Config.Survivor;
            _damage = damage;
            _reach = new ReachQuery(ctx);
            int maxPenetration = 0, maxPellets = 1;
            foreach (WeaponConfig weapon in ctx.Config.Weapons)
            {
                maxPenetration = Mathf.Max(maxPenetration, weapon.penetrationCount);
                maxPellets = Mathf.Max(maxPellets, weapon.pelletsPerShot);
            }
            maxPenetration += ctx.Config.Gear.pierceBodies;
            _piercedSlots = new int[maxPenetration + 1];
            _reached = new int[(maxPenetration + 1) * maxPellets];
        }

        public void Tick(float dt)
        {
            for (int id = 0; id < _ctx.Survivors.Length; id++) Step(id, dt);
        }

        /// <summary>One survivor alone; a client predicts its own gun with it.</summary>
        public void Step(int id, float dt)
        {
            ref SurvivorState s = ref _ctx.Survivors[id];
            if (s.Life == LifeState.Dead) return;
            SurvivorRuntime rt = _ctx.Runtime[id];
            AdvanceTimers(ref s, rt, dt);
            HandleSwitch(id, ref s, rt);
            HandleReload(id, ref s, rt, dt);
            s.SpreadDeg = Spread(ref s, rt);
            HandleTrigger(id, ref s, rt, dt);
            s.SpreadDeg = Spread(ref s, rt);
        }

        private static ref WeaponState ActiveWeapon(ref SurvivorState s)
        {
            if (s.Active == WeaponSlot.Pistol) return ref s.Pistol;
            return ref s.Primary;
        }

        private void AdvanceTimers(ref SurvivorState s, SurvivorRuntime rt, float dt)
        {
            CoolDown(ref s.Primary.Cooldown, dt);
            CoolDown(ref s.Pistol.Cooldown, dt);
            s.EquipLeft = Mathf.Max(0f, s.EquipLeft - dt);

            WeaponConfig weapon = _ctx.Weapon(ActiveWeapon(ref s).Id);
            float adsStep = weapon.adsSeconds > 0f ? dt / weapon.adsSeconds : 1f;
            s.AdsProgress = Mathf.MoveTowards(s.AdsProgress, s.Aiming && !weapon.IsMelee ? 1f : 0f, adsStep);
            rt.Bloom = CardRules.IsSteady(_ctx.View, s.Id) ? 0f : Mathf.MoveTowards(rt.Bloom, 0f, weapon.spreadBloomRecovery * dt);
            Vector2 recoil = Vector2.MoveTowards(new Vector2(s.RecoilPitch, s.RecoilYaw), Vector2.zero, weapon.recoilRecoverySpeed * dt);
            s.RecoilPitch = recoil.x;
            s.RecoilYaw = recoil.y;
        }

        // The overshoot of the last step is kept, so the fire rate holds even when it is not a whole number of ticks.
        private static void CoolDown(ref float cooldown, float dt) => cooldown = cooldown <= 0f ? 0f : cooldown - dt;

        private void HandleSwitch(int id, ref SurvivorState s, SurvivorRuntime rt)
        {
            WeaponSlot wanted = rt.Command.SelectWeapon;
            bool isNewRequest = wanted != rt.PreviousSelect;
            if (wanted == WeaponSlot.None || wanted == s.Active) return;
            bool able = s.Life == LifeState.Healthy || CardRules.MayHoldDowned(_ctx.View, id, WeaponSlot.Primary);
            if (!able || s.Action != HoldAction.None)
            {
                if (isNewRequest) _ctx.Reject(id, !able ? RejectReason.WrongState : RejectReason.Busy);
                return;
            }

            s.Active = wanted;
            s.Reloading = false;
            s.ReloadLeft = 0f;
            s.Aiming = false;
            s.AdsProgress = 0f;
            rt.Bloom = 0f;
            rt.FireBufferLeft = 0f;
            WeaponId weapon = ActiveWeapon(ref s).Id;
            s.EquipLeft = _ctx.Weapon(weapon).equipSeconds;
            Emit(GameplayEventType.WeaponSwitched, id, ref s, weapon, 0, s.EquipLeft);
        }

        private void HandleReload(int id, ref SurvivorState s, SurvivorRuntime rt, float dt)
        {
            if (rt.Pressed(CommandButtons.Reload) && !_ctx.Weapon(ActiveWeapon(ref s).Id).IsMelee)
            {
                if (TryStartReload(id, ref s, out RejectReason reason)) return;
                _ctx.Reject(id, reason);
            }
            if (!s.Reloading) return;

            // Time runs faster for a quick reload, so the share that is left means the same for every picture of it.
            s.ReloadLeft -= dt / rt.ReloadScale;
            if (s.ReloadLeft > SimTime.Epsilon) return;
            ref WeaponState weapon = ref ActiveWeapon(ref s);
            WeaponConfig config = _ctx.Weapon(weapon.Id);
            bool byShell = config.reloadPerShellSeconds > 0f;
            LoadRounds(ref weapon, rt.ReloadFree, byShell ? 1 : config.magazineSize - weapon.Magazine);
            if (byShell && weapon.Magazine < config.magazineSize && (weapon.Reserve != 0 || rt.ReloadFree))
            {
                s.ReloadLeft += config.reloadPerShellSeconds;
                TakeFromDonor(rt, rt.ReloadPaid + 1);
                return;
            }
            TakeFromDonor(rt, _ctx.Config.Cards.swapRounds);
            s.Reloading = false;
            s.ReloadLeft = 0f;
            Emit(GameplayEventType.ReloadFinished, id, ref s, weapon.Id, weapon.Magazine, 0f);
        }

        private bool TryStartReload(int id, ref SurvivorState s, out RejectReason reason)
        {
            ref WeaponState weapon = ref ActiveWeapon(ref s);
            WeaponConfig config = _ctx.Weapon(weapon.Id);
            reason = RejectReason.Busy;
            if (s.Reloading || s.Action != HoldAction.None || s.EquipLeft > SimTime.Epsilon) return false;
            reason = RejectReason.AmmoFull;
            if (weapon.Magazine >= config.magazineSize) return false;
            reason = RejectReason.NoAmmo;
            bool free = TeamCardRules.IsSpree(_ctx.View);
            if (weapon.Reserve == 0 && !free) return false;
            reason = RejectReason.WrongState;
            if (!CardRules.MayReload(_ctx.View, id)) return false;

            SurvivorRuntime rt = _ctx.Runtime[id];
            rt.ReloadScale = CardRules.ReloadScale(_ctx.View, id, out rt.ReloadDonor);
            rt.ReloadPaid = 0;
            rt.ReloadFree = free;
            s.Reloading = true;
            s.ReloadLeft = config.reloadPerShellSeconds > 0f
                ? config.reloadStartSeconds + config.reloadPerShellSeconds
                : config.reloadSeconds;
            Emit(GameplayEventType.ReloadStarted, id, ref s, weapon.Id, weapon.Magazine, s.ReloadLeft * rt.ReloadScale);
            return true;
        }

        /// <summary>
        /// The price of C08. A magazine is paid for when it is in, shells one by one, so whoever stops early owes less. A donor
        /// with too little gives what is left.
        /// </summary>
        private void TakeFromDonor(SurvivorRuntime rt, int total)
        {
            int rounds = Mathf.Min(total, _ctx.Config.Cards.swapRounds) - rt.ReloadPaid;
            if (rt.ReloadDonor < 0 || rounds <= 0 || rt.ReloadFree) return;
            rt.ReloadPaid += rounds;
            ref WeaponState donor = ref _ctx.Survivors[rt.ReloadDonor].Primary;
            if (donor.Reserve > 0 && !_ctx.Debug.InfiniteReserve) donor.Reserve = Mathf.Max(0, donor.Reserve - rounds);
        }

        private void LoadRounds(ref WeaponState weapon, bool free, int wanted)
        {
            int rounds = weapon.Reserve < 0 || free ? wanted : Mathf.Min(wanted, weapon.Reserve);
            weapon.Magazine += rounds;
            if (weapon.Reserve > 0 && !free && !_ctx.Debug.InfiniteReserve) weapon.Reserve -= rounds;
        }

        private void HandleTrigger(int id, ref SurvivorState s, SurvivorRuntime rt, float dt)
        {
            bool held = rt.Held(CommandButtons.Fire);
            bool pressed = rt.Pressed(CommandButtons.Fire);
            if (!held) rt.DryFireLatched = false;
            rt.FireBufferLeft = pressed ? _config.fireInputBufferSeconds : Mathf.Max(0f, rt.FireBufferLeft - dt);

            // With something in the raised hand the other one cannot shoot.
            if (s.Action != HoldAction.None || s.Throwables > 0 && rt.Held(CommandButtons.Throw))
            {
                rt.FireBufferLeft = 0f;
                return;
            }

            ref WeaponState weapon = ref ActiveWeapon(ref s);
            WeaponConfig config = _ctx.Weapon(weapon.Id);
            bool wantsFire = pressed || rt.FireBufferLeft > SimTime.Epsilon || (held && config.fireMode == FireMode.Auto);
            if (!wantsFire || s.EquipLeft > SimTime.Epsilon || weapon.Cooldown > SimTime.Epsilon) return;

            if (config.IsMelee)
            {
                Swing(id, ref s, rt, config);
                return;
            }
            if (weapon.Magazine <= 0)
            {
                if (!s.Reloading) DryFire(id, ref s, rt);
                return;
            }
            if (s.Reloading)
            {
                if (config.reloadPerShellSeconds <= 0f) return;
                s.Reloading = false;
                s.ReloadLeft = 0f;
            }
            Fire(id, ref s, rt, config);
        }

        private void DryFire(int id, ref SurvivorState s, SurvivorRuntime rt)
        {
            rt.FireBufferLeft = 0f;
            if (rt.DryFireLatched) return;
            rt.DryFireLatched = true;
            WeaponState weapon = ActiveWeapon(ref s);
            Emit(GameplayEventType.DryFire, id, ref s, weapon.Id, 0, 0f);
            _ctx.Reject(id, RejectReason.NoAmmo);
            if (_config.autoReloadOnEmpty) TryStartReload(id, ref s, out _);
        }

        private void Fire(int id, ref SurvivorState s, SurvivorRuntime rt, WeaponConfig config)
        {
            ref WeaponState weapon = ref ActiveWeapon(ref s);
            var shot = new Shot
            {
                BodyAsHead = CardRules.BodyCountsAsHead(_ctx.View, id), Surprises = CardRules.Has(_ctx.View, id, CardId.C04),
                FalloffStart = CardRules.FalloffStart(_ctx.View, id, config), Silenced = weapon.Silenced, Rounds = weapon.RoundsLeft > 0 ? weapon.Rounds : RoundKind.Plain
            };
            if (weapon.RoundsLeft > 0 && --weapon.RoundsLeft == 0) weapon.Rounds = RoundKind.Plain;
            _reachedCount = 0;
            rt.FireBufferLeft = 0f;
            weapon.Magazine--;
            weapon.Cooldown += 60f / config.roundsPerMinute;
            s.Stats.ShotsFired++;

            Vector3 eye = _ctx.Eye(id);
            Quaternion aim = Quaternion.Euler(s.Pitch + s.RecoilPitch, s.Yaw + s.RecoilYaw, 0f);
            _ctx.Events.Emit(new GameplayEvent
            {
                Type = GameplayEventType.ShotFired, ActorId = id, Position = eye, Direction = aim * Vector3.forward,
                Param = (byte)config.id, Param2 = Told(shot), Amount = config.pelletsPerShot
            });
            _ctx.Noise.Emit(new NoiseEvent
            {
                Position = s.Position, Radius = CardRules.ShotNoise(_ctx.View, id, config) * (shot.Silenced ? _ctx.Config.Gear.silencerNoiseScale : 1f),
                Kind = NoiseKind.Gunshot, SourceSurvivorId = id
            });

            bool hitAny = false;
            int heads = 0;
            if (config.blastRadius > 0f) LaunchShell(id, eye, aim * SpreadOffset(ref rt.WeaponRandom, s.SpreadDeg), config);
            for (int pellet = 0; pellet < config.pelletsPerShot && config.blastRadius <= 0f; pellet++)
            {
                hitAny |= FirePellet(id, eye, aim * SpreadOffset(ref rt.WeaponRandom, s.SpreadDeg), config, pellet, shot, out bool head);
                if (head) heads++;
            }
            if (hitAny) s.Stats.ShotsHit++;
            if (CardRules.KeepsRound(_ctx.View, id, config, heads)) weapon.Magazine++;

            if (!CardRules.IsSteady(_ctx.View, id)) rt.Bloom = Mathf.Min(rt.Bloom + config.spreadBloomPerShot, config.spreadBloomMax);
            float kick = Mathf.Lerp(1f, config.recoilAdsMultiplier, s.AdsProgress);
            s.RecoilPitch = Mathf.Max(s.RecoilPitch - config.recoilPitch * kick, -config.recoilMaxPitch);
            s.RecoilYaw += rt.WeaponRandom.Range(-config.recoilYawRange, config.recoilYawRange) * kick;
        }

        /// <summary>
        /// Hits at once: the blade is to be through the target in the first frames of its picture. It never touches a head, so a
        /// helmet does not help and nothing else about heads counts.
        /// </summary>
        private void Swing(int id, ref SurvivorState s, SurvivorRuntime rt, WeaponConfig config)
        {
            rt.FireBufferLeft = 0f;
            if (s.Life != LifeState.Healthy) return;
            ActiveWeapon(ref s).Cooldown += 60f / config.roundsPerMinute;
            s.Stats.ShotsFired++;
            int hits = Mathf.Min(_reach.Find(id, config.meleeRange, config.meleeArc), config.meleeTargets);
            if (hits > 0) s.Stats.ShotsHit++;
            Vector3 forward = SurvivorGeometry.Forward(s.Yaw, 0f), from = s.Position;
            _ctx.Events.Emit(new GameplayEvent
            {
                Type = GameplayEventType.ShotFired, ActorId = id, Position = _ctx.Eye(id), Direction = forward, Param = (byte)config.id, Amount = hits
            });
            _ctx.Noise.Emit(new NoiseEvent { Position = from, Radius = CardRules.ShotNoise(_ctx.View, id, config), Kind = NoiseKind.Other, SourceSurvivorId = id });
            bool surprises = CardRules.Has(_ctx.View, id, CardId.C04);
            for (int n = 0; n < hits; n++)
            {
                int slot = _reach.Nearest(n);
                ZombieState zombie = _ctx.Horde.Get(slot);
                Vector3 direction = ReachQuery.Away(from, zombie.Position, forward);
                float cards = IsBoss(slot) ? 1f : CardRules.DamageScale(_ctx.Config.Cards, config, HitZone.Body, false, surprises && CardRules.IsUnaware(zombie));
                _damage.DamageZombie(new ZombieHandle((ushort)slot, zombie.Generation), new DamageInfo
                {
                    Source = DamageSource.Survivor, SourceId = id, Weapon = config.id, Zone = HitZone.Body, Amount = Mathf.RoundToInt(config.damage * cards),
                    Point = zombie.Position + Vector3.up * ReachQuery.ChestHeight - direction * _ctx.Config.Zombie.bodyHitRadius, Direction = direction
                });
            }
        }

        private static byte Told(in Shot shot) => (byte)((byte)shot.Rounds | (shot.Silenced ? GameplayEvent.SilencedShot : 0));

        /// <summary>It comes to an end at the first wall or body in its way and bursts there a moment later.</summary>
        private void LaunchShell(int id, Vector3 origin, Vector3 dir, WeaponConfig config)
        {
            bool hitWorld = _ctx.World.Raycast(origin, dir, config.maxRange, out WorldHit world);
            float reach = hitWorld ? world.Distance : config.maxRange;
            int slot = _ctx.Horde.RaycastPast(_ctx.Runtime[id].TicksBack, origin, dir, reach, _piercedSlots, 0, out _, out float dist);
            if (slot >= 0) reach = dist;
            // A little before the wall, or it would only burst inside it.
            reach = Mathf.Max(0f, reach - ShellGap);
            _ctx.Events.Emit(new GameplayEvent
            {
                Type = GameplayEventType.BulletImpact, ActorId = id, Position = origin + dir * reach, Direction = slot < 0 && hitWorld ? world.Normal : Vector3.zero, Param = (byte)config.id
            });
            _ctx.Blasts?.Launch(origin + dir * reach, reach, id, config);
        }

        private const float ShellGap = 0.2f;

        private bool FirePellet(int id, Vector3 origin, Vector3 dir, WeaponConfig config, int pelletIndex, in Shot shot, out bool head)
        {
            GearConfig gear = _ctx.Config.Gear;
            bool pierces = shot.Rounds == RoundKind.Pierce;
            // With a charge in it a round ends at the first body: that is where it bursts.
            int most = shot.Rounds == RoundKind.Blast ? 0 : config.penetrationCount + (pierces ? gear.pierceBodies : 0);
            head = false;
            bool hitWorld = _ctx.World.Raycast(origin, dir, config.maxRange, out WorldHit world);
            float reach = hitWorld ? world.Distance : config.maxRange;
            Vector3 end = hitWorld ? world.Point : origin + dir * reach;
            Vector3 normal = hitWorld ? world.Normal : Vector3.zero;

            int pierced = 0;
            float multiplier = 1f;
            while (pierced <= most)
            {
                int slot = _ctx.Horde.RaycastPast(_ctx.Runtime[id].TicksBack, origin, dir, reach, _piercedSlots, pierced, out HitZone zone, out float dist);
                if (slot < 0) break;
                Vector3 point = origin + dir * dist;
                // The boss is above such tricks.
                float cards = IsBoss(slot) ? 1f
                    : CardRules.DamageScale(_ctx.Config.Cards, config, zone, shot.BodyAsHead, shot.Surprises && WasUnaware(slot));
                DamageResult result = _damage.DamageZombie(new ZombieHandle((ushort)slot, _ctx.Horde.Get(slot).Generation), new DamageInfo
                {
                    Source = DamageSource.Survivor, SourceId = id, Weapon = config.id, Zone = zone,
                    Amount = PelletDamage(config, zone, dist, multiplier, pierces ? cards * gear.pierceDamageScale : cards, shot.FalloffStart), Point = point, Direction = dir, Pierces = pierces
                });
                if (shot.Rounds == RoundKind.Fire && result == DamageResult.Applied) _ctx.Blasts?.Ignite(slot, id, gear.burnSeconds);
                // A helmet is no head.
                head |= zone == HitZone.Head && result != DamageResult.Ignored;
                _piercedSlots[pierced++] = slot;
                if (!pierces) multiplier *= config.penetrationDamageMultiplier;
                if (pierced > most)
                {
                    end = point;
                    normal = Vector3.zero;
                }
            }

            _ctx.Events.Emit(new GameplayEvent
            {
                Type = GameplayEventType.BulletImpact, ActorId = id, Position = end, Direction = normal,
                Param = (byte)config.id, Param2 = Told(shot), Amount = pelletIndex
            });
            // One charge for a shot, however many pellets it has.
            if (shot.Rounds == RoundKind.Blast && pelletIndex == 0 && (pierced > 0 || hitWorld)) _ctx.Blasts?.Pop(end - dir * ShellGap, id);
            return pierced > 0;
        }

        /// <summary>
        /// Asked when the first pellet arrives. That one wakes the zombie, but the others left the barrel with it and surprise it
        /// just as much.
        /// </summary>
        private bool WasUnaware(int slot)
        {
            for (int i = 0; i < _reachedCount; i++)
                if (_reached[i] == slot || _reached[i] == ~slot) return _reached[i] == slot;
            bool unaware = CardRules.IsUnaware(_ctx.Horde.Get(slot));
            _reached[_reachedCount++] = unaware ? slot : ~slot;
            return unaware;
        }

        private bool IsBoss(int slot)
        {
            ISpecialView specials = _ctx.Horde.Specials;
            int index = specials.IndexOf(slot);
            return index >= 0 && specials.Get(index).Kind == SpecialKind.Showman;
        }

        /// <param name="cardScale">From <see cref="CardRules.DamageScale"/>.</param>
        /// <param name="falloffStart">Below zero for that of the weapon.</param>
        internal static int PelletDamage(WeaponConfig config, HitZone zone, float distance, float penetrationMultiplier, float cardScale = 1f,
            float falloffStart = -1f)
        {
            float start = falloffStart >= 0f ? falloffStart : config.falloffStart;
            float falloff = Mathf.Lerp(1f, config.falloffMinMultiplier, Mathf.InverseLerp(start, config.falloffEnd, distance));
            float head = (zone == HitZone.Head ? config.headMultiplier : 1f) * cardScale;
            return Mathf.FloorToInt(config.damage * head * falloff * penetrationMultiplier + 0.5f);
        }

        /// <summary>Half angle of the cone in degrees.</summary>
        private float Spread(ref SurvivorState s, SurvivorRuntime rt)
        {
            WeaponConfig config = _ctx.Weapon(ActiveWeapon(ref s).Id);
            float spread;
            if (!s.Grounded) spread = config.spreadAir;
            else
            {
                float speed = new Vector2(s.Velocity.x, s.Velocity.z).magnitude;
                float hip = Mathf.Lerp(config.spreadStand, config.spreadMove, speed / _config.walkSpeed);
                spread = Mathf.Lerp(hip, config.spreadAds, s.AdsProgress);
                if (s.Crouching) spread *= config.spreadCrouchMultiplier;
            }
            if (s.Life == LifeState.Downed) spread *= _config.downedSpreadMultiplier;
            return spread + rt.Bloom;
        }

        private static Vector3 SpreadOffset(ref SimRandom random, float halfAngle)
        {
            // The square root spreads pellets evenly over the disc instead of bunching them in the middle.
            float radius = Mathf.Tan(halfAngle * Mathf.Sqrt(random.Value01()) * Mathf.Deg2Rad);
            float around = random.Value01() * 2f * Mathf.PI;
            return new Vector3(Mathf.Cos(around) * radius, Mathf.Sin(around) * radius, 1f).normalized;
        }

        private void Emit(GameplayEventType type, int id, ref SurvivorState s, WeaponId weapon, int amount, float value) =>
            _ctx.Events.Emit(new GameplayEvent
            {
                Type = type, ActorId = id, Position = s.Position, Param = (byte)weapon, Amount = amount, Value = value
            });
    }
}
