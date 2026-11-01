using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Presentation;

namespace StarCartel.Tests
{
    /// <summary>One thing the planner started: an ambient or Carrier pass, a launch, or a dogfight.</summary>
    internal sealed class Started
    {
        public float At;
        public SkyPass Pass;
        public SkyDogfight Fight;
        public int Places;
        public bool Big;
        public float Duration;
    }

    internal static class SkyRun
    {
        public const float Step = 0.25f;

        public static List<Started> All(SkyTrafficPlanner planner, float seconds, SkyConditions conditions = default,
            Action<float> each = null)
        {
            var all = new List<Started>();
            for (var time = 0f; time < seconds; time += Step)
            {
                each?.Invoke(time);
                var step = planner.Step(Step, conditions);
                foreach (var pass in step.Passes)
                    all.Add(new Started
                    {
                        At = time, Pass = pass, Places = SkyTrafficPlanner.PlacesOf(pass.Ships.Select(s => s.Kind)),
                        Big = pass.Ships.Any(s => ShipSpecs.IsBig(s.Kind)), Duration = pass.Duration,
                    });
                foreach (var fight in step.Dogfights)
                    all.Add(new Started { At = time, Fight = fight, Places = 2, Big = false, Duration = fight.Duration });
            }
            return all;
        }

        public static SkyTrafficPlanner Planner(ulong seed) => new SkyTrafficPlanner(new Pcg32(seed));
    }

    public class SkyDogfightTests
    {
        private const float Step = SkyRun.Step;
        private static readonly ulong[] Seeds = { 1, 2, 3, 7, 42, 99, 2026 };

        private static List<Started> RunAll(SkyTrafficPlanner planner, float seconds, SkyConditions conditions = default) =>
            SkyRun.All(planner, seconds, conditions);

        private static List<SkyDogfight> Fights(ulong seed, float seconds, SkyConditions conditions = default) =>
            RunAll(SkyRun.Planner(seed), seconds, conditions).Where(s => s.Fight != null).Select(s => s.Fight).ToList();

        [Test]
        public void EveryDogfightPairsACartelShipWithAPirateSide_AndDronesComeAsAPair([ValueSource(nameof(Seeds))] ulong seed)
        {
            var fights = Fights(seed, 7200f);
            Assert.Greater(fights.Count, 20);
            foreach (var fight in fights)
            {
                Assert.That(fight.Cartel, Is.EqualTo(ShipKind.Fighter).Or.EqualTo(ShipKind.Interceptor).Or.EqualTo(ShipKind.Bomber).Or.EqualTo(ShipKind.Corvette));
                Assert.That(fight.Pirates.Count, Is.InRange(1, 2));
                Assert.IsTrue(fight.Pirates.All(p => ShipSpecs.GroupOf(p) == ShipGroup.Pirate));
                if (fight.Pirates.Contains(ShipKind.Drone)) CollectionAssert.AreEqual(new[] { ShipKind.Drone, ShipKind.Drone }, fight.Pirates);
                else Assert.AreEqual(1, fight.Pirates.Count);
                Assert.AreEqual(2, SkyTrafficPlanner.PlacesOf(fight.Ships), "A Cartel ship and a Pirate side take two places.");
            }
        }

        [Test]
        public void AllThreeStylesAndBothOutcomesAndAllPirateKindsCome_AndEachDogfightEndsWithTheLosingSideBursting()
        {
            var fights = Enumerable.Range(1, 12).SelectMany(s => Fights((ulong)s, 7200f)).ToList();
            CollectionAssert.AreEquivalent(new[] { DogfightStyle.Chase, DogfightStyle.Duel, DogfightStyle.Joust }, fights.Select(f => f.Style).Distinct());
            CollectionAssert.AreEquivalent(new[] { ShipGroup.Cartel, ShipGroup.Pirate }, fights.Select(f => f.Loser).Distinct());
            CollectionAssert.AreEquivalent(new[] { ShipKind.Raider, ShipKind.Drone, ShipKind.Gunship }, fights.SelectMany(f => f.Pirates).Distinct());
            foreach (var fight in fights)
            {
                var losers = Enumerable.Range(0, fight.Ships.Count).Where(i => ShipSpecs.GroupOf(fight.Ships[i]) == fight.Loser).ToList();
                CollectionAssert.AreEquivalent(losers, fight.Bursts.Select(b => b.Ship), $"{fight.Style}: every loser bursts, nobody else");
                Assert.IsTrue(fight.Bursts.All(b => b.Time > 2f && b.Time < fight.Duration), "The fight lasts a few seconds before the burst.");
                Assert.GreaterOrEqual(fight.Shots.Count, 3, "They trade fire.");
                Assert.That(fight.Duration, Is.InRange(4f, 15f));
            }
        }

        [Test]
        public void TheLosersBurstInPlace_AndDisappearWithinPointThreeSeconds_TheWinnersCarryOn()
        {
            foreach (var fight in Enumerable.Range(1, 6).SelectMany(s => Fights((ulong)s, 3600f)))
                foreach (var burst in fight.Bursts)
                {
                    var before = fight.Sample(burst.Ship, burst.Time - 0.05f);
                    var at = fight.Sample(burst.Ship, burst.Time);
                    var after = fight.Sample(burst.Ship, burst.Time + 0.15f);
                    Assert.IsFalse(before.Dying);
                    Assert.IsTrue(after.Dying);
                    Assert.That(after.Alpha, Is.InRange(0.1f, 0.9f));
                    Assert.AreEqual(at.X, after.X);
                    Assert.AreEqual(at.Y, after.Y, "No gravity fall.");
                    Assert.AreEqual(at.Angle, after.Angle, "No tumble.");
                    Assert.IsTrue(fight.Sample(burst.Ship, burst.Time + 0.301f).Gone);
                    Assert.IsTrue(fight.Sample(burst.Ship, fight.Duration).Gone, "It is gone by the end.");
                    for (var i = 0; i < fight.Ships.Count; i++)
                    {
                        if (fight.Bursts.Any(b => b.Ship == i)) continue;
                        Assert.IsFalse(fight.Sample(i, burst.Time + 0.5f).Dying, "The winners do not fall.");
                        Assert.IsTrue(fight.Sample(i, fight.Duration).Gone, "The winners have flown off by the end.");
                    }
                }
        }

        [Test]
        public void NoDogfightStartsWhileADecisionIsOpen_ButCalmTrafficCarriesOn()
        {
            var planner = SkyRun.Planner(5);
            var open = RunAll(planner, 1200f, new SkyConditions { DecisionOpen = true });
            Assert.IsEmpty(open.Where(s => s.Fight != null));
            Assert.IsNotEmpty(open.Where(s => s.Pass != null), "Calm traffic carries on.");
            Assert.IsNotEmpty(RunAll(planner, 600f).Where(s => s.Fight != null), "Dogfights come once the decision is closed.");
        }

        [Test]
        public void ADogfightAlreadyFlying_KeepsItsPlacesWhenADecisionOpens()
        {
            var planner = SkyRun.Planner(5);
            var started = false;
            for (var time = 0f; time < 3600f && !started; time += Step) started = planner.Step(Step, default).Dogfights.Count > 0;
            Assert.IsTrue(started);
            planner.Step(Step, new SkyConditions { DecisionOpen = true });
            Assert.GreaterOrEqual(planner.ShipsInSky, 2, "The fight is not cut off by a panel.");
        }

        [Test]
        public void DogfightsAreSpacedFortyToNinetySecondsApart([ValueSource(nameof(Seeds))] ulong seed)
        {
            var starts = RunAll(SkyRun.Planner(seed), 7200f).Where(s => s.Fight != null).ToList();
            Assert.Greater(starts.Count, 20);
            Assert.GreaterOrEqual(starts[0].At, 40f - Step);
            for (var i = 1; i < starts.Count; i++)
                Assert.GreaterOrEqual(starts[i].At - starts[i - 1].At - starts[i - 1].Duration, 40f - Step, $"seed {seed} fight {i}");
        }

        [Test]
        public void TheThreeShipLimitHoldsWithDogfights_ADronePairCountingAsOne([ValueSource(nameof(Seeds))] ulong seed)
        {
            var all = RunAll(SkyRun.Planner(seed), 7200f);
            for (var time = 0f; time < 7200f; time += 1f)
            {
                var inSky = all.Where(s => s.At <= time && time < s.At + s.Duration).ToList();
                Assert.LessOrEqual(inSky.Sum(s => s.Places), 3, $"seed {seed} at {time}s");
                Assert.LessOrEqual(inSky.Count(s => s.Big), 1);
            }
        }

        [Test]
        public void ADroneFightTakesTwoPlaces_NotThree()
        {
            var fights = Enumerable.Range(1, 12).SelectMany(s => Fights((ulong)s, 7200f)).Where(f => f.Pirates.Contains(ShipKind.Drone)).ToList();
            Assert.IsNotEmpty(fights);
            Assert.IsTrue(fights.All(f => f.Ships.Count == 3 && SkyTrafficPlanner.PlacesOf(f.Ships) == 2));
        }

        [Test]
        public void ADogfightNeedsTwoFreePlaces()
        {
            var planner = SkyRun.Planner(8);
            planner.Occupy(2, big: false, duration: 100000f);
            Assert.IsEmpty(RunAll(planner, 3600f).Where(s => s.Fight != null));
        }

        [Test]
        public void ReduceMotionHasNoDogfights_AndClearsOneFlying()
        {
            Assert.IsEmpty(RunAll(SkyRun.Planner(5), 3600f, new SkyConditions { ReduceMotion = true }));
            var flying = SkyRun.Planner(5);
            while (flying.Step(Step, default).Dogfights.Count == 0) { }
            flying.Step(Step, new SkyConditions { ReduceMotion = true });
            Assert.AreEqual(0, flying.ShipsInSky);
        }

        [Test]
        public void PortraitHasNoDuelBesideTheHoloFloor_LandscapeHasAll([ValueSource(nameof(Seeds))] ulong seed)
        {
            var portrait = Fights(seed, 7200f, new SkyConditions { Portrait = true });
            Assert.Greater(portrait.Count, 10);
            Assert.IsFalse(portrait.Any(f => f.Style == DogfightStyle.Duel));
            Assert.IsTrue(portrait.All(f => f.Lane == SkyLane.Upper));
            var landscape = Fights(seed, 7200f);
            Assert.IsTrue(landscape.Any(f => f.Style == DogfightStyle.Duel));
            Assert.IsTrue(landscape.Where(f => f.Style != DogfightStyle.Duel).All(f => f.Lane == SkyLane.Upper));
            Assert.IsTrue(landscape.Where(f => f.Style == DogfightStyle.Duel).All(f => f.Lane == SkyLane.LeftSide || f.Lane == SkyLane.RightSide));
        }

        [Test]
        public void TheShipsStayInTheirLaneWhileTheyFight([ValueSource(nameof(Seeds))] ulong seed)
        {
            foreach (var fight in Fights(seed, 3600f))
            {
                var lane = SkyLanes.For(fight.Lane, portrait: false);
                var until = fight.Bursts.Min(b => b.Time) - 0.01f;
                for (var t = 1.5f; t < until; t += 0.05f)
                    for (var i = 0; i < fight.Ships.Count; i++)
                    {
                        var pose = fight.Sample(i, t);
                        if (fight.Style == DogfightStyle.Duel && pose.X < 0 || pose.X < -50 || pose.X > 1970) continue; // still arriving
                        Assert.That(pose.Y / 1080f, Is.InRange(lane.YMin, lane.YMax), $"{fight.Style} y at {t}");
                        if (fight.Style == DogfightStyle.Duel)
                            Assert.That(pose.X / 1920f, Is.InRange(lane.XMin, lane.XMax), $"duel x at {t}");
                    }
            }
        }

        [Test]
        public void TheChaseFliesAcrossInItsDirection_TheJoustMeetsHeadOn_TheDuelCirclesInPlace()
        {
            var seen = new HashSet<DogfightStyle>();
            foreach (var fight in Enumerable.Range(1, 6).SelectMany(s => Fights((ulong)s, 7200f)))
            {
                seen.Add(fight.Style);
                var hit = fight.Bursts.Min(b => b.Time);
                switch (fight.Style)
                {
                    case DogfightStyle.Chase:
                        for (var i = 0; i < fight.Ships.Count; i++)
                        {
                            Assert.Greater((fight.Sample(i, 2f).X - fight.Sample(i, 1f).X) * fight.Direction, 100f);
                            Assert.AreEqual(fight.Direction < 0, fight.Sample(i, 1f).Flip);
                        }
                        break;
                    case DogfightStyle.Joust:
                    {
                        Assert.Less(fight.Sample(0, 0f).X, 0f, "The Cartel ship comes from the left");
                        Assert.Greater(fight.Sample(1, 0f).X, 1920f, "the Pirates from the right");
                        Assert.IsTrue(fight.Sample(1, 0f).Flip);
                        Assert.IsFalse(fight.Sample(0, 0f).Flip);
                        Assert.Less(Math.Abs(fight.Sample(0, hit).X - fight.Sample(1, hit).X), 100f, "They meet at the crossing");
                        break;
                    }
                    default:
                        Assert.Less(Math.Abs(fight.Sample(0, 2f).X - fight.Sample(0, 3.4f).X), 300f, "Circles about one spot");
                        Assert.Less(Math.Abs(fight.Sample(0, 2f).X - fight.Sample(1, 2f).X), 300f);
                        break;
                }
            }
            Assert.AreEqual(3, seen.Count);
        }

        [Test]
        public void BoltsFlyFromTheShooterTowardsAFoe()
        {
            foreach (var fight in Enumerable.Range(1, 6).SelectMany(s => Fights((ulong)s, 3600f)))
                foreach (var shot in fight.Shots)
                {
                    Assert.AreNotEqual(ShipSpecs.GroupOf(fight.Ships[shot.Shooter]), ShipSpecs.GroupOf(fight.Ships[shot.Target]));
                    Assert.IsFalse(fight.Sample(shot.Shooter, shot.Time).Dying);
                    Assert.IsFalse(fight.Sample(shot.Target, shot.Time).Dying);
                    Assert.Less(shot.Time, fight.Duration);
                }
        }

        [Test]
        public void TheSameSeedGivesTheSameDogfights()
        {
            string Describe(ulong seed) => string.Join("|", Fights(seed, 1800f).Select(f =>
                $"{f.Style}:{string.Join(",", f.Ships)}:{f.Loser}:{f.Duration:F3}:{f.Sample(0, 2f).X:F2}"));
            Assert.AreEqual(Describe(21), Describe(21));
            Assert.AreNotEqual(Describe(21), Describe(22));
        }
    }
}
