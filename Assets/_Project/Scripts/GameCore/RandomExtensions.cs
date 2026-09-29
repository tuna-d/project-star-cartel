using System.Collections.Generic;

namespace StarCartel.GameCore
{
    public static class RandomExtensions
    {
        /// <summary>In-place Fisher-Yates shuffle driven by <paramref name="random"/>.</summary>
        public static void Shuffle<T>(this IList<T> list, IRandom random)
        {
            for (var i = list.Count - 1; i > 0; i--)
            {
                var j = random.NextInt(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }
    }
}
