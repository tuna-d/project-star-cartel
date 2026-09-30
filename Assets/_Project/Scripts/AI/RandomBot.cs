using System.Collections.Generic;
using System.Linq;
using StarCartel.GameCore;

namespace StarCartel.AI
{
    /// <summary>
    /// A bot that picks a random legal command, seeing only its <see cref="PlayerView"/> and the pending decision in it.
    /// It plays no strategy; the simulation test uses it to drive whole games through every rule.
    /// </summary>
    public sealed class RandomBot
    {
        private static readonly StarSystemId[] AllSystems = StarSystems.All.Select(s => s.Id).ToArray();

        private readonly IRandom _random;

        public RandomBot(IRandom random) => _random = random;

        /// <summary>One of <see cref="Options"/> at random, or null when the viewer has nothing to decide.</summary>
        public Command Choose(PlayerView view)
        {
            var options = Options(view);
            return options.Count == 0 ? null : options[_random.NextInt(options.Count)];
        }

        /// <summary>
        /// The legal commands the viewer may give now: on their turn, ending it and every play of every card; for a
        /// decision they must answer, each kind of answer (a payment, a discard or a placement is one random valid
        /// choice). Empty when the viewer has nothing to decide.
        /// </summary>
        public IReadOnlyList<Command> Options(PlayerView view)
        {
            var decision = view.PendingDecision;
            if (decision != null)
                return decision.Player == view.Viewer ? Answers(view, decision) : new Command[0];
            return view.ActivePlayer == view.Viewer ? TurnOptions(view) : new Command[0];
        }

        private List<Command> Answers(PlayerView view, PendingDecision decision)
        {
            var me = view.Viewer;
            switch (decision)
            {
                case DiscardDecision discard:
                    return new List<Command> { new DiscardCards(me, Shuffled(view.Hand).Take(discard.Count).Select(c => c.InstanceId).ToArray()) };
                case PaymentDecision payment:
                    return new List<Command> { new PayDebt(me, PaymentFor(view, payment.Amount)) };
                case PlacementDecision placement:
                    return new List<Command>
                    {
                        new PlaceReceivedPlanets(me, placement.Cards.ToDictionary(c => c.InstanceId, c => RandomItem(SystemsFor(c.Definition)))),
                    };
                case ShieldDecision _:
                    var answers = new List<Command> { new DeclineShields(me) };
                    // On their own turn a Raise Shields uses one of the player's plays.
                    if (view.ActivePlayer != me || view.PlaysLeft > 0)
                        answers.AddRange(view.Hand.Where(c => c.Definition.ActionType == ActionType.RaiseShields)
                            .Select(c => new PlayRaiseShields(me, c.InstanceId)));
                    return answers;
                default:
                    return new List<Command>();
            }
        }

        /// <summary>Payable cards in random order until they cover <paramref name="amount"/>, or all of them if they cannot.</summary>
        private int[] PaymentFor(PlayerView view, int amount)
        {
            var me = view.Viewer;
            var payable = view.Vaults[me]
                .Concat(view.Tables[me].SelectMany(g => new[] { g.SpaceStation, g.OrbitalColony }.Where(c => c != null)))
                .Concat(view.Tables[me].SelectMany(g => g.Cards).Where(c => c.Definition.Kind != CardKind.RoguePlanet));
            var chosen = new List<int>();
            var paid = 0;
            foreach (var card in Shuffled(payable))
            {
                if (paid >= amount) break;
                chosen.Add(card.InstanceId);
                paid += card.Definition.CashValue;
            }
            return chosen.ToArray();
        }

        private static List<Command> TurnOptions(PlayerView view)
        {
            var me = view.Viewer;
            var options = new List<Command> { new EndTurn(me) };
            foreach (var group in view.Tables[me])
                foreach (var card in group.Cards.Where(c => c.Definition.IsWildcardPlanet))
                    options.AddRange(SystemsFor(card.Definition).Where(s => s != group.System).Select(s => new MovePlanet(me, card.InstanceId, s)));

            if (view.PlaysLeft == 0) return options;
            foreach (var card in view.Hand)
            {
                if (card.Definition.CanBePlayedAsCash) options.Add(new PlayToVault(me, card.InstanceId));
                options.AddRange(PlaysOf(view, card));
            }
            return options;
        }

        /// <summary>The plays of a card other than putting it in the Vault.</summary>
        private static IEnumerable<Command> PlaysOf(PlayerView view, Card card)
        {
            var me = view.Viewer;
            var id = card.InstanceId;
            var opponents = view.Tables.Keys.Where(p => p != me).ToArray();
            var definition = card.Definition;
            if (definition.IsPlanet) return SystemsFor(definition).Select(s => new PlacePlanet(me, id, s));
            switch (definition.Kind)
            {
                case CardKind.RegionalTaxLevy:
                    return TaxLevies(view, card, definition.Systems, new PlayerId?[] { null });
                case CardKind.UniversalTaxLevy:
                    return TaxLevies(view, card, AllSystems, opponents.Select(p => (PlayerId?)p));
            }

            var opponentPlanets = opponents.SelectMany(p => MovablePlanets(view.Tables[p]));
            switch (definition.ActionType)
            {
                case ActionType.WarpJump:
                case ActionType.GalacticGala:
                    return new[] { new PlayAction(me, id) };
                case ActionType.Bounty:
                    return opponents.Select(p => new PlayAction(me, id, p));
                case ActionType.SpySatellite:
                    return opponentPlanets.Select(planet => new PlaySpySatellite(me, id, planet.InstanceId));
                case ActionType.PlanetSwap:
                    return MovablePlanets(view.Tables[me]).SelectMany(given => opponentPlanets.Select(taken => new PlayPlanetSwap(me, id, given.InstanceId, taken.InstanceId)));
                case ActionType.SystemInvasion:
                    return opponents.SelectMany(p => view.Tables[p]).Where(g => g.IsComplete)
                        .Select(g => new PlaySystemInvasion(me, id, g.Cards[0].InstanceId));
                case ActionType.SpaceStation:
                    return view.Tables[me].Where(g => g.IsComplete && g.SpaceStation == null && StarSystems.Get(g.System).AllowsAddOns)
                        .Select(g => g.System).Distinct().Select(s => new PlaceAddOn(me, id, s));
                case ActionType.OrbitalColony:
                    return view.Tables[me].Where(g => g.IsComplete && g.SpaceStation != null && g.OrbitalColony == null)
                        .Select(g => g.System).Distinct().Select(s => new PlaceAddOn(me, id, s));
                default:
                    // Double Tax goes with a Tax Levy, Raise Shields answers an action.
                    return new Command[0];
            }
        }

        /// <summary>
        /// A Tax Levy for each Star System the player has Tax in and each target, with as many Double Taxes from the
        /// hand as the plays left allow (none, one, two ...).
        /// </summary>
        private static IEnumerable<Command> TaxLevies(PlayerView view, Card levy, IEnumerable<StarSystemId> systems, IEnumerable<PlayerId?> targets)
        {
            var me = view.Viewer;
            var doubleTaxes = view.Hand.Where(c => c.Definition.ActionType == ActionType.DoubleTax).Select(c => c.InstanceId).ToArray();
            var maxDoubleTaxes = System.Math.Min(doubleTaxes.Length, view.PlaysLeft - 1);
            return from system in systems.Where(s => view.Tax(me, s) > 0)
                from target in targets
                from count in Enumerable.Range(0, maxDoubleTaxes + 1)
                select new PlayTaxLevy(me, levy.InstanceId, system, target, doubleTaxes.Take(count).ToArray());
        }

        /// <summary>The Planets of a table outside Complete Systems, which Spy Satellite and Planet Swap can move.</summary>
        private static IEnumerable<Card> MovablePlanets(IEnumerable<PlanetGroup> table) =>
            table.Where(g => !g.IsComplete).SelectMany(g => g.Cards);

        private static IEnumerable<StarSystemId> SystemsFor(CardDefinition planet) =>
            AllSystems.Where(planet.FitsIn);

        private StarSystemId RandomItem(IEnumerable<StarSystemId> items)
        {
            var list = items.ToArray();
            return list[_random.NextInt(list.Length)];
        }

        private List<Card> Shuffled(IEnumerable<Card> cards)
        {
            var list = cards.ToList();
            list.Shuffle(_random);
            return list;
        }
    }
}
