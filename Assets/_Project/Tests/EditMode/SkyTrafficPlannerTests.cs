using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Presentation;

namespace StarCartel.Tests
{
    public class SkyTrafficPlannerTests
    {
        private const float Step = 0.25f;

        private static SkyTrafficPlanner Planner(ulong seed) => new SkyTrafficPlanner(new Pcg32(seed));

        /// <summary>The ambient passes only (not the Carrier, its launches or dogfights), with the time they started at.</summary>
        private static List<Started> Run(SkyTrafficPlanner planner, float seconds, SkyConditions conditions = default) =>
            RunAll(planner, seconds, conditions).Where(s => s.Pass != null && s.Pass.Role == SkyPassRole.Ambient).ToList();

        private static List<Started> RunAll(SkyTrafficPlanner planner, float seconds, SkyConditions conditions = default) =>
            SkyRun.All(planner, seconds, conditions);

        private static IEnumerable<Started> InSkyAt(List<Started> all, float time) =>
            all.Where(s => s.At <= time && time < s.At + s.Duration);

        private static readonly ulong[] Seeds = { 1, 2, 3, 7, 42, 99, 2026 };

        [Test]
        public void NeverMoreThanThreeShipsAreInTheSky([ValueSource(nameof(Seeds))] ulong seed)
        {
            var started = RunAll(Planner(seed), 3600f);
            Assert.Greater(started.Count, 20, "The run has traffic to check.");
            for (var time = 0f; time < 3600f; time += 1f)
                Assert.LessOrEqual(InSkyAt(started, time).Sum(s => s.Places), 3, $"seed {seed} at {time}s");
        }

        [Test]
        public void NeverTwoBigShipsAreInTheSkyAtOnce([ValueSource(nameof(Seeds))] ulong seed)
        {
            var started = RunAll(Planner(seed), 7200f);
            Assert.IsTrue(started.Any(s => s.Pass != null && s.Pass.Ships.Any(ship => ship.Kind == ShipKind.Cruiser)), "A Cruiser passes in two hours.");
            for (var time = 0f; time < 7200f; time += 1f)
                Assert.LessOrEqual(InSkyAt(started, time).Count(s => s.Big), 1, $"seed {seed} at {time}s");
        }

        [Test]
        public void ReduceMotionPlansNothing([ValueSource(nameof(Seeds))] ulong seed)
        {
            var planner = Planner(seed);
            Assert.IsEmpty(RunAll(planner, 3600f, new SkyConditions { ReduceMotion = true }));
            Assert.AreEqual(0, planner.ShipsInSky);
        }

        [Test]
        public void ReduceMotionTurnedOnClearsTheSky_AndTurnedOffStartsAgainAfterAWhile()
        {
            var planner = Planner(5);
            Run(planner, 120f);
            planner.Step(Step, new SkyConditions { ReduceMotion = true });
            Assert.AreEqual(0, planner.ShipsInSky);
            Assert.IsEmpty(planner.Step(Step, default).Passes, "No ship appears the instant motion is back.");
            Assert.IsNotEmpty(Run(planner, 120f), "Traffic resumes.");
        }

        [Test]
        public void TheSamePlanComesFromTheSameSeed_AndAnotherSeedPlansAnother()
        {
            string Describe(ulong seed) => string.Join("|", Run(Planner(seed), 900f).Select(s =>
                $"{s.At}:{string.Join(",", s.Pass.Ships.Select(x => x.Kind))}:{s.Pass.Direction}:{s.Pass.Lane}:{s.Pass.Height:F4}:{s.Pass.Speed:F5}"));
            string DescribeAll(ulong seed) => string.Join("|", RunAll(Planner(seed), 900f).Select(s => $"{s.At}:{s.Places}:{s.Duration:F3}"));
            Assert.AreEqual(DescribeAll(11), DescribeAll(11));
            Assert.AreNotEqual(DescribeAll(11), DescribeAll(12));
            Assert.AreEqual(Describe(11), Describe(11));
            Assert.AreNotEqual(Describe(11), Describe(12));
        }

        [Test]
        public void AmbientPassesUseTheUpperSky_WithHeightInsideTheLane([ValueSource(nameof(Seeds))] ulong seed)
        {
            foreach (var started in Run(Planner(seed), 3600f))
            {
                var pass = started.Pass;
                Assert.AreEqual(SkyLane.Upper, pass.Lane);
                Assert.That(pass.Direction, Is.EqualTo(1).Or.EqualTo(-1));
                Assert.That(pass.Height, Is.InRange(0f, 1f));
                foreach (var ship in pass.Ships)
                    Assert.That(pass.Height + ship.Across, Is.InRange(0f, 1f), $"{ship.Kind} stays in the lane");
            }
        }

        [Test]
        public void Ambient_FightersFlyInFlightsOfTwoOrThree_InterceptorsInPairs_PiratesAndCarrierStayAway()
        {
            var kinds = new HashSet<ShipKind>();
            foreach (var seed in Seeds)
                foreach (var started in Run(Planner(seed), 3600f))
                {
                    var ships = started.Pass.Ships;
                    foreach (var ship in ships) kinds.Add(ship.Kind);
                    Assert.AreEqual(1, ships.Select(s => s.Kind).Distinct().Count(), "One kind per pass.");
                    var kind = ships[0].Kind;
                    if (kind == ShipKind.Fighter) Assert.That(ships.Count, Is.InRange(2, 3));
                    else if (kind == ShipKind.Interceptor) Assert.AreEqual(2, ships.Count);
                    else Assert.AreEqual(1, ships.Count, kind.ToString());
                    Assert.AreNotEqual(ShipGroup.Pirate, ShipSpecs.GroupOf(kind), "Pirates only appear in dogfights.");
                    Assert.AreNotEqual(ShipKind.Carrier, kind, "The Carrier is planned on its own.");
                }
            CollectionAssert.AreEquivalent(new[]
            {
                ShipKind.Fighter, ShipKind.Interceptor, ShipKind.Bomber, ShipKind.Corvette, ShipKind.Scout, ShipKind.Cruiser,
            }, kinds);
        }

        [Test]
        public void HeavyShipsAreSlowerThanFighters_AndFightersSlowerThanInterceptors()
        {
            var speeds = new Dictionary<ShipKind, List<float>>();
            foreach (var seed in Seeds)
                foreach (var started in Run(Planner(seed), 3600f))
                {
                    var kind = started.Pass.Ships[0].Kind;
                    if (!speeds.ContainsKey(kind)) speeds[kind] = new List<float>();
                    speeds[kind].Add(started.Pass.Speed);
                }
            Assert.Less(speeds[ShipKind.Cruiser].Max(), speeds[ShipKind.Corvette].Min());
            Assert.Less(speeds[ShipKind.Corvette].Max(), speeds[ShipKind.Bomber].Min());
            Assert.Less(speeds[ShipKind.Bomber].Max(), speeds[ShipKind.Fighter].Min());
            Assert.Less(speeds[ShipKind.Fighter].Max(), speeds[ShipKind.Interceptor].Min());
        }

        [Test]
        public void AShipCrossesTheWholeScreen_FromOffScreenToOffScreen_ForTheWholeDuration()
        {
            foreach (var started in Run(Planner(3), 1800f))
            {
                var pass = started.Pass;
                foreach (var ship in pass.Ships)
                {
                    var from = pass.AlongAt(0f, ship);
                    var to = pass.AlongAt(pass.Duration, ship);
                    if (pass.Direction > 0) { Assert.Less(from, 0f); Assert.Greater(to, 1f); }
                    else { Assert.Greater(from, 1f); Assert.Less(to, 0f); }
                }
                var lead = pass.Ships[0];
                Assert.AreEqual(pass.Speed * pass.Direction * 1f, pass.AlongAt(1f, lead) - pass.AlongAt(0f, lead), 1e-4f);
            }
        }

        [Test]
        public void ShipsAlreadyInTheSkyUseUpThePlaces_SoNoPassIsPlannedOnAFullSky()
        {
            var planner = Planner(8);
            var id = planner.Occupy(3, big: false, duration: 10000f);
            Assert.AreEqual(3, planner.ShipsInSky);
            Assert.IsEmpty(RunAll(planner, 1800f), "Three places are taken, so nothing is planned.");
            planner.Free(id);
            Assert.AreEqual(0, planner.ShipsInSky);
            Assert.IsNotEmpty(Run(planner, 1800f));
        }

        [Test]
        public void ABigShipInTheSky_KeepsAnotherBigShipOut()
        {
            var planner = Planner(9);
            planner.Occupy(1, big: true, duration: 100000f);
            Assert.IsTrue(planner.BigShipInSky);
            var started = Run(planner, 7200f);
            Assert.IsNotEmpty(started);
            Assert.IsFalse(started.Any(s => ShipSpecs.IsBig(s.Pass.Ships[0].Kind)));
            Assert.LessOrEqual(started.Max(s => s.Pass.Ships.Count), 2, "Only two places are free.");
        }

        [Test]
        public void ADroneCountsOnceWhateverTheirNumber()
        {
            var planner = Planner(1);
            Assert.AreEqual(1, SkyTrafficPlanner.PlacesOf(new[] { ShipKind.Drone, ShipKind.Drone }));
            Assert.AreEqual(3, SkyTrafficPlanner.PlacesOf(new[] { ShipKind.Fighter, ShipKind.Drone, ShipKind.Drone, ShipKind.Scout }));
            Assert.AreEqual(0, planner.ShipsInSky);
        }

        [Test]
        public void ADecisionOpenDoesNotStopTheCalmAmbientPasses()
        {
            Assert.IsNotEmpty(Run(Planner(4), 600f, new SkyConditions { DecisionOpen = true }));
        }

        [Test]
        public void TheLanesLieInTheUpperSkyAndBesideTheHoloFloor_AndPortraitHasNoSideLanes()
        {
            var upper = SkyLanes.For(SkyLane.Upper, portrait: false);
            Assert.AreEqual(0f, upper.XMin, 1e-4f);
            Assert.AreEqual(1f, upper.XMax, 1e-4f);
            Assert.AreEqual(246f / 1080f, upper.YMin, 1e-4f);
            Assert.AreEqual(440f / 1080f, upper.YMax, 1e-4f);
            var left = SkyLanes.For(SkyLane.LeftSide, portrait: false);
            var right = SkyLanes.For(SkyLane.RightSide, portrait: false);
            Assert.AreEqual(440f / 1080f, left.YMin, 1e-4f);
            Assert.AreEqual(700f / 1080f, left.YMax, 1e-4f);
            Assert.AreEqual(390f / 1920f, left.XMax, 1e-4f);
            Assert.AreEqual(1540f / 1920f, right.XMin, 1e-4f);
            Assert.Greater(left.XMax - left.XMin, 0.15f);
            Assert.AreEqual(1f, right.XMax, 1e-4f);
            Assert.AreEqual(0f, left.XMin, 1e-4f);
            Assert.IsFalse(SkyLanes.Exists(SkyLane.LeftSide, portrait: true));
            Assert.IsFalse(SkyLanes.Exists(SkyLane.RightSide, portrait: true));
            var portraitUpper = SkyLanes.For(SkyLane.Upper, portrait: true);
            Assert.GreaterOrEqual(portraitUpper.YMin, 0f);
            Assert.Less(portraitUpper.YMax, 412f / 1280f + 1e-4f, "It ends where the Holo Floor begins.");
            Assert.Greater(portraitUpper.YMax - portraitUpper.YMin, 0.1f);
        }

        [Test]
        public void TheShipTableHasOneRowPerShipKind_SoAPictureListInEnumOrderFits()
        {
            Assert.AreEqual(System.Enum.GetValues(typeof(ShipKind)).Length, ShipSpecs.Count);
            Assert.AreEqual("ship-fighter", ShipSpecs.ImageName(ShipKind.Fighter));
            Assert.AreEqual("ship-carrier", ShipSpecs.ImageName(ShipKind.Carrier));
            Assert.AreEqual(290f, ShipSpecs.WidthOf((ShipKind)(ShipSpecs.Count - 1)), "The last row is the Carrier.");
        }

        [Test]
        public void EveryShipHasAGroupASizeAndAnEngineGlow()
        {
            foreach (var kind in System.Enum.GetValues(typeof(ShipKind)).Cast<ShipKind>())
            {
                Assert.Greater(ShipSpecs.WidthOf(kind), 0f, kind.ToString());
                Assert.Greater(ShipSpecs.GlowOf(kind), 0f, kind.ToString());
            }
            CollectionAssert.AreEquivalent(new[] { ShipKind.Cruiser, ShipKind.Carrier },
                System.Enum.GetValues(typeof(ShipKind)).Cast<ShipKind>().Where(ShipSpecs.IsBig));
            Assert.AreEqual(ShipGroup.Cartel, ShipSpecs.GroupOf(ShipKind.Corvette));
            Assert.AreEqual(ShipGroup.Pirate, ShipSpecs.GroupOf(ShipKind.Gunship));
            Assert.AreEqual(ShipGroup.Neutral, ShipSpecs.GroupOf(ShipKind.Scout));
        }
    }
}
