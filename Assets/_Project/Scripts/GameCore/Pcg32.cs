using System;

namespace StarCartel.GameCore
{
    /// <summary>PCG32 (XSH-RR) generator, matching the reference implementation by M.E. O'Neill.</summary>
    public sealed class Pcg32 : IRandom
    {
        private const ulong Multiplier = 6364136223846793005UL;
        private const ulong DefaultStream = 54UL;

        private ulong _state;
        private readonly ulong _increment;

        public Pcg32(ulong seed, ulong stream = DefaultStream)
        {
            _state = 0;
            _increment = (stream << 1) | 1UL;
            NextUInt();
            _state += seed;
            NextUInt();
        }

        public uint NextUInt()
        {
            var old = _state;
            unchecked
            {
                _state = old * Multiplier + _increment;
                var xorShifted = (uint)(((old >> 18) ^ old) >> 27);
                var rot = (int)(old >> 59);
                return (xorShifted >> rot) | (xorShifted << ((-rot) & 31));
            }
        }

        public int NextInt(int maxExclusive)
        {
            if (maxExclusive <= 0)
                throw new ArgumentOutOfRangeException(nameof(maxExclusive), "Bound must be positive.");

            var bound = (uint)maxExclusive;
            var threshold = unchecked((uint)(-(int)bound)) % bound;
            while (true)
            {
                var value = NextUInt();
                if (value >= threshold)
                    return (int)(value % bound);
            }
        }
    }
}
