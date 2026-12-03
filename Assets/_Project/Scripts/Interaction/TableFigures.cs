using System.Collections.Generic;
using System.Linq;
using StarCartel.GameCore;

namespace StarCartel.Interaction
{
    /// <summary>
    /// The public figures of every player's Table at one moment: Vault total, Planets held in each Planet Group and
    /// Complete Systems. Two of them, from before and after the events of a command, let <see cref="MovePhrasing.BeforeAfter"/>
    /// say what an action changed ("Your Vault 7◆ → 2◆"). Only public information is kept, so the figures reveal nothing hidden.
    /// </summary>
    public sealed class TableFigures
    {
        private static readonly int[] NoGroups = new int[0];

        private readonly IReadOnlyDictionary<PlayerId, IReadOnlyList<PlanetGroup>> _tables;
        private readonly Dictionary<PlayerId, int> _vaults;

        /// <summary>The figures of <paramref name="tables"/> (each player's Planet Groups) and <paramref name="vaults"/> (the cards of each Vault).</summary>
        public TableFigures(IReadOnlyDictionary<PlayerId, IReadOnlyList<PlanetGroup>> tables, IReadOnlyDictionary<PlayerId, IReadOnlyList<Card>> vaults)
        {
            _tables = tables;
            _vaults = vaults.ToDictionary(v => v.Key, v => v.Value.Sum(c => c.Definition.CashValue));
        }

        /// <summary>The figures of <paramref name="view"/>: every Table and Vault is public.</summary>
        public static TableFigures Of(PlayerView view) => new TableFigures(view.Tables, view.Vaults);

        /// <summary>The Crystals in <paramref name="player"/>'s Vault.</summary>
        public int VaultOf(PlayerId player) => _vaults.TryGetValue(player, out var total) ? total : 0;

        /// <summary>The Planets in each Planet Group <paramref name="player"/> has of <paramref name="system"/>, most first.</summary>
        public IReadOnlyList<int> GroupsIn(PlayerId player, StarSystemId system) =>
            _tables.TryGetValue(player, out var groups)
                ? groups.Where(g => g.System == system).Select(g => g.Cards.Count).OrderByDescending(n => n).ToArray()
                : NoGroups;

        /// <summary>All the Planets <paramref name="player"/> holds in <paramref name="system"/>.</summary>
        public int PlanetsIn(PlayerId player, StarSystemId system) => GroupsIn(player, system).Sum();

        /// <summary><paramref name="player"/>'s Complete Systems as they count towards winning: one per Star System.</summary>
        public int CompleteSystemsOf(PlayerId player) =>
            _tables.TryGetValue(player, out var groups) ? PlanetGroup.CountedCompleteSystems(groups).Count : 0;
    }
}
