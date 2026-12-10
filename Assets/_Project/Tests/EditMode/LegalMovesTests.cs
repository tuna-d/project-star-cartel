using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary><see cref="Game.LegalMoves"/>: what the player a decision waits on may do now.</summary>
    public class LegalMovesTests
    {
        private const int SeededGameCount = 150;

        // --- whose moves ---

        [Test]
        public void LegalMoves_OnATurnAreTheActivePlayers()
        {
            var game = GameWhereP0Holds();

            Assert.AreEqual(P0, game.LegalMoves().Player);
        }

        [Test]
        public void LegalMoves_WhileADecisionIsPendingAreTheDecidingPlayers()
        {
            var game = GameWhereOpponentsHaveBanked(new[] { Bounty }, new[] { RaiseShields });
            GameAssert.Accepted(game, new PlayAction(P0, InHand(game, P0, Bounty).InstanceId, P1));

            Assert.AreEqual(P1, game.LegalMoves().Player);
        }

        [Test]
        public void LegalMoves_OnceTheGameIsOverAreNone()
        {
            var game = GameWhereP0HasWon();

            var moves = game.LegalMoves();

            Assert.IsNull(moves.Player);
            CollectionAssert.IsEmpty(moves.Commands);
            Assert.IsNull(moves.Payment);
            Assert.IsNull(moves.Discard);
        }

        // --- a turn ---

        [Test]
        public void LegalMoves_WithNoPlaysLeftAreOnlyEndTurn()
        {
            var game = GameWhereP0Holds(Money1, Money2, Money3, Lyra);
            foreach (var money in new[] { Money1, Money2, Money3 })
                GameAssert.Accepted(game, new PlayToVault(P0, InHand(game, P0, money).InstanceId));

            var moves = game.LegalMoves();

            Assert.IsInstanceOf<EndTurn>(moves.Commands.Single());
            CollectionAssert.IsEmpty(moves.PlaysOf(InHand(game, P0, Lyra)));
        }

        [Test]
        public void LegalMoves_OnATurnOfferEveryPlayOfEachCard()
        {
            var game = GameWhereP0Holds(Money3, Lyra, PhoenixOrion, Bounty, WarpJump, DoubleTax, RaiseShields);

            var moves = game.LegalMoves();

            Assert.AreEqual(1, moves.Commands.OfType<EndTurn>().Count());
            Assert.IsInstanceOf<PlayToVault>(moves.PlaysOf(InHand(game, P0, Money3)).Single());
            Assert.AreEqual(StarSystemId.Lyra, ((PlacePlanet)moves.PlaysOf(InHand(game, P0, Lyra)).Single()).System);
            CollectionAssert.AreEquivalent(new[] { StarSystemId.Phoenix, StarSystemId.Orion },
                moves.PlaysOf(InHand(game, P0, PhoenixOrion)).Cast<PlacePlanet>().Select(p => p.System));
            Assert.AreEqual(P1, moves.PlaysOf(InHand(game, P0, Bounty)).OfType<PlayAction>().Single().Target);
            Assert.IsNull(moves.PlaysOf(InHand(game, P0, WarpJump)).OfType<PlayAction>().Single().Target);
            // Double Tax only goes with a Tax Levy and Raise Shields only answers an action, so both are just cash here.
            Assert.IsInstanceOf<PlayToVault>(moves.PlaysOf(InHand(game, P0, DoubleTax)).Single());
            Assert.IsInstanceOf<PlayToVault>(moves.PlaysOf(InHand(game, P0, RaiseShields)).Single());
            // Every card but the Planets can go to the Vault.
            Assert.AreEqual(5, moves.Commands.OfType<PlayToVault>().Count());
        }

        [Test]
        public void LegalMoves_ListEveryPlayOfEveryCardAmongTheCommands()
        {
            var game = GameWhereP0Holds(Money3, Lyra, PhoenixOrion, Bounty, WarpJump);

            var moves = game.LegalMoves();

            var plays = game.ViewFor(P0).Hand.SelectMany(moves.PlaysOf).ToList();
            CollectionAssert.AreEquivalent(plays, moves.Commands.Where(c => !(c is EndTurn)));
        }

        [Test]
        public void LegalMoves_ChargeTaxOnlyForStarSystemsThePlayerOwnsAndWithTheDoubleTaxesTheyCanAfford()
        {
            var game = GameWhereP0Holds(Draco, Regional, DoubleTax, DoubleTax);
            GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, Draco).InstanceId, StarSystemId.Draco));

            var levies = game.LegalMoves().PlaysOf(InHand(game, P0, Regional)).OfType<PlayTaxLevy>().ToList();

            // Draco only (P0 owns no Andromeda); two plays are left, so at most one Double Tax.
            Assert.IsTrue(levies.All(l => l.System == StarSystemId.Draco && l.Target == null));
            CollectionAssert.AreEquivalent(new[] { 0, 1 }, levies.Select(l => l.DoubleTaxCardIds.Count));
        }

        [Test]
        public void LegalMoves_ChargeAUniversalTaxLevyToEachOpponent()
        {
            var game = GameWhere(new[] { Lyra, Universal }, new CardDefinition[0], new CardDefinition[0]);
            GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, Lyra).InstanceId, StarSystemId.Lyra));

            var levies = game.LegalMoves().PlaysOf(InHand(game, P0, Universal)).OfType<PlayTaxLevy>().ToList();

            Assert.IsTrue(levies.All(l => l.System == StarSystemId.Lyra && l.DoubleTaxCardIds.Count == 0));
            CollectionAssert.AreEquivalent(new PlayerId?[] { P1, P2 }, levies.Select(l => l.Target));
        }

        [Test]
        public void LegalMoves_PlaceAnAddOnOnlyWhereItFits()
        {
            var game = GameWhereP0Holds(Lyra, Lyra, SpaceStation, OrbitalColony);
            GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, Lyra).InstanceId, StarSystemId.Lyra));
            GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, Lyra).InstanceId, StarSystemId.Lyra));

            var moves = game.LegalMoves();

            Assert.AreEqual(StarSystemId.Lyra, moves.PlaysOf(InHand(game, P0, SpaceStation)).OfType<PlaceAddOn>().Single().System);
            CollectionAssert.IsEmpty(moves.PlaysOf(InHand(game, P0, OrbitalColony)).OfType<PlaceAddOn>());
        }

        [Test]
        public void LegalMoves_AimActionsOnlyAtPlanetsTheyCanTake()
        {
            var game = GameWhere(
                new[] { SpySatellite, PlanetSwap, SystemInvasion, Phoenix },
                new[] { Lyra, Lyra, Orion });
            GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, Phoenix).InstanceId, StarSystemId.Phoenix));
            GameAssert.Accepted(game, new EndTurn(P0));
            GameAssert.Accepted(game, new PlacePlanet(P1, InHand(game, P1, Lyra).InstanceId, StarSystemId.Lyra));
            GameAssert.Accepted(game, new PlacePlanet(P1, InHand(game, P1, Lyra).InstanceId, StarSystemId.Lyra));
            GameAssert.Accepted(game, new PlacePlanet(P1, InHand(game, P1, Orion).InstanceId, StarSystemId.Orion));
            GameAssert.Accepted(game, new EndTurn(P1));
            var lyras = game.ViewFor(P0).Tables[P1].Single(g => g.System == StarSystemId.Lyra).Cards.Select(c => c.InstanceId);
            var orion = game.ViewFor(P0).Tables[P1].Single(g => g.System == StarSystemId.Orion).Cards.Single().InstanceId;
            var phoenix = game.ViewFor(P0).Tables[P0].Single().Cards.Single().InstanceId;

            var moves = game.LegalMoves();

            // Lyra is a Complete System: only System Invasion takes it, naming any of its Planets.
            Assert.AreEqual(orion, moves.PlaysOf(InHand(game, P0, SpySatellite)).OfType<PlaySpySatellite>().Single().PlanetId);
            var swap = moves.PlaysOf(InHand(game, P0, PlanetSwap)).OfType<PlayPlanetSwap>().Single();
            Assert.AreEqual(phoenix, swap.GivenPlanetId);
            Assert.AreEqual(orion, swap.TakenPlanetId);
            CollectionAssert.AreEquivalent(lyras, moves.PlaysOf(InHand(game, P0, SystemInvasion)).OfType<PlaySystemInvasion>().Select(p => p.PlanetId));
        }

        [Test]
        public void LegalMoves_MoveWildcardPlanetsToEveryOtherStarSystemTheyMayGoTo()
        {
            // The Rogue Planet completes Phoenix with the Dual Planet; no other Star System holds a Planet.
            var game = GameWhereP0Holds(PhoenixOrion, Rogue);
            var dual = InHand(game, P0, PhoenixOrion).InstanceId;
            var rogue = InHand(game, P0, Rogue).InstanceId;
            GameAssert.Accepted(game, new PlacePlanet(P0, dual, StarSystemId.Phoenix));
            GameAssert.Accepted(game, new PlacePlanet(P0, rogue, StarSystemId.Phoenix));

            var moves = game.LegalMoves().Commands.OfType<MovePlanet>().ToList();

            Assert.AreEqual(StarSystemId.Orion, moves.Single(m => m.CardId == dual).System);
            Assert.IsNull(moves.Single(m => m.CardId == rogue).System);
        }

        // --- decisions ---

        [Test]
        public void LegalMoves_ForAShieldDecisionAreDecliningOrEachRaiseShieldsInHand()
        {
            var game = GameWhereOpponentsHaveBanked(new[] { Bounty }, new[] { RaiseShields, RaiseShields });
            GameAssert.Accepted(game, new PlayAction(P0, InHand(game, P0, Bounty).InstanceId, P1));

            var moves = game.LegalMoves();

            Assert.AreEqual(1, moves.Commands.OfType<DeclineShields>().Count());
            Assert.AreEqual(2, moves.Commands.OfType<PlayRaiseShields>().Count());
            Assert.AreEqual(3, moves.Commands.Count);
            Assert.IsInstanceOf<PlayRaiseShields>(moves.PlaysOf(InHand(game, P1, RaiseShields, 1)).Single());
        }

        [Test]
        public void LegalMoves_OfTheActivePlayerInAShieldChainLeaveOutRaiseShieldsOnceTheirPlaysAreUsed()
        {
            var game = GameWhereOpponentsHaveBanked(new[] { Money1, Money2, Bounty, RaiseShields }, new[] { RaiseShields });
            GameAssert.Accepted(game, new PlayToVault(P0, InHand(game, P0, Money1).InstanceId));
            GameAssert.Accepted(game, new PlayToVault(P0, InHand(game, P0, Money2).InstanceId));
            GameAssert.Accepted(game, new PlayAction(P0, InHand(game, P0, Bounty).InstanceId, P1));
            GameAssert.Accepted(game, new PlayRaiseShields(P1, InHand(game, P1, RaiseShields).InstanceId));

            var moves = game.LegalMoves();

            Assert.AreEqual(P0, moves.Player);
            Assert.IsInstanceOf<DeclineShields>(moves.Commands.Single());
        }

        [Test]
        public void LegalMoves_ForAPaymentAreThePayableCardsAndTheAmount_WithoutRoguePlanets()
        {
            var game = GameWhere(new[] { Bounty }, new[] { Money1, Money2, Lyra, Rogue });
            GameAssert.Accepted(game, new EndTurn(P0));
            GameAssert.Accepted(game, new PlayToVault(P1, InHand(game, P1, Money1).InstanceId));
            GameAssert.Accepted(game, new PlacePlanet(P1, InHand(game, P1, Lyra).InstanceId, StarSystemId.Lyra));
            GameAssert.Accepted(game, new PlacePlanet(P1, InHand(game, P1, Rogue).InstanceId, null));
            GameAssert.Accepted(game, new EndTurn(P1));
            GameAssert.Accepted(game, new PlayAction(P0, InHand(game, P0, Bounty).InstanceId, P1));
            GameAssert.AcceptedDecline(game);
            var view = game.ViewFor(P1);

            var moves = game.LegalMoves();

            Assert.AreEqual(P1, moves.Player);
            Assert.AreEqual(CoreInfo.BountyAmount, moves.Payment.Amount);
            var lyra = view.Tables[P1].Single(g => g.System == StarSystemId.Lyra).Cards.Single();
            CollectionAssert.AreEquivalent(view.Vaults[P1].Append(lyra), moves.Payment.Cards);
            CollectionAssert.IsEmpty(moves.Commands);
            Assert.IsNull(moves.Discard);
        }

        [Test]
        public void LegalMoves_ForAShieldDecisionOnADemand_NameThePaymentDecliningLeadsTo()
        {
            var game = GameWhere(new[] { Bounty }, new[] { Money1, Lyra, Rogue, RaiseShields });
            GameAssert.Accepted(game, new EndTurn(P0));
            GameAssert.Accepted(game, new PlayToVault(P1, InHand(game, P1, Money1).InstanceId));
            GameAssert.Accepted(game, new PlacePlanet(P1, InHand(game, P1, Lyra).InstanceId, StarSystemId.Lyra));
            GameAssert.Accepted(game, new PlacePlanet(P1, InHand(game, P1, Rogue).InstanceId, null));
            GameAssert.Accepted(game, new EndTurn(P1));
            GameAssert.Accepted(game, new PlayAction(P0, InHand(game, P0, Bounty).InstanceId, P1));
            var view = game.ViewFor(P1);

            var moves = game.LegalMoves();

            Assert.IsNull(moves.Payment);
            Assert.AreEqual(CoreInfo.BountyAmount, moves.PaymentOnDecline.Amount);
            var lyra = view.Tables[P1].Single(g => g.System == StarSystemId.Lyra).Cards.Single();
            CollectionAssert.AreEquivalent(view.Vaults[P1].Append(lyra), moves.PaymentOnDecline.Cards);
        }

        [Test]
        public void LegalMoves_ForAShieldDecisionNameNoPayment_WhenDecliningDemandsNone()
        {
            // Nothing to pay with: the target is asked nothing (Nothing to Pay), so no Shield Decision opens.
            var broke = GameWhere(new[] { Bounty }, new[] { RaiseShields });
            GameAssert.Accepted(broke, new PlayAction(P0, InHand(broke, P0, Bounty).InstanceId, P1));
            Assert.IsNull(broke.PendingDecision);

            // An action that takes Planets.
            var spied = GameWhere(new[] { SpySatellite }, new[] { Orion, Money5 });
            GameAssert.Accepted(spied, new EndTurn(P0));
            GameAssert.Accepted(spied, new PlacePlanet(P1, InHand(spied, P1, Orion).InstanceId, StarSystemId.Orion));
            GameAssert.Accepted(spied, new PlayToVault(P1, InHand(spied, P1, Money5).InstanceId));
            GameAssert.Accepted(spied, new EndTurn(P1));
            var orion = spied.ViewFor(P0).Tables[P1].Single().Cards.Single();
            GameAssert.Accepted(spied, new PlaySpySatellite(P0, InHand(spied, P0, SpySatellite).InstanceId, orion.InstanceId));
            Assert.IsNull(spied.LegalMoves().PaymentOnDecline);

            // The player of a cancelled demand lets it stay cancelled.
            var cancelled = GameWhereOpponentsHaveBanked(new[] { Bounty, RaiseShields, Money5 }, new[] { RaiseShields });
            GameAssert.Accepted(cancelled, new PlayToVault(P0, InHand(cancelled, P0, Money5).InstanceId));
            GameAssert.Accepted(cancelled, new PlayAction(P0, InHand(cancelled, P0, Bounty).InstanceId, P1));
            GameAssert.Accepted(cancelled, new PlayRaiseShields(P1, InHand(cancelled, P1, RaiseShields).InstanceId));
            Assert.IsNull(cancelled.LegalMoves().PaymentOnDecline);

            // Outside a Shield Chain.
            Assert.IsNull(GameWhereP0Holds(Money5).LegalMoves().PaymentOnDecline);
        }

        [Test]
        public void APaymentChoice_AcceptsCardsWorthTheAmount_OrEverythingWhenThatIsWorthLess()
        {
            Card Card(int id, CardDefinition definition) => new Card(id, definition);
            var three = Card(1, Money3);
            var two = Card(2, Money2);
            var draco = Card(3, Draco);

            var choice = new PaymentChoice(new[] { three, two, draco }, 5);
            Assert.AreEqual(9, choice.Value);
            Assert.IsTrue(choice.Accepts(new[] { three, two }));
            Assert.IsTrue(choice.Accepts(new[] { draco, two }));
            Assert.IsFalse(choice.Accepts(new[] { draco }));
            Assert.IsFalse(choice.Accepts(new Card[0]));

            var short_ = new PaymentChoice(new[] { three, two }, 10);
            Assert.AreEqual(5, short_.Value);
            Assert.IsFalse(short_.Accepts(new[] { three }));
            Assert.IsTrue(short_.Accepts(new[] { two, three }));
        }

        [Test]
        public void LegalMoves_ForADiscardAreTheHandAndTheCount()
        {
            var game = GameWhereP0Holds(WarpJump);
            GameAssert.Accepted(game, new PlayAction(P0, InHand(game, P0, WarpJump).InstanceId));
            GameAssert.Accepted(game, new EndTurn(P0, forced: true));
            var decision = (DiscardDecision)game.PendingDecision;

            var moves = game.LegalMoves();

            Assert.AreEqual(decision.Count, moves.Discard.Count);
            CollectionAssert.AreEquivalent(game.ViewFor(P0).Hand, moves.Discard.Cards);
            CollectionAssert.IsEmpty(moves.Commands);
            Assert.IsNull(moves.Payment);
        }

        [Test]
        public void LegalMoves_AfterStealingADualPlanet_AreTheThiefsTurn_WithMovingItToItsOtherStarSystem()
        {
            var game = GameWhere(new[] { SpySatellite }, new[] { PhoenixOrion });
            GameAssert.Accepted(game, new EndTurn(P0));
            GameAssert.Accepted(game, new PlacePlanet(P1, InHand(game, P1, PhoenixOrion).InstanceId, StarSystemId.Orion));
            GameAssert.Accepted(game, new EndTurn(P1));
            var dual = game.ViewFor(P0).Tables[P1].Single().Cards.Single();
            GameAssert.AcceptedUnshielded(game, new PlaySpySatellite(P0, InHand(game, P0, SpySatellite).InstanceId, dual.InstanceId));

            var moves = game.LegalMoves();

            Assert.AreEqual(P0, moves.Player);
            var move = moves.Commands.OfType<MovePlanet>().Single(m => m.CardId == dual.InstanceId);
            Assert.AreEqual(StarSystemId.Phoenix, move.System);
        }

        [Test]
        public void PaymentChoiceFor_AnyPlayer_OffersTheirPayableCards_AndNamesTheCardsOfTheirCompleteSystems()
        {
            var game = GameWhere(new[] { Money1 }, new[] { Lyra, Lyra, Draco, Money5 });
            GameAssert.Accepted(game, new PlayToVault(P0, InHand(game, P0, Money1).InstanceId));
            GameAssert.Accepted(game, new EndTurn(P0));
            foreach (var planet in new[] { Lyra, Lyra })
                GameAssert.Accepted(game, new PlacePlanet(P1, InHand(game, P1, planet).InstanceId, StarSystemId.Lyra));
            GameAssert.Accepted(game, new PlacePlanet(P1, InHand(game, P1, Draco).InstanceId, StarSystemId.Draco));

            var choice = game.PaymentChoiceFor(P1, 3);

            Assert.AreEqual(3, choice.Amount);
            CollectionAssert.AreEquivalent(game.PayableCards(P1).Select(c => c.InstanceId), choice.Cards.Select(c => c.InstanceId));
            CollectionAssert.AreEquivalent(game.ViewFor(P1).Tables[P1].Where(g => g.System == StarSystemId.Lyra).SelectMany(g => g.Cards).Select(c => c.InstanceId),
                choice.CompleteSystemCards.Select(c => c.InstanceId), "Only the Planets of the finished Lyra system: not the lone Draco.");
            Assert.AreEqual(2, choice.CompleteSystemCards.Count);
        }

        // --- the query agrees with Execute ---

        [Test]
        public void EveryLegalMove_OfThousandsOfSteps_IsAcceptedByExecute()
        {
            var failures = new List<string>();
            for (var seed = 1UL; seed <= SeededGameCount; seed++)
            {
                var outcome = Simulation.Play(seed, EveryLegalMoveIsAccepted);
                if (outcome.Failure != null) failures.Add(outcome.Failure);
            }

            Assert.IsEmpty(failures, string.Join("\n", failures.Take(20)));
        }

        /// <summary>
        /// Executes every legal move on its own copy of the game: each command, paying with every payable card, paying
        /// with just enough and discarding the first cards. Returns the first rejection, or null.
        /// </summary>
        private static string EveryLegalMoveIsAccepted(Game game)
        {
            var moves = game.LegalMoves();
            if (moves.Player == null) return null;
            var player = moves.Player.Value;
            var answers = new List<Command>(moves.Commands);
            if (moves.Payment != null)
            {
                answers.Add(new PayDebt(player, moves.Payment.Cards.Select(c => c.InstanceId).ToArray()));
                answers.Add(new PayDebt(player, JustEnough(moves.Payment).ToArray()));
            }
            if (moves.Discard != null)
                answers.Add(new DiscardCards(player, moves.Discard.Cards.Take(moves.Discard.Count).Select(c => c.InstanceId).ToArray()));

            foreach (var answer in answers)
            {
                var result = game.Copy(new Pcg32(1)).Execute(answer);
                if (!result.Accepted) return $"legal move {Simulation.Describe(answer)} was rejected: {result.RejectionReason}";
            }
            return null;
        }

        private static IEnumerable<int> JustEnough(PaymentChoice payment)
        {
            var paid = 0;
            foreach (var card in payment.Cards)
            {
                if (paid >= payment.Amount) yield break;
                paid += card.Definition.CashValue;
                yield return card.InstanceId;
            }
        }

        [Test]
        public void Copy_PlaysOnWithoutChangingTheOriginal()
        {
            var game = GameWhereP0Holds(Lyra, Money3);
            var before = game.ViewFor(P0);

            var copy = game.Copy(new Pcg32(1));
            GameAssert.Accepted(copy, new PlacePlanet(P0, InHand(copy, P0, Lyra).InstanceId, StarSystemId.Lyra));
            GameAssert.Accepted(copy, new EndTurn(P0));

            var after = game.ViewFor(P0);
            CollectionAssert.AreEqual(before.Hand, after.Hand);
            CollectionAssert.IsEmpty(after.Tables[P0]);
            Assert.AreEqual(P0, game.ActivePlayer);
            Assert.AreEqual(before.DrawPileSize, after.DrawPileSize);
        }

        // --- restricting ---

        [Test]
        public void Restrict_KeepsOnlyTheAllowedCommands_AndThePlaysOfEachCard()
        {
            var game = GameWhereP0Holds(Lyra, Money3);
            var lyra = InHand(game, P0, Lyra);
            var moves = game.LegalMoves();

            var restricted = moves.Restrict(c => c is PlacePlanet);

            Assert.IsNotEmpty(restricted.Commands);
            Assert.IsTrue(restricted.Commands.All(c => c is PlacePlanet));
            CollectionAssert.AreEqual(moves.PlaysOf(lyra).OfType<PlacePlanet>(), restricted.PlaysOf(lyra));
            Assert.IsEmpty(restricted.PlaysOf(InHand(game, P0, Money3)));
            Assert.AreEqual(P0, restricted.Player);
        }

        [Test]
        public void Restrict_LeavesThePaymentToChooseAsItIs()
        {
            var game = GameWhereOpponentsHaveBanked(new[] { Bounty }, new[] { Money5 });
            GameAssert.Accepted(game, new PlayAction(P0, InHand(game, P0, Bounty).InstanceId, P1));
            GameAssert.Accepted(game, new DeclineShields(P1));

            var restricted = game.LegalMoves().Restrict(c => false);

            Assert.IsNotNull(restricted.Payment);
            Assert.IsEmpty(restricted.Commands);
        }
    }
}
