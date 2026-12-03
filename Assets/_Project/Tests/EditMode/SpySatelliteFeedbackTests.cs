using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    public class SpySatelliteFeedbackTests
    {
        private static (Game Game, IReadOnlyList<GameEvent> Events) Steal()
        {
            var game = GameWhere(new[] { SpySatellite, Orion }, new[] { Orion, Orion }, new[] { Money1 });
            Assert.IsTrue(game.Execute(new PlacePlanet(P0, InHand(game, P0, Orion).InstanceId, StarSystemId.Orion)).Accepted);
            Assert.IsTrue(game.Execute(new EndTurn(P0)).Accepted);
            for (var i = 0; i < 2; i++)
                Assert.IsTrue(game.Execute(new PlacePlanet(P1, InHand(game, P1, Orion).InstanceId, StarSystemId.Orion)).Accepted);
            Assert.IsTrue(game.Execute(new EndTurn(P1)).Accepted);
            Assert.IsTrue(game.Execute(new EndTurn(P2)).Accepted);
            var target = game.ViewFor(P0).Tables[P1].Single().Cards.First();
            var played = game.Execute(new PlaySpySatellite(P0, InHand(game, P0, SpySatellite).InstanceId, target.InstanceId));
            Assert.IsTrue(played.Accepted);
            var accepted = game.Execute(new DeclineShields(P1));
            Assert.IsTrue(accepted.Accepted);
            return (game, played.Events.Concat(accepted.Events).ToArray());
        }

        [TestCase(0, false)]
        [TestCase(1, false)]
        [TestCase(2, false)]
        [TestCase(0, true)]
        [TestCase(1, true)]
        [TestCase(2, true)]
        public void TheSatelliteCarriesThePublicPlanet_FromItsVictimToItsThief_ForEveryViewer(int viewerIndex, bool reduced)
        {
            var run = Steal();
            var viewer = new PlayerId(viewerIndex);
            var events = run.Events.Select(e => e.SeenBy(viewer)).ToArray();
            var context = new FeedbackContext(viewer, reduced, AISpeed.Normal, new PlayerId[0]);
            var cues = Feedback.Plan(events, run.Game.ViewFor(viewer), context).SelectMany(c => c).ToArray();
            var transfer = cues.SingleOrDefault(c => c.Motion?.ToString() == "SpySatellite");
            Assert.IsNotNull(transfer, "The visible Satellite trip is planned, including with Reduce Motion.");
            Assert.AreEqual(P0, transfer.Player);
            Assert.AreEqual(P1, transfer.FromPlayer);
            Assert.AreEqual(StarSystemId.Orion, transfer.System);
            Assert.AreEqual(CueTarget.PlanetGroup, transfer.Target);
            Assert.AreEqual(!reduced, transfer.LeavesTrail);
            Assert.AreEqual(!reduced, cues.Any(c => c.Motion == MotionCueKind.Burst));
            var gain = cues.SingleOrDefault(c => c.Motion?.ToString() == "PlanetGain");
            Assert.IsNotNull(gain, "The arrival is labelled +1 Planet, rather than a Crystal amount.");
            Assert.AreEqual(P0, gain.Player);
            Assert.AreEqual(1, gain.Amount);
            foreach (var owner in new[] { P0, P1 })
            {
                var tax = cues.Single(c => c.Motion == MotionCueKind.TaxUpdate && c.Player == owner);
                Assert.AreEqual(owner == P0 ? 1 : 2, tax.TaxBefore);
                Assert.AreEqual(owner == P0 ? 2 : 1, tax.TaxAfter);
            }
        }

        [Test]
        public void FastAISatelliteMovement_IsShortenedWithoutDroppingTheTransfer()
        {
            var run = Steal();
            var context = new FeedbackContext(P2, false, AISpeed.Fast, new[] { P0 });
            var cues = Feedback.Plan(run.Events.Select(e => e.SeenBy(P2)).ToArray(), run.Game.ViewFor(P2), context).SelectMany(c => c);
            var transfer = cues.SingleOrDefault(c => c.Motion?.ToString() == "SpySatellite");
            Assert.IsNotNull(transfer);
            Assert.AreEqual(Feedback.FastAIDurationScale, transfer.DurationScale);
        }
    }
}
