using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary>The two public Planets and owners a Planet Swap moves, through the feedback planner.</summary>
    public class PlanetSwapFeedbackTests
    {
        [Test]
        public void APlanetSwap_PlansBothPublicPlanetsAsOneExchange()
        {
            var given = new Card(701, Lyra);
            var taken = new Card(702, PhoenixOrion);
            var swapped = new PlanetsSwapped(P0, P1, given, StarSystemId.Lyra, taken, StarSystemId.Phoenix);
            var context = new FeedbackContext(P2, false, AISpeed.Normal, new[] { P0, P1 });

            var cues = Feedback.Plan(new GameEvent[] { swapped }, null, context).Single();

            var exchange = cues.SingleOrDefault(c => c.Motion?.ToString() == "PlanetSwap");
            Assert.IsNotNull(exchange, "The simultaneous exchange is planned even when neither participant is the viewer.");
            Assert.AreEqual(P0, exchange.Player);
            Assert.AreEqual(P1, exchange.FromPlayer);
            Assert.IsTrue(exchange.LeavesTrail);
        }

        private static Game Played(CardDefinition[] p0, CardDefinition[] p1, CardDefinition give, CardDefinition take, out IReadOnlyList<GameEvent> events)
        {
            var game = GameWhere(p0.Concat(new[] { PlanetSwap }).ToArray(), p1);
            foreach (var planet in p0.Where(c => c != PlanetSwap))
                GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, planet).InstanceId, planet.Systems[0]));
            GameAssert.Accepted(game, new EndTurn(P0));
            foreach (var planet in p1)
                GameAssert.Accepted(game, new PlacePlanet(P1, InHand(game, P1, planet).InstanceId, planet.Systems[0]));
            GameAssert.Accepted(game, new EndTurn(P1));
            var given = game.ViewFor(P0).Tables[P0].SelectMany(g => g.Cards).First(c => c.Definition == give);
            var taken = game.ViewFor(P0).Tables[P1].SelectMany(g => g.Cards).First(c => c.Definition == take);
            events = GameAssert.AcceptedUnshielded(game,
                new PlayPlanetSwap(P0, InHand(game, P0, PlanetSwap).InstanceId, given.InstanceId, taken.InstanceId)).Events;
            return game;
        }

        private static IReadOnlyList<FeedbackCue> CuesFor(Game game, IReadOnlyList<GameEvent> events, PlayerId viewer, bool reduced)
        {
            var seen = events.Select(e => e.SeenBy(viewer)).ToArray();
            var context = new FeedbackContext(viewer, reduced, AISpeed.Normal, new PlayerId[0]);
            return Feedback.Plan(seen, game.ViewFor(viewer), context).SelectMany(c => c).ToArray();
        }

        [TestCase(false)]
        [TestCase(true)]
        public void BreakingACompleteSystem_LosesItsStar_AndBothSidesUpdateTheirTax(bool reduced)
        {
            var game = Played(new[] { Lyra, Lyra }, new[] { Phoenix }, Lyra, Phoenix, out var events);

            var cues = CuesFor(game, events, P0, reduced);

            var loss = cues.Single(c => c.Motion == MotionCueKind.StarLoss);
            Assert.AreEqual(P0, loss.Player);
            Assert.AreEqual(StarSystemId.Lyra, loss.System);
            Assert.AreEqual(CueTarget.PlanetGroup, loss.Target);
            var swap = cues.Single(c => c.Motion == MotionCueKind.PlanetSwap);
            Assert.AreEqual(!reduced, swap.Circles);
            Assert.AreEqual(!reduced, swap.LeavesTrail);
            Assert.IsFalse(cues.Any(c => c.Motion == MotionCueKind.StarFlight));
            AssertTax(cues, P0, StarSystemId.Lyra, 2, 1);
            AssertTax(cues, P1, StarSystemId.Lyra, 0, 1);
            AssertTax(cues, P0, StarSystemId.Phoenix, 0, 1);
            AssertTax(cues, P1, StarSystemId.Phoenix, 1, 0);
        }

        [Test]
        public void ASwapThatCompletesTheOpponentsGroup_PlaysTheCompleteSystemCues_AndNoStarLoss()
        {
            var game = Played(new[] { Phoenix }, new[] { Lyra, Phoenix }, Phoenix, Lyra, out var events);

            var cues = CuesFor(game, events, P0, false);

            var flight = cues.Single(c => c.Motion == MotionCueKind.StarFlight);
            Assert.AreEqual(P1, flight.Player);
            Assert.AreEqual(StarSystemId.Phoenix, flight.System);
            Assert.IsFalse(cues.Any(c => c.Motion == MotionCueKind.StarLoss));
            Assert.AreEqual(1, cues.Count(c => c.Motion == MotionCueKind.TaxUpdate && c.Player == P1 && c.System == StarSystemId.Phoenix),
                "A completed group's Tax is updated once.");
        }

        private static void AssertTax(IEnumerable<FeedbackCue> cues, PlayerId owner, StarSystemId system, int before, int after)
        {
            var tax = cues.Single(c => c.Motion == MotionCueKind.TaxUpdate && c.Player == owner && c.System == system);
            Assert.AreEqual(before, tax.TaxBefore, $"{owner} {system}");
            Assert.AreEqual(after, tax.TaxAfter, $"{owner} {system}");
        }
    }
}
