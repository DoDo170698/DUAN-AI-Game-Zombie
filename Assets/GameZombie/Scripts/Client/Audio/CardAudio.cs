using GameZombie.Sim;

namespace GameZombie.Client
{
    /// <summary>Cards of the player and the team. Cards of teammates are silent.</summary>
    internal sealed class CardAudio
    {
        private const float DealAfterPick = 0.35f;

        private readonly AudioContext _audio;
        private byte _own, _team;
        private float _sincePick = DealAfterPick;

        public CardAudio(AudioContext audio) => _audio = audio;

        public void OnEvent(in GameplayEvent e)
        {
            if (_audio.PlayerId < 0) return;
            if (e.Type == GameplayEventType.TeamCardTaken) _audio.Pool.Play2D(AudioCue.CardTeam);
            else if (e.Type == GameplayEventType.CardTaken && _audio.IsOwn(e.ActorId)) _audio.Pool.Play2D(AudioCue.CardPick);
            else return;
            _sincePick = 0f;
        }

        /// <summary>
        /// Every new offer has a new number, exchanged ones too, for which there is no event. Offers of the player and the
        /// team that come together are dealt with one sound; one that follows a pick waits for that to be heard.
        /// </summary>
        public void Update(float dt)
        {
            if (_audio.PlayerId < 0) return;
            ICardView cards = _audio.View.Cards;
            byte own = cards.Hand(_audio.PlayerId).Offer.Number, team = cards.Team.Offer.Number;
            bool dealt = own != 0 && own != _own || team != 0 && team != _team;
            (_own, _team) = (own, team);
            if (dealt && _sincePick >= DealAfterPick) _audio.Pool.Play2D(AudioCue.CardDeal);
            else if (dealt) _audio.PlayLater(DealAfterPick - _sincePick, AudioCue.CardDeal, default, _audio.PlayerId);
            _sincePick += dt;
        }
    }
}
