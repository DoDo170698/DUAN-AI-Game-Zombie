using GameZombie.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace GameZombie.Client
{
    /// <summary>
    /// The two pieces of cardboard on the counter of a safe room, large enough to read while the player stands in front of
    /// them: where each road leads, what it asks for and what it gives.
    /// </summary>
    internal sealed class RouteBoards : VisualElement
    {
        private const float ReadableRange = 4f, ReadableAngle = 60f;

        private readonly Board _a = new Board(false), _b = new Board(true);

        public RouteBoards()
        {
            UiKit.At(this, left: 0f, top: 212f, right: 0f);
            pickingMode = PickingMode.Ignore;
            style.justifyContent = Justify.Center;
            style.flexDirection = FlexDirection.Row;
            Add(_a);
            Add(_b);
        }

        /// <param name="aimed">The road that E would choose, below zero for none.</param>
        public void Refresh(HudContext hud, bool allowed, int aimed)
        {
            RunViewState run = hud.View.Run.State;
            bool shown = allowed && hud.View.Match.Phase == MatchPhase.SafeRoom && run.Road == 0 && run.OfferA.First != RoutePiece.None && hud.Self.Life == LifeState.Healthy;
            if (shown)
            {
                Vector3 a = hud.View.Level.Exit.RoadA, b = hud.View.Level.Exit.RoadB, middle = (a + b) * 0.5f, to = middle - hud.Self.Position;
                to.y = 0f;
                shown = aimed >= 0 || to.sqrMagnitude < ReadableRange * ReadableRange && Mathf.Abs(hud.Bearing(middle)) < ReadableAngle;
                // On the screen they stand the way they lie on the counter.
                if (shown) style.flexDirection = Mathf.DeltaAngle(hud.Bearing(a), hud.Bearing(b)) >= 0f ? FlexDirection.Row : FlexDirection.RowReverse;
            }
            UiKit.Show(this, shown);
            if (!shown) return;
            _a.Set(run.OfferA, hud.View.Config.Run, aimed == 0, Voters(run.Votes, 1, hud.PlayerId));
            _b.Set(run.OfferB, hud.View.Config.Run, aimed == 1, Voters(run.Votes, 2, hud.PlayerId));
        }

        /// <param name="road">1 or 2, as in <see cref="RunViewState.Votes"/>.</param>
        internal static (int Others, bool Own) Voters(ushort votes, int road, int playerId)
        {
            int others = 0;
            bool own = false;
            for (int id = 0; id < 8; id++)
            {
                if ((votes >> id * 2 & 3) != road) continue;
                if (id == playerId) own = true;
                else others++;
            }
            return (others, own);
        }

        private sealed class Board : VisualElement
        {
            private static readonly string[] MarkClasses = { "gz-route-familiar", "gz-route-crowded", "gz-route-quiet", "gz-route-rain", "gz-route-jam", "gz-route-dark" };
            private static readonly string[] RewardClasses = { "gz-route-ammo", "gz-route-cards", "gz-route-medkits", "gz-route-hush", "gz-route-ammo", "gz-route-rare" };

            private readonly VisualElement _mark, _reward;
            private readonly Label _name, _place, _risk, _gain, _votes;
            private (int, int, int) _shown = (-1, -1, -1);
            private (int, bool) _votesShown = (-1, false);
            private int _kind;

            public Board(bool turned)
            {
                AddToClassList("gz-route");
                pickingMode = PickingMode.Ignore;
                VisualElement paper = UiKit.Block(this, "gz-route__paper");
                // The same picture twice must not look like it.
                if (turned) paper.style.scale = new Scale(new Vector3(-1f, 1f, 1f));
                paper.style.rotate = new Rotate(turned ? 1.5f : -1f);
                VisualElement words = UiKit.Block(this, "gz-route__words");
                VisualElement head = UiKit.Block(words, "gz-row");
                _mark = UiKit.Block(head, "gz-route__mark " + MarkClasses[0]);
                VisualElement names = UiKit.Block(head);
                names.style.flexShrink = 1f;
                _name = UiKit.Text(names, "t-title gz-route__ink");
                _place = UiKit.Text(names, "t-button is-wrapped gz-route__ink");
                _risk = UiKit.Text(words, "t-body is-bold is-wrapped gz-route__ink");
                _risk.style.marginTop = 10f;
                VisualElement gain = UiKit.Block(words, "gz-row");
                gain.style.marginTop = 10f;
                _reward = UiKit.Block(gain, "gz-route__reward " + RewardClasses[0]);
                _gain = UiKit.Text(gain, "t-button is-wrapped gz-route__ink");
                _gain.style.flexShrink = 1f;
                _votes = UiKit.Text(this, "t-small is-bold is-plated gz-route__votes");
            }

            public void Set(in StagePlan road, RunConfig config, bool aimed, (int Others, bool Own) votes)
            {
                EnableInClassList("is-aimed", aimed);
                if (UiKit.Changed(ref _votesShown, votes))
                {
                    _votes.text = UiText.RoadVotes(votes.Others, votes.Own);
                    UiKit.Show(_votes, votes.Own || votes.Others > 0);
                }
                if (!UiKit.Changed(ref _shown, ((int)road.Mark, (int)road.First, (int)road.Second))) return;
                _mark.RemoveFromClassList(MarkClasses[_kind]);
                _reward.RemoveFromClassList(RewardClasses[_kind]);
                _kind = (int)road.Mark;
                _mark.AddToClassList(MarkClasses[_kind]);
                _reward.AddToClassList(RewardClasses[_kind]);
                _name.text = UiText.Mark(road.Mark);
                _place.text = UiText.Way(road);
                _risk.text = UiText.RoadRisk(road.Mark, config);
                _gain.text = UiText.RoadGain(road.Mark, config);
            }
        }
    }
}
