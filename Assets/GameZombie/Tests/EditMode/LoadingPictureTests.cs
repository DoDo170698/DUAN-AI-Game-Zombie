using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GameZombie.Client;
using GameZombie.Editor;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace GameZombie.Tests
{
    /// <summary>
    /// The pictures of the shell. Behind the loading screen, on the way into a stage, stands the place its road leads to, and
    /// whoever speaks has his face beside his words.
    /// </summary>
    public class LoadingPictureTests
    {
        private static readonly RunConfig Config = new RunConfig();
        private static readonly RoutePiece[] Pieces = (RoutePiece[])Enum.GetValues(typeof(RoutePiece));

        /// <summary>Every stage that RunPlanner can choose, by every road.</summary>
        private static IEnumerable<RunStage> Stages(RunConfig config) =>
            from seed in Enumerable.Range(1, 20)
            from stage in Enumerable.Range(0, config.stages.Count)
            from choices in Enumerable.Range(0, 1 << stage)
            select new RunStage((ulong)seed, (byte)stage, (byte)choices);

        [Test]
        public void EveryStageHasThePictureOfItsPlace()
        {
            var places = new HashSet<RoutePiece>();
            foreach (RunStage stage in Stages(Config))
            {
                RoutePiece place = RunMapLayout.PlaceOf(stage, Config);
                StagePlan plan = stage.Plan(Config);
                Assert.IsTrue(place != RoutePiece.None && (place == plan.First || place == plan.Second), stage.Stage + " leads through " + plan.First + " and " + plan.Second + ", not " + place);
                places.Add(place);
            }
            foreach (RoutePiece place in places) Assert.IsTrue(File.Exists(MenuSceneBuilder.PlacePicture(place) ?? ""), place + " has no picture.");
            CollectionAssert.AreEquivalent(Pieces.Skip(1), places, "A picture nobody ever sees.");
        }

        [Test]
        public void WithoutAMapItIsTheEndOfTheWay()
        {
            var three = new RunConfig { stages = Config.stages.Take(3).ToArray() };
            foreach (RunStage stage in Stages(three))
            {
                StagePlan plan = stage.Plan(three);
                Assert.AreEqual(plan.Second == RoutePiece.None ? plan.First : plan.Second, RunMapLayout.PlaceOf(stage, three));
            }
        }

        /// <summary>As the last build of the content left it.</summary>
        [Test]
        public void TheShellKnowsEveryPictureThereIs()
        {
            var shell = AssetDatabase.LoadAssetAtPath<GameObject>(MenuSceneBuilder.Shell).GetComponent<GameShell>();
            SerializedProperty pictures = new SerializedObject(shell).FindProperty("_placePictures");
            Assert.AreEqual(Pieces.Length, pictures.arraySize, "Run ProjectBuilder.BuildAll.");
            foreach (RoutePiece piece in Pieces)
                Assert.AreEqual(MenuSceneBuilder.PlacePicture(piece) ?? "", AssetDatabase.GetAssetPath(pictures.GetArrayElementAtIndex((int)piece).objectReferenceValue), piece.ToString());
        }

        [Test]
        public void EverybodyWhoSpeaksHasHisOwnFace()
        {
            var shell = AssetDatabase.LoadAssetAtPath<GameObject>(MenuSceneBuilder.Shell).GetComponent<GameShell>();
            SerializedProperty faces = new SerializedObject(shell).FindProperty("_portraits");
            Assert.AreEqual((int)Speaker.Showman + 1, faces.arraySize, "Run ProjectBuilder.BuildAll.");
            string[] names = Enumerable.Range(0, faces.arraySize).Select(i => AssetDatabase.GetAssetPath(faces.GetArrayElementAtIndex(i).objectReferenceValue)).ToArray();
            for (var who = Speaker.S1; who <= Speaker.Showman; who++) Assert.IsNotEmpty(names[(int)who], who + " has no picture.");
            CollectionAssert.AllItemsAreUnique(names);
            for (var who = Speaker.Ward; who <= Speaker.Showman; who++) StringAssert.EndsWith("/T_Portrait_" + who + "_96.png", names[(int)who]);
        }

        /// <summary>The level may start as soon as the way has been on the screen for its time, and nothing moves while it does.</summary>
        [Test]
        public void TheMapMakesWayInTimeButOnlyForAPicture()
        {
            var picture = new Texture2D(4, 4);
            try
            {
                float now = 100f;
                // How much is left of the map so many seconds after the way began.
                float Map(LoadingScreen screen, byte stage, float after)
                {
                    screen.Clock = () => now;
                    screen.SayStage(new RunStage(1, stage, 0), Config, null);
                    now += after;
                    screen.SetProgress(0.4f);
                    return screen.Q<RunMap>().parent.style.opacity.value;
                }
                var some = new LoadingScreen(null, new[] { null, picture });
                Assert.AreEqual(1f, Map(some, 0, 1.9f), "The road is still being drawn.");
                Assert.AreEqual(0f, Map(some, 0, LoadingScreen.MapSeconds));
                Assert.AreEqual(1f, Map(some, 0, 0f), "Every way begins with its map.");
                Assert.AreEqual(1f, Map(some, 1, 60f), "There is nothing behind it.");
                Assert.AreEqual(0f, Map(new LoadingScreen(picture, null), 1, LoadingScreen.MapSeconds), "The common picture stands in.");
            }
            finally { Object.DestroyImmediate(picture); }
        }
    }
}
