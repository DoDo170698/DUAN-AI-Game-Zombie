using System;
using System.Collections;
using System.Linq;
using GameZombie.Client;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace GameZombie.Tests
{
    /// <summary>What the characters say, with the real level and the real lines (roguelite-run/06-loi-thoai.md).</summary>
    public partial class InterfaceFlowTests
    {
        private BarkVoices Speech
        {
            get
            {
                Assert.IsNotNull(_session.Hud.Speech, "There are no lines. GameZombie > Build Voice Bank reads them.");
                return _session.Hud.Speech;
            }
        }

        /// <summary>The line after the name of its speaker, or as much of it as this window has room for in one row.</summary>
        private bool IsWritten(Subtitle line)
        {
            string name = UiText.Subtitle(line.Speaker, "");
            return _session.Hud.Root.Q<SubtitlePanel>().Query<Label>().ToList()
                .Any(l => Visible(l) && l.text.Length > name.Length && l.text.StartsWith(name) && line.Text.StartsWith(l.text.Substring(name.Length)));
        }

        private void Fell(int id)
        {
            for (int i = 0; i < 80 && Runner.View.Survivor(id).Life == LifeState.Healthy; i++)
                Runner.Simulation.Damage.DamageSurvivor(id, new DamageInfo { Source = DamageSource.Debug, SourceId = -1, Amount = 100 });
            Assert.AreEqual(LifeState.Downed, Runner.View.Survivor(id).Life);
        }

        private static IEnumerator Until(Func<bool> done, float seconds)
        {
            for (float end = Time.realtimeSinceStartup + seconds; !done() && Time.realtimeSinceStartup < end;) yield return null;
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator SpeechIsWrittenAndCanBeSwitchedOff()
        {
            yield return Load();
            Shell.Settings.Reset();
            Runner.SetBrain(0, new HeldBrain());
            Fell(3);
            yield return Until(() => Speech.Team.IsUp, 5f);
            Subtitle line = Speech.Team;
            Assert.IsTrue(line.IsUp, "Nobody has seen him fall.");
            Assert.AreNotEqual(Speaker.S4, line.Speaker);
            yield return null;
            Assert.IsTrue(IsWritten(line), line.Text);
            Shell.Settings.Edit(s => s.subtitles = false);
            yield return new WaitForSecondsRealtime(0.4f);
            Assert.IsFalse(IsWritten(line), "Switched off in the middle of a line.");

            // All machines of a room choose the same lines, whatever their players want to hear.
            Shell.Settings.Edit(s =>
            {
                s.subtitles = true;
                s.teamTalk = TeamTalk.Off;
            });
            uint before = Speech.Team.Serial;
            Fell(4);
            yield return Until(() => Speech.Team.Serial != before, 12f);
            Assert.AreNotEqual(before, Speech.Team.Serial);
            Assert.IsFalse(Speech.Team.IsUp);
            Shell.Settings.Reset();
        }

        /// <summary>In a room a character makes way for the person who plays him, and nobody else for anybody.</summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator ACharacterIsSilentWhileHisPlayerSpeaks()
        {
            yield return Load();
            Shell.Settings.Reset();
            Runner.SetBrain(0, new HeldBrain());
            Fell(3);
            yield return Until(() => Speech.Team.IsUp, 5f);
            Subtitle line = Speech.Team;
            Assert.IsTrue(line.IsUp, "Nobody has seen him fall.");
            Speech.Persons = 0x3F & ~(1 << (int)line.Speaker);
            yield return null;
            yield return null;
            Assert.IsTrue(Speech.Team.Serial != line.Serial || Speech.Team.IsUp, "The others speak, and he goes on.");
            Speech.Persons = 0x3F;
            yield return new WaitForSecondsRealtime(0.4f);
            Assert.IsFalse(Speech.Team.IsUp, "Cut off in the middle.");
            uint before = Speech.Team.Serial;
            Fell(4);
            yield return Until(() => Speech.Team.Serial != before, 12f);
            Assert.AreNotEqual(before, Speech.Team.Serial, "The line is chosen all the same, as on every machine.");
            Assert.IsFalse(Speech.Team.IsUp);
            Shell.Settings.Reset();
        }

        /// <summary>The longest line of everybody next to his face, for the eye.</summary>
        [UnityTest]
        public IEnumerator SpeechStandsBesideItsFace([Values(false, true)] bool english)
        {
            _english = english;
            yield return Load();
            VoiceBank bank = Shell.Lines;
            Runner.Paused = true;
            for (var who = Speaker.S1; who <= Speaker.Showman; who++)
            {
                VoiceBank.Line longest = Enumerable.Range(0, bank.Count).Select(i => bank[i]).Where(l => l.Speaker == who).OrderByDescending(l => l.Words.Length).First();
                var line = new Subtitle { Serial = (uint)who + 1, Speaker = who, Text = longest.Words, IsUp = true };
                _session.Hud.Staged = Runner.View;
                _session.Hud.StagedSpeech = who <= Speaker.S6 ? (line, default(Subtitle)) : (default(Subtitle), line);
                yield return Picture(Shell, "speech-" + who);
                Assert.IsTrue(IsWritten(line), longest.Words);
            }
            _session.Hud.StagedSpeech = null;
            _session.Hud.Staged = null;
            Runner.Paused = false;
        }

        /// <summary>Two people at once, with the longest lines there are: one row each, and nothing else is covered.</summary>
        [UnityTest]
        public IEnumerator SpeechOfTwoTakesTwoRowsAndCoversNothing([Values(false, true)] bool compact, [Values(false, true)] bool english)
        {
            _english = english;
            yield return Load();
            Runner.Paused = true;
            CombatHud hud = _session.Hud;
            VoiceBank bank = Shell.Lines;
            Assert.IsTrue(!english || Enumerable.Range(0, bank.Count).All(i => bank[i].English.Length > 0), "Lines without English. GameZombie > Build Voice Bank reads them.");
            string size = compact ? "-720p" : "";
            HudStage stage = AtTheCircles();
            stage.AddBoss(stage.Level.Circles[0].Center, louder: 0);
            stage.Offer(0, CardId.C14, CardId.C08, CardId.C12, turns: 2);
            hud.Staged = stage;
            var subtitles = hud.Root.Q<SubtitlePanel>();
            Label[] rows = subtitles.Query<Label>().ToList().ToArray();
            Assert.AreEqual(2, rows.Length);
            VoiceBank.Line[] team = Longest(who => who <= Speaker.S6), others = Longest(who => who > Speaker.S6);
            uint serial = 0;

            VoiceBank.Line[] Longest(Predicate<Speaker> whose) =>
                Enumerable.Range(0, bank.Count).Select(i => bank[i]).Where(l => whose(l.Speaker)).OrderByDescending(l => l.Words.Length).Take(30).ToArray();

            // The window of a test run has a size of its own, so the small print is switched by hand, and back every half second.
            IEnumerator Say(int number, float share)
            {
                do
                {
                    yield return Compact(hud.Root, compact);
                    VoiceBank.Line one = team[number], other = others[number];
                    hud.StagedSpeech = (new Subtitle { Serial = ++serial, Speaker = one.Speaker, Text = one.Words, Share = share, IsUp = true },
                        new Subtitle { Serial = ++serial, Speaker = other.Speaker, Text = other.Words, Share = share, IsUp = true });
                    yield return null;
                    yield return null;
                } while (hud.Root.ClassListContains("gz-compact") != compact);
                foreach (Label row in rows)
                {
                    float line = row.MeasureTextSize("Đ", 0f, VisualElement.MeasureMode.Undefined, 0f, VisualElement.MeasureMode.Undefined).y;
                    Assert.IsTrue(Visible(row) && row.text.Length > 0);
                    Assert.Less(row.contentRect.height, 1.5f * line, "More than one row: " + row.text);
                }
            }

            Rect Box()
            {
                Rect[] boxes = rows.Select(row => row.parent.worldBound).ToArray();
                return Rect.MinMaxRect(boxes.Min(b => b.xMin), boxes.Min(b => b.yMin), boxes.Max(b => b.xMax), boxes.Max(b => b.yMax));
            }

            for (int i = 0; i < team.Length; i++)
            {
                yield return Say(i, 0f);
                yield return Say(i, 1f);
            }
            float unit = hud.Root.worldBound.height / 1080f;
            var hints = hud.Root.Q<HintPanel>();
            Rect box = Box(), boss = hud.Root.Q<BossPanel>().Q(className: "gz-panel").worldBound;
            Assert.IsTrue(Visible(hud.Root.Q<BossPanel>()));
            Assert.GreaterOrEqual(box.yMin, subtitles.parent.worldBound.yMin + (hints.style.top.value.value + hints[0].style.height.value.value) * unit, "The hints end above them.");
            Assert.GreaterOrEqual(box.xMin, hud.Root.Q<HealthPanel>().worldBound.xMax);
            Assert.LessOrEqual(box.xMax, hud.Root.Q<AmmoPanel>().worldBound.xMin);
            yield return Picture(Shell, "speech-of-two" + size);

            // Over the cards they stand at the top, between the alert and the aim.
            hud.Board.Update(new PlayerInput { BoardHeld = true, BoardPressed = true }, stage, 0, true, 0.01f);
            hud.Board.Update(new PlayerInput(), stage, 0, true, 0.01f);
            hud.OnGameplayEvent(new GameplayEvent { Type = GameplayEventType.BossArrived, ActorId = -1, Position = stage.Level.BossSpawn });
            yield return Say(0, 0f);
            Assert.IsTrue(hud.Board.IsOpen);
            box = Box();
            Assert.GreaterOrEqual(box.yMin, boss.yMax, "They cover the boss.");
            Assert.GreaterOrEqual(box.yMin, Line(UiText.AlertBossHere).parent.worldBound.yMax, "They cover the alert.");
            Assert.LessOrEqual(box.yMax, hud.Root.worldBound.center.y - FreeAroundTheAim * unit, "The circle around the aim stays free.");
            Assert.LessOrEqual(box.yMax, hud.Root.Q<CardBoard>().worldBound.yMin, "They cover the cards.");
            yield return Picture(Shell, "speech-over-cards" + size);
            hud.StagedSpeech = null;
        }

        /// <summary>The numbers of the script: 6 to 10 lines a minute in peace, 12 to 16 in a crowd, more against the boss.</summary>
        [UnityTest, Timeout(900000)]
        public IEnumerator SpeechIsDenserInACrowd()
        {
            yield return Load();
            Runner.SetBrain(0, null);
            float calm = 0f, crowd = 0f, elapsed = Runner.View.Match.Elapsed;
            int calmLines = 0, crowdLines = 0;
            uint last = Speech.Team.Serial;
            while (calm + crowd < 600f && Runner.View.Match.Phase != MatchPhase.Ended && Runner.View.Match.Phase != MatchPhase.SafeRoom)
            {
                bool busy = Runner.View.Pacing == PacingPhase.Peak || Runner.View.Pacing == PacingPhase.Holdout;
                Runner.StepTicks(12);
                yield return null;
                float passed = Runner.View.Match.Elapsed - elapsed;
                elapsed = Runner.View.Match.Elapsed;
                int said = Speech.Team.Serial != last ? 1 : 0;
                last = Speech.Team.Serial;
                if (busy) (crowd, crowdLines) = (crowd + passed, crowdLines + said);
                else (calm, calmLines) = (calm + passed, calmLines + said);
            }
            Debug.Log("Speech: " + calmLines + " lines in " + calm.ToString("0") + " s of peace, " + crowdLines + " in " + crowd.ToString("0") + " s in a crowd.");
            Assert.Greater(calm, 60f, "The match was too short to say anything.");
            Assert.That(calmLines / calm * 60f, Is.InRange(2f, 13f));
            if (crowd > 60f) Assert.That(crowdLines / crowd * 60f, Is.InRange(7f, 26f));
        }
    }
}
