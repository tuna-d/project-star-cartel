namespace StarCartel.GameCore
{
    /// <summary>
    /// Source of randomness for GameCore. Implementations must be deterministic for a given seed
    /// on every platform; <c>System.Random</c> makes no such guarantee.
    /// </summary>
    public interface IRandom
    {
        /// <summary>Next uniformly distributed 32-bit value.</summary>
        uint NextUInt();

        /// <summary>Next uniformly distributed value in [0, <paramref name="maxExclusive"/>).</summary>
        int NextInt(int maxExclusive);
    }
}
