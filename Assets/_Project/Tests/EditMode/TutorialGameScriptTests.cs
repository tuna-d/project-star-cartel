using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;

namespace StarCartel.Tests
{
    /// <summary>
    /// The real Tutorial Game script played through the session like a person following the coach: every step in order, the
    /// scripted opponent's moves, and the end at the first Complete System.
    /// </summary>
    public class TutorialGameScriptTests
    {
        private static readonly PlayerId You = new PlayerId(0);
        private static readonly PlayerId Vex = new PlayerId(1);

        private static int Hand(HotSeatSession session, string definitionId, int skip = 0) =>
            session.Screen.View.Hand.Where(c => c.Definition.Id == definitionId).Skip(skip).First().InstanceId;

        private static void PlayOut(HotSeatSession session)
        {
            for (var guard = 0; session.Screen.AIStepDue; guard++)
            {
                Assert.Less(guard, 40, "The scripted opponent keeps asking for a move: a scripted move was refused.");
                session.StepAI();
                session.PlaybackFinished();
            }
        }

        /// <summary>Plays the card's only open play, then lets the events play and the opponent answer.</summary>
        private static void Play(HotSeatSession session, string definitionId, int skip = 0)
        {
            session.SelectCard(Hand(session, definitionId, skip));
            Assert.AreEqual(1, session.Screen.PlayOptions.Count(o => !o.IsLocked), "The step opens exactly one play of its card.");
            session.ChoosePlay(0);
            if (session.Screen.CanConfirm && session.Screen.Confirmation != null) session.Confirm();
            session.PlaybackFinished();
            PlayOut(session);
        }

        /// <summary>Plays the Spy Satellite against Vex's Planet <paramref name="definitionId"/>, then lets the events play and Vex answer.</summary>
        private static void Steal(HotSeatSession session, string definitionId)
        {
            var planet = session.Screen.View.Tables[Vex].SelectMany(g => g.Cards).First(c => c.Definition.Id == definitionId).InstanceId;
            session.SelectCard(Hand(session, "action.spy-satellite"));
            Assert.AreEqual(1, session.Screen.PlayOptions.Count(o => !o.IsLocked), "The step opens exactly one play of its card.");
            session.ChoosePlay(0);
            // Vex has one Planet to steal, so the play picks it by itself and waits to be confirmed; clicking it would clear it.
            if (!session.Screen.TargetedCards.Contains(planet)) session.ClickCard(planet);
            if (session.Screen.CanConfirm && session.Screen.Confirmation != null) session.Confirm();
            session.PlaybackFinished();
            PlayOut(session);
        }

        private static void EndTurn(HotSeatSession session)
        {
            session.EndTurn();
            session.PlaybackFinished();
            PlayOut(session);
        }

        /// <summary>The coach number and message of every step the player meets, in order, as the player plays through.</summary>
        private static (HotSeatSession Session, List<string> Coached) PlayThrough(int stopBeforeStep = int.MaxValue)
        {
            var session = TutorialGame.Start("Ada");
            session.PlaybackFinished();
            var coached = new List<string>();
            void Do(System.Action move)
            {
                var coach = session.Screen.Coach;
                Assert.IsNotNull(coach, "Every move is made on a step.");
                coached.Add($"{coach.Number}/{coach.Count} {coach.Message}");
                if (coach.Number >= stopBeforeStep) return;
                move();
            }

            Do(() => Play(session, "planet.draco"));
            Do(() => Play(session, "money.2"));
            Do(() => EndTurn(session));
            Do(() => Play(session, "tax.regional.draco-andromeda"));
            Do(() => Play(session, "money.3"));
            Do(() => EndTurn(session));
            Do(() =>
            {
                session.ClickCard(session.Screen.View.Vaults[You].First(c => c.Definition.Id == "money.2").InstanceId);
                session.Confirm();
                session.PlaybackFinished();
                PlayOut(session);
            });
            Do(() => EndTurn(session));
            Do(() =>
            {
                session.RaiseShields();
                session.PlaybackFinished();
                PlayOut(session);
            });
            Do(() => Play(session, "dual.andromeda-orion"));
            Do(() => Steal(session, "planet.cassiopeia"));
            Do(() => Play(session, "planet.draco"));
            return (session, coached);
        }

        [Test]
        public void TheScriptedGame_ReachesEveryStepInOrder_AndEndsAtTheFirstCompleteSystem()
        {
            var (session, coached) = PlayThrough();

            Assert.AreEqual(Enumerable.Range(1, TutorialGame.Script().Steps.Count).ToArray(),
                coached.Select(c => int.Parse(c.Substring(0, c.IndexOf('/')))).ToArray(), "Each step is met once, in order.");
            Assert.IsTrue(session.Screen.TutorialComplete);
            Assert.IsNull(session.Screen.Coach);
            Assert.AreEqual(1, session.Screen.View.CountedCompleteSystems(You).Count);
            Assert.AreEqual(StarSystemId.Draco, session.Screen.View.CountedCompleteSystems(You)[0].System);
            Assert.IsNull(session.Screen.WinnerScreen, "A Tutorial Game ends at one Complete System, with nobody winning.");
        }

        [Test]
        public void StepFour_IsNotCoachedDuringVexsTurn_AndAppearsOnceYouCanAct()
        {
            var (session, _) = PlayThrough(stopBeforeStep: 3);
            session.EndTurn();
            Assert.IsNull(session.Screen.Coach, "End Turn is still resolving.");
            session.PlaybackFinished();
            while (session.Screen.AIStepDue)
            {
                Assert.IsNull(session.Screen.Coach, "Vex is playing: nothing is asked of you.");
                session.StepAI();
                Assert.IsNull(session.Screen.Coach);
                session.PlaybackFinished();
            }

            Assert.IsNull(session.Screen.WaitingOnAI);
            Assert.AreEqual(4, session.Screen.Coach.Number);
        }

        [Test]
        public void TheDualPlanetStep_IsNotCoachedUntilRaiseShieldsHasResolved()
        {
            var (session, _) = PlayThrough(stopBeforeStep: 9);

            session.RaiseShields();
            Assert.IsNull(session.Screen.Coach, "Raise Shields is still resolving.");
            session.PlaybackFinished();
            while (session.Screen.AIStepDue)
            {
                Assert.IsNull(session.Screen.Coach, "Vex still has to answer.");
                session.StepAI();
                Assert.IsNull(session.Screen.Coach);
                session.PlaybackFinished();
            }

            Assert.AreEqual(10, session.Screen.Coach.Number);
        }

        [Test]
        public void TheCoachCountsTwelveSteps_AndTheScriptHasTwelve()
        {
            var (session, coached) = PlayThrough(stopBeforeStep: 3);

            Assert.AreEqual(12, TutorialGame.Script().Steps.Count);
            Assert.AreEqual(12, session.Screen.Coach.Count);
            Assert.AreEqual("1/12", coached[0].Substring(0, 4));
        }

        [Test]
        public void TheDualPlanetStep_AllowsOnlyPlacingItInAndromeda_AndNoOtherCardOrEndTurn()
        {
            var (session, _) = PlayThrough(stopBeforeStep: 10);
            var dual = Hand(session, "dual.andromeda-orion");

            Assert.AreEqual(10, session.Screen.Coach.Number);
            CollectionAssert.AreEquivalent(new[] { dual }, session.Screen.SelectableCards);
            session.SelectCard(dual);
            CollectionAssert.AreEqual(new[] { "Place in Andromeda" }, session.Screen.PlayOptions.Select(o => o.Label), "Not Orion, not the Vault.");
            session.Cancel();
            session.SelectCard(Hand(session, "action.spy-satellite"));
            Assert.IsNull(session.Screen.SelectedCard, "The Spy Satellite waits for step 11.");
            session.EndTurn();
            Assert.AreEqual(You, session.Screen.View.ActivePlayer, "End Turn is not open at this step.");
        }

        [Test]
        public void ThePlacedDualPlanet_SitsInAndromeda_AndStepElevenOpensTheSpySatellite()
        {
            var (session, _) = PlayThrough(stopBeforeStep: 11);

            Assert.AreEqual(StarSystemId.Andromeda,
                session.Screen.View.Tables[You].Single(g => g.Cards.Any(c => c.Definition.Id == "dual.andromeda-orion")).System);
            Assert.AreEqual(11, session.Screen.Coach.Number);
            CollectionAssert.AreEquivalent(new[] { Hand(session, "action.spy-satellite") }, session.Screen.SelectableCards);
            Assert.IsTrue(session.Screen.View.Tables[Vex].SelectMany(g => g.Cards).Any(c => c.Definition.Id == "planet.cassiopeia"),
                "Vex has an incomplete Planet Group to steal from.");
        }

        [Test]
        public void TheSpyStep_StealsVexsCassiopeia_VexLetsItThrough_AndTheFinaleFollows()
        {
            var (session, _) = PlayThrough(stopBeforeStep: 12);

            Assert.IsTrue(session.Screen.View.Tables[You].SelectMany(g => g.Cards).Any(c => c.Definition.Id == "planet.cassiopeia"));
            Assert.IsFalse(session.Screen.View.Tables[Vex].SelectMany(g => g.Cards).Any(c => c.Definition.Id == "planet.cassiopeia"));
            Assert.AreEqual(12, session.Screen.Coach.Number);
            Assert.AreEqual(You, session.Screen.View.ActivePlayer);
            Assert.AreEqual(1, session.Screen.View.PlaysLeft, "The finale is the third play of the turn.");
            CollectionAssert.AreEquivalent(new[] { Hand(session, "planet.draco") }, session.Screen.SelectableCards);
        }

        [Test]
        public void TheTutorialGame_IsAlwaysTheSameGame()
        {
            var first = TutorialGame.Start("Ada");
            var second = TutorialGame.Start("Bea");

            CollectionAssert.AreEqual(first.Screen.View.Hand.Select(c => c.Definition.Id), second.Screen.View.Hand.Select(c => c.Definition.Id));
            Assert.AreEqual(first.Screen.View.DrawPileSize, second.Screen.View.DrawPileSize);
        }

        [Test]
        public void YouAreTheHumanPlayer_AndVexTheOnlyOpponent()
        {
            var session = TutorialGame.Start("Ada");

            Assert.IsTrue(session.IsTutorialGame);
            Assert.IsFalse(session.CountsTowardStats);
            Assert.AreEqual(2, session.Screen.View.Tables.Count);
            Assert.AreEqual("Ada", session.Screen.NameOf(You));
            Assert.AreEqual("Vex", session.Screen.NameOf(Vex));
        }

        [Test]
        public void ABlankName_FallsBackToTheDefaultName()
        {
            Assert.AreEqual("Player 1", TutorialGame.Start("").Screen.NameOf(You));
            Assert.AreEqual("Player 1", TutorialGame.Start(null).Screen.NameOf(You));
        }

        [Test]
        public void TheVaultStep_PutsTheMoneyInTheVault_AndTheTaxStepMakesVexPayYou()
        {
            var (session, _) = PlayThrough(stopBeforeStep: 5);

            // After the Tax Levy the opponent paid its 3 Cr from the Vault into yours.
            Assert.AreEqual(0, session.Screen.View.VaultValue(Vex));
            Assert.AreEqual(2 + 3, session.Screen.View.VaultValue(You));
        }

        [Test]
        public void PayingTheTax_CannotUseYourPlanet_SoTheStarSystemCanStillBeCompleted()
        {
            var (session, _) = PlayThrough(stopBeforeStep: 7);
            Assert.AreEqual(DecisionPanel.Payment, session.Screen.Panel, "Vex has charged a Tax and you pay it.");
            var draco = session.Screen.View.Tables[You].SelectMany(g => g.Cards).First(c => c.Definition.Id == "planet.draco").InstanceId;
            var vaultBefore = session.Screen.View.VaultValue(You);

            session.ClickCard(draco);
            session.Confirm();

            Assert.IsNotNull(session.Screen.Rejection, "Paying with the Planet is refused: it is needed to complete Draco.");
            Assert.AreEqual(vaultBefore, session.Screen.View.VaultValue(You));
        }

        [Test]
        public void RaisingShields_CancelsVexsSecondTax_SoYouKeepYourMoney()
        {
            var (session, _) = PlayThrough(stopBeforeStep: 10);

            // The last step is open, after the Tax Levy was cancelled.
            var vault = session.Screen.View.VaultValue(You);
            // 2 + 3 banked, 3 collected from Vex, 2 paid for the first Tax; the second Tax (2 more) was cancelled.
            Assert.AreEqual(2 + 3 + 3 - 2, vault);
            Assert.IsTrue(session.Screen.View.PlayedPile.Any(c => c.Definition.ActionType == ActionType.RaiseShields));
        }

        [Test]
        public void NoMoveButTheStepsIsOpen_WhileThePlayerPlaysThrough()
        {
            var session = TutorialGame.Start("Ada");
            session.PlaybackFinished();

            // Step 1 asks for the Draco Planet only: the Regional Tax Levy and the Money cards cannot be played yet.
            session.DropCard(Hand(session, "money.3"), DropZone.Vault);
            session.EndTurn();

            Assert.AreEqual(0, session.Screen.View.VaultValue(You));
            Assert.AreEqual(1, session.Screen.Coach.Number);
        }
    }
}
