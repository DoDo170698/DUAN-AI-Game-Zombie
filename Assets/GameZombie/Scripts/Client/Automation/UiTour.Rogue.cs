using System.Collections;
using GameZombie.Sim;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GameZombie.Client
{
    /// <summary>The cards and the special zombies on the tour.</summary>
    public sealed partial class UiTour
    {
        /// <summary>Longer than the opening screen ignores a click that came too early.</summary>
        private const float OpeningPause = 0.3f, HintSeconds = 6f;

        private CardId _openingCard;

        /// <summary>"Play" and then the first of the three cards.</summary>
        private IEnumerator Play()
        {
            yield return Press(Key.Enter);
            Check(_shell.Menu.Top is JobScreen, "play asks for the job first");
            yield return Seconds(OpeningPause);
            yield return Press(Key.Enter);
        }

        /// <summary>Looks at the jobs, goes back, comes again and takes the second card once it is open.</summary>
        private IEnumerator Opening()
        {
            Check(_shell.Menu.Top is JobScreen, "play asks for the job first");
            yield return Shot("R-01-jobs");
            yield return Press(Key.LeftArrow);
            // All six: names and cards of any length have to fit the same places.
            for (int id = 1; id < JobCards.Count; id++)
            {
                yield return Press(Key.DownArrow);
                yield return Shot("R-01-jobs-" + JobCards.Of(id).ToString().ToLowerInvariant());
            }
            for (int id = 1; id < JobCards.Count; id++) yield return Press(Key.UpArrow);
            yield return Press(Key.Escape);
            Check(_shell.Menu.Top is MainMenuScreen, "Esc goes from the jobs back to the menu");
            yield return Press(Key.Enter);
            yield return Seconds(OpeningPause);
            yield return Tap(Key.Digit2);
            Check(_shell.Menu.Top is JobScreen, "the second card needs a run that was won");
            yield return Shot("R-01-jobs-locked");
            _shell.Profile.Edit(p => p.jobWins[MatchSession.PlayerId] = 1);
            yield return Press(Key.Escape);
            yield return Press(Key.Enter);
            yield return Seconds(OpeningPause);
            yield return Shot("R-01-jobs-open");
            _openingCard = JobCards.Card(_shell.Config, MatchSession.PlayerId, true);
            yield return Tap(Key.Digit2);
        }

        /// <summary>In the running match: the keys of the cards leave the guns alone, and belong to them again afterwards.</summary>
        private IEnumerator BoardKeys()
        {
            WeaponSlot Gun() => Session.Runner.View.Survivor(MatchSession.PlayerId).Active;
            HudContext hud = Session.Hud.Context;
            yield return Hold(0.3f, Key.Tab);
            Check(hud.BoardOpen, "holding Tab opens the cards");
            yield return Hold(0.2f, Key.Tab, Key.Digit2);
            yield return Hold(0.2f, Key.Tab);
            Check(Gun() == WeaponSlot.Primary, "2 does not switch guns while the cards are open");
            yield return Shot("R-03-team-page-in-play");
            yield return Hold(0.2f);
            Check(!hud.BoardOpen, "letting go of Tab closes the cards");
            yield return Tap(Key.Digit2);
            yield return Seconds(0.2f);
            Check(Gun() == WeaponSlot.Pistol, "2 switches guns again");
            yield return Tap(Key.Digit1);
            yield return Seconds(0.2f);
            Check(Gun() == WeaponSlot.Primary, "1 switches back");
            yield return Tap(Key.Tab);
            Check(hud.BoardOpen, "a short press leaves the cards open");
            yield return Press(Key.Escape);
            Check(!hud.BoardOpen && _shell.Menu.Count == 0, "Esc closes the cards and nothing else");
        }

        private IEnumerator StageCards(MatchSession session)
        {
            IMatchView real = session.Runner.View;
            CombatHud hud = session.Hud;

            var s = new HudStage(real);
            s.Offer(0, CardId.C01, CardId.C14, CardId.C07, turns: 2);
            s.OfferTeam(CardId.D1, CardId.D2, CardId.D5);
            yield return Pose(hud, s, "R-05-reminder");
            yield return Hold(0.4f, Key.Tab);
            Check(hud.Board.Page == BoardPage.Own, "the player's own cards come first");
            yield return Shot("R-02-own");
            yield return Hold(0.1f, Key.Tab, Key.Digit2);
            yield return Hold(0.1f, Key.Tab);
            Check(hud.Board.Request == CardAction.Take2, "2 asks for the second card");
            yield return Shot("R-02-own-waiting");
            s.Give(0, CardId.C14);
            s.Offer(0, CardId.C08, CardId.C12, CardId.C13, number: 2);
            s.Hands[0].RerollsLeft = 0;
            yield return Seconds(0.05f);
            yield return Shot("R-02-own-taken", wait: false);
            yield return Seconds(CardBoardLogic.TakenSeconds);
            yield return Shot("R-02-own-second-turn");
            yield return TurnWheelDown();
            Check(hud.Board.Page == BoardPage.Vote, "the wheel turns to the cards of the team");
            yield return Hold(0.2f);

            s = new HudStage(real);
            s.Survivors[1].IsHuman = s.Survivors[2].IsHuman = true;
            s.OfferTeam(CardId.D1, CardId.D2, CardId.D5);
            hud.Staged = s;
            yield return Hold(0.4f, Key.Tab);
            yield return Shot("R-02-vote");
            s.Vote(0, 2);
            s.Vote(1, 0);
            s.Vote(2, 0);
            s.TeamCards.VoteLeft = 14.2f;
            yield return Shot("R-02-vote-running");
            yield return Hold(0.2f);

            s = new HudStage(real);
            s.Give(0, CardId.C01, CardId.C08, CardId.D1, CardId.D5);
            s.Give(1, CardId.C14);
            s.Give(2, CardId.C07, CardId.C12);
            s.Give(3, CardId.C13, CardId.C15, CardId.C08, CardId.C07);
            s.Offer(4, CardId.C12, CardId.C13, CardId.C15);
            hud.Staged = s;
            yield return Hold(0.4f, Key.Tab);
            yield return Shot("R-03-team-page");
            yield return Hold(0.2f);

            foreach ((string name, float lure, float cooldown, float block) in new[] { ("ready", 0f, 0f, 0f), ("luring", 2.5f, 18.5f, 0f), ("cooling", 0f, 13.2f, 4.1f) })
            {
                s = new HudStage(real);
                s.Give(0, CardId.C01, CardId.C07, CardId.C14, CardId.D1, CardId.D5);
                s.Survivors[0].Primary = new WeaponState { Id = WeaponId.Rifle, Magazine = 2, Reserve = 180 };
                s.Hands[0].LureLeft = lure;
                s.Hands[0].LureCooldownLeft = cooldown;
                s.Hands[0].BlockCooldownLeft = block;
                yield return Pose(hud, s, "R-05-five-cards-" + name);
            }
            s = new HudStage(real);
            s.Give(0, CardId.C01, CardId.C07, CardId.C08, CardId.C12, CardId.C14, CardId.D1, CardId.D2);
            s.Offer(0, CardId.C13, CardId.C15, CardId.None);
            hud.ShowLine(LineQuality.Weak, -1);
            yield return Pose(hud, s, "R-05-seven-cards-and-weak-line");
            hud.ShowLine(LineQuality.Good, -1);

            // The price of "the last five rounds": no reload before the magazine is empty.
            s = new HudStage(real);
            s.Give(0, CardId.C14);
            s.Survivors[0].Primary = new WeaponState { Id = WeaponId.Rifle, Magazine = 3, Reserve = 180 };
            hud.Staged = s;
            yield return Seconds(0.1f);
            hud.OnGameplayEvent(new GameplayEvent { Type = GameplayEventType.CommandRejected, Param = (byte)RejectReason.WrongState });
            yield return Pose(hud, s, "R-06-reload-refused");

            hud.OnGameplayEvent(new GameplayEvent { Type = GameplayEventType.CabinetOpened, ActorId = 2 });
            hud.OnGameplayEvent(new GameplayEvent { Type = GameplayEventType.TeamCardTaken, ActorId = -1, Param = (byte)CardId.D5 });
            hud.OnGameplayEvent(new GameplayEvent { Type = GameplayEventType.CardTaken, ActorId = 3, Param = (byte)CardId.C08 });
            hud.OnGameplayEvent(new GameplayEvent { Type = GameplayEventType.HitBlocked, ActorId = 0 });
            yield return Pose(hud, new HudStage(real), "R-06-notices");

            if (real.Level.Cabinets.Count == 0) yield break;
            s = new HudStage(real);
            Vector3 cabinet = real.Level.Cabinets[0].Position;
            s.Place(0, new Vector3(cabinet.x, real.Survivor(0).Position.y, cabinet.z - 1.2f));
            s.Survivors[0].Yaw = s.Survivors[0].Pitch = 0f;
            yield return Pose(hud, s, "R-06-cabinet-locked");
            s.OpenGates();
            yield return Pose(hud, s, "R-06-cabinet-open");
        }

        private IEnumerator StageSpecials(MatchSession session)
        {
            IMatchView real = session.Runner.View;
            CombatHud hud = session.Hud;
            Transform eyes = session.Eyes.transform;
            Vector3 place = real.Survivor(0).Position + Vector3.ProjectOnPlane(eyes.forward, Vector3.up).normalized * 7f;
            GameplayEvent About(GameplayEventType type, SpecialKind kind) =>
                new GameplayEvent { Type = type, ActorId = 0, Param = (byte)kind, Position = place + Vector3.up * 1.7f };
            HudStage With(SpecialKind kind, SpecialPhase phase = SpecialPhase.Active, int watchers = 0, float phaseLeft = 0f)
            {
                var stage = new HudStage(real);
                stage.AddSpecial(kind, place, phase, watchers, phaseLeft);
                return stage;
            }

            // Every kind is explained once, for some seconds; the next one waits for its turn.
            foreach (SpecialKind kind in new[] { SpecialKind.Helmet, SpecialKind.Speaker, SpecialKind.Mannequin })
            {
                hud.Staged = With(kind, watchers: 1);
                yield return Seconds(0.8f);
                yield return Shot("R-08-first-" + kind);
                if (kind != SpecialKind.Mannequin)
                {
                    hud.OnGameplayEvent(About(GameplayEventType.SpecialPartHit, kind));
                    yield return Shot("R-08-hit-" + kind, wait: false);
                    yield return Seconds(1f);
                    hud.OnGameplayEvent(About(GameplayEventType.SpecialPartBroken, kind));
                    yield return Seconds(0.1f);
                    yield return Shot("R-08-broken-" + kind);
                }
                yield return Seconds(HintSeconds);
            }
            foreach ((string name, int watchers) in new[] { ("only-me", 0b000001), ("me-too", 0b000101), ("someone", 0b000100), ("several", 0b011100), ("nobody", 0) })
                yield return Pose(hud, With(SpecialKind.Mannequin, watchers: watchers), "R-07-eye-" + name);
            yield return Pose(hud, With(SpecialKind.Mannequin, SpecialPhase.Cracked, 0, 1.9f), "R-07-eye-cracked");
            GameplayEvent killed = About(GameplayEventType.SpecialKilled, SpecialKind.Mannequin);
            killed.ActorId = 2;
            hud.OnGameplayEvent(killed);
            yield return Pose(hud, new HudStage(real), "R-08-killed-by-a-teammate");
        }
    }
}
