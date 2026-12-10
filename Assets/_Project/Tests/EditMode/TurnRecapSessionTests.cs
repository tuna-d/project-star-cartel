using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary>The Turn Recap, "SINCE YOUR TURN": what the opponents did since the viewer's last turn, through the <see cref="HotSeatSession"/>.</summary>
    public class TurnRecapSessionTests
    {
        private static readonly string[] Names = { "Ada", "Vex" };
        private static readonly string[] ThreeNames = { "Ada", "Vex", "Nyra" };

        /// <summary>A Human Player (Ada, P0) with money in the Vault, against an AI Player (Vex) holding a Bounty, on Vex's turn.</summary>
        private static HotSeatSession AdaWithMoneyAgainstVexWithABounty()
        {
            var game = GameWhere(new[] { Money3, Money2 }, new[] { Bounty });
            GameAssert.Accepted(game, new PlayToVault(P0, InHand(game, P0, Money3).InstanceId));
            GameAssert.Accepted(game, new PlayToVault(P0, InHand(game, P0, Money2).InstanceId));
            GameAssert.Accepted(game, new EndTurn(P0));
            return HotSeatSession.Start(game, Names, seats: new[] { SeatKind.HumanPlayer, SeatKind.AIPlayer });
        }

        /// <summary>Plays out Vex's turn, paying Vex's Bounty with the whole Vault, until it is Ada's turn and every event has played.</summary>
        private static void UntilAdasTurn(HotSeatSession session)
        {
            for (var i = 0; i < 60; i++)
            {
                if (session.Screen.EventsToPlay.Count > 0) session.PlaybackFinished();
                else if (session.Screen.ViewerPays)
                {
                    foreach (var vaultCard in session.Screen.Vault.ToArray()) session.ClickCard(vaultCard.InstanceId);
                    session.Confirm();
                }
                else if (session.Screen.WaitingOnAI != null) session.StepAI();
                else return;
            }
            Assert.Fail("Vex's turn was expected to end, so it is Ada's.");
        }

        [Test]
        public void AtTheViewersTurnStart_TheRecapListsTheOpponentsMoves_IncludingThoseAgainstTheViewer()
        {
            var session = AdaWithMoneyAgainstVexWithABounty();

            UntilAdasTurn(session);

            var recap = session.Screen.TurnRecap;
            Assert.IsNotNull(recap);
            Assert.AreEqual("SINCE YOUR TURN", TurnRecap.Title);
            Assert.AreEqual(Crystals.ToTmp("Vex · Bounty → you · you paid 3 Cr and 2 Cr, emptying your Vault"), recap.Lines[0]);
            Assert.IsTrue(recap.Lines.All(line => line.StartsWith("Vex · ")), "Only opponents' moves are listed.");
            Assert.AreEqual(0, recap.MoreCount);
        }

        [Test]
        public void WhileAnOpponentIsStillMoving_ThereIsNoRecap()
        {
            var session = AdaWithMoneyAgainstVexWithABounty();

            Assert.IsNull(session.Screen.TurnRecap);
            session.StepAI();
            Assert.IsNull(session.Screen.TurnRecap);
        }

        [Test]
        public void TheRecapDoesNotReplayTheViewersOwnMoves()
        {
            var session = AdaWithMoneyAgainstVexWithABounty();
            UntilAdasTurn(session);

            Assert.IsFalse(session.Screen.TurnRecap.Lines.Any(line => line.StartsWith("Ada")));
        }

        [Test]
        public void TheRecapOpensOnTheViewersTurnOnly_AndIsGoneOnceTheViewerPlays()
        {
            var session = AdaWithMoneyAgainstVexWithABounty();
            UntilAdasTurn(session);
            Assert.IsNotNull(session.Screen.TurnRecap);

            session.DropCard(session.Screen.View.Hand.First().InstanceId, DropZone.Vault);
            session.PlaybackFinished();

            Assert.IsNull(session.Screen.TurnRecap, "The first play closes the recap.");
        }

        [Test]
        public void DismissTurnRecap_ClosesItUntilTheViewersNextTurn()
        {
            var session = AdaWithMoneyAgainstVexWithABounty();
            UntilAdasTurn(session);

            session.DismissTurnRecap();

            Assert.IsNull(session.Screen.TurnRecap);
            session.PlaybackFinished();
            Assert.IsNull(session.Screen.TurnRecap, "It stays closed for the rest of the turn.");
        }

        [Test]
        public void SelectingAHandCard_ClosesTheRecapForTheRestOfTheTurn()
        {
            var session = AdaWithMoneyAgainstVexWithABounty();
            UntilAdasTurn(session);
            Assert.IsNotNull(session.Screen.TurnRecap);

            session.SelectCard(session.Screen.SelectableCards.First());
            Assert.IsNull(session.Screen.TurnRecap, "Selecting a hand card closes the recap.");

            session.Cancel();
            Assert.IsNull(session.Screen.TurnRecap, "It does not come back when the card is put down.");
        }

        [Test]
        public void PickingUpAHandCard_ClosesTheRecap()
        {
            var session = AdaWithMoneyAgainstVexWithABounty();
            UntilAdasTurn(session);

            session.DismissTurnRecap();

            Assert.IsNull(session.Screen.TurnRecap);
        }

        [Test]
        public void ASettingsRoundTrip_DoesNotReopenAClosedRecap()
        {
            var session = AdaWithMoneyAgainstVexWithABounty();
            UntilAdasTurn(session);
            session.DismissTurnRecap();

            session.ActionSummaryOn = false;
            session.ActionSummaryOn = true;

            Assert.IsNull(session.Screen.TurnRecap);
        }

        [Test]
        public void WithActionSummaryOff_ThereIsNoRecap()
        {
            var session = AdaWithMoneyAgainstVexWithABounty();
            session.ActionSummaryOn = false;

            UntilAdasTurn(session);

            Assert.IsNull(session.Screen.TurnRecap);
        }

        [Test]
        public void InTheSpectatorView_ThereIsNoRecap()
        {
            var session = HotSeatSession.Start(Game.Create(3, 7UL, 0), seats: new[] { SeatKind.AIPlayer, SeatKind.AIPlayer, SeatKind.AIPlayer });

            for (var i = 0; i < 40; i++)
            {
                Assert.IsNull(session.Screen.TurnRecap);
                if (session.Screen.EventsToPlay.Count > 0) session.PlaybackFinished();
                else session.StepAI();
            }
        }

        [Test]
        public void TheStartingPlayer_HasNoRecapOnTheFirstTurn()
        {
            var session = HotSeatSession.Start(2, 7UL, seats: new[] { SeatKind.HumanPlayer, SeatKind.AIPlayer });
            session.PlaybackFinished();

            Assert.IsNull(session.Screen.TurnRecap);
        }

        [Test]
        public void ANonStartingPlayer_GetsARecapOfTheMovesSinceTheGameStarted()
        {
            var session = HotSeatSession.Start(2, 7UL, Names, seats: new[] { SeatKind.HumanPlayer, SeatKind.AIPlayer }, startingPlayer: 1);
            for (var i = 0; i < 60 && session.Screen.WaitingOnAI != null; i++)
            {
                if (session.Screen.EventsToPlay.Count > 0) session.PlaybackFinished();
                else session.StepAI();
            }
            session.PlaybackFinished();

            Assert.IsNull(session.Screen.WaitingOnAI);
            var recap = session.Screen.TurnRecap;
            Assert.IsNotNull(recap, "Vex took the first turn, so Ada has something to catch up on.");
            Assert.IsTrue(recap.Lines.All(line => line.StartsWith("Vex · ")));
        }

        [Test]
        public void ARecapWithNoOpponentMove_DoesNotOpen()
        {
            var session = HotSeatSession.Start(2, 7UL, openHands: true);
            session.PlaybackFinished();
            session.EndTurn();
            session.PlaybackFinished();

            session.EndTurn();
            session.PlaybackFinished();

            Assert.IsNull(session.Screen.TurnRecap, "Player 2 played nothing since Player 1's last turn.");
        }

        [Test]
        public void MoreThanFiveMoves_ShowTheFirstFiveAndTheFurtherCount()
        {
            var session = HotSeatSession.Start(GameWhere(new CardDefinition[0], new CardDefinition[0], new CardDefinition[0]), ThreeNames, openHands: true);
            session.EndTurn();
            session.PlaybackFinished();
            PlayThreeCardsToTheVault(session);
            session.EndTurn();
            session.PlaybackFinished();
            PlayThreeCardsToTheVault(session);
            session.EndTurn();
            session.PlaybackFinished();

            var recap = session.Screen.TurnRecap;
            Assert.IsNotNull(recap);
            Assert.AreEqual(5, recap.Lines.Count);
            Assert.AreEqual(1, recap.MoreCount);
            Assert.IsTrue(recap.Lines.Take(3).All(line => line.StartsWith("Vex · ")), "Oldest first: Vex moved before Nyra.");
            Assert.IsTrue(recap.Lines.Skip(3).All(line => line.StartsWith("Nyra · ")));
        }

        private static void PlayThreeCardsToTheVault(HotSeatSession session)
        {
            for (var i = 0; i < 3; i++)
            {
                session.DropCard(session.Screen.View.Hand.First(c => c.Definition.Kind == CardKind.Money).InstanceId, DropZone.Vault);
                session.PlaybackFinished();
            }
        }

        [Test]
        public void AtAFivePlayerTable_WarpJumpsOnlyFillSpareLines()
        {
            var game = FullDeckGameWhere(new CardDefinition[0], new[] { WarpJump, Money2, Money3 }, new[] { Money3, WarpJump },
                new[] { Money5 }, new[] { Money2 });
            var session = HotSeatSession.Start(game, new[] { "Ada", "Vex", "Nyra", "Korr", "Sol" }, openHands: true);

            void Drop(CardDefinition definition, DropZone zone)
            {
                session.DropCard(InHand(game, session.Screen.Viewer, definition).InstanceId, zone);
                session.PlaybackFinished();
            }

            void EndTurn()
            {
                session.EndTurn();
                session.PlaybackFinished();
            }

            session.PlaybackFinished();
            EndTurn();
            Drop(WarpJump, DropZone.PlayedPile);
            Drop(Money2, DropZone.Vault);
            Drop(Money3, DropZone.Vault);
            EndTurn();
            Drop(Money3, DropZone.Vault);
            Drop(WarpJump, DropZone.PlayedPile);
            EndTurn();
            Drop(Money5, DropZone.Vault);
            EndTurn();
            Drop(Money2, DropZone.Vault);
            EndTurn();

            var recap = session.Screen.TurnRecap;
            CollectionAssert.AreEqual(new[]
            {
                Crystals.ToTmp("Vex · put 2 Cr in the Vault"),
                Crystals.ToTmp("Vex · put 3 Cr in the Vault"),
                Crystals.ToTmp("Nyra · put 3 Cr in the Vault"),
                Crystals.ToTmp("Korr · put 5 Cr in the Vault"),
                Crystals.ToTmp("Sol · put 2 Cr in the Vault")
            }, recap.Lines);
            Assert.AreEqual(2, recap.MoreCount);
        }

        [Test]
        public void AReshuffleAtTheViewersTurnStart_AddsALineAfterTheOpponentsMove()
        {
            var game = GameWhereP0Holds(14, Bounty);
            var session = HotSeatSession.Start(game, Names, openHands: true);
            session.DropCard(InHand(game, P0, Bounty).InstanceId, DropZone.PlayedPile);
            session.SelectPlayer(P1);
            session.Confirm();
            session.PlaybackFinished();
            session.EndTurn();
            session.PlaybackFinished();
            session.DropCard(session.Screen.Hand.First().InstanceId, DropZone.Vault);
            session.PlaybackFinished();
            session.EndTurn();
            session.PlaybackFinished();

            CollectionAssert.AreEqual(new[]
            {
                Crystals.ToTmp("Vex · put 1 Cr in the Vault"),
                "The Played Pile was reshuffled into the deck"
            }, session.Screen.TurnRecap.Lines);
        }

        [TestCase(1)]
        [TestCase(3)]
        public void AtAFivePlayerTable_RecapPrioritizesTheOldestMovesAgainstTheViewer(int bountiesPerAttacker)
        {
            var bounties = Enumerable.Repeat(Bounty, bountiesPerAttacker).ToArray();
            var session = HotSeatSession.Start(GameWhere(new CardDefinition[0], new CardDefinition[0],
                new CardDefinition[0], bounties, bounties), new[] { "Ada", "Vex", "Nyra", "Korr", "Sol" }, openHands: true);
            session.PlaybackFinished();
            session.EndTurn();
            session.PlaybackFinished();
            for (var i = 0; i < 2; i++)
            {
                PlayThreeCardsToTheVault(session);
                session.EndTurn();
                session.PlaybackFinished();
            }

            for (var i = 0; i < 2; i++)
            {
                foreach (var card in session.Screen.Hand.Where(c => c.Definition == Bounty).ToArray())
                {
                    session.DropCard(card.InstanceId, DropZone.PlayedPile);
                    session.SelectPlayer(P0);
                    session.Confirm();
                    session.PlaybackFinished();
                }
                session.EndTurn();
                session.PlaybackFinished();
            }

            Assert.AreEqual(P0, session.Screen.Viewer);
            var recap = session.Screen.TurnRecap;
            var hit = " · Bounty → you · you had nothing to pay";
            var banked = Crystals.ToTmp("Vex · put 1 Cr in the Vault");
            var expected = bountiesPerAttacker == 1
                ? new[] { banked, banked, banked, "Korr" + hit, "Sol" + hit }
                : new[] { "Korr" + hit, "Korr" + hit, "Korr" + hit, "Sol" + hit, "Sol" + hit };
            CollectionAssert.AreEqual(expected, recap.Lines);
            Assert.AreEqual(6 + 2 * bountiesPerAttacker - 5, recap.MoreCount);
        }

        [Test]
        public void RoguePlanetPlacements_AreNamedInTheRecapAndLastMoveTag()
        {
            var aquila = new CardDefinition("planet.aquila", CardKind.Planet, 2, new[] { StarSystemId.Aquila });
            var game = GameWhere(new CardDefinition[0], new[] { aquila, Rogue, Rogue });
            var session = HotSeatSession.Start(game, Names, openHands: true);
            session.PlaybackFinished();
            session.EndTurn();
            session.PlaybackFinished();
            session.DropCard(InHand(game, P1, Rogue).InstanceId, DropZone.Table);
            session.PlaybackFinished();
            session.DropCard(InHand(game, P1, aquila).InstanceId, DropZone.Table);
            session.PlaybackFinished();
            session.DropCard(InHand(game, P1, Rogue).InstanceId, DropZone.OfPlanetGroup(StarSystemId.Aquila));
            session.PlaybackFinished();
            session.EndTurn();
            session.PlaybackFinished();

            CollectionAssert.AreEqual(new[] { "Vex · placed a Rogue Planet, unassigned", "Vex · placed Aquila",
                "Vex · placed a Rogue Planet in Aquila" }, session.Screen.TurnRecap.Lines);
            Assert.AreEqual("PLACED A ROGUE PLANET IN AQUILA", session.Screen.Opponents.Single().LastMoveTag);
        }

        [Test]
        public void InAHotSeatGame_EachHumanPlayerGetsTheirOwnRecapAfterTheHandoffScreen()
        {
            var session = HotSeatSession.Start(GameWhere(new CardDefinition[0], new CardDefinition[0], new CardDefinition[0]), ThreeNames);
            session.ConfirmHandoff();
            session.DropCard(session.Screen.View.Hand.First(c => c.Definition.Kind == CardKind.Money).InstanceId, DropZone.Vault);
            session.PlaybackFinished();
            session.EndTurn();

            Assert.IsTrue(session.Screen.ShowsHandoffScreen);
            Assert.IsNull(session.Screen.TurnRecap, "The Handoff Screen hides the game.");
            session.ConfirmHandoff();
            session.PlaybackFinished();

            Assert.AreEqual(P1, session.Screen.Viewer);
            var recap = session.Screen.TurnRecap;
            Assert.IsNotNull(recap, "Player 2 sees what Player 1 did.");
            Assert.AreEqual(1, recap.Lines.Count);
            StringAssert.StartsWith("Ada · ", recap.Lines[0]);
        }

        [Test]
        public void InAHotSeatGame_TheRecapCoversTheMovesSinceThePlayersOwnLastTurn()
        {
            var session = HotSeatSession.Start(GameWhere(new CardDefinition[0], new CardDefinition[0]), Names);
            session.ConfirmHandoff();
            session.DropCard(session.Screen.View.Hand.First(c => c.Definition.Kind == CardKind.Money).InstanceId, DropZone.Vault);
            session.PlaybackFinished();
            session.EndTurn();
            session.ConfirmHandoff();
            session.PlaybackFinished();
            session.DismissTurnRecap();
            session.DropCard(session.Screen.View.Hand.First(c => c.Definition.Kind == CardKind.Money).InstanceId, DropZone.Vault);
            session.PlaybackFinished();
            session.EndTurn();
            session.ConfirmHandoff();
            session.PlaybackFinished();

            Assert.AreEqual(P0, session.Screen.Viewer);
            var recap = session.Screen.TurnRecap;
            Assert.AreEqual(1, recap.Lines.Count, "Only Vex's move since Ada's last turn; Ada's own earlier move is not repeated.");
            StringAssert.StartsWith("Vex · ", recap.Lines[0]);
        }
    }
}
