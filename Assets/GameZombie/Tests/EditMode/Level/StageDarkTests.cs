using System.Collections.Generic;
using System.IO;
using System.Linq;
using GameZombie.Editor;
using GameZombie.Host;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;
using Flame = GameZombie.Editor.BlackoutLook.Flame;
using Kind = GameZombie.Editor.BlackoutLook.Kind;

namespace GameZombie.Tests
{
    /// <summary>The built stages without power go through everything that the lit ones go through.</summary>
    [TestFixture("Stage_P02_P01_Dark"), TestFixture("Stage_P04_P06_Dark"), TestFixture("Stage_P04_P02_Dark")]
    public class DarkStageTests : StageTests
    {
        public DarkStageTests(string scene) : base(scene) { }
    }

    /// <summary>The plans of the stages without power, before anything is built or baked.</summary>
    public class StageDarkTests
    {
        private static IEnumerable<string> Dark => StageDark.Pairs.Keys;
        private static string Lit(string dark) => dark.Replace(RunDirector.Dark, "");

        [Test]
        public void EveryDarkPairIsAStageLikeItsLitTwin()
        {
            Assert.AreEqual(RunBlackout.Pairs.Count, Dark.Count());
            foreach (string scene in Dark)
            {
                StringAssert.EndsWith("_Dark.unity", scene);
                Assert.IsTrue(StageDark.Is(scene) && !StageDark.Is(Lit(scene)));
                CollectionAssert.IsSubsetOf(new[] { scene, Lit(scene) }, MoreStages.Scenes);
                LevelPlan one = MoreStages.For(scene).Level, other = MoreStages.For(Lit(scene)).Level;
                string[] Boxes(LevelPlan plan) => plan.Boxes.Select(box => box.Zone + "/" + box.Name + (box.Center * 1000f).ToString("0") + (box.Size * 1000f).ToString("0")).ToArray();
                CollectionAssert.AreEqual(Boxes(other), Boxes(one), "What a match can feel must not depend on the light.");
                Assert.AreEqual(MoreStages.IsNew(MoreStages.For(Lit(scene))), MoreStages.IsNew(MoreStages.For(scene)), "Nor what a seed may put there.");
            }
            CollectionAssert.AllItemsAreUnique(MoreStages.Scenes);
        }

        /// <summary>After a bake: the record holds the same plan of boxes as the one of the lit scene.</summary>
        [Test]
        public void TheBakesOfBothAreOfTheSameBoxes()
        {
            string Plan(string scene)
            {
                string record = scene.Replace(".unity", "_Lighting.json");
                return File.Exists(record) ? System.Text.RegularExpressions.Regex.Match(File.ReadAllText(record), "\"plan\": *\"(\\w*)\"").Groups[1].Value : "";
            }
            string[] baked = Dark.Where(scene => Plan(scene) != "").ToArray();
            if (baked.Length == 0) Assert.Ignore("No dark scene has light yet.");
            foreach (string scene in baked) Assert.AreEqual(Plan(Lit(scene)), Plan(scene), scene);
        }

        [Test]
        public void TheLightOfADarkSceneDependsOnTheLookOfTheDark()
        {
            Dictionary<string, string[]> baked = MoreStages.Baked.ToDictionary(scene => scene.Path, scene => scene.Sources);
            foreach (string scene in Dark)
            {
                CollectionAssert.Contains(baked[scene], nameof(BlackoutLook));
                CollectionAssert.AllItemsAreUnique(baked[scene]);
                Assert.AreEqual(StageDark.Pairs[scene].ToString() == "P02_P01", baked[scene].Contains(nameof(AlleySign)));
                foreach (string source in baked[scene]) Assert.IsTrue(File.Exists("Assets/GameZombie/Scripts/Editor/Art/Pieces/" + source + ".cs"), source);
            }
            foreach (string scene in baked.Keys.Except(Dark)) CollectionAssert.DoesNotContain(baked[scene], nameof(BlackoutLook), "A change of the dark must not make a lit stage stale.");
        }

        [Test]
        public void TheRoadIsOfferedOnlyWhereTheSceneIs()
        {
            string[] names = Dark.Select(Path.GetFileNameWithoutExtension).ToArray();
            Assert.AreEqual((1 << names.Length) - 1, StageDark.Bits(names));
            Assert.AreEqual(0, StageDark.Bits(names.Select(name => name.Replace(RunDirector.Dark, "")).ToArray()));
            for (int i = 0; i < names.Length; i++) Assert.AreEqual(1 << i, StageDark.Bits(new[] { "Stage_P03", names[i] }));
        }

        [Test]
        public void EveryLampHangsWhereItsZoneIsAndNotInsideAnything()
        {
            foreach (string scene in Dark)
            {
                StageLayout stage = MoreStages.For(scene);
                LevelPlan plan = stage.Level;
                foreach (Flame flame in BlackoutLook.Flames(stage))
                {
                    string at = scene + ": " + flame.Kind + " in " + flame.Zone + " at " + flame.Place.ToString("0.00");
                    Zone zone = plan.AllZones().SingleOrDefault(z => z.Name == flame.Zone);
                    Assert.IsNotNull(zone, at + ": no such zone.");
                    Assert.IsTrue(zone.Contains(flame.Source.x, flame.Source.z), at + " shines from outside its zone.");
                    Assert.That(flame.Strength, Is.InRange(0.3f, 3f), at);
                    Assert.That(flame.Range, Is.InRange(3f, 10f), at);
                    foreach (LevelPlan.Box box in plan.Boxes)
                    {
                        Vector3 off = flame.Source - box.Center;
                        Assert.IsFalse(Mathf.Abs(off.x) < box.Size.x * 0.5f && Mathf.Abs(off.y) < box.Size.y * 0.5f && Mathf.Abs(off.z) < box.Size.z * 0.5f, at + " shines from inside " + box.Name + ".");
                    }
                    // A lantern on a nail needs a wall behind it, and nobody hits his head on one that hangs.
                    if (flame.Kind == Kind.OnWall || flame.Kind == Kind.Battery || flame.Kind == Kind.Exit) Assert.IsTrue(HasWall(plan, flame), at + " has no wall behind it.");
                    else if (flame.Kind == Kind.Hanging) Assert.GreaterOrEqual(flame.Place.y - 0.12f, 1.8f, at);
                }
            }
        }

        /// <summary>Walls stand on the edges of the zones, except where there is an opening, and some on lines of their own.</summary>
        private static bool HasWall(LevelPlan plan, Flame flame)
        {
            bool alongX = Mathf.Abs(flame.Front.z) > 0.5f;
            Vector3 middle = flame.Place - flame.Front * LevelBuilder.WallThickness * 0.5f;
            float line = alongX ? middle.z : middle.x, along = alongX ? middle.x : middle.z, y = flame.Place.y;
            bool At(float other) => Mathf.Abs(other - line) < 0.02f;
            if (plan.InnerWalls.Any(wall => wall.AlongX == alongX && At(wall.Line) && along > wall.From && along < wall.To && y > wall.Bottom && y < wall.Top)) return true;
            bool edge = plan.AllZones().Any(zone => alongX ? (At(zone.Z0) || At(zone.Z1)) && along > zone.X0 && along < zone.X1 : (At(zone.X0) || At(zone.X1)) && along > zone.Z0 && along < zone.Z1);
            return edge && !plan.Openings.Any(gap => gap.AlongX == alongX && At(gap.Line) && along > gap.From - 0.12f && along < gap.To + 0.12f && (gap.Lintel == 0f || y - 0.12f < gap.Lintel));
        }

        [Test]
        public void BothSafeRoomsLookTheSame()
        {
            foreach (string scene in Dark)
            {
                string[] Room(string zone, float shift) => BlackoutLook.Flames(MoreStages.For(scene)).Where(flame => flame.Zone == zone).Select(flame => flame.Kind + (flame.Place - Vector3.forward * shift).ToString("0.00") + flame.Strength).ToArray();
                string[] south = Room("K1", -K01TiemTapHoa.Depth);
                CollectionAssert.AreEquivalent(south, Room("K2", StageLayout.NorthRoom));
                Assert.That(south.Length, Is.InRange(4, 10));
            }
        }

        [Test]
        public void EveryPieceHasOneEngineAndTheStreetBetweenThemOneMotorbike()
        {
            foreach (string scene in Dark)
            {
                StageLayout stage = MoreStages.For(scene);
                Assert.AreEqual(2, BlackoutLook.Generators(stage).Count, scene);
                foreach (BlackoutLook.Generator corner in BlackoutLook.Generators(stage))
                {
                    Assert.IsTrue(stage.Level.Zones.Any(zone => zone.Contains(corner.Place.x, corner.Place.z)), scene);
                    Assert.IsTrue(stage.Level.Furniture.Any(item => item.Piece == corner.Solid && (item.Position - corner.Place).magnitude < 1f)
                                  || corner.Solid == "Tricycle_Cargo" && stage.Level.Boxes.Any(box => box.Name == "Tricycle" && Vector3.ProjectOnPlane(box.Center - corner.Place, Vector3.up).magnitude < 0.1f), scene + " has no " + corner.Solid + " at " + corner.Place);
                }
                Assert.AreEqual("J1", BlackoutLook.Running(stage).Zone);
            }
        }
    }
}
