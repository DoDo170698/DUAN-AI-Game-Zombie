#if QA_ROGUE
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GameZombie.Client;
using GameZombie.Host;
using GameZombie.Sim;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace GameZombie.Qa
{
    /// <summary>
    /// Slice 1 of the roguelite run in the real game: the rules with the configuration of the build, the cards before and during
    /// a match with the keys of the player, cabinets, and the layouts of the level (docs/team/roguelite-run).
    /// </summary>
    public sealed partial class QaAgent
    {
        /// <summary>The stage of the rules on the runner of the game: its level, its physics, its NavMesh, its configuration.</summary>
        private sealed class AgentStage : RogueStage
        {
            private readonly QaAgent _agent;
            private MatchRunner _runner;
            private readonly Dictionary<string, object> _first = new Dictionary<string, object>();
            /// <summary>Every stage of a run in its own scene, as the game does it. Without it all of them stand in the scene that is loaded.</summary>
            public bool OwnScenes;

            public AgentStage(QaAgent agent)
            {
                _agent = agent;
                TakeTheRunner();
            }

            private void TakeTheRunner()
            {
                if (_runner != null) _runner.GameplayEventRaised -= Hear;
                _runner = _agent.Runner;
                _runner.GameplayEventRaised += Hear;
            }

            public override MatchSimulation Sim => _runner.Simulation;
            public override void SetBrain(int id, ISurvivorBrain brain) => _runner.SetBrain(id, brain);
            public override void Check(string code, string what, bool ok, object evidence = null) => _agent.Check(code, what, ok, evidence);

            protected override IEnumerator NewMatch(MatchSetup setup)
            {
                if (OwnScenes && setup.Carry != null && SceneManager.GetActiveScene().name != _agent.SceneOf(setup.Carry))
                {
                    yield return _agent.Into(setup.Carry);
                    yield return _agent.Until(() => !_agent.Shell.IsLoading, LoadTimeout, "the loading screen to go");
                    TakeTheRunner();
                }
                ForgetTheDoors();
                Changes.Undo(_agent.Shell.Config, _first);
                _first.Clear();
                Changes.Apply(_agent.Shell.Config, Before, _first);
                _runner.StartMatch(setup);
                _runner.Paused = true;
                for (float until = Now + 10f; !_runner.Prepared;)
                {
                    if (Now > until) throw new TimeoutException("The obstacles do not cut the NavMesh.");
                    yield return null;
                }
            }

            protected override void StepOnce() => _runner.StepTicks(1);
            private void Hear(GameplayEvent e) => Log.Add(e);
            public void Leave()
            {
                Changes.Undo(_agent.Shell.Config, _first);
                _first.Clear();
                _runner.GameplayEventRaised -= Hear;
            }
        }

        /// <summary>RT-03 to RT-08: 84 checks of cards, cabinets, votes, whistle and special zombies.</summary>
        private IEnumerator CardRulesInTheGame()
        {
            yield return Reload();
            _noZombies = false;
            yield return Until(() => !Shell.IsLoading, LoadTimeout, "the loading screen to go");
            var stage = new AgentStage(this);
            yield return new RogueRules(stage, _args.Text("-qa-rules")).Run();
            stage.Leave();
        }

        // Before the match ------------------------------------------------------------------------------------------------

        /// <summary>04-ui-spec.md 1.7, letter by letter. A number that is read from a wrong configuration shows here too.</summary>
        private static readonly (CardId Card, string Name, string Effect, string Price)[] WordsOfTheDesign =
        {
            (CardId.C01, "Giọng Vàng", "Thổi còi (T): zombie thường trong 25 m đuổi theo bạn 4 giây. Hồi 20 giây.", "Bạn thành mục tiêu thật."),
            (CardId.C07, "Lưng Tựa Lưng", "Có đồng đội sau lưng trong 2 m: chặn 1 đòn từ sau, mỗi 6 giây.", "Đứng một mình thì vô dụng."),
            (CardId.C08, "Chuyền Băng", "Nạp đạn cách đồng đội dưới 3 m: chỉ mất 60% thời gian.", "Người đó mất 5 viên dự trữ."),
            (CardId.C12, "Cứ Để Tôi", "Bạn hạ được zombie đặc biệt thì nó rơi nửa hộp đạn.", "Zombie đặc biệt luôn nhắm bạn."),
            (CardId.C13, "Thợ Khóa", "Công tắc cổng và bộ đàm chỉ cần giữ 0,5 giây.", "Lúc bấm kêu to, vang 20 m."),
            (CardId.C14, "Năm Viên Cuối", "5 viên cuối băng súng chính: trúng thân như trúng đầu. Shotgun chỉ 2 viên.", "Súng chính chỉ nạp được khi hết băng."),
            (CardId.C15, "Đô-mi-nô", "Zombie bị đẩy sẽ xô khựng mọi con nó chạm phải.", "Đẩy hồi chậm hơn: 1,6 giây."),
            (CardId.D1, "Chung Mâm", "Ai dùng túi cứu thương cũng hồi 25 máu cho mọi người trong 4 m.", "Người dùng hồi 40, không phải 60."),
            (CardId.D2, "Góp Đạn", "Nhặt hộp đạn: người nhặt được 50%, hai người gần nhất mỗi người 35%.", "Đi lẻ chỉ được một nửa."),
            (CardId.D5, "Không Ai Ở Lại", "Có người gục: cứu chỉ 2,5 giây, cả đội nạp nhanh gấp rưỡi.", "Chỉ còn 25 giây để cứu.")
        };

        private static string Plain(string text) => text.Replace('\u00A0', ' ').Replace("\u200B", "");
        private static CardId[] Three(CardOffer offer) => new[] { offer.A, offer.B, offer.C };
        private CardOffer OnTheMenu() => CardOffers.Personal(Shell.Opening.Seed, 0, 0, Shell.Opening.Changed ? 1 : 0, 0u, Shell.Config.Cards);
        private bool MenuSays(string text) => Labels(Shell.Menu.Top).Any(l => Plain(l.text).Contains(text));
        private bool MenuShows(CardOffer offer) => Three(offer).All(card => MenuSays(UiText.Card(card)));
        private static string Names(CardOffer offer) => string.Join(", ", Three(offer));

        private IEnumerator OpeningCards()
        {
            // Whatever an earlier scenario has left on the menu goes into this match.
            yield return Reload();
            yield return Until(() => !Shell.IsLoading, LoadTimeout, "the loading screen to go");
            yield return AtMenu();

            var words = new List<string>();
            // The design is written in Vietnamese.
            foreach ((CardId card, string name, string effect, string price) in WordsOfTheDesign.Where(row => !InEnglish))
            {
                foreach ((string says, string should) in new[] { (UiText.Card(card), name), (Plain(UiText.CardEffect(card, Shell.Config)), effect), (Plain(UiText.CardPrice(card, Shell.Config)), price) })
                    if (says != should) words.Add(card + " says \"" + says + "\" instead of \"" + should + "\"");
            }
            Check("cards UI", "all ten cards say word for word what the design says, with the numbers of this build", words.Count == 0, words);

            // The second half of a double click lands on the first card.
            Shell.Play();
            GzScreen screen = Shell.Menu.Top;
            Check("cards UI", "\"Chơi\" shows three cards and does not load yet", screen is OpeningScreen && !Shell.IsLoading, screen?.GetType().Name);
            float opened = Time.unscaledTime;
            _keys.Add(Key.Digit1);
            yield return Frames(4);
            float pressed = Time.unscaledTime - opened;
            LetGo();
            yield return Frames(3);
            if (pressed < 0.22f) Check("cards UI", "a key in the first quarter of a second takes no card", Shell.Menu.Top == screen && !Shell.IsLoading, pressed);
            else _here["too early a key"] = "not measured, the frames were too long: " + pressed;
            yield return Seconds(0.3f);

            CardOffer first = OnTheMenu();
            foreach (Vector2Int size in Sizes)
            {
                yield return Resize(size);
                yield return Judge("opening-" + Screen.width + "x" + Screen.height);
            }
            yield return Resize(Sizes[0]);
            ulong seed = Shell.Opening.Seed;
            Check("cards UI", "the screen has the three cards, their words and the odds", MenuShows(first) && MenuSays(UiText.PickOpening) && MenuSays(Word("Tỉ lệ ra: Thường", "Odds: Common")) && !MenuSays(Word("Độc", "Unique")) &&
                Three(first).All(card => MenuSays(Plain(UiText.CardEffect(card, Shell.Config))) && MenuSays(Plain(UiText.CardPrice(card, Shell.Config)))),
                Labels(Shell.Menu.Top).Select(l => Plain(l.text)).ToList());

            yield return Tap(Key.R);
            yield return Seconds(0.2f);
            CardOffer second = OnTheMenu();
            Check("cards UI", "R gives three other cards", Shell.Opening.Changed && !Three(first).Intersect(Three(second)).Any() && MenuShows(second) && !MenuShows(first), Names(first) + " -> " + Names(second));
            Check("cards UI", "after that the button says so", MenuSays(UiText.CardsChanged) && !MenuSays(UiText.ChangeCards));
            yield return Shot("opening-changed");
            yield return Tap(Key.R);
            yield return Seconds(0.2f);
            Check("cards UI", "there is no second change", MenuShows(second) && Shell.Opening.Seed == seed);

            yield return Press(Key.Escape);
            Check("cards UI", "Esc goes back to the menu", Shell.Menu.Top is MainMenuScreen, Shell.Menu.Top?.GetType().Name);
            yield return Press(Key.Enter);
            yield return Seconds(0.3f);
            Check("cards UI", "coming back deals no new cards and no new change", Shell.Menu.Top is OpeningScreen && Shell.Opening.Seed == seed && Shell.Opening.Changed && MenuShows(second));

            // With the arrows to the third card.
            yield return Press(Key.RightArrow);
            yield return Press(Key.RightArrow);
            string focused = Plain(Focused());
            Check("cards UI", "the arrow keys reach the third card", focused.Contains(UiText.Card(second.C)), focused);
            MatchSession old = Session;
            float chosen = Now;
            yield return Press(Key.Enter);
            yield return NewSession(old);
            yield return Until(() => !Shell.IsLoading, LoadTimeout, "the loading screen to go");
            _here["secondsToMatch"] = Now - chosen;
            HandState mine = View.Cards.Hand(_me);
            Check("cards UI", "the match has the seed of the menu, the card is in the hand of the player and no turn is open", View.Match.Seed == seed && mine.Owned == 1u << (int)second.C && mine.Turns == 0 && mine.RerollsLeft == 0,
                new Map { ["seed"] = View.Match.Seed == seed, ["owned"] = mine.Owned, ["wanted"] = second.C, ["turns"] = mine.Turns });
            Listen();
            float told = -1f;
            yield return Try(() => HudSays(UiText.NoticeBotCards), 8f, (ok, s) => told = ok ? s : -1f);
            Check("cards UI", "the bots pick a few seconds later, and one line says so for all of them", told >= 0f && Enumerable.Range(1, 5).All(id => View.Cards.Hand(id).Owned != 0u) &&
                HudTexts().Count(t => t == UiText.NoticeBotCards) == 1, told);
            Check("cards UI", "the card is in the row above the guns and nothing reminds of a pick", Cells().Count == 1 && !HudSays(UiText.ChooseCard), Cells().Count);
            yield return Shot("opening-in-the-match");

            // "Chơi lại".
            Runner.SetBrain(_me, new ScriptBrain(human: true));
            for (int id = 0; id < 6; id++) Hurt(id, 1000);
            yield return Until(() => Shell.Menu.Top is ResultsScreen, 5f, "the results");
            yield return Seconds(0.9f);
            Check("cards UI", "the results name the card of the player", MenuSays(UiText.CardList(UiText.Name(_me), UiText.Card(second.C))) || Shell.Menu.Top.Query<CardCell>().ToList().Count >= 6, Labels(Shell.Menu.Top).Select(l => l.text).ToList());
            yield return Press(Key.Enter);
            yield return Seconds(0.4f);
            CardOffer next = OnTheMenu();
            Check("cards UI", "\"Chơi lại\" shows three cards for another night, with the change unused", Shell.Menu.Top is OpeningScreen && Shell.Opening.Seed != seed && !Shell.Opening.Changed && MenuShows(next) &&
                CardOffers.Bits(next) != CardOffers.Bits(first), Names(next));
            yield return Shot("opening-again");
            yield return Press(Key.Escape);
            Check("cards UI", "Esc goes back to the results", Shell.Menu.Top is ResultsScreen, Shell.Menu.Top?.GetType().Name);

            Nights();
        }

        /// <summary>RT-02: 200 matches in a row, each with other cards and other special zombies than the two before.</summary>
        private void Nights()
        {
            var alike = new List<string>();
            var before = new List<(uint Cards, string Specials)>();
            for (int i = 0; i < 200; i++)
            {
                ulong seed = Shell.TakeOpening().Seed;
                SpecialPlan plan = SpecialPlan.Choose(seed, Shell.Config);
                (uint, string) now = (CardOffers.Bits(CardOffers.Personal(seed, 0, 0, 0, 0u, Shell.Config.Cards)), plan.Helmets + "/" + plan.Speakers + "/" + plan.Mannequins);
                foreach ((uint cards, string specials) in before.Skip(Math.Max(0, before.Count - 2)))
                    if (cards == now.Item1 || specials == now.Item2) alike.Add(i + ": " + now.Item2);
                before.Add(now);
            }
            Check("RT-02", "200 nights in a row: other opening cards and other special zombies than in the two matches before", alike.Count == 0, alike.Take(10).ToList());
        }

        /// <summary>Cells of the row above the guns that can be seen now.</summary>
        private List<CardCell> Cells() => Session.Hud.Root.Query<CardCell>().ToList().Where(Shown).ToList();

        // The board in the match ------------------------------------------------------------------------------------------

        private CardBoardLogic Board => Session.Hud.Board;
        private HandState MyHand => View.Cards.Hand(_me);

        private IEnumerator CardBoardKeys()
        {
            yield return Fresh(7, quietBots: true, noZombies: true);
            FindRoom(View.Level.Route[1].Position, 12f, 12f, out Vector3 room, out float yaw);
            Put(_me, room);
            yield return Face(yaw);

            // An open turn is mentioned beside the guns at once.
            float shown = -1f;
            yield return Try(() => HudSays(UiText.ChooseCard), 1f, (ok, s) => shown = ok ? s : -1f);
            Check("cards UI", "an open turn is mentioned above the guns, with the key and how many", shown >= 0f && HudSays(UiText.BoardKey), HudTexts());
            yield return Shot("board-reminder");
            float reminded = Now;

            CardOffer offer = MyHand.Offer;
            _keys.Add(Key.Tab);
            yield return Try(() => Session.Hud.Context.BoardOpen && Three(offer).All(c => HudSays(UiText.Card(c))), 0.5f, (ok, s) => shown = ok ? s : -1f);
            Quick("the board with the three cards", shown);
            yield return Seconds(0.3f);
            List<object> problems = TextProblems(Session.Hud.Root);
            Check("cards UI", "the board: every text fits, stays in the window and overlaps nothing", problems.Count == 0, problems);
            MiddleIsFree("own cards");
            yield return Shot("board-own");
            Check("cards UI", "prompts and hints make way for the board, health and ammunition stay", Board.Page == BoardPage.Own && HudSays(Me.Primary.Magazine.ToString()), HudTexts());

            // Walking, turning and shooting go on.
            Vector3 from = Me.Position;
            float turned = Me.Yaw;
            int fired = Me.Stats.ShotsFired;
            _keys.Add(Key.W);
            _left = true;
            for (int i = 0; i < 20; i++)
            {
                _turn = new Vector2(8f, 0f);
                yield return null;
            }
            yield return Seconds(0.4f);
            _keys.Remove(Key.W);
            _left = false;
            Check("cards UI", "with the board open the player walks, turns and shoots", Flat(Me.Position, from) > 0.8f && Mathf.Abs(Mathf.DeltaAngle(turned, Me.Yaw)) > 5f && Me.Stats.ShotsFired > fired && Session.Hud.Context.BoardOpen,
                new Map { ["metres"] = Flat(Me.Position, from), ["degrees"] = Mathf.DeltaAngle(turned, Me.Yaw), ["shots"] = Me.Stats.ShotsFired - fired });
            Put(_me, room);

            // The wheel belongs to the pages.
            _scroll = -120f;
            yield return Seconds(0.25f);
            BoardPage page = Board.Page;
            Check("cards UI", "the wheel turns to the page of the team and does not change the gun", page == BoardPage.Team && Me.Active == WeaponSlot.Primary, page);
            MiddleIsFree("cards of the team");
            yield return Shot("board-team");
            _scroll = 120f;
            yield return Seconds(0.25f);

            // R: three others, once, and no reload.
            Sim.Context.Survivors[_me].Primary.Magazine = 11;
            yield return Tap(Key.R);
            yield return Seconds(0.15f);
            CardOffer other = MyHand.Offer;
            Check("cards UI", "R gives three other cards and does not reload", other.Number != offer.Number && !Three(other).Intersect(Three(offer)).Any() && MyHand.RerollsLeft == 0 && !Me.Reloading && Me.Primary.Magazine == 11,
                Names(offer) + " -> " + Names(other));
            yield return Tap(Key.R);
            yield return Seconds(0.15f);
            Check("cards UI", "R does nothing more after that", MyHand.Offer.Number == other.Number && !Me.Reloading && HudSays(UiText.CardsChanged));

            // Letting go closes, a short press leaves it open, Esc closes only the board.
            _keys.Remove(Key.Tab);
            yield return Seconds(0.15f);
            Check("cards UI", "letting go of Tab closes the board", !Session.Hud.Context.BoardOpen);
            yield return Tap(Key.Digit2);
            yield return Seconds(0.3f);
            bool pistol = Me.Active == WeaponSlot.Pistol;
            yield return Tap(Key.Digit1);
            yield return Seconds(0.3f);
            Check("cards UI", "then 1 and 2 change the gun again and take no card", pistol && Me.Active == WeaponSlot.Primary && MyHand.Owned == 0u);
            yield return Tap(Key.Tab, 0.06f);
            yield return Seconds(0.4f);
            bool stays = Session.Hud.Context.BoardOpen;
            yield return Tap(Key.Escape, 0.06f);
            yield return Seconds(0.15f);
            Check("cards UI", "a short press leaves the board open; Esc closes it and opens no menu", stays && !Session.Hud.Context.BoardOpen && Shell.Menu.Count == 0 && !Runner.Paused, stays);
            yield return Tap(Key.Escape, 0.06f);
            yield return Seconds(0.2f);
            Check("cards UI", "the next Esc pauses", Shell.Menu.Top is PauseScreen && Runner.Paused);
            yield return Tap(Key.Tab, 0.06f);
            yield return Seconds(0.2f);
            Check("cards UI", "Tab opens no cards over the pause", !Session.Hud.Context.BoardOpen);
            yield return Tap(Key.Escape, 0.06f);
            yield return Seconds(0.2f);

            // Falling closes it, and the turn waits.
            yield return Tap(Key.Tab, 0.06f);
            yield return Seconds(0.1f);
            stays = Session.Hud.Context.BoardOpen;
            Hurt(_me, 1000);
            yield return Try(() => !Session.Hud.Context.BoardOpen, 0.5f, (ok, s) => shown = ok ? s : -1f);
            yield return Tap(Key.Tab, 0.06f);
            yield return Seconds(0.2f);
            Check("cards UI", "falling closes the board, and nobody picks cards on the ground; the turn stays", stays && shown >= 0f && !Session.Hud.Context.BoardOpen && MyHand.Turns == 1);
            Restore(_me);
            yield return Seconds(0.2f);

            // 30 seconds after the turn began the reminder gets shorter.
            yield return Seconds(Mathf.Max(0f, reminded + 31f - Now));
            Check("cards UI", "after 30 s the reminder has only the key and the number left", !HudSays(UiText.ChooseCard) && HudSays(UiText.BoardKey), HudTexts());

            // Taking one: at once, once, and the board goes by itself.
            CardId wanted = MyHand.Offer.B;
            yield return Tap(Key.Tab, 0.06f);
            yield return Seconds(0.1f);
            _keys.Add(Key.Digit2);
            yield return Try(() => (MyHand.Owned & 1u << (int)wanted) != 0u && Board.Taken == 1, 0.5f, (ok, s) => shown = ok ? s : -1f);
            Quick("the card that was taken", shown);
            yield return Shot("board-taken", 0.05f);
            yield return Seconds(0.9f);
            _keys.Remove(Key.Digit2);
            yield return Seconds(0.15f);
            Check("cards UI", "2 takes the second card, once; the board closes by itself; the gun is still the same", MyHand.Owned == 1u << (int)wanted && MyHand.Turns == 0 && !Session.Hud.Context.BoardOpen && Me.Active == WeaponSlot.Primary &&
                Count(GameplayEventType.CardTaken, 0, e => e.ActorId == _me) == 1, new Map { ["card"] = wanted, ["owned"] = MyHand.Owned, ["turns"] = MyHand.Turns, ["still open"] = Session.Hud.Context.BoardOpen });
            Check("cards UI", "it is in the row above the guns now and the reminder is gone", Cells().Count == 1 && !HudSays(UiText.BoardKey), Cells().Count);

            // Without a turn Tab shows what the team has.
            Hold(Key.Tab);
            yield return Seconds(0.35f);
            problems = TextProblems(Session.Hud.Root);
            Check("cards UI", "without a turn Tab shows the cards of the team", Board.Page == BoardPage.Team && problems.Count == 0 && HudSays(UiText.Card(wanted)), problems);
            LetGo();
            yield return Seconds(0.2f);
            yield return EndOfARun();
            yield return Hints();
            yield return CardKeyWhileReloading();
        }

        /// <summary>The first card and two in each of three stages: that many everybody has when the last stage begins.</summary>
        private const int CardsOfARun = 7;

        /// <summary>Fills a hand up to what a whole run brings, everybody with other cards.</summary>
        private void FillHand(int id)
        {
            CardDef[] own = View.Config.Cards.cards.Where(c => !c.team && c.enabled).ToArray();
            for (int i = 0; i < own.Length; i++)
            {
                uint has = View.Cards.Hand(id).Owned;
                if (own.Count(c => (has & 1u << (int)c.id) != 0u) >= CardsOfARun) return;
                Sim.Context.Cards.Give(id, own[(i * 5 + id) % own.Length].id);
            }
        }

        private void Deal(int id, uint owned, CardOffer offer)
        {
            ref HandState hand = ref Sim.Context.Cards.HandOf(id);
            (hand.Owned, hand.Offer, hand.Turns) = (owned, offer, (byte)(offer.Number != 0 ? Math.Max(1, (int)hand.Turns) : 0));
        }

        /// <summary>
        /// With the hands of the last stage: the page of the team shows every card of everybody, the row above the guns stays in its
        /// place, and an offer of only two cards, the last one of a new player, looks and works like any other.
        /// </summary>
        private IEnumerator EndOfARun()
        {
            uint[] before = Enumerable.Range(0, View.SurvivorCount).Select(id => View.Cards.Hand(id).Owned).ToArray();
            uint teamBefore = View.Cards.Team.Owned;
            for (int id = 0; id < View.SurvivorCount; id++) FillHand(id);
            foreach (CardDef card in View.Config.Cards.cards.Where(c => c.team && c.enabled)) Sim.Context.Cards.Give(0, card.id);
            Hold(Key.Tab);
            yield return Seconds(0.35f);
            string[] names = View.Config.Cards.cards.Where(c => !c.team).Select(c => UiText.Card(c.id)).ToArray();
            int shown = Labels(Session.Hud.Root).Count(l => l.ClassListContains("gz-card__short") && names.Contains(l.text));
            int owned = Enumerable.Range(0, View.SurvivorCount).Sum(id => View.Config.Cards.cards.Count(c => !c.team && (View.Cards.Hand(id).Owned & 1u << (int)c.id) != 0u));
            Check("cards UI", "at the end of a run the page of the team shows all seven cards of everybody", Board.Page == BoardPage.Team && shown == owned, new Map { ["on the page"] = shown, ["in the hands"] = owned, ["page"] = Board.Page.ToString() });
            CardId[] ofTheTeam = View.Config.Cards.cards.Where(c => c.team && c.enabled).Select(c => c.id).ToArray();
            string[] unnamed = ofTheTeam.Select(UiText.Card).Where(name => !HudSays(name)).ToArray();
            Check("cards UI", "the page of the team names all " + ofTheTeam.Length + " cards of the team", unnamed.Length == 0, unnamed);
            List<object> problems = TextProblems(Session.Hud.Root);
            Check("cards UI", "seven cards each and " + ofTheTeam.Length + " of the team: every text on the page fits", problems.Count == 0, problems);
            yield return Shot("board-team-of-a-run");
            LetGo();
            yield return Seconds(0.25f);
            Rect screen = Session.Hud.Root.panel.visualTree.worldBound;
            List<CardCell> row = Cells();
            Check("cards UI", (CardsOfARun + ofTheTeam.Length) + " cards stand in the row above the guns, all of them on the screen", row.Count == CardsOfARun + ofTheTeam.Length && row.All(c => c.worldBound.xMin >= screen.xMin && c.worldBound.xMax <= screen.xMax + 0.5f), row.Count);
            yield return Shot("row-of-a-run");

            Deal(0, before[0] & ~(1u << (int)CardId.C13 | 1u << (int)CardId.C15), new CardOffer { A = CardId.C13, B = CardId.C15, Number = 9 });
            yield return Seconds(0.1f);
            yield return Tap(Key.Tab, 0.06f);
            yield return Seconds(0.6f);
            int faces = Session.Hud.Root.Query<CardFace>().ToList().Count(f => Shown(f) && f.resolvedStyle.visibility == Visibility.Visible);
            yield return Shot("board-two-cards");
            yield return Tap(Key.Digit3);
            yield return Seconds(0.2f);
            bool waits = MyHand.Offer.Number == 9;
            yield return Tap(Key.Digit2);
            yield return Seconds(0.3f);
            Check("cards UI", "an offer of two cards shows two; 3 does nothing and 2 takes the second", faces == 2 && waits && (MyHand.Owned & 1u << (int)CardId.C15) != 0u, new Map { ["faces"] = faces, ["3 took nothing"] = waits, ["owned"] = MyHand.Owned });
            yield return Seconds(1f);
            if (Session.Hud.Context.BoardOpen) yield return Tap(Key.Tab, 0.06f);
            for (int id = 0; id < View.SurvivorCount; id++) Deal(id, before[id], id == 0 ? default : View.Cards.Hand(id).Offer);
            typeof(CardSystem).GetField("_team", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(Sim.Context.Cards, new TeamCardState { VoteLeft = -1f, Owned = teamBefore, OpenedCabinets = View.Cards.Team.OpenedCabinets });
            yield return Seconds(0.3f);
        }

        /// <summary>N1 of the interface of milestone 1, repeated for the board: how much of the middle stays free.</summary>
        private void MiddleIsFree(string what)
        {
            Rect window = Session.Hud.Root.panel.visualTree.worldBound;
            float least = float.MaxValue;
            string nearest = null;
            foreach (CardBoard board in Session.Hud.Root.Query<CardBoard>().ToList())
                foreach (VisualElement part in board.Query<VisualElement>().ToList())
                {
                    if (part == board || !Shown(part) || part.worldBound.width < 1f || part.resolvedStyle.backgroundColor.a < 0.05f && !(part is Label label && label.text.Length > 0) && !(part is CardFace)) continue;
                    Rect box = part.worldBound;
                    float x = Mathf.Max(box.xMin - window.center.x, window.center.x - box.xMax, 0f), y = Mathf.Max(box.yMin - window.center.y, window.center.y - box.yMax, 0f);
                    float distance = new Vector2(x, y).magnitude * 1080f / window.height;
                    if (distance >= least) continue;
                    least = distance;
                    nearest = part.GetType().Name + " " + string.Join(".", part.GetClasses());
                }
            _here["free around the middle, " + what] = new Map { ["pixels at 1080 lines"] = least, ["nearest"] = nearest };
            // The place the design gives to the board begins 144 pixels below the middle.
            Check("cards UI", what + ": a circle of 180 pixels across stays free around the middle", least >= 90f && least < 100000f, new Map { ["radius"] = least, ["nearest"] = nearest });
        }

        /// <summary>The hint for a forgotten turn comes at the first rest and not again within a minute.</summary>
        private IEnumerator Hints()
        {
            var stage = new HudStage(View) { Pace = PacingPhase.BuildUp };
            stage.Offer(0, CardId.C01, CardId.C07, CardId.C08);
            Session.Hud.Staged = stage;
            yield return Seconds(0.4f);
            bool before = HudSays(UiText.HintCards);
            stage.Pace = PacingPhase.Rest;
            float shown = -1f;
            yield return Try(() => HudSays(UiText.HintCards), 1f, (ok, s) => shown = ok ? s : -1f);
            yield return Shot("board-hint-at-rest");
            yield return Seconds(6.4f);
            bool gone = !HudSays(UiText.HintCards);
            stage.Pace = PacingPhase.BuildUp;
            yield return Seconds(0.3f);
            stage.Pace = PacingPhase.Rest;
            yield return Seconds(0.6f);
            Check("cards UI", "when a rest begins the hint reminds of an open turn for six seconds, and not again within a minute", !before && shown >= 0f && gone && !HudSays(UiText.HintCards), new Map { ["before"] = before, ["after"] = shown, ["gone"] = gone });
            Session.Hud.Staged = null;
            yield return Seconds(0.2f);
        }

        /// <summary>The price of "Năm Viên Cuối": R before the magazine is empty says why nothing happens.</summary>
        private IEnumerator CardKeyWhileReloading()
        {
            Restore(_me);
            Sim.Context.Cards.Give(0, CardId.C14);
            Sim.Context.Survivors[_me].Primary.Magazine = 9;
            yield return Seconds(0.2f);
            yield return Tap(Key.R);
            float shown = -1f;
            yield return Try(() => HudSays(UiText.OnlyWhenEmpty), 0.4f, (ok, s) => shown = ok ? s : -1f);
            bool stays = !Me.Reloading && Me.Primary.Magazine == 9;
            yield return Shot("reload-refused", 0.05f);
            Sim.Context.Survivors[_me].Primary.Magazine = 0;
            yield return Tap(Key.R);
            yield return Seconds(0.2f);
            Check("cards UI", "with \"Năm Viên Cuối\" R is refused in words until the magazine is empty", stays && shown >= 0f && Me.Reloading, new Map { ["said after"] = shown, ["reloads when empty"] = Me.Reloading });
        }

        // Cabinets --------------------------------------------------------------------------------------------------------

        private IEnumerator CabinetWithTheKey()
        {
            yield return Fresh(9, quietBots: true, noZombies: true);
            // The opening turns are not the subject here.
            for (int id = 0; id < 6; id++) TakeWhatIsOpen(id);
            yield return Seconds(0.3f);
            bool HasMark(Vector3 at) => HudSays(Mathf.RoundToInt(Flat(at, Me.Position)) + " m");
            for (int index = 0; index < View.Level.Cabinets.Count; index++)
            {
                CabinetDef cabinet = View.Level.Cabinets[index];
                GateDef gate = View.Level.Gates[cabinet.GateId];
                string name = "cabinet " + (index + 1);
                // Beyond the gate, where the way in is still shut.
                int mask = NavMesh.AllAreas;
                Vector3 spot = cabinet.Position;
                for (int step = 0; step < 48; step++)
                {
                    Vector3 wanted = cabinet.Position + Quaternion.Euler(0f, step * 7.5f, 0f) * Vector3.forward * 1.2f;
                    wanted.y = 0f;
                    if (!NavMesh.SamplePosition(wanted, out NavMeshHit hit, 0.3f, mask) || Physics.Linecast(hit.position + Vector3.up * 1.5f, cabinet.Position + (hit.position - cabinet.Position).normalized * 0.5f + Vector3.up * 0.2f, GameLayers.WorldMask)) continue;
                    spot = hit.position;
                    break;
                }
                Put(_me, spot);
                yield return FacePoint(cabinet.Position);
                yield return Seconds(0.2f);
                bool locked = HudSays(UiText.CabinetLocked);
                int from = _events.Count;
                yield return Tap(Key.E);
                yield return Seconds(0.2f);
                Check("RT-10", name + ": before the gate is open the prompt says so and E opens nothing", locked && Count(GameplayEventType.CabinetOpened, from) == 0, new Map { ["prompt"] = locked, ["stands at"] = spot, ["distance"] = Flat(spot, cabinet.Position) });
                yield return Shot("cabinet-" + (index + 1) + "-locked");

                OpenAtOnce(cabinet.GateId);
                yield return Seconds(0.4f);
                float shown = -1f;
                yield return Try(() => HudSays(UiText.OpenCabinet), 1f, (ok, s) => shown = ok ? s : -1f);
                yield return Shot("cabinet-" + (index + 1) + "-ready");
                // The mark is seen from the gate.
                Put(_me, NavMesh.SamplePosition(gate.SwitchPosition, out NavMeshHit near, 2f, mask) ? near.position : spot);
                yield return FacePoint(cabinet.Position);
                yield return Seconds(0.3f);
                bool mark = HasMark(cabinet.Position);
                yield return Shot("cabinet-" + (index + 1) + "-from-the-gate");
                Put(_me, spot);
                yield return FacePoint(cabinet.Position);
                yield return Seconds(0.2f);
                from = _events.Count;
                yield return Tap(Key.E);
                float told = -1f;
                yield return Try(() => HudSays(UiText.AlertCabinet), 0.5f, (ok, s) => told = ok ? s : -1f);
                bool all = Enumerable.Range(0, 6).All(id => View.Cards.Hand(id).Turns >= 1) && View.Cards.Team.Offer.Number != 0;
                Check("RT-10", name + ": one press of E opens it for everybody: a turn for each of the six and one for the team; the alert says what to do", shown >= 0f && mark && told >= 0f && all && Count(GameplayEventType.CabinetOpened, from) == 1,
                    new Map { ["prompt"] = shown, ["mark from the gate"] = mark, ["alert"] = told, ["turns"] = string.Join(" ", Enumerable.Range(0, 6).Select(id => View.Cards.Hand(id).Turns)), ["team"] = View.Cards.Team.Offer.Number });
                yield return Shot("cabinet-" + (index + 1) + "-open", 0.9f);
                yield return Tap(Key.E);
                yield return Seconds(0.2f);
                Check("RT-10", name + ": it opens only once, and prompt and mark are gone", Count(GameplayEventType.CabinetOpened, from) == 1 && !HudSays(UiText.OpenCabinet) && !HudSays(UiText.CabinetLocked));

                // Own card first, then the card of the team, all with one hold of Tab.
                // The team has only three cards so far: the second cabinet offers the two that are left.
                CardOffer teamOffer = View.Cards.Team.Offer;
                bool three = teamOffer.C != CardId.None;
                CardId own = MyHand.Offer.A, team = three ? teamOffer.C : teamOffer.B;
                Hold(Key.Tab);
                yield return Seconds(0.3f);
                bool ownFirst = Board.Page == BoardPage.Own;
                yield return Tap(Key.Digit1);
                yield return Seconds(0.75f);
                bool vote = Board.Page == BoardPage.Vote;
                List<object> problems = TextProblems(Session.Hud.Root);
                yield return Shot("cabinet-" + (index + 1) + "-vote");
                yield return Tap(three ? Key.Digit3 : Key.Digit2);
                float taken = -1f;
                yield return Try(() => (View.Cards.Team.Owned & 1u << (int)team) != 0u, 0.5f, (ok, s) => taken = ok ? s : -1f);
                yield return Seconds(0.2f);
                Check("RT-05", name + ": first the player's own card, then the one of the team, which a single player takes at once", ownFirst && vote && taken >= 0f && (MyHand.Owned & 1u << (int)own) != 0u && HudSays(UiText.NoticeTeamCard(team)) && problems.Count == 0,
                    new Map { ["own"] = own, ["team"] = team, ["own page first"] = ownFirst, ["then the vote"] = vote, ["taken after"] = taken, ["texts"] = problems });
                LetGo();
                yield return Seconds(0.3f);
                for (int id = 0; id < 6; id++) TakeWhatIsOpen(id);
            }
        }

        /// <summary>A brain that takes no cards leaves its turns open; this takes them for it.</summary>
        private void TakeWhatIsOpen(int id)
        {
            for (int i = 0; i < 4 && View.Cards.Hand(id).Offer.Number != 0; i++)
            {
                byte number = View.Cards.Hand(id).Offer.Number;
                Runner.SetBrain(id, new ScriptBrain((in BrainContext ctx) => new SurvivorCommand { Yaw = ctx.View.Survivor(ctx.SelfId).Yaw, Card = CardAction.Take1, CardOffer = number }, id == 0));
                Runner.StepTicks(1);
                Runner.SetBrain(id, new ScriptBrain(human: id == 0));
                Runner.StepTicks(1);
            }
            if (id == 0) GiveBack();
        }

        /// <summary>The player's own brain, which the session made for the keyboard.</summary>
        private void GiveBack() =>
            Runner.SetBrain(_me, (ISurvivorBrain)typeof(MatchSession).GetField("_brain", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(Session));

        private void OpenAtOnce(int gate)
        {
            ref GateState state = ref Sim.Context.Gates[gate];
            state.Mode = GateMode.Open;
            state.Progress = 1f;
            Sim.Context.GateWorld.Apply(state);
        }

        // Without the roguelite rules -------------------------------------------------------------------------------------

        /// <summary>One switch gives the plain match back (RT-01): this looks at the interface and the level, "bots" compares whole matches.</summary>
        private IEnumerator PlainMatch()
        {
            yield return AtMenu();
            Override(Shell.Config, "Roguelite.enabled=0");
            MatchSession old = Session;
            yield return Press(Key.Enter);
            bool cards = AtTheStartingCards;
            Check("RT-01", "switched off: \"Chơi\" loads the match without asking for a card", !cards && (Shell.IsLoading || Session != old), Shell.Menu.Top?.GetType().Name);
            if (cards) yield return TakeFirstCard();
            yield return NewSession(old);
            Override(View.Config, "Roguelite.enabled=0");
            yield return Adopt(5, quietBots: true, noZombies: false);
            LevelDefinition level = FindAnyObjectByType<LevelDefinition>();
            int obstacles = level.ObstacleGroups.Count(group => group.activeInHierarchy), lockers = FindObjectsByType<CabinetView>().Length;
            int boxes = Enumerable.Range(0, View.PickupCount).Count(i => View.Pickup(i).Available && View.Pickup(i).Kind == PickupKind.AmmoBox), kits = Enumerable.Range(0, View.PickupCount).Count(i => View.Pickup(i).Available && View.Pickup(i).Kind == PickupKind.Medkit);
            Check("RT-01", "switched off: no obstacles, no lockers, no living mannequins, 6 medkits and 10 boxes", obstacles == 0 && lockers == 0 && Sim.Context.Layout.LiveMannequins.Length == 0 && boxes == 10 && kits == 6,
                new Map { ["obstacles"] = obstacles, ["lockers"] = lockers, ["boxes"] = boxes, ["medkits"] = kits });
            yield return Tap(Key.Tab, 0.06f);
            yield return Seconds(0.3f);
            Check("RT-01", "switched off: Tab shows nothing, nothing reminds of cards, nobody has any", !Session.Hud.Context.BoardOpen && !HudSays(UiText.ChooseCard) && !HudSays(UiText.BoardKey) && Cells().Count == 0 &&
                Enumerable.Range(0, 6).All(id => MyHandOf(id).Owned == 0u && MyHandOf(id).Turns == 0));
            yield return Shot("plain-start");
            WakeBots();
            Runner.SetBrain(_me, null);
            yield return Advance(1500f, stepsPerFrame: 180);
            Check("RT-01", "switched off: a whole match without special zombies, cards and cabinets", View.Match.Phase == MatchPhase.Ended && _events.All(e => e.Type < GameplayEventType.CabinetOpened || e.Type == GameplayEventType.WhistleBlown),
                new Map { ["result"] = View.Match.Result, ["seconds"] = View.Match.Elapsed, ["others"] = _events.Where(e => e.Type >= GameplayEventType.CabinetOpened).Select(e => e.Type).Distinct().ToList() });
            Override(View.Config, "");
            Override(Shell.Config, "");
        }

        private HandState MyHandOf(int id) => View.Cards.Hand(id);
    }
}
#endif
