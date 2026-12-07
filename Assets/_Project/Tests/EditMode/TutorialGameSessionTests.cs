using System;
using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary>
    /// The Tutorial Game at session level: a coach step list allows one move at a time, a scripted opponent plays a fixed list
    /// of moves, and the game ends when the last step's goal is met. GameCore only sees a stacked deck and normal commands.
    /// </summary>
    public class TutorialGameSessionTests
    {
        private const SeatKind Human = SeatKind.HumanPlayer;
        private const SeatKind AI = SeatKind.AIPlayer;

        private static Func<Command, bool> Places(Card planet) => c => c is PlacePlanet p && p.CardId == planet.InstanceId;
        private static Func<Command, bool> Banks(Card money) => c => c is PlayToVault p && p.CardId == money.InstanceId;
        private static Func<Command, bool> EndsTurn() => c => c is EndTurn;

        /// <summary>
        /// P0 holds two Lyra, an Orion and a Money 5; P1 holds Money 3 and Money 1. The coach asks P0 to place the first
        /// Lyra, bank the Money 5, end the turn and, on the next turn, place the second Lyra to complete the Star System; P1
        /// banks its Money 3 and ends its turn.
        /// </summary>
        private static (HotSeatSession Session, Game Game, Card[] Lyras, Card Orion, Card Money) Tutorial()
        {
            var game = GameWhere(new[] { Lyra, Lyra, Orion, Money5 }, new[] { Money3, Money1 });
            var lyras = new[] { InHand(game, P0, Lyra), InHand(game, P0, Lyra, 1) };
            var orion = InHand(game, P0, Orion);
            var money = InHand(game, P0, Money5);
            var script = new TutorialScript(
                new[]
                {
                    new TutorialStep("Place a Planet.", Places(lyras[0])),
                    new TutorialStep("Bank some money.", Banks(money)),
                    new TutorialStep("End your turn.", EndsTurn()),
                    new TutorialStep("Complete a Star System.", Places(lyras[1]),
                        goal: view => view.CountedCompleteSystems(P0).Count == 1),
                },
                new Func<LegalMoves, Command>[]
                {
                    moves => moves.Commands.OfType<PlayToVault>().First(c => c.Player == P1),
                    moves => new EndTurn(P1),
                });
            var session = HotSeatSession.Start(game, seats: new[] { Human, AI });
            session.Tutorial = script;
            session.PlaybackFinished();
            return (session, game, lyras, orion, money);
        }

        private static void PlayOut(HotSeatSession session)
        {
            while (session.Screen.AIStepDue)
            {
                session.StepAI();
                session.PlaybackFinished();
            }
        }

        [Test]
        public void OnlyTheCurrentStepsMoveIsOpen_EveryOtherCardAndControlIsNot()
        {
            var (session, _, lyras, orion, money) = Tutorial();

            CollectionAssert.AreEquivalent(new[] { lyras[0].InstanceId }, session.Screen.SelectableCards);
            Assert.IsFalse(session.Screen.CanEndTurn);
            session.SelectCard(orion.InstanceId);
            session.SelectCard(money.InstanceId);
            session.SelectCard(lyras[1].InstanceId);
            Assert.IsNull(session.Screen.SelectedCard, "Nothing but the step's card opens a menu.");
            CollectionAssert.AreEquivalent(new[] { lyras[0].InstanceId }, session.Screen.DropZones.Keys);
            session.EndTurn();
            Assert.AreEqual(P0, session.Screen.View.ActivePlayer, "End Turn is not open at this step.");
        }

        [Test]
        public void ThePlayMenuOfTheStepsCard_OffersOnlyTheStepsMove()
        {
            var (session, _, lyras, _, _) = Tutorial();

            session.SelectCard(lyras[0].InstanceId);

            var labels = session.Screen.PlayOptions.Select(o => o.Label).ToArray();
            Assert.AreEqual(new[] { "Place in Lyra" }, labels, "Not even the Vault entry of the same card.");
        }

        [Test]
        public void TheCoachShowsTheCurrentStepsMessageAndPlaceInTheList()
        {
            var (session, _, lyras, _, _) = Tutorial();

            Assert.AreEqual("Place a Planet.", session.Screen.Coach.Message);
            Assert.AreEqual(1, session.Screen.Coach.Number);
            Assert.AreEqual(4, session.Screen.Coach.Count);

            session.SelectCard(lyras[0].InstanceId);
            session.ChoosePlay(0);
            session.PlaybackFinished();

            Assert.AreEqual("Bank some money.", session.Screen.Coach.Message);
            Assert.AreEqual(2, session.Screen.Coach.Number);
        }

        [Test]
        public void ANewStepsMessage_WaitsForVexToFinishPlaying_AndShowsOnceItIsYourMove()
        {
            var (session, _, lyras, _, money) = Tutorial();
            session.SelectCard(lyras[0].InstanceId);
            session.ChoosePlay(0);
            session.PlaybackFinished();
            session.SelectCard(money.InstanceId);
            session.ChoosePlay(0);
            session.PlaybackFinished();

            session.EndTurn();
            Assert.IsNull(session.Screen.Coach, "The End Turn events are still playing.");
            session.PlaybackFinished();
            Assert.AreEqual(P1, session.Screen.WaitingOnAI);
            Assert.IsNull(session.Screen.Coach, "Vex's turn: nothing is asked of you.");

            session.StepAI();
            Assert.IsNull(session.Screen.Coach, "Vex's play is on screen.");
            session.PlaybackFinished();
            Assert.IsNull(session.Screen.Coach, "Vex still has its turn to end.");
            session.StepAI();
            session.PlaybackFinished();

            Assert.AreEqual("Complete a Star System.", session.Screen.Coach.Message);
            Assert.AreEqual(4, session.Screen.Coach.Number);
        }

        [Test]
        public void AMetStepsNextMessage_WaitsForItsEventsToPlay()
        {
            var (session, _, lyras, _, _) = Tutorial();

            session.SelectCard(lyras[0].InstanceId);
            session.ChoosePlay(0);

            Assert.IsNull(session.Screen.Coach, "The Planet is still arriving on the Table.");
            Assert.IsTrue(session.Screen.InputLocked);
            session.PlaybackFinished();
            Assert.AreEqual("Bank some money.", session.Screen.Coach.Message);
        }

        [Test]
        public void ARealGame_HasNoCoach()
        {
            var session = HotSeatSession.Start(2, 7UL, seats: new[] { Human, AI });

            Assert.IsNull(session.Screen.Coach);
            Assert.IsFalse(session.Screen.TutorialComplete);
        }

        [Test]
        public void EachStepOpensTheNextOnesMove()
        {
            var (session, _, lyras, _, money) = Tutorial();

            session.SelectCard(lyras[0].InstanceId);
            session.ChoosePlay(0);
            session.PlaybackFinished();

            CollectionAssert.AreEquivalent(new[] { money.InstanceId }, session.Screen.SelectableCards);

            session.SelectCard(money.InstanceId);
            session.ChoosePlay(0);
            session.PlaybackFinished();

            Assert.IsEmpty(session.Screen.SelectableCards);
            Assert.IsTrue(session.Screen.CanEndTurn);
        }

        [Test]
        public void TheScriptedOpponentPlaysItsFixedMoves_InOrder()
        {
            var (session, game, lyras, _, money) = Tutorial();
            session.SelectCard(lyras[0].InstanceId);
            session.ChoosePlay(0);
            session.PlaybackFinished();
            session.SelectCard(money.InstanceId);
            session.ChoosePlay(0);
            session.PlaybackFinished();
            session.EndTurn();
            session.PlaybackFinished();
            Assert.AreEqual(P1, session.Screen.WaitingOnAI);

            session.StepAI();
            session.PlaybackFinished();
            Assert.AreEqual(3, game.ViewFor(P1).VaultValue(P1), "The opponent banked its Money 3, as scripted.");
            Assert.AreEqual(P1, game.ActivePlayer);

            session.StepAI();
            session.PlaybackFinished();
            Assert.AreEqual(P0, game.ActivePlayer, "The opponent then ended its turn.");
            Assert.IsFalse(session.Screen.AIStepDue);
        }

        [Test]
        public void CompletingTheLastStepsGoal_EndsTheTutorial_AfterItsEventsHavePlayed()
        {
            var (session, game, lyras, _, money) = Tutorial();
            session.SelectCard(lyras[0].InstanceId);
            session.ChoosePlay(0);
            session.PlaybackFinished();
            session.SelectCard(money.InstanceId);
            session.ChoosePlay(0);
            session.PlaybackFinished();
            session.EndTurn();
            session.PlaybackFinished();
            PlayOut(session);
            Assert.IsFalse(session.Screen.TutorialComplete);
            Assert.AreEqual("Complete a Star System.", session.Screen.Coach.Message);

            session.SelectCard(lyras[1].InstanceId);
            session.ChoosePlay(0);

            Assert.IsFalse(session.Screen.TutorialComplete, "The System Complete events are still to play.");
            session.PlaybackFinished();

            Assert.IsTrue(session.Screen.TutorialComplete);
            Assert.IsNull(session.Screen.Coach);
            Assert.IsNull(game.Outcome, "GameCore ends at three Complete Systems, never at one.");
            Assert.IsNull(session.Screen.WinnerScreen);
            Assert.IsTrue(session.Screen.InputLocked);
            Assert.IsEmpty(session.Screen.SelectableCards);
            Assert.IsFalse(session.Screen.CanEndTurn);
            Assert.IsFalse(session.Screen.AIStepDue);
        }

        [Test]
        public void AMoveOfAStepWhoseGoalIsNotMet_KeepsTheStepOpen()
        {
            var game = GameWhere(new[] { Lyra, Lyra, Orion, Money5 }, new[] { Money3 });
            var lyra = InHand(game, P0, Lyra);
            var script = new TutorialScript(
                new[] { new TutorialStep("Complete a Star System.", Places(lyra), goal: view => view.CountedCompleteSystems(P0).Count == 1) },
                new Func<LegalMoves, Command>[0]);
            var session = HotSeatSession.Start(game, seats: new[] { Human, AI });
            session.Tutorial = script;
            session.PlaybackFinished();

            session.SelectCard(lyra.InstanceId);
            session.ChoosePlay(0);
            session.PlaybackFinished();

            Assert.IsFalse(session.Screen.TutorialComplete, "One Lyra does not complete Lyra.");
            Assert.AreEqual("Complete a Star System.", session.Screen.Coach.Message);
        }

        [Test]
        public void ATutorialGame_ShowsNoTipsAndCountsTowardNoStats()
        {
            var game = GameWhereP0Holds(PhoenixOrion);
            var script = new TutorialScript(new[] { new TutorialStep("Anything.", c => true) }, new Func<LegalMoves, Command>[0]);
            var book = new TipBook();
            var session = HotSeatSession.Start(game, openHands: true);
            session.Tips = book;
            Assert.IsNotNull(session.Screen.Tip, "A real game shows the Dual Planet Tip.");
            Assert.IsTrue(session.CountsTowardStats);

            var tutorial = HotSeatSession.Start(GameWhereP0Holds(PhoenixOrion), openHands: true);
            tutorial.Tips = new TipBook();
            tutorial.Tutorial = script;

            Assert.IsTrue(tutorial.IsTutorialGame);
            Assert.IsNull(tutorial.Screen.Tip);
            Assert.IsFalse(tutorial.CountsTowardStats);
        }

        [Test]
        public void AMoveTheStepDoesNotAllow_IsRefusedEvenAsADropOrAClick()
        {
            var (session, game, lyras, orion, money) = Tutorial();
            var handBefore = game.ViewFor(P0).Hand.Count;

            session.DropCard(money.InstanceId, DropZone.Vault);
            session.DropCard(orion.InstanceId, DropZone.Table);
            session.ClickCard(orion.InstanceId);
            session.ChoosePlay(0);
            session.Confirm();

            Assert.AreEqual(handBefore, game.ViewFor(P0).Hand.Count);
            Assert.AreEqual(0, game.ViewFor(P0).VaultValue(P0));
        }

        [Test]
        public void ARefusedMove_RaisesTheCoachRefusalCount_EachTime()
        {
            var (session, _, lyras, orion, money) = Tutorial();
            Assert.AreEqual(0, session.Screen.CoachRefusals);

            session.DropCard(money.InstanceId, DropZone.Vault);
            Assert.AreEqual(1, session.Screen.CoachRefusals, "a card the step does not name, dropped");
            session.DropCard(orion.InstanceId, null);
            Assert.AreEqual(2, session.Screen.CoachRefusals, "a card the step does not name, dropped nowhere");
            session.ClickCard(orion.InstanceId);
            Assert.AreEqual(3, session.Screen.CoachRefusals, "a card the step does not name, clicked");
            session.EndTurn();
            Assert.AreEqual(4, session.Screen.CoachRefusals, "End Turn while the step asks for another move");
            session.DropCard(lyras[0].InstanceId, DropZone.Vault);
            Assert.AreEqual(5, session.Screen.CoachRefusals, "the step's card on a zone the step does not name");
        }

        [Test]
        public void TheStepsOwnMove_IsNotARefusal()
        {
            var (session, _, lyras, _, _) = Tutorial();

            session.ClickCard(lyras[0].InstanceId);
            session.DropCard(lyras[0].InstanceId, null);
            session.DropCard(lyras[0].InstanceId, DropZone.Table);

            Assert.AreEqual(0, session.Screen.CoachRefusals);
        }

        [Test]
        public void ARealGame_CountsNoCoachRefusals()
        {
            var session = HotSeatSession.Start(2, 7UL, seats: new[] { Human, AI });
            session.PlaybackFinished();

            session.EndTurn();
            session.ClickCard(-1);

            Assert.AreEqual(0, session.Screen.CoachRefusals);
        }

        [Test]
        public void MainMenuFromPause_LeavesAtOnceWhenTheGameDoesNotWarn_AndAsksOtherwise()
        {
            var warns = new PauseMenu(PlatformCapabilities.Windows);
            warns.Open();
            Assert.AreEqual(PauseExit.None, warns.ChooseMainMenu());
            Assert.AreEqual(PausePage.ConfirmMainMenu, warns.Page);

            var silent = new PauseMenu(PlatformCapabilities.Windows) { WarnsBeforeLeaving = false };
            silent.Open();
            Assert.AreEqual(PauseExit.MainMenu, silent.ChooseMainMenu());
            Assert.AreEqual(PausePage.Closed, silent.Page);
        }

        [Test]
        public void QuitFromPause_StillAsksInATutorialGame()
        {
            var menu = new PauseMenu(PlatformCapabilities.Windows) { WarnsBeforeLeaving = false };
            menu.Open();
            menu.ChooseQuit();

            Assert.AreEqual(PausePage.ConfirmQuit, menu.Page);
        }
    }
}
