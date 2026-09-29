using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;

namespace StarCartel.Tests
{
    public class PlayCardTests
    {
        private static readonly PlayerId P0 = new PlayerId(0);
        private static readonly PlayerId P1 = new PlayerId(1);

        private static readonly CardDefinition Money3 = new CardDefinition("money.3", CardKind.Money, 3);
        private static readonly CardDefinition Bounty = new CardDefinition("action.bounty", CardKind.Action, 3, null, ActionType.Bounty);
        private static readonly CardDefinition Regional = new CardDefinition("tax.regional.draco-andromeda", CardKind.RegionalTaxLevy, 1, new[] { StarSystemId.Draco, StarSystemId.Andromeda });
        private static readonly CardDefinition Universal = new CardDefinition("tax.universal", CardKind.UniversalTaxLevy, 3);
        private static readonly CardDefinition Lyra = new CardDefinition("planet.lyra", CardKind.Planet, 1, new[] { StarSystemId.Lyra });
        private static readonly CardDefinition Draco = new CardDefinition("planet.draco", CardKind.Planet, 4, new[] { StarSystemId.Draco });
        private static readonly CardDefinition CygnusLyra = new CardDefinition("dual.cygnus-lyra", CardKind.DualPlanet, 1, new[] { StarSystemId.Cygnus, StarSystemId.Lyra });
        private static readonly CardDefinition Rogue = new CardDefinition("rogue.planet", CardKind.RoguePlanet, 0);

        // With two players, P0 is dealt deck positions 0, 2, 4, 6, 8 and draws 10 and 11 at the start of the first turn.
        private static readonly int[] P0Positions = { 0, 2, 4, 6, 8, 10, 11 };

        /// <summary>A two-player game in which P0 opens their first turn holding <paramref name="cards"/> (plus filler Money).</summary>
        private static Game GameWhereP0Holds(params CardDefinition[] cards)
        {
            var deck = Enumerable.Range(0, 40).Select(i => new CardDefinition($"t{i}", CardKind.Money, 1)).ToList();
            for (var i = 0; i < cards.Length; i++) deck[P0Positions[i]] = cards[i];
            return Game.Create(2, deck, new Pcg32(1));
        }

        private static Card InHand(Game game, PlayerId player, CardDefinition definition, int skip = 0) =>
            game.ViewFor(player).Hand.Where(c => c.Definition == definition).Skip(skip).First();

        // --- Vault ---

        [Test]
        public void PlayToVault_MoneyActionAndTaxLevies_GoToTheVaultAsCash()
        {
            var game = GameWhereP0Holds(Money3, Bounty, Regional, Universal);

            var played = new[] { InHand(game, P0, Money3), InHand(game, P0, Bounty), InHand(game, P0, Regional) };
            foreach (var card in played) GameAssert.Accepted(game, new PlayToVault(P0, card.InstanceId));

            var view = game.ViewFor(P0);
            CollectionAssert.AreEqual(played, view.Vaults[P0]);
            CollectionAssert.IsEmpty(view.Hand.Intersect(played));
            Assert.AreEqual(3 + 3 + 1, view.VaultValue(P0));

            // Only 3 plays per turn: the Universal Tax Levy waits for P0's next turn.
            GameAssert.Accepted(game, new EndTurn(P0));
            GameAssert.Accepted(game, new EndTurn(P1));
            var universal = InHand(game, P0, Universal);
            GameAssert.Accepted(game, new PlayToVault(P0, universal.InstanceId));
            Assert.AreEqual(3 + 3 + 1 + 3, game.ViewFor(P0).VaultValue(P0));
        }

        [Test]
        public void PlayToVault_EmitsAnEventDescribingThePlay()
        {
            var game = GameWhereP0Holds(Money3);
            var card = InHand(game, P0, Money3);

            var played = (CardPlayedToVault)GameAssert.Accepted(game, new PlayToVault(P0, card.InstanceId)).Events.Single();

            Assert.AreEqual(P0, played.Player);
            Assert.AreSame(card, played.Card);
        }

        [Test]
        public void PlayToVault_PlanetsOfAnyKind_AreRejected()
        {
            var game = GameWhereP0Holds(Lyra, CygnusLyra, Rogue);
            GameAssert.RejectedWithoutChange(game, new PlayToVault(P0, InHand(game, P0, Lyra).InstanceId));
            GameAssert.RejectedWithoutChange(game, new PlayToVault(P0, InHand(game, P0, CygnusLyra).InstanceId));
            GameAssert.RejectedWithoutChange(game, new PlayToVault(P0, InHand(game, P0, Rogue).InstanceId));
        }

        // --- placing Planets ---

        [Test]
        public void PlacePlanet_GoesIntoItsStarSystem()
        {
            var game = GameWhereP0Holds(Lyra);
            var card = InHand(game, P0, Lyra);

            var placed = (PlanetPlaced)GameAssert.Accepted(game, new PlacePlanet(P0, card.InstanceId, StarSystemId.Lyra)).Events.Single();

            Assert.AreEqual(P0, placed.Player);
            Assert.AreSame(card, placed.Card);
            Assert.AreEqual(StarSystemId.Lyra, placed.System);
            var group = game.ViewFor(P1).Tables[P0].Single();
            Assert.AreEqual(StarSystemId.Lyra, group.System);
            CollectionAssert.AreEqual(new[] { card }, group.Cards);
            Assert.IsFalse(group.IsComplete);
            CollectionAssert.DoesNotContain(game.ViewFor(P0).Hand, card);
        }

        [Test]
        public void PlacePlanet_IntoAnotherStarSystem_IsRejected()
        {
            var game = GameWhereP0Holds(Lyra);
            GameAssert.RejectedWithoutChange(game, new PlacePlanet(P0, InHand(game, P0, Lyra).InstanceId, StarSystemId.Draco));
        }

        [TestCase(StarSystemId.Cygnus)]
        [TestCase(StarSystemId.Lyra)]
        public void PlacePlanet_DualPlanet_GoesIntoEitherOfItsSystems(StarSystemId system)
        {
            var game = GameWhereP0Holds(CygnusLyra);
            GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, CygnusLyra).InstanceId, system));
            Assert.AreEqual(system, game.ViewFor(P0).Tables[P0].Single().System);
        }

        [Test]
        public void PlacePlanet_DualPlanetIntoAThirdSystem_IsRejected()
        {
            var game = GameWhereP0Holds(CygnusLyra);
            GameAssert.RejectedWithoutChange(game, new PlacePlanet(P0, InHand(game, P0, CygnusLyra).InstanceId, StarSystemId.Orion));
        }

        [Test]
        public void PlacePlanet_RoguePlanet_GoesIntoAnyStarSystem([Values] StarSystemId system)
        {
            var game = GameWhereP0Holds(Rogue);
            GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, Rogue).InstanceId, system));
            Assert.AreEqual(system, game.ViewFor(P0).Tables[P0].Single().System);
        }

        [Test]
        public void PlacePlanet_NonPlanetCards_AreRejected()
        {
            var game = GameWhereP0Holds(Money3, Bounty, Regional);
            GameAssert.RejectedWithoutChange(game, new PlacePlanet(P0, InHand(game, P0, Money3).InstanceId, StarSystemId.Lyra));
            GameAssert.RejectedWithoutChange(game, new PlacePlanet(P0, InHand(game, P0, Bounty).InstanceId, StarSystemId.Lyra));
            GameAssert.RejectedWithoutChange(game, new PlacePlanet(P0, InHand(game, P0, Regional).InstanceId, StarSystemId.Draco));
        }

        [Test]
        public void PlacePlanets_UpToTheSystemSize_MakeACompleteSystem()
        {
            var game = GameWhereP0Holds(Lyra, CygnusLyra);
            GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, Lyra).InstanceId, StarSystemId.Lyra));
            GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, CygnusLyra).InstanceId, StarSystemId.Lyra));

            var group = game.ViewFor(P0).Tables[P0].Single();
            Assert.AreEqual(2, group.Cards.Count);
            Assert.IsTrue(group.IsComplete);
        }

        [Test]
        public void PlacePlanet_BeyondTheSystemSize_StartsASecondGroup()
        {
            var game = GameWhereP0Holds(Lyra, Lyra, Lyra);
            GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, Lyra, 0).InstanceId, StarSystemId.Lyra));
            GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, Lyra, 0).InstanceId, StarSystemId.Lyra));
            GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, Lyra, 0).InstanceId, StarSystemId.Lyra));

            var groups = game.ViewFor(P0).Tables[P0];
            Assert.AreEqual(2, groups.Count);
            Assert.IsTrue(groups.All(g => g.System == StarSystemId.Lyra));
            Assert.AreEqual(2, groups[0].Cards.Count);
            Assert.IsTrue(groups[0].IsComplete);
            Assert.AreEqual(1, groups[1].Cards.Count);
            Assert.IsFalse(groups[1].IsComplete);
        }

        // --- moving wild Planets ---

        [Test]
        public void MovePlanet_DualPlanet_MovesToItsOtherSystemWithoutUsingAPlay()
        {
            var game = GameWhereP0Holds(CygnusLyra);
            var card = InHand(game, P0, CygnusLyra);
            GameAssert.Accepted(game, new PlacePlanet(P0, card.InstanceId, StarSystemId.Cygnus));

            var moved = (PlanetMoved)GameAssert.Accepted(game, new MovePlanet(P0, card.InstanceId, StarSystemId.Lyra)).Events.Single();

            Assert.AreEqual(P0, moved.Player);
            Assert.AreSame(card, moved.Card);
            Assert.AreEqual(StarSystemId.Cygnus, moved.From);
            Assert.AreEqual(StarSystemId.Lyra, moved.To);
            var group = game.ViewFor(P0).Tables[P0].Single();
            Assert.AreEqual(StarSystemId.Lyra, group.System);
            Assert.AreEqual(1, game.ViewFor(P0).PlaysThisTurn);
        }

        [Test]
        public void MovePlanet_RoguePlanet_JoinsAnExistingGroupAndCanCompleteIt()
        {
            var game = GameWhereP0Holds(Lyra, Rogue);
            var lyra = InHand(game, P0, Lyra);
            var rogue = InHand(game, P0, Rogue);
            GameAssert.Accepted(game, new PlacePlanet(P0, lyra.InstanceId, StarSystemId.Lyra));
            GameAssert.Accepted(game, new PlacePlanet(P0, rogue.InstanceId, StarSystemId.Orion));

            GameAssert.Accepted(game, new MovePlanet(P0, rogue.InstanceId, StarSystemId.Lyra));

            var group = game.ViewFor(P0).Tables[P0].Single();
            CollectionAssert.AreEqual(new[] { lyra, rogue }, group.Cards);
            Assert.IsTrue(group.IsComplete);
        }

        [Test]
        public void MovePlanet_ToAnInvalidOrTheSameSystem_IsRejected()
        {
            var game = GameWhereP0Holds(CygnusLyra);
            var card = InHand(game, P0, CygnusLyra);
            GameAssert.Accepted(game, new PlacePlanet(P0, card.InstanceId, StarSystemId.Cygnus));

            GameAssert.RejectedWithoutChange(game, new MovePlanet(P0, card.InstanceId, StarSystemId.Draco));
            GameAssert.RejectedWithoutChange(game, new MovePlanet(P0, card.InstanceId, StarSystemId.Cygnus));
        }

        [Test]
        public void MovePlanet_APlainPlanetOrACardNotOnYourTable_IsRejected()
        {
            var game = GameWhereP0Holds(Lyra, CygnusLyra);
            var lyra = InHand(game, P0, Lyra);
            GameAssert.Accepted(game, new PlacePlanet(P0, lyra.InstanceId, StarSystemId.Lyra));

            GameAssert.RejectedWithoutChange(game, new MovePlanet(P0, lyra.InstanceId, StarSystemId.Cygnus));
            GameAssert.RejectedWithoutChange(game, new MovePlanet(P0, InHand(game, P0, CygnusLyra).InstanceId, StarSystemId.Cygnus));
        }

        [Test]
        public void MovePlanet_OutsideTheOwnersTurn_IsRejected()
        {
            var game = GameWhereP0Holds(CygnusLyra);
            var card = InHand(game, P0, CygnusLyra);
            GameAssert.Accepted(game, new PlacePlanet(P0, card.InstanceId, StarSystemId.Cygnus));
            GameAssert.Accepted(game, new EndTurn(P0));

            GameAssert.RejectedWithoutChange(game, new MovePlanet(P0, card.InstanceId, StarSystemId.Lyra));
        }

        [Test]
        public void MovePlanet_AfterThreePlays_IsStillAllowed()
        {
            var game = GameWhereP0Holds(CygnusLyra, Money3, Money3);
            var card = InHand(game, P0, CygnusLyra);
            GameAssert.Accepted(game, new PlacePlanet(P0, card.InstanceId, StarSystemId.Cygnus));
            GameAssert.Accepted(game, new PlayToVault(P0, InHand(game, P0, Money3).InstanceId));
            GameAssert.Accepted(game, new PlayToVault(P0, InHand(game, P0, Money3).InstanceId));

            GameAssert.Accepted(game, new MovePlanet(P0, card.InstanceId, StarSystemId.Lyra));
            Assert.AreEqual(3, game.ViewFor(P0).PlaysThisTurn);
        }

        [Test]
        public void MovePlanet_OutOfACompleteSystem_RegroupsTheRestSoNoPlanetIsStranded()
        {
            var game = GameWhereP0Holds(Lyra, CygnusLyra, Lyra);
            var first = InHand(game, P0, Lyra, 0);
            var second = InHand(game, P0, Lyra, 1);
            var dual = InHand(game, P0, CygnusLyra);
            GameAssert.Accepted(game, new PlacePlanet(P0, first.InstanceId, StarSystemId.Lyra));
            GameAssert.Accepted(game, new PlacePlanet(P0, dual.InstanceId, StarSystemId.Lyra));
            GameAssert.Accepted(game, new PlacePlanet(P0, second.InstanceId, StarSystemId.Lyra));
            Assert.AreEqual(2, game.ViewFor(P0).Tables[P0].Count);

            GameAssert.Accepted(game, new MovePlanet(P0, dual.InstanceId, StarSystemId.Cygnus));

            var groups = game.ViewFor(P0).Tables[P0];
            Assert.AreEqual(2, groups.Count);
            Assert.AreEqual(StarSystemId.Lyra, groups[0].System);
            CollectionAssert.AreEqual(new[] { first, second }, groups[0].Cards);
            Assert.IsTrue(groups[0].IsComplete);
            Assert.AreEqual(StarSystemId.Cygnus, groups[1].System);
        }

        // --- play limit and turn rules ---

        [Test]
        public void Plays_AtMostThreePerTurn_TheFourthIsRejected()
        {
            var game = GameWhereP0Holds(Money3, Money3, Money3, Money3);
            for (var i = 0; i < CoreInfo.MaxPlaysPerTurn; i++)
                GameAssert.Accepted(game, new PlayToVault(P0, InHand(game, P0, Money3).InstanceId));
            Assert.AreEqual(3, game.ViewFor(P0).PlaysThisTurn);

            GameAssert.RejectedWithoutChange(game, new PlayToVault(P0, InHand(game, P0, Money3).InstanceId));
        }

        [Test]
        public void Plays_PlanetsCountTowardsTheLimit()
        {
            var game = GameWhereP0Holds(Lyra, Lyra, Draco, Money3);
            GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, Lyra, 0).InstanceId, StarSystemId.Lyra));
            GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, Lyra, 0).InstanceId, StarSystemId.Lyra));
            GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, Draco).InstanceId, StarSystemId.Draco));

            GameAssert.RejectedWithoutChange(game, new PlayToVault(P0, InHand(game, P0, Money3).InstanceId));
        }

        [Test]
        public void Plays_CounterResetsWhenTheNextTurnStarts()
        {
            var game = GameWhereP0Holds(Money3);
            GameAssert.Accepted(game, new PlayToVault(P0, InHand(game, P0, Money3).InstanceId));
            GameAssert.Accepted(game, new EndTurn(P0));

            Assert.AreEqual(0, game.ViewFor(P1).PlaysThisTurn);
            GameAssert.Accepted(game, new PlayToVault(P1, game.ViewFor(P1).Hand[0].InstanceId));
            Assert.AreEqual(1, game.ViewFor(P1).PlaysThisTurn);
        }

        [Test]
        public void Play_OnSomeoneElsesTurn_IsRejected()
        {
            var game = GameWhereP0Holds();
            GameAssert.RejectedWithoutChange(game, new PlayToVault(P1, game.ViewFor(P1).Hand[0].InstanceId));
        }

        [Test]
        public void Play_CardNotInHand_IsRejected()
        {
            var game = GameWhereP0Holds();
            GameAssert.RejectedWithoutChange(game, new PlayToVault(P0, game.ViewFor(P1).Hand[0].InstanceId));
            GameAssert.RejectedWithoutChange(game, new PlacePlanet(P0, 999, StarSystemId.Lyra));
        }

        [Test]
        public void Play_WhileADiscardIsPending_IsRejected()
        {
            // P0 places one of 7 cards, P1 draws to 7, P0 draws to 8 and must discard 1 at the end of the turn.
            var game = GameWhereP0Holds(Lyra, CygnusLyra);
            var dual = InHand(game, P0, CygnusLyra);
            GameAssert.Accepted(game, new PlacePlanet(P0, dual.InstanceId, StarSystemId.Cygnus));
            GameAssert.Accepted(game, new EndTurn(P0));
            GameAssert.Accepted(game, new EndTurn(P1));
            GameAssert.Accepted(game, new EndTurn(P0));
            Assert.IsInstanceOf<DiscardDecision>(game.PendingDecision);

            GameAssert.RejectedWithoutChange(game, new PlacePlanet(P0, InHand(game, P0, Lyra).InstanceId, StarSystemId.Lyra));
            GameAssert.RejectedWithoutChange(game, new MovePlanet(P0, dual.InstanceId, StarSystemId.Lyra));
        }

        // --- player view ---

        [Test]
        public void View_ShowsEveryPlayersTableAndVault()
        {
            var game = GameWhereP0Holds(Money3, Lyra);
            var money = InHand(game, P0, Money3);
            var lyra = InHand(game, P0, Lyra);
            GameAssert.Accepted(game, new PlayToVault(P0, money.InstanceId));
            GameAssert.Accepted(game, new PlacePlanet(P0, lyra.InstanceId, StarSystemId.Lyra));

            var view = game.ViewFor(P1);

            CollectionAssert.AreEqual(new[] { money }, view.Vaults[P0]);
            CollectionAssert.AreEqual(new[] { lyra }, view.Tables[P0].Single().Cards);
            CollectionAssert.IsEmpty(view.Vaults[P1]);
            CollectionAssert.IsEmpty(view.Tables[P1]);
            Assert.AreEqual(3, view.VaultValue(P0));
        }

        [Test]
        public void View_IsASnapshotThatLaterPlaysDoNotChange()
        {
            var game = GameWhereP0Holds(Lyra, CygnusLyra);
            GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, Lyra).InstanceId, StarSystemId.Lyra));
            var before = game.ViewFor(P0);

            GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, CygnusLyra).InstanceId, StarSystemId.Lyra));

            Assert.AreEqual(1, before.Tables[P0].Single().Cards.Count);
            Assert.IsFalse(before.Tables[P0].Single().IsComplete);
            Assert.AreEqual(1, before.PlaysThisTurn);
        }
    }
}
