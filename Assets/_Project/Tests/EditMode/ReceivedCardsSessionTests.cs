using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary>
    /// What the viewer receives from a Payment Ledger stays off their Holo Floor and out of their Vault while the Ledger is
    /// open: the screen states the Floor and Vault without those cards (and the column parts they bring), and the Floor and
    /// Vault as they are once the cards have landed separately, for the screen to draw when the Ledger closes.
    /// </summary>
    public class ReceivedCardsSessionTests
    {
        private static readonly CardDefinition[] Nothing = new CardDefinition[0];

        /// <summary>
        /// P0 (the Human viewer) holds a Bounty on their second turn; the AI Player P1 has put a 3 Cr in their Vault and
        /// placed a Draco Planet, so a Bounty leaves them to pay with both. P0 has nothing on their Table.
        /// </summary>
        private static HotSeatSession BountyAgainstAI(params CardDefinition[] p0Planets) => BountyAgainstAI(p0Planets, SeatKind.AIPlayer);

        private static HotSeatSession BountyAgainstAI(CardDefinition[] p0Planets, SeatKind opponent)
        {
            var game = GameWhere(new[]
            {
                p0Planets.Concat(new[] { Bounty }).ToArray(),
                new[] { Money3, Draco },
            });
            foreach (var planet in p0Planets)
                GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, planet).InstanceId, planet.Systems[0]));
            GameAssert.Accepted(game, new EndTurn(P0));
            GameAssert.Accepted(game, new PlayToVault(P1, InHand(game, P1, Money3).InstanceId));
            GameAssert.Accepted(game, new PlacePlanet(P1, InHand(game, P1, Draco).InstanceId, StarSystemId.Draco));
            GameAssert.Accepted(game, new EndTurn(P1));
            var session = HotSeatSession.Start(game, openHands: true, seats: new[] { SeatKind.HumanPlayer, opponent });
            session.PlaybackFinished();
            return session;
        }

        private static void Charge(HotSeatSession session)
        {
            session.SelectCard(session.Screen.View.Hand.First(c => c.Definition == Bounty).InstanceId);
            session.ChoosePlay(session.Screen.PlayOptions.Select(o => o.Label).ToList().FindIndex(l => l.StartsWith("Charge")));
            if (session.Screen.SelectablePlayers.Count > 0) session.SelectPlayer(P1);
            session.Confirm();
            session.PlaybackFinished();
            if (session.Screen.WaitingOnAI == null) return;
            // The AI Player answers the Bounty and pays in steps of their own; stop at the screen that plays the payment.
            for (var steps = 0; steps < 6 && !session.Screen.EventsToPlay.OfType<PaymentMade>().Any(); steps++)
            {
                if (session.Screen.EventsToPlay.Count > 0) session.PlaybackFinished();
                session.StepAI();
            }
        }

        [Test]
        public void APlanetPaidIntoANewGroup_IsNotOnTheFloor_ButOnTheFloorOnArrival()
        {
            var session = BountyAgainstAI();
            Charge(session);

            var screen = session.Screen;
            var payment = screen.EventsToPlay.OfType<PaymentMade>().Single();
            var planet = payment.Cards.Single(c => c.Definition.IsPlanet);

            Assert.IsEmpty(screen.Floor, "No column, label or outline stands for a Planet that has not landed.");
            Assert.AreEqual(1, screen.FloorOnArrival.Count);
            Assert.AreEqual(StarSystemId.Draco, screen.FloorOnArrival[0].System);
            CollectionAssert.Contains(screen.FloorOnArrival[0].Stack.Select(c => c.InstanceId), planet.InstanceId);
            CollectionAssert.IsSupersetOf(screen.ReceivedCards, payment.Cards.Select(c => c.InstanceId));
        }

        [Test]
        public void MoneyPaid_IsNotInTheVault_ButInTheVaultOnArrival()
        {
            var session = BountyAgainstAI();
            Charge(session);

            var screen = session.Screen;
            var money = screen.EventsToPlay.OfType<PaymentMade>().Single().Cards.Where(c => !c.Definition.IsPlanet).ToArray();
            Assert.IsNotEmpty(money);
            foreach (var card in money)
            {
                CollectionAssert.DoesNotContain(screen.Vault.Select(c => c.InstanceId), card.InstanceId);
                CollectionAssert.Contains(screen.VaultOnArrival.Select(c => c.InstanceId), card.InstanceId);
            }
        }

        [Test]
        public void APlanetJoiningAnExistingGroup_LeavesTheGroupAsItWasBefore()
        {
            var session = BountyAgainstAI(Draco);
            Charge(session);

            var screen = session.Screen;
            var before = screen.Floor.Single();
            var after = screen.FloorOnArrival.Single();
            Assert.AreEqual(1, before.Planets, "The group does not count the Planet on its way.");
            Assert.AreEqual(1, before.Stack.Count);
            Assert.IsFalse(before.IsComplete, "Nor does it glow as complete before the Planet lands.");
            Assert.AreEqual(2, after.Planets);
            Assert.IsTrue(after.IsComplete);
            Assert.Less(before.Tax, after.Tax, "Its Tax is the one before the Planet joined.");
            Assert.AreEqual(after.Missing + 1, before.Missing);
        }

        [Test]
        public void OnceThePaymentHasPlayed_TheFloorAndTheVaultShowEverything()
        {
            var session = BountyAgainstAI();
            Charge(session);
            session.PlaybackFinished();

            var screen = session.Screen;
            Assert.IsEmpty(screen.ReceivedCards);
            Assert.AreEqual(1, screen.Floor.Count);
            Assert.AreEqual(screen.Floor.Count, screen.FloorOnArrival.Count);
            Assert.AreEqual(screen.Vault.Count, screen.VaultOnArrival.Count);
        }

        [Test]
        public void WhenTheViewerPaysInstead_NothingIsHeldBack()
        {
            var session = BountyAgainstAI(new CardDefinition[0], SeatKind.HumanPlayer);
            Charge(session);

            Assert.AreEqual(DecisionPanel.Payment, session.Screen.Panel);
            Assert.AreEqual(P1, session.Screen.Viewer, "The payer is at the screen.");
            Assert.IsEmpty(session.Screen.ReceivedCards, "The viewer is the payer: what they give is not received.");
            CollectionAssert.AreEqual(session.Screen.Vault, session.Screen.VaultOnArrival);
        }
    }
}
