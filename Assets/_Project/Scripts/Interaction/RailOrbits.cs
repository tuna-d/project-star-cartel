using System.Collections.Generic;

namespace StarCartel.Interaction
{
    /// <summary>The two orbits the nodes of the Orbit Rail sit on.</summary>
    public enum Orbit
    {
        /// <summary>The middle orbit, which holds the first nodes at full size.</summary>
        Inner,

        /// <summary>The orbit beyond it, for nodes the inner one has no room for, at a smaller size.</summary>
        Outer,
    }

    /// <summary>Where one node of the Orbit Rail sits: on which orbit, and its place on it.</summary>
    public readonly struct OrbitSlot
    {
        public OrbitSlot(Orbit orbit, int index, int outerCount)
        {
            Orbit = orbit;
            Index = index;
            OuterCount = outerCount;
        }

        public Orbit Orbit { get; }

        /// <summary>
        /// Its place on its orbit from 0, in the order the nodes were started. An inner place is a fixed slot of the
        /// orbit, so it stays where it is as more nodes join; an outer one counts from the first outer node.
        /// </summary>
        public int Index { get; }

        /// <summary>How many nodes the outer orbit holds; the outer nodes share it evenly.</summary>
        public int OuterCount { get; }
    }

    /// <summary>
    /// The placement rule of the viewer's Orbit Rail orbits: the nodes of the Orbit Rail (Planet Groups in the order they were
    /// started, then the Unassigned Rogue Planet node last) take the inner orbit's slots in order, six in landscape and
    /// four in portrait, and the rest go on the outer orbit. Completing a system never moves it.
    /// </summary>
    public static class RailOrbits
    {
        /// <summary>How many nodes the inner orbit holds in <paramref name="layout"/>.</summary>
        public static int InnerCapacity(ScreenLayout layout) => layout == ScreenLayout.Portrait ? 4 : 6;

        /// <summary>The slot of each of <paramref name="nodeCount"/> nodes, in node order.</summary>
        public static IReadOnlyList<OrbitSlot> Place(int nodeCount, ScreenLayout layout)
        {
            var capacity = InnerCapacity(layout);
            var outer = nodeCount > capacity ? nodeCount - capacity : 0;
            var slots = new List<OrbitSlot>(nodeCount);
            for (var i = 0; i < nodeCount; i++)
                slots.Add(i < capacity ? new OrbitSlot(Orbit.Inner, i, outer) : new OrbitSlot(Orbit.Outer, i - capacity, outer));
            return slots;
        }
    }
}
