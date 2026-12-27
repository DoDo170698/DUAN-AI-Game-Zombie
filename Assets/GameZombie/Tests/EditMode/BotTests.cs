using System.IO;
using System.Linq;
using GameZombie.Host;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;

namespace GameZombie.Tests
{
    /// <summary>Bots on the flat world. Survivor 0 is a scripted human unless a test says otherwise.</summary>
    public class BotTests
    {
        private const int Bot = 1;

        /// <summary>Survivor 0 stands at the origin, the listed survivors are bots, everybody else is parked far away.</summary>
        private static MatchFixture Create(ulong seed = 1, bool realHorde = false, System.Action<MatchFixture> before = null, params int[] bots)
        {
            var f = new MatchFixture(new MatchSetup { Seed = seed, HumanPrimary = WeaponId.Rifle }, realHorde, before);
            for (int id = 1; id < 6; id++)
            {
                if (bots.Contains(id)) f.Sim.SetBrain(id, null);
                else f.Place(id, new Vector3(-150f - id * 5f, 0f, -150f));
            }
            return f;
        }

        [Test]
        public void ANewMatchIsPlayedByBotsUntilAHumanTakesOver()
        {
            var f = new MatchFixture();
            Assert.IsTrue(f.S(0).IsHuman);
            f.Sim.SetBrain(0, null);
            Assert.IsFalse(f.S(0).IsHuman);
            f.Ticks(60);
            Assert.IsNotNull(f.Sim.Bots);
        }

        [Test]
        public void AC10_ABotRevivesTheHuman()
        {
            int started = 0;
            var random = new SimRandom(11, RandomStream.Bot);
            for (ulong seed = 1; seed <= 20; seed++)
            {
                MatchFixture f = Create(seed, false, null, 1, 2, 3, 4, 5);
                for (int id = 1; id < 6; id++) f.Place(id, new Vector3(random.Range(-15f, 15f), 0f, random.Range(-15f, 15f)));
                f.Ticks(1);
                f.Down(0);
                for (int i = 0; i < 60 * 40 && f.Count(GameplayEventType.ReviveStarted) == 0 && f.S(0).Life == LifeState.Downed; i++) f.Ticks(1);
                if (f.Count(GameplayEventType.ReviveStarted) > 0) started++;
                f.Seconds(6f);
                Assert.AreEqual(1, f.Count(GameplayEventType.ReviveStarted), "Only one bot revives.");
                Assert.AreEqual(LifeState.Healthy, f.S(0).Life);
            }
            Assert.GreaterOrEqual(started, 19);
        }

        /// <summary>The others do not run around a player who only looks around, and least of all in a fight.</summary>
        [Test]
        public void TheFormationTurnsWhenAPlayerKeepsToANewSide()
        {
            MatchFixture f = Create(1, false, null, 1, 2);
            f.Place(0, Vector3.zero);
            f.Seconds(1f);
            for (int look = 0; look < 6; look++) Look(look % 2 == 0 ? 120f : -120f, 0, 1f, 0f);
            Look(120f, CommandButtons.Fire, 2f, 0f);
            Look(120f, 0, 2.5f, 0f);
            Look(120f, 0, 1f, 120f);

            void Look(float yaw, CommandButtons buttons, float seconds, float formation)
            {
                (f.Brains[0].Command.Yaw, f.Brains[0].Command.Buttons) = (yaw, buttons);
                f.Seconds(seconds);
                Assert.AreEqual(formation, f.Sim.Bots.Board.FormationYaw, 0.01f);
            }
        }

        /// <summary>Its share of the surroundings is a wall, a step away from its place beside the player.</summary>
        [Test]
        public void AnIdleBotLooksAroundAndNeverLongAtAWall()
        {
            MatchFixture f = Create(1, false, m => m.World.Walls.Add(new Bounds(new Vector3(6.3f, 2f, 2.5f), new Vector3(1f, 4f, 30f))), Bot);
            f.Place(0, Vector3.zero);
            f.Seconds(4f);
            Assert.IsTrue(f.World.Raycast(f.S(Bot).Position + Vector3.up, Quaternion.Euler(0f, 60f, 0f) * Vector3.forward, 2.5f, out _), "The wall is not where the test needs it.");
            float stare = 0f, kept = 0f, before = f.S(Bot).Yaw;
            int looks = 0;
            for (int tick = 0; tick < 60 * 60; tick++)
            {
                f.Ticks(1);
                float yaw = f.S(Bot).Yaw, turned = Mathf.Abs(Mathf.DeltaAngle(before, yaw));
                Assert.LessOrEqual(turned, 180f / 60f + 0.01f, "Nobody spins around like that.");
                if (turned < 0.01f) kept += 1f / 60f;
                else
                {
                    if (kept > 0.5f) looks++;
                    kept = 0f;
                }
                stare = f.World.Raycast(f.S(Bot).Position + Vector3.up * 1.6f, Quaternion.Euler(0f, yaw, 0f) * Vector3.forward, 2.5f, out _) ? stare + 1f / 60f : 0f;
                Assert.LessOrEqual(stare, 1f, "At a wall after " + tick / 60f + " s");
                Assert.LessOrEqual(kept, 5.1f, "Always the same after " + tick / 60f + " s");
                before = yaw;
            }
            Assert.GreaterOrEqual(looks, 10);
        }

        [Test]
        public void IdleBotsTurnToWhereAHunterWillComeFrom()
        {
            MatchFixture f = Create(1, false, m => m.World.Walls.Add(new Bounds(new Vector3(0f, 2f, -12f), new Vector3(60f, 4f, 0.5f))), 1, 2, 3, 4, 5);
            f.Place(0, Vector3.zero);
            var hunter = new Vector3(0f, 0f, -20f);
            f.Seconds(4f);
            Assert.IsFalse(Enumerable.Range(1, 5).All(IsTurned));
            f.Horde.Add(hunter);
            f.Seconds(3f);
            Assert.IsTrue(Enumerable.Range(1, 5).All(IsTurned), string.Join(" ", Enumerable.Range(1, 5).Select(id => f.S(id).Yaw)));
            Assert.AreEqual(0, f.Count(GameplayEventType.ShotFired), "It is behind a wall.");

            bool IsTurned(int id) => Mathf.Abs(Mathf.DeltaAngle(f.S(id).Yaw, Quaternion.LookRotation(hunter - f.S(id).Position).eulerAngles.y)) < 15f;
        }

        [Test]
        public void WhereIdleBotsLookFollowsFromTheSeed()
        {
            Assert.AreEqual(Looks(3), Looks(3));
            Assert.AreNotEqual(Looks(3), Looks(4));

            string Looks(ulong seed)
            {
                MatchFixture f = Create(seed, false, null, 1, 2);
                var looks = new System.Text.StringBuilder();
                for (int i = 0; i < 20; i++)
                {
                    f.Seconds(1f);
                    looks.Append(f.S(1).Yaw).Append(' ').Append(f.S(2).Yaw).Append(' ');
                }
                return looks.ToString();
            }
        }

        [Test]
        public void ABotLeavesTheReviveToAHumanWhoStartsIt()
        {
            MatchFixture f = Create(1, false, null, 1, 2);
            f.Place(3, new Vector3(1f, 0f, 1f));
            f.Down(3);
            f.HoldInteract(0, InteractKind.Revive, 3);
            f.Seconds(3f);
            Assert.AreEqual(0, f.S(3).ReviverId);
            Assert.AreEqual(0, f.Rejections(RejectReason.Busy));
            Assert.IsTrue(f.Sim.Bots.Board.GuardTarget[1] == 3 && f.Sim.Bots.Board.GuardTarget[2] == 3);
        }

        [Test]
        public void AC11_ABotFiresWithinTwoSeconds([Values(1, 4)] int bot)
        {
            float range = bot == 1 ? 35f : 12f;
            int fired = 0;
            var random = new SimRandom(5, RandomStream.Bot);
            for (ulong seed = 1; seed <= 100; seed++)
            {
                MatchFixture f = Create(seed, false, null, bot);
                f.Place(bot, new Vector3(3f, 0f, -2f));
                f.Ticks(30);
                Vector3 position = f.S(bot).Position;
                float bearing = f.S(bot).Yaw + random.Range(-59f, 59f);
                f.Horde.Add(position + Quaternion.Euler(0f, bearing, 0f) * Vector3.forward * random.Range(2f, range - 1f));
                f.Seconds(2f);
                if (f.Log.Any(e => e.Type == GameplayEventType.ShotFired && e.ActorId == bot)) fired++;
            }
            Assert.GreaterOrEqual(fired, 95);
        }

        [Test]
        public void AC12_ABotNeverShootsThroughAWall()
        {
            MatchFixture f = Create(1, false, m => m.World.Walls.Add(new Bounds(new Vector3(0f, 2f, 10f), new Vector3(60f, 4f, 0.5f))), 1, 2, 3, 4, 5);
            f.Horde.Add(new Vector3(0f, 0f, 14f));
            f.Horde.Add(new Vector3(4f, 0f, 13f));
            f.Seconds(10f);
            Assert.AreEqual(0, f.Count(GameplayEventType.ShotFired));
        }

        [Test]
        public void AC12_AnEmptyMagazineIsReloadedBeforeTheNextShot()
        {
            MatchFixture f = Create(1, false, m => m.Config.Zombie.zombieHealth = 100000, Bot);
            f.Place(Bot, new Vector3(4f, 0f, 0f));
            // Near enough that no bot would top up a half-empty magazine.
            f.Horde.Add(new Vector3(4f, 0f, 8f));
            f.Ticks(1);
            f.Sim.Context.Survivors[Bot].Primary.Magazine = 2;
            f.Seconds(8f);
            GameplayEvent[] own = f.Log.Where(e => e.ActorId == Bot && (e.Type == GameplayEventType.ShotFired || e.Type == GameplayEventType.ReloadFinished)).ToArray();
            Assert.AreEqual(GameplayEventType.ReloadFinished, own[2].Type, "Two shots, then a reload.");
            Assert.AreEqual(GameplayEventType.ShotFired, own[3].Type);
            Assert.AreEqual(0, f.Log.Count(e => e.Type == GameplayEventType.DryFire && e.ActorId == Bot));
        }

        [Test]
        public void CB13_HitRateOfAStandingRifleBot([Values(5, 10, 20, 30)] int distance)
        {
            (float low, float high) = distance == 5 ? (85f, 100f) : distance == 10 ? (55f, 75f) : distance == 20 ? (22f, 38f) : (8f, 20f);
            MatchFixture f = Create(2, false, m => m.Config.Zombie.zombieHealth = 10000000, Bot);
            f.Place(Bot, new Vector3(4f, 0f, 0f));
            f.Horde.Add(new Vector3(4f, 0f, distance));
            f.Seconds(3f);
            int firedBefore = f.S(Bot).Stats.ShotsFired, hitBefore = f.S(Bot).Stats.ShotsHit;
            for (int i = 0; i < 60 * 600 && f.S(Bot).Stats.ShotsFired < firedBefore + 500; i++)
            {
                f.Sim.Context.Survivors[Bot].Primary.Reserve = 180;
                f.Ticks(1);
            }
            Assert.GreaterOrEqual(f.S(Bot).Stats.ShotsFired, firedBefore + 500);
            float rate = 100f * (f.S(Bot).Stats.ShotsHit - hitBefore) / (f.S(Bot).Stats.ShotsFired - firedBefore);
            TestContext.WriteLine(distance + " m: " + rate + " %");
            Assert.That(rate, Is.InRange(low, high));
        }

        [Test]
        public void AC13_AHurtBotHealsOnlyWhenNothingIsNear()
        {
            MatchFixture f = Create(1, false, null, Bot);
            f.Place(Bot, new Vector3(4f, 0f, 0f));
            f.Hit(Bot, 65);
            f.Seconds(5f);
            Assert.AreEqual(95, f.S(Bot).Health);
            Assert.AreEqual(0, f.S(Bot).Medkits);
        }

        [Test]
        public void AC13_ABotFetchesAmmoButYieldsToTheHuman()
        {
            // The human has plenty: the bot waits its courtesy delay, then takes the box.
            MatchFixture f = Create(1, false, null, Bot);
            f.Place(0, new Vector3(-30f, 0f, 0f));
            f.Place(Bot, new Vector3(-27f, 0f, 2f));
            f.Sim.Context.Survivors[Bot].Primary.Reserve = 20;
            f.Seconds(3f);
            Assert.AreEqual(20, f.S(Bot).Primary.Reserve);
            f.Seconds(6f);
            Assert.AreEqual(110, f.S(Bot).Primary.Reserve);

            // The human needs it too and is near: the bot leaves it alone for good.
            f = Create(1, false, null, Bot);
            f.Place(0, new Vector3(-30f, 0f, 0f));
            f.Place(Bot, new Vector3(-27f, 0f, 2f));
            f.Sim.Context.Survivors[Bot].Primary.Reserve = 20;
            f.Sim.Context.Survivors[0].Primary.Reserve = 50;
            f.Seconds(60f);
            Assert.AreEqual(20, f.S(Bot).Primary.Reserve);

            // A human who walks away gives it up.
            f.Place(0, new Vector3(-20f, 0f, -8f));
            f.Seconds(8f);
            Assert.AreEqual(110, f.S(Bot).Primary.Reserve);
        }

        [Test]
        public void ABotHealsAHumanWithoutAMedkit()
        {
            MatchFixture f = Create(1, false, null, Bot);
            f.Sim.Context.Survivors[0].Medkits = 0;
            f.Hit(0, 70);
            f.Seconds(8f);
            Assert.AreEqual(90, f.S(0).Health);
        }

        [Test]
        public void BotsFollowAndKeepOutOfTheHumansWay()
        {
            MatchFixture f = Create(1, false, null, 1, 2, 3, 4, 5);
            f.Brains[0].Command = new SurvivorCommand { Yaw = 270f, Move = Vector2.up };
            for (int second = 0; second < 40; second++)
            {
                f.Seconds(1f);
                for (int id = 1; id < 6; id++) Assert.Less(Vector3.Distance(f.S(id).Position, f.S(0).Position), 25f, "Bot " + id + " after " + second + " s");
            }
            f.Brains[0].Command.Move = Vector2.zero;
            f.Seconds(6f);
            Vector3 forward = Vector3.left;
            for (int id = 1; id < 6; id++)
            {
                Vector3 offset = f.S(id).Position - f.S(0).Position;
                Assert.Less(offset.magnitude, 8.5f);
                float along = Vector3.Dot(offset, forward);
                Assert.IsFalse(along > 0f && (offset - forward * along).magnitude < 1f, "Bot " + id + " blocks the line of fire.");
            }
            Assert.AreEqual(0, f.Count(GameplayEventType.BotWarped));
        }

        [Test]
        public void AC14_ALostBotIsBroughtBackOutOfSight()
        {
            MatchFixture f = Create(1, false, null, Bot);
            f.Ticks(1);
            // Walled in on all sides.
            Vector3 cell = new Vector3(-80f, 0f, 0f);
            f.Place(Bot, cell);
            foreach (Vector3 side in new[] { Vector3.left, Vector3.right, Vector3.forward, Vector3.back })
                f.World.Walls.Add(new Bounds(cell + side * 2f + Vector3.up * 2f, new Vector3(side.x == 0f ? 5f : 0.5f, 4f, side.z == 0f ? 5f : 0.5f)));
            f.Seconds(11.5f);
            Assert.AreEqual(0, f.Count(GameplayEventType.BotWarped));
            f.Seconds(1f);
            GameplayEvent warp = f.Last(GameplayEventType.BotWarped);
            Assert.AreEqual(Bot, warp.ActorId);
            Assert.That(Vector3.Distance(warp.Position, f.S(0).Position), Is.InRange(8f, 15f));
            Assert.IsFalse(VisibilityCheck.Sees(f.Sim, f.World, 0, warp.Position));
        }

        [Test]
        public void AC32_BotsNeverTouchTheGateOrTheRadioWhileTheHumanLives([Values] bool downed)
        {
            MatchFixture f = Create(1, false, m =>
            {
                m.Level.Route = new[] { new RouteNode { Position = new Vector3(3f, 0f, 17.5f), Interact = InteractKind.OpenGate, TargetId = 0 } };
                m.Level.RadioPosition = new Vector3(4f, 1f, 16f);
                m.Config.Survivor.downedBleedOutSeconds = 1000f;
            }, 1, 2, 3, 4, 5);
            f.Place(0, new Vector3(3f, 0f, 14f));
            for (int id = 1; id < 6; id++) f.Place(id, new Vector3(id, 0f, 17f));
            if (downed) f.Down(0);
            for (int i = 0; i < 60; i++)
            {
                f.Seconds(1f);
                if (downed && f.S(0).Life == LifeState.Healthy) f.Down(0);
            }
            Assert.AreEqual(0, f.Count(GameplayEventType.GateActivated) + f.Count(GameplayEventType.RescueCalled));
            Assert.AreEqual(MatchPhase.Advancing, f.Sim.Match.Phase);

            f.Config.Survivor.downedBleedOutSeconds = 20f;
            for (int i = 0; i < 60 && f.S(0).Life != LifeState.Dead; i++)
            {
                f.Kill(0);
                f.Seconds(1f);
            }
            Assert.AreEqual(LifeState.Dead, f.S(0).Life);
            // Bots leave the gates alone until the opening is over.
            for (int i = 0; i < 90 && f.Count(GameplayEventType.GateActivated) == 0; i++) f.Seconds(1f);
            Assert.AreEqual(1, f.Count(GameplayEventType.GateActivated), "Without a living human the first healthy bot leads.");
            Assert.AreEqual(1, f.Last(GameplayEventType.GateActivated).ActorId);
        }

        /// <summary>Six bots a few steps from the only node of the route, without medkits.</summary>
        private static MatchFixture AtTheSwitch(RouteNode node, int health)
        {
            var f = new MatchFixture(new MatchSetup { Seed = 1, AutoPlay = true }, false, m =>
            {
                m.Level.Route = new[] { node };
                m.Level.RadioPosition = new Vector3(3f, 1f, 11f);
                m.Config.Zombie.zombieHealth = 10000000;
                // Fixed here, so tuning does not change what is tested.
                m.Config.Bot.botLeaderClearRadius = 12f;
                m.Config.Bot.botLeaderMaxWaitSeconds = 20f;
                // The opening keeps the hands off the switch as well.
                m.Config.Director.openingGraceSeconds = 0f;
            });
            for (int id = 0; id < 6; id++)
            {
                f.Sim.SetBrain(id, null);
                f.Place(id, node.Position + new Vector3(id - 2.5f, 0f, -5f));
                f.Sim.Context.Survivors[id].Medkits = 0;
                f.Sim.Context.Survivors[id].Health = health;
            }
            return f;
        }

        private static readonly RouteNode Radio = new RouteNode { Position = new Vector3(3f, 0f, 10f), Interact = InteractKind.CallRescue };
        private static readonly RouteNode Switch = new RouteNode { Position = new Vector3(3f, 0f, 17.5f), Interact = InteractKind.OpenGate, TargetId = 0 };

        [Test]
        public void AHurtTeamDoesNotCallTheRescueUntilItIsReady()
        {
            MatchFixture f = AtTheSwitch(Radio, 30);
            f.Seconds(f.Config.Bot.botLeaderMaxWaitSeconds - 3f);
            Assert.IsFalse(f.Log.Any(e => e.Type == GameplayEventType.RescueCalled) || Enumerable.Range(0, 6).Any(id => f.S(id).Action == HoldAction.CallRescue));
            for (int id = 0; id < 6; id++) f.Sim.Context.Survivors[id].Health = 100;
            f.Seconds(f.Config.Rescue.radioHoldSeconds + 1f);
            Assert.AreEqual(1, f.Count(GameplayEventType.RescueCalled));
        }

        [Test]
        public void AHurtTeamCallsTheRescueWhenThePatienceOfTheLeaderEnds()
        {
            MatchFixture f = AtTheSwitch(Radio, 30);
            f.Seconds(f.Config.Bot.botLeaderMaxWaitSeconds + 10f);
            GameplayEvent call = f.Last(GameplayEventType.RescueCalled);
            Assert.Greater(call.Tick, SimTime.ToTicks(f.Config.Bot.botLeaderMaxWaitSeconds));
        }

        [Test]
        public void TheGateStaysShutWhileAZombieIsNear()
        {
            MatchFixture f = AtTheSwitch(Switch, 100);
            f.Seconds(0.5f);
            int zombie = f.Horde.Add(Switch.Position + new Vector3(0f, 0f, -9f));
            f.Seconds(f.Config.Bot.botLeaderMaxWaitSeconds - 3f);
            Assert.AreEqual(0, f.Count(GameplayEventType.GateActivated));
            Assert.IsFalse(Enumerable.Range(0, 6).Any(id => f.S(id).Action == HoldAction.OpenGate));
            f.Horde.Despawn(new ZombieHandle((ushort)zombie, f.Horde.Get(zombie).Generation));
            f.Seconds(f.Config.Rescue.gateHoldSeconds + 3f);
            Assert.AreEqual(1, f.Count(GameplayEventType.GateActivated));
        }

        [Test]
        public void ABotPressesAgainWhenAShoveHasEndedItsHold()
        {
            MatchFixture f = AtTheSwitch(Switch, 100);
            for (int i = 0; i < 600 && f.S(0).Action != HoldAction.OpenGate; i++) f.Ticks(1);
            Assert.AreEqual(HoldAction.OpenGate, f.S(0).Action);
            // What ShoveSystem does with the hold.
            f.Sim.Context.Runtime[0].InteractPress.Consumed = true;
            HoldActions.Cancel(f.Sim.Context, 0);
            f.Seconds(f.Config.Rescue.gateHoldSeconds + 1.5f);
            Assert.AreEqual(1, f.Count(GameplayEventType.GateActivated));
        }

        [Test]
        public void AutoPlayBotsWalkTheRouteToTheRescueAndWin()
        {
            var f = new MatchFixture(new MatchSetup { Seed = 3, AutoPlay = true }, false, m => m.Level.Route = new[]
            {
                new RouteNode { Position = new Vector3(0f, 0f, 10f) },
                new RouteNode { Position = new Vector3(3f, 0f, 17.5f), Interact = InteractKind.OpenGate, TargetId = 0 },
                new RouteNode { Position = new Vector3(3f, 0f, 37.5f), Interact = InteractKind.OpenGate, TargetId = 1 },
                new RouteNode { Position = new Vector3(20f, 0f, 59f), Interact = InteractKind.CallRescue }
            });
            for (int id = 0; id < 6; id++) f.Sim.SetBrain(id, null);
            for (int i = 0; i < 700 && f.Sim.Match.Phase != MatchPhase.Ended; i++) f.Seconds(1f);
            Assert.AreEqual(2, f.Count(GameplayEventType.GateOpened));
            Assert.AreEqual(1, f.Count(GameplayEventType.RescueCalled));
            Assert.AreEqual(MatchResult.Won, f.Sim.Match.Result);
            Assert.AreEqual(6, f.Sim.Match.EscapedCount);
        }

        [Test]
        public void TheRescueZoneIsACylinder()
        {
            var f = new MatchFixture();
            Vector3 center = f.Level.RescueZoneCenter;
            Assert.IsTrue(RescueZone.Contains(f.Sim, center));
            Assert.IsTrue(RescueZone.Contains(f.Sim, center + new Vector3(5.99f, 0f, 0f)));
            Assert.IsFalse(RescueZone.Contains(f.Sim, center + new Vector3(6.01f, 0f, 0f)));
            Assert.IsFalse(RescueZone.Contains(f.Sim, center + new Vector3(4.5f, 0f, 4.5f)));
            Assert.IsTrue(RescueZone.Contains(f.Sim, center + Vector3.up * 2.99f));
            Assert.IsFalse(RescueZone.Contains(f.Sim, center + Vector3.up * 3.01f));
            Assert.IsTrue(RescueZone.Contains(f.Sim, center - Vector3.up * 0.49f));
            Assert.IsFalse(RescueZone.Contains(f.Sim, center - Vector3.up * 0.51f));
            // The coach stands behind the gate, fourteen metres from the middle: who waits right before it gets on too.
            Assert.IsTrue(RescueZone.Contains(f.Sim, center + new Vector3(-10f, 0f, 9.5f)));
            Assert.IsTrue(RescueZone.Contains(f.Sim, center + new Vector3(-4f, 0f, 8f)));
            Assert.IsFalse(RescueZone.Contains(f.Sim, center + new Vector3(10f, 0f, 9.5f)));
            Assert.IsFalse(RescueZone.Contains(f.Sim, center + new Vector3(-10f, 0f, 3f)));
            Assert.IsFalse(RescueZone.Contains(f.Sim, center + new Vector3(-10f, 3.01f, 9.5f)));
        }

        [Test]
        public void EventsWithoutAnActorSaySo()
        {
            var f = new MatchFixture();
            f.Ticks(1);
            f.Kill(2);
            f.Ticks(1);
            Assert.AreEqual((-1, 2), (f.Last(GameplayEventType.SurvivorDied).ActorId, f.Last(GameplayEventType.SurvivorDied).TargetId));
            Assert.AreEqual(-1, f.Last(GameplayEventType.MatchStarted).ActorId);
            for (int id = 0; id < 6; id++) f.Down(id);
            f.Ticks(2);
            Assert.AreEqual(-1, f.Last(GameplayEventType.MatchEnded).ActorId);
        }
    }
}
