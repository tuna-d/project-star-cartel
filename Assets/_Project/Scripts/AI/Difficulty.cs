using System;
using StarCartel.GameCore;

namespace StarCartel.AI
{
    /// <summary>How well an AI Player plays (ADR-0003).</summary>
    public enum Difficulty
    {
        Easy,
        Normal,
        Hard,
    }

    public static class Difficulties
    {
        /// <summary>The Difficulty an AI Player has until the player chooses another.</summary>
        public const Difficulty Default = Difficulty.Normal;

        /// <summary>The policy an AI Player of <paramref name="difficulty"/> decides with, its randomness from <paramref name="random"/>.</summary>
        public static IPolicy PolicyFor(Difficulty difficulty, IRandom random)
        {
            switch (difficulty)
            {
                case Difficulty.Easy: return new EasyPolicy(random);
                case Difficulty.Normal: return new NormalPolicy();
                case Difficulty.Hard: return new HardPolicy(random);
                default: throw new ArgumentOutOfRangeException(nameof(difficulty), difficulty, null);
            }
        }
    }
}
