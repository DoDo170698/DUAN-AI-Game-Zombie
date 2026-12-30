using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using GameZombie.Client;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

namespace GameZombie.Tests
{
    public class RunMapTests
    {
        private static readonly RunConfig Config = new RunConfig();

        [Test]
        public void EveryRoadEndsWhereTheNextOneBegins()
        {
            Assert.AreEqual(RunMapLayout.StageCount, Config.stages.Count, "The road is part of the drawing.");
            Assert.AreEqual((RunMapLayout.StageCount, RunMapLayout.StageCount, 2 * (RunMapLayout.StageCount - 1)), (RunMapLayout.Roads.Length, RunMapLayout.Starts.Length, RunMapLayout.Spots.Length));
            var sheet = new Rect(0f, 0f, RunMapLayout.Width, RunMapLayout.Height);
            for (int i = 0; i < RunMapLayout.StageCount; i++)
            {
                Rect road = RunMapLayout.Roads[i];
                Assert.IsTrue(sheet.Contains(road.min) && sheet.Contains(road.max));
                Assert.AreEqual(RunMapLayout.Starts[i].x, road.xMin, 20f);
                if (i == 0) continue;
                Assert.AreEqual(RunMapLayout.Starts[i].x, RunMapLayout.Roads[i - 1].xMax, 30f);
                for (int spot = 2 * i - 2; spot < 2 * i; spot++)
                    Assert.IsTrue(RunMapLayout.Spots[spot].x > RunMapLayout.Starts[i - 1].x && RunMapLayout.Spots[spot].x < RunMapLayout.Starts[i].x);
            }
        }

        [Test]
        public void TheMapShowsWhereTheTeamGoesAndNothingOfLater()
        {
            var map = new RunMap();
            void Shows(RunStage stage, bool won)
            {
                map.Show(stage, Config, won);
                VisualElement[] places = map.Query(className: "gz-run-place").ToList().ToArray(), done = map.Query(className: "gz-run-done").ToList().ToArray();
                Assert.AreEqual((6, 6), (places.Length, done.Length));
                for (int i = 0; i < 6; i++)
                {
                    StagePlan plan = i / 2 <= stage.Stage ? RunPlanner.Stage(stage.Seed, i / 2, stage.Choices, Config) : default;
                    CollectionAssert.AreEquivalent(new[] { "gz-run-mark", "gz-run-place", RunMap.PlaceClass(i % 2 == 0 ? plan.First : plan.Second) }, places[i].GetClasses());
                    Assert.AreEqual(won || i / 2 < stage.Stage, done[i].style.display.value != DisplayStyle.None);
                }
            }
            // The same map again, as the results screen does it.
            for (ulong seed = 1; seed <= 20; seed++)
                for (byte stage = 0; stage < 4; stage++) Shows(new RunStage(seed, stage, (byte)(seed % 8)), stage == 3 && seed % 2 == 0);
        }

        [Test]
        public void AStageIsAboutThePlaceThatIsNew()
        {
            for (ulong seed = 1; seed <= 200; seed++)
                for (byte stage = 0; stage < 4; stage++)
                {
                    var run = new RunStage(seed, stage, (byte)(seed % 8));
                    RoutePiece[] seen = Enumerable.Range(0, stage).Select(i => RunPlanner.Stage(seed, i, run.Choices, Config)).SelectMany(p => new[] { p.First, p.Second }).ToArray();
                    StagePlan plan = run.Plan(Config);
                    RoutePiece place = RunMapLayout.PlaceOf(run, Config);
                    Assert.IsTrue(place == plan.First || place == plan.Second && place != RoutePiece.None);
                    if (seen.Contains(place)) Assert.IsTrue(plan.Second == RoutePiece.None || seen.Contains(plan.Second));
                }
            // As the map of version 2 had it.
            RunConfig old = RunPlannerTests.AsBefore();
            CollectionAssert.AreEqual(new[] { RoutePiece.P01, RoutePiece.P02, RoutePiece.P04, RoutePiece.P05, RoutePiece.P03 },
                new[] { (0, 0), (1, 0), (2, 0), (2, 2), (3, 0) }.Select(at => RunMapLayout.PlaceOf(new RunStage(1, (byte)at.Item1, (byte)at.Item2), old)));
        }

        [Test]
        public void OnlyARunOfFourStagesHasAMap()
        {
            Assert.IsTrue(RunMapLayout.Fits(new RunStage(1, 0, 0), Config));
            Assert.IsFalse(RunMapLayout.Fits(default, Config));
            Assert.IsFalse(RunMapLayout.Fits(new RunStage(1, 0, 0), new RunConfig { stages = Config.stages.Take(3).ToArray() }));
        }

        [Test]
        public void RunsAreOnlyOfferedWithAllTheirScenes()
        {
            string[] first = { "Stage_P01_P02", "Stage_P02_P01", "Stage_P04_P02", "Stage_P01_P05", "Stage_P03" }, later = { "Stage_P05_P01", "Stage_P04_P06", "Stage_P05_P04", "Stage_P06_P02", "Stage_P02_P07", "Stage_P05_P07" };
            CollectionAssert.IsEmpty(Editor.ConfigBuilder.MissingScenes(Config, first.Concat(later)));
            CollectionAssert.AreEquivalent(later, Editor.ConfigBuilder.MissingScenes(Config, first));
            RunConfig before = RunPlannerTests.AsBefore();
            CollectionAssert.IsEmpty(Editor.ConfigBuilder.MissingScenes(before, first));
            CollectionAssert.AreEquivalent(new[] { "Stage_P01_P05", "Stage_P04_P02" }, Editor.ConfigBuilder.MissingScenes(before, new[] { "Stage_P01_P02", "Stage_P02_P01", "Stage_P03", "Level_M1" }));
        }

        [Test]
        public void ABoardCountsItsVoters()
        {
            ushort votes = 1 << 0 | 2 << 2 | 2 << 6;
            Assert.AreEqual((0, true), RouteBoards.Voters(votes, 1, 0));
            Assert.AreEqual((2, false), RouteBoards.Voters(votes, 2, 0));
            Assert.AreEqual((1, true), RouteBoards.Voters(votes, 2, 3));
        }

        [Test]
        public void EveryRoadSaysWhatItAsksForAndWhatItGives()
        {
            RouteMark[] marks = (RouteMark[])System.Enum.GetValues(typeof(RouteMark));
            CollectionAssert.AllItemsAreUnique(marks.Select(m => UiText.RoadRisk(m, Config)));
            CollectionAssert.AllItemsAreUnique(marks.Select(m => UiText.RoadGain(m, Config)));
            StringAssert.Contains(Config.quietMedkits.ToString(), UiText.RoadGain(RouteMark.Quiet, Config));
        }

        [Test]
        public void EveryPictureTheStyleSheetNamesIsThere()
        {
            const string folder = "Assets/GameZombie/UI/Uss/";
            string[] pictures = Regex.Matches(File.ReadAllText(folder + "GameZombie.uss"), "url\\(\"(\\.\\./Run/[^\"]+)\"\\)").Cast<Match>().Select(m => m.Groups[1].Value).ToArray();
            Assert.AreEqual(27, pictures.Length);
            foreach (string picture in pictures) Assert.IsTrue(File.Exists(folder + picture), picture);
        }
    }
}
