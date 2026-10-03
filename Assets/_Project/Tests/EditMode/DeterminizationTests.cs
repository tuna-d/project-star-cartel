using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using StarCartel.AI;
using StarCartel.GameCore;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary>
    /// <see cref="Game.Determinize"/> builds a possible game from a Player View alone (ADR-0003). The property tests
    /// stop seeded games of Random policies at many decision points and build possible games from the Player View of the
    /// player to act.
    /// </summary>
    public class DeterminizationTests
    {
        private const int GameCount = 100;

        /// <summary>Steps between two decision points checked, so each game is checked all along without checking every step.</summary>
        private const int StepsBetweenChecks = 5;

        /// <summary>Decision points between two possible games played on to a result, which takes far longer than the other checks.</summary>
        private const int ChecksBetweenPlayOuts = 10;

        private const int PlayOutTurnCap = Simulation.TurnCap;

        // --- property tests ---

        [Test]
        public void PossibleGame_ShowsItsViewerTheSameViewItWasBuiltFrom()
        {
            var situations = CheckDecisionPoints(EveryPlayer, (game, view, possible) =>
            {
                var expected = Describe(view);
                var actual = Describe(possible.ViewFor(view.Viewer));
                return expected == actual ? null : $"the possible game shows\n{actual}\ninstead of\n{expected}";
            });

            CollectionAssert.IsSubsetOf(new[]
            {
                "turn", nameof(DiscardDecision), nameof(PaymentDecision), nameof(PlacementDecision), nameof(ShieldDecision),
                "actions to resolve", "planets to place",
            }, situations);
        }

        [Test]
        public void PossibleGame_DealsExactlyTheCardsTheViewDoesNotShow_IntoTheOpponentsHandsAndTheDrawPile()
        {
            CheckDecisionPoints(EveryPlayer, (game, view, possible) =>
            {
                var shown = new HashSet<int>(Shown(view).Select(c => c.InstanceId));
                var unseen = game.CardLocations().Select(l => l.Card).Where(c => !shown.Contains(c.InstanceId)).ToList();
                var locations = possible.CardLocations().ToList();
                var dealt = locations.Where(l => !shown.Contains(l.Card.InstanceId)).ToList();

                if (locations.Select(l => l.Card.InstanceId).Distinct().Count() != CoreInfo.TotalCardCount || locations.Count != CoreInfo.TotalCardCount)
                    return $"the possible game has {locations.Count} cards instead of {CoreInfo.TotalCardCount} distinct ones";
                var hiddenZones = view.OpponentHandSizes.Keys.Select(p => $"{p} hand").Append("draw pile").ToList();
                var misplaced = dealt.FirstOrDefault(l => !hiddenZones.Contains(l.Zone));
                if (misplaced.Card != null) return $"{misplaced.Card} was dealt into {misplaced.Zone}";
                if (!Ids(dealt.Select(l => l.Card)).SequenceEqual(Ids(unseen)))
                    return $"the dealt cards {string.Join(",", Ids(dealt.Select(l => l.Card)))} are not the unseen {string.Join(",", Ids(unseen))}";
                if (!Definitions(dealt.Select(l => l.Card)).SequenceEqual(Definitions(unseen)))
                    return $"the dealt cards are {string.Join(",", Definitions(dealt.Select(l => l.Card)))} instead of {string.Join(",", Definitions(unseen))}";
                return null;
            });
        }

        [Test]
        public void PossibleGame_ListsTheViewerTheSameLegalMovesAsTheRealGame()
        {
            CheckDecisionPoints(PlayerToAct, (game, view, possible) =>
            {
                var expected = Describe(game.LegalMoves());
                var actual = Describe(possible.LegalMoves());
                return expected == actual ? null : $"the possible game lists\n{actual}\ninstead of\n{expected}";
            });
        }

        [Test]
        public void PossibleGame_PlaysOnToAResult()
        {
            var checks = 0;
            var playOuts = 0;
            CheckDecisionPoints(PlayerToAct, (game, view, possible) =>
            {
                if (checks++ % ChecksBetweenPlayOuts != 0) return null;
                playOuts++;
                return PlayOut(possible, (ulong)checks);
            });
            Assert.GreaterOrEqual(playOuts, GameCount);
        }

        // --- seeds ---

        [Test]
        public void Determinize_WithTheSameSeed_DealsTheSameCards()
        {
            var view = Game.Create(3, 11UL).ViewFor(P0);

            var a = Game.Determinize(view, new Pcg32(5));
            var b = Game.Determinize(view, new Pcg32(5));

            Assert.AreEqual(Deal(a), Deal(b));
        }

        [Test]
        public void Determinize_WithDifferentSeeds_DealsDifferentCards()
        {
            var view = Game.Create(3, 11UL).ViewFor(P0);

            var deals = Enumerable.Range(1, 5).Select(seed => Deal(Game.Determinize(view, new Pcg32((ulong)seed)))).ToList();

            Assert.AreEqual(deals.Count, deals.Distinct().Count());
        }

        // --- public resolution state ---

        [Test]
        public void PossibleGame_PutsTheRestOfAGalacticGalaToItsRemainingTargets()
        {
            var game = FullDeckGameWhere(new[] { GalacticGala }, new CardDefinition[0], new CardDefinition[0]);
            GameAssert.Accepted(game, new PlayAction(P0, InHand(game, P0, GalacticGala).InstanceId));
            var possible = Game.Determinize(game.ViewFor(P1), new Pcg32(1));

            // P1 has nothing to pay with, so declining settles their part.
            GameAssert.AcceptedDecline(possible);

            Assert.IsInstanceOf<ShieldDecision>(possible.PendingDecision);
            Assert.AreEqual(P2, possible.PendingDecision.Player);
        }

        [Test]
        public void PossibleGame_AsksTheNextReceiverToPlaceTheirWildcardPlanetToo()
        {
            var game = GameWhereBothReceiveWildcardPlanetsFromAPlanetSwap(FullDeckGameWhere, out var given, out var taken);
            var possible = Game.Determinize(game.ViewFor(P0), new Pcg32(1));

            GameAssert.Accepted(possible, new PlaceReceivedPlanets(P0, new Dictionary<int, StarSystemId> { [taken.InstanceId] = StarSystemId.Lyra }));

            var placement = (PlacementDecision)possible.PendingDecision;
            Assert.AreEqual(P1, placement.Player);
            CollectionAssert.AreEqual(new[] { given }, placement.Cards);
        }

        [Test]
        public void Determinize_RejectsAViewOfAGameNotPlayedWithTheFullDeck()
        {
            var view = GameWhereP0Holds(Money3).ViewFor(P0);

            Assert.Throws<ArgumentException>(() => Game.Determinize(view, new Pcg32(1)));
        }

        // --- helpers ---

        private static IEnumerable<PlayerId> PlayerToAct(Game game) => new[] { game.PendingDecision?.Player ?? game.ActivePlayer };

        private static IEnumerable<PlayerId> EveryPlayer(Game game) => Enumerable.Range(0, game.PlayerCount).Select(i => new PlayerId(i));

        /// <summary>
        /// Plays <see cref="GameCount"/> seeded games and every <see cref="StepsBetweenChecks"/> steps builds a possible
        /// game from the Player View of each of the <paramref name="viewers"/>, then runs <paramref name="check"/> on the
        /// real game, that view and the possible game; it returns what is wrong, or null. Returns the situations checked:
        /// "turn" or the pending decision's type, "actions to resolve" and "planets to place".
        /// </summary>
        private static HashSet<string> CheckDecisionPoints(Func<Game, IEnumerable<PlayerId>> viewers, Func<Game, PlayerView, Game, string> check)
        {
            var situations = new HashSet<string>();
            var failures = new List<string>();
            for (var seed = 1UL; seed <= GameCount; seed++)
            {
                var step = 0;
                var possibleSeed = seed * 1000;
                var outcome = Simulation.Play(seed, game =>
                {
                    if (step++ % StepsBetweenChecks != 0) return null;
                    foreach (var viewer in viewers(game))
                    {
                        var view = game.ViewFor(viewer);
                        situations.Add(view.PendingDecision?.GetType().Name ?? "turn");
                        if (view.ActionsToResolve.Count > 0) situations.Add("actions to resolve");
                        if (view.PlanetsToPlace.Count > 0) situations.Add("planets to place");
                        var problem = check(game, view, Game.Determinize(view, new Pcg32(possibleSeed++)));
                        if (problem != null) return $"{viewer}'s possible game: {problem}";
                    }
                    return null;
                });
                if (outcome.Failure != null) failures.Add(outcome.Failure);
            }
            Assert.IsEmpty(failures, string.Join("\n\n", failures));
            return situations;
        }

        /// <summary>Random policies play the game to its end; returns what went wrong, or null.</summary>
        private static string PlayOut(Game game, ulong seed)
        {
            var policies = Enumerable.Range(0, game.PlayerCount).Select(i => new RandomPolicy(new Pcg32(seed, (ulong)i))).ToArray();
            var turns = 0;
            for (var step = 0; game.Outcome == null; step++)
            {
                if (turns > PlayOutTurnCap || step > PlayOutTurnCap * 100) return "the possible game did not end";
                var moves = game.LegalMoves();
                var command = policies[moves.Player.Value.Index].Decide(game.ViewFor(moves.Player.Value), moves).Command;
                var result = game.Execute(command);
                if (!result.Accepted) return $"the possible game rejected {Simulation.Describe(command)}: {result.RejectionReason}";
                turns += result.Events.OfType<TurnStarted>().Count();
            }
            return null;
        }

        /// <summary>
        /// Every card the view shows: the viewer's hand, the tables, the Vaults, the discard pile and received Wildcard
        /// Planets. Restates ADR-0003 on purpose rather than calling <see cref="PlayerView.ShownCards"/>, so a zone that
        /// one leaves out fails the test.
        /// </summary>
        private static IEnumerable<Card> Shown(PlayerView view) =>
            view.Hand
                .Concat(view.Tables.Values.SelectMany(groups => groups.SelectMany(g => g.Cards.Concat(g.AddOns))))
                .Concat(view.UnassignedRoguePlanets.Values.SelectMany(cards => cards))
                .Concat(view.Vaults.Values.SelectMany(v => v))
                .Concat(view.DiscardPile)
                .Concat((view.PendingDecision as PlacementDecision)?.Cards ?? new Card[0])
                .Concat(view.PlanetsToPlace.Select(p => p.Card));

        /// <summary>Who holds which card and the draw pile's order.</summary>
        private static string Deal(Game game) =>
            string.Join(";", game.CardLocations().Select(l => $"{l.Zone}:{l.Card}"));

        private static IEnumerable<int> Ids(IEnumerable<Card> cards) => cards.Select(c => c.InstanceId).OrderBy(id => id);

        private static IEnumerable<string> Definitions(IEnumerable<Card> cards) => cards.Select(c => c.Definition.Id).OrderBy(id => id, StringComparer.Ordinal);

        private static string Describe(PlayerView view)
        {
            var lines = new List<string>
            {
                $"viewer {view.Viewer}, hand {Cards(view.Hand)}",
                $"opponent hands {string.Join(",", view.OpponentHandSizes.OrderBy(p => p.Key.Index).Select(p => $"{p.Key}:{p.Value}"))}",
                $"draw pile {view.DrawPileSize}, discard pile {Cards(view.DiscardPile)}",
                $"active {view.ActivePlayer}, plays {view.PlaysThisTurn}, pending {view.PendingDecision?.ToString() ?? "-"}, outcome {view.Outcome?.ToString() ?? "-"}",
                $"actions to resolve {string.Join(" ", view.ActionsToResolve)}",
                $"planets to place {string.Join(" ", view.PlanetsToPlace.Select(p => $"{p.Receiver}:{p.Card}:{p.From}"))}",
            };
            foreach (var player in view.Tables.Keys.OrderBy(p => p.Index))
            {
                lines.Add($"{player} Vault {Cards(view.Vaults[player])}");
                lines.Add($"{player} table " + string.Join(" ", view.Tables[player].Select(g =>
                    $"{g.System}[{Cards(g.Cards)}|{g.SpaceStation?.ToString() ?? "-"}|{g.OrbitalColony?.ToString() ?? "-"}|captured {Cards(g.CapturedRoguePlanets)}]")));
                lines.Add($"{player} unassigned {Cards(view.UnassignedRoguePlanets[player])}");
            }
            return string.Join("\n", lines);
        }

        private static string Describe(LegalMoves moves)
        {
            var lines = new List<string> { $"player {moves.Player?.ToString() ?? "-"}" };
            lines.AddRange(moves.Commands.Select(Simulation.Describe));
            if (moves.Payment != null) lines.Add($"pay {moves.Payment.Amount} from {Cards(moves.Payment.Cards)}");
            if (moves.Discard != null) lines.Add($"discard {moves.Discard.Count} from {Cards(moves.Discard.Cards)}");
            lines.AddRange(moves.Placements.Select(p => $"place {p.Card} in {string.Join(",", p.Systems)}"));
            return string.Join("\n", lines);
        }

        private static string Cards(IEnumerable<Card> cards) => string.Join(",", cards);
    }
}
