using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>
    /// The whistle does for everybody what a shout does for those with a microphone. Either of them starts the card that
    /// draws zombies onto the one who made the noise.
    /// </summary>
    internal sealed class WhistleSystem
    {
        private readonly SimContext _ctx;
        private readonly VoiceNoise _voices;

        public WhistleSystem(SimContext ctx, VoiceNoise voices)
        {
            _ctx = ctx;
            _voices = voices;
        }

        /// <summary>After the voices, before the zombies listen.</summary>
        public void Tick()
        {
            for (int id = 0; id < _ctx.Survivors.Length; id++)
            {
                SurvivorRuntime rt = _ctx.Runtime[id];
                ref HandState hand = ref _ctx.Cards.HandOf(id);
                Blow(id, rt, ref hand);
                if (rt.Shouted) Lure(id, ref hand);
                rt.Shouted = false;
            }
        }

        private void Blow(int id, SurvivorRuntime rt, ref HandState hand)
        {
            if (!rt.Held(CommandButtons.Whistle)) rt.WhistlePress = default;
            if (_ctx.Survivors[id].Life == LifeState.Dead || !rt.Held(CommandButtons.Whistle) || rt.WhistlePress.Consumed) return;
            if (!CardRules.MayWhistle(_ctx.View, id))
            {
                rt.WhistlePress.Consumed = true;
                _ctx.Reject(id, RejectReason.HoldsBreath);
                return;
            }
            // A key pressed a moment too early still counts when it is held.
            if (hand.WhistleCooldownLeft > SimTime.Epsilon) return;
            rt.WhistlePress.Consumed = true;
            hand.WhistleCooldownLeft = _ctx.Config.Roguelite.whistleCooldown;
            _voices.Emit(id, VoiceLoudness.Shout);
            _ctx.Events.Emit(new GameplayEvent
            {
                Type = GameplayEventType.WhistleBlown, ActorId = id, Position = _ctx.Eye(id),
                Value = CardRules.VoiceRadius(_ctx.View, id, VoiceLoudness.Shout)
            });
        }

        /// <summary>C01. With nobody around to hear it, the card stays ready.</summary>
        private void Lure(int id, ref HandState hand)
        {
            if (hand.LureCooldownLeft > SimTime.Epsilon || !CardRules.Has(_ctx.View, id, CardId.C01)) return;
            CardConfig cards = _ctx.Config.Cards;
            int count = _ctx.Horde.Lure(id, cards.lureRadius, cards.lureSeconds);
            if (count <= 0) return;
            hand.LureLeft = cards.lureSeconds;
            hand.LureCooldownLeft = cards.lureCooldown;
            _ctx.Survivors[id].Stats.ZombiesLured += count;
            _ctx.Events.Emit(new GameplayEvent
            {
                Type = GameplayEventType.LureStarted, ActorId = id, Position = _ctx.Survivors[id].Position,
                Value = cards.lureSeconds, Amount = count
            });
        }
    }
}
