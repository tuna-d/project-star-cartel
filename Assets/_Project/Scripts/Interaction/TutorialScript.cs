using System;
using System.Collections.Generic;
using System.Linq;
using StarCartel.GameCore;

namespace StarCartel.Interaction
{
    /// <summary>
    /// One step of a Tutorial Game: the coach message that asks for a move, the move that is open while the step lasts and,
    /// optionally, the goal that ends the step once that move is made.
    /// </summary>
    public sealed class TutorialStep
    {
        /// <summary>The coach message shown while the step lasts, in plain English.</summary>
        public string Coach { get; }

        /// <summary>Whether a command of the Human Player is the step's move. Every other command is refused.</summary>
        public Func<Command, bool> Allows { get; }

        /// <summary>
        /// Whether the step is done, asked of the Human Player's view after each accepted command <see cref="Allows"/> let
        /// through; null when making the move is the goal.
        /// </summary>
        public Func<PlayerView, bool> Goal { get; }

        public TutorialStep(string coach, Func<Command, bool> allows, Func<PlayerView, bool> goal = null)
        {
            Coach = coach ?? throw new ArgumentNullException(nameof(coach));
            Allows = allows ?? throw new ArgumentNullException(nameof(allows));
            Goal = goal;
        }
    }

    /// <summary>
    /// The script of a Tutorial Game over a game with a stacked deck: the coach <see cref="Steps"/> of the Human Player, one
    /// move open at a time, and the fixed list of moves the scripted opponent plays. The game is complete once the last
    /// step's goal is met, whatever GameCore says of winning.
    /// </summary>
    public sealed class TutorialScript
    {
        /// <summary>The steps, in order; never empty.</summary>
        public IReadOnlyList<TutorialStep> Steps { get; }

        /// <summary>
        /// The opponent's moves in the order it plays them, each chosen from what is legal when it plays. A move that
        /// returns null, and every decision once the list is used up, is left to the opponent's AI Player.
        /// </summary>
        public IReadOnlyList<Func<LegalMoves, Command>> OpponentMoves { get; }

        public TutorialScript(IReadOnlyList<TutorialStep> steps, IReadOnlyList<Func<LegalMoves, Command>> opponentMoves)
        {
            if (steps == null || steps.Count == 0) throw new ArgumentException("A Tutorial Game needs at least one step.", nameof(steps));
            Steps = steps.ToArray();
            OpponentMoves = (opponentMoves ?? new Func<LegalMoves, Command>[0]).ToArray();
        }
    }

    /// <summary>The coach message on the screen: what the current step asks for, and where it is in the Tutorial Game.</summary>
    public sealed class CoachNote
    {
        public string Message { get; }

        /// <summary>The step's place in the list, counting from 1.</summary>
        public int Number { get; }

        /// <summary>How many steps the Tutorial Game has.</summary>
        public int Count { get; }

        public CoachNote(string message, int number, int count)
        {
            Message = message;
            Number = number;
            Count = count;
        }
    }
}
