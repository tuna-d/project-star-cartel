using System;
using System.Collections.Generic;
using System.Linq;
using StarCartel.GameCore;

namespace StarCartel.AI
{
    /// <summary>
    /// Tries moves out on the <see cref="Position"/> of one Player View and scores where they lead with the
    /// <see cref="Heuristic"/>. What it cannot see it estimates by counting cards: the cards it has not seen are the full
    /// deck minus the Tables, Vaults, Played Pile and its own hand, and an opponent may answer an action with Raise
    /// Shields as often as their hand holds one of those. Made anew for every decision, so it keeps no memory.
    /// </summary>
    internal sealed class Lookahead
    {
        /// <summary>
        /// A Wildcard Planet move must gain at least this much, so moving Planets back and forth never pays. A move uses
        /// a play like a card from the hand (ADR-0004), so it competes with them for the turn's plays on its score alone.
        /// </summary>
        private const double MoveCost = 0.01;

        /// <summary>
        /// What giving a Planet that completes one of the receiver's Planet Groups costs on top of everything else: more
        /// than any position is worth (see <see cref="Heuristic.Win"/>), so another way to pay always beats it.
        /// </summary>
        private const double CompletingPlanetCost = 1e6;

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
        private readonly Dictionary<(Holdings, PlayerId, int), IReadOnlyList<Card>> _payments =
            new Dictionary<(Holdings, PlayerId, int), IReadOnlyList<Card>>();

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
                .Concat(view.PlayedPile)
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
                    seat.PlacePlanet(seat.TakeFromHand(place.CardId), place.System, place.OnUnassignedRoguePlanet);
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

        /// <summary>The position once the viewer ends their turn, having discarded the cards beyond seven they give up first.</summary>
        private Position AfterTurnEnds(Position position)
        {
            var excess = position[Me].Hand.Count - CoreInfo.MaxHandSizeAtTurnEnd;
            if (excess <= 0) return position;
            var after = position.Copy();
            var seat = after.Edit(Me);
            foreach (var card in FirstDiscarded(seat.Hand, excess, position)) seat.TakeFromHand(card.InstanceId);
            return after;
        }

        /// <summary>The <paramref name="count"/> cards the viewer gives up first (see <see cref="KeptCards.DiscardOrder"/>).</summary>
        public static List<Card> FirstDiscarded(IEnumerable<Card> hand, int count, Position position) =>
            KeptCards.DiscardOrder(hand, position).Take(count).ToList();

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
        /// would (see <see cref="PaymentCandidates"/>).
        /// </summary>
        private void Pay(Position position, PlayerId payer, PlayerId creditor, int amount)
        {
            var seat = position[payer];
            if (!_payments.TryGetValue((seat, creditor, amount), out var cards))
            {
                cards = PaymentCandidates(position, payer, creditor, amount)[0];
                _payments[(seat, creditor, amount)] = cards;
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
        /// The ways an AI Player pays <paramref name="amount"/> to <paramref name="creditor"/>, the one it expects to cost it
        /// least first. All of them follow the payment rule: the Vault pays first, and Planets or add-ons are given only
        /// when the Vault cannot cover the debt; then the Vault goes whole, and a Planet that would complete one of the
        /// creditor's Planet Groups stays on the table unless nothing else covers the rest. With a Vault that covers the
        /// debt, only Vault cards are weighed, by what each weakens the payer; with Planets in play, the first way also counts
        /// what the creditor gains, and the second only what the payer loses. Everything payable when it is not enough.
        /// </summary>
        public IReadOnlyList<IReadOnlyList<Card>> PaymentCandidates(Position position, PlayerId payer, PlayerId creditor, int amount)
        {
            var seat = position[payer];
            var vault = seat.Vault.ToList();
            if (seat.VaultValue() >= amount)
                return new[] { Cheapest(vault, Costs(position, payer, creditor, vault, false), amount) };

            // The Vault goes whole, and the table pays what is left.
            var table = seat.Payable().Except(vault).ToList();
            var rest = amount - seat.VaultValue();
            if (table.Sum(c => c.Definition.CashValue) <= rest) return new IReadOnlyList<Card>[] { vault.Concat(table).ToList() };

            var afterVault = position.Copy();
            Transfer(afterVault, payer, creditor, vault);
            var ways = new List<IReadOnlyList<Card>>();
            foreach (var countGain in new[] { true, false })
            {
                var way = (IReadOnlyList<Card>)vault.Concat(CheapestTableCards(afterVault, payer, creditor, table, rest, countGain)).ToList();
                if (!ways.Any(w => w.Count == way.Count && w.All(way.Contains))) ways.Add(way);
            }
            return ways;
        }

        /// <summary>
        /// The table cards worth at least <paramref name="amount"/> that cost the least, counting what the creditor gains
        /// when <paramref name="countGain"/>, and giving no Planet that completes one of the creditor's Planet Groups when
        /// anything else covers the debt.
        /// </summary>
        private IReadOnlyList<Card> CheapestTableCards(Position position, PlayerId payer, PlayerId creditor, IReadOnlyList<Card> table,
            int amount, bool countGain)
        {
            var costs = Costs(position, payer, creditor, table, countGain);
            for (var i = 0; i < table.Count; i++)
                if (table[i].Definition.IsPlanet && CompletesAGroup(position, payer, creditor, new[] { table[i] })) costs[i] += CompletingPlanetCost;

            // Planets that complete a Planet Group only together: while the cheapest cards do that in a Star System, every
            // Planet of that system costs as much as one that completes alone, and the cheapest cards are looked for again.
            var chosen = Cheapest(table, costs, amount);
            for (var attempt = 0; attempt < Holdings.SystemCount; attempt++)
            {
                var again = false;
                for (var s = 0; s < Holdings.SystemCount; s++)
                {
                    var given = chosen.Where(c => c.Definition.IsPlanet && position[payer].FindPlanet(c.InstanceId) == (StarSystemId)s).ToList();
                    if (given.Count < 2 || !CompletesAGroup(position, payer, creditor, given)) continue;
                    for (var i = 0; i < table.Count; i++)
                        if (table[i].Definition.IsPlanet && position[payer].FindPlanet(table[i].InstanceId) == (StarSystemId)s && costs[i] < CompletingPlanetCost)
                        {
                            costs[i] += CompletingPlanetCost;
                            again = true;
                        }
                }
                if (!again) break;
                chosen = Cheapest(table, costs, amount);
            }
            return chosen;
        }

        /// <summary>
        /// What giving each of <paramref name="cards"/> alone costs the payer, as judged by how much it weakens them, and
        /// with <paramref name="countGain"/> how much it strengthens the creditor.
        /// </summary>
        private double[] Costs(Position position, PlayerId payer, PlayerId creditor, IReadOnlyList<Card> cards, bool countGain)
        {
            var payerBefore = Heuristic.Strength(position, payer);
            var creditorBefore = Heuristic.Strength(position, creditor);
            var costs = new double[cards.Count];
            for (var i = 0; i < cards.Count; i++)
            {
                var after = position.Copy();
                Transfer(after, payer, creditor, new[] { cards[i] });
                costs[i] = payerBefore - Heuristic.Strength(after, payer);
                if (countGain) costs[i] += Heuristic.Strength(after, creditor) - creditorBefore;
            }
            return costs;
        }

        /// <summary>Whether giving <paramref name="cards"/> would complete a Planet Group of the creditor's that is not complete yet.</summary>
        private bool CompletesAGroup(Position position, PlayerId payer, PlayerId creditor, IReadOnlyList<Card> cards)
        {
            var after = position.Copy();
            Transfer(after, payer, creditor, cards);
            for (var s = 0; s < Holdings.SystemCount; s++)
            {
                var size = StarSystems.All[s].Size;
                if (after[creditor].PlanetsIn(s).Count / size > position[creditor].PlanetsIn(s).Count / size) return true;
            }
            return false;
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

        /// <summary>A Planet that changed hands joins the receiver's table in the Star System it was in (ADR-0004).</summary>
        private static void Receive(Position position, PlayerId receiver, Card planet, StarSystemId from) =>
            position.Edit(receiver).AddPlanet(planet, from);
    }
}
