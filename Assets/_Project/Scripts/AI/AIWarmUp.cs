using System.Collections.Generic;
using System.Linq;
using StarCartel.GameCore;

namespace StarCartel.AI
{
    /// <summary>
    /// A hidden AI decision run when a game starts, so the first real decisions do not pay the JIT cost (Mono compiles an
    /// AI code path the first time it runs). It plays a short game of its own with its own seed and random streams: it is
    /// given no game and no random source of the real game, so it cannot change the real game's state or the AI Players'
    /// random streams.
    /// </summary>
    public static class AIWarmUp
    {
        private const ulong Seed = 20240611UL;
        private const int Players = 3;

        /// <summary>How many decisions one difficulty makes: enough for the first turns' draws, plays and payments; a Hard search is dear, so it makes few.</summary>
        private static int DecisionsFor(Difficulty difficulty) => difficulty == Difficulty.Hard ? 3 : 24;

        /// <summary>Warms the policy of each distinct difficulty in <paramref name="difficulties"/>; returns how many decisions it made.</summary>
        public static int Run(IEnumerable<Difficulty> difficulties)
        {
            var made = 0;
            foreach (var difficulty in difficulties.Distinct()) made += Warm(difficulty);
            return made;
        }

        private static int Warm(Difficulty difficulty)
        {
            var game = Game.Create(Players, Seed);
            var policies = Enumerable.Range(0, Players)
                .Select(seat => Difficulties.PolicyFor(difficulty, new Pcg32(Seed, (ulong)seat))).ToArray();
            var made = 0;
            var budget = DecisionsFor(difficulty);
            while (made < budget && game.Outcome == null)
            {
                var moves = game.LegalMoves();
                if (moves.Player == null) break;
                var decision = policies[moves.Player.Value.Index].Decide(game.ViewFor(moves.Player.Value), moves);
                if (decision == null) break;
                game.Execute(decision.Command);
                made++;
            }
            return made;
        }
    }
}
