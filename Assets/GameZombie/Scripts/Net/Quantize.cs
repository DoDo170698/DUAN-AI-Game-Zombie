using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Net
{
    /// <summary>Numbers to small integers and back. Lengths in centimetres, timers as the tick they end at.</summary>
    internal static class Quantize
    {
        public const float PositionError = 0.0051f;
        private const int XzBias = 1 << 16, YBias = 1 << 12, VelocityBias = 1 << 11;
        private const uint EndTicks = 65535u;

        public static int Xz(float metres) => Mathf.Clamp(Mathf.RoundToInt(metres * 100f), -XzBias, XzBias - 1) + XzBias;
        public static float Xz(int value) => (value - XzBias) * 0.01f;
        public static int Y(float metres) => Mathf.Clamp(Mathf.RoundToInt(metres * 100f), -YBias, YBias - 1) + YBias;
        public static float Y(int value) => (value - YBias) * 0.01f;
        public static int Velocity(float value) => Mathf.Clamp(Mathf.RoundToInt(value * 100f), 1 - VelocityBias, VelocityBias - 1) + VelocityBias;
        public static float Velocity(int value) => (value - VelocityBias) * 0.01f;

        public static int Angle(float degrees, int bits) => Mathf.RoundToInt(Mathf.Repeat(degrees, 360f) / 360f * (1 << bits)) & ((1 << bits) - 1);
        public static float Angle(int value, int bits) => value * 360f / (1 << bits);
        /// <summary>-90 to 90 degrees in 16 bits.</summary>
        public static int Pitch(float degrees) => Mathf.RoundToInt((Mathf.Clamp(degrees, -90f, 90f) + 90f) / 180f * 65535f);
        public static float Pitch(int value) => value / 65535f * 180f - 90f;
        public static int Unsigned(float value, float step, int bits) => Mathf.Clamp(Mathf.RoundToInt(value / step), 0, (1 << bits) - 1);
        public static int Signed(float value, float step, int bits) =>
            Mathf.Clamp(Mathf.RoundToInt(value / step), 1 - (1 << (bits - 1)), (1 << (bits - 1)) - 1) + (1 << (bits - 1));
        public static float Signed(int value, float step, int bits) => (value - (1 << (bits - 1))) * step;

        /// <summary>A running timer keeps one value until it ends, so it costs nothing while it runs. Zero means not running.</summary>
        public static int EndTick(float secondsLeft, uint tick)
        {
            if (!(secondsLeft > 0.001f)) return 0;
            uint left = (uint)Mathf.Clamp(Mathf.RoundToInt(Mathf.Min(secondsLeft, 500f) * SimTime.TicksPerSecond), 1, 30000);
            return (int)((tick + left) % EndTicks) + 1;
        }

        public static float SecondsLeft(int endTick, uint tick)
        {
            if (endTick == 0) return 0f;
            uint left = ((uint)(endTick - 1) + EndTicks - tick % EndTicks) % EndTicks;
            return left > 32767u ? 0f : left * SimTime.TickSeconds;
        }

        public static int StartTick(float seconds, uint tick) => (int)((tick - (uint)Mathf.Max(0, Mathf.RoundToInt(seconds * SimTime.TicksPerSecond))) & 0xFFFFu);
        public static float SecondsSince(int startTick, uint tick) => ((tick - (uint)startTick) & 0xFFFFu) * SimTime.TickSeconds;
    }

    internal static class WorldQuantizer
    {
        public static void Fill(IMatchView view, WorldLayout layout, int[] target)
        {
            uint tick = view.Match.Tick;
            FillMatch(view, tick, target);
            for (int id = 0; id < layout.Survivors; id++) FillSurvivor(view.Survivor(id), tick, target, layout.SurvivorAt(id));
            for (int id = 0; id < layout.Gates; id++)
            {
                ref readonly GateState gate = ref view.Gate(id);
                target[layout.GateAt(id) + GateField.Mode] = (int)gate.Mode;
                target[layout.GateAt(id) + GateField.Progress] = Quantize.Unsigned(gate.Progress, 1f / 255f, 8);
            }
            for (int id = 0; id < layout.FirstFind; id++) target[layout.PickupAt(id)] = view.Pickup(id).Available ? 1 : 0;
            for (int id = layout.FirstFind; id < layout.Pickups; id++) target[layout.PickupAt(id)] = FindNet.Pack(view.Pickup(id), view.Config);
            RogueQuantizer.Fill(view, layout, tick, target);
            BossQuantizer.Fill(view, layout, tick, target);
            RunQuantizer.Fill(view, layout, tick, target);
            KaraokeQuantizer.Fill(view, layout, tick, target);
            for (int slot = 0; slot < layout.Zombies; slot++) FillZombie(view.Zombies.Get(slot), tick, target, layout.ZombieAt(slot));
        }

        private static void FillMatch(IMatchView view, uint tick, int[] target)
        {
            ref readonly MatchState match = ref view.Match;
            target[MatchField.Phase] = (int)match.Phase;
            target[MatchField.Result] = (int)match.Result;
            target[MatchField.Reason] = (int)match.Reason;
            target[MatchField.PhaseEnd] = Quantize.EndTick(match.PhaseTimeLeft, tick);
            target[MatchField.Holdout] = Quantize.Unsigned(match.HoldoutSeconds, SimTime.TickSeconds, 16);
            target[MatchField.Kills] = Mathf.Clamp(match.ZombiesKilled, 0, 65535);
            target[MatchField.Escaped] = Mathf.Clamp(match.EscapedCount, 0, 7);
            target[MatchField.Pacing] = (int)view.Pacing;
            target[MatchField.Intensity] = Quantize.Unsigned(view.TeamIntensity, 1f, 7);
        }

        private static void FillSurvivor(in SurvivorState s, uint tick, int[] target, int at)
        {
            target[at + SurvivorField.X] = Quantize.Xz(s.Position.x);
            target[at + SurvivorField.Y] = Quantize.Y(s.Position.y);
            target[at + SurvivorField.Z] = Quantize.Xz(s.Position.z);
            target[at + SurvivorField.VelocityX] = Quantize.Velocity(s.Velocity.x);
            target[at + SurvivorField.VelocityY] = Quantize.Velocity(s.Velocity.y);
            target[at + SurvivorField.VelocityZ] = Quantize.Velocity(s.Velocity.z);
            target[at + SurvivorField.Yaw] = Quantize.Angle(s.Yaw, 16);
            target[at + SurvivorField.Pitch] = Quantize.Pitch(s.Pitch);
            target[at + SurvivorField.IsHuman] = s.IsHuman ? 1 : 0;
            target[at + SurvivorField.Life] = (int)s.Life;
            target[at + SurvivorField.Grounded] = s.Grounded ? 1 : 0;
            target[at + SurvivorField.Crouching] = s.Crouching ? 1 : 0;
            target[at + SurvivorField.Aiming] = s.Aiming ? 1 : 0;
            target[at + SurvivorField.Health] = Mathf.Clamp(s.Health, 0, 255);
            target[at + SurvivorField.Medkits] = Mathf.Clamp(s.Medkits, 0, 7);
            target[at + SurvivorField.Active] = (int)s.Active;
            target[at + SurvivorField.PrimaryId] = (int)s.Primary.Id;
            target[at + SurvivorField.PrimaryMagazine] = Mathf.Clamp(s.Primary.Magazine, 0, 255);
            target[at + SurvivorField.PrimaryReserve] = Mathf.Clamp(s.Primary.Reserve, -1, 1022) + 1;
            target[at + SurvivorField.PrimaryReady] = Quantize.EndTick(s.Primary.Cooldown, tick);
            target[at + SurvivorField.PistolMagazine] = Mathf.Clamp(s.Pistol.Magazine, 0, 255);
            target[at + SurvivorField.PistolReserve] = Mathf.Clamp(s.Pistol.Reserve, -1, 1022) + 1;
            target[at + SurvivorField.PistolReady] = Quantize.EndTick(s.Pistol.Cooldown, tick);
            target[at + SurvivorField.Reloading] = s.Reloading ? 1 : 0;
            target[at + SurvivorField.ReloadEnd] = Quantize.EndTick(s.ReloadLeft, tick);
            target[at + SurvivorField.EquipEnd] = Quantize.EndTick(s.EquipLeft, tick);
            target[at + SurvivorField.ShoveEnd] = Quantize.EndTick(s.ShoveCooldown, tick);
            target[at + SurvivorField.InvulnerableEnd] = Quantize.EndTick(s.InvulnerableLeft, tick);
            target[at + SurvivorField.BleedoutEnd] = Quantize.EndTick(s.BleedoutLeft, tick);
            target[at + SurvivorField.Ads] = Quantize.Unsigned(s.AdsProgress, 1f / 127f, 7);
            target[at + SurvivorField.Spread] = Quantize.Unsigned(s.SpreadDeg, 0.05f, 8);
            target[at + SurvivorField.RecoilPitch] = Quantize.Signed(s.RecoilPitch, 0.05f, 9);
            target[at + SurvivorField.RecoilYaw] = Quantize.Signed(s.RecoilYaw, 0.05f, 9);
            target[at + SurvivorField.Action] = (int)s.Action;
            target[at + SurvivorField.ActionTarget] = Mathf.Clamp(s.ActionTargetId, -1, 510) + 1;
            target[at + SurvivorField.ActionProgress] = Quantize.Unsigned(s.ActionProgress, 1f / 255f, 8);
            target[at + SurvivorField.Reviver] = Mathf.Clamp(s.ReviverId, -1, 6) + 1;
            target[at + SurvivorField.Kills] = Mathf.Clamp(s.Stats.Kills, 0, 65535);
            target[at + SurvivorField.Headshots] = Mathf.Clamp(s.Stats.Headshots, 0, 65535);
            target[at + SurvivorField.TimesDowned] = Mathf.Clamp(s.Stats.TimesDowned, 0, 255);
            target[at + SurvivorField.Revives] = Mathf.Clamp(s.Stats.RevivesDone, 0, 255);
            target[at + SurvivorField.ShotsFired] = Mathf.Clamp(s.Stats.ShotsFired, 0, 65535);
            target[at + SurvivorField.ShotsHit] = Mathf.Clamp(s.Stats.ShotsHit, 0, 65535);
            target[at + SurvivorField.Outcome] = (int)s.Stats.Outcome;
            target[at + SurvivorField.Noise] = Mathf.Clamp(s.Stats.NoiseMade, 0, (1 << 20) - 1);
            target[at + SurvivorField.Lured] = Mathf.Clamp(s.Stats.ZombiesLured, 0, 65535);
            target[at + SurvivorField.KillsWhileDowned] = Mathf.Clamp(s.Stats.KillsWhileDowned, 0, 255);
            target[at + SurvivorField.Helmets] = Mathf.Clamp(s.Stats.HelmetsKnocked, 0, 255);
            target[at + SurvivorField.WatchSeconds] = Mathf.Clamp(s.Stats.WatchTicks / SimTime.TicksPerSecond, 0, 4095);
            target[at + SurvivorField.Speakers] = Mathf.Clamp(s.Stats.SpeakersBroken, 0, 15);
            target[at + SurvivorField.ZoneEntry] = Mathf.Clamp(s.Stats.LastZoneEntryTick, 0, (1 << 20) - 1);
            int push = Quantize.EndTick(s.PushLeft, tick);
            target[at + SurvivorField.PushX] = push != 0 ? Quantize.Velocity(s.Push.x) : 0;
            target[at + SurvivorField.PushY] = push != 0 ? Quantize.Velocity(s.Push.y) : 0;
            target[at + SurvivorField.PushZ] = push != 0 ? Quantize.Velocity(s.Push.z) : 0;
            target[at + SurvivorField.PushEnd] = push;
            target[at + SurvivorField.PistolId] = (int)s.Pistol.Id;
            target[at + SurvivorField.PrimaryRounds] = (int)s.Primary.Rounds;
            target[at + SurvivorField.PrimaryRoundsLeft] = Mathf.Clamp(s.Primary.RoundsLeft, 0, 127);
            target[at + SurvivorField.PrimarySilenced] = s.Primary.Silenced ? 1 : 0;
            target[at + SurvivorField.PistolRounds] = (int)s.Pistol.Rounds;
            target[at + SurvivorField.PistolRoundsLeft] = Mathf.Clamp(s.Pistol.RoundsLeft, 0, 127);
            target[at + SurvivorField.PistolSilenced] = s.Pistol.Silenced ? 1 : 0;
            target[at + SurvivorField.Armor] = Mathf.Clamp(s.Armor, 0, 127);
            target[at + SurvivorField.Throwable] = (int)s.Throwable;
            target[at + SurvivorField.Throwables] = Mathf.Clamp(s.Throwables, 0, 3);
            target[at + SurvivorField.BoostEnd] = Quantize.EndTick(s.BoostLeft, tick);
        }

        /// <summary>An empty slot is all zeros; the codec relies on it.</summary>
        private static void FillZombie(in ZombieState z, uint tick, int[] target, int at)
        {
            if (z.Mode == ZombieMode.Inactive)
            {
                System.Array.Clear(target, at, WorldLayout.Zombie.Count);
                return;
            }
            target[at + ZombieField.X] = Quantize.Xz(z.Position.x);
            target[at + ZombieField.Z] = Quantize.Xz(z.Position.z);
            target[at + ZombieField.Yaw] = Quantize.Angle(z.Yaw, 8);
            target[at + ZombieField.Speed] = Quantize.Unsigned(z.Speed, 0.1f, 7);
            target[at + ZombieField.Mode] = (int)z.Mode;
            target[at + ZombieField.ModeStart] = Quantize.StartTick(z.ModeTime, tick);
            target[at + ZombieField.Target] = Mathf.Clamp(z.TargetSurvivorId, -1, 6) + 1;
            target[at + ZombieField.Y] = Quantize.Y(z.Position.y);
            target[at + ZombieField.Alive] = 1;
            target[at + ZombieField.Generation] = z.Generation;
            target[at + ZombieField.Variant] = z.Variant & 3;
        }
    }
}
