using System;
using System.Collections.Generic;
using System.Linq;
using GameZombie.Editor;
using NUnit.Framework;
using UnityEngine;
using Panel = GameZombie.Editor.SignSight.Panel;

namespace GameZombie.Tests
{
    /// <summary>The rules for signs, on a wall along x whose street lies to the north.</summary>
    public class SignSightTests
    {
        private static readonly Func<Panel, Func<Vector3, bool>> Open = _ => _ => true;

        private static Panel Hang(string name, float x, float y, float front, Vector3 half, bool loose = true) => new Panel
        {
            Name = name, Middle = new Vector3(x, y, front), Right = Vector3.right, Up = Vector3.up, Front = Vector3.forward, Half = half, Loose = loose
        };

        private static Panel Wide(float x, string name = "Sign_Wide_CaPhe") => Hang(name, x, 3.38f, 0.35f, new Vector3(1.6f, 0.63f, 0.12f), name != SignSight.SafeSign);
        private static Panel Tall(float x) => Hang("Sign_Tall_Pho", x, 3.3f, 0.49f, new Vector3(0.07f, 0.72f, 0.5f));
        private static Panel Awning(float x) => Hang("Awning_Tarp_3m", x, 2.85f, 0.76f, new Vector3(1.6f, 0.36f, 0.77f));

        [Test]
        public void AnAwningBesideATallSignHidesIt() => Assert.Greater(SignSight.Hidden(Tall(0f), Awning(2f), _ => true), 0.9f);

        [Test]
        public void SignsFarApartAreFine() => Assert.IsNull(SignSight.Problem(Wide(0f), Tall(7f), Open));

        [Test]
        public void NothingHangsWithinThreeMetresOfTheSafeSign()
        {
            Assert.IsNotNull(SignSight.Problem(Wide(0f, SignSight.SafeSign), Awning(4f), Open));
            Assert.IsNull(SignSight.Problem(Wide(0f, SignSight.SafeSign), Awning(4.65f), Open));
        }

        [Test]
        public void ASignMovesOnlyAsFarAsItMustAndGoesIfThereIsNoPlace()
        {
            Panel tall = Tall(0f);
            var all = new List<Panel> { Awning(2f), tall };
            Dictionary<Panel, Vector3?> moves = SignSight.Solve(all, Open, _ => true);
            Assert.AreEqual(1, moves.Count);
            Assert.IsNull(SignSight.Problem(all[0], tall.At(moves[tall].Value), Open));
            Assert.IsNull(SignSight.Solve(all, Open, _ => false)[tall]);
        }

        [Test]
        public void AThingWithoutConflictStaysWhereItIs() => Assert.IsEmpty(SignSight.Solve(new List<Panel> { Wide(0f), Wide(4f), Awning(12f) }, Open, _ => true));

        [Test]
        public void ABoardWithAHandleLiesOnBothOfThem()
        {
            // 2 m long, 1 m high, 0.1 m thick, with a bar sticking out 0.3 m near the top.
            Vector3[] board = (from x in new[] { -1f, 1f } from y in new[] { 0f, 1f } from z in new[] { -0.05f, 0.05f } select new Vector3(x, y, z)).Concat(new[] { new Vector3(0f, 0.9f, 0.3f), new Vector3(0f, 0.9f, -0.3f) }).ToArray();
            Vector3 up = SignSight.Rest(board);
            float lowest = SignSight.Lowest(board, up);
            Assert.AreEqual(lowest, Vector3.Dot(board[8], up), 0.01f, "The bar touches the ground.");
            Assert.IsTrue(board.Take(8).Any(p => p.y == 0f && Vector3.Dot(p, up) - lowest < 0.01f), "So does the lower edge.");
        }
    }
}
