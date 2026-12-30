using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Net
{
    /// <summary>
    /// The match as presentation sees it on a client. It moves in simulation steps like the real one: Position is the state at
    /// Match.Tick, PrevPosition the state one step earlier, so everything that draws a match on the host draws this one too.
    /// Not replicated, because only the host needs them: health and last known position of a zombie, seconds inside a step.
    /// </summary>
    public sealed class RemoteMatchView : IMatchView, IZombieHordeView
    {
        /// <summary>A longer way between two snapshots is a jump, not a walk.</summary>
        private const float JumpDistance = 3f;

        private readonly WorldLayout _layout;
        private readonly SurvivorState[] _survivors;
        private readonly ZombieState[] _zombies;
        private readonly PickupState[] _pickups;
        private readonly GateState[] _gates;
        private readonly RemoteCards _cards;
        private readonly RemoteSpecials _specials;
        private readonly RemoteBoss _boss;
        private readonly RemoteMarks _marks;
        private readonly RemoteRun _run;
        private readonly RemoteKaraoke _karaoke;
        // Received snapshots, oldest first by tick.
        private readonly Snapshot[] _line = new Snapshot[Snapshot.History];
        private int _count;
        private MatchState _match;
        // The player's own survivor at the step of the picture, where all the others see him.
        private readonly SharedView _shared;
        private SurvivorState _behind;
        private readonly GameplayEvent[] _known = new GameplayEvent[MostKnown];

        internal RemoteMatchView(MatchConfig config, LevelData level, ulong seed, WorldLayout layout, RunStage stage = default)
        {
            Config = config;
            Level = level;
            _layout = layout;
            _match = new MatchState { Seed = seed };
            _survivors = new SurvivorState[layout.Survivors];
            for (int id = 0; id < _survivors.Length; id++)
                _survivors[id] = new SurvivorState
                {
                    Id = id, Position = level.SurvivorSpawns[id].Position, PrevPosition = level.SurvivorSpawns[id].Position,
                    Yaw = level.SurvivorSpawns[id].Yaw, Health = config.Survivor.maxHealth, Active = WeaponSlot.Primary, ReviverId = -1, Grounded = true,
                    Primary = new WeaponState { Id = config.Roguelite.finds ? WeaponId.Machete : WeaponId.Rifle }, Pistol = new WeaponState { Id = WeaponId.Pistol, Reserve = -1 }
                };
            _zombies = new ZombieState[layout.Zombies];
            for (int slot = 0; slot < _zombies.Length; slot++) _zombies[slot].TargetSurvivorId = -1;
            _pickups = new PickupState[layout.Pickups];
            for (int id = 0; id < _pickups.Length; id++) _pickups[id] = level.Pickups[id];
            _gates = new GateState[layout.Gates];
            for (int id = 0; id < _gates.Length; id++) _gates[id].Id = id;
            _cards = new RemoteCards(layout.Survivors);
            _specials = new RemoteSpecials(layout.Zombies);
            _boss = new RemoteBoss(layout.Circles);
            _marks = new RemoteMarks(layout.Survivors);
            _run = new RemoteRun(stage, config.Run);
            _karaoke = new RemoteKaraoke(layout.Karaoke);
            _shared = new SharedView(this);
            MatchLayout.Of(this).ApplyFinds(_pickups, level, config);
        }

        /// <summary>
        /// The match at this step as every machine of the room shows it, without the lead that the player's own survivor has on
        /// his screen. For whatever has to come out the same for everybody.
        /// </summary>
        public IMatchView Shared => _shared;
        /// <summary>The survivor who is shown ahead of all the others, -1 for none.</summary>
        public int AheadId { get; private set; } = -1;

        /// <summary>
        /// What the host says that survivor has done, up to the step of the picture. His player has seen and heard it already, so
        /// nobody is told; the others hear of it now. Counted from the first one, and only the last MostKnown are kept.
        /// </summary>
        public int KnownCount { get; private set; }
        public const int MostKnown = 32;
        public ref readonly GameplayEvent Known(int number) => ref _known[number % MostKnown];

        /// <summary>Shots and impacts are left out: they do not reach everybody.</summary>
        internal void Know(in GameplayEvent e)
        {
            if (EventCodec.DeliveryOf(e.Type) == EventDelivery.Reliable) _known[KnownCount++ % MostKnown] = e;
        }

        /// <summary>The step of the newest snapshot in the picture. What came after it is only known from events.</summary>
        public uint SnapshotTick { get; private set; }

        public ref readonly MatchState Match => ref _match;
        public int SurvivorCount => _survivors.Length;
        public ref readonly SurvivorState Survivor(int id) => ref _survivors[id];
        public IZombieHordeView Zombies => this;
        public int PickupCount => _pickups.Length;
        public ref readonly PickupState Pickup(int id) => ref _pickups[id];
        public int GateCount => _gates.Length;
        public ref readonly GateState Gate(int id) => ref _gates[id];
        public PacingPhase Pacing { get; private set; }
        public float TeamIntensity { get; private set; }
        public LevelData Level { get; }
        public MatchConfig Config { get; }
        public ICardView Cards => _cards;
        public ISpecialView Specials => _specials;
        public IBossView Boss => _boss;
        public IMarkView Marks => _marks;
        public IRunView Run => _run;
        public IKaraokeView Karaoke => _karaoke;
        int IZombieHordeView.Capacity => _zombies.Length;
        int IZombieHordeView.AliveCount => _alive;
        ref readonly ZombieState IZombieHordeView.Get(int slot) => ref _zombies[slot];
        private int _alive;

        internal bool HasSnapshots => _count > 0;
        internal uint NewestTick => _count > 0 ? _line[_count - 1].Tick : 0u;
        internal uint OldestTick => _count > 0 ? _line[0].Tick : 0u;
        internal bool Ended => _count > 0 && _line[_count - 1].Values[MatchField.Phase] == (int)MatchPhase.Ended;
        /// <summary>The newest command of this player that is part of the whole picture, of Position and of PrevPosition.</summary>
        internal uint ShownCommand { get; private set; }

        /// <summary>The numbers of the snapshots begin again. The last picture stays until the next one comes.</summary>
        internal void ForgetSnapshots() => _count = 0;

        internal void Add(Snapshot snapshot)
        {
            // The receiver reuses a snapshot after a full round of its history.
            int kept = 0;
            for (int i = 0; i < _count; i++)
                if (_line[i] != snapshot && _line[i].Sequence + Snapshot.History - 2 > snapshot.Sequence) _line[kept++] = _line[i];
            _count = kept;
            if (_count == _line.Length) return;
            int at = _count++;
            while (at > 0 && IsAfter(_line[at - 1], snapshot))
            {
                _line[at] = _line[at - 1];
                at--;
            }
            _line[at] = snapshot;
        }

        private static bool IsAfter(Snapshot a, Snapshot b) => a.Tick > b.Tick || a.Tick == b.Tick && a.Sequence > b.Sequence;

        /// <summary>Shows the state at one step.</summary>
        internal void Show(uint tick)
        {
            if (_count == 0) return;
            AheadId = -1;
            int now = IndexAt(tick), before = IndexAt(tick - 1u);
            Snapshot current = _line[now];
            ShownCommand = _line[before].Command;
            SnapshotTick = current.Tick;
            ShowMatch(current.Values, tick);
            for (int id = 0; id < _survivors.Length; id++) ShowSurvivor(id, now, before, tick);
            for (int id = 0; id < _gates.Length; id++)
            {
                int at = _layout.GateAt(id);
                _gates[id].Mode = (GateMode)current.Values[at + GateField.Mode];
                float progress = current.Values[at + GateField.Progress] / 255f;
                if (_gates[id].Mode == GateMode.Opening && now + 1 < _count && _line[now + 1].Values[at + GateField.Mode] == (int)GateMode.Opening)
                    progress = Mathf.Lerp(progress, _line[now + 1].Values[at + GateField.Progress] / 255f, Share(now, now + 1, tick));
                _gates[id].Progress = progress;
            }
            ShowPickups(current.Values);
            _alive = 0;
            for (int slot = 0; slot < _zombies.Length; slot++) ShowZombie(slot, now, before, tick);
            _cards.Show(current.Values, _layout, tick);
            _specials.Show(current.Values, _layout, tick, _zombies, Config.Specials);
            _boss.Show(current.Values, _line[_count - 1].Values, _layout, tick);
            _marks.Show(current.Values, _layout, tick, _zombies, _pickups);
            _run.Show(current.Values, _layout, tick);
            _karaoke.Show(current.Values, _layout, tick);
        }

        private void ShowPickups(int[] values)
        {
            int drop = 0;
            for (int id = _layout.FirstFind; id < _pickups.Length; id++) FindNet.Unpack(values[_layout.PickupAt(id)], ref _pickups[id], Config);
            for (int id = 0; id < _layout.FirstFind; id++)
            {
                _pickups[id].Available = values[_layout.PickupAt(id)] != 0;
                if (_pickups[id].Kind != PickupKind.AmmoHalf) continue;
                int at = _layout.DropAt(drop++);
                _pickups[id].Position = new Vector3(Quantize.Xz(values[at + DropField.X]), Quantize.Y(values[at + DropField.Y]), Quantize.Xz(values[at + DropField.Z]));
            }
        }

        private int IndexAt(uint tick)
        {
            int index = _count - 1;
            while (index > 0 && _line[index].Tick > tick) index--;
            return index;
        }

        private float Share(int from, int to, uint tick)
        {
            uint start = _line[from].Tick, end = _line[to].Tick;
            return end <= start || tick <= start ? 0f : Mathf.Min(1f, (tick - start) / (float)(end - start));
        }

        private void ShowMatch(int[] values, uint tick)
        {
            _match.Phase = (MatchPhase)values[MatchField.Phase];
            _match.Result = (MatchResult)values[MatchField.Result];
            _match.Reason = (LossReason)values[MatchField.Reason];
            _match.Tick = tick;
            _match.Elapsed = SimTime.ToSeconds(tick);
            _match.PhaseTimeLeft = Quantize.SecondsLeft(values[MatchField.PhaseEnd], tick);
            _match.HoldoutSeconds = values[MatchField.Holdout] * SimTime.TickSeconds;
            _match.ZombiesKilled = values[MatchField.Kills];
            _match.EscapedCount = values[MatchField.Escaped];
            Pacing = (PacingPhase)values[MatchField.Pacing];
            TeamIntensity = values[MatchField.Intensity];
        }

        /// <summary>One survivor exactly as a snapshot holds it.</summary>
        internal static SurvivorState ReadSurvivor(Snapshot snapshot, WorldLayout layout, int id, uint tick)
        {
            int[] v = snapshot.Values;
            int at = layout.SurvivorAt(id);
            Vector3 position = PositionOf(v, at);
            float push = Quantize.SecondsLeft(v[at + SurvivorField.PushEnd], tick);
            return new SurvivorState
            {
                Id = id, Position = position, PrevPosition = position, Velocity = VelocityOf(v, at),
                Yaw = Quantize.Angle(v[at + SurvivorField.Yaw], 16), Pitch = Quantize.Pitch(v[at + SurvivorField.Pitch]),
                IsHuman = v[at + SurvivorField.IsHuman] != 0, Life = (LifeState)v[at + SurvivorField.Life], Grounded = v[at + SurvivorField.Grounded] != 0,
                Crouching = v[at + SurvivorField.Crouching] != 0, Aiming = v[at + SurvivorField.Aiming] != 0,
                Health = v[at + SurvivorField.Health], Medkits = v[at + SurvivorField.Medkits], Active = (WeaponSlot)v[at + SurvivorField.Active],
                Primary = new WeaponState
                {
                    Id = (WeaponId)v[at + SurvivorField.PrimaryId], Magazine = v[at + SurvivorField.PrimaryMagazine],
                    Reserve = v[at + SurvivorField.PrimaryReserve] - 1, Cooldown = Quantize.SecondsLeft(v[at + SurvivorField.PrimaryReady], tick),
                    Rounds = (RoundKind)v[at + SurvivorField.PrimaryRounds], RoundsLeft = v[at + SurvivorField.PrimaryRoundsLeft], Silenced = v[at + SurvivorField.PrimarySilenced] != 0
                },
                Pistol = new WeaponState
                {
                    Id = (WeaponId)v[at + SurvivorField.PistolId], Magazine = v[at + SurvivorField.PistolMagazine],
                    Reserve = v[at + SurvivorField.PistolReserve] - 1, Cooldown = Quantize.SecondsLeft(v[at + SurvivorField.PistolReady], tick),
                    Rounds = (RoundKind)v[at + SurvivorField.PistolRounds], RoundsLeft = v[at + SurvivorField.PistolRoundsLeft], Silenced = v[at + SurvivorField.PistolSilenced] != 0
                },
                Reloading = v[at + SurvivorField.Reloading] != 0,
                ReloadLeft = Quantize.SecondsLeft(v[at + SurvivorField.ReloadEnd], tick), EquipLeft = Quantize.SecondsLeft(v[at + SurvivorField.EquipEnd], tick),
                ShoveCooldown = Quantize.SecondsLeft(v[at + SurvivorField.ShoveEnd], tick),
                InvulnerableLeft = Quantize.SecondsLeft(v[at + SurvivorField.InvulnerableEnd], tick),
                BleedoutLeft = Quantize.SecondsLeft(v[at + SurvivorField.BleedoutEnd], tick),
                AdsProgress = v[at + SurvivorField.Ads] / 127f, SpreadDeg = v[at + SurvivorField.Spread] * 0.05f,
                RecoilPitch = Quantize.Signed(v[at + SurvivorField.RecoilPitch], 0.05f, 9), RecoilYaw = Quantize.Signed(v[at + SurvivorField.RecoilYaw], 0.05f, 9),
                Action = (HoldAction)v[at + SurvivorField.Action], ActionTargetId = v[at + SurvivorField.ActionTarget] - 1,
                ActionProgress = v[at + SurvivorField.ActionProgress] / 255f, ReviverId = v[at + SurvivorField.Reviver] - 1,
                PushLeft = push,
                Armor = v[at + SurvivorField.Armor], Throwable = (GearKind)v[at + SurvivorField.Throwable], Throwables = v[at + SurvivorField.Throwables],
                BoostLeft = Quantize.SecondsLeft(v[at + SurvivorField.BoostEnd], tick),
                Push = push <= 0f ? Vector3.zero
                    : new Vector3(Quantize.Velocity(v[at + SurvivorField.PushX]), Quantize.Velocity(v[at + SurvivorField.PushY]), Quantize.Velocity(v[at + SurvivorField.PushZ])),
                Stats = new SurvivorStats
                {
                    Kills = v[at + SurvivorField.Kills], Headshots = v[at + SurvivorField.Headshots], TimesDowned = v[at + SurvivorField.TimesDowned],
                    RevivesDone = v[at + SurvivorField.Revives], ShotsFired = v[at + SurvivorField.ShotsFired], ShotsHit = v[at + SurvivorField.ShotsHit],
                    Outcome = (SurvivorOutcome)v[at + SurvivorField.Outcome], NoiseMade = v[at + SurvivorField.Noise],
                    ZombiesLured = v[at + SurvivorField.Lured], KillsWhileDowned = v[at + SurvivorField.KillsWhileDowned],
                    HelmetsKnocked = v[at + SurvivorField.Helmets], WatchTicks = v[at + SurvivorField.WatchSeconds] * SimTime.TicksPerSecond,
                    SpeakersBroken = v[at + SurvivorField.Speakers], LastZoneEntryTick = v[at + SurvivorField.ZoneEntry]
                }
            };
        }

        private void ShowSurvivor(int id, int now, int before, uint tick)
        {
            int at = _layout.SurvivorAt(id), next = Mathf.Min(now + 1, _count - 1);
            float share = Share(now, next, tick);
            SurvivorState to = ReadSurvivor(_line[next], _layout, id, tick);
            ref SurvivorState s = ref _survivors[id];
            s = ReadSurvivor(_line[now], _layout, id, tick);
            s.Position = SurvivorPosition(at, now, tick);
            s.PrevPosition = SurvivorPosition(at, before, tick - 1u);
            if ((s.Position - s.PrevPosition).sqrMagnitude > 1f) s.PrevPosition = s.Position;
            s.Velocity = Vector3.Lerp(s.Velocity, to.Velocity, share);
            s.Yaw = Mathf.Repeat(LerpAngle(s.Yaw, to.Yaw, share), 360f);
            s.Pitch = Mathf.Lerp(s.Pitch, to.Pitch, share);
            s.AdsProgress = Mathf.Lerp(s.AdsProgress, to.AdsProgress, share);
            s.SpreadDeg = Mathf.Lerp(s.SpreadDeg, to.SpreadDeg, share);
            s.RecoilPitch = Mathf.Lerp(s.RecoilPitch, to.RecoilPitch, share);
            s.RecoilYaw = Mathf.Lerp(s.RecoilYaw, to.RecoilYaw, share);
            if (s.Action == to.Action && to.ActionProgress >= s.ActionProgress) s.ActionProgress = Mathf.Lerp(s.ActionProgress, to.ActionProgress, share);
        }

        /// <summary>
        /// The player's own survivor, ahead of everybody else. Both positions are the one to draw, because its steps do not
        /// fall together with the steps of the picture.
        /// </summary>
        internal void ShowSelf(in SurvivorState predicted, Vector3 position)
        {
            ref SurvivorState s = ref _survivors[predicted.Id];
            // Without a new picture he is ahead already.
            if (AheadId != predicted.Id) _behind = s;
            AheadId = predicted.Id;
            s = predicted;
            s.Position = s.PrevPosition = position;
        }

        /// <summary>A zombie that stands somewhere else than the picture says, and does nothing.</summary>
        internal void ShowStill(int slot, Vector3 position, float yaw)
        {
            ref ZombieState z = ref _zombies[slot];
            z.Position = z.PrevPosition = position;
            z.Yaw = yaw;
            z.Speed = 0f;
            if (z.Mode == ZombieMode.Attack) z.Mode = ZombieMode.Chase;
        }

        internal void Shift(int slot, Vector3 offset)
        {
            _zombies[slot].Position += offset;
            _zombies[slot].PrevPosition += offset;
        }

        internal void ShowSpecial(int index, in SpecialState state) => _specials.Set(index, state);

        private Vector3 SurvivorPosition(int at, int index, uint tick)
        {
            int next = Mathf.Min(index + 1, _count - 1);
            Vector3 from = PositionOf(_line[index].Values, at), to = PositionOf(_line[next].Values, at);
            return (to - from).sqrMagnitude > JumpDistance * JumpDistance ? from : Vector3.Lerp(from, to, Share(index, next, tick));
        }

        private static Vector3 PositionOf(int[] v, int at) =>
            new Vector3(Quantize.Xz(v[at + SurvivorField.X]), Quantize.Y(v[at + SurvivorField.Y]), Quantize.Xz(v[at + SurvivorField.Z]));
        private static Vector3 VelocityOf(int[] v, int at) =>
            new Vector3(Quantize.Velocity(v[at + SurvivorField.VelocityX]), Quantize.Velocity(v[at + SurvivorField.VelocityY]), Quantize.Velocity(v[at + SurvivorField.VelocityZ]));

        private void ShowZombie(int slot, int now, int before, uint tick)
        {
            int at = _layout.ZombieAt(slot);
            ref ZombieState z = ref _zombies[slot];
            int from = FreshAtOrBefore(slot, now);
            int[] v = _line[from].Values;
            if (v[at + ZombieField.Alive] == 0)
            {
                z.Mode = ZombieMode.Inactive;
                z.TargetSurvivorId = -1;
                z.Health = 0;
                return;
            }
            _alive++;
            int to = FreshAfter(slot, now, from);
            float share = Continues(v, _line[to].Values, at) ? Share(from, to, tick) : 0f;
            int[] w = share > 0f ? _line[to].Values : v;
            z.Position = Vector3.Lerp(ZombiePosition(v, at), ZombiePosition(w, at), share);
            z.PrevPosition = z.Position;
            int earlier = FreshAtOrBefore(slot, before);
            int[] p = _line[earlier].Values;
            if (Continues(p, v, at))
            {
                int after = earlier == from ? to : from;
                float earlierShare = Continues(p, _line[after].Values, at) ? Share(earlier, after, tick - 1u) : 0f;
                z.PrevPosition = Vector3.Lerp(ZombiePosition(p, at), ZombiePosition(_line[after].Values, at), earlierShare);
            }
            z.Generation = (ushort)v[at + ZombieField.Generation];
            z.Mode = (ZombieMode)v[at + ZombieField.Mode];
            z.Variant = (byte)v[at + ZombieField.Variant];
            z.Yaw = Mathf.Repeat(LerpAngle(Quantize.Angle(v[at + ZombieField.Yaw], 8), Quantize.Angle(w[at + ZombieField.Yaw], 8), share), 360f);
            z.Speed = Mathf.Lerp(v[at + ZombieField.Speed], w[at + ZombieField.Speed], share) * 0.1f;
            z.TargetSurvivorId = v[at + ZombieField.Target] - 1;
            z.ModeTime = Quantize.SecondsSince(v[at + ZombieField.ModeStart], tick);
            z.Health = 1;
            z.LastKnownPosition = z.Position;
        }

        private int FreshAtOrBefore(int slot, int index)
        {
            for (int i = index; i >= 0; i--) if (_line[i].Fresh[slot]) return i;
            return index;
        }

        private int FreshAfter(int slot, int index, int otherwise)
        {
            for (int i = index + 1; i < _count; i++) if (_line[i].Fresh[slot]) return i;
            return otherwise;
        }

        /// <summary>The same living zombie, without a jump in between.</summary>
        private static bool Continues(int[] from, int[] to, int at)
        {
            if (from[at + ZombieField.Alive] == 0 || to[at + ZombieField.Alive] == 0 || from[at + ZombieField.Generation] != to[at + ZombieField.Generation]) return false;
            return (ZombiePosition(to, at) - ZombiePosition(from, at)).sqrMagnitude <= JumpDistance * JumpDistance;
        }

        private static Vector3 ZombiePosition(int[] v, int at) =>
            new Vector3(Quantize.Xz(v[at + ZombieField.X]), Quantize.Y(v[at + ZombieField.Y]), Quantize.Xz(v[at + ZombieField.Z]));

        private static float LerpAngle(float a, float b, float share) => a + Mathf.DeltaAngle(a, b) * share;

        private sealed class SharedView : IMatchView
        {
            private readonly RemoteMatchView _shown;
            public SharedView(RemoteMatchView shown) => _shown = shown;

            public ref readonly SurvivorState Survivor(int id) => ref id == _shown.AheadId ? ref _shown._behind : ref _shown._survivors[id];
            public ref readonly MatchState Match => ref _shown._match;
            public int SurvivorCount => _shown.SurvivorCount;
            public IZombieHordeView Zombies => _shown;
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
    }

    /// <summary>
    /// Which step a client shows. It follows the newest snapshot at a distance that covers the jitter seen lately, and it
    /// catches up or waits by running up to a tenth faster or slower, so nothing jumps.
    /// </summary>
    internal sealed class RenderClock
    {
        private const double MaxCorrection = 0.1, JumpTicks = 60, MostDelay = 30;
        private readonly double _calmDelay;
        private double _local, _offset, _jitter;
        private bool _started;

        public RenderClock(double calmDelay) => _calmDelay = calmDelay;

        /// <summary>In simulation steps, with fraction.</summary>
        public double Time { get; private set; }
        public double Delay => System.Math.Min(MostDelay, _calmDelay + 2.5 * _jitter);

        public void OnSnapshot(uint tick)
        {
            double sample = tick - _local;
            if (!_started)
            {
                _started = true;
                _offset = sample;
                Time = System.Math.Max(Time, tick - Delay);
                return;
            }
            _jitter += (System.Math.Abs(sample - _offset) - _jitter) * 0.05;
            _offset += (sample - _offset) * 0.05;
        }

        /// <summary>The match stands still: how long says nothing about the line.</summary>
        public void Rest() => _started = false;

        public void Advance(double ticks, uint oldest, uint newest)
        {
            _local += ticks;
            if (!_started) return;
            double target = _local + _offset - Delay, error = target - (Time + ticks);
            Time = System.Math.Abs(error) > JumpTicks
                ? System.Math.Max(Time, target)
                : Time + ticks + System.Math.Max(-MaxCorrection * ticks, System.Math.Min(MaxCorrection * ticks, error * 0.1));
            // There is nothing to show before the first or after the last known state.
            Time = System.Math.Max(oldest, System.Math.Min(newest, Time));
        }
    }
}
