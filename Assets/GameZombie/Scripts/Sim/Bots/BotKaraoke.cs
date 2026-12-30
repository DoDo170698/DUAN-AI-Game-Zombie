using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>
    /// With a crowd on their heels a bot that happens to be near a karaoke set switches it on, if the room is far enough from the
    /// team: the music is to draw them away from it and not into it. One at a time, and whoever is on his way goes on.
    /// </summary>
    internal sealed class BotKaraoke
    {
        /// <summary>As the crow flies it may be the room next door. The way there is not to be longer than so many times the range.</summary>
        private const float MostDetour = 1.6f;
        /// <summary>Whoever is not there after so long does not get there. That set is left alone from then on.</summary>
        private const float Patience = 8f;

        private readonly IMatchView _view;
        private readonly BotSquad _squad;
        private readonly BotConfig _config;
        private int _bot = BotSquadBoard.None, _speaker = BotSquadBoard.None, _givenUp;
        private uint _until;

        public BotKaraoke(IMatchView view, BotSquad squad)
        {
            _view = view;
            _squad = squad;
            _config = view.Config.Bot;
        }

        /// <summary>The set this bot is to switch on, or -1.</summary>
        public int SpeakerFor(int id) => id == _bot ? _speaker : BotSquadBoard.None;

        public void Tick()
        {
            if (_view.Karaoke.Count == 0) return;
            if (!IsWorthIt())
            {
                _bot = _speaker = BotSquadBoard.None;
                return;
            }
            if (_bot != BotSquadBoard.None && _view.Match.Tick >= _until) _givenUp |= 1 << _speaker;
            if (_bot == BotSquadBoard.None || !IsFree(_bot) || !IsAway(_speaker)) Choose();
        }

        private bool IsWorthIt()
        {
            if (_squad.Board.BoardNow || _squad.Boss.Fights || _squad.Board.AnchorId == BotSquadBoard.None) return false;
            for (int i = 0; i < _view.Karaoke.Count; i++) if (_view.Karaoke.Speaker(i).Mode == KaraokeMode.Playing) return false;
            return BotCardUse.Hunters(_view) >= _config.botKaraokeZombies;
        }

        private void Choose()
        {
            _bot = _speaker = BotSquadBoard.None;
            _until = _view.Match.Tick + SimTime.ToTicks(Patience);
            float shortest = _config.botKaraokeRange * MostDetour;
            for (int speaker = 0; speaker < _view.Karaoke.Count; speaker++)
            {
                if (!IsAway(speaker)) continue;
                Vector3 stand = _view.Level.Karaoke[speaker].Stand;
                for (int id = 0; id < _view.SurvivorCount; id++)
                {
                    Vector3 position = _view.Survivor(id).Position;
                    if (!IsFree(id) || (position - stand).sqrMagnitude > _config.botKaraokeRange * _config.botKaraokeRange ||
                        !_squad.TryPathLength(position, stand, out float length) || length >= shortest) continue;
                    shortest = length;
                    (_bot, _speaker) = (id, speaker);
                }
            }
        }

        private bool IsAway(int speaker) => _view.Karaoke.Speaker(speaker).Mode == KaraokeMode.Ready && (_givenUp & 1 << speaker) == 0 &&
            HordeData.FlatDistance(_view.Level.Karaoke[speaker].Room, _view.Survivor(_squad.Board.AnchorId).Position) >= _config.botKaraokeAway;

        private bool IsFree(int id) => id != _squad.Board.AnchorId && !_view.Survivor(id).IsHuman && _view.Survivor(id).Life == LifeState.Healthy &&
            _squad.Board.ReviveTarget[id] == BotSquadBoard.None && _squad.Board.Role[id] == BotRole.None;
    }
}
