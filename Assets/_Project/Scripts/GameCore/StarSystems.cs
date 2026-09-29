using System.Collections.Generic;

namespace StarCartel.GameCore
{
    /// <summary>The ten Star Systems, each modelled once (values from docs/rules.md).</summary>
    public static class StarSystems
    {
        public static IReadOnlyList<StarSystemDefinition> All { get; } = new[]
        {
            new StarSystemDefinition(StarSystemId.Orion, 2, new[] { 1, 2, 3, 4 }, false),
            new StarSystemDefinition(StarSystemId.Andromeda, 4, new[] { 2, 4, 7 }, true),
            new StarSystemDefinition(StarSystemId.Cassiopeia, 3, new[] { 2, 3, 6 }, true),
            new StarSystemDefinition(StarSystemId.Centaurus, 3, new[] { 2, 4, 6 }, true),
            new StarSystemDefinition(StarSystemId.Pegasus, 2, new[] { 1, 3, 5 }, true),
            new StarSystemDefinition(StarSystemId.Aquila, 2, new[] { 1, 2, 4 }, true),
            new StarSystemDefinition(StarSystemId.Cygnus, 1, new[] { 1, 2, 3 }, true),
            new StarSystemDefinition(StarSystemId.Draco, 4, new[] { 3, 8 }, true),
            new StarSystemDefinition(StarSystemId.Lyra, 1, new[] { 1, 2 }, true),
            new StarSystemDefinition(StarSystemId.Phoenix, 2, new[] { 1, 2 }, false),
        };

        public static StarSystemDefinition Get(StarSystemId id) => All[(int)id];
    }
}
