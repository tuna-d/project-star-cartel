using System;
using System.Collections.Generic;
using System.Linq;
using StarCartel.GameCore;

namespace StarCartel.AI
{
    /// <summary>
    /// Tries moves out on the <see cref="Position"/> of one Player View and scores where they lead with the
    /// <see cref="Heuristic"/>. What it cannot see it estimates by counting cards: the cards it has not seen are the full
    /// deck minus the Tables, Vaults, discard pile and its own hand, and an opponent may answer an action with Raise
    /// Shields as often as their hand holds one of those. Made anew for every decision, so it keeps no memory.
    /// </summary>
    internal sealed class Lookahead
    {
        /// <summary>
        /// A Wildcard Planet move must gain at least this much, so moving Planets back and forth never pays. A move uses
        /// a play like a card from the hand (ADR-0004), so it competes with them for the turn's plays on its score alone.
        /// </summary>
        private const double MoveCost = 0.01;

        /// <summary>What paying with a card off the table costs when cash goes first: more than any Vault could hold.</summary>
        private const double TableCardCostWhenCashFirst = 1000;

        /// <summary>How often an opponent's Raise Shields gets through when the viewer holds one to answer it with.</summary>
        private const double ShieldThroughOwnShield = 0.5;

        /// <summary>Each card of the full deck by id, with how many copies of it the deck holds.</summary>
        private static readonly Dictionary<string, (CardDefinition Definition, int Copies)> FullDeck =
            DeckFactory.CreateDeck().GroupBy(d => d.Id).ToDictionary(g => g.Key, g => (g.First(), g.Count()));

        private static readonly int RaiseShieldsInDeck =
            FullDeck.Values.Where(d => d.Definition.ActionType == ActionType.RaiseShields).Sum(d => d.Copies);

        private readonly PlayerView _view;
        private readonly double _leaderShare;
        private readonly int _unseenCards;
        private readonly int _unseenShields;

        /// <summary>The payment each player would make of each amount, from a seat no move has changed yet.</summary>
        private readonly Dictionary<(Holdings, int), IReadOnlyList<Card>> _payments = new Dictionary<(Holdings, int), IReadOnlyList<Card>>();

        public Position Root { get; }
        public PlayerId Me => Root.Me;

        /// <summary>What a card drawn now is expected to be worth in hand.</summary>
        public double DrawValue { get; }

        /// <param name="leaderShare">How much of the opponents' threat comes from the strongest of them (see <see cref="Heuristic.Score"/>).</param>
        public Lookahead(PlayerView view, double leaderShare)
        {
            _view = view;
            _leaderShare = leaderShare;
            Root = Position.Of(view);

            // Counting cards: the unseen ones are the full deck less every card the view shows.
            var unseen = FullDeck.ToDictionary(p => p.Key, p => p.Value.Copies);
            var seenShields = 0;
            foreach (var card in SeenCards(view))
            {
                if (unseen.TryGetValue(card.Definition.Id, out var left)) unseen[card.Definition.Id] = left - 1;
                if (IsRaiseShields(card)) seenShields++;
            }
            _unseenCards = view.DrawPileSize + view.OpponentHandSizes.Values.Sum();
            _unseenShields = Math.Max(0, RaiseShieldsInDeck - seenShields);

            var count = 0;
            double worth = 0;
            foreach (var pair in unseen.Where(p => p.Value > 0))
            {
                count += pair.Value;
                worth += pair.Value * Heuristic.InHand(FullDeck[pair.Key].Definition);
            }
            DrawValue = count == 0 ? 0 : worth / count;
        }

        /// <summary>
        /// Every card the Player View shows: Tables with their add-ons and Unassigned Rogue Planets, Vaults, the discard
        /// pile and the viewer's hand.
        /// </summary>
        private static IEnumerable<Card> SeenCards(PlayerView view) =>
            view.Tables.Values.SelectMany(groups => groups.SelectMany(g => g.Cards.Concat(g.AddOns)))
                .Concat(view.UnassignedRoguePlanets.Values.SelectMany(cards => cards))
                .Concat(view.Vaults.Values.SelectMany(v => v))
                .Concat(view.DiscardPile)
                .Concat(view.Hand);

        public double Score(Position position) => Heuristic.Score(position, _leaderShare);

        /// <summary>
        /// The score of a position reached on the viewer's turn, judged as if the turn ended there: a hand beyond seven
        /// is worth only what is left after the discard, so ending the turn and every other move compare fairly.
        /// </summary>
        private double ScoreOnTurn(Position position) =>
            Score(_view.PendingDecision == null ? AfterTurnEnds(position) : position);

        /// <summary>
        /// The chance that <paramref name="player"/> holds a Raise Shields: certain or impossible for the viewer, for an
        /// opponent the chance that their hand, drawn from the unseen cards, holds one of the unseen Raise Shields.
        /// </summary>
        public double ShieldChance(PlayerId player)
        {
            if (player == Me) return Root[Me].Hand.Any(IsRaiseShields) ? 1 : 0;
            var hand = Root[player].HandSize;
            if (_unseenShields == 0 || hand == 0 || _unseenCards == 0) return 0;
            var none = 1.0;
            for (var k = 0; k < hand; k++)
            {
                var without = _unseenCards - _unseenShields - k;
                if (without <= 0) return 1;
                none *= (double)without / (_unseenCards - k);
            }
            return 1 - none;
        }

        private static bool IsRaiseShields(Card card) => card.Definition.ActionType == ActionType.RaiseShields;

        /// <summary>The score of playing a command on the viewer's turn or in a Shield Chain.</summary>
        public double ScoreCommand(Command command)
        {
            switch (command)
            {
                case EndTurn _: return ScoreOnTurn(Root);
                case PlayToVault play:
                {
                    var after = Root.Copy();
                    var seat = after.Edit(Me);
                    seat.Vault.Add(seat.TakeFromHand(play.CardId));
                    return ScoreOnTurn(after);
                }
                case PlacePlanet place:
                {
                    var after = Root.Copy();
                    var seat = after.Edit(Me);
                    seat.PlacePlanet(seat.TakeFromHand(place.CardId), place.System, place.WithUnassignedRoguePlanets);
                    return ScoreOnTurn(after);
                }
                case PlaceAddOn place:
                {
                    var after = Root.Copy();
                    var seat = after.Edit(Me);
                    seat.AddAddOn(seat.TakeFromHand(place.CardId), place.System);
                    return ScoreOnTurn(after);
                }
                case MovePlanet move:
                {
                    var after = Root.Copy();
                    var seat = after.Edit(Me);
                    seat.PlacePlanet(seat.TakePlanet(move.CardId), move.System);
                    return ScoreOnTurn(after) - MoveCost;
                }
                case PlayAction play: return ScoreAction(play);
                case PlayTaxLevy levy: return ScoreTaxLevy(levy);
                case PlaySpySatellite spy:
                    return ScoreAgainstPlanet(spy.CardId, spy.PlanetId,
                        (p, victim, planet) => Steal(p, Me, victim, planet));
                case PlayPlanetSwap swap:
                    return ScoreAgainstPlanet(swap.CardId, swap.TakenPlanetId,
                        (p, victim, planet) => Swap(p, Me, victim, p[Me].PlanetById(swap.GivenPlanetId), planet));
                case PlaySystemInvasion invasion:
                    return ScoreAgainstPlanet(invasion.CardId, invasion.PlanetId,
                        (p, victim, planet) => Invade(p, Me, victim, planet));
                case PlayRaiseShields raise: return ScoreRaiseShields(raise);
                case DeclineShields _: return ScoreDecline();
                default: throw new ArgumentException($"{command.GetType().Name} is not a move Normal plays.", nameof(command));
            }
        }

        /// <summary>The position once the viewer ends their turn, having discarded their least valuable cards beyond seven.</summary>
        private Position AfterTurnEnds(Position position)
        {
            var excess = position[Me].Hand.Count - CoreInfo.MaxHandSizeAtTurnEnd;
            if (excess <= 0) return position;
            var after = position.Copy();
            var seat = after.Edit(Me);
            foreach (var card in LeastValuable(seat.Hand, excess)) seat.TakeFromHand(card.InstanceId);
            return after;
        }

        /// <summary>The <paramref name="count"/> cards worth least in hand, the earlier first among equals.</summary>
        public static List<Card> LeastValuable(IEnumerable<Card> hand, int count) =>
            hand.OrderBy(c => Heuristic.InHand(c.Definition)).Take(count).ToList();

        private double ScoreAction(PlayAction play)
        {
            var played = Root.Copy();
            var card = played.Edit(Me).TakeFromHand(play.CardId);
            switch (card.Definition.ActionType)
            {
                case ActionType.WarpJump:
                    var seat = played.Edit(Me);
                    seat.DrawnValue += CoreInfo.CardsDrawnByWarpJump * DrawValue;
                    return ScoreOnTurn(played);
                case ActionType.Bounty:
                    return Expected(played, new[] { play.Target.Value }, (p, t) => Pay(p, t, Me, CoreInfo.BountyAmount));
                case ActionType.GalacticGala:
                    return Expected(played, Root.Opponents(), (p, t) => Pay(p, t, Me, CoreInfo.GalacticGalaAmount));
                default:
                    return ScoreOnTurn(played);
            }
        }

        private double ScoreTaxLevy(PlayTaxLevy levy)
        {
            var amount = _view.TaxLevyAmount(Me, levy.System, levy.DoubleTaxCardIds.Count);
            var played = Root.Copy();
            var seat = played.Edit(Me);
            seat.TakeFromHand(levy.CardId);
            foreach (var id in levy.DoubleTaxCardIds) seat.TakeFromHand(id);
            var payers = levy.Target != null ? new[] { levy.Target.Value } : Root.Opponents();
            return Expected(played, payers, (p, t) => Pay(p, t, Me, amount));
        }

        private double ScoreAgainstPlanet(int cardId, int planetId, Action<Position, PlayerId, Card> effect)
        {
            var victim = Root.OwnerOf(planetId).Value;
            var planet = Root[victim].PlanetById(planetId);
            var played = Root.Copy();
            played.Edit(Me).TakeFromHand(cardId);
            return Expected(played, new[] { victim }, (p, t) => effect(p, t, planet));
        }

        /// <summary>
        /// The expected score of an action played against <paramref name="targets"/> from <paramref name="played"/>, the
        /// position with its cards spent: each target's share of the effect counts as often as they do not cancel it.
        /// </summary>
        private double Expected(Position played, IEnumerable<PlayerId> targets, Action<Position, PlayerId> effect)
        {
            var baseline = ScoreOnTurn(played);
            var expected = baseline;
            var ownShield = played[Me].Hand.Any(IsRaiseShields);
            foreach (var target in targets)
            {
                var after = played.Copy();
                effect(after, target);
                var cancelled = ShieldChance(target) * (ownShield ? ShieldThroughOwnShield : 1);
                expected += (1 - cancelled) * (ScoreOnTurn(after) - baseline);
            }
            return expected;
        }

        private ShieldDecision PendingShieldDecision => (ShieldDecision)_view.PendingDecision;

        private double ScoreDecline()
        {
            var decision = PendingShieldDecision;
            if (decision.ActionIsCancelled) return Score(Root);
            var after = Root.Copy();
            TakeEffect(after, decision.Action);
            return Score(after);
        }

        /// <summary>
        /// Raising shields spends the card and turns the action's outcome around, unless the other player answers with a
        /// Raise Shields of their own.
        /// </summary>
        private double ScoreRaiseShields(PlayRaiseShields raise)
        {
            var action = PendingShieldDecision.Action;
            var raised = Root.Copy();
            raised.Edit(Me).TakeFromHand(raise.CardId);
            var cancelled = Score(raised);
            var effected = raised.Copy();
            TakeEffect(effected, action);
            var answered = ShieldChance(Me == action.Target ? action.Player : action.Target);
            return Me == action.Target
                ? (1 - answered) * cancelled + answered * Score(effected)
                : (1 - answered) * Score(effected) + answered * cancelled;
        }

        /// <summary>Carries out an action that was not cancelled.</summary>
        private void TakeEffect(Position position, TargetedAction action)
        {
            switch (action.Card.Definition.ActionType)
            {
                case ActionType.SpySatellite:
                    Steal(position, action.Player, action.Target, action.Planet);
                    break;
                case ActionType.PlanetSwap:
                    Swap(position, action.Player, action.Target, action.GivenPlanet, action.Planet);
                    break;
                case ActionType.SystemInvasion:
                    Invade(position, action.Player, action.Target, action.Planet);
                    break;
                default:
                    Pay(position, action.Target, action.Player, action.Amount);
                    break;
            }
        }

        /// <summary>
        /// <paramref name="payer"/> pays <paramref name="amount"/> to <paramref name="creditor"/> as the Normal policy
        /// would (see <see cref="ChoosePayment"/>).
        /// </summary>
        private void Pay(Position position, PlayerId payer, PlayerId creditor, int amount)
        {
            var seat = position[payer];
            if (!_payments.TryGetValue((seat, amount), out var cards))
            {
                cards = ChoosePayment(position, payer, amount, false);
                _payments[(seat, amount)] = cards;
            }
            Transfer(position, payer, creditor, cards);
        }

        /// <summary>Moves the cards a payer pays with to the creditor: cash to the Vault, Planets to the table.</summary>
        public void Transfer(Position position, PlayerId payer, PlayerId creditor, IEnumerable<Card> cards)
        {
            var from = position.Edit(payer);
            var to = position.Edit(creditor);
            foreach (var card in cards.OrderBy(c => c.Definition.IsAddOn ? 0 : 1))
            {
                if (card.Definition.IsPlanet)
                {
                    var system = from.RemovePlanet(card);
                    Receive(position, creditor, card, system);
                }
                else
                {
                    from.RemovePayable(card);
                    to.Vault.Add(card);
                }
            }
        }

        /// <summary>
        /// The cards to pay <paramref name="amount"/> with that cost the payer least, as judged by how much each one alone
        /// weakens them; with <paramref name="cashFirst"/>, Vault cards before anything on the table. Everything payable
        /// when it is not enough.
        /// </summary>
        public IReadOnlyList<Card> ChoosePayment(Position position, PlayerId payer, int amount, bool cashFirst)
        {
            var payable = position[payer].Payable();
            if (payable.Sum(c => c.Definition.CashValue) <= amount) return payable;

            var strength = Heuristic.Strength(position, payer);
            var costs = new double[payable.Count];
            for (var i = 0; i < payable.Count; i++)
            {
                var card = payable[i];
                var inVault = position[payer].Vault.Contains(card);
                if (cashFirst && !inVault)
                {
                    costs[i] = TableCardCostWhenCashFirst + card.Definition.CashValue;
                    continue;
                }
                var without = position.Copy();
                without.Edit(payer).RemovePayable(card);
                costs[i] = strength - Heuristic.Strength(without, payer);
            }
            return Cheapest(payable, costs, amount);
        }

        /// <summary>
        /// The cards whose Cash Values add up to at least <paramref name="amount"/> and whose costs add up to the least, overpaying as
        /// little as possible among equals (a knapsack over the Crystals paid, capped at the amount).
        /// </summary>
        private static IReadOnlyList<Card> Cheapest(IReadOnlyList<Card> cards, double[] costs, int amount)
        {
            const double OverpayCost = 0.001;
            var n = cards.Count;
            var best = new double[n + 1, amount + 1];
            var took = new bool[n + 1, amount + 1];
            var from = new int[n + 1, amount + 1];
            for (var s = 0; s <= amount; s++) best[0, s] = double.PositiveInfinity;
            best[0, 0] = 0;
            for (var i = 0; i < n; i++)
            {
                for (var s = 0; s <= amount; s++) best[i + 1, s] = double.PositiveInfinity;
                var value = cards[i].Definition.CashValue;
                for (var s = 0; s <= amount; s++)
                {
                    if (double.IsPositiveInfinity(best[i, s])) continue;
                    Relax(i, s, s, best[i, s], false);
                    var reached = Math.Min(amount, s + value);
                    var overpay = Math.Max(0, s + value - amount);
                    Relax(i, s, reached, best[i, s] + costs[i] + overpay * OverpayCost, true);
                }
            }

            var chosen = new List<Card>();
            var at = amount;
            for (var i = n; i > 0; i--)
            {
                if (took[i, at]) chosen.Add(cards[i - 1]);
                at = from[i, at];
            }
            chosen.Reverse();
            return chosen;

            void Relax(int i, int s, int reached, double cost, bool take)
            {
                if (cost >= best[i + 1, reached]) return;
                best[i + 1, reached] = cost;
                took[i + 1, reached] = take;
                from[i + 1, reached] = s;
            }
        }

        /// <summary>A Spy Satellite takes the victim's Planet to the thief's table.</summary>
        private void Steal(Position position, PlayerId thief, PlayerId victim, Card planet)
        {
            var system = position.Edit(victim).RemovePlanet(planet);
            Receive(position, thief, planet, system);
        }

        /// <summary>A Planet Swap trades the player's Planet <paramref name="given"/> for the target's Planet <paramref name="taken"/>.</summary>
        private void Swap(Position position, PlayerId player, PlayerId target, Card given, Card taken)
        {
            var givenFrom = position.Edit(player).RemovePlanet(given);
            var takenFrom = position.Edit(target).RemovePlanet(taken);
            Receive(position, player, taken, takenFrom);
            Receive(position, target, given, givenFrom);
        }

        /// <summary>A System Invasion takes the victim's Complete System holding <paramref name="planet"/>, add-ons included.</summary>
        private void Invade(Position position, PlayerId invader, PlayerId victim, Card planet)
        {
            var system = position[victim].FindPlanet(planet.InstanceId);
            if (system == null) return;
            var (planets, addOns) = position.Edit(victim).TakeCompleteSystem((int)system.Value);
            var seat = position.Edit(invader);
            foreach (var taken in planets) seat.AddPlanet(taken, system.Value);
            foreach (var addOn in addOns) seat.AddAddOn(addOn, system.Value);
        }

        /// <summary>
        /// A Planet that changed hands joins the receiver's table: a Planet in its own Star System, a Wildcard Planet in
        /// the one its receiver gains most from.
        /// </summary>
        private void Receive(Position position, PlayerId receiver, Card planet, StarSystemId from)
        {
            var seat = position.Edit(receiver);
            if (!planet.Definition.IsWildcardPlanet)
            {
                seat.AddPlanet(planet, planet.Definition.Systems[0]);
                return;
            }
            var best = from;
            var bestStrength = double.NegativeInfinity;
            foreach (var system in StarSystems.All)
            {
                if (!planet.Definition.FitsIn(system.Id)) continue;
                seat.AddPlanet(planet, system.Id);
                var strength = Heuristic.Strength(position, receiver);
                seat.RemovePlanet(planet);
                if (strength > bestStrength)
                {
                    bestStrength = strength;
                    best = system.Id;
                }
            }
            seat.AddPlanet(planet, best);
        }
    }
}
