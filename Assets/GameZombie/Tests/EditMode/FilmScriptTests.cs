using System;
using System.IO;
using System.Linq;
using GameZombie.Client;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;

namespace GameZombie.Tests
{
    /// <summary>The camera of -gz-camera: its files, its ways and which shot is on when.</summary>
    public sealed class FilmScriptTests
    {
        private static FilmScript Script(string shots) => FilmScript.Parse("{\"shots\":[" + shots.Replace('\'', '"') + "]}");
        private static string Shot(string name, float seconds, string more = "") =>
            FormattableString.Invariant($"{{'name':'{name}','keys':[{{'t':0,'pos':[0,1,0],'look':[0,1,9]}},{{'t':{seconds}}}]{more}}}");
        private static GameplayEvent Event(GameplayEventType type, int target = -1, SpecialKind kind = SpecialKind.None) => new GameplayEvent { Type = type, ActorId = -1, TargetId = target, Param = (byte)kind };

        [Test]
        public void TheWayLeadsThroughEveryKeyWithoutAJolt()
        {
            float[] times = { 0f, 1f, 4f, 6f };
            Vector3[] points = { new Vector3(0f, 1f, 0f), new Vector3(2f, 1f, 1f), new Vector3(3f, 2f, 9f), new Vector3(3f, 2f, 12f) };
            for (int i = 0; i < times.Length; i++) Assert.Less(Vector3.Distance(points[i], FilmPath.At(times, points, false, 0f, times[i])), 0.0001f, "key " + i);
            const float dt = 1f / 60f;
            Vector3 speed = (FilmPath.At(times, points, false, 0f, dt) - points[0]) / dt;
            for (float t = dt; t < 6f - dt; t += dt)
            {
                Vector3 next = (FilmPath.At(times, points, false, 0f, t + dt) - FilmPath.At(times, points, false, 0f, t)) / dt;
                Assert.Less((next - speed).magnitude, 0.2f, "the speed jumps at " + t);
                speed = next;
            }
        }

        [Test]
        public void ItIsOnTheMoveAtTheCutOrBeginsAtRest()
        {
            float[] times = { 0f, 2f };
            Vector3[] points = { Vector3.zero, new Vector3(4f, 0f, 0f) };
            float First(bool ease) => FilmPath.At(times, points, ease, 0f, 0.1f).x / 0.1f;
            Assert.AreEqual(2f, First(false), 0.001f);
            Assert.Less(First(true), 0.4f);
            // Behind the last key it glides to rest instead of stopping dead.
            Assert.AreEqual(4f + 2f * 0.8f, FilmPath.At(times, points, false, 0.8f, 30f).x, 0.001f);
            Assert.AreEqual(4f + 2f / 60f, FilmPath.At(times, points, false, 0.8f, 2f + 1f / 60f).x, 0.001f);
            Assert.AreEqual(4f, FilmPath.At(times, points, true, 0.8f, 30f).x, 0.001f);
        }

        [Test]
        public void WhatAKeyLeavesOutStaysAsBefore()
        {
            FilmShot shot = Script("{'keys':[{'t':0,'pos':[1,2,3],'look':[0,1,0],'fov':30},{'t':2,'pos':[1,2,5]},{'t':4,'aside':[0.4,0],'roll':3}]}").shots[0];
            Assert.AreEqual("shot0", shot.name);
            Assert.AreEqual(new Vector3(1f, 2f, 5f), shot.Place(4f));
            Assert.AreEqual(new Vector3(0f, 1f, 0f), shot.Point(3f));
            Assert.AreEqual(30f, shot.Lens(4f).x, 0.001f);
            Assert.AreEqual(0.4f, shot.Aside(4f).x, 0.001f);
            Assert.AreEqual(4f, shot.Length);
            Assert.AreEqual(1f, shot.Speed);
        }

        [Test]
        public void AShotHasItsOwnLightsOrThoseOfTheFilm()
        {
            const string key = "'keys':[{'t':0,'pos':[0,1,0],'look':[0,1,9]}]";
            FilmScript script = FilmScript.Parse(("{'lights':[{'camera':true,'pos':[-0.5,0.6,0],'strength':0.2}],'shots':[{" + key + "},{" + key +
                                                  ",'lights':[{'pos':[1,3,-2],'look':[0,1,0],'strength':1,'angle':35,'colour':'FF8000','shadow':true}]}]}").Replace('\'', '"'));
            FilmLight usual = script.shots[0].lights[0], own = script.shots[1].lights[0];
            Assert.AreSame(script.lights[0], usual);
            Assert.IsTrue(usual.camera);
            Assert.IsNull(usual.Point, "it shines where the camera looks");
            Assert.AreEqual(60f, usual.Angle);
            Assert.AreEqual((new Vector3(1f, 3f, -2f), new Vector3(0f, 1f, 0f), 35f, true), (own.Place, own.Point.Value, own.Angle, own.shadow));
            Assert.AreEqual(1f, own.Tint.r, 0.001f);
            Assert.AreEqual(128f / 255f, own.Tint.g, 0.001f);
            Assert.AreEqual(0f, own.Tint.b, 0.001f);
            Assert.AreEqual(0, Script("{" + key + "}").shots[0].lights.Length);
            foreach (string wrong in new[] { "{'strength':1}", "{'pos':[0,1]}", "{'pos':[0,1,2],'colour':'red'}", "{'pos':[0,1,2],'colour':'FFFFFFFF'}" })
                Assert.Throws<FormatException>(() => Script("{" + key + ",'lights':[" + wrong + "]}"), wrong);
        }

        [Test]
        public void ACueHearsOnlyWhatItWaitsFor()
        {
            FilmCue second = FilmCue.Parse("SpecialSpawned:Speaker#2+1.5");
            Assert.IsFalse(second.Hears(Event(GameplayEventType.SpecialSpawned, 4, SpecialKind.Speaker), 3f), "the first one");
            Assert.IsFalse(second.Hears(Event(GameplayEventType.SpecialSpawned, 5, SpecialKind.Helmet), 4f), "another kind");
            Assert.IsFalse(second.Hears(Event(GameplayEventType.SpecialKilled, 4, SpecialKind.Speaker), 5f), "another event");
            Assert.IsTrue(second.Hears(Event(GameplayEventType.SpecialSpawned, 9, SpecialKind.Speaker), 6f));
            Assert.AreEqual(7.5f, second.Due);

            FilmCue gate = FilmCue.Parse("GateOpened:1");
            Assert.IsFalse(gate.Hears(Event(GameplayEventType.GateOpened, 0), 1f));
            Assert.IsTrue(gate.Hears(Event(GameplayEventType.GateOpened, 1), 2f));

            Assert.AreEqual(12.5f, FilmCue.Parse("12.5").Due);
            FilmCue near = FilmCue.Parse("player:2<7.5");
            Assert.AreEqual((FilmSubject.Player, 2, 7.5f), (near.Who.Subject, near.Who.Id, near.Near));
            foreach (string wrong in new[] { "BossCame", "SpecialSpawned:Giant", "team<", "-3", "GateOpened+", "nobody<4" })
                Assert.Throws<FormatException>(() => FilmCue.Parse(wrong), wrong);
        }

        [Test]
        public void AHandPressesOnceAndItsMouseGoesAllTheWay()
        {
            FilmScript script = FilmScript.Parse("{'hands':[{'at':'2','hold':1.5,'keys':['Q'],'mouse':[130,-40]},{'at':'CardTurnGranted+1','hold':0.5,'keys':['Tab','Digit2']}]}".Replace('\'', '"'));
            Assert.IsFalse(script.Flies, "the player's own eyes film");
            FilmHand wheel = script.hands[0], card = script.hands[1];
            const float dt = 1f / 60f;
            Vector2 way = Vector2.zero;
            int down = 0;
            for (int i = 0; i < 60 * 6; i++)
            {
                if (!wheel.IsDown(i * dt)) continue;
                down++;
                if (i * dt < 2f + FilmHand.MouseAfter - dt) Assert.AreEqual(Vector2.zero, wheel.Move(i * dt, dt), "the wheel opens first");
                way += wheel.Move(i * dt, dt);
            }
            Assert.AreEqual(90, down, 1);
            Assert.Less((way - new Vector2(130f, -40f)).magnitude, 0.1f);

            Assert.IsFalse(card.IsDown(50f));
            script.OnEvent(Event(GameplayEventType.CardTurnGranted), 10f);
            Assert.IsFalse(card.IsDown(10.9f));
            Assert.IsTrue(card.IsDown(11.1f));
            script.OnEvent(Event(GameplayEventType.CardTurnGranted), 11.2f);
            Assert.IsFalse(card.IsDown(12.3f), "once is enough");
            Assert.AreEqual((true, false), (wheel.Points, card.Points));
            Assert.AreEqual("Tab+Digit2", card.ToString());
            foreach (string wrong in new[] { "{'at':'2','keys':['Q']}", "{'at':'2','hold':1}", "{'hold':1,'keys':['Q']}", "{'at':'2','hold':1,'keys':['Nose']}", "{'at':'team<4','hold':1,'keys':['Q']}" })
                Assert.Throws<FormatException>(() => FilmScript.Parse(("{'hands':[" + wrong + "]}").Replace('\'', '"')), wrong);
        }

        [Test]
        public void NoShotIsCutOffBeforeItsEndUnlessTheNextIsUrgent()
        {
            FilmScript script = Script(Shot("first", 5f) + "," + Shot("gate", 3f, ",'at':'GateOpened'") + "," + Shot("wave", 2f, ",'at':'BossWave','now':true"));
            Assert.IsTrue(script.Step(0f));
            script.OnEvent(Event(GameplayEventType.GateOpened, 0), 4f);
            Assert.IsFalse(script.Step(4f));
            Assert.IsTrue(script.Step(5f));
            Assert.AreEqual("gate", script.Current.name);
            script.OnEvent(Event(GameplayEventType.BossWave), 6f);
            Assert.IsTrue(script.Step(6f));
            Assert.AreEqual(("wave", 6f), (script.Current.name, script.Since));
            Assert.IsFalse(script.Step(60f), "nothing else is due: it stays");
            script.OnEvent(Event(GameplayEventType.GateOpened, 1), 61f);
            Assert.IsFalse(script.Step(61f), "every shot is shown once");
        }

        [Test]
        public void AMomentThatIsOverIsNotShown()
        {
            FilmScript script = Script(Shot("first", 10f) + "," + Shot("gate", 3f, ",'at':'GateOpened'") + "," + Shot("clock", 3f, ",'at':'2'"));
            script.Step(0f);
            script.OnEvent(Event(GameplayEventType.GateOpened, 0), 5f);
            for (float now = 5f; now < 10f; now += 0.5f) script.Step(now);
            script.Step(10f);
            Assert.AreEqual("clock", script.Current.name, "the gate opened five seconds ago, but a clock never runs away");
            script.OnEvent(Event(GameplayEventType.GateOpened, 1), 13f);
            script.Step(13f);
            Assert.AreEqual("gate", script.Current.name, "it still waits for the next one");
        }

        [Test]
        public void LoopsFillTheTimeInTurn()
        {
            FilmScript script = Script(Shot("a", 2f, ",'loop':true") + "," + Shot("b", 3f, ",'loop':true") + "," + Shot("boss", 2f, ",'at':'BossArrived'"));
            string seen = "";
            for (int tick = 0; tick < 60 * 13; tick++)
            {
                float now = tick / 60f;
                if (tick == 60 * 4) script.OnEvent(Event(GameplayEventType.BossArrived), now);
                if (script.Step(now)) seen += script.Current.name + " ";
            }
            Assert.AreEqual("a b boss a b a ", seen);
            FilmScript alone = Script(Shot("a", 2f, ",'loop':true"));
            Assert.AreEqual(1, Enumerable.Range(0, 60).Count(second => alone.Step(second)), "starting over would be a jump");
        }

        [Test]
        public void AMistakeIsFoundBeforeAnythingIsFilmed()
        {
            foreach (string wrong in new[]
            {
                "{'name':'x','keys':[]}", "{'name':'x','keys':[{'t':0,'pos':[1,2],'look':[0,0,0]}]}", "{'name':'x','keys':[{'t':0,'pos':[1,2,3]}]}",
                "{'name':'x','turn':'left','keys':[{'t':0,'pos':[1,2,3],'look':[0,0,0]}]}", "{'name':'x','on':'cat','keys':[{'t':0,'pos':[1,2,3],'look':[0,0,0]}]}",
                "{'name':'x','on':'team','at':'team<4','keys':[{'t':0,'pos':[1,2,3],'look':[0,0,0]}]}",
                "{'name':'x','keys':[{'t':1,'pos':[1,2,3],'look':[0,0,0]},{'t':1}]}"
            })
                Assert.Throws<FormatException>(() => Script(wrong), wrong);
            Assert.Throws<FormatException>(() => FilmScript.Parse("{}"));
            FilmScript later = FilmScript.Parse("{\"from\":\"BossArrived+2\"}");
            Assert.IsFalse(later.Flies, "the player's own eyes, but later");
        }

        [Test]
        public void WhatItLooksAtCanStandAsideInThePicture()
        {
            const float angle = 40f;
            float half = Mathf.Tan(angle * 0.5f * Mathf.Deg2Rad);
            Vector3 Seen(float x, float y)
            {
                Vector3 turn = FilmPath.Aside(new Vector3(x, y, 0f), angle);
                Vector3 seen = Quaternion.Inverse(Quaternion.Euler(turn.x, turn.y, 0f)) * Vector3.forward;
                return new Vector3(seen.x / (half * 16f / 9f), seen.y / half, 0f) / seen.z;
            }
            Assert.AreEqual(0.5f, Seen(0.5f, 0f).x, 0.001f, "halfway to the right edge");
            Assert.AreEqual(-0.5f, Seen(0f, -0.5f).y, 0.001f, "halfway to the lower edge");
        }

        [Test]
        public void TheHandIsNeverStillAndNeverWild()
        {
            Vector3 before = FilmPath.Hand(0f);
            for (float t = 1f / 60f; t < 60f; t += 1f / 60f)
            {
                Vector3 now = FilmPath.Hand(t);
                Assert.LessOrEqual(Mathf.Max(Mathf.Abs(now.x), Mathf.Abs(now.y), Mathf.Abs(now.z)), 1f);
                Assert.Less((now - before).magnitude, 0.12f);
                before = now;
            }
        }

        /// <summary>The shots of the trailer lie outside of the assets; a copy of the project may be without them.</summary>
        [Test]
        public void EveryShotOfTheTrailerCanBeRead()
        {
            string folder = Environment.GetEnvironmentVariable("GZ_CAMERAS") ?? "tools/film/cameras";
            if (!Directory.Exists(folder)) return;
            foreach (string file in Directory.GetFiles(folder, "*.json")) Assert.DoesNotThrow(() => FilmScript.Load(file), file);
        }
    }
}
