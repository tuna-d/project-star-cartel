using System.Collections.Generic;
using StarCartel.GameCore;

namespace StarCartel.AI
{
    /// <summary>
    /// A policy: how an AI Player, or the Random policy the simulation and tournaments play with, decides (ADR-0003).
    /// The AI assembly's one seam. It is given the Player View of the player a decision waits on and that decision's
    /// <see cref="LegalMoves"/>, never the game itself, so it cannot see another hand or the draw pile's order. It keeps
    /// no memory of the game between decisions; any randomness comes from the seeded random source it was made with, so
    /// its decisions are the same for the same seed.
    /// </summary>
    public interface IPolicy
    {
        /// <summary>
        /// The command to answer <paramref name="moves"/> with: one of its <see cref="LegalMoves.Commands"/>, or for a
        /// payment, a discard or a placement one built from the cards and the amount, count or Star Systems it allows.
        /// Null when there is no move, once the game is over.
        /// </summary>
        /// <param name="view">The Player View of <see cref="LegalMoves.Player"/>.</param>
        /// <exception cref="System.ArgumentException"><paramref name="view"/> is another player's.</exception>
        AIDecision Decide(PlayerView view, LegalMoves moves);
    }

    /// <summary>What a policy decided: the command, and the best few moves it weighed with their scores.</summary>
    public sealed class AIDecision
    {
        public Command Command { get; }

        /// <summary>The best moves the policy weighed, best first; the first one is <see cref="Command"/>.</summary>
        public IReadOnlyList<ScoredMove> Candidates { get; }

        public AIDecision(Command command, IReadOnlyList<ScoredMove> candidates)
        {
            Command = command;
            Candidates = candidates;
        }
    }

    /// <summary>A move a policy weighed and how good it found it; higher is better.</summary>
    public sealed class ScoredMove
    {
        public Command Command { get; }
        public double Score { get; }

        public ScoredMove(Command command, double score)
        {
            Command = command;
            Score = score;
        }

        public override string ToString() => $"{Score:0.###}: {Command}";
    }
}
