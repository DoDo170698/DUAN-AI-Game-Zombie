using GameZombie.Sim;

namespace GameZombie.Client
{
    /// <summary>
    /// How far the fight with the boss is, for the ear: each broken speaker takes one layer of the tune away. Events are quick,
    /// the state catches up for whoever joins later. It only ever goes forward, so hearing the same thing twice changes nothing.
    /// </summary>
    internal sealed class BossFight
    {
        public const int Layers = 3;
        /// <summary>While the speakers are shorted the tune sinks, and comes back with the boss.</summary>
        internal const float ShortedLevel = 0.4f;

        public bool Begun { get; private set; }
        public bool Over { get; private set; }
        public int Broken { get; private set; }
        public bool Shorted { get; private set; }
        public bool On => Begun && !Over;

        public void OnEvent(in GameplayEvent e)
        {
            switch (e.Type)
            {
                case GameplayEventType.BossArrived: Begun = true; break;
                case GameplayEventType.BossSpeakerBroken: Break(e.Param); break;
                case GameplayEventType.BossKilled: Over = true; break;
            }
        }

        public void Update(IMatchView view)
        {
            ref readonly BossState boss = ref view.Boss.State;
            if (boss.Act == BossAct.Dying || Begun && view.Match.Phase > MatchPhase.Holdout) Over = true;
            else if (boss.Act != BossAct.None)
            {
                Begun = true;
                Break(boss.Stage - 1);
            }
            Shorted = boss.Act == BossAct.Shorted;
        }

        private void Break(int speakers)
        {
            if (speakers > Broken) Broken = System.Math.Min(speakers, Layers);
        }

        /// <param name="layer">0 is the floor of drums and bass, the last one to go.</param>
        public float Level(int layer) => !On || layer >= Layers - Broken ? 0f : Shorted ? ShortedLevel : 1f;
    }

    /// <summary>Tells an event that comes a second time over the network. Only for kinds that cannot happen twice in one tick.</summary>
    internal sealed class EventEcho
    {
        private readonly GameplayEvent[] _heard = new GameplayEvent[32];
        private int _next;

        public bool Heard(in GameplayEvent e)
        {
            // A burning zombie is told of again and again, and a whole group of them would drive everything else out of the memory.
            if (e.Type < GameplayEventType.BossArrived || e.Type == GameplayEventType.ZombieBurning) return false;
            foreach (ref readonly GameplayEvent old in new System.ReadOnlySpan<GameplayEvent>(_heard))
                if (old.Type == e.Type && old.Tick == e.Tick && old.ActorId == e.ActorId && old.TargetId == e.TargetId) return true;
            _heard[_next] = e;
            _next = (_next + 1) % _heard.Length;
            return false;
        }
    }
}
