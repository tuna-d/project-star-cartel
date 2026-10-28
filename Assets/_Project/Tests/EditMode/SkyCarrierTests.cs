using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using StarCartel.Presentation;

namespace StarCartel.Tests
{
    public class SkyCarrierTests
    {
        private static readonly ulong[] Seeds = { 1, 2, 3, 7, 42, 99, 2026 };

        private static List<Started> Carriers(List<Started> all) =>
            all.Where(s => s.Pass != null && s.Pass.Role == SkyPassRole.Carrier).ToList();

        private static List<Started> Launches(List<Started> all) =>
            all.Where(s => s.Pass != null && s.Pass.Role == SkyPassRole.Launch).ToList();

        [Test]
        public void TheCarrierPassesEveryFewMinutes_AsALoneBigShipSlowerThanAnythingElse([ValueSource(nameof(Seeds))] ulong seed)
        {
            var all = SkyRun.All(SkyRun.Planner(seed), 7200f);
            var carriers = Carriers(all);
            Assert.GreaterOrEqual(carriers.Count, 10, "About one every four minutes in two hours.");
            for (var i = 1; i < carriers.Count; i++)
                Assert.GreaterOrEqual(carriers[i].At - carriers[i - 1].At, carriers[i - 1].Duration, "One Carrier at a time.");
            foreach (var carrier in carriers)
            {
                var pass = carrier.Pass;
                CollectionAssert.AreEqual(new[] { ShipKind.Carrier }, pass.Ships.Select(s => s.Kind));
                Assert.AreEqual(SkyLane.Upper, pass.Lane);
                Assert.That(pass.Speed * 1920f, Is.InRange(29f, 31f), "It drifts slowly.");
                Assert.That(pass.LaunchAt, Is.InRange(500f / 30f, 1400f / 30f).And.LessThan(pass.Duration));
            }
            var gaps = new List<float>();
            for (var i = 1; i < carriers.Count; i++) gaps.Add(carriers[i].At - (carriers[i - 1].At + carriers[i - 1].Duration));
            Assert.GreaterOrEqual(gaps.Min(), 180f - SkyRun.Step, "Every few minutes, not more often.");
        }

        [Test]
        public void TheCarrierNeverSharesTheSkyWithTheCruiser([ValueSource(nameof(Seeds))] ulong seed)
        {
            var all = SkyRun.All(SkyRun.Planner(seed), 7200f);
            Assert.IsNotEmpty(Carriers(all));
            Assert.IsTrue(all.Any(s => s.Pass != null && s.Pass.Ships.Any(x => x.Kind == ShipKind.Cruiser)));
            var bigs = all.Where(s => s.Big).ToList();
            foreach (var big in bigs)
                Assert.IsFalse(bigs.Any(o => o != big && o.At < big.At + big.Duration && big.At < o.At + o.Duration), $"seed {seed} at {big.At}s");
        }

        [Test]
        public void TheCarrierWaitsForAFreePlace_AndNeverComesWhileACruiserIsOut()
        {
            var planner = SkyRun.Planner(4);
            planner.Occupy(3, big: false, duration: 100000f);
            Assert.IsEmpty(Carriers(SkyRun.All(planner, 3600f)), "A full sky has no room for it.");
            var cruiser = SkyRun.Planner(4);
            cruiser.Occupy(1, big: true, duration: 100000f);
            Assert.IsEmpty(Carriers(SkyRun.All(cruiser, 3600f)), "A big ship is already in the sky.");
        }

        [Test]
        public void ItLaunchesUpToTwoFighters_OnlyAsManyAsThePlacesLeftAllow([ValueSource(nameof(Seeds))] ulong seed)
        {
            var all = SkyRun.All(SkyRun.Planner(seed), 7200f);
            var launches = Launches(all);
            Assert.IsNotEmpty(launches);
            foreach (var launch in launches)
            {
                var ships = launch.Pass.Ships;
                Assert.That(ships.Count, Is.InRange(1, 2));
                Assert.IsTrue(ships.All(s => s.Kind == ShipKind.Fighter));
                var others = all.Take(all.IndexOf(launch)).Where(s => launch.At < s.At + s.Duration).Sum(s => s.Places);
                Assert.LessOrEqual(others + ships.Count, 3, $"seed {seed} at {launch.At}s: the launched Fighters count toward the limit");
                Assert.AreEqual(System.Math.Min(2, 3 - others), ships.Count, $"seed {seed}: as many as fit");
            }
            Assert.IsTrue(launches.Any(l => l.Pass.Ships.Count == 2), "Often there is room for both.");
        }

        [Test]
        public void ItLaunchesNoneWhenTheSkyIsFull_AndOneWithOnePlaceLeft()
        {
            var full = SkyRun.Planner(6);
            full.Occupy(2, big: false, duration: 100000f);
            var fullRun = SkyRun.All(full, 3600f);
            Assert.IsNotEmpty(Carriers(fullRun), "The Carrier flies (it takes the third place).");
            Assert.IsEmpty(Launches(fullRun), "...but no Fighter fits.");

            var one = SkyRun.Planner(6);
            one.Occupy(1, big: false, duration: 100000f);
            var oneRun = SkyRun.All(one, 3600f);
            Assert.IsNotEmpty(Launches(oneRun));
            Assert.IsTrue(Launches(oneRun).All(l => l.Pass.Ships.Count == 1));
        }

        [Test]
        public void TheLaunchedFightersLeaveFromTheHangar_AndFlyOnLikeANormalFlight([ValueSource(nameof(Seeds))] ulong seed)
        {
            var planner = SkyRun.Planner(seed);
            var all = SkyRun.All(planner, 7200f);
            foreach (var carrier in Carriers(all))
            {
                var launch = Launches(all).FirstOrDefault(l => l.At >= carrier.At && l.At <= carrier.At + carrier.Duration);
                if (launch == null) continue;
                var pass = launch.Pass;
                var leader = carrier.Pass.Ships[0];
                Assert.AreEqual(carrier.Pass.Direction, pass.Direction, "They fly the Carrier's way.");
                Assert.AreEqual(carrier.Pass.Height, pass.Height, 1e-4f, "From the Carrier's height.");
                Assert.AreEqual(SkyLane.Upper, pass.Lane);
                var carrierAlong = carrier.Pass.AlongAt(launch.At - carrier.At, leader);
                Assert.AreEqual(carrierAlong, pass.AlongAt(0f, pass.Ships[0]), 0.02f, "They appear where the Carrier is.");
                Assert.That(pass.AlongAt(0f, pass.Ships[0]), Is.InRange(0f, 1f), "Launched on the screen.");
                Assert.Greater(pass.Speed, carrier.Pass.Speed * 5f, "Faster than the Carrier.");
                for (var i = 1; i < pass.Ships.Count; i++) Assert.Greater(pass.Ships[i].Delay, pass.Ships[i - 1].Delay, "One after the other.");
                foreach (var ship in pass.Ships)
                {
                    var end = pass.AlongAt(pass.Duration, ship);
                    if (pass.Direction > 0) Assert.Greater(end, 1f); else Assert.Less(end, 0f);
                }
            }
        }

        [Test]
        public void ReduceMotionShowsNoCarrier_AndTakesOneAway()
        {
            Assert.IsEmpty(SkyRun.All(SkyRun.Planner(3), 7200f, new SkyConditions { ReduceMotion = true }));
            var planner = SkyRun.Planner(3);
            var flying = false;
            for (var time = 0f; time < 7200f && !flying; time += SkyRun.Step) flying = planner.Step(SkyRun.Step, default).Passes.Any(p => p.Role == SkyPassRole.Carrier);
            Assert.IsTrue(flying);
            planner.Step(SkyRun.Step, new SkyConditions { ReduceMotion = true });
            Assert.AreEqual(0, planner.ShipsInSky);
            Assert.IsEmpty(Launches(SkyRun.All(planner, 20f)), "A launch does not follow a Carrier that was taken away.");
        }
    }
}
