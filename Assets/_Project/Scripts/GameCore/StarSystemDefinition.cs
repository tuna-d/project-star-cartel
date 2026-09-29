using System.Collections.Generic;

namespace StarCartel.GameCore
{
    /// <summary>
    /// One Star System: its size, Tax table and whether add-ons may be placed on it.
    /// </summary>
    public sealed class StarSystemDefinition
    {
        public StarSystemId Id { get; }
        public string Name { get; }
        public int Size { get; }
        public int PlanetCashValue { get; }
        public bool AllowsAddOns { get; }

        /// <summary>Tax by owned Planet count: index 0 is the Tax for one Planet.</summary>
        public IReadOnlyList<int> TaxTable { get; }

        public StarSystemDefinition(StarSystemId id, int planetCashValue, int[] taxTable, bool allowsAddOns)
        {
            Id = id;
            Name = id.ToString();
            Size = taxTable.Length;
            PlanetCashValue = planetCashValue;
            TaxTable = taxTable;
            AllowsAddOns = allowsAddOns;
        }

        /// <summary>Tax for the given number of owned Planets; 0 for none, capped at the system size.</summary>
        public int GetTax(int ownedPlanets)
        {
            if (ownedPlanets <= 0) return 0;
            return TaxTable[ownedPlanets >= Size ? Size - 1 : ownedPlanets - 1];
        }
    }
}
