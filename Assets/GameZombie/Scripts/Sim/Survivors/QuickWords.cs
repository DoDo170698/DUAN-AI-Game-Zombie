using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>What anybody can say without a microphone, in the order of the wheel: the first on top, the others clockwise.</summary>
    public enum QuickWord : byte { None, Go, Wait, Follow, Careful, Medkit, Thanks, Sorry, Quiet }

    public static class QuickWords
    {
        public const int Count = (int)QuickWord.Quiet;

        public static bool Exists(QuickWord word) => word != QuickWord.None && word <= QuickWord.Quiet;
        /// <param name="place">On the wheel, from 0.</param>
        public static QuickWord At(int place) => (QuickWord)(place + (int)QuickWord.Go);

        /// <summary>For the bots, who do something about it, as well as for the players, who read it.</summary>
        public static bool Hears(IMatchView view, int id, int speaker) =>
            HordeData.FlatDistance(view.Survivor(id).Position, view.Survivor(speaker).Position) <= view.Config.Survivor.quickWordRange * RunRules.HearingScale(view);
    }

    /// <summary>
    /// Says what players choose on the wheel (04-game-design.md section 4.1): a whisper to the zombies, an event for every
    /// machine, and something to do for the bots around. Whoever sends one after the other is heard once in a while.
    /// </summary>
    internal sealed class QuickWordSystem
    {
        private readonly SimContext _ctx;
        private readonly VoiceNoise _voices;
        private readonly BotOrders _orders;

        public QuickWordSystem(SimContext ctx, VoiceNoise voices, BotOrders orders)
        {
            _ctx = ctx;
            _voices = voices;
            _orders = orders;
        }

        /// <summary>After the voices, before the zombies listen.</summary>
        public void Tick(float dt)
        {
            for (int id = 0; id < _ctx.Survivors.Length; id++)
            {
                SurvivorRuntime rt = _ctx.Runtime[id];
                rt.WordRest = Mathf.Max(0f, rt.WordRest - dt);
                QuickWord word = rt.Command.Word;
                if (word == QuickWord.None || word == rt.PreviousWord || rt.WordRest > SimTime.Epsilon) continue;
                rt.WordRest = _ctx.Config.Survivor.quickWordRest;
                _voices.Emit(id, VoiceLoudness.Whisper);
                _ctx.Events.Emit(new GameplayEvent
                {
                    Type = GameplayEventType.QuickWordSaid, ActorId = id, Position = _ctx.Eye(id), Param = (byte)word,
                    Value = CardRules.VoiceRadius(_ctx.View, id, VoiceLoudness.Whisper)
                });
                _orders.Hear(id, word);
            }
        }
    }
}
