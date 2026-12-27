using UnityEngine;

namespace GameZombie.Sim
{
    public enum VoiceLoudness : byte { Silent, Whisper, Talk, Shout }

    /// <summary>What a level of <see cref="SurvivorCommand.Voice"/> means. The settings and the HUD ask here too, so they show what zombies hear.</summary>
    public static class VoiceScale
    {
        public static VoiceLoudness Step(SurvivorConfig config, byte level)
        {
            if (level == 0 || level < config.voiceWhisperLevel) return VoiceLoudness.Silent;
            if (level < config.voiceTalkLevel) return VoiceLoudness.Whisper;
            return level < config.voiceShoutLevel ? VoiceLoudness.Talk : VoiceLoudness.Shout;
        }

        /// <summary>Metres.</summary>
        public static float Radius(SurvivorConfig config, VoiceLoudness loudness)
        {
            switch (loudness)
            {
                case VoiceLoudness.Whisper: return config.voiceWhisperRadius;
                case VoiceLoudness.Talk: return config.voiceTalkRadius;
                case VoiceLoudness.Shout: return config.voiceShoutRadius;
                default: return 0f;
            }
        }
    }

    /// <summary>
    /// Turns the voice in the commands into noise, one per interval and survivor. The loudest moment since the last noise
    /// counts, so a short cry carries as far as it should.
    /// </summary>
    internal sealed class VoiceNoise
    {
        /// <summary>A word needs this long to reach its full loudness, so its noise waits at least that long.</summary>
        private const float OnsetSeconds = 0.15f;

        private readonly SimContext _ctx;
        private readonly SurvivorConfig _config;

        public VoiceNoise(SimContext ctx)
        {
            _ctx = ctx;
            _config = ctx.Config.Survivor;
        }

        public void Tick(float dt)
        {
            for (int id = 0; id < _ctx.Survivors.Length; id++) Step(id, dt);
        }

        private void Step(int id, float dt)
        {
            SurvivorRuntime rt = _ctx.Runtime[id];
            if (_ctx.Survivors[id].Life == LifeState.Dead)
            {
                rt.VoicePeak = VoiceLoudness.Silent;
                return;
            }
            VoiceLoudness now = VoiceScale.Step(_config, rt.Command.Voice);
            if (rt.VoicePeak == VoiceLoudness.Silent && now != VoiceLoudness.Silent) rt.VoiceLeft = Mathf.Max(rt.VoiceLeft, OnsetSeconds);
            if (now > rt.VoicePeak) rt.VoicePeak = now;
            rt.VoiceLeft = Mathf.Max(0f, rt.VoiceLeft - dt);
            if (rt.VoicePeak == VoiceLoudness.Silent || rt.VoiceLeft > SimTime.Epsilon) return;
            Emit(id, rt.VoicePeak);
            rt.VoicePeak = VoiceLoudness.Silent;
            rt.VoiceLeft = _config.voiceNoiseInterval;
        }

        /// <summary>One sound from the mouth of a survivor. A whistle is a shout that needs no microphone.</summary>
        public void Emit(int survivorId, VoiceLoudness loudness)
        {
            _ctx.Noise.Emit(new NoiseEvent
            {
                Kind = NoiseKind.Voice, SourceSurvivorId = survivorId, Position = _ctx.Survivors[survivorId].Position,
                Radius = CardRules.VoiceRadius(_ctx.View, survivorId, loudness)
            });
            if (loudness == VoiceLoudness.Shout) _ctx.Runtime[survivorId].Shouted = true;
            if (CardRules.Has(_ctx.View, survivorId, CardId.C02)) GiveBeat(survivorId);
        }

        /// <summary>C02. For the others, not for the one who speaks.</summary>
        private void GiveBeat(int survivorId)
        {
            CardConfig cards = _ctx.Config.Cards;
            for (int other = 0; other < _ctx.Survivors.Length; other++)
                if (other != survivorId && _ctx.Survivors[other].Life != LifeState.Dead && CardRules.Near(_ctx.View, survivorId, other, cards.beatRange))
                    _ctx.Cards.HandOf(other).SteadyLeft = cards.beatSeconds;
        }
    }
}
