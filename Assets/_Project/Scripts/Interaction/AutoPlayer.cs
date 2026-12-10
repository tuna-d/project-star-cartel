using System.Collections.Generic;
using System.Linq;
using StarCartel.GameCore;

namespace StarCartel.Interaction
{
    /// <summary>
    /// Auto-play, a developer tool: makes random legal moves for whichever player a decision waits on, one intent at a
    /// time, through the <see cref="HotSeatSession"/>'s intents as a player clicking the screen would. So the same
    /// interaction path, event playback and Handoff Screen run as in a game played by hand; auto-play confirms the
    /// Handoff Screen itself. It plays no strategy and reads nothing but the <see cref="ScreenModel"/>.
    /// </summary>
    public sealed class AutoPlayer
    {
        /// <summary>One in this many choices on the way to a play backs out of it instead, so cancelling runs too.</summary>
        private const int CancelOneIn = 8;

        /// <summary>One in this many choices of what to do next on a turn moves a Wildcard Planet, when one can move.</summary>
        private const int MoveOneIn = 10;

        /// <summary>One in this many plays of a card that can also be played otherwise puts it in the Vault.</summary>
        private const int VaultOneIn = 10;

        /// <summary>One in this many payments that could be confirmed chooses a card more instead, paying more than owed.</summary>
        private const int OverpayOneIn = 4;

        /// <summary>One in this many Tax Levies waiting to be confirmed adds a Double Tax, or takes one off, first.</summary>
        private const int DoubleTaxOneIn = 3;

        /// <summary>One in this many answers in a Shield Chain raises shields, when the player may also accept.</summary>
        private const int RaiseShieldsOneIn = 2;

        private readonly IRandom _random;

        public AutoPlayer(IRandom random) => _random = random;

        /// <summary>
        /// Makes one intent in <paramref name="session"/>: confirms the Handoff Screen, closes the Action Summary a player holds the screen for, answers the open decision panel a
        /// card or a button at a time, or takes the next step of a play (selecting a card, choosing from its menu, a
        /// target, confirming) or ends the turn. Returns false, doing nothing, while events play and on the winner screen.
        /// </summary>
        public bool Step(HotSeatSession session)
        {
            var screen = session.Screen;
            if (screen.HoldsForActionSummary && screen.EventsToPlay.Count == 0 && screen.WinnerScreen == null)
            {
                session.CloseActionSummary();
                return true;
            }
            if (screen.InputLocked || screen.WinnerScreen != null) return false;
            if (screen.ShowsHandoffScreen)
            {
                session.ConfirmHandoff();
                return true;
            }

            switch (screen.Panel)
            {
                case DecisionPanel.Discard: return Choose(session, screen, overchoose: false);
                case DecisionPanel.Payment: return Choose(session, screen, overchoose: true);
                case DecisionPanel.Shields: return AnswerShields(session, screen);
                case DecisionPanel.RoguePlanet:
                    session.PlaceReceivedPlanet(_random.NextInt(2) == 0);
                    return true;
                default: return TakeTurn(session, screen);
            }
        }

        /// <summary>
        /// Chooses a card to discard or pay with until the panel can be confirmed, then confirms; a payment may choose a
        /// card more now and then, paying more than it owes. Before choosing anything, a payment that Raise Shields can
        /// still answer raises shields instead as often as a Shield Chain does.
        /// </summary>
        private bool Choose(HotSeatSession session, ScreenModel screen, bool overchoose)
        {
            if (screen.CanRaiseShields && screen.ChosenCards.Count == 0 && _random.NextInt(RaiseShieldsOneIn) == 0)
            {
                session.RaiseShields();
                return true;
            }
            var unchosen = screen.SelectableCards.Except(screen.ChosenCards).ToList();
            if (screen.CanConfirm && (!overchoose || unchosen.Count == 0 || _random.NextInt(OverpayOneIn) != 0))
            {
                session.Confirm();
                return true;
            }
            if (unchosen.Count == 0) return false;
            session.ClickCard(Pick(unchosen));
            return true;
        }

        private bool AnswerShields(HotSeatSession session, ScreenModel screen)
        {
            if (screen.CanRaiseShields && (!screen.CanAcceptAction || _random.NextInt(RaiseShieldsOneIn) == 0)) session.RaiseShields();
            else if (screen.CanAcceptAction) session.AcceptAction();
            else return false;
            return true;
        }

        /// <summary>
        /// The next step of the play in progress, or else a card in hand to play or ending the turn, each as likely, and
        /// now and then a Wildcard Planet to move.
        /// </summary>
        private bool TakeTurn(HotSeatSession session, ScreenModel screen)
        {
            var playing = screen.Confirmation != null || screen.PlayOptions.Count > 0 || screen.SelectableSystems.Count > 0
                || screen.CanSelectUnassigned || screen.SelectablePlayers.Count > 0 || screen.HighlightedCards.Count > 0;
            if (playing && screen.CanCancel && _random.NextInt(CancelOneIn) == 0)
            {
                session.Cancel();
                return true;
            }

            if (screen.Confirmation != null)
            {
                // The Double Taxes that can be added to a Tax Levy, or taken off it; a play whose targets are cards
                // has its targets picked, and is confirmed as it is.
                if (screen.TargetedCards.Count == 0 && screen.SelectableCards.Count > 0 && _random.NextInt(DoubleTaxOneIn) == 0) session.ClickCard(Pick(screen.SelectableCards));
                else session.Confirm();
            }
            else if (screen.PlayOptions.Count > 0) session.ChoosePlay(ChoosePlay(screen));
            // Unassigned is as likely as each Star System.
            else if (screen.CanSelectUnassigned && _random.NextInt(screen.SelectableSystems.Count + 1) == 0) session.SelectUnassigned();
            else if (screen.SelectableSystems.Count > 0) session.SelectSystem(Pick(screen.SelectableSystems));
            else if (screen.SelectablePlayers.Count > 0) session.SelectPlayer(Pick(screen.SelectablePlayers));
            else if (screen.HighlightedCards.Count > 0) session.ClickCard(Pick(screen.HighlightedCards));
            else
            {
                // Moving a Wildcard Planet spends a play a card in hand could have used, so it is kept rare.
                var inHand = screen.SelectableCards.Where(id => screen.View.Hand.Any(c => c.InstanceId == id)).ToList();
                var onTable = screen.SelectableCards.Except(inHand).ToList();
                if (onTable.Count > 0 && _random.NextInt(MoveOneIn) == 0)
                {
                    session.ClickCard(Pick(onTable));
                    return true;
                }

                var choices = inHand.Count + (screen.CanEndTurn ? 1 : 0);
                if (choices == 0) return false;
                var choice = _random.NextInt(choices);
                if (choice < inHand.Count) session.ClickCard(inHand[choice]);
                else session.EndTurn();
            }
            return true;
        }

        /// <summary>
        /// An entry of the open play menu that is not locked, each as likely, except that putting the card in the Vault is kept rare when it
        /// can be played otherwise: Vaults never go back to the draw pile, so a game that puts too much in the Vaults ends
        /// by Deck Exhaustion before anyone completes three Star Systems.
        /// </summary>
        private int ChoosePlay(ScreenModel screen)
        {
            // Locked entries are not plays, so they are never chosen.
            var open = Enumerable.Range(0, screen.PlayOptions.Count).Where(i => !screen.PlayOptions[i].IsLocked).ToList();
            var vault = open.FindIndex(i => screen.PlayOptions[i].Kind == PlayKind.Vault);
            if (vault < 0 || open.Count == 1) return open[_random.NextInt(open.Count)];
            if (_random.NextInt(VaultOneIn) == 0) return open[vault];
            var plays = open.Where((_, n) => n != vault).ToList();
            return plays[_random.NextInt(plays.Count)];
        }

        private T Pick<T>(IReadOnlyCollection<T> items) => items.ElementAt(_random.NextInt(items.Count));
    }
}
