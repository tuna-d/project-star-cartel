using System.Collections.Generic;

namespace StarCartel.GameCore
{
    /// <summary>How a game ended.</summary>
    public enum GameEnding
    {
        /// <summary>A player holds <see cref="CoreInfo.CompleteSystemsToWin"/> Complete Systems of distinct Star Systems.</summary>
        ThreeCompleteSystems,

        /// <summary>
        /// The draw pile, the discard pile and every hand are empty at once: the most Complete Systems win, then the
        /// highest Vault value.
        /// </summary>
        DeckExhaustion,
    }

    /// <summary>How a game ended and who won it: one player, or several sharing a Tie.</summary>
    public sealed class GameOutcome
    {
        /// <summary>Every winner, in seat order; more than one only in a Tie.</summary>
        public IReadOnlyList<PlayerId> Winners { get; }

        public GameEnding Ending { get; }

        /// <summary>Whether several players share the win.</summary>
        public bool IsTie => Winners.Count > 1;

        public GameOutcome(IReadOnlyList<PlayerId> winners, GameEnding ending)
        {
            Winners = winners;
            Ending = ending;
        }

        public override string ToString() => $"{Ending}: {string.Join(", ", Winners)}";
    }
}
