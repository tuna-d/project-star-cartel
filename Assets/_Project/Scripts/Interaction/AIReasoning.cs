using System.Collections.Generic;
using System.Linq;
using StarCartel.AI;
using StarCartel.GameCore;

namespace StarCartel.Interaction
{
    /// <summary>
    /// One AI decision as the session exposes it for the "AI reasoning" developer setting: who decided, at which
    /// Difficulty, the move they chose and the best few moves they weighed with their scores.
    /// </summary>
    public sealed class AIReasoning
    {
        public PlayerId Player { get; }
        public Difficulty Difficulty { get; }

        /// <summary>The command the AI Player chose, which the session submits.</summary>
        public Command Chosen { get; }

        /// <summary>The best moves the AI Player weighed: <see cref="Chosen"/> first, the others best first.</summary>
        public IReadOnlyList<ScoredMove> Candidates { get; }

        /// <summary>The Player View the AI Player decided from, to name the cards of each move.</summary>
        private readonly PlayerView _view;

        private readonly IReadOnlyList<string> _names;

        public AIReasoning(PlayerId player, Difficulty difficulty, AIDecision decision, PlayerView view, IReadOnlyList<string> names)
        {
            Player = player;
            Difficulty = difficulty;
            Chosen = decision.Command;
            Candidates = decision.Candidates;
            _view = view;
            _names = names;
        }

        /// <summary>
        /// The decision in English: a line for the move chosen, then one per candidate, best first, with its score and
        /// the chosen one marked, such as "Vex (Normal) decided: place a Draco Planet in Draco" then
        /// "  1. place a Draco Planet in Draco: 12.5 (chosen)". Easy does not always choose its best.
        /// </summary>
        public string Describe()
        {
            var lines = new List<string> { $"{_names[Player.Index]} ({Difficulty}) decided: {MoveText.Describe(Chosen, _view, _names)}" };
            lines.AddRange(Candidates.OrderByDescending(m => m.Score).Select((move, i) =>
                $"  {i + 1}. {MoveText.Describe(move.Command, _view, _names)}: {move.Score:0.##}{(move.Command == Chosen ? " (chosen)" : "")}"));
            return string.Join("\n", lines);
        }

        public override string ToString() => Describe();
    }
}
